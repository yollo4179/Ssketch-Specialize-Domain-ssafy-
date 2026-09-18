using System;
using System.Globalization;
using UnityEngine;

/// <summary>
/// 원격 캐릭터 하나의 snapshot 도착과 화면 보간 상태를 짧은 구간으로 집계합니다.
/// </summary>
/// <remarks>
/// 매 snapshot·매 frame 로그는 측정 대상인 호스트와 렌더링을 다시 느리게 만듭니다. 따라서
/// 수치는 메모리에서 모으고 기본 1초마다 한 줄만 출력합니다. 이 타입은 위치를 수정하지
/// 않으며 <see cref="HostAuthorityRemoteCharacter"/>가 이미 결정한 결과만 관찰합니다.
/// </remarks>
public sealed class RemoteRenderDiagnostics
{
    public const float ReportingIntervalSeconds = 1f;
    public const float SameArrivalEpsilonSeconds = 0.00001f;
    public const float FrozenVisualStepMetres = 0.001f;
    public const float LargeVisualStepMetres = 0.25f;

    // 30Hz snapshot의 1초 집계에는 30개 정도가 들어옵니다. 64개면 짧은 burst까지 담으면서
    // 매 보고 때 List/배열을 새로 할당하지 않고 95백분위를 구할 수 있습니다.
    private readonly float[] _arrivalIntervalsMilliseconds = new float[64];

    private float _windowStartedAt;
    private bool _hasLastSnapshot;
    private uint _lastSnapshotTick;
    private float _lastSnapshotReceivedAt;

    private int _snapshots;
    private int _arrivalSamples;
    private int _storedArrivalSamples;
    private float _arrivalTotalMilliseconds;
    private float _arrivalMaximumMilliseconds;
    private int _sameArrivalSnapshots;
    private uint _maximumHostTickGap;

    private int _renderFrames;
    private int _interpolationFrames;
    private int _extrapolationFrames;
    private int _cappedExtrapolationFrames;
    private int _oldestHeldFrames;
    private int _zeroSpanFrames;
    private int _movingFrozenFrames;
    private int _teleportFrames;
    private int _visualStepSamples;
    private float _visualStepTotalMetres;
    private float _visualStepMaximumMetres;
    private float _maximumExtrapolationMilliseconds;
    private int _largeStepFrames;
    private float _largeStepMaximumMetres;
    private uint _largeStepFromTick;
    private uint _largeStepToTick;
    private float _largeStepReceivedSpanMilliseconds;
    private float _largeStepInterpolationFactor;
    private float _largeStepRenderOffsetMilliseconds;
    private Vector3 _largeStepPreviousPosition;
    private Vector3 _largeStepRenderedPosition;
    private bool _largeStepWasTeleport;

    public RemoteRenderDiagnostics(float startedAt) => _windowStartedAt = startedAt;

    /// <summary>
    /// 마지막 관찰 이후 버퍼에 들어온 snapshot을 오래된 순서로 모두 집계합니다.
    /// </summary>
    /// <remarks>
    /// 한 Update의 UDP pump에서 여러 snapshot이 들어오면 LateUpdate 시점의 Latest 하나만
    /// 비교해서는 burst를 놓칩니다. 고정 크기 버퍼에 남은 새 항목을 모두 순회합니다.
    /// </remarks>
    public void ObserveSnapshots(HostSnapshotBuffer buffer)
    {
        if (buffer == null) throw new ArgumentNullException(nameof(buffer));

        for (int indexFromNewest = buffer.Count - 1; indexFromNewest >= 0; indexFromNewest--)
        {
            if (!buffer.TryGetFromNewest(indexFromNewest, out HostCharacterSnapshot snapshot))
                continue;
            if (_hasLastSnapshot &&
                !SequenceComparison.IsNewer(snapshot.HostTick, _lastSnapshotTick))
                continue;

            ObserveSnapshot(snapshot);
        }
    }

    private void ObserveSnapshot(in HostCharacterSnapshot snapshot)
    {
        _snapshots++;

        if (_hasLastSnapshot)
        {
            uint tickGap = unchecked(snapshot.HostTick - _lastSnapshotTick);
            if (tickGap > _maximumHostTickGap) _maximumHostTickGap = tickGap;

            float intervalSeconds = snapshot.ReceivedAt - _lastSnapshotReceivedAt;
            if (intervalSeconds <= SameArrivalEpsilonSeconds)
            {
                _sameArrivalSnapshots++;
                intervalSeconds = 0f;
            }

            float intervalMilliseconds = intervalSeconds * 1000f;
            _arrivalSamples++;
            _arrivalTotalMilliseconds += intervalMilliseconds;
            if (intervalMilliseconds > _arrivalMaximumMilliseconds)
                _arrivalMaximumMilliseconds = intervalMilliseconds;

            if (_storedArrivalSamples < _arrivalIntervalsMilliseconds.Length)
                _arrivalIntervalsMilliseconds[_storedArrivalSamples++] = intervalMilliseconds;
        }

        _lastSnapshotTick = snapshot.HostTick;
        _lastSnapshotReceivedAt = snapshot.ReceivedAt;
        _hasLastSnapshot = true;
    }

    /// <summary>이번 LateUpdate가 실제로 화면에 그린 결과를 집계합니다.</summary>
    public void ObserveRender(
        HostSnapshotBuffer buffer,
        in HostCharacterSnapshot from,
        in HostCharacterSnapshot to,
        float interpolationFactor,
        float renderOffsetSeconds,
        in HostCharacterState rendered,
        bool hadPreviousRender,
        Vector3 previousRenderedPosition,
        float maximumExtrapolationSeconds,
        float movingSpeedThreshold)
    {
        if (buffer == null) throw new ArgumentNullException(nameof(buffer));

        _renderFrames++;

        if (interpolationFactor > 1f)
        {
            _extrapolationFrames++;
            float extrapolationSeconds = Mathf.Max(0f, renderOffsetSeconds);
            float extrapolationMilliseconds = extrapolationSeconds * 1000f;
            if (extrapolationMilliseconds > _maximumExtrapolationMilliseconds)
                _maximumExtrapolationMilliseconds = extrapolationMilliseconds;
            if (maximumExtrapolationSeconds > 0f &&
                extrapolationSeconds >= maximumExtrapolationSeconds - 0.0001f)
            {
                _cappedExtrapolationFrames++;
            }
        }
        else
        {
            _interpolationFrames++;
        }

        if (buffer.Count > 1 && from.HostTick == to.HostTick)
            _oldestHeldFrames++;
        if (from.HostTick != to.HostTick &&
            to.ReceivedAt - from.ReceivedAt <= SameArrivalEpsilonSeconds)
        {
            _zeroSpanFrames++;
        }
        if (to.State.IsTeleport) _teleportFrames++;

        if (!hadPreviousRender) return;

        float visualStep = Vector3.Distance(previousRenderedPosition, rendered.Position);
        _visualStepSamples++;
        _visualStepTotalMetres += visualStep;
        if (visualStep > _visualStepMaximumMetres) _visualStepMaximumMetres = visualStep;

        if (visualStep >= LargeVisualStepMetres)
        {
            _largeStepFrames++;
            if (visualStep > _largeStepMaximumMetres)
            {
                _largeStepMaximumMetres = visualStep;
                _largeStepFromTick = from.HostTick;
                _largeStepToTick = to.HostTick;
                _largeStepReceivedSpanMilliseconds =
                    Mathf.Max(0f, to.ReceivedAt - from.ReceivedAt) * 1000f;
                _largeStepInterpolationFactor = interpolationFactor;
                _largeStepRenderOffsetMilliseconds =
                    renderOffsetSeconds * 1000f;
                _largeStepPreviousPosition = previousRenderedPosition;
                _largeStepRenderedPosition = rendered.Position;
                _largeStepWasTeleport = to.State.IsTeleport;
            }
        }

        Vector3 velocity = to.State.TotalVelocity;
        float horizontalSpeedSquared = velocity.x * velocity.x + velocity.z * velocity.z;
        if (horizontalSpeedSquared > movingSpeedThreshold * movingSpeedThreshold &&
            visualStep <= FrozenVisualStepMetres)
        {
            _movingFrozenFrames++;
        }
    }

    /// <summary>보고 주기가 지났으면 수치를 돌려주고 구간 카운터를 비웁니다.</summary>
    public bool TryFlush(float now, out RemoteRenderMetrics metrics)
    {
        float duration = now - _windowStartedAt;
        if (duration < ReportingIntervalSeconds)
        {
            metrics = default;
            return false;
        }

        if (duration < 0f) duration = 0f;

        float arrivalP95 = CalculateArrivalP95();
        metrics = new RemoteRenderMetrics(
            duration,
            _snapshots,
            _arrivalSamples,
            _arrivalSamples > 0 ? _arrivalTotalMilliseconds / _arrivalSamples : -1f,
            arrivalP95,
            _arrivalSamples > 0 ? _arrivalMaximumMilliseconds : -1f,
            _sameArrivalSnapshots,
            _maximumHostTickGap,
            _renderFrames,
            _interpolationFrames,
            _extrapolationFrames,
            _cappedExtrapolationFrames,
            _oldestHeldFrames,
            _zeroSpanFrames,
            _movingFrozenFrames,
            _teleportFrames,
            _visualStepSamples > 0 ? _visualStepTotalMetres / _visualStepSamples : 0f,
            _visualStepSamples > 0 ? _visualStepMaximumMetres : 0f,
            _maximumExtrapolationMilliseconds,
            _largeStepFrames,
            _largeStepMaximumMetres,
            _largeStepFromTick,
            _largeStepToTick,
            _largeStepReceivedSpanMilliseconds,
            _largeStepInterpolationFactor,
            _largeStepRenderOffsetMilliseconds,
            _largeStepPreviousPosition,
            _largeStepRenderedPosition,
            _largeStepWasTeleport);

        ResetWindow(now);
        return true;
    }

    private float CalculateArrivalP95()
    {
        if (_storedArrivalSamples == 0) return -1f;

        Array.Sort(_arrivalIntervalsMilliseconds, 0, _storedArrivalSamples);
        int index = Mathf.CeilToInt(_storedArrivalSamples * 0.95f) - 1;
        return _arrivalIntervalsMilliseconds[Mathf.Clamp(index, 0, _storedArrivalSamples - 1)];
    }

    private void ResetWindow(float now)
    {
        _windowStartedAt = now;
        _snapshots = 0;
        _arrivalSamples = 0;
        _storedArrivalSamples = 0;
        _arrivalTotalMilliseconds = 0f;
        _arrivalMaximumMilliseconds = 0f;
        _sameArrivalSnapshots = 0;
        _maximumHostTickGap = 0u;
        _renderFrames = 0;
        _interpolationFrames = 0;
        _extrapolationFrames = 0;
        _cappedExtrapolationFrames = 0;
        _oldestHeldFrames = 0;
        _zeroSpanFrames = 0;
        _movingFrozenFrames = 0;
        _teleportFrames = 0;
        _visualStepSamples = 0;
        _visualStepTotalMetres = 0f;
        _visualStepMaximumMetres = 0f;
        _maximumExtrapolationMilliseconds = 0f;
        _largeStepFrames = 0;
        _largeStepMaximumMetres = 0f;
        _largeStepFromTick = 0u;
        _largeStepToTick = 0u;
        _largeStepReceivedSpanMilliseconds = 0f;
        _largeStepInterpolationFactor = 0f;
        _largeStepRenderOffsetMilliseconds = 0f;
        _largeStepPreviousPosition = Vector3.zero;
        _largeStepRenderedPosition = Vector3.zero;
        _largeStepWasTeleport = false;
    }
}

/// <summary>원격 캐릭터의 한 보고 구간에 대한 불변 진단 결과입니다.</summary>
public readonly struct RemoteRenderMetrics
{
    public RemoteRenderMetrics(
        float durationSeconds,
        int snapshots,
        int arrivalSamples,
        float arrivalAverageMilliseconds,
        float arrivalP95Milliseconds,
        float arrivalMaximumMilliseconds,
        int sameArrivalSnapshots,
        uint maximumHostTickGap,
        int renderFrames,
        int interpolationFrames,
        int extrapolationFrames,
        int cappedExtrapolationFrames,
        int oldestHeldFrames,
        int zeroSpanFrames,
        int movingFrozenFrames,
        int teleportFrames,
        float visualStepAverageMetres,
        float visualStepMaximumMetres,
        float maximumExtrapolationMilliseconds,
        int largeStepFrames,
        float largeStepMaximumMetres,
        uint largeStepFromTick,
        uint largeStepToTick,
        float largeStepReceivedSpanMilliseconds,
        float largeStepInterpolationFactor,
        float largeStepRenderOffsetMilliseconds,
        Vector3 largeStepPreviousPosition,
        Vector3 largeStepRenderedPosition,
        bool largeStepWasTeleport)
    {
        DurationSeconds = durationSeconds;
        Snapshots = snapshots;
        ArrivalSamples = arrivalSamples;
        ArrivalAverageMilliseconds = arrivalAverageMilliseconds;
        ArrivalP95Milliseconds = arrivalP95Milliseconds;
        ArrivalMaximumMilliseconds = arrivalMaximumMilliseconds;
        SameArrivalSnapshots = sameArrivalSnapshots;
        MaximumHostTickGap = maximumHostTickGap;
        RenderFrames = renderFrames;
        InterpolationFrames = interpolationFrames;
        ExtrapolationFrames = extrapolationFrames;
        CappedExtrapolationFrames = cappedExtrapolationFrames;
        OldestHeldFrames = oldestHeldFrames;
        ZeroSpanFrames = zeroSpanFrames;
        MovingFrozenFrames = movingFrozenFrames;
        TeleportFrames = teleportFrames;
        VisualStepAverageMetres = visualStepAverageMetres;
        VisualStepMaximumMetres = visualStepMaximumMetres;
        MaximumExtrapolationMilliseconds = maximumExtrapolationMilliseconds;
        LargeStepFrames = largeStepFrames;
        LargeStepMaximumMetres = largeStepMaximumMetres;
        LargeStepFromTick = largeStepFromTick;
        LargeStepToTick = largeStepToTick;
        LargeStepReceivedSpanMilliseconds = largeStepReceivedSpanMilliseconds;
        LargeStepInterpolationFactor = largeStepInterpolationFactor;
        LargeStepRenderOffsetMilliseconds = largeStepRenderOffsetMilliseconds;
        LargeStepPreviousPosition = largeStepPreviousPosition;
        LargeStepRenderedPosition = largeStepRenderedPosition;
        LargeStepWasTeleport = largeStepWasTeleport;
    }

    public float DurationSeconds { get; }
    public int Snapshots { get; }
    public int ArrivalSamples { get; }
    public float ArrivalAverageMilliseconds { get; }
    public float ArrivalP95Milliseconds { get; }
    public float ArrivalMaximumMilliseconds { get; }
    public int SameArrivalSnapshots { get; }
    public uint MaximumHostTickGap { get; }
    public int RenderFrames { get; }
    public int InterpolationFrames { get; }
    public int ExtrapolationFrames { get; }
    public int CappedExtrapolationFrames { get; }
    public int OldestHeldFrames { get; }
    public int ZeroSpanFrames { get; }
    public int MovingFrozenFrames { get; }
    public int TeleportFrames { get; }
    public float VisualStepAverageMetres { get; }
    public float VisualStepMaximumMetres { get; }
    public float MaximumExtrapolationMilliseconds { get; }
    public int LargeStepFrames { get; }
    public float LargeStepMaximumMetres { get; }
    public uint LargeStepFromTick { get; }
    public uint LargeStepToTick { get; }
    public float LargeStepReceivedSpanMilliseconds { get; }
    public float LargeStepInterpolationFactor { get; }
    public float LargeStepRenderOffsetMilliseconds { get; }
    public Vector3 LargeStepPreviousPosition { get; }
    public Vector3 LargeStepRenderedPosition { get; }
    public bool LargeStepWasTeleport { get; }

    public string ToLogLine(
        float now,
        int frame,
        uint entityIdentifier,
        uint latestHostTick,
        int bufferCount)
    {
        float fps = DurationSeconds > 0f ? RenderFrames / DurationSeconds : 0f;
        return string.Format(
            CultureInfo.InvariantCulture,
            "[rubber-banding][remote-render] time={0:F3} frame={1} " +
            "entity={2} latestHostTick={3} buffer={4} " +
            "windowMs={5:F1} fps={6:F1} snapshots={7} arrivalSamples={8} " +
            "arrivalAvgMs={9:F1} arrivalP95Ms={10:F1} arrivalMaxMs={11:F1} " +
            "sameArrival={12} tickGapMax={13} renderFrames={14} interpolation={15} " +
            "extrapolation={16} extrapolationCapped={17} extrapolationMaxMs={18:F1} " +
            "oldestHeld={19} zeroSpan={20} movingFrozen={21} teleport={22} " +
            "visualStepAvgCm={23:F2} visualStepMaxCm={24:F2}",
            now,
            frame,
            entityIdentifier,
            latestHostTick,
            bufferCount,
            DurationSeconds * 1000f,
            fps,
            Snapshots,
            ArrivalSamples,
            ArrivalAverageMilliseconds,
            ArrivalP95Milliseconds,
            ArrivalMaximumMilliseconds,
            SameArrivalSnapshots,
            MaximumHostTickGap,
            RenderFrames,
            InterpolationFrames,
            ExtrapolationFrames,
            CappedExtrapolationFrames,
            MaximumExtrapolationMilliseconds,
            OldestHeldFrames,
            ZeroSpanFrames,
            MovingFrozenFrames,
            TeleportFrames,
            VisualStepAverageMetres * 100f,
            VisualStepMaximumMetres * 100f);
    }

    public string ToLargeStepLogLine(
        float now,
        int frame,
        uint entityIdentifier,
        int bufferCount,
        bool focused)
    {
        uint tickSpan = unchecked(LargeStepToTick - LargeStepFromTick);
        return string.Format(
            CultureInfo.InvariantCulture,
            "[rubber-banding][large-step] time={0:F3} frame={1} focused={2} " +
            "entity={3} buffer={4} count={5} maxStepCm={6:F2} " +
            "fromTick={7} toTick={8} tickSpan={9} receivedSpanMs={10:F1} " +
            "t={11:F3} renderOffsetMs={12:F1} teleport={13} " +
            "previous={14} rendered={15}",
            now,
            frame,
            focused ? 1 : 0,
            entityIdentifier,
            bufferCount,
            LargeStepFrames,
            LargeStepMaximumMetres * 100f,
            LargeStepFromTick,
            LargeStepToTick,
            tickSpan,
            LargeStepReceivedSpanMilliseconds,
            LargeStepInterpolationFactor,
            LargeStepRenderOffsetMilliseconds,
            LargeStepWasTeleport ? 1 : 0,
            LargeStepPreviousPosition.ToString("F3"),
            LargeStepRenderedPosition.ToString("F3"));
    }
}
