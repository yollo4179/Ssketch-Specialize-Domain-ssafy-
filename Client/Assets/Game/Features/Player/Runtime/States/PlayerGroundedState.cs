using System;

/// <summary>
/// 지상 이동을 처리하고 점프, 기본 공격, 낙하 상태로 전환합니다.
/// </summary>
public sealed class PlayerGroundedState : ICharacterState<PlayerStateContext>
{
    private readonly CharacterStateMachine<PlayerStateContext> _stateMachine;
    private ICharacterState<PlayerStateContext> _airborneState;
    private ICharacterState<PlayerStateContext> _attackState;

    public PlayerGroundedState(
        CharacterStateMachine<PlayerStateContext> stateMachine)
    {
        _stateMachine = stateMachine
            ?? throw new ArgumentNullException(nameof(stateMachine));
    }

    public void BindTransitions(
        ICharacterState<PlayerStateContext> airborneState,
        ICharacterState<PlayerStateContext> attackState)
    {
        _airborneState = airborneState
            ?? throw new ArgumentNullException(nameof(airborneState));
        _attackState = attackState
            ?? throw new ArgumentNullException(nameof(attackState));
    }

    public void Enter(PlayerStateContext context)
    {
    }

    public void Tick(PlayerStateContext context, float deltaTime)
    {
        PlayerInputFrame input = context.Input;

        if (!OfflinePlayerController.SuppressBasicAttack
            && input.GetState(ePlayerInputAction.BasicAttack) == eKeyState.Down)
        {
            _stateMachine.ChangeState(_attackState);
            return;
        }

        eKeyState runState = input.GetState(ePlayerInputAction.Run);
        bool isRunning = runState == eKeyState.Down
            || runState == eKeyState.Pressing;
        context.Motor.MoveHorizontal(input.Move, isRunning, deltaTime);
        context.Animator.SetMovement(input.Move, isRunning);

        if (input.GetState(ePlayerInputAction.Jump) == eKeyState.Down)
        {
            context.Motor.BeginJump();
            context.Animator.TriggerJump();
            context.Motor.MoveVertical(deltaTime);
            _stateMachine.ChangeState(_airborneState);
            return;
        }

        context.Motor.MoveVertical(deltaTime);
        if (!context.Motor.IsGrounded)
        {
            _stateMachine.ChangeState(_airborneState);
        }
    }

    public void Exit(PlayerStateContext context)
    {
    }
}
