using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 밤에 장착한 무기의 이미지형 HUD입니다.
/// 모든 문구와 숫자는 TMP가 아니라 제공된 스프라이트를 사용합니다.
/// </summary>
public sealed class UI_WeaponCooldown : UIFixed
{
    private const string BareHandDisplayName = "주먹";

    [Serializable]
    private struct WeaponVisual
    {
        public string DisplayName;
        public Sprite Icon;
        public Sprite Name;
    }

    [Header("구조")]
    [SerializeField] private GameObject _body;
    [SerializeField] private Image _weaponIconImage;
    [SerializeField] private Image _weaponNameImage;
    [SerializeField] private Image _cooldownBarFill;
    [SerializeField] private GameObject _timerGroup;
    [SerializeField] private GameObject _numberGroup;

    [Header("숫자 이미지")]
    [SerializeField] private Image _hundredsDigit;
    [SerializeField] private Image _tensDigit;
    [SerializeField] private Image _onesDigit;
    [SerializeField] private Image _decimalPoint;
    [SerializeField] private Image _tenthsDigit;
    [SerializeField] private Image _ammoSlash;
    [SerializeField] private Image _totalHundredsDigit;
    [SerializeField] private Image _totalTensDigit;
    [SerializeField] private Image _totalOnesDigit;
    [SerializeField] private Sprite[] _digitSprites = new Sprite[10];
    [SerializeField] private Sprite _decimalPointSprite;

    [Header("바 색상")]
    [SerializeField] private Color _readyBarColor = new Color(0.733f, 0.302f, 0.263f, 1f);
    [SerializeField] private Color _chargingBarColor = new Color(0.733f, 0.302f, 0.263f, 1f);

    [Header("무기 이미지")]
    [SerializeField] private WeaponVisual[] _weaponVisuals = Array.Empty<WeaponVisual>();

    private string _currentWeaponName;
    private RectTransform _cooldownBarRect;
    private float _cooldownBarFullWidth;

    protected override void OnInitialize()
    {
        base.OnInitialize();

        if (_body == null || _weaponIconImage == null || _weaponNameImage == null
            || _cooldownBarFill == null || _timerGroup == null || _numberGroup == null
            || _hundredsDigit == null || _tensDigit == null || _onesDigit == null
            || _decimalPoint == null || _tenthsDigit == null
            || _ammoSlash == null || _totalHundredsDigit == null
            || _totalTensDigit == null || _totalOnesDigit == null
            || _digitSprites == null || _digitSprites.Length != 10)
        {
            throw new InvalidOperationException("무기 이미지 HUD 바인딩에 실패했습니다.");
        }

        _cooldownBarRect = (RectTransform)_cooldownBarFill.transform;
        _cooldownBarFullWidth = _cooldownBarRect.sizeDelta.x;
        _decimalPoint.sprite = _decimalPointSprite;
        ClearWeaponContent();
        _body.SetActive(false);
    }

    private void Update()
    {
        if (!IsInitialized)
        {
            return;
        }

        PhaseController phase = PhaseController.Current;
        bool isNight = phase != null
            && !phase.IsMatchOver
            && !PhaseTransitionCutscene.IsPlaying
            && phase.CurrentPhase == GamePhase.Night;
        if (!isNight)
        {
            ClearWeaponContent();
            _body.SetActive(false);
            return;
        }

        if (!_body.activeSelf)
        {
            _body.SetActive(true);
        }

        IWeaponCooldown weapon = HeldItemUtility.EquippedCooldown;
        if (weapon == null)
        {
            if (HeldItemUtility.IsEquipped)
            {
                // 쿨타임 인터페이스가 없는 아이템을 손에 든 상태는 맨손이 아닙니다.
                ClearWeaponContent();
            }
            else
            {
                ApplyBareHandVisual();
            }
            return;
        }

        _cooldownBarFill.gameObject.SetActive(true);
        ApplyWeaponVisual(weapon.WeaponDisplayName);

        IWeaponAmmo ammo = HeldItemUtility.EquippedAmmo;
        if (ammo != null && ammo.ShowsAmmoCount && !ammo.IsReloading)
        {
            SetBarFill(1f);
            _cooldownBarFill.color = _readyBarColor;
            SetAmmoCount(
                Mathf.Max(0, ammo.RoundsRemaining),
                Mathf.Max(0, ammo.MagazineSize));
            return;
        }

        float remaining;
        float duration;

        if (ammo != null && ammo.IsReloading)
        {
            remaining = Mathf.Max(0f, ammo.ReloadRemaining);
            duration = ammo.ReloadDuration;
        }
        else
        {
            remaining = Mathf.Max(0f, weapon.CooldownRemaining);
            duration = weapon.CooldownDuration;
        }

        SetBarFill(duration > 0.0001f
            ? Mathf.Clamp01(1f - remaining / duration)
            : 1f);
        _cooldownBarFill.color = remaining <= 0.0001f
            ? _readyBarColor
            : _chargingBarColor;
        SetTimer(remaining);
    }

    private void ApplyBareHandVisual()
    {
        _cooldownBarFill.gameObject.SetActive(true);
        ApplyWeaponVisual(BareHandDisplayName);

        float remaining = PlayerActionGate.BareHandCooldownRemaining;
        SetBarFill(Mathf.Clamp01(
            1f - remaining / BareHandAttack.CooldownSeconds));
        _cooldownBarFill.color = remaining <= 0.0001f
            ? _readyBarColor
            : _chargingBarColor;
        SetTimer(remaining);
    }

    private void ClearWeaponContent()
    {
        _currentWeaponName = null;
        _weaponIconImage.sprite = null;
        _weaponIconImage.enabled = false;
        _weaponIconImage.gameObject.SetActive(false);
        _weaponNameImage.sprite = null;
        _weaponNameImage.enabled = false;
        _weaponNameImage.gameObject.SetActive(false);
        _cooldownBarFill.gameObject.SetActive(false);
        _timerGroup.SetActive(false);
        _numberGroup.SetActive(false);
    }

    private void SetBarFill(float normalized)
    {
        Vector2 size = _cooldownBarRect.sizeDelta;
        size.x = _cooldownBarFullWidth * Mathf.Clamp01(normalized);
        _cooldownBarRect.sizeDelta = size;
    }

    private void ApplyWeaponVisual(string displayName)
    {
        if (_currentWeaponName == displayName)
        {
            return;
        }

        _currentWeaponName = displayName;
        for (int i = 0; i < _weaponVisuals.Length; i++)
        {
            WeaponVisual visual = _weaponVisuals[i];
            if (!string.Equals(visual.DisplayName, displayName, StringComparison.Ordinal))
            {
                continue;
            }

            _weaponIconImage.sprite = visual.Icon;
            _weaponNameImage.sprite = visual.Name;
            _weaponIconImage.enabled = visual.Icon != null;
            _weaponNameImage.enabled = visual.Name != null;
            _weaponIconImage.gameObject.SetActive(visual.Icon != null);
            _weaponNameImage.gameObject.SetActive(visual.Name != null);
            return;
        }

        _weaponIconImage.sprite = null;
        _weaponNameImage.sprite = null;
        _weaponIconImage.enabled = false;
        _weaponNameImage.enabled = false;
        _weaponIconImage.gameObject.SetActive(false);
        _weaponNameImage.gameObject.SetActive(false);
    }

    private void SetTimer(float seconds)
    {
        _timerGroup.SetActive(true);
        _numberGroup.SetActive(true);

        int tenths = Mathf.Clamp(Mathf.CeilToInt(seconds * 10f), 0, 9999);
        SetWholeDigits(tenths / 10);

        _decimalPoint.gameObject.SetActive(true);
        SetDigit(_tenthsDigit, tenths % 10, true);
        SetAmmoElementsVisible(false);
    }

    private void SetAmmoCount(int current, int total)
    {
        _timerGroup.SetActive(false);
        _numberGroup.SetActive(true);

        SetWholeDigits(Mathf.Clamp(current, 0, 999));
        _decimalPoint.gameObject.SetActive(false);
        _tenthsDigit.gameObject.SetActive(false);

        _ammoSlash.gameObject.SetActive(true);
        SetTotalDigits(Mathf.Clamp(total, 0, 999));
    }

    private void SetTotalDigits(int value)
    {
        bool hasHundreds = value >= 100;
        bool hasTens = value >= 10;
        float firstX = 148f;
        float step = 18f;

        if (hasHundreds)
        {
            SetDigitPosition(_totalHundredsDigit, firstX);
            SetDigitPosition(_totalTensDigit, firstX + step);
            SetDigitPosition(_totalOnesDigit, firstX + step * 2f);
        }
        else if (hasTens)
        {
            SetDigitPosition(_totalTensDigit, firstX);
            SetDigitPosition(_totalOnesDigit, firstX + step);
        }
        else
        {
            SetDigitPosition(_totalOnesDigit, firstX);
        }

        SetDigit(_totalHundredsDigit, value / 100 % 10, hasHundreds);
        SetDigit(_totalTensDigit, value / 10 % 10, hasTens);
        SetDigit(_totalOnesDigit, value % 10, true);
    }

    private void SetAmmoElementsVisible(bool visible)
    {
        _ammoSlash.gameObject.SetActive(visible);
        _totalHundredsDigit.gameObject.SetActive(visible);
        _totalTensDigit.gameObject.SetActive(visible);
        _totalOnesDigit.gameObject.SetActive(visible);
    }

    private static void SetDigitPosition(Image image, float x)
    {
        RectTransform rect = image.rectTransform;
        Vector2 position = rect.anchoredPosition;
        position.x = x;
        rect.anchoredPosition = position;
    }

    private void SetWholeDigits(int value)
    {
        bool hasHundreds = value >= 100;
        bool hasTens = value >= 10;

        SetDigit(_hundredsDigit, value / 100 % 10, hasHundreds);
        SetDigit(_tensDigit, value / 10 % 10, hasTens);
        SetDigit(_onesDigit, value % 10, true);
    }

    private void SetDigit(Image image, int value, bool visible)
    {
        image.gameObject.SetActive(visible);
        if (visible)
        {
            image.sprite = _digitSprites[Mathf.Clamp(value, 0, 9)];
        }
    }
}
