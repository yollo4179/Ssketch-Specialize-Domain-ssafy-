using System;
using UnityEngine;

public sealed class CharacterMotor : MonoBehaviour
{
    /// <summary>접지 유실이나 맵 이탈 중에도 wire 검증 범위까지 낙하 속도가 발산하지 않게 합니다.</summary>
    public const float MaximumFallSpeed = 50f;

    private CharacterController _controller;
    private Transform _visualRoot;
    private Transform _cameraTransform;

    /// <summary>프리룩(휠클릭) 중인지 묻습니다. 카메라 컨트롤러는 카메라에 붙어 있으므로
    /// 이미 들고 있는 카메라 트랜스폼에서 가져옵니다.
    ///
    /// <b>Configure 시점에 캐싱하면 안 됩니다.</b> InGameEntryPoint가 모터를 설정한 <b>뒤에</b>
    /// 카메라 컨트롤러를 붙이기 때문에, 그때는 아직 없어서 null이 잡힙니다 — 실제로 프리룩이
    /// 통째로 동작하지 않았습니다. 처음 쓸 때 찾습니다.</summary>
    private PlayerCameraController _cameraController;
    private bool _cameraControllerResolved;
    private PlayerMovementConfig _config;
    private float _verticalVelocity;
    private bool _isCarrying;

    /// <summary>폭발 등 외력으로 받은 수평 속도입니다. 매 프레임 감쇠합니다.</summary>
    private Vector3 _externalVelocity;

    /// <summary>직전 프레임에 입력으로 실제 이동한 수평 속도입니다. 넉백을 받을 때
    /// 관성으로 이어붙이는 데 씁니다.</summary>
    private Vector3 _lastMoveVelocity;

    // Restore 직후 CharacterController.isGrounded는 다음 Move 전까지 이전 위치의 값을
    // 돌려줄 수 있습니다. 첫 authoritative tick만 snapshot의 접지 값을 사용합니다.
    private bool _hasRestoredGrounded;
    private bool _restoredGrounded;

    // CharacterController.Move는 수평 이동만 해도 직전 Below 충돌 플래그를 지울 수 있습니다.
    // 수직 이동 직전에 isGrounded만 다시 읽으면 바닥 위에서도 중력이 영구 누적됩니다.
    private bool _groundedBeforeHorizontalMove;

    public bool IsGrounded => _controller != null
        && (_hasRestoredGrounded ? _restoredGrounded : _controller.isGrounded);

    public bool IsConfigured =>
        _controller != null && _visualRoot != null && _config != null;

    /// <summary>모터가 확정한 몸의 yaw(도)입니다. 공격 방향의 근거가 되는 값이며,
    /// 애니메이션으로 흔들리는 보간 pose가 아니라 이 모터가 직접 쓰는 값입니다
    /// (S15P21D204-425).</summary>
    public float VisualYaw => _visualRoot != null ? _visualRoot.eulerAngles.y : 0f;

    /// <summary>직전 tick에 조준 중이었는지입니다. false→true가 되는 tick이 조준 진입이고,
    /// 그때만 몸을 보간 없이 조준 방향으로 즐시 정렬합니다.</summary>
    private bool _wasAiming;

    /// <summary>
    /// 충돌체, 화면에 보이는 모델, 카메라 기준축과 이동 설정을 연결합니다.
    /// CharacterMotor는 입력 장치를 모르며 전달받은 이동 벡터만 처리합니다.
    /// </summary>
    public void Configure(
        CharacterController controller,
        Transform visualRoot,
        Transform cameraTransform,
        PlayerMovementConfig config)
    {
        _controller = controller
            ? controller
            : throw new ArgumentNullException(nameof(controller));
        _visualRoot = visualRoot
            ? visualRoot
            : throw new ArgumentNullException(nameof(visualRoot));
        _cameraTransform = cameraTransform
            ? cameraTransform
            : throw new ArgumentNullException(nameof(cameraTransform));
        _cameraController = null;
        _cameraControllerResolved = false;
        _config = config
            ? config
            : throw new ArgumentNullException(nameof(config));
        ResetMotorState();
    }

    /// <summary>
    /// 호스트가 원격 actor를 시뮬레이션할 때 카메라 없이 모터를 조립합니다. 이 경로의 입력은
    /// 송신자가 이미 월드 XZ로 변환했으므로 로컬 카메라를 참조하면 안 됩니다.
    /// </summary>
    public void ConfigureAuthoritative(
        CharacterController controller,
        Transform visualRoot,
        PlayerMovementConfig config)
    {
        _controller = controller
            ? controller
            : throw new ArgumentNullException(nameof(controller));
        _visualRoot = visualRoot
            ? visualRoot
            : throw new ArgumentNullException(nameof(visualRoot));
        _cameraTransform = null;
        _cameraController = null;
        _cameraControllerResolved = false;
        _config = config
            ? config
            : throw new ArgumentNullException(nameof(config));
        ResetMotorState();
    }

    private void ResetMotorState()
    {
        _verticalVelocity = 0f;
        _isCarrying = false;
        _externalVelocity = Vector3.zero;
        _lastMoveVelocity = Vector3.zero;
        _hasRestoredGrounded = false;
        _restoredGrounded = false;
        _groundedBeforeHorizontalMove = false;
        _wasAiming = false;
    }

    /// <summary>
    /// 폭발이나 피격 같은 외력을 속도 변화로 받습니다.
    ///
    /// CharacterController는 Rigidbody 힘(AddForce)을 받지 못하므로 넉백을 이 경로로
    /// 표현합니다. 수평 성분은 감쇠되는 외력 속도로 쌓고, 수직 성분은 기존 낙하 속도에
    /// 직접 더해 중력이 자연스럽게 포물선을 그리게 합니다.
    /// </summary>
    public void ApplyImpulse(Vector3 velocityChange)
    {
        ThrowIfNotConfigured();

        // 폭발 직전까지 달리던 속도를 먼저 이어붙입니다. 이 프로젝트의 이동은 입력
        // 기반이라 관성이 없어서, 기절로 입력이 끊기는 순간 달리던 속도가 사라집니다.
        // 그러면 앞으로 달리다 왼쪽에서 맞아도 "앞+오른쪽"이 아니라 오른쪽으로만
        // 날아가 부자연스럽습니다.
        //
        // 이미 넉백 중이면 입력이 막혀 _lastMoveVelocity가 0이므로 중복으로 더해지지
        // 않습니다.
        _externalVelocity += _lastMoveVelocity * _config.KnockbackMomentumRetention;

        _externalVelocity += Vector3.ProjectOnPlane(velocityChange, Vector3.up);
        _verticalVelocity += velocityChange.y;
    }

    /// <summary>
    /// 무거운 물체를 든 상태인지 알려 이동속도 배율 적용 여부를 결정합니다.
    /// CharacterMotor는 그것이 그림인지 상자인지 모르며 들었는지 여부만 사용합니다.
    /// 그림 소지 판정은 PlayerInteractor가 매 프레임 전달합니다.
    /// </summary>
    public void SetCarrying(bool isCarrying)
    {
        _isCarrying = isCarrying;
    }

    public void MoveHorizontal(
        Vector2 input,
        bool isRunning,
        float deltaTime)
    {
        ThrowIfNotConfigured();
        if (_cameraTransform == null)
        {
            throw new InvalidOperationException(
                "카메라 기준 이동에는 로컬 CharacterMotor.Configure가 필요합니다.");
        }

        // 프리룩(휠클릭) 중에는 화면만 돌고 캐릭터는 그대로 있어야 합니다. 그래서 이동
        // 기준축도 카메라가 아니라 <b>캐릭터가 보는 방향</b>으로 바꿉니다 — 안 그러면
        // 화면을 돌리는 동안 W가 가리키는 방향이 같이 돌아가 조작이 뒤틀립니다.
        bool freeLook = ResolveCameraController() != null && _cameraController.IsFreeLookActive;
        Transform basis = freeLook ? _visualRoot : _cameraTransform;

        Vector3 cameraForward = Vector3.ProjectOnPlane(
            basis.forward,
            Vector3.up).normalized;
        Vector3 cameraRight = Vector3.ProjectOnPlane(
            basis.right,
            Vector3.up).normalized;
        Vector3 direction = cameraForward * input.y + cameraRight * input.x;
        Vector3 facing;
        bool snapFacing = false;

        if (freeLook)
        {
            // 프리룩 중에는 몸을 돌리지 않지만, 조준 상태는 계속 추적해야
            // 프리룩을 뗄 때 진입으로 오인해 몸이 튀는 일이 없습니다.
            ConsumeAimEntry(ResolveCameraController() != null && _cameraController.IsAiming);
            facing = Vector3.zero;
        }
        else
        {
            // 조준 중에는 몸이 조준선과 같은 곳을 봐야 합니다 — 안 그러면 화면 중앙으로
            // 쏘는데 캐릭터는 딴 데를 보고 있어, 남이 볼 때 총구와 탄도가 어긋납니다.
            // 1인칭도 항상 조준 상태라 같은 조건에 들어갑니다(IsAiming).
            //
            // facing은 정지 중에도 길이가 1이므로, 입력이 없어도 MoveHorizontalWorld가
            // 몸을 돌립니다. 조준에 들어가는 순간 제자리에서 화면 쪽으로 돌아서는 동작이
            // 이것으로 성립합니다.
            bool aiming = ResolveCameraController() != null
                && _cameraController.IsAiming;
            facing = (aiming || _config.FaceCameraDirection)
                ? cameraForward
                : direction;
            snapFacing = ConsumeAimEntry(aiming);
        }

        MoveHorizontalWorld(direction, facing, isRunning, deltaTime, snapFacing);
    }

    /// <summary>
    /// 카메라와 무관한 월드 입력으로 수평 이동합니다. 호스트와 클라이언트 prediction이 같은
    /// 모터 경로를 호출하기 위한 계약입니다.
    /// </summary>
    public void MoveHorizontalAuthoritative(
        Vector2 worldInput,
        float aimYawDegrees,
        bool isRunning,
        float deltaTime,
        bool isAiming = false)
    {
        ThrowIfNotConfigured();
        if (deltaTime < 0f || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime))
            throw new ArgumentOutOfRangeException(nameof(deltaTime));

        Vector2 clamped = Vector2.ClampMagnitude(worldInput, 1f);
        Vector3 direction = new Vector3(clamped.x, 0f, clamped.y);
        // 조준 중이면 이동 방향이 아니라 조준 방향을 봅니다. 오프라인 경로의
        // MoveHorizontal과 같은 규칙입니다 — 다르면 혼자 할 때와 붙어서 할 때 자세가 달라집니다.
        //
        // isAiming을 로컬 카메라에서 직접 읽지 않고 인자로 받는 이유: 호스트는 남의
        // 캐릭터도 이 모터로 시뮬레이션하는데, 남의 조준 여부는 입력 패킷에서만 옵니다.
        Vector3 facing = isAiming || _config.FaceCameraDirection
            ? Quaternion.Euler(0f, aimYawDegrees, 0f) * Vector3.forward
            : direction;
        MoveHorizontalWorld(
            direction, facing, isRunning, deltaTime, ConsumeAimEntry(isAiming));
    }

    /// <summary>
    /// 호스트 고정 tick 하나를 실행합니다. 입력이 중립이어도 중력과 외력은 계속 진행합니다.
    /// </summary>
    public void SimulateAuthoritative(
        Vector2 worldInput,
        float aimYawDegrees,
        bool isRunning,
        bool jumpPressed,
        float fixedDeltaTime,
        bool isAiming = false)
    {
        ThrowIfNotConfigured();

        // Restore 직후 접지 여부는 첫 Move 전에 읽어야 합니다.
        bool canJump = IsGrounded;
        MoveHorizontalAuthoritative(
            worldInput, aimYawDegrees, isRunning, fixedDeltaTime, isAiming);

        if (jumpPressed && canJump)
            BeginJump();

        MoveVertical(fixedDeltaTime);
    }

    private void MoveHorizontalWorld(
        Vector3 direction,
        Vector3 facing,
        bool isRunning,
        float deltaTime,
        bool snapFacing = false)
    {
        _groundedBeforeHorizontalMove = IsGrounded;
        float speed = isRunning ? _config.RunSpeed : _config.WalkSpeed;

        // 그림을 든 동안 감속합니다(기획서 2.2.1). 지상/공중 모두 MoveHorizontal을
        // 거치므로 여기 한 곳에서 곱하면 점프 중에도 동일하게 적용됩니다.
        if (_isCarrying)
        {
            speed *= _config.CarrySpeedMultiplier;
        }

        // 넉백을 받을 때 이어붙일 수 있도록 이번 프레임의 입력 이동 속도를 기억합니다.
        _lastMoveVelocity = direction * speed;

        // 외력 속도를 더해 넉백을 반영하고, 매 프레임 감쇠시킵니다.
        _controller.Move((direction * speed + _externalVelocity) * deltaTime);
        _hasRestoredGrounded = false;

        if (_externalVelocity.sqrMagnitude > 0f)
        {
            _externalVelocity = Vector3.MoveTowards(
                _externalVelocity, Vector3.zero, _config.KnockbackDamping * deltaTime);
        }

        if (facing.sqrMagnitude <= _config.MovementThreshold)
        {
            return;
        }

        // 조준 진입 tick은 보간하지 않고 즐시 맞춥니다. 뒤돌아서 달리다 견착에 들어가면
        // 몸이 따라오는 동안 탄도가 조준선과 크게 어긋나기 때문입니다(S15P21D204-425).
        float nextYaw = snapFacing
            ? Mathf.Repeat(Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg, 360f)
            : CalculateFacingYaw(
                _visualRoot.eulerAngles.y,
                facing,
                _config.MovementThreshold,
                _config.RotationSpeed,
                deltaTime);
        _visualRoot.rotation = Quaternion.Euler(0f, nextYaw, 0f);
    }

    /// <summary>이번 tick이 조준 <b>진입</b>인지 돌려주고 상태를 갱신합니다.
    ///
    /// 호스트와 게스트 예측이 같은 입력 순서를 보므로 둘 다 같은 tick을 진입으로 잡습니다.
    /// 스냅은 상태를 복제하지 않고 입력에서 유도하므로 wire 변경이 필요 없습니다.</summary>
    private bool ConsumeAimEntry(bool isAiming)
    {
        bool entered = isAiming && !_wasAiming;
        _wasAiming = isAiming;
        return entered;
    }

    /// <summary>
    /// 현재 yaw를 목표 방향 쪽으로 한 tick 회전합니다. 호스트 모터와 게스트 예측 모터가
    /// 같은 계산을 써야 확정 스냅샷을 받을 때 몸이 다른 방향으로 튀지 않습니다.
    /// </summary>
    public static float CalculateFacingYaw(
        float currentYaw,
        Vector3 facing,
        float movementThreshold,
        float rotationSpeed,
        float deltaTime)
    {
        if (facing.sqrMagnitude <= movementThreshold)
            return Mathf.Repeat(currentYaw, 360f);

        float targetYaw = Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;
        return Mathf.Repeat(
            Mathf.LerpAngle(currentYaw, targetYaw, Mathf.Clamp01(rotationSpeed * deltaTime)),
            360f);
    }

    private PlayerCameraController ResolveCameraController()
    {
        if (!_cameraControllerResolved)
        {
            _cameraController = _cameraTransform.GetComponent<PlayerCameraController>();
            _cameraControllerResolved = _cameraController != null;
        }

        return _cameraController;
    }

    public void BeginJump()
    {
        ThrowIfNotConfigured();
        _verticalVelocity = Mathf.Sqrt(
            _config.JumpHeight * -2f * _config.Gravity);
    }

    public void MoveVertical(float deltaTime)
    {
        ThrowIfNotConfigured();

        _verticalVelocity = CalculateVerticalVelocity(
            _verticalVelocity,
            _groundedBeforeHorizontalMove,
            _controller.isGrounded,
            _config.GroundedVelocity,
            _config.Gravity,
            deltaTime);
        _groundedBeforeHorizontalMove = false;
        _controller.Move(Vector3.up * _verticalVelocity * deltaTime);
        _hasRestoredGrounded = false;

        // Run inside the movement tick so authoritative snapshots and prediction see the
        // same return position, including when the player is airborne or knocked back.
        if (FallRecoveryZone.TryGetReturnPosition(_controller.transform.position, out Vector3 destination))
        {
            RestoreState(new CharacterMotorState(destination, _visualRoot.eulerAngles.y,
                Vector3.zero, Vector3.zero, false, _isCarrying));
            _groundedBeforeHorizontalMove = false;
            GetComponent<StunnableActor>()?.CancelBlastTracking();
        }
    }

    /// <summary>
    /// 수평 Move 전후 어느 쪽에서든 접지였다면 음수 수직 속도를 접지 유지값으로 되돌립니다.
    /// 실제 공중에서는 종단속도를 적용해 비정상 상태 하나가 방 전체 snapshot을 막지 않게 합니다.
    /// </summary>
    public static float CalculateVerticalVelocity(
        float currentVelocity,
        bool groundedBeforeHorizontalMove,
        bool groundedAfterHorizontalMove,
        float groundedVelocity,
        float gravity,
        float deltaTime)
    {
        if (deltaTime < 0f || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime))
            throw new ArgumentOutOfRangeException(nameof(deltaTime));

        if ((groundedBeforeHorizontalMove || groundedAfterHorizontalMove) &&
            currentVelocity < 0f)
        {
            currentVelocity = groundedVelocity;
        }

        return Mathf.Max(
            currentVelocity + gravity * deltaTime,
            -MaximumFallSpeed);
    }

    /// <summary>현재 Transform과 다음 tick에 영향을 주는 모터 내부 값을 함께 캡처합니다.</summary>
    public CharacterMotorState CaptureState()
    {
        ThrowIfNotConfigured();
        return new CharacterMotorState(
            _controller.transform.position,
            _visualRoot.eulerAngles.y,
            new Vector3(
                _lastMoveVelocity.x,
                _verticalVelocity,
                _lastMoveVelocity.z),
            _externalVelocity,
            IsGrounded,
            _isCarrying);
    }

    /// <summary>
    /// 확정 snapshot 상태를 복원합니다. Controller를 잠시 끄므로 과거 위치까지 이동 경로의
    /// 충돌 이벤트를 다시 발생시키지 않습니다.
    /// </summary>
    public void RestoreState(in CharacterMotorState state)
    {
        ThrowIfNotConfigured();

        bool wasEnabled = _controller.enabled;
        if (wasEnabled) _controller.enabled = false;
        _controller.transform.position = state.Position;
        if (wasEnabled) _controller.enabled = true;

        _visualRoot.rotation = Quaternion.Euler(0f, state.VisualYaw, 0f);
        _lastMoveVelocity = new Vector3(
            state.MotorVelocity.x, 0f, state.MotorVelocity.z);
        _verticalVelocity = state.MotorVelocity.y;
        _externalVelocity = state.ExternalVelocity;
        _isCarrying = state.IsCarrying;
        _restoredGrounded = state.IsGrounded;
        _hasRestoredGrounded = true;

        Physics.SyncTransforms();
    }

    private void ThrowIfNotConfigured()
    {
        if (_controller == null || _visualRoot == null || _config == null)
        {
            throw new InvalidOperationException(
                "CharacterMotor가 설정되지 않았습니다.");
        }
    }
}
