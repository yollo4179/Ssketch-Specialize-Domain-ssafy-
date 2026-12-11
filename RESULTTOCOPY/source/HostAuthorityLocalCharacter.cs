using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 내 캐릭터를 <b>예측하고 재조정</b>합니다 (표준안의 LocalPredicted 전략).
/// </summary>
/// <remarks>
/// 하는 일은 셋입니다.
/// <list type="number">
/// <item>이번 프레임의 조작을 월드 기준 입력으로 바꿔 올린다.</item>
/// <item>그 입력을 지금 바로 내 모터에 적용해 화면을 먼저 움직인다(예측).</item>
/// <item>호스트의 확정 상태가 오면 그 시점으로 되돌리고 아직 확정되지 않은 입력을 다시
///       실행한다(재조정).</item>
/// </list>
///
/// <b>재조정 결과를 화면에 그대로 꽂지 않습니다.</b> 되돌림이 몇 cm라도 매 스냅샷마다
/// 일어나면 캐릭터가 잘게 떨립니다. 물리 위치는 즉시 고치되, 눈에 보이는 모델은
/// <c>이전 표시 위치 - 재예측 위치</c> 만큼의 offset을 두고 시간을 들여 0으로 줄입니다.
/// 표준안이 "과거 확정 위치로 PhysicsRoot를 Lerp하지 말라"고 한 것이 이 구분입니다.
/// </remarks>
[DisallowMultipleComponent]
public sealed class HostAuthorityLocalCharacter : MonoBehaviour
{
    /// <summary>
    /// 이 거리보다 크게 어긋나면 보정 offset을 두지 않고 즉시 붙입니다.
    /// </summary>
    /// <remarks>
    /// 리스폰이나 순간이동을 부드럽게 이으려 하면 캐릭터가 맵을 가로질러 미끄러집니다.
    /// </remarks>
    private const float SnapDistance = 3f;

    /// <summary>이 거리 안의 차이는 재조정하지 않습니다.</summary>
    /// <remarks>
    /// 부동소수 오차와 PhysX 플랫폼 차이로 몇 mm는 항상 어긋납니다. 그때마다 되돌리면
    /// 이득 없이 떨림만 생깁니다.
    /// </remarks>
    private const float ReconcileThreshold = 0.02f;

    /// <summary>보정 offset이 0으로 줄어드는 데 걸리는 시간(초)입니다.</summary>
    private const float VisualCorrectionSeconds = 0.15f;

    private const float DiagnosticsIntervalSeconds = 1f;

    private IHostAuthoritySession _session;
    private IPlayerInputStream _input;
    private IWorldSnapshotService _snapshots;
    private PlayerInputReader _inputReader;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private readonly TestInputController _testInput = new();
    private bool _testInputAvailable;
    private Func<uint> _testHostTickSource;
#endif
    private CharacterController _controller;
    private Transform _visualRoot;
    private CharacterRig _rig;
    private Transform _cameraTransform;
    private PredictiveCharacterMotor _motor;
    private CharacterModeSelector _modeSelector;

    /// <summary>
    /// 이번 프레임에 맨손 공격을 <b>실제로 보냈는지</b>입니다.
    /// </summary>
    /// <remarks>
    /// 입력을 만드는 쪽과 모션을 재생하는 쪽이 같은 프레임에 돌지만 순서가 정해져
    /// 있습니다(CreateSample 먼저, ApplyLocalAnimation 나중). 두 곳이 각자
    /// <c>CanBasicAttack</c>을 다시 물으면, 앞쪽이 쿨타임을 걸어 둔 탓에 뒤쪽이 늘
    /// false 를 받아 <b>내 펀치 모션만 사라집니다</b>. 판단은 한 번만 하고 결과를
    /// 넘깁니다.
    /// </remarks>
    private bool _bareHandFiredThisFrame;
    private PlayerAnimatorDriver _animator;
    private StunnableActor _stunnable;
    private Func<bool> _isLocalAuthorityHost;
    private bool _wasAnimationGrounded = true;

    /// <summary>화면에 보이는 모델과 물리 위치의 차이입니다. 시간이 지나면 0이 됩니다.</summary>
    private Vector3 _visualOffset;
    private float _visualOffsetRemaining;
    private int _lastPresentationFrame = -1;

    private bool _configured;

    /// <summary>
    /// 호스트 권위가 켜져 있는 동안 멈춰 둘 부품들입니다.
    /// </summary>
    /// <remarks>
    /// 표준안 금지사항입니다 — 구형 좌표 업로드(3003)와 새 입력 업로드(2000)를 함께
    /// 활성화하지 않습니다. 오프라인 조작기도 마찬가지입니다. 켜 둔 채로 두면 캐릭터가
    /// 예측과 오프라인 조작 양쪽으로 움직여 <b>두 배 속도로</b> 갑니다.
    /// </remarks>
    private Behaviour[] _suspendedWhileSimulating = Array.Empty<Behaviour>();
    private bool _suspended;

    /// <summary>상호작용 잠금(이젤 그리기 등)으로 이동을 막아 둔 상태입니다.</summary>
    private bool _movementEnabled = true;

    private float _diagnosticsWindowStartedAt;
    private int _diagnosticsUpdateCalls;
    private int _diagnosticsFixedUpdateCalls;
    private int _diagnosticsCommandsRecorded;
    private int _diagnosticsPredictionSteps;
    private int _diagnosticsNoCommandUpdates;
    private int _diagnosticsLastInputTicksClamped;
    private PlayerInputSample _diagnosticsLatestSample;

    /// <summary>
    /// 호스트 권위 세션이라 <c>OfflinePlayerController</c>를 꺼 둔 상태인지입니다.
    ///
    /// 이 동안에는 그 컨트롤러의 <c>enabled</c>를 밖에서 만지면 안 됩니다. 켜는 순간
    /// 권위 경로와 <b>동시에</b> 캐릭터를 움직여 이동속도가 두 배가 됩니다.
    /// </summary>
    public bool IsSuspendingLocalControl => _suspended;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    internal void BindTestHostTickSource(Func<uint> hostTickSource) =>
        _testHostTickSource = hostTickSource;
#endif

    /// <summary>
    /// 이동 잠금을 겁니다. 컨트롤러를 끄지 않고 입력만 중립으로 만듭니다 — 잠긴 동안에도
    /// 호스트에는 tick이 계속 올라가야 예측이 어긋나지 않습니다.
    /// </summary>
    public void SetMovementEnabled(bool enabled)
    {
        _movementEnabled = enabled;
        if (!enabled)
            _input?.CancelPendingEdges();
    }

    /// <summary>
    /// 서버가 확정한 그림 Holder 상태를 로컬 예측에 즉시 반영합니다. 다음 snapshot을
    /// 기다렸다가 감속하면 집기 직후 잠깐 정상 속도로 달린 뒤 되감기므로, 같은 확정
    /// 오브젝트 상태를 예측 모터에도 먼저 적용합니다.
    /// </summary>
    public void SetCarrying(bool carrying)
    {
        if (!_configured || _motor == null) return;

        // <b>호스트는 이 예측 모터를 쓰지 않습니다.</b> 스텝은 게스트에서만 돕니다
        // (<c>Update</c> 의 <c>!_isLocalAuthorityHost()</c> 가드). 그래서 호스트의
        // <c>_motor.State.Position</c> 은 <b>입장 당시 스폰 좌표에 멈춰 있습니다</b> —
        // 0번 슬롯이면 (3, 0, 0), 곧 마을 한가운데입니다.
        //
        // 그 상태를 그대로 <c>Restore</c> 하면 <c>PredictiveCharacterMotor</c> 가
        // <c>_transform.position = state.Position</c> 으로 좌표를 직접 덮어써,
        // <b>그림을 집거나 놓을 때마다 호스트가 마을 중앙으로 끌려갔습니다.</b>
        // 손에 든 그림이 따라가 "그림이 순간이동한다"로 보였습니다.
        //
        // 호스트의 운반 감속은 이미 <c>HostAuthorityWorldBridge.SetActorCarrying</c> 이
        // 권위 actor 에 걸어 둡니다(<c>InGameEntryPoint.ApplyCarryingPose</c> 가 이보다
        // 먼저 부릅니다). 여기서 할 일이 없습니다 — 형제 메서드
        // <see cref="OnLocalStateConfirmed"/> 가 같은 이유로 같은 자리에서 돌아섭니다.
        if (_isLocalAuthorityHost()) return;

        HostCharacterState state = _motor.State;
        float moveSpeedRate = carrying
            ? PaintingLedger.CarryMoveSpeedRateBp / 10000f
            : 1f;
        if (state.IsCarrying == carrying &&
            Mathf.Approximately(state.MoveSpeedRate, moveSpeedRate))
        {
            return;
        }

        HostCharacterFlags flags = carrying
            ? state.Flags | HostCharacterFlags.Carrying
            : state.Flags & ~HostCharacterFlags.Carrying;

        _motor.Restore(new HostCharacterState(
            state.Position, state.Yaw, state.MotorVelocity, state.ExternalVelocity,
            flags, state.MovementMode, moveSpeedRate, state.StunUntilTick,
            state.NextJumpTick, state.StateRevision, state.LastResolvedInputTick,
            state.LastEffectIdentifier, state.CarriedPaintingEntityIdentifier));
    }

    /// <summary>마지막으로 예측한 상태입니다. 진단 HUD가 읽습니다.</summary>
    public HostCharacterState PredictedState => _motor?.State ?? default;

    /// <summary>마지막 재조정에서 되돌린 거리(m)입니다. 0에 가까울수록 예측이 맞은 것입니다.</summary>
    public float LastCorrectionDistance { get; private set; }

    /// <summary>재조정 횟수입니다.</summary>
    public int ReconcileCount { get; private set; }

    /// <summary>
    /// 카메라가 물리 root가 아니라 화면에 표시되는 캐릭터와 같은 위치를 따라가기 위한
    /// 월드 오프셋입니다. 호출 순서와 무관하게 해당 렌더 프레임의 표시 보정을 먼저
    /// 계산하므로, 카메라와 외형이 서로 다른 reconcile 위치를 읽지 않습니다.
    /// </summary>
    public Vector3 GetPresentationOffset()
    {
        UpdatePresentationForCurrentFrame();
        return _visualOffset;
    }

    /// <summary>
    /// 조립합니다.
    /// </summary>
    /// <param name="cameraTransform">
    /// 이동 입력의 기준축입니다. 화면에서 W가 가리키는 방향이 곧 캐릭터가 가야 할
    /// 월드 방향이므로, 카메라 기준 입력을 <b>여기서</b> 월드로 바꿉니다 — 호스트는
    /// 이 클라이언트의 카메라가 어디를 보는지 모릅니다.
    /// </param>
    public void Configure(
        IHostAuthoritySession session,
        IPlayerInputStream input,
        IWorldSnapshotService snapshots,
        CharacterController controller,
        Transform visualRoot,
        Transform cameraTransform,
        PlayerMovementConfig movementConfig,
        PlayerAnimatorDriver animator,
        PlayerInputReader inputReader,
        Func<bool> isLocalAuthorityHost,
        params Behaviour[] suspendedWhileSimulating)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _input = input ?? throw new ArgumentNullException(nameof(input));
        _snapshots = snapshots ?? throw new ArgumentNullException(nameof(snapshots));
        _visualRoot = visualRoot ? visualRoot : throw new ArgumentNullException(nameof(visualRoot));
        _cameraTransform = cameraTransform
            ? cameraTransform
            : throw new ArgumentNullException(nameof(cameraTransform));
        _inputReader = inputReader ? inputReader : throw new ArgumentNullException(nameof(inputReader));
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        _testInputAvailable = SceneManager.GetActiveScene().name == SceneCatalog.GetSceneName(eSceneId.InGame);
#endif
        _controller = controller ? controller : throw new ArgumentNullException(nameof(controller));
        _animator = animator ? animator : throw new ArgumentNullException(nameof(animator));
        _stunnable = GetComponent<StunnableActor>();
        _isLocalAuthorityHost = isLocalAuthorityHost ?? (() => false);
        _wasAnimationGrounded = true;

        _motor = new PredictiveCharacterMotor(controller, movementConfig);
        _motor.Restore(new HostCharacterState(
            transform.position, visualRoot.eulerAngles.y,
            Vector3.zero, Vector3.zero,
            HostCharacterFlags.Grounded, HostMovementMode.Normal, 1f,
            0u, 0u, 0u, 0u, 0u, 0u));

        _suspendedWhileSimulating = suspendedWhileSimulating ?? Array.Empty<Behaviour>();

        _snapshots.LocalStateConfirmed += OnLocalStateConfirmed;
        _session.Started += OnSimulationStarted;
        _session.Ended += OnSimulationEnded;
        ResetDiagnosticsWindow(Time.unscaledTime);
        _diagnosticsLastInputTicksClamped = _session.Diagnostics.InputTicksClamped;
        _configured = true;

        // 이미 시작된 뒤에 붙었을 수도 있습니다(씬 재진입).
        if (_session.IsSimulating) OnSimulationStarted();
    }

    private void OnDestroy()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        _testInput.Stop();
#endif
        if (_snapshots != null) _snapshots.LocalStateConfirmed -= OnLocalStateConfirmed;
        if (_session != null)
        {
            _session.Started -= OnSimulationStarted;
            _session.Ended -= OnSimulationEnded;
        }

        // 붙어 있는 동안 멈춰 둔 부품은 반드시 되살립니다. 이 컴포넌트가 사라졌는데
        // 조작기가 꺼진 채로 남으면 캐릭터가 영영 움직이지 않습니다.
        SetSuspended(false);
    }

    /// <summary>
    /// 권위를 호스트로 넘깁니다. 로컬 조작기와 구형 좌표 업로드를 멈춥니다.
    /// </summary>
    private void OnSimulationStarted() => SetSuspended(true);

    /// <summary>
    /// 권위를 되돌립니다. 호스트가 사라진 뒤에도 캐릭터가 움직여야 합니다.
    /// </summary>
    private void OnSimulationEnded(SimulationEndReason reason)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        _testInput.Stop();
#endif
        SetSuspended(false);
    }

    /// <summary>
    /// 호스트 교체 seed를 권위 물리 root에 적용한 직후 로컬 예측과 표시 보정도 같은
    /// 기준으로 맞춥니다. 이 메서드 자체는 시뮬레이션 tick을 진행하지 않습니다.
    /// </summary>
    public void ResetForAuthorityRestore(Vector3 position, float yawDegrees)
    {
        if (!_configured || _motor == null) return;

        _motor.Restore(new HostCharacterState(
            position,
            yawDegrees,
            Vector3.zero,
            Vector3.zero,
            HostCharacterFlags.Grounded,
            HostMovementMode.Normal,
            1f,
            0u,
            0u,
            0u,
            0u,
            0u,
            0u));
        _visualOffset = Vector3.zero;
        _visualOffsetRemaining = 0f;
        LastCorrectionDistance = 0f;
        ApplyYaw(yawDegrees);
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus)
            _input?.CancelPendingEdges();
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        if (pauseStatus)
            _input?.CancelPendingEdges();
    }

    private void SetSuspended(bool suspended)
    {
        if (_suspended == suspended) return;
        _suspended = suspended;

        for (int i = 0; i < _suspendedWhileSimulating.Length; i++)
        {
            Behaviour behaviour = _suspendedWhileSimulating[i];
            if (behaviour != null) behaviour.enabled = !suspended;
        }
    }

    private void Update()
    {
        if (!_configured) return;

        // 시뮬레이션 밖에서는 아무것도 하지 않습니다. 오프라인 테스트에서는 기존
        // 상태 머신이 캐릭터를 움직이고 있으므로, 여기서 같이 움직이면 두 배로 갑니다.
        if (!_session.IsSimulating) return;

        _diagnosticsUpdateCalls++;

        PlayerInputFrame frame = _inputReader.ReadFrame();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (_testInputAvailable)
        {
            uint testHostTick = _testHostTickSource != null
                ? _testHostTickSource()
                : _session.EstimatedHostTick;
            frame = _testInput.Apply(
                frame, testHostTick, _session.SimulationHz,
                _movementEnabled && !PlayerActionGate.IsUIBlocking && !PlayerActionGate.IsMovementBound &&
                !PlayerActionGate.IsCutscenePlaying && (_stunnable == null || !_stunnable.IsIncapacitated));
        }
#endif
        PlayerInputSample sample = CreateSample(frame);
        _diagnosticsLatestSample = sample;

        // UI가 입력을 막은 상태는 이미 수집한 단발 edge도 취소해야 하는 상태입니다.
        // 그렇지 않으면 메뉴를 닫은 다음 HostTick에서 예전 Jump/Fire가 실행될 수 있습니다.
        if (PlayerActionGate.IsUIBlocking)
            _input.CancelPendingEdges();

        int recordedCount = _input.Publish(sample);
        _diagnosticsCommandsRecorded += recordedCount;
        if (recordedCount == 0) _diagnosticsNoCommandUpdates++;

        if (recordedCount > 0 && !_isLocalAuthorityHost())
        {
            // 물리 호스트는 Runner의 pre-tick 경로에서 같은 명령을 권위 입력 버퍼에
            // 먼저 넣습니다. 게스트는 렌더 지연 중 채운 tick까지 여기서 모두
            // 예측해야 호스트와 같은 60Hz 이동량을 유지합니다.
            IReadOnlyList<PlayerInputCommand> unresolved = _input.GetUnresolvedCommands();
            int firstRecordedIndex = Math.Max(0, unresolved.Count - recordedCount);
            for (int i = firstRecordedIndex; i < unresolved.Count; i++)
                _motor.Step(unresolved[i], FixedDeltaTime);
            _diagnosticsPredictionSteps += recordedCount;

            ApplyYaw(_motor.State.Yaw);
        }

        // 로컬 Animator는 네트워크 tick이나 2003 재조정을 기다리지 않습니다. 원격 상태
        // 드라이버와 권위 actor가 같은 Animator를 번갈아 쓰면 Speed가 0/1 사이를 오가며
        // 떨리고 입력보다 늦게 반응합니다. 로컬 표시의 단일 writer는 이 프레임 입력입니다.
        ApplyLocalAnimation(frame);
        TryLogInputDiagnostics(Time.unscaledTime);
    }

    private void FixedUpdate()
    {
        if (!_configured || !_session.IsSimulating) return;
        _diagnosticsFixedUpdateCalls++;
    }

    private void TryLogInputDiagnostics(float now)
    {
        float duration = now - _diagnosticsWindowStartedAt;
        if (duration < DiagnosticsIntervalSeconds) return;

        HostAuthorityDiagnostics diagnostics = _session.Diagnostics;
        int clampedDelta = diagnostics.InputTicksClamped - _diagnosticsLastInputTicksClamped;
        uint estimatedHostTick = _session.EstimatedHostTick;
        uint nextInputTick = _session.NextInputTick;
        int recordedLead = unchecked((int)(_input.LastRecordedTick - estimatedHostTick));
        int nextLead = unchecked((int)(nextInputTick - estimatedHostTick));
        Vector2 move = _diagnosticsLatestSample.WorldMove;
        HostWorldContext world = _session.World;

        LogPrinter.LogNoStacktrace(
            LogTag.RubberBanding,
            $"[rubber-banding][local-input] time={now:F3} frame={Time.frameCount} " +
            $"utc={DateTime.UtcNow:O} scene={SceneManager.GetActiveScene().name} " +
            $"focused={(Application.isFocused ? 1 : 0)} host={(_isLocalAuthorityHost() ? 1 : 0)} " +
            $"room={world.RoomIdentifier} world={world.WorldEpoch} authority={world.AuthorityEpoch} " +
            $"entity={_session.SelfEntityIdentifier} windowMs={duration * 1000f:F1} " +
            $"updates={_diagnosticsUpdateCalls} fixedCalls={_diagnosticsFixedUpdateCalls} " +
            $"commands={_diagnosticsCommandsRecorded} predictionSteps={_diagnosticsPredictionSteps} " +
            $"noCommandUpdates={_diagnosticsNoCommandUpdates} " +
            $"estimatedHostTick={estimatedHostTick} nextInputTick={nextInputTick} " +
            $"lastRecordedTick={_input.LastRecordedTick} lastResolvedTick={_input.LastResolvedInputTick} " +
            $"nextLead={nextLead} recordedLead={recordedLead} unresolved={_input.UnresolvedCount} " +
            $"clamped={clampedDelta} clampedTotal={diagnostics.InputTicksClamped} " +
            $"batchesSent={diagnostics.InputBatchesSent} commandsSent={diagnostics.InputCommandsSent} " +
            $"sendFailures={diagnostics.InputSendFailures} move=({move.x:F2},{move.y:F2}) " +
            $"jump={(_diagnosticsLatestSample.JumpPressed ? 1 : 0)}",
            this);

        _diagnosticsLastInputTicksClamped = diagnostics.InputTicksClamped;
        ResetDiagnosticsWindow(now);
    }

    private void ResetDiagnosticsWindow(float now)
    {
        _diagnosticsWindowStartedAt = now;
        _diagnosticsUpdateCalls = 0;
        _diagnosticsFixedUpdateCalls = 0;
        _diagnosticsCommandsRecorded = 0;
        _diagnosticsPredictionSteps = 0;
        _diagnosticsNoCommandUpdates = 0;
    }

    /// <summary>
    /// 이 캐릭터의 시각 루트입니다. <b>파괴되었으면 다시 찾습니다.</b>
    ///
    /// 외형을 갈아끼우는 곳이 있습니다 — 대기 마당의 스킨 거울은 옛 외형을
    /// <c>Destroy</c>하고 <c>CharacterRig.Rebind</c>로 새 것을 겁니다. 그때 이 컴포넌트가
    /// <c>Configure</c> 때 받아 둔 Transform은 파괴된 것을 가리키게 되고,
    /// <see cref="LateUpdate"/>가 매 프레임 <c>MissingReferenceException</c>을 토합니다.
    ///
    /// 교체하는 쪽의 "다시 걸 부품 목록"에 우리를 더하는 대신 여기서 스스로
    /// 되찾는 이유는, 그 목록이 바로 이 저장소가 반복해서 사고를 낸 형태이기
    /// 때문입니다(같은 사실을 여러 곳에 적어 두면 한쪽만 갱신됩니다).
    /// <see cref="CharacterRig"/>가 항상 현재 외형을 알고 있으므로 그것을 묻습니다.
    /// </summary>
    private Transform VisualRoot
    {
        get
        {
            if (_visualRoot != null) return _visualRoot;

            if (_rig == null) _rig = GetComponent<CharacterRig>();
            if (_rig != null && _rig.VisualRoot != null) _visualRoot = _rig.VisualRoot;

            return _visualRoot;
        }
    }

    private void LateUpdate()
    {
        UpdatePresentationForCurrentFrame();
    }

    private void UpdatePresentationForCurrentFrame()
    {
        if (!_configured || _lastPresentationFrame == Time.frameCount) return;
        _lastPresentationFrame = Time.frameCount;

        // 보정 offset을 시간으로 줄입니다. 물리 위치는 이미 맞으므로 눈에 보이는 것만
        // 따라옵니다.
        if (_visualOffsetRemaining > 0f)
        {
            float stepSeconds = Mathf.Min(Time.deltaTime, _visualOffsetRemaining);
            float blend = stepSeconds / _visualOffsetRemaining;
            _visualOffset = Vector3.Lerp(_visualOffset, Vector3.zero, blend);
            _visualOffsetRemaining -= stepSeconds;
            if (_visualOffsetRemaining <= 0f)
            {
                _visualOffsetRemaining = 0f;
                _visualOffset = Vector3.zero;
            }
        }

        Transform visualRoot = VisualRoot;
        if (visualRoot == null) return;

        visualRoot.position = transform.position + _visualOffset;
    }

    /// <summary>호스트가 정한 고정 dt입니다.</summary>
    private float FixedDeltaTime => 1f / Mathf.Max((ushort)1, _session.SimulationHz);

    // ------------------------------------------------------------------ 입력

    /// <summary>
    /// 조작을 <b>월드 기준</b> 입력으로 바꿉니다.
    /// </summary>
    private PlayerInputSample CreateSample(in PlayerInputFrame frame)
    {
        Vector3 forward = Vector3.ProjectOnPlane(_cameraTransform.forward, Vector3.up).normalized;
        Vector3 right = Vector3.ProjectOnPlane(_cameraTransform.right, Vector3.up).normalized;
        Vector3 world = forward * frame.Move.y + right * frame.Move.x;

        // 조준은 카메라가 보는 방향입니다. 3인칭이든 1인칭이든 무기는 화면 중앙으로
        // 나가므로(WeaponAiming) 호스트도 같은 축을 알아야 합니다.
        Vector3 aim = _cameraTransform.forward;
        float aimYaw = Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg;
        float aimPitch = -Mathf.Asin(Mathf.Clamp(aim.y, -1f, 1f)) * Mathf.Rad2Deg;

        HostAuthorityObjectReplica equipped = HeldItemUtility.EquippedNetworkReplica;
        bool hasEquippedNetworkWeapon = equipped != null && equipped.IsConfigured;

        // 이동 잠금은 기절과 같은 자리에서 처리합니다 — 둘 다 "입력은 계속 올리되
        // 움직이지 않는다"이고, 컨트롤러를 끄는 방식이 아닙니다.
        bool incapacitated =
            (_stunnable != null && _stunnable.IsIncapacitated) || !_movementEnabled;
        return new PlayerInputSample(
            incapacitated ? Vector2.zero : new Vector2(world.x, world.z),
            aimYaw,
            aimPitch,
            isSprinting: !incapacitated &&
                frame.GetState(ePlayerInputAction.Run) != eKeyState.None,
            isInteractHeld: frame.GetState(ePlayerInputAction.Interact) != eKeyState.None,

            // 점프와 발사는 edge입니다. Pressing까지 포함하면 누르고 있는 동안 매 tick
            // 새 발사가 되고, shotId가 초당 수십 개씩 발급됩니다.
            jumpPressed: !incapacitated &&
                frame.GetState(ePlayerInputAction.Jump) == eKeyState.Down,
            // 무기가 실제로 나갈 수 있을 때만 Fire edge를 십니다. 이 조건을 빼면
            // 무기 쪽 Update가 발사를 거절해도 호스트가 그것과 무관하게 쌀서,
            // 3인칭 비조준·재장전 중에도 총이 나갑니다.
            //
            // 맨손도 같은 edge를 씁니다. 예전에는 hasEquippedNetworkWeapon 하나로 막혀 있어
            // 손에 아무것도 없으면 좌클릭이 호스트까지 가지도 않았고, 그래서 맨손 공격이
            // 혼자 할 때만 동작했습니다. 무기가 있으면 무기 조건을, 없으면 맨손 조건을
            // 보도록 갈라 둡니다 — 둘 다 PlayerActionGate 한 곳에서 판단합니다.
            firePressed: ResolveFirePressed(frame, incapacitated, hasEquippedNetworkWeapon),
            equippedObjectEntityIdentifier: equipped != null && equipped.IsConfigured
                ? equipped.EntityIdentifier : 0,
            equipmentRevision: equipped != null && equipped.IsConfigured
                ? equipped.Revision : 0,

            // 조준 여부는 내 카메라만 아는 상태라 반드시 실어 보내야 합니다.
            // aimYaw는 조준과 무관하게 늘 가므로, 각도만으로는 호스트가 구분할 수 없습니다.
            isAiming: !incapacitated && IsAimingNow(),

            // 조준선은 화면 중앙, 즉 카메라에서 나갑니다. 호스트는 내 카메라가 어디 있는지
            // 모르므로 그 위치를 캐릭터 기준 오프셋으로 실어 보냅니다. 이것 없이 방향만
            // 보내면 견착에서 탄착이 조준선 옆으로 일정하게 빗나갑니다.
            viewOriginOffset: _cameraTransform.position - transform.position);
    }

    /// <summary>
    /// 이번 프레임의 좌클릭을 <b>패킷으로 보낼지</b> 정합니다.
    /// </summary>
    /// <remarks>
    /// 여기서 false 면 입력 자체가 만들어지지 않습니다. 호스트가 어차피 거절할 입력을
    /// 보내지 않는 것이 요점입니다 — 거절도 응답 패킷을 되돌려 보내므로, 연타 도구를
    /// 쓰면 한 사람이 회선을 두 배로 채웁니다.
    ///
    /// 맨손은 시간을 재 줄 컴포넌트가 없어서, 실제로 보낼 때 게이트에 알려 둡니다.
    /// </remarks>
    private bool ResolveFirePressed(
        in PlayerInputFrame frame, bool incapacitated, bool hasEquippedNetworkWeapon)
    {
        _bareHandFiredThisFrame = false;

        // 무기가 쐈다는 표시는 <b>항상</b> 꺼냅니다. 네트워크에 올라가지 않는 무기를
        // 들고 쏜 경우에도 표시를 비워야, 나중에 네트워크 무기를 들었을 때 그 묵은
        // 표시가 발사 하나로 새어 나가지 않습니다.
        bool weaponFired = PlayerActionGate.ConsumeHeldItemFired();

        if (incapacitated) return false;

        if (hasEquippedNetworkWeapon)
        {
            // 무기가 이 클릭을 받아들였을 때만 실어 보냅니다. 조건을 여기서 다시 따지면
            // 무기가 거절한 클릭까지 나가거나(연타), 무기가 방금 걸어 둔 쿨타임에 걸려
            // 하나도 나가지 않습니다(둘 다 실제로 있었던 증상입니다).
            //
            // 좌클릭 edge 도 여기서 보지 않습니다 — 그 판단은 무기가 이미 했습니다.
            return weaponFired;
        }

        if (frame.GetState(ePlayerInputAction.BasicAttack) != eKeyState.Down) return false;

        if (!PlayerActionGate.CanBasicAttack) return false;

        PlayerActionGate.NotifyBareHandAttack();
        _bareHandFiredThisFrame = true;
        return true;
    }

    /// <summary>로컬 카메라가 조준 상태인지입니다. 카메라 제어기가 없으면 false입니다 —
    /// 조준을 모르면 서 있지 않다고 보내는 쪽이 안전합니다(기존 동작 유지).</summary>
    private bool IsAimingNow()
    {
        PlayerCameraController controller =
            _cameraTransform != null
                ? _cameraTransform.GetComponent<PlayerCameraController>()
                : null;
        return controller != null && controller.IsAiming;
    }

    /// <summary>
    /// 맨손 모션을 재생할 모드 선택기입니다. 캐릭터 프리팹에 붙어 있으므로 한 번만 찾아
    /// 들고 있습니다.
    /// </summary>
    private CharacterModeSelector ResolveModeSelector()
    {
        if (_modeSelector == null)
        {
            _modeSelector = GetComponent<CharacterModeSelector>();
        }

        return _modeSelector;
    }

    private void ApplyLocalAnimation(in PlayerInputFrame frame)
    {
        // 이동 잠금도 여기에 포함해야 합니다. 애니메이션은 입력 프레임을 직접 보므로,
        // 잠금을 CreateSample에만 걸면 제자리에서 걷는 모션만 계속 재생됩니다.
        bool incapacitated =
            (_stunnable != null && _stunnable.IsIncapacitated) || !_movementEnabled;
        Vector2 movement = incapacitated
            ? Vector2.zero : Vector2.ClampMagnitude(frame.Move, 1f);
        bool isRunning = !incapacitated &&
            frame.GetState(ePlayerInputAction.Run) != eKeyState.None;
        bool jumpPressed = frame.GetState(ePlayerInputAction.Jump) == eKeyState.Down;
        bool grounded = _controller.isGrounded;

        _animator.SetStunned(_stunnable != null && _stunnable.IsIncapacitated);
        _animator.SetMovement(movement, isRunning);

        // 맨손 공격의 예측 재생입니다. 무기를 들었을 때는 CatalogWeapon.Fire 가 이 일을
        // 하지만, 맨손에는 걸어 줄 무기 컴포넌트가 없습니다. 여기서 걸지 않으면 내 공격만
        // 2708 확정을 기다렸다가 늦게 재생됩니다 — 남의 화면보다 내 화면이 느려집니다.
        //
        // 조건을 다시 묻지 않고 <b>보냈다는 사실</b>만 봅니다. 다시 물으면 방금 CreateSample
        // 이 걸어 둔 쿨타임에 걸려 모션이 한 번도 나오지 않습니다.
        if (_bareHandFiredThisFrame)
        {
            ResolveModeSelector()?.TryBareHandAttack();
        }

        if (jumpPressed && _wasAnimationGrounded)
            _animator.TriggerJump();
        else if (grounded && !_wasAnimationGrounded)
            _animator.TriggerGrounded();

        _wasAnimationGrounded = grounded;
    }

    private void ApplyYaw(float yaw)
    {
        Transform visualRoot = VisualRoot;
        if (visualRoot == null) return;

        visualRoot.rotation = Quaternion.Euler(0f, yaw, 0f);
    }

    // ------------------------------------------------------------------ 재조정

    /// <summary>
    /// 호스트의 확정 상태로 되돌리고 아직 확정되지 않은 입력을 다시 실행합니다.
    /// </summary>
    /// <remarks>
    /// 재실행 중에는 소리도 이펙트도 나지 않습니다 —
    /// <see cref="PredictiveCharacterMotor"/>가 그런 일을 하지 않기 때문이며, 표준안이
    /// 금지한 "replay 중 재발행"을 구조적으로 막는 방법입니다.
    /// </remarks>
    private void OnLocalStateConfirmed(HostCharacterSnapshot confirmed)
    {
        if (!_configured) return;
        if (_isLocalAuthorityHost()) return;

        SynchronizeAuthoritativeStun(confirmed);

        Vector3 predictedBefore = transform.position;
        // 외형이 없는 한 순간에는 물리 위치를 그대로 씁니다 — 보정 offset은
        // "화면이 어디에 있었는가"에서 나오는데, 그 화면이 없었으면 뜼게 할 것도 없습니다.
        Transform visualRootForReconcile = VisualRoot;
        Vector3 visualBefore = visualRootForReconcile != null
            ? visualRootForReconcile.position
            : transform.position;

        IReadOnlyList<PlayerInputCommand> unresolved = _input.GetUnresolvedCommands();
        bool hasInputAfterConfirmed = false;
        for (int i = 0; i < unresolved.Count; i++)
        {
            if (!SequenceComparison.IsNewer(
                    unresolved[i].InputTick, confirmed.State.LastResolvedInputTick))
                continue;
            hasInputAfterConfirmed = true;
            break;
        }

        // 미확정 입력이 없을 때만 현재 위치와 확정 위치가 같은 시간축입니다. 입력을
        // 선행 예측한 상태에서 과거 확정 위치와 바로 거리를 재면 정상 이동량까지 오차로
        // 오인해 모든 2003마다 불필요하게 Restore합니다.
        if (!confirmed.State.IsTeleport && !hasInputAfterConfirmed &&
            Vector3.Distance(predictedBefore, confirmed.State.Position) <= ReconcileThreshold)
        {
            AdoptAuthoritativeFields(confirmed.State);
            return;
        }

        _motor.Restore(confirmed.State);

        // 확정 tick 이후의 입력만 다시 실행합니다. history는 이미 그만큼만 남아 있습니다
        // — WorldSnapshotService가 lastResolvedInputTick으로 앞을 잘라 냈습니다.
        float deltaTime = FixedDeltaTime;
        int replayedCount = 0;
        uint latestReplayedTick = 0;
        sbyte latestMoveX = 0;
        sbyte latestMoveZ = 0;
        for (int i = 0; i < unresolved.Count; i++)
        {
            PlayerInputCommand command = unresolved[i];

            // 확정된 tick은 다시 적용하지 않습니다. 표준안: "확정된 과거 입력은 늦게
            // 도착해도 다시 적용하지 않는다."
            if (!SequenceComparison.IsNewer(command.InputTick, confirmed.State.LastResolvedInputTick))
                continue;

            _motor.Step(command, deltaTime);
            replayedCount++;
            latestReplayedTick = command.InputTick;
            latestMoveX = command.MoveX;
            latestMoveZ = command.MoveZ;
        }

        ReconcileCount++;
        float correctionDistance = Vector3.Distance(predictedBefore, transform.position);
        LastCorrectionDistance = correctionDistance;

        // 호스트가 순간이동이라고 표시했거나 재실행 뒤 실제 현재 위치가 크게 다르면
        // 보정 offset을 두지 않습니다. 과거 확정 위치와의 거리는 정상 선행 예측량까지
        // 포함하므로 teleport 판정에 쓰면 안 됩니다.
        bool teleport = confirmed.State.IsTeleport || correctionDistance > SnapDistance;

        if (Debug.isDebugBuild &&
            (confirmed.State.IsTeleport || correctionDistance > ReconcileThreshold))
        {
            HostWorldContext world = _session.World;
            Vector3 reconciledPosition = transform.position;
            Vector3 correction = reconciledPosition - predictedBefore;
            Vector3 nextVisualOffset = teleport
                ? Vector3.zero
                : visualBefore - reconciledPosition;
            float roundTripMilliseconds = _session.RoundTripSeconds >= 0f
                ? _session.RoundTripSeconds * 1000f
                : -1f;
            float snapshotAgeMilliseconds =
                Mathf.Max(0f, Time.unscaledTime - confirmed.ReceivedAt) * 1000f;
            string mode = confirmed.State.IsTeleport
                ? "authoritative-teleport"
                : teleport
                    ? "distance-snap"
                    : "smooth";

            LogPrinter.LogNoStacktrace(
                LogTag.RubberBanding,
                $"[rubber-banding][guest-reconcile] time={Time.unscaledTime:F3} frame={Time.frameCount} " +
                $"room={world.RoomIdentifier} world={world.WorldEpoch} authority={world.AuthorityEpoch} " +
                $"entity={_session.SelfEntityIdentifier} hostTick={confirmed.HostTick} " +
                $"ackTick={confirmed.State.LastResolvedInputTick} lastRecordedTick={_input.LastRecordedTick} " +
                $"replayLatestTick={latestReplayedTick} move=({latestMoveX},{latestMoveZ}) " +
                $"predictedBefore={predictedBefore.ToString("F3")} " +
                $"confirmed={confirmed.State.Position.ToString("F3")} " +
                $"replayed={reconciledPosition.ToString("F3")} " +
                $"visualBefore={visualBefore.ToString("F3")} " +
                $"correction={correction.ToString("F3")} distance={correctionDistance:F3} " +
                $"unresolved={unresolved.Count} replayedCount={replayedCount} " +
                $"nextVisualOffset={nextVisualOffset.ToString("F3")} mode={mode} " +
                $"rttMs={roundTripMilliseconds:F1} snapshotAgeMs={snapshotAgeMilliseconds:F1}",
                this);
        }

        if (teleport)
        {
            _visualOffset = Vector3.zero;
            _visualOffsetRemaining = 0f;

            // 카메라도 함께 끊어 줍니다. 3인칭 카메라는 SmoothDamp로 따라오므로, 여기서
            // 끊지 않으면 옛 자리에서 새 자리까지 마을을 가로질러 날아가며 그 사이 지형을
            // 통과합니다. 게스트가 귀가 snapshot을 받는 경로도 여기입니다.
            PlayerCameraController.Local?.SnapToTarget();
            return;
        }

        if (correctionDistance <= ReconcileThreshold)
        {
            // 이미 진행 중인 화면 보정이 있으면 새 물리 root 기준으로 offset만 다시
            // 계산해 연속성을 보존합니다. 보정이 없던 2cm 이하는 그대로 붙입니다.
            if (_visualOffsetRemaining > 0f)
                _visualOffset = visualBefore - transform.position;
            return;
        }

        // 새 reconcile이 와도 직전 화면 위치를 이어 그립니다. predicted physics 위치로
        // 다시 만들면 기존에 남아 있던 offset이 30Hz마다 사라져 톱니처럼 떨립니다.
        _visualOffset = visualBefore - transform.position;
        _visualOffsetRemaining = VisualCorrectionSeconds;
    }

    /// <summary>
    /// 위치를 되돌리지 않아도 받아 두어야 하는 호스트 확정값입니다.
    /// </summary>
    private void AdoptAuthoritativeFields(in HostCharacterState confirmed)
    {
        HostCharacterState predicted = _motor.State;
        HostCharacterFlags flags = predicted.Flags;
        if (confirmed.IsStunned)
            flags |= HostCharacterFlags.Stunned;
        else
            flags &= ~HostCharacterFlags.Stunned;
        if (confirmed.IsCarrying)
            flags |= HostCharacterFlags.Carrying;
        else
            flags &= ~HostCharacterFlags.Carrying;

        _motor.Restore(new HostCharacterState(
            predicted.Position,
            predicted.Yaw,
            predicted.MotorVelocity,
            predicted.ExternalVelocity,
            flags,
            confirmed.MovementMode,
            confirmed.MoveSpeedRate,
            confirmed.StunUntilTick,
            confirmed.NextJumpTick,
            confirmed.StateRevision,
            confirmed.LastResolvedInputTick,
            confirmed.LastEffectIdentifier,
            confirmed.CarriedPaintingEntityIdentifier));
    }

    private void SynchronizeAuthoritativeStun(in HostCharacterSnapshot confirmed)
    {
        if (_stunnable == null) return;

        HostCharacterState state = confirmed.State;
        bool active = state.IsStunned && state.IsStunnedAt(confirmed.HostTick);
        float remaining = active
            ? (state.StunUntilTick - confirmed.HostTick) /
              (float)Mathf.Max((ushort)1, _session.SimulationHz)
            : 0f;
        _stunnable.SynchronizeAuthoritativeStun(remaining);
    }

    /// <summary>
    /// 호스트가 확정한 넉백을 예측 상태에도 반영합니다.
    /// </summary>
    /// <remarks>
    /// 이걸 하지 않으면 넉백이 다음 스냅샷이 올 때까지(최대 33ms) 화면에 나타나지
    /// 않다가 재조정으로 한 번에 밀려납니다.
    /// </remarks>
    public void ApplyConfirmedMotionEffect(in ConfirmedMotionEffect effect)
    {
        if (!_configured) return;
        _motor.ApplyExternalImpulse(
            effect.DeltaVelocity, effect.EffectIdentifier, effect.StunUntilTick);
    }
}
