/// <summary>
/// WeaponSocket / MeleeWeaponSocket을 차지할 수 있는 모든 것이 구현합니다
/// (<see cref="BazookaWeapon"/>, <see cref="HitscanGun"/>, <see cref="PickupStunWeapon"/>).
/// HeldItemUtility가 구체 타입을 몰라도 현재 든 것을 내려놓을 수 있게 합니다.
/// </summary>
public interface IHeldItem
{
    /// <summary>
    /// 획득한 아이템에 맞는 캐릭터 모드를 고를 때 사용하는 안정적인 번호입니다.
    /// 프리팹 이름이나 구체 컴포넌트 타입을 비교하지 않도록 ePrefabId를 그대로 노출합니다.
    /// </summary>
    ePrefabId ItemPrefabId { get; }

    void Drop();

    /// <summary>페이즈 종료 시 요청 없이 로컬 표현을 해제하고 숨깁니다.</summary>
    void DiscardForNightEnd();
}
