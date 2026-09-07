using System;
using UnityEngine;

/// <summary>
/// 원격 플레이어 하나를 호스트 확정 상태로 그립니다 (표준안의 RemoteInterpolated 전략).
/// </summary>
/// <remarks>
/// 버퍼에서 <b>조금 과거</b>를 꺼내 그립니다. 지금 시점을 그리면 다음 스냅샷이 올 때까지
/// 그릴 것이 없어 멈췄다 튀기를 반복합니다. 66~100ms 뒤를 그리면 항상 앞뒤 두 개가 있어
/// 사이를 이을 수 있습니다.
///
/// 이동은 <c>CharacterController</c>가 아니라 Transform으로 직접 넣습니다. 원격 캐릭터는
/// 물리로 움직이는 것이 아니라 호스트가 말한 위치에 놓이는 것이고, 컨트롤러를 쓰면
/// 로컬 플레이어와 서로 밀어내 떨립니다.
///
/// 기존 <see cref="OnlineCharacter"/>와 나눠 둔 이유는 담는 상태가 다르기 때문입니다.
/// 이쪽은 모터 속도와 외력 속도가 분리돼 있고 기절·운반 같은 확정 플래그가 있습니다.
/// 3003/3004 경로가 걷히면 저쪽이 사라집니다.
/// </remarks>
[DisallowMultipleComponent]
public sealed class HostAuthorityRemoteCharacter : MonoBehaviour
{
    private HostSnapshotBuffer _buffer;
    private PlayerNetworkConfig _config;
    private RemoteAnimatorDriver _animatorDriver;
    private Transform _visualRoot;
    private Func<float> _clock;

    private bool _hasRendered;

    public uint EntityIdentifier => _buffer?.EntityIdentifier ?? 0u;

    /// <summary>마지막으로 그린 상태입니다. 이름표나 대상 판정에 씁니다.</summary>
    public HostCharacterState LastRenderedState { get; private set; }

    /// <summary>아직 확정 상태를 하나도 받지 못했으면 true입니다.</summary>
    public bool IsWaitingForFirstSnapshot => !_hasRendered;

    public void Configure(
        HostSnapshotBuffer buffer,
        PlayerNetworkConfig config,
        PlayerAnimatorDriver animator,
        Transform visualRoot,
        Func<float> clock = null)
    {
        _buffer = buffer ?? throw new ArgumentNullException(nameof(buffer));
        _config = config ? config : throw new ArgumentNullException(nameof(config));
        _visualRoot = visualRoot ? visualRoot : throw new ArgumentNullException(nameof(visualRoot));
        _animatorDriver = new RemoteAnimatorDriver(animator, config);
        _clock = clock ?? (() => Time.unscaledTime);
        _hasRendered = false;
    }

    private void LateUpdate()
    {
        if (_buffer == null || !_buffer.HasAny) return;

        float now = _clock();
        float renderTime = now - _config.InterpolationDelaySeconds;
        if (!_buffer.TrySample(renderTime,
                out HostCharacterSnapshot from, out HostCharacterSnapshot to, out float t))
            return;

        HostCharacterState state = Blend(from, to, t, renderTime);

        transform.position = state.Position;
        _visualRoot.rotation = Quaternion.Euler(0f, state.Yaw, 0f);

        LastRenderedState = state;
        _hasRendered = true;

        // Animator는 기존 3003/3004 경로의 상태 타입을 받습니다. 호스트 확정 상태를
        // 그 모양으로 옮겨 넘깁니다 — 애니메이션 규칙까지 두 벌로 만들 이유는 없습니다.
        _animatorDriver.Apply(ToAnimationState(state), to.HostTick);
    }

    /// <summary>
    /// 두 확정 상태 사이를 잇습니다.
    /// </summary>
    private HostCharacterState Blend(
        in HostCharacterSnapshot from, in HostCharacterSnapshot to, float t, float renderTime)
    {
        // 호스트가 순간이동이라고 표시했으면 이어 그리지 않습니다.
        if (to.State.IsTeleport) return to.State;

        if (t <= 1f)
        {
            // 두 상태가 너무 멀면 이동이 아니라 순간이동입니다. 이어 그리면 캐릭터가
            // 맵을 가로질러 미끄러집니다.
            if ((to.State.Position - from.State.Position).sqrMagnitude >
                _config.SnapDistance * _config.SnapDistance)
                return to.State;

            return WithPositionAndYaw(
                to.State,
                Vector3.Lerp(from.State.Position, to.State.Position, t),
                Mathf.LerpAngle(from.State.Yaw, to.State.Yaw, t));
        }

        // 외삽 구간입니다. 상한을 두지 않으면 연결이 끊긴 캐릭터가 끝없이 날아갑니다.
        float overshoot = Mathf.Min(
            renderTime - to.ReceivedAt, _config.MaximumExtrapolationSeconds);
        if (overshoot < 0f) overshoot = 0f;

        return WithPositionAndYaw(
            to.State,
            to.State.Position + to.State.TotalVelocity * overshoot,
            to.State.Yaw);
    }

    private static HostCharacterState WithPositionAndYaw(
        in HostCharacterState state, Vector3 position, float yaw) =>
        new HostCharacterState(
            position, yaw,
            state.MotorVelocity, state.ExternalVelocity,
            state.Flags, state.MovementMode, state.MoveSpeedRate,
            state.StunUntilTick, state.NextJumpTick, state.StateRevision,
            state.LastResolvedInputTick, state.LastEffectIdentifier,
            state.CarriedPaintingEntityIdentifier);

    /// <summary>
    /// 호스트 확정 상태를 Animator가 아는 모양으로 옮깁니다.
    /// </summary>
    /// <remarks>
    /// 속도는 <b>총 속도</b>를 넘깁니다. 모터 속도만 넘기면 넉백으로 날아가는 동안
    /// Idle 애니메이션이 재생됩니다.
    /// </remarks>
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

            // 상호작용 연출은 기존 경로가 ActionState로 나릅니다. 호스트 권위 경로의
            // actionId는 아직 정의가 합의되지 않아 None으로 둡니다 — 모르는 값을
            // 임의로 매핑하면 남의 화면에서 엉뚱한 동작이 재생됩니다.
            CharacterActionState.None,
            0,
            0u);
    }
}
