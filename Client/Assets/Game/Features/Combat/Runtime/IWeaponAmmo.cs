/// <summary>
/// 탄창이 있는 무기가 HUD에 잔탄과 재장전 상태를 알립니다.
///
/// <see cref="IWeaponCooldown"/>과 나눠 둔 이유: 이 게임의 무기는 대부분 탄창 없이
/// 쿨타임만 있습니다(완전판 4.1 — 사용 횟수 제한 없이 등급별 쿨타임). 한 인터페이스에
/// 합치면 그 무기들이 의미 없는 값을 억지로 구현해야 합니다. 탄창이 필요한 무기만
/// 이쪽을 추가로 구현하고, HUD는 있으면 탄약 표시로 바꿉니다.
///
/// 발사 간격(연사 쿨타임)은 여기 없습니다 — 그건 <see cref="IWeaponCooldown"/> 몫이고,
/// HUD는 탄창이 있는 무기에서 그 값을 게이지에 쓰지 않습니다(한 발마다 깜빡여서
/// 재장전과 구분되지 않기 때문입니다).
/// </summary>
public interface IWeaponAmmo
{
    /// <summary>탄창 하나에 들어가는 총 발수입니다. 표시의 분모입니다.</summary>
    int MagazineSize { get; }

    /// <summary>지금 남은 발수입니다. 재장전 중에는 HUD가 이 값을 쓰지 않습니다.</summary>
    int RoundsRemaining { get; }

    /// <summary>재장전이 진행 중입니다. 이 동안 게이지는 재장전 진행률을 나타냅니다.</summary>
    bool IsReloading { get; }

    /// <summary>재장전 전체 시간(초)입니다. 게이지의 분모입니다.</summary>
    float ReloadDuration { get; }

    /// <summary>재장전이 끝나기까지 남은 시간(초)입니다.</summary>
    float ReloadRemaining { get; }

    /// <summary>
    /// HUD 를 <b>개수</b>로 보여줄지입니다. false 면 쿨타임 표시로 갑니다.
    /// </summary>
    /// <remarks>
    /// 예전에는 HUD 가 <c>MagazineSize &gt; 1</c> 같은 규칙으로 추측했습니다. 그러다
    /// 개수가 1인 함정(폭발형)이 "쿨타임 무기"로 오인되어 남은 개수가 보이지 않았습니다.
    /// 무엇으로 보여야 하는지는 무기가 아는 편이 맞습니다.
    /// </remarks>
    bool ShowsAmmoCount { get; }

    /// <summary>수동 재장전(R)을 시도합니다.
    /// 이미 재장전 중이거나 탄창이 가득 차 있으면 아무 일도 하지 않고 false를 돌려줍니다.</summary>
    bool TryBeginReload();
}
