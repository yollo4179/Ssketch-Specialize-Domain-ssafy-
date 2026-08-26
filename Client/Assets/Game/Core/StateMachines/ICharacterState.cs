/// <summary>
/// 캐릭터 종류와 무관하게 상태가 지켜야 하는 생명주기 계약입니다.
/// 플레이어, NPC, 몬스터는 각자의 Context와 상태 구현을 제공해 재사용합니다.
/// </summary>
public interface ICharacterState<TContext>
{
    void Enter(TContext context);
    void Tick(TContext context, float deltaTime);
    void Exit(TContext context);
}
