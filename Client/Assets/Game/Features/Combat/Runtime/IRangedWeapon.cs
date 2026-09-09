/// <summary>
/// 조준(견착)을 거쳐야 쏠 수 있는 무기가 구현합니다
/// (<see cref="HitscanGun"/>, <see cref="BazookaWeapon"/>, 비근접 <see cref="CatalogWeapon"/>).
///
/// 카메라 쪽이 무기 구체 타입을 몰라야 하기 때문에 둡니다 — <see cref="PlayerCameraController"/>는
/// "지금 든 것이 조준할 수 있는 물건인가"만 알면 되고, 그 판단은 무기가 스스로 답합니다.
/// <see cref="IWeaponCooldown"/>·<see cref="IWeaponAmmo"/>와 같은 방식입니다.
///
/// 근접무기(<see cref="PickupStunWeapon"/>, 근접 <see cref="CatalogWeapon"/>)는 구현하지 않습니다.
/// 근접은 조준 없이 3인칭에서 바로 휘두릅니다.
/// </summary>
public interface IRangedWeapon
{
    /// <summary>이 무기가 지금 원거리로 동작하면 true입니다.
    ///
    /// <see cref="CatalogWeapon"/> 하나가 카탈로그 정의에 따라 근접도 되고 원거리도 되므로
    /// 상수가 아니라 속성입니다. 정의가 아직 주입되지 않았으면 false여야 합니다 —
    /// 사거리도 동작도 모르는 상태에서 조준을 허용하면 안 됩니다.</summary>
    bool IsRanged { get; }
}
