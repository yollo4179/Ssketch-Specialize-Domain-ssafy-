/// <summary>
/// 들고 있는 무기가 "지금 쏠 수 있는지"를 HUD에 알려줍니다.
///
/// HUD가 <see cref="CatalogWeapon"/>·<see cref="HitscanGun"/>·<see cref="BazookaWeapon"/>을
/// 각각 알아야 하면, 무기를 하나 추가할 때마다 HUD를 고쳐야 합니다. <see cref="IHeldItem"/>이
/// 같은 이유로 존재하듯이, 표시에 필요한 것만 여기로 뺍니다.
///
/// 이름은 "쿨타임"입니다 — 이 게임엔 탄창이 없어서 재장전이 아니라 <b>다음 발까지 남은
/// 시간</b>이 실제로 일어나는 일입니다(완전판 §4.1: 사용 횟수 제한 없이 등급별 쿨타임).
/// </summary>
public interface IWeaponCooldown
{
    /// <summary>HUD에 그대로 나오는 무기 이름입니다.</summary>
    string WeaponDisplayName { get; }

    /// <summary>한 발 쏘고 다음 발까지의 전체 시간(초)입니다. 게이지의 분모입니다.</summary>
    float CooldownDuration { get; }

    /// <summary>다시 쏠 수 있게 되기까지 남은 시간(초)입니다. 0이면 발사 가능합니다.</summary>
    float CooldownRemaining { get; }
}
