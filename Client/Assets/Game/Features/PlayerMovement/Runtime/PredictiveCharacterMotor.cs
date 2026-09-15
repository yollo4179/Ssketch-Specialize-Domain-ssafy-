using System;
using UnityEngine;

/// <summary>
/// 로컬 예측과 재실행(replay)에 쓰는, <b>같은 입력이면 같은 결과가 나오는</b> 모터입니다.
/// </summary>
/// <remarks>
/// 기존 <see cref="CharacterMotor"/>와 나눠 둔 이유는 시간 처리 방식이 다르기 때문입니다.
/// 저쪽은 <c>Time.deltaTime</c>으로 프레임마다 한 번 움직이고, 이쪽은 <b>고정 dt로 여러 번</b>
/// 움직입니다 — 재조정할 때 확정 상태로 되돌린 뒤 밀린 입력을 한 프레임 안에 몰아서
/// 다시 실행해야 하기 때문입니다.
///
/// 표준안이 담당 B에게 요구한 "공유 모터"가 붙으면 이 클래스는 그 계약으로 교체됩니다.
/// 그때까지 클라이언트가 자기 예측을 개발할 수 있도록 같은 규칙을 옮겨 둔 것입니다.
/// 규칙이 어긋나면 어긋난 만큼 재조정이 튀므로, <see cref="PlayerMovementConfig"/>의 값을
/// 양쪽이 공유해야 합니다.
///
/// <b>이 클래스는 소리를 내거나 이펙트를 만들지 않습니다.</b> replay 중에 같은 발사가 여러
/// 번 재생되면 안 되기 때문이며, 표준안이 명시적으로 금지한 항목입니다.
/// </remarks>
public sealed class PredictiveCharacterMotor
{
    private readonly CharacterController _controller;
    private readonly Transform _transform;
    private readonly PlayerMovementConfig _config;

    /// <summary>직전 tick의 조준 여부입니다. 호스트 <see cref="CharacterMotor"/>와 같은
    /// 입력 순서를 보므로 같은 tick을 조준 진입으로 잡습니다(S15P21D204-425).</summary>
    private bool _wasAiming;

    /// <summary>가파른 경사에서 밀려 내려가는 속도입니다. 호스트 모터의 같은 이름 필드와
    /// 같은 규칙으로 갱신됩니다.</summary>
    private Vector3 _slideVelocity;

    public PredictiveCharacterMotor(CharacterController controller, PlayerMovementConfig config)
    {
        _controller = controller ? controller : throw new ArgumentNullException(nameof(controller));
        _config = config ? config : throw new ArgumentNullException(nameof(config));
        _transform = controller.transform;
    }

    /// <summary>지금 예측하고 있는 상태입니다.</summary>
    public HostCharacterState State { get; private set; }

    /// <summary>
    /// 확정 상태로 되돌립니다. 재실행은 여기서 시작합니다.
    /// </summary>
    /// <remarks>
    /// 위치만 되돌리면 안 됩니다. 모터 속도, 외력 속도, 접지·점프 타이머까지 되돌려야
    /// 같은 입력이 같은 결과를 냅니다 — 표준안이 열거한 항목 그대로입니다.
    ///
    /// <c>CharacterController</c>를 잠깐 끄는 것은 <c>transform.position</c> 대입이
    /// 콜라이더 상태와 어긋나는 것을 막기 위해서입니다. 켜 둔 채 대입하면 다음
    /// <c>Move</c>가 이전 위치를 기준으로 밀어내 캐릭터가 벽을 뚫거나 튕깁니다.
    /// </remarks>
    public void Restore(in HostCharacterState state)
    {
        bool wasEnabled = _controller.enabled;
        _controller.enabled = false;
        _transform.position = state.Position;
        _controller.enabled = wasEnabled;

        State = state;

        // 확정 상태에는 미끄러짐 속도가 실리지 않습니다(와이어에 자리가 없음). 재실행은
        // 접지 법선에서 다시 만들어 내므로 여기서는 비웁니다 — 호스트 RestoreState 와
        // 같은 처리입니다.
        _slideVelocity = Vector3.zero;
    }

    /// <summary>
    /// 명령 하나를 고정 dt로 적용합니다.
    /// </summary>
    /// <param name="command">적용할 입력입니다.</param>
    /// <param name="deltaTime">호스트와 같은 고정 dt입니다(1 / simulationHz).</param>
    /// <returns>적용 뒤의 상태입니다.</returns>
    public HostCharacterState Step(in PlayerInputCommand command, float deltaTime)
    {
        HostCharacterState previous = State;

        // 기절 중에는 조작을 받지 않습니다. 다만 중력과 외력은 계속 흐릅니다 —
        // 표준안: "정지 중에도 중력/외력/기절 타이머는 진행한다".
        // Stunned 플래그만 보면 한 번 설정된 플래그를 이 Step이 다시 보존하면서 영구
        // 기절이 됩니다. 시작과 종료의 단일 근거는 Host가 보낸 stunUntilTick입니다.
        bool stunned = previous.IsStunnedAt(command.InputTick);

        Vector3 motor = previous.MotorVelocity;
        Vector3 external = previous.ExternalVelocity;

        Vector2 move = Vector2.zero;
        Vector3 horizontal = Vector3.zero;
        if (!stunned)
        {
            // 입력은 이미 월드 기준입니다. 카메라 변환은 송신 경계에서 끝났습니다.
            move = new Vector2(
                HostAuthorityProtocol.DecodeMoveAxis(command.MoveX),
                HostAuthorityProtocol.DecodeMoveAxis(command.MoveZ));

            if (move.sqrMagnitude > 1f) move = move.normalized;

            bool sprinting = (command.HeldButtons & HeldInputButtons.Sprint) != 0;
            float speed = sprinting ? _config.RunSpeed : _config.WalkSpeed;

            // 호스트가 정한 배율(운반 감속 등)을 그대로 씁니다. 클라이언트가 스스로
            // 판단하면 호스트와 다른 속도로 예측해 매 스냅샷마다 재조정이 튑니다.
            speed *= previous.MoveSpeedRate;

            horizontal = new Vector3(move.x, 0f, move.y) * speed;
        }

        // 발밑 경사는 수평 Move 전에 한 번만 잽니다. 미끄러짐, 점프 방향, 오르막 억제가
        // 모두 같은 법선을 봐야 호스트 CharacterMotor와 결과가 갈라지지 않습니다.
        bool hasGround = CharacterMotor.TryGetGroundNormal(_controller, out Vector3 groundNormal);

        // 미끄러지는 급경사에서는 오르막 성분이 실제로는 막혀 이동이 되지 않습니다.
        // 호스트와 같은 자리에서 같은 함수로 지웁니다.
        if (hasGround && !CharacterMotor.IsStandableSlope(groundNormal, _config.SlideSlopeLimit))
        {
            horizontal = CharacterMotor.RemoveUphillComponent(horizontal, groundNormal);
        }

        // 공중에서는 발을 뗀 순간의 속도를 유지합니다. previous.MotorVelocity 의 수평
        // 성분이 곧 그 값입니다 — 이미 스냅샷에 실려 재조정으로 복원되므로 별도 필드도,
        // 와이어 변경도 필요 없습니다.
        // 발이 떨어지는 순간 미끄러지던 속도를 공중 관성으로 넘깁니다. 호스트
        // CharacterMotor와 같은 순서여야 합니다 — 한쪽만 넘기면 점프할 때마다 예측과
        // 확정이 수평으로 갈라져 착지할 때 캐릭터가 되감깁니다.
        if (!previous.IsGrounded && _slideVelocity.sqrMagnitude > 0f)
        {
            motor += new Vector3(_slideVelocity.x, 0f, _slideVelocity.z);
            _slideVelocity = Vector3.zero;
        }

        Vector3 airborne = new Vector3(motor.x, 0f, motor.z);
        horizontal = CharacterMotor.ResolveHorizontalVelocity(
            horizontal, airborne, previous.IsGrounded,
            _config.AirAcceleration, _config.GroundAcceleration, _config.GroundDeceleration,
            deltaTime);

        // 가파른 경사에서는 중력을 따라 미끄러집니다. 호스트와 같은 식이어야 합니다.
        Vector3 slide = CharacterMotor.CalculateSlideVelocity(
            _slideVelocity,
            groundNormal,
            previous.IsGrounded && hasGround,
            _config.SlideSlopeLimit,
            _config.Gravity,
            _config.SlideFriction,
            _config.SlideStopDeceleration,
            _config.MaxSlideSpeed,
            deltaTime);
        _slideVelocity = slide;

        // Restore 직후 CharacterController.isGrounded는 과거 위치의 값을 잠시 돌려줄 수
        // 있습니다. 복원한 snapshot의 접지 flag를 첫 수평 Move 전 점프 판정에 씁니다.
        bool canJump = previous.IsGrounded;
        float vertical = motor.y;

        // 점프는 edge입니다. 쿨다운(nextJumpTick)을 넘겨야 하고, 접지 상태여야 합니다.
        uint nextJumpTick = previous.NextJumpTick;
        bool jumped = false;

        // 급경사에서는 똑바로 위가 아니라 경사면 바깥을 향해 뛰어오릅니다. 호스트
        // CharacterMotor.BeginJump와 같은 함수를, 같은 Move 전 법선으로 불러야 합니다.
        Vector3 jumpHorizontal = Vector3.zero;
        if (!stunned && canJump && (command.PressedButtons & PressedInputButtons.Jump) != 0 &&
            !SequenceComparison.IsNewer(nextJumpTick, command.InputTick))
        {
            Vector3 jump = CharacterMotor.CalculateJumpVelocity(
                groundNormal, hasGround, _config.SlideSlopeLimit,
                _config.SlopeJumpNormalBlend, _config.SlopeJumpMinHeightScale,
                _config.SlopeJumpFalloffDegrees, _config.JumpHeight, _config.Gravity);
            vertical = jump.y;
            jumpHorizontal = new Vector3(jump.x, 0f, jump.z);
            jumped = true;
        }

        // 권위 CharacterMotor와 같은 순서로 수평/외력을 먼저, 수직을 다음 Move로
        // 처리합니다. 하나의 대각 Move로 합치면 경사면과 계단의 충돌·접지 결과가 달라져
        // 30Hz 확정 snapshot마다 로컬 예측이 되감깁니다.
        _controller.Move((horizontal + slide + external) * deltaTime);

        // 호스트는 수평 Move 뒤에 BeginJump를 불러 이번 tick의 Move에는 도약 수평
        // 성분을 넣지 않고 다음 tick 관성으로만 넘깁니다. 순서를 맞춥니다.
        horizontal += jumpHorizontal;

        vertical = CharacterMotor.CalculateVerticalVelocity(
            vertical,
            canJump,
            _controller.isGrounded,
            _config.GroundedVelocity,
            _config.Gravity,
            deltaTime);
        _controller.Move(Vector3.up * vertical * deltaTime);

        // 외력은 매 step 감쇠합니다. 수평 성분만 줄이는 것은 수직 넉백이 중력으로
        // 자연스럽게 사라지기 때문입니다.
        if (external.sqrMagnitude > 0f)
        {
            Vector3 horizontalExternal = new Vector3(external.x, 0f, external.z);
            horizontalExternal = Vector3.MoveTowards(
                horizontalExternal, Vector3.zero, _config.KnockbackDamping * deltaTime);
            external = new Vector3(horizontalExternal.x, 0f, horizontalExternal.z);
        }

        bool groundedAfter = _controller.isGrounded;
        HostCharacterFlags flags = HostCharacterFlags.None;
        if (groundedAfter) flags |= HostCharacterFlags.Grounded;
        if (!stunned && (command.HeldButtons & HeldInputButtons.Sprint) != 0)
            flags |= HostCharacterFlags.Sprinting;
        if (!groundedAfter && vertical > 0f) flags |= HostCharacterFlags.Jumping;
        else if (!groundedAfter && vertical < 0f) flags |= HostCharacterFlags.Falling;
        if (stunned) flags |= HostCharacterFlags.Stunned;
        if (previous.IsCarrying) flags |= HostCharacterFlags.Carrying;

        // 호스트의 CharacterMotor.MoveHorizontalAuthoritative와 <b>같은 식</b>이어야 합니다.
        // 어긋나면 예측과 확정이 달라져 스냅샷을 받을 때마다 몸이 튀니다.
        bool aiming = !stunned && (command.HeldButtons & HeldInputButtons.Aiming) != 0;
        bool aimEntered = aiming && !_wasAiming;
        _wasAiming = aiming;
        Vector3 facing = aiming || _config.FaceCameraDirection
            ? Quaternion.Euler(
                0f, HostAuthorityProtocol.DecodeAimYaw(command.AimYaw), 0f) * Vector3.forward
            : new Vector3(move.x, 0f, move.y);

        // 조준 진입 tick은 보간 없이 즉시 정렬합니다. 호스트도 같은 규칙이므로
        // 예측과 확정이 갈라지지 않습니다.
        float yaw = aimEntered && facing.sqrMagnitude > _config.MovementThreshold
            ? Mathf.Repeat(Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg, 360f)
            : CharacterMotor.CalculateFacingYaw(
                previous.Yaw,
                facing,
                _config.MovementThreshold,
                _config.RotationSpeed,
                deltaTime);

        State = new HostCharacterState(
            _transform.position,
            yaw,
            new Vector3(horizontal.x, vertical, horizontal.z),
            external,
            flags,
            stunned
                ? HostMovementMode.Stunned
                : previous.MovementMode == HostMovementMode.Stunned
                    ? HostMovementMode.Normal
                    : previous.MovementMode,
            previous.MoveSpeedRate,
            stunned ? previous.StunUntilTick : 0u,
            jumped ? unchecked(command.InputTick + JumpCooldownTicks) : nextJumpTick,
            previous.StateRevision,
            previous.LastResolvedInputTick,
            previous.LastEffectIdentifier,
            previous.CarriedPaintingEntityIdentifier);

        return State;
    }

    /// <summary>
    /// 점프 쿨다운입니다. 60Hz에서 약 0.17초입니다.
    /// </summary>
    /// <remarks>
    /// 호스트가 <c>nextJumpTick</c>을 스냅샷으로 내려 주므로 이 값은 <b>확정 전까지의
    /// 예측용</b>입니다. 값이 호스트보다 짧으면 예측이 한 번 더 뛰었다가 재조정에서
    /// 되돌려지고, 그 되돌림이 화면에서 튐으로 보입니다.
    /// </remarks>
    public const uint JumpCooldownTicks = 10;

    /// <summary>넉백을 예측 상태에 더합니다. 확정 결과가 왔을 때 부릅니다.</summary>
    public void ApplyExternalImpulse(Vector3 velocityChange, uint effectIdentifier, uint stunUntilTick)
    {
        HostCharacterState state = State;

        Vector3 external = state.ExternalVelocity +
            new Vector3(velocityChange.x, 0f, velocityChange.z);
        Vector3 motor = state.MotorVelocity;

        // 수직 성분은 외력이 아니라 모터의 수직 속도에 직접 더합니다. 그래야 중력이
        // 자연스럽게 포물선을 그립니다 — 기존 CharacterMotor.ApplyImpulse와 같은 판단입니다.
        motor = new Vector3(motor.x, motor.y + velocityChange.y, motor.z);

        HostCharacterFlags flags = state.Flags;
        if (stunUntilTick != 0) flags |= HostCharacterFlags.Stunned;

        State = new HostCharacterState(
            state.Position, state.Yaw, motor, external, flags,
            stunUntilTick != 0 ? HostMovementMode.Stunned : state.MovementMode,
            state.MoveSpeedRate,
            stunUntilTick != 0 ? stunUntilTick : state.StunUntilTick,
            state.NextJumpTick,
            state.StateRevision,
            state.LastResolvedInputTick,

            // 이 effect를 반영했다고 표시합니다. 같은 것이 다시 오면 무시됩니다.
            SequenceComparison.IsNewer(effectIdentifier, state.LastEffectIdentifier)
                ? effectIdentifier
                : state.LastEffectIdentifier,
            state.CarriedPaintingEntityIdentifier);
    }
}
