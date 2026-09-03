using System;
using UnityEngine;

/// <summary>
/// 원격 플레이어 하나를 화면에 그립니다 (명세 §8의 OnlineCharacter).
/// </summary>
/// <remarks>
/// 버퍼에서 <b>조금 과거</b>를 꺼내 그립니다. 지금 시점을 그리면 다음 snapshot이 올 때까지
/// 그릴 것이 없어 멈췄다 튀기를 반복합니다. 66~100ms 뒤를 그리면 항상 앞뒤 두 개가 있어
/// 사이를 이을 수 있습니다(Jira).
///
/// 이동은 <c>CharacterController</c>가 아니라 Transform으로 직접 넣습니다. 원격 캐릭터는
/// 물리로 움직이는 것이 아니라 서버가 말한 위치에 놓이는 것이고, 컨트롤러를 쓰면
/// 로컬 플레이어와 서로 밀어내 떨립니다.
/// </remarks>
[DisallowMultipleComponent]
public sealed class OnlineCharacter : MonoBehaviour
{
    private CharacterSnapshotBuffer _buffer;
    private PlayerNetworkConfig _config;
    private RemoteAnimatorDriver _animatorDriver;
    private Transform _visualRoot;
    private Func<float> _clock;

    private bool _hasRendered;
    private float _lastRenderedAt;

    public ushort EntityIdentifier => _buffer?.EntityIdentifier ?? (ushort)0;
    public ulong PlayerIdentifier => _buffer?.PlayerIdentifier ?? 0UL;

    /// <summary>마지막으로 그린 상태입니다. 이름표나 상호작용 대상 판정에 씁니다.</summary>
    public CharacterState LastRenderedState { get; private set; }

    /// <summary>아직 snapshot을 하나도 받지 못했으면 true입니다.</summary>
    public bool IsWaitingForFirstSnapshot => !_hasRendered;

    public void Configure(
        CharacterSnapshotBuffer buffer,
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
                out CharacterSnapshot from, out CharacterSnapshot to, out float t))
            return;

        CharacterState state = Blend(from, to, t, renderTime);
        ApplyTransform(state);

        CharacterState animationState = ResolveAnimationState(state, now);

        LastRenderedState = state;
        _hasRendered = true;
        _lastRenderedAt = now;
        _animatorDriver.Apply(animationState, to.ServerTick);
    }

    /// <summary>
    /// 송신자가 수평 속도를 0으로 보냈지만 위치가 움직였다면 화면상 이동량으로 복원합니다.
    /// </summary>
    /// <remarks>
    /// 위치는 서버 snapshot으로 정상 이동하는데 Velocity가 0이면 Animator는 계속 Idle에
    /// 머물러 캐릭터가 미끄러집니다. 새 송신 코드는 실제 위치 변화량을 보내지만, 이미
    /// 실행 중인 구버전 클라이언트와도 섞여 테스트할 수 있도록 수신 측에도 안전망을 둡니다.
    /// 순간이동은 걷기로 오인하지 않도록 <see cref="PlayerNetworkConfig.SnapDistance"/>보다
    /// 큰 변화에서는 복원하지 않습니다.
    /// </remarks>
    private CharacterState ResolveAnimationState(in CharacterState state, float now)
    {
        if (!_hasRendered || state.HorizontalSpeed > _config.AnimatorIdleThreshold)
            return state;

        float elapsed = now - _lastRenderedAt;
        if (elapsed <= Mathf.Epsilon) return state;

        Vector3 displacement = state.Position - LastRenderedState.Position;
        Vector2 horizontalDisplacement = new Vector2(displacement.x, displacement.z);
        if (horizontalDisplacement.sqrMagnitude <= Mathf.Epsilon ||
            horizontalDisplacement.sqrMagnitude > _config.SnapDistance * _config.SnapDistance)
            return state;

        Vector3 observedVelocity = displacement / elapsed;
        if (new Vector2(observedVelocity.x, observedVelocity.z).magnitude <=
            _config.AnimatorIdleThreshold)
            return state;

        return new CharacterState(
            state.Position,
            state.Yaw,
            new Vector3(observedVelocity.x, state.Velocity.y, observedVelocity.z),
            state.Flags,
            state.ActionState,
            state.ActionSequence,
            state.ActionStartTick);
    }

    /// <summary>
    /// 두 snapshot 사이를 잇습니다. <paramref name="t"/>가 1을 넘으면 다음 snapshot이
    /// 늦은 것이므로 제한된 시간만 최신 속도로 밀어 봅니다.
    /// </summary>
    private CharacterState Blend(
        in CharacterSnapshot from, in CharacterSnapshot to, float t, float renderTime)
    {
        if (t <= 1f)
        {
            // 두 snapshot이 너무 멀면 이동이 아니라 순간이동입니다. 이어 그리면
            // 캐릭터가 맵을 가로질러 미끄러지므로 목표 지점에 그대로 붙입니다.
            if ((to.State.Position - from.State.Position).sqrMagnitude >
                _config.SnapDistance * _config.SnapDistance)
                return to.State;

            return new CharacterState(
                Vector3.Lerp(from.State.Position, to.State.Position, t),
                Mathf.LerpAngle(from.State.Yaw, to.State.Yaw, t),
                Vector3.Lerp(from.State.Velocity, to.State.Velocity, t),
                to.State.Flags,
                to.State.ActionState,
                to.State.ActionSequence,
                to.State.ActionStartTick);
        }

        // 외삽 구간입니다. 상한을 두지 않으면 연결이 끊긴 캐릭터가 끝없이 날아갑니다.
        float overshoot = Mathf.Min(
            renderTime - to.ReceivedAt, _config.MaximumExtrapolationSeconds);
        if (overshoot < 0f) overshoot = 0f;

        return new CharacterState(
            to.State.Position + to.State.Velocity * overshoot,
            to.State.Yaw,
            to.State.Velocity,
            to.State.Flags,
            to.State.ActionState,
            to.State.ActionSequence,
            to.State.ActionStartTick);
    }

    /// <summary>
    /// 보간 결과를 그대로 넣습니다. 부드러움은 여기서가 아니라 renderTime을 과거로
    /// 미뤄 둔 데서 나옵니다 — 여기서 한 번 더 Lerp하면 지연만 두 배가 됩니다.
    /// </summary>
    private void ApplyTransform(in CharacterState state)
    {
        transform.position = state.Position;
        _visualRoot.rotation = Quaternion.Euler(0f, state.Yaw, 0f);
    }
}
