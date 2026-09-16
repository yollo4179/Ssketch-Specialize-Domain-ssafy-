using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 들고 있는 무기의 이름과 <b>다음 발까지 남은 시간</b>을 화면 오른쪽 아래에 띄우는 상시
/// HUD입니다.
///
/// "재장전"이 아니라 쿨타임인 이유: 이 게임엔 탄창이 없습니다(완전판 §4.1 — 사용 횟수
/// 제한 없이 등급에 따라 쿨타임만 다름). 그래서 게이지는 남은 탄이 아니라 <b>다시 쏠 수
/// 있게 되기까지</b>를 나타내고, 다 차면 발사 가능입니다.
///
/// UI_DEVELOPMENT_RULES.md 기준 Fixed 레이어라 등록 후 계속 상주합니다. 무기를 안 들고
/// 있을 때는 UIManager의 Close가 아니라 내부 표시만 끕니다 —
/// <see cref="UI_InteractionPrompt"/>와 같은 방식입니다.
/// </summary>
public sealed class UI_WeaponCooldown : UIFixed
{
    private enum eTexts
    {
        WeaponNameText,
        CooldownText
    }

    private enum eImages
    {
        CooldownBarFill
    }

    private enum eObjects
    {
        Body
    }

    /// <summary>준비된 상태의 게이지 색입니다.</summary>
    private static readonly Color ReadyColor = new Color(0.45f, 0.86f, 0.45f, 1f);

    /// <summary>차오르는 중인 게이지 색입니다. 색이 같으면 "다 찼는지"를 길이로만
    /// 판단해야 해서, 흘깃 봐서는 구분이 안 됩니다.</summary>
    private static readonly Color ChargingColor = new Color(0.95f, 0.66f, 0.25f, 1f);

    private TextMeshProUGUI _weaponNameText;
    private TextMeshProUGUI _cooldownText;
    private Image _cooldownBarFill;
    private GameObject _body;

    protected override void OnInitialize()
    {
        base.OnInitialize();

        Bind<TextMeshProUGUI>(typeof(eTexts));
        Bind<Image>(typeof(eImages));
        Bind<GameObject>(typeof(eObjects));

        _weaponNameText = Get<TextMeshProUGUI>((int)eTexts.WeaponNameText);
        _cooldownText = Get<TextMeshProUGUI>((int)eTexts.CooldownText);
        _cooldownBarFill = Get<Image>((int)eImages.CooldownBarFill);
        _body = Get<GameObject>((int)eObjects.Body);

        if (_weaponNameText == null || _cooldownText == null
            || _cooldownBarFill == null || _body == null)
        {
            throw new InvalidOperationException(
                "무기 쿨타임 HUD 바인딩에 실패했습니다.");
        }

        UIFonts.TryApplyDefault(_weaponNameText);
        UIFonts.TryApplyDefault(_cooldownText);

        _body.SetActive(false);
    }

    /// <summary>
    /// 매 프레임 현재 무기를 다시 물어봅니다.
    ///
    /// 이벤트로 밀어 넣지 않는 이유: 쿨타임은 <b>연속으로 변하는 값</b>이라 어차피 프레임마다
    /// 갱신해야 합니다. 무기 쪽에서 이벤트를 쏘게 하면 무기 4종이 각자 구독/해제를 관리해야
    /// 하고, 줍기·놓기·홀스터 도중에 하나만 빠뜨려도 HUD가 유령 무기를 계속 띄웁니다.
    /// </summary>
    private void Update()
    {
        if (!IsInitialized)
        {
            return;
        }

        IWeaponCooldown weapon = HeldItemUtility.EquippedCooldown;

        if (weapon == null)
        {
            if (_body.activeSelf) _body.SetActive(false);
            return;
        }

        if (!_body.activeSelf) _body.SetActive(true);

        _weaponNameText.text = weapon.WeaponDisplayName;

        // 탄창이 있는 무기(총)는 표시가 완전히 다릅니다.
        //   평소     "6 / 8"        게이지 가득
        //   재장전 중 "재장전"       게이지 = 재장전 진행률
        // 발사 간격(연사 쿨타임)은 게이지에 쓰지 않습니다 - 한 발마다 0.2초씩 깜빡여
        // 재장전과 구분이 안 되기 때문입니다.
        // 개수로 보여줄지는 <b>무기가</b> 답합니다. 여기서 수치로 추측하면 개수가 1인
        // 함정이 "쿨타임 무기"로 오인되어 남은 개수가 보이지 않습니다.
        IWeaponAmmo ammo = HeldItemUtility.EquippedAmmo;
        if (ammo != null && ammo.ShowsAmmoCount)
        {
            UpdateAmmoView(ammo);
            return;
        }

        float remaining = Mathf.Max(0f, weapon.CooldownRemaining);
        float duration = weapon.CooldownDuration;

        // 쿨타임이 0인 무기(연사)는 게이지를 항상 가득 찬 것으로 둡니다 — 나누면 0으로
        // 나누기가 되고, "항상 준비됨"이 실제 상태와도 맞습니다.
        float filled = duration > 0.0001f
            ? Mathf.Clamp01(1f - remaining / duration)
            : 1f;

        _cooldownBarFill.fillAmount = filled;

        bool ready = remaining <= 0.0001f;
        _cooldownBarFill.color = ready ? ReadyColor : ChargingColor;

        // 남은 시간은 0.1초 단위로만 보여줍니다. 소수점을 더 늘리면 숫자가 계속 요동쳐서
        // 오히려 읽히지 않습니다.
        _cooldownText.text = ready ? "준비" : remaining.ToString("0.0") + "초";
    }

    /// <summary>
    /// 탄창이 있는 무기의 표시입니다. 게이지는 재장전 전용으로 쓰고, 평소에는 가득 채운
    /// 채 잔탄만 숫자로 보여줍니다.
    /// </summary>
    /// <remarks>
    /// <b>탄창이 1발인 무기는 다르게 보여줍니다.</b> 스턴건처럼 한 발 쏘고 오래 기다리는
    /// 무기에서 "1 / 1"과 "0 / 1"은 알려 주는 것이 없습니다 — 쏠 수 있는지는 게이지만 봐도
    /// 알고, 정작 궁금한 "언제 다시 쏘나"가 빠집니다. 그래서 잔탄 대신 남은 시간을 씁니다.
    ///
    /// 표현은 쿨타임 무기와 <b>똑같이</b> 맞춥니다("준비" / "3.2초"). 같은 자리에 같은
    /// 뜻이면 무기를 바꿀 때마다 읽는 법을 새로 익히지 않아도 됩니다.
    /// </remarks>
    private void UpdateAmmoView(IWeaponAmmo ammo)
    {
        // 재장전이 없는 한 발짜리(스턴건)만 시간으로 보여줍니다. 함정은 재장전이 없지만
        // 개수가 정보이므로 여기 해당하지 않습니다.
        bool singleShot = ammo.MagazineSize <= 1 && ammo.ReloadDuration > 0f;

        if (ammo.IsReloading)
        {
            float duration = ammo.ReloadDuration;
            float remaining = Mathf.Max(0f, ammo.ReloadRemaining);

            _cooldownBarFill.fillAmount = duration > 0.0001f
                ? Mathf.Clamp01(1f - remaining / duration)
                : 1f;
            _cooldownBarFill.color = ChargingColor;
            _cooldownText.text = singleShot
                ? remaining.ToString("0.0") + "초"
                : "재장전";
            return;
        }

        _cooldownBarFill.fillAmount = 1f;
        _cooldownBarFill.color = ReadyColor;
        _cooldownText.text = singleShot
            ? "준비"
            : ammo.RoundsRemaining + " / " + ammo.MagazineSize;
    }
}
