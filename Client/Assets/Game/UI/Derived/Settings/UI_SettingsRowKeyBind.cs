using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class UI_SettingsRowKeyBind : UI_SettingsRowBase
{
    [SerializeField] private Button _primaryButton;
    [SerializeField] private Button _secondaryButton;
    [SerializeField] private TextMeshProUGUI _primaryLabel;
    [SerializeField] private TextMeshProUGUI _secondaryLabel;

    [Tooltip("키캡 테두리입니다. 비어 있는 칸은 테두리를 흐리게 해 채워진 칸과 구분합니다 "
        + "(프로토타입의 파선 테두리에 해당).")]
    [SerializeField] private Image _primaryBorder;
    [SerializeField] private Image _secondaryBorder;

    private Action<int> _requested;
    private int _activeSlot;

    private static readonly Color FilledBorder = new Color(121f / 255f, 78f / 255f, 43f / 255f, .56f);
    private static readonly Color EmptyBorder = new Color(121f / 255f, 78f / 255f, 43f / 255f, .26f);
    private static readonly Color FilledInk = new Color(58f / 255f, 42f / 255f, 26f / 255f, 1f);
    private static readonly Color EmptyInk = new Color(58f / 255f, 42f / 255f, 26f / 255f, .62f);

    public void Configure(string label, string description, string primary, string secondary,
        Action<int> requested, Action<UI_SettingsRowBase, MoveDirection> moveRequested)
    {
        base.Configure(label, description, moveRequested);
        _requested = requested;
        HeritageFonts.TryApply(_primaryLabel);
        HeritageFonts.TryApply(_secondaryLabel);
        SetKeys(primary, secondary);
        _primaryButton.onClick.RemoveAllListeners();
        _secondaryButton.onClick.RemoveAllListeners();
        _primaryButton.onClick.AddListener(() => _requested?.Invoke(0));
        _secondaryButton.onClick.AddListener(() => _requested?.Invoke(1));
        _focusButton.onClick.RemoveAllListeners();
        _focusButton.onClick.AddListener(() => _requested?.Invoke(_activeSlot));
        SetActiveSlot(0);
    }

    public override void Nudge(int direction) => SetActiveSlot(direction < 0 ? 0 : 1);

    public void SetKeys(string primary, string secondary)
    {
        _primaryLabel.text = string.IsNullOrEmpty(primary) ? "없음" : primary;
        _secondaryLabel.text = string.IsNullOrEmpty(secondary) ? "없음" : secondary;
        ApplyEmptyStyle(_primaryLabel, _primaryBorder);
        ApplyEmptyStyle(_secondaryLabel, _secondaryBorder);
    }

    private static void ApplyEmptyStyle(TextMeshProUGUI label, Image border)
    {
        bool empty = label.text == "없음";
        label.color = empty ? EmptyInk : FilledInk;
        if (border != null) border.color = empty ? EmptyBorder : FilledBorder;
    }

    public void SetWaiting(int slot)
    {
        (slot == 0 ? _primaryLabel : _secondaryLabel).text = "키 입력 중…";
    }

    public override void OnSelect(BaseEventData eventData)
    {
        base.OnSelect(eventData);
        SetActiveSlot(_activeSlot);
    }

    private void SetActiveSlot(int slot)
    {
        _activeSlot = Mathf.Clamp(slot, 0, 1);
        _primaryLabel.fontStyle = _activeSlot == 0 ? FontStyles.Bold : FontStyles.Normal;
        _secondaryLabel.fontStyle = _activeSlot == 1 ? FontStyles.Bold : FontStyles.Normal;
    }
}
