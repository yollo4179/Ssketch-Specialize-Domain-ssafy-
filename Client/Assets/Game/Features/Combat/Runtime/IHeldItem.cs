/// <summary>
/// WeaponSocket / MeleeWeaponSocket을 차지할 수 있는 모든 것이 구현합니다
/// (<see cref="BazookaWeapon"/>, <see cref="HitscanGun"/>, <see cref="PickupStunWeapon"/>).
/// HeldItemUtility가 구체 타입을 몰라도 현재 든 것을 내려놓을 수 있게 합니다.
/// </summary>
public interface IHeldItem
{
    void Drop();
}
