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
    public const float JumpVisualStepMetres = 0.10f;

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
    private RemoteRenderStepDetails _largeStep;
    private int _jumpStepFrames;
    private RemoteRenderStepDetails _jumpStep;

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
        float movingSpeedThreshold,
        float frameDeltaSeconds = 0f,
        double renderTickDelta = 0.0)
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

        Vector3 visualDelta = rendered.Position - previousRenderedPosition;
        float visualStep = visualDelta.magnitude;
        _visualStepSamples++;
        _visualStepTotalMetres += visualStep;
        if (visualStep > _visualStepMaximumMetres) _visualStepMaximumMetres = visualStep;

        if (visualStep >= LargeVisualStepMetres)
        {
            _largeStepFrames++;
            if (visualStep > _largeStep.TotalStepMetres)
                _largeStep = CaptureStep(
                    from, to, interpolationFactor, renderOffsetSeconds, rendered,
                    previousRenderedPosition, visualDelta, frameDeltaSeconds, renderTickDelta);
        }

        float verticalStep = Mathf.Abs(visualDelta.y);
        if (verticalStep >= JumpVisualStepMetres)
        {
            _jumpStepFrames++;
            if (verticalStep > _jumpStep.VerticalStepMetres)
                _jumpStep = CaptureStep(
                    from, to, interpolationFactor, renderOffsetSeconds, rendered,
                    previousRenderedPosition, visualDelta, frameDeltaSeconds, renderTickDelta);
        }

        Vector3 velocity = to.State.TotalVelocity;
        float horizontalSpeedSquared = velocity.x * velocity.x + velocity.z * velocity.z;
        if (horizontalSpeedSquared > movingSpeedThreshold * movingSpeedThreshold &&
            visualStep <= FrozenVisualStepMetres)
        {
            _movingFrozenFrames++;
        }
    }

    private static RemoteRenderStepDetails CaptureStep(
        in HostCharacterSnapshot from,
        in HostCharacterSnapshot to,
        float interpolationFactor,
        float renderOffsetSeconds,
        in HostCharacterState rendered,
        Vector3 previousRenderedPosition,
        Vector3 visualDelta,
        float frameDeltaSeconds,
        double renderTickDelta)
    {
        Vector3 sourceDelta = to.State.Position - from.State.Position;
        return new RemoteRenderStepDetails(
            visualDelta.magnitude,
            new Vector2(visualDelta.x, visualDelta.z).magnitude,
            Mathf.Abs(visualDelta.y),
            Mathf.Max(0f, frameDeltaSeconds) * 1000f,
            renderTickDelta,
            from.HostTick,
            to.HostTick,
            Mathf.Max(0f, to.ReceivedAt - from.ReceivedAt) * 1000f,
            interpolationFactor,
            renderOffsetSeconds * 1000f,
            new Vector2(sourceDelta.x, sourceDelta.z).magnitude,
            Mathf.Abs(sourceDelta.y),
            from.State.IsGrounded,
            to.State.IsGrounded,
            to.State.TotalVelocity,
            to.State.TotalVelocity.magnitude * Mathf.Max(0f, frameDeltaSeconds),
            previousRenderedPosition,
            rendered.Position,
            to.State.IsTeleport);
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
            _largeStep,
            _jumpStepFrames,
            _jumpStep);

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
        _largeStep = default;
        _jumpStepFrames = 0;
        _jumpStep = default;
    }
}

/// <summary>한 보고 구간에서 가장 큰 화면 이동 한 건의 원인 판별용 상세 값입니다.</summary>
public readonly struct RemoteRenderStepDetails
{
    public RemoteRenderStepDetails(
        float totalStepMetres,
        float horizontalStepMetres,
        float verticalStepMetres,
        float frameDeltaMilliseconds,
        double renderTickDelta,
        uint fromTick,
        uint toTick,
        float receivedSpanMilliseconds,
        float interpolationFactor,
        float renderOffsetMilliseconds,
        float sourceHorizontalMetres,
        float sourceVerticalMetres,
        bool fromGrounded,
        bool toGrounded,
        Vector3 velocity,
        float expectedVelocityTravelMetres,
        Vector3 previousPosition,
        Vector3 renderedPosition,
        bool wasTeleport)
    {
        TotalStepMetres = totalStepMetres;
        HorizontalStepMetres = horizontalStepMetres;
        VerticalStepMetres = verticalStepMetres;
        FrameDeltaMilliseconds = frameDeltaMilliseconds;
        RenderTickDelta = renderTickDelta;
        FromTick = fromTick;
        ToTick = toTick;
        ReceivedSpanMilliseconds = receivedSpanMilliseconds;
        InterpolationFactor = interpolationFactor;
        RenderOffsetMilliseconds = renderOffsetMilliseconds;
        SourceHorizontalMetres = sourceHorizontalMetres;
        SourceVerticalMetres = sourceVerticalMetres;
        FromGrounded = fromGrounded;
        ToGrounded = toGrounded;
        Velocity = velocity;
        ExpectedVelocityTravelMetres = expectedVelocityTravelMetres;
        PreviousPosition = previousPosition;
        RenderedPosition = renderedPosition;
        WasTeleport = wasTeleport;
    }

    public float TotalStepMetres { get; }
    public float HorizontalStepMetres { get; }
    public float VerticalStepMetres { get; }
    public float FrameDeltaMilliseconds { get; }
    public double RenderTickDelta { get; }
    public uint FromTick { get; }
    public uint ToTick { get; }
    public float ReceivedSpanMilliseconds { get; }
    public float InterpolationFactor { get; }
    public float RenderOffsetMilliseconds { get; }
    public float SourceHorizontalMetres { get; }
    public float SourceVerticalMetres { get; }
    public bool FromGrounded { get; }
    public bool ToGrounded { get; }
    public Vector3 Velocity { get; }
    public float ExpectedVelocityTravelMetres { get; }
    public Vector3 PreviousPosition { get; }
    public Vector3 RenderedPosition { get; }
    public bool WasTeleport { get; }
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
        RemoteRenderStepDetails largeStep,
        int jumpStepFrames,
        RemoteRenderStepDetails jumpStep)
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
        LargeStep = largeStep;
        JumpStepFrames = jumpStepFrames;
        JumpStep = jumpStep;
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
    public RemoteRenderStepDetails LargeStep { get; }
    public float LargeStepMaximumMetres => LargeStep.TotalStepMetres;
    public uint LargeStepFromTick => LargeStep.FromTick;
    public uint LargeStepToTick => LargeStep.ToTick;
    public float LargeStepReceivedSpanMilliseconds => LargeStep.ReceivedSpanMilliseconds;
    public float LargeStepInterpolationFactor => LargeStep.InterpolationFactor;
    public float LargeStepRenderOffsetMilliseconds => LargeStep.RenderOffsetMilliseconds;
    public Vector3 LargeStepPreviousPosition => LargeStep.PreviousPosition;
    public Vector3 LargeStepRenderedPosition => LargeStep.RenderedPosition;
    public bool LargeStepWasTeleport => LargeStep.WasTeleport;
    public int JumpStepFrames { get; }
    public RemoteRenderStepDetails JumpStep { get; }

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
        return ToStepLogLine(
            "large-step", "maxStepCm", LargeStepFrames, LargeStep,
            now, frame, entityIdentifier, bufferCount, focused);
    }

    public string ToJumpStepLogLine(
        float now,
        int frame,
        uint entityIdentifier,
        int bufferCount,
        bool focused)
    {
        return ToStepLogLine(
            "jump-step", "maxVerticalCm", JumpStepFrames, JumpStep,
            now, frame, entityIdentifier, bufferCount, focused);
    }

    private static string ToStepLogLine(
        string tag,
        string maximumLabel,
        int count,
        in RemoteRenderStepDetails step,
        float now,
        int frame,
        uint entityIdentifier,
        int bufferCount,
        bool focused)
    {
        uint tickSpan = unchecked(step.ToTick - step.FromTick);
        float maximum = tag == "jump-step" ? step.VerticalStepMetres : step.TotalStepMetres;
        return string.Format(
            CultureInfo.InvariantCulture,
            "[rubber-banding][{0}] time={1:F3} frame={2} focused={3} " +
            "entity={4} buffer={5} count={6} {7}={8:F2} " +
            "horizontalCm={9:F2} verticalCm={10:F2} frameDeltaMs={11:F1} " +
            "renderTickDelta={12:F3} fromTick={13} toTick={14} tickSpan={15} " +
            "receivedSpanMs={16:F1} t={17:F3} renderOffsetMs={18:F1} " +
            "sourceHorizontalCm={19:F2} sourceVerticalCm={20:F2} " +
            "fromGrounded={21} toGrounded={22} velocity={23} expectedTravelCm={24:F2} " +
            "teleport={25} previous={26} rendered={27}",
            tag,
            now,
            frame,
            focused ? 1 : 0,
            entityIdentifier,
            bufferCount,
            count,
            maximumLabel,
            maximum * 100f,
            step.HorizontalStepMetres * 100f,
            step.VerticalStepMetres * 100f,
            step.FrameDeltaMilliseconds,
            step.RenderTickDelta,
            step.FromTick,
            step.ToTick,
            tickSpan,
            step.ReceivedSpanMilliseconds,
            step.InterpolationFactor,
            step.RenderOffsetMilliseconds,
            step.SourceHorizontalMetres * 100f,
            step.SourceVerticalMetres * 100f,
            step.FromGrounded ? 1 : 0,
            step.ToGrounded ? 1 : 0,
            step.Velocity.ToString("F3"),
            step.ExpectedVelocityTravelMetres * 100f,
            step.WasTeleport ? 1 : 0,
            step.PreviousPosition.ToString("F3"),
            step.RenderedPosition.ToString("F3"));
    }
}
