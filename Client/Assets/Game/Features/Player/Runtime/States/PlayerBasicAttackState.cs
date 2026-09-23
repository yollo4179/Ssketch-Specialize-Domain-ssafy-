using System;
using UnityEngine;

/// <summary>
/// 좌클릭 기본 공격을 한 번 재생하고 완료 후 지상 상태로 복귀합니다.
/// 공격 애니메이션 이름과 판정 시점은 PlayerAnimationConfig에서 설정합니다.
/// </summary>
public sealed class PlayerBasicAttackState : ICharacterState<PlayerStateContext>
{
    private readonly CharacterStateMachine<PlayerStateContext> _stateMachine;
    private ICharacterState<PlayerStateContext> _groundedState;
    private ICharacterState<PlayerStateContext> _airborneState;
    private float _elapsedTime;
    private bool _enteredAnimation;
    private bool _resolvedHit;

    public PlayerBasicAttackState(
        CharacterStateMachine<PlayerStateContext> stateMachine)
    {
        _stateMachine = stateMachine
            ?? throw new ArgumentNullException(nameof(stateMachine));
    }

    public void BindTransitions(
        ICharacterState<PlayerStateContext> groundedState,
        ICharacterState<PlayerStateContext> airborneState)
    {
        _groundedState = groundedState
            ?? throw new ArgumentNullException(nameof(groundedState));
        _airborneState = airborneState
            ?? throw new ArgumentNullException(nameof(airborneState));
    }

    public void Enter(PlayerStateContext context)
    {
        _elapsedTime = 0f;
        _enteredAnimation = false;
        _resolvedHit = false;

        // 예전에는 여기서 이동 파라미터를 0으로 고정했습니다. 그러면 공격하는 동안 하체가
        // 정지 자세로 묶여, 이동을 허용해도 미끄러지는 것처럼 보입니다. Tick이 매 프레임
        // 실제 입력으로 갱신하므로 여기서는 건드리지 않습니다.
        context.Animator.TriggerBasicAttack();
    }

    public void Tick(PlayerStateContext context, float deltaTime)
    {
        _elapsedTime += deltaTime;

        // 공격 중에도 이동할 수 있어야 합니다(요구사항). 상체 마스크 레이어가 공격을
        // 재생하는 동안 하체는 계속 로코모션을 재생하도록 입력을 그대로 흘려보냅니다.
        PlayerInputFrame input = context.Input;
        eKeyState runState = input.GetState(ePlayerInputAction.Run);
        bool isRunning = runState == eKeyState.Down || runState == eKeyState.Pressing;

        context.Motor.MoveHorizontal(input.Move, isRunning, deltaTime);
        context.Animator.SetMovement(input.Move, isRunning);

        context.Motor.MoveVertical(deltaTime);

        ResolveHit(context);

        if (!context.Motor.IsGrounded)
        {
            _stateMachine.ChangeState(_airborneState);
            return;
        }

        if (context.Animator.TryGetBasicAttackProgress(
                out float normalizedTime))
        {
            _enteredAnimation = true;
            if (normalizedTime
                >= context.AnimationConfig.AttackExitNormalizedTime)
            {
                _stateMachine.ChangeState(_groundedState);
            }

            return;
        }

        if (_enteredAnimation
            || _elapsedTime >= context.AnimationConfig.AttackEnterTimeout)
        {
            _stateMachine.ChangeState(_groundedState);
        }
    }

    public void Exit(PlayerStateContext context)
    {
    }

    /// <summary>
    /// 휘두른 팔이 닿았는지 한 번만 판정합니다(CHS-019).
    /// </summary>
    /// <remarks>
    /// <b>오프라인 전용</b>입니다. 접속 중에는 호스트가
    /// <c>HostAuthorityCombatPresenter</c>에서 확정하며, 여기서도 때리면 같은 타격이
    /// 두 번 들어갑니다. 수치는 양쪽 다 <see cref="BareHandAttack"/>에서 가져옵니다.
    /// </remarks>
    private void ResolveHit(PlayerStateContext context)
    {
        if (_resolvedHit || _elapsedTime < BareHandAttack.HitDelaySeconds) return;
        _resolvedHit = true;

        if (MatchIdentity.IsNetworked) return;

        // 몸이 보는 방향으로 휘두릅니다. 루트 Transform은 회전하지 않고 시각 루트만
        // 도는 구조라(CharacterMotor.VisualYaw) transform.forward를 쓰면 늘 같은 쪽을 칩니다.
        Transform attacker = context.Motor.transform;
        Vector3 aim = Quaternion.Euler(0f, context.Motor.VisualYaw, 0f) * Vector3.forward;

        if (BareHandAttack.TryFindTarget(attacker, aim, out StunnableActor target))
        {
            BareHandAttack.ApplyImpact(
                target, aim, context.PoolScope,
                DuelCombatEscalation.PushScale, DuelCombatEscalation.LaunchSpeed);
        }
    }
}
