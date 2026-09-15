using System;
using UnityEngine;

/// <summary>
/// 원격 <see cref="CharacterState"/>를 Animator 파라미터로 옮깁니다.
/// </summary>
/// <remarks>
/// Animator를 직접 건드리지 않고 <see cref="PlayerAnimatorDriver"/>를 통해서만 씁니다.
/// 로컬과 원격이 <b>같은 어댑터</b>를 거치면 파라미터 이름과 의미가 어긋날 자리가
/// 없어집니다. 명세 §6이 요구하는 "네트워크가 애니메이션 클립명을 모른다"도 자연히
/// 지켜집니다 — 클립명은 <see cref="PlayerAnimationConfig"/> 안에만 있습니다.
///
/// <b>속도 → 파라미터 환산에 함정이 있습니다.</b> 로컬은 <c>Speed</c>에 입력 벡터의
/// <c>sqrMagnitude</c>(0~1)를 넣고 걷기/달리기는 <c>Run</c> bool로 가릅니다. 명세의 예시처럼
/// m/s 속력을 그대로 넣으면 원격 캐릭터는 걷기만 해도 항상 최고 속도 모션이 됩니다.
/// 그래서 여기서는 <b>로컬과 같은 방식</b>으로 되돌립니다 — 움직이면 크기 1, 멈추면 0,
/// 달리기는 flags의 Sprinting.
/// </remarks>
public sealed class RemoteAnimatorDriver
{
    private readonly PlayerAnimatorDriver _animator;
    private readonly PlayerNetworkConfig _config;

    private bool _wasGrounded = true;
    private bool _wasJumping;
    private bool _hasActionSequence;
    private ushort _lastActionSequence;

    public RemoteAnimatorDriver(PlayerAnimatorDriver animator, PlayerNetworkConfig config)
    {
        _animator = animator ? animator : throw new ArgumentNullException(nameof(animator));
        _config = config ? config : throw new ArgumentNullException(nameof(config));
    }

    /// <summary>
    /// 마지막으로 재생을 시작한 Action입니다. 상호작용 연출을 붙일 때 씁니다.
    /// </summary>
    public CharacterActionState CurrentAction { get; private set; } = CharacterActionState.None;

    /// <summary>Action이 시작된 뒤 흐른 서버 tick 수입니다. 진행률 보정에 씁니다.</summary>
    public uint ActionElapsedTicks { get; private set; }

    public void Apply(in CharacterState state, uint serverTick)
    {
        ApplyLocomotion(state);
        ApplyAirborne(state);
        ApplyAction(state, serverTick);
    }

    /// <summary>호스트 권위 상태를 같은 로컬/원격 Animator 규칙으로 적용합니다.</summary>
    public void Apply(in HostCharacterState state, uint hostTick)
    {
        Apply(ToAnimationState(state), hostTick);
        _animator.SetStunned(state.IsStunned && state.IsStunnedAt(hostTick));
    }

    private void ApplyLocomotion(in CharacterState state)
    {
        float speed = state.HorizontalSpeed;
        bool moving = speed > _config.AnimatorIdleThreshold;

        Vector2 input = Vector2.zero;
        if (moving)
        {
            // 월드 속도를 캐릭터가 바라보는 방향 기준으로 되돌립니다. 그래야 옆걸음이
            // 옆걸음으로 보입니다 — 로컬이 카메라 기준 입력을 넣는 것과 같은 공간입니다.
            input = ToFacingRelativeInput(state.Velocity, state.Yaw);
        }

        _animator.SetMovement(input, state.IsSprinting);
    }

    private void ApplyAirborne(in CharacterState state)
    {
        bool grounded = state.IsGrounded;
        bool jumping = state.IsJumping;

        // Jump와 Grounded는 로컬에서도 Trigger입니다. 상태가 바뀌는 순간에만 당깁니다 —
        // 매 snapshot마다 당기면 30Hz로 재시작해서 점프 모션이 첫 프레임에 갇힙니다.
        if (jumping && !_wasJumping) _animator.TriggerJump();
        if (grounded && !_wasGrounded) _animator.TriggerGrounded();

        _wasJumping = jumping;
        _wasGrounded = grounded;
    }

    /// <summary>
    /// 명세 §6: <c>ActionSequence</c>가 바뀔 때만 1회 재생합니다.
    /// </summary>
    /// <remarks>
    /// <c>ActionStartTick</c>의 기준 시계는 서버와 확정되지 않았습니다(Q5). 클라이언트가
    /// 보낸 tick을 서버가 그대로 중계하면 남의 시계라 해석할 수 없습니다. 그래서 값이
    /// 그럴듯할 때만 경과 tick으로 쓰고, 아니면 0으로 둡니다 — 틀린 보정을 하느니
    /// 처음부터 재생하는 편이 낫습니다.
    /// </remarks>
    private void ApplyAction(in CharacterState state, uint serverTick)
    {
        if (state.ActionState == CharacterActionState.None)
        {
            CurrentAction = CharacterActionState.None;
            return;
        }

        bool changed = !_hasActionSequence ||
            SequenceComparison.IsNewer(state.ActionSequence, _lastActionSequence);
        if (!changed) return;

        _hasActionSequence = true;
        _lastActionSequence = state.ActionSequence;
        CurrentAction = state.ActionState;

        uint elapsed = unchecked(serverTick - state.ActionStartTick);
        ActionElapsedTicks = elapsed <= 90u ? elapsed : 0u; // 3초(30Hz) 넘으면 신뢰하지 않는다

        // Interact/Emote 전용 파라미터는 아직 Animator Controller에 없습니다. 지금은
        // 기본 공격 Trigger를 빌려 "무언가 했다"만 표현하고, 전용 클립이 생기면
        // PlayerAnimationConfig에 파라미터를 추가해 여기서 갈라 씁니다.
        _animator.TriggerBasicAttack();
    }

    /// <summary>월드 속도를 캐릭터가 바라보는 방향 기준의 정규화 입력으로 바꿉니다.</summary>
    public static Vector2 ToFacingRelativeInput(Vector3 worldVelocity, float yaw)
    {
        float yawRadians = yaw * Mathf.Deg2Rad;
        float sin = Mathf.Sin(yawRadians);
        float cos = Mathf.Cos(yawRadians);
        float forward = worldVelocity.z * cos + worldVelocity.x * sin;
        float right = worldVelocity.x * cos - worldVelocity.z * sin;
        return new Vector2(right, forward).normalized;
    }

    private static CharacterState ToAnimationState(in HostCharacterState state)
    {
        CharacterStateFlags flags = CharacterStateFlags.None;
        if (state.IsGrounded) flags |= CharacterStateFlags.Grounded;
        if (state.IsSprinting) flags |= CharacterStateFlags.Sprinting;
        if (state.IsJumping) flags |= CharacterStateFlags.Jumping;
        if (state.IsFalling) flags |= CharacterStateFlags.Falling;

        return new CharacterState(
            state.Position,
            state.Yaw,
            state.TotalVelocity,
            flags,
            CharacterActionState.None,
            0,
            0u);
    }
}
