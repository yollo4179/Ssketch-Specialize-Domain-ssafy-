/// <summary>
/// 캐릭터가 무기 종류에 맞는 공격 상태로 진입할 수 있다는 계약입니다.
/// 네트워크 계층은 Animator 파라미터나 클립 이름을 알지 않고 이 인터페이스만 호출합니다.
/// </summary>
public interface IAttackable
{
    /// <summary>
    /// 지정한 무기의 공격 상태에 진입합니다. 해당 무기를 지원하지 않거나 아직 준비되지
    /// 않았으면 false를 반환합니다.
    /// </summary>
    bool TryAttack(ePrefabId weaponPrefabId);
}
