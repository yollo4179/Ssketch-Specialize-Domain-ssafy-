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
        context.Animator.SetMovement(Vector2.zero, false);
        context.Animator.TriggerBasicAttack();
    }

    public void Tick(PlayerStateContext context, float deltaTime)
    {
        _elapsedTime += deltaTime;
        context.Motor.MoveVertical(deltaTime);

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
}
