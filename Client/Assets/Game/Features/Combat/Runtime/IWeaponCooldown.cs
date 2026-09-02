/// <summary>
/// 들고 있는 무기가 "지금 쏠 수 있는지"를 HUD에 알려줍니다.
///
/// HUD가 <see cref="CatalogWeapon"/>·<see cref="HitscanGun"/>·<see cref="BazookaWeapon"/>을
/// 각각 알아야 하면, 무기를 하나 추가할 때마다 HUD를 고쳐야 합니다. <see cref="IHeldItem"/>이
/// 같은 이유로 존재하듯이, 표시에 필요한 것만 여기로 뺍니다.
///
/// 이름이 "쿨타임"인 이유: 이 게임의 무기는 대부분 탄창 없이 <b>다음 발까지 남은 시간</b>만
/// 있습니다(완전판 §4.1: 사용 횟수 제한 없이 등급별 쿨타임).
///
/// 총처럼 탄창이 있는 무기는 <see cref="IWeaponAmmo"/>를 추가로 구현하고, HUD가 그쪽을
/// 감지해 잔탄과 재장전 진행률로 표시를 바꿉니다. 이 인터페이스는 그대로 둡니다 —
/// 탄창 없는 무기가 대부분이라 여기에 탄약 개념을 섞으면 그 무기들이 의미 없는 값을
/// 구현해야 합니다.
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
