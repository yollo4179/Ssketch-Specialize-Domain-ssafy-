using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 호스트가 직접 시뮬레이션하는 게스트의 <b>표시 위치만</b> 최근 두 권위 tick 사이에서
/// 보간합니다. 권위 root, CharacterController, 입력, snapshot 및 판정 값은 바꾸지 않습니다.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="CharacterRig.VisualRoot"/>는 무기 소켓과 권위 yaw의 근거이기도 하므로 평소에
/// 보간 위치를 남겨 두면 안 됩니다. SRP 카메라가 렌더링을 시작할 때만 표시 위치를 적용하고,
/// 렌더가 끝나면 즉시 원래 권위 위치로 복원합니다.
/// </para>
/// <para>
/// 실험 기능이며 기본값은 OFF입니다. 호스트 Player에
/// <c>-enable-host-authority-guest-visual-interpolation</c>을 전달하면 보간과 저비용 측정을 함께
/// 켭니다. OFF 기준 측정만 필요하면 <c>-measure-host-authority-guest-visual</c>을 사용합니다.
/// </para>
/// </remarks>
[DefaultExecutionOrder(11000)]
[DisallowMultipleComponent]
public sealed class HostAuthorityGuestVisualInterpolator : MonoBehaviour
{
    private const double DiagnosticsIntervalSeconds = 1d;
    private const float MovingSpeedThreshold = 0.05f;
    private const float FrozenVisualStepMeters = 0.001f;

    public const string EnableArgument =
        "-enable-host-authority-guest-visual-interpolation";
    public const string MeasureArgument =
        "-measure-host-authority-guest-visual";

    private readonly HostAuthorityVisualPositionHistory _history = new();
    private readonly List<float> _frameMilliseconds = new(256);
    private readonly List<float> _visualSpeeds = new(256);
    private readonly List<float> _lagMilliseconds = new(256);

    private HostAuthoritativeCharacter _actor;
    private Transform _visualRoot;
    private float _fixedDeltaTime = HostWorldSimulation.DefaultFixedDeltaTime;
    private Vector3 _authoritativeVisualPosition;
    private float _renderAlpha;
    private int _activeRenderCount;
    private bool _configured;
    private bool _callbacksAttached;
    private bool _interpolationEnabled;
    private uint _capturedStateRevision;

    private int _lastMeasuredFrame = -1;
    private bool _hasLastRenderedPosition;
    private Vector3 _lastRenderedPosition;
    private double _lastRenderedAt;
    private double _diagnosticsWindowStartedAt;
    private int _renderFrameSamples;
    private int _movingFrameSamples;
    private int _frozenMovingFrames;
    private double _frameMillisecondsTotal;
    private double _visualSpeedTotal;
    private double _visualSpeedSquaredTotal;
    private double _authoritySpeedTotal;
    private double _latestRootLagCentimetersTotal;
    private double _lagCentimetersTotal;

    public bool IsConfigured => _configured;
    public bool IsApplyingRenderPosition => _activeRenderCount > 0;
    public bool InterpolationEnabled => _interpolationEnabled;

    public static bool IsEnabledFromArguments(IReadOnlyList<string> arguments)
    {
        return ContainsArgument(arguments, EnableArgument);
    }

    public static bool IsMeasurementEnabledFromArguments(IReadOnlyList<string> arguments)
    {
        return IsEnabledFromArguments(arguments) || ContainsArgument(arguments, MeasureArgument);
    }

    private static bool ContainsArgument(IReadOnlyList<string> arguments, string expected)
    {
        if (arguments == null) return false;

        for (int index = 0; index < arguments.Count; index++)
        {
            if (string.Equals(
                    arguments[index],
                    expected,
                    StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public void Configure(
        HostAuthoritativeCharacter actor,
        Transform visualRoot,
        float fixedDeltaTime,
        bool interpolationEnabled = true)
    {
        if (actor == null) throw new ArgumentNullException(nameof(actor));
        if (visualRoot == null) throw new ArgumentNullException(nameof(visualRoot));
        if (visualRoot == actor.transform)
        {
            throw new InvalidOperationException(
                "권위 물리 root 자체에는 표시 보간을 적용할 수 없습니다.");
        }
        if (fixedDeltaTime <= 0f || float.IsNaN(fixedDeltaTime) || float.IsInfinity(fixedDeltaTime))
            throw new ArgumentOutOfRangeException(nameof(fixedDeltaTime));

        RestoreAllRenderApplications();
        _actor = actor;
        _visualRoot = visualRoot;
        _fixedDeltaTime = fixedDeltaTime;
        _interpolationEnabled = interpolationEnabled;
        _capturedStateRevision = _actor.StateRevision;
        _history.Reset(_visualRoot.position, _actor.StateRevision);
        ResetMeasurementContinuity();
        ResetDiagnosticsWindow(Time.realtimeSinceStartupAsDouble);
        _configured = true;
        AttachRenderCallbacks();
    }

    /// <summary>
    /// HostWorldRunner보다 늦은 FixedUpdate에서 이번 권위 tick의 표시 위치를 보관합니다.
    /// catch-up으로 FixedUpdate가 여러 번 실행되면 완료 tick마다 한 번씩 호출됩니다.
    /// </summary>
    public void CaptureAuthoritativeTick()
    {
        if (!_configured || _actor == null || _visualRoot == null) return;

        // 정상 수명에서는 렌더 callback이 먼저 복원됩니다. 예외적인 카메라 중단에서도
        // 다음 권위 tick이 보간 위치를 입력·판정에 읽지 않도록 방어적으로 복원합니다.
        RestoreAllRenderApplications();
        uint stateRevision = _actor.StateRevision;
        _history.Push(_visualRoot.position, stateRevision);
        if (stateRevision != _capturedStateRevision)
        {
            _capturedStateRevision = stateRevision;
            ResetMeasurementContinuity();
        }
    }

    /// <summary>테스트와 렌더 callback이 공유하는 표시 전용 적용 경계입니다.</summary>
    public void ApplyVisualPositionForRender(float alpha)
    {
        if (!_configured || _visualRoot == null) return;

        if (_activeRenderCount == 0)
        {
            _authoritativeVisualPosition = _visualRoot.position;
            _renderAlpha = Mathf.Clamp01(alpha);
            if (_interpolationEnabled)
                _visualRoot.position = _history.Sample(_renderAlpha);
        }

        _activeRenderCount++;
    }

    /// <summary>렌더 직전에만 적용한 위치를 권위 위치로 되돌립니다.</summary>
    public void RestoreAuthoritativeVisualPosition()
    {
        if (_activeRenderCount <= 0) return;

        _activeRenderCount--;
        if (_activeRenderCount == 0 && _visualRoot != null)
            _visualRoot.position = _authoritativeVisualPosition;
    }

    public static float CalculateFixedStepAlpha(
        double renderTime,
        double lastFixedTime,
        float fixedDeltaTime)
    {
        if (fixedDeltaTime <= 0f || float.IsNaN(fixedDeltaTime) || float.IsInfinity(fixedDeltaTime))
            return 1f;

        return Mathf.Clamp01((float)((renderTime - lastFixedTime) / fixedDeltaTime));
    }

    private void OnEnable()
    {
        if (_configured) AttachRenderCallbacks();
    }

    private void FixedUpdate()
    {
        CaptureAuthoritativeTick();
    }

    private void OnDisable()
    {
        RestoreAllRenderApplications();
        DetachRenderCallbacks();
    }

    private void OnDestroy()
    {
        RestoreAllRenderApplications();
        DetachRenderCallbacks();
    }

    private void AttachRenderCallbacks()
    {
        if (_callbacksAttached || !isActiveAndEnabled) return;
        RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
        RenderPipelineManager.endCameraRendering += OnEndCameraRendering;
        _callbacksAttached = true;
    }

    private void DetachRenderCallbacks()
    {
        if (!_callbacksAttached) return;
        RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
        RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
        _callbacksAttached = false;
    }

    private void OnBeginCameraRendering(ScriptableRenderContext context, Camera camera)
    {
        if (!_configured) return;

        float alpha = CalculateFixedStepAlpha(
            Time.timeAsDouble,
            Time.fixedTimeAsDouble,
            _fixedDeltaTime);
        ApplyVisualPositionForRender(alpha);
    }

    private void OnEndCameraRendering(ScriptableRenderContext context, Camera camera)
    {
        if (_configured && camera != null && camera.cameraType == CameraType.Game)
            ObserveRenderedPosition();

        RestoreAuthoritativeVisualPosition();
    }

    private void ObserveRenderedPosition()
    {
        int frame = Time.frameCount;
        if (frame == _lastMeasuredFrame || _visualRoot == null || _actor == null) return;
        _lastMeasuredFrame = frame;

        double now = Time.realtimeSinceStartupAsDouble;
        Vector3 rendered = _visualRoot.position;
        if (!_hasLastRenderedPosition)
        {
            _hasLastRenderedPosition = true;
            _lastRenderedPosition = rendered;
            _lastRenderedAt = now;
            if (_diagnosticsWindowStartedAt <= 0d) ResetDiagnosticsWindow(now);
            return;
        }

        double frameSeconds = now - _lastRenderedAt;
        if (frameSeconds <= 0d)
        {
            _lastRenderedPosition = rendered;
            _lastRenderedAt = now;
            return;
        }

        float frameMs = (float)(frameSeconds * 1000d);
        float visualStep = Vector3.Distance(_lastRenderedPosition, rendered);
        float authoritySpeed = _history.CurrentSpeed(_fixedDeltaTime);

        _renderFrameSamples++;
        _frameMillisecondsTotal += frameMs;
        _frameMilliseconds.Add(frameMs);

        if (authoritySpeed >= MovingSpeedThreshold)
        {
            float visualSpeed = visualStep / (float)frameSeconds;
            float latestRootLagCentimeters =
                Vector3.Distance(rendered, _authoritativeVisualPosition) * 100f;
            Vector3 estimatedRenderTimeAuthority =
                _history.EstimateRenderTimePosition(_renderAlpha);
            float lagCentimeters =
                Vector3.Distance(rendered, estimatedRenderTimeAuthority) * 100f;
            float lagMs = lagCentimeters <= 0f
                ? 0f
                : lagCentimeters / (authoritySpeed * 100f) * 1000f;

            _movingFrameSamples++;
            if (visualStep <= FrozenVisualStepMeters) _frozenMovingFrames++;
            _visualSpeedTotal += visualSpeed;
            _visualSpeedSquaredTotal += visualSpeed * visualSpeed;
            _authoritySpeedTotal += authoritySpeed;
            _latestRootLagCentimetersTotal += latestRootLagCentimeters;
            _lagCentimetersTotal += lagCentimeters;
            _visualSpeeds.Add(visualSpeed);
            _lagMilliseconds.Add(lagMs);
        }

        _lastRenderedPosition = rendered;
        _lastRenderedAt = now;

        if (now - _diagnosticsWindowStartedAt >= DiagnosticsIntervalSeconds)
        {
            LogDiagnostics(now);
            ResetDiagnosticsWindow(now);
        }
    }

    private void LogDiagnostics(double now)
    {
        double windowSeconds = Math.Max(0d, now - _diagnosticsWindowStartedAt);
        double frameAverage = _renderFrameSamples > 0
            ? _frameMillisecondsTotal / _renderFrameSamples
            : 0d;
        double visualSpeedAverage = _movingFrameSamples > 0
            ? _visualSpeedTotal / _movingFrameSamples
            : 0d;
        double visualSpeedVariance = _movingFrameSamples > 0
            ? Math.Max(
                0d,
                _visualSpeedSquaredTotal / _movingFrameSamples -
                visualSpeedAverage * visualSpeedAverage)
            : 0d;
        double visualSpeedStandardDeviation = Math.Sqrt(visualSpeedVariance);
        double visualSpeedCoefficientOfVariation = visualSpeedAverage > 0.0001d
            ? visualSpeedStandardDeviation / visualSpeedAverage * 100d
            : 0d;
        double authoritySpeedAverage = _movingFrameSamples > 0
            ? _authoritySpeedTotal / _movingFrameSamples
            : 0d;
        double lagCentimetersAverage = _movingFrameSamples > 0
            ? _lagCentimetersTotal / _movingFrameSamples
            : 0d;
        double latestRootLagCentimetersAverage = _movingFrameSamples > 0
            ? _latestRootLagCentimetersTotal / _movingFrameSamples
            : 0d;
        double frozenPercent = _movingFrameSamples > 0
            ? _frozenMovingFrames * 100d / _movingFrameSamples
            : 0d;

        LogPrinter.LogNoStacktrace(
            LogTag.RubberBanding,
            $"[rubber-banding][host-authority-visual] " +
            $"time={now:F3} entity={_actor.EntityIdentifier} " +
            $"enabled={(_interpolationEnabled ? 1 : 0)} windowMs={windowSeconds * 1000d:F1} " +
            $"renderFrames={_renderFrameSamples} " +
            $"frameMsAvg={frameAverage:F3} frameMsP95={Percentile95(_frameMilliseconds):F3} " +
            $"frameMsMax={Maximum(_frameMilliseconds):F3} " +
            $"movingFrames={_movingFrameSamples} frozenFrames={_frozenMovingFrames} " +
            $"frozenPct={frozenPercent:F3} " +
            $"visualSpeedAvg={visualSpeedAverage:F3} " +
            $"visualSpeedStdDev={visualSpeedStandardDeviation:F3} " +
            $"visualSpeedCvPct={visualSpeedCoefficientOfVariation:F3} " +
            $"visualSpeedP95={Percentile95(_visualSpeeds):F3} " +
            $"authoritySpeedAvg={authoritySpeedAverage:F3} " +
            $"latestRootLagCmAvg={latestRootLagCentimetersAverage:F3} " +
            $"estimatedRenderLagCmAvg={lagCentimetersAverage:F3} " +
            $"estimatedDisplayDelayMsP95={Percentile95(_lagMilliseconds):F3} " +
            $"estimatedDisplayDelayMsMax={Maximum(_lagMilliseconds):F3}",
            this);
    }

    private void ResetMeasurementContinuity()
    {
        _lastMeasuredFrame = -1;
        _hasLastRenderedPosition = false;
        _lastRenderedPosition = Vector3.zero;
        _lastRenderedAt = 0d;
    }

    private void ResetDiagnosticsWindow(double now)
    {
        _diagnosticsWindowStartedAt = now;
        _renderFrameSamples = 0;
        _movingFrameSamples = 0;
        _frozenMovingFrames = 0;
        _frameMillisecondsTotal = 0d;
        _visualSpeedTotal = 0d;
        _visualSpeedSquaredTotal = 0d;
        _authoritySpeedTotal = 0d;
        _latestRootLagCentimetersTotal = 0d;
        _lagCentimetersTotal = 0d;
        _frameMilliseconds.Clear();
        _visualSpeeds.Clear();
        _lagMilliseconds.Clear();
    }

    private static float Percentile95(List<float> samples)
    {
        if (samples == null || samples.Count == 0) return 0f;
        samples.Sort();
        int index = Mathf.Clamp(
            Mathf.CeilToInt(samples.Count * 0.95f) - 1,
            0,
            samples.Count - 1);
        return samples[index];
    }

    private static float Maximum(List<float> samples)
    {
        if (samples == null || samples.Count == 0) return 0f;
        float maximum = samples[0];
        for (int index = 1; index < samples.Count; index++)
            maximum = Mathf.Max(maximum, samples[index]);
        return maximum;
    }

    private void RestoreAllRenderApplications()
    {
        if (_activeRenderCount <= 0) return;

        _activeRenderCount = 1;
        RestoreAuthoritativeVisualPosition();
    }
}

/// <summary>최근 두 권위 tick의 표시 위치를 보관하는 순수 상태입니다.</summary>
public sealed class HostAuthorityVisualPositionHistory
{
    private Vector3 _previous;
    private Vector3 _current;
    private uint _stateRevision;
    private bool _hasState;

    public Vector3 Previous => _previous;
    public Vector3 Current => _current;

    public float CurrentSpeed(float fixedDeltaTime)
    {
        if (!_hasState || fixedDeltaTime <= 0f) return 0f;
        return Vector3.Distance(_previous, _current) / fixedDeltaTime;
    }

    /// <summary>
    /// 일정 속도라는 전제에서 마지막 완료 tick 이후 현재 렌더 시각의 권위 위치를 추정합니다.
    /// 표시 지연 계산은 카메라 고정·평지 직선·가속 종료 구간에서만 사용해야 합니다.
    /// </summary>
    public Vector3 EstimateRenderTimePosition(float alpha)
    {
        if (!_hasState) return Vector3.zero;
        return _current + (_current - _previous) * Mathf.Clamp01(alpha);
    }

    public void Reset(Vector3 position, uint stateRevision)
    {
        _previous = position;
        _current = position;
        _stateRevision = stateRevision;
        _hasState = true;
    }

    public void Push(Vector3 position, uint stateRevision)
    {
        if (!_hasState || stateRevision != _stateRevision)
        {
            Reset(position, stateRevision);
            return;
        }

        _previous = _current;
        _current = position;
    }

    public Vector3 Sample(float alpha)
    {
        if (!_hasState) return Vector3.zero;
        return Vector3.Lerp(_previous, _current, Mathf.Clamp01(alpha));
    }
}
