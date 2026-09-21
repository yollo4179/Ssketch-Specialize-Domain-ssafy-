using System;
using UnityEngine;

public sealed class CharacterMotor : MonoBehaviour
{
    // Presentation only: no timer/state is added to authoritative movement or rollback.
    public event Action<float, bool> FallPresentationChanged;
    public uint RecoveryVersion { get; private set; }
    /// <summary>접지 유실이나 맵 이탈 중에도 wire 검증 범위까지 낙하 속도가 발산하지 않게 합니다.</summary>
    public const float MaximumFallSpeed = 50f;

    /// <summary>지면 탐지 구의 반지름 비율입니다. 캡슐보다 작아야 벽 법선을 지면으로
    /// 잘못 읽지 않습니다.</summary>
    private const float GroundProbeRadiusRatio = 0.9f;

    /// <summary>발바닥에서 이만큼 더 내려다봅니다. skinWidth 안쪽에 붙어 있을 때도
    /// 법선을 찾게 하는 여유입니다.</summary>
    private const float GroundProbeExtraDistance = 0.1f;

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

    /// <summary>
    /// 가파른 경사를 따라 미끄러지는 속도입니다.
    ///
    /// <b>확정 snapshot에는 실리지 않습니다</b>(와이어에 자리가 없습니다). 접지 법선에서
    /// 매 tick 다시 만들어 내는 값이라, <see cref="RestoreState"/>에서 비우고 재실행이
    /// 같은 경사에서 같은 값을 쌓게 합니다 — 게스트 예측
    /// (<c>PredictiveCharacterMotor</c>)도 같은 자리에서 같이 비웁니다.
    /// </summary>
    private Vector3 _slideVelocity;

    // Restore 직후 CharacterController.isGrounded는 다음 Move 전까지 이전 위치의 값을
    // 돌려줄 수 있습니다. 첫 authoritative tick만 snapshot의 접지 값을 사용합니다.
    private bool _hasRestoredGrounded;
    private bool _restoredGrounded;

    // CharacterController.Move는 수평 이동만 해도 직전 Below 충돌 플래그를 지울 수 있습니다.
    // 수직 이동 직전에 isGrounded만 다시 읽으면 바닥 위에서도 중력이 영구 누적됩니다.
    private bool _groundedBeforeHorizontalMove;

    // 발밑 경사는 수평 Move 전에 한 번만 재고 이번 tick 내내 이 값을 씁니다.
    // 미끄러짐과 점프 방향이 <b>같은 법선</b>을 봐야 하고, 게스트 예측도
    // Move 전 값을 보기 때문입니다. 따로 재면 둘이 미세하게 어긋나 경계 경사에서
    // 호스트와 예측이 갈라집니다.
    private bool _hasGroundBeforeMove;
    private Vector3 _groundNormalBeforeMove = Vector3.up;

    /// <summary>
    /// 아직 남아 있는 외력의 속도(m/s)입니다. 0 이면 넉백이 끝난 것입니다.
    /// </summary>
    /// <remarks>
    /// 기절 판정이 "밀려나는 것이 끝났는지"를 알아야 합니다. 착지만 보면, 땅에 닿은 뒤에도
    /// 감쇠(KnockbackDamping)가 남은 속도를 몇 초 더 밀어내는 동안 기절 시간이 흘러
    /// <b>미끄러지는 도중에 풀립니다</b>.
    /// </remarks>
    public float ExternalSpeed => _externalVelocity.magnitude;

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
        _slideVelocity = Vector3.zero;
        _hasRestoredGrounded = false;
        _restoredGrounded = false;
        _groundedBeforeHorizontalMove = false;
        _hasGroundBeforeMove = false;
        _groundNormalBeforeMove = Vector3.up;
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
        // 급경사에서도 점프 자체는 됩니다. 대신 발구름이 경사면 바깥을 향해
        // 서서 올라가지는 못합니다 — <see cref="CalculateJumpVelocity"/>.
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
        _hasGroundBeforeMove = TryGetGroundNormal(_controller, out _groundNormalBeforeMove);

        // 발이 땅에서 떨어지는 순간, 미끄러지던 속도를 공중 관성으로 넘깁니다.
        // 그냥 지우면 비탈을 내려오다 점프했을 때 공중에서 수평으로 멈추고,
        // 점프가 미끄러짐을 0으로 되돌리는 버튼이 되어 급경사를 연타로 오를 수 있습니다.
        // _lastMoveVelocity는 CaptureState로 스냅샷에 실리므로 넘기는 순간 재조정 대상이
        // 됩니다 — _slideVelocity는 와이어에 없는 로컬 값입니다.
        if (!_groundedBeforeHorizontalMove && _slideVelocity.sqrMagnitude > 0f)
        {
            _lastMoveVelocity += _slideVelocity;
            _slideVelocity = Vector3.zero;
        }

        float speed = isRunning ? _config.RunSpeed : _config.WalkSpeed;

        // 그림을 든 동안 감속합니다(기획서 2.2.1). 지상/공중 모두 MoveHorizontal을
        // 거치므로 여기 한 곳에서 곱하면 점프 중에도 동일하게 적용됩니다.
        if (_isCarrying)
        {
            speed *= _config.CarrySpeedMultiplier;
        }

        // 공중에서는 뜨기 직전의 속도를 관성으로 유지하고, 입력 방향으로 약간만
        // 가속을 붙입니다. 세기는 _config.AirAcceleration 이 정합니다.
        // 미끄러지는 급경사에서는 오르막 성분이 실제로는 막혀 이동이 되지 않습니다.
        // 그런데도 그 값을 그대로 관성으로 기억하면, 달리며 경사에 붙어 점프할 때
        // 있지도 않았던 오르막 속도를 공중으로 들고 올라가 조금씩 경사를 오릅니다.
        Vector3 desired = direction * speed;
        if (_hasGroundBeforeMove
            && !IsStandableSlope(_groundNormalBeforeMove, _config.SlideSlopeLimit))
        {
            desired = RemoveUphillComponent(desired, _groundNormalBeforeMove);
        }

        Vector3 airborne = new Vector3(_lastMoveVelocity.x, 0f, _lastMoveVelocity.z);
        Vector3 horizontal = ResolveHorizontalVelocity(
            desired, airborne, _groundedBeforeHorizontalMove,
            _config.AirAcceleration, _config.GroundAcceleration, _config.GroundDeceleration,
            deltaTime);

        // 넉백을 받을 때 이어붙일 수 있도록 이번 프레임의 이동 속도를 기억합니다.
        // 공중이면 이 값이 그대로 유지되어 다음 tick의 관성이 됩니다.
        _lastMoveVelocity = horizontal;

        // 가파른 경사에서는 중력을 따라 미끄러집니다. 게스트 예측도 같은 식을 씁니다.
        _slideVelocity = CalculateSlideVelocity(
            _slideVelocity,
            _groundNormalBeforeMove,
            _groundedBeforeHorizontalMove && _hasGroundBeforeMove,
            _config.SlideSlopeLimit,
            _config.Gravity,
            _config.SlideFriction,
            _config.SlideStopDeceleration,
            _config.MaxSlideSpeed,
            deltaTime);

        // 외력 속도를 더해 넉백을 반영하고, 매 프레임 감쇠시킵니다.
        _controller.Move((horizontal + _slideVelocity + _externalVelocity) * deltaTime);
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

    /// <summary>
    /// 점프합니다. 급경사에서는 똑바로 위가 아니라 경사면 바깥을 향해 뛰어오릅니다.
    /// </summary>
    /// <remarks>
    /// 발밑 법선은 이번 tick의 수평 Move 전에 재 값(<c>_groundNormalBeforeMove</c>)을
    /// 씁니다. 따라서 <b>수평 이동을 먼저 돌린 뒤에</b> 불러야 합니다 — 호스트도
    /// 오프라인 상태 머신도 그 순서로 부릅니다.
    ///
    /// 수평 성분은 <c>_lastMoveVelocity</c>에 실어 다음 tick부터 공중 관성으로 남깁니다.
    /// 이 값은 <see cref="CaptureState"/>로 스냅샷에 실려 게스트와 맞춰집니다.
    /// </remarks>
    public void BeginJump()
    {
        ThrowIfNotConfigured();

        Vector3 jump = CalculateJumpVelocity(
            _groundNormalBeforeMove,
            _hasGroundBeforeMove,
            _config.SlideSlopeLimit,
            _config.SlopeJumpNormalBlend,
            _config.SlopeJumpMinHeightScale,
            _config.SlopeJumpFalloffDegrees,
            _config.JumpHeight,
            _config.Gravity);

        _verticalVelocity = jump.y;
        _lastMoveVelocity += new Vector3(jump.x, 0f, jump.z);
    }

    /// <summary>
    /// 점프 순간의 속도 벡터입니다. 설 수 있는 바닥에서는 똑바로 위,
    /// 미끄러지는 급경사에서는 <b>지면 법선 방향</b>입니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 가파른 경사에서 점프를 막아버리면 입력이 씨혔다는 느낌이 듭니다. 그래서 점프는
    /// 그대로 두고, <b>뛰는 방향</b>만 바꿉니다. 사람은 발바닥이 닿은 면을 수직으로
    /// 밀어내지, 비탈에서도 하늘로 뛰지는 못합니다.
    /// </para>
    /// <para>
    /// 얼마나 기울일지는 <paramref name="normalBlend"/>가 정합니다. 1이면 법선 그대로라
    /// 튕겨 나가는 느낌이 강하고, 0이면 경사와 무관하게 똑바로 위입니다. 가파를수록
    /// 올라가는 성분은 줄고 비탈 바깥으로 밀려나는 성분이 커지는 관계는 값과 무관하게
    /// 유지됩니다.
    /// </para>
    /// <para>
    /// 오르막 관성은 <see cref="RemoveUphillComponent"/>가 이미 지웁니다. 그래서 이 도약이
    /// 이겨야 할 상대는 공중 조작(<c>AirAcceleration</c>)뿐이고, 법선을 끝까지 따를
    /// 필요는 없습니다.
    /// </para>
    /// <para>
    /// 지면을 못 찾으면 수직 점프입니다 — 탐지 실패로 점프가 이상해지는 편보다
    /// 평소대로 동작하는 편이 낫습니다.
    /// </para>
    /// </remarks>
    public static Vector3 CalculateJumpVelocity(
        Vector3 groundNormal,
        bool hasGround,
        float slopeLimitDegrees,
        float normalBlend,
        float minHeightScale,
        float falloffDegrees,
        float jumpHeight,
        float gravity)
    {
        if (!hasGround || IsStandableSlope(groundNormal, slopeLimitDegrees))
        {
            return Vector3.up * Mathf.Sqrt(jumpHeight * -2f * gravity);
        }

        Vector3 direction = Vector3.Lerp(
            Vector3.up, groundNormal.normalized, Mathf.Clamp01(normalBlend));

        // 가파를수록 발끝에 힘이 덜 실립니다. 경사면 한계에서 1배로 시작해
        // falloffDegrees 만큼 더 가파른 지점에서 minHeightScale 에 도달합니다.
        //
        // 이 폭이 체감을 좌우합니다. 90도까지 펴면 실제 지형이 몰려 있는 45~65도 구간에서
        // 배율이 거의 변하지 않아, minHeightScale 을 끝까지 내려도 티가 나지 않습니다.
        float angle = Vector3.Angle(groundNormal, Vector3.up);
        float steepness = Mathf.InverseLerp(
            slopeLimitDegrees, slopeLimitDegrees + Mathf.Max(1f, falloffDegrees), angle);
        float height = jumpHeight * Mathf.Lerp(1f, Mathf.Clamp01(minHeightScale), steepness);

        float speed = Mathf.Sqrt(Mathf.Max(0f, height) * -2f * gravity);
        if (direction.sqrMagnitude < 0.000001f) return Vector3.up * speed;

        return direction.normalized * speed;
    }

    /// <summary>
    /// 법선이 가리키는 경사가 <paramref name="slopeLimitDegrees"/> 이하면 true입니다.
    /// </summary>
    public static bool IsStandableSlope(Vector3 groundNormal, float slopeLimitDegrees)
    {
        return Vector3.Angle(groundNormal, Vector3.up) <= slopeLimitDegrees;
    }

    /// <summary>
    /// 경사면 위쪽을 향하는 성분을 제거합니다. 가로지르거나 내려가는 성분은 남습니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <see cref="CharacterController"/>는 자기 <c>slopeLimit</c>보다 가파른 경사를
    /// 올라가지 못하게 막습니다. 그래서 급경사에서 언덕 쪽으로 달려도 <b>실제로는
    /// 이동하지 않습니다</b>. 그런데 모터는 실제 이동량이 아니라 <b>요청한 속도</b>를
    /// 관성으로 기억하므로, 그대로 두면 있지도 않았던 오르막 속도가 점프와 함께 공중으로
    /// 따라 올라갑니다. 달리기(7m/s)가 점프의 비탈 밖 도약(60도에서 6m/s)을 넘기면
    /// 연타로 조금씩 경사를 오를 수 있게 됩니다 — 걷기(4m/s)로는 안 되는 이유입니다.
    /// </para>
    /// <para>
    /// 경사면 법선의 수평 성분은 <b>내리막</b>을 가리킵니다. 오르막은 그 반대입니다.
    /// </para>
    /// </remarks>
    public static Vector3 RemoveUphillComponent(Vector3 velocity, Vector3 groundNormal)
    {
        Vector3 downhill = new Vector3(groundNormal.x, 0f, groundNormal.z);
        if (downhill.sqrMagnitude < 0.000001f) return velocity;

        Vector3 uphill = -downhill.normalized;
        float into = Vector3.Dot(velocity, uphill);
        if (into <= 0f) return velocity;

        return velocity - uphill * into;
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
        bool presentingFall = FallRecoveryZone.TryGetFallProgress(_controller.transform.position, out float fallProgress);
        if (presentingFall) FallPresentationChanged?.Invoke(fallProgress, false);
        if (FallRecoveryZone.TryGetReturnPosition(
            _controller.transform.position, out Vector3 destination, out float stunSeconds))
        {
            RestoreState(new CharacterMotorState(destination, _visualRoot.eulerAngles.y,
                Vector3.zero, Vector3.zero, false, _isCarrying));
            _groundedBeforeHorizontalMove = false;

            StunnableActor stunnable = GetComponent<StunnableActor>();
            stunnable?.CancelBlastTracking();

            // 폭발 추적을 끈 뒤에 겁니다. 순서가 반대면 방금 건 기절을 취소가 지웁니다.
            if (stunSeconds > 0f) stunnable?.ApplyStun(stunSeconds);
            RecoveryVersion++;
            if (presentingFall) FallPresentationChanged?.Invoke(1f, true);
        }
    }

    /// <summary>
    /// 이번 tick에 실제로 쓸 수평 속도입니다. 지상에서는 목표 속도로 서서히 붙고,
    /// 공중에서는 입력 대신 관성을 씁니다.
    /// </summary>
    /// <remarks>
    /// <b>지상</b>: 키를 누른 즉시 목표 속도가 되면 발이 튀는 느낌이 납니다. 그래서
    /// 속력만 <c>groundAcceleration</c>/<c>groundDeceleration</c>으로 제한해 붙입니다.
    /// <b>방향은 제한하지 않습니다</b> — 속도 벡터째로 제한하면 제자리에서 뒤로 도는 데만
    /// 1초가 걸려 조작이 둔해집니다. 속력만 늦추면 가속감은 생기고 회전은 그대로입니다.
    ///
    /// 점프하거나 밀려나 공중에 뜬 동안 입력이 그대로 먹으면, 제자리 점프 뒤 방향키로
    /// 날아가거나 달리기 키를 떼어 공중에서 감속하는 조작이 됩니다. 발이 땅에서 떨어진
    /// 뒤에는 뜨기 직전의 속도와 방향을 유지해야 자연스럽습니다.
    ///
    /// 다만 조작이 아예 막히면 답답합니다. 그래서 입력 방향으로 <b>가속도</b>를 조금
    /// 붙입니다 — 앞으로 뛰는 중에 뒤를 누르면 전진이 서서히 약해지고, 옆을 누르면
    /// 그쪽으로 조금 흘러갑니다.
    ///
    /// <b>보간이 아니라 가속도인 이유</b>: 예전에는 <c>Lerp(관성, 입력, 비율)</c>이었는데,
    /// 그 식은 tick마다 겹쳐 적용되면 지수적으로 수렴합니다. 비율 0.2면 0.3초 만에 사실상
    /// 지상 조작이 되고, 프레임 수에 따라 결과도 달라집니다. 가속도는 dt에 비례해
    /// 더하므로 프레임 수와 무관하고 "약간"이 실제로 약간입니다.
    ///
    /// 입력이 없으면 관성을 그대로 둡니다. 감속까지 하면 공중에서 손을 떼는 것만으로
    /// 브레이크가 됩니다.
    ///
    /// 호스트 모터와 게스트 예측이 <b>같은 함수</b>를 불러야 합니다. 한쪽만 바꾸면
    /// 공중에서 예측과 확정이 갈라져 착지할 때마다 캐릭터가 되감깁니다.
    /// </remarks>
    public static Vector3 ResolveHorizontalVelocity(
        Vector3 desired,
        Vector3 currentVelocity,
        bool isGrounded,
        float airAcceleration,
        float groundAcceleration,
        float groundDeceleration,
        float deltaTime)
    {
        if (isGrounded)
        {
            return ResolveGroundVelocity(
                desired, currentVelocity, groundAcceleration, groundDeceleration, deltaTime);
        }

        if (airAcceleration <= 0f || deltaTime <= 0f) return currentVelocity;

        if (desired.sqrMagnitude <= 0.000001f) return currentVelocity;

        Vector3 next = currentVelocity + desired.normalized * airAcceleration * deltaTime;

        // 공중 조작으로 지상 속도를 넘어설 수는 없습니다. 다만 이미 그보다 빠르면
        // (경사에서 미끄러지다 뛰어내린 경우 등) 그 속도를 깎지도 않습니다.
        float limit = Mathf.Max(desired.magnitude, currentVelocity.magnitude);
        return Vector3.ClampMagnitude(next, limit);
    }

    /// <summary>
    /// 지상에서 이번 tick의 수평 속도입니다. 속력만 서서히 붙이고 방향은 입력을 그대로
    /// 따릅니다.
    /// </summary>
    /// <remarks>
    /// 입력을 놓으면 목표 속력이 0이 되고, 방향은 지금 가던 쪽을 유지한 채 감속으로
    /// 멎습니다. 두 값이 모두 0이면 예전처럼 즉시 목표 속도가 됩니다.
    /// </remarks>
    public static Vector3 ResolveGroundVelocity(
        Vector3 desired,
        Vector3 currentVelocity,
        float acceleration,
        float deceleration,
        float deltaTime)
    {
        if (deltaTime <= 0f) return desired;

        float target = desired.magnitude;
        float current = currentVelocity.magnitude;

        float rate = target > current ? acceleration : deceleration;
        if (rate <= 0f) return desired;

        float speed = Mathf.MoveTowards(current, target, rate * deltaTime);
        if (speed <= 0.000001f) return Vector3.zero;

        // 방향은 입력을 그대로 씁니다. 입력이 없을 때만 가던 방향으로 미끄러지며 멎습니다.
        Vector3 direction = desired.sqrMagnitude > 0.000001f
            ? desired.normalized
            : currentVelocity.normalized;

        return direction * speed;
    }

    /// <summary>
    /// 발밑 지면의 법선입니다. 지면을 찾지 못하면 false입니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <see cref="CharacterController.isGrounded"/>는 "닿았는가"만 알려 주고 <b>어떤
    /// 경사인지는 알려 주지 않습니다</b>. 미끄러짐은 경사도로 갈리므로 법선을 직접
    /// 재야 합니다.
    /// </para>
    /// <para>
    /// 재야 하는 것은 <b>몸이 닿은 것</b>이 아니라 <b>체중을 싣고 선 것</b>입니다. 그래서
    /// 캡슐 중심에서 가는 선을 먼저 내립니다. 구로만 훑으면 발 옆의 작은 바위까지 걸려
    /// 급경사로 읽히고, 그러면 미끄러짐과 오르막 입력 제거가 함께 발동해
    /// <c>CharacterController.stepOffset</c>이 넘겨 줬을 턱을 못 넘습니다.
    /// </para>
    /// <para>
    /// 선이 빗나가는 경우(절벽 끝에 발끝만 걸친 경우)에만 구로 넘어갑니다. 구는 캡슐
    /// 반지름보다 살짝 작게 쏩니다 — 같은 크기로 쏘면 벽에 닿은 상태에서 벽 법선을
    /// 지면으로 잘못 읽습니다. 시작 지점이 겹치는 콜라이더(자기 자신)는 볼록 도형이라
    /// Unity가 결과에서 제외합니다.
    /// </para>
    /// </remarks>
    public static bool TryGetGroundNormal(CharacterController controller, out Vector3 groundNormal)
    {
        groundNormal = Vector3.up;
        if (controller == null) return false;

        Vector3 origin = controller.transform.TransformPoint(controller.center);

        // 캡슐 중심에서 발바닥까지 + 여유입니다.
        float footDistance = Mathf.Max(
            0.01f,
            controller.height * 0.5f + controller.skinWidth + GroundProbeExtraDistance);

        if (Physics.Raycast(
                origin, Vector3.down, out RaycastHit standingOn,
                footDistance, ~0, QueryTriggerInteraction.Ignore))
        {
            groundNormal = standingOn.normal;
            return true;
        }

        // 캡슐 아래쪽 반구 중심에서 발바닥까지 남은 거리 + 여유입니다.
        float radius = Mathf.Max(0.01f, controller.radius * GroundProbeRadiusRatio);
        float distance = Mathf.Max(
            0.01f,
            controller.height * 0.5f - controller.radius + controller.skinWidth + GroundProbeExtraDistance);

        if (!Physics.SphereCast(
                origin, radius, Vector3.down, out RaycastHit hit,
                distance, ~0, QueryTriggerInteraction.Ignore))
        {
            return false;
        }

        groundNormal = hit.normal;
        return true;
    }

    /// <summary>
    /// 경사면을 따라 미끄러지는 속도를 한 tick 진행합니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <paramref name="slopeLimitDegrees"/> 이하의 완만한 경사에서는 미끄러지지 않습니다 —
    /// 남아 있던 속도만 마찰로 지웁니다. 그보다 가파르면 <b>경사면을 따라 작용하는 중력
    /// 성분</b>(|gravity| × sin θ)으로 가속하므로, 경사가 가파를수록 빨리 미끄러집니다.
    /// </para>
    /// <para>
    /// 마찰이 가속과 균형을 이루는 지점에서 속도가 멎고, 그 위로 <paramref name="maxSpeed"/>가
    /// 상한을 둡니다. 상한이 없으면 긴 비탈에서 끝없이 빨라져 지형을 통과합니다.
    /// </para>
    /// <para>
    /// 공중에서는 0입니다. 뜬 동안의 수평 관성은
    /// <see cref="ResolveHorizontalVelocity"/>가 따로 맡습니다 — 두 곳에서 같은 속도를
    /// 더하면 두 배로 날아갑니다.
    /// </para>
    /// </remarks>
    public static Vector3 CalculateSlideVelocity(
        Vector3 current,
        Vector3 groundNormal,
        bool isGrounded,
        float slopeLimitDegrees,
        float gravity,
        float friction,
        float stopDeceleration,
        float maxSpeed,
        float deltaTime)
    {
        if (deltaTime < 0f || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime))
            throw new ArgumentOutOfRangeException(nameof(deltaTime));

        if (!isGrounded) return Vector3.zero;

        float angle = Vector3.Angle(groundNormal, Vector3.up);
        if (IsStandableSlope(groundNormal, slopeLimitDegrees))
        {
            // 설 수 있는 바닥에 닿는 순간 발이 땅을 잡습니다. 경사 마찰로 지우면
            // 비탈에서 얻은 속도가 평지에서 몇 초나 뒤로 밀고 갑니다.
            return Vector3.MoveTowards(current, Vector3.zero, stopDeceleration * deltaTime);
        }

        Vector3 downhill = Vector3.ProjectOnPlane(Vector3.down, groundNormal);
        if (downhill.sqrMagnitude < 0.000001f) return Vector3.zero;

        float acceleration = Mathf.Abs(gravity) * Mathf.Sin(angle * Mathf.Deg2Rad);
        Vector3 next = current + downhill.normalized * acceleration * deltaTime;
        next = Vector3.MoveTowards(next, Vector3.zero, friction * deltaTime);

        return Vector3.ClampMagnitude(next, maxSpeed);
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

        // 미끄러짐 속도는 확정 snapshot에 실리지 않습니다. 재실행이 접지 법선에서
        // 다시 만들어 내므로 여기서 비웁니다 — 게스트 예측도 같은 자리에서 비웁니다.
        _slideVelocity = Vector3.zero;
        _hasGroundBeforeMove = false;
        _groundNormalBeforeMove = Vector3.up;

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
