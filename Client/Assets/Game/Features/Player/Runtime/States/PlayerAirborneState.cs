using System;

/// <summary>
/// 공중 이동과 중력을 처리하고 착지하면 지상 상태로 돌아갑니다.
/// </summary>
public sealed class PlayerAirborneState : ICharacterState<PlayerStateContext>
{
    private readonly CharacterStateMachine<PlayerStateContext> _stateMachine;
    private ICharacterState<PlayerStateContext> _groundedState;

    public PlayerAirborneState(
        CharacterStateMachine<PlayerStateContext> stateMachine)
    {
        _stateMachine = stateMachine
            ?? throw new ArgumentNullException(nameof(stateMachine));
    }

    public void BindTransitions(
        ICharacterState<PlayerStateContext> groundedState)
    {
        _groundedState = groundedState
            ?? throw new ArgumentNullException(nameof(groundedState));
    }

    public void Enter(PlayerStateContext context)
    {
    }

    public void Tick(PlayerStateContext context, float deltaTime)
    {
        PlayerInputFrame input = context.Input;
        eKeyState runState = input.GetState(ePlayerInputAction.Run);
        bool isRunning = runState == eKeyState.Down
            || runState == eKeyState.Pressing;
        context.Motor.MoveHorizontal(input.Move, isRunning, deltaTime);
        context.Animator.SetMovement(input.Move, isRunning);
        context.Motor.MoveVertical(deltaTime);

        if (!context.Motor.IsGrounded)
        {
            return;
        }

        context.Animator.TriggerGrounded();
        _stateMachine.ChangeState(_groundedState);
    }

    public void Exit(PlayerStateContext context)
    {
    }
}
