using System;

/// <summary>
/// 현재 상태 하나만 실행하고 Enter/Exit 순서를 보장하는 범용 상태 머신입니다.
/// 상태 전환 조건은 이 클래스가 아니라 각 캐릭터 상태가 결정합니다.
/// </summary>
public sealed class CharacterStateMachine<TContext>
{
    private readonly TContext _context;
    private ICharacterState<TContext> _currentState;

    public CharacterStateMachine(TContext context)
    {
        _context = context;
    }

    public ICharacterState<TContext> CurrentState => _currentState;

    public void Start(ICharacterState<TContext> initialState)
    {
        if (_currentState != null)
        {
            throw new InvalidOperationException(
                "CharacterStateMachine이 이미 시작되었습니다.");
        }

        ChangeState(initialState);
    }

    public void ChangeState(ICharacterState<TContext> nextState)
    {
        if (nextState == null)
        {
            throw new ArgumentNullException(nameof(nextState));
        }

        if (ReferenceEquals(_currentState, nextState))
        {
            return;
        }

        _currentState?.Exit(_context);
        _currentState = nextState;
        _currentState.Enter(_context);
    }

    public void Tick(float deltaTime)
    {
        if (_currentState == null)
        {
            throw new InvalidOperationException(
                "CharacterStateMachine이 시작되지 않았습니다.");
        }

        _currentState.Tick(_context, deltaTime);
    }
}
