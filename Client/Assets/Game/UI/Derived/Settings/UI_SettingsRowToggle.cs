using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class UI_SettingsRowToggle : UI_SettingsRowBase
{
    [SerializeField] private Button _offButton;
    [SerializeField] private Button _onButton;
    [SerializeField] private TextMeshProUGUI _offLabel;
    [SerializeField] private TextMeshProUGUI _onLabel;
    [SerializeField] private Image _offBackground;
    [SerializeField] private Image _onBackground;

    [Tooltip("고른 쪽 아래에 긋는 붉은 크레용 밑줄입니다. 색만으로 상태를 알리지 않기 "
        + "위한 것입니다(SETTINGS_UI.md §2.3).")]
    [SerializeField] private GameObject _offUnderline;
    [SerializeField] private GameObject _onUnderline;

    private bool _value;
    private Action<bool> _changed;

    // 프로토타입 토글 색입니다. 고른 쪽은 연한 잎색, 나머지는 밝은 종이색입니다.
    private static readonly Color Active = new Color32(159, 181, 141, 255);
    private static readonly Color Idle = new Color32(248, 239, 223, 122);

    public void Configure(string label, string description, bool value, Action<bool> changed,
        Action<UI_SettingsRowBase, MoveDirection> moveRequested)
    {
        base.Configure(label, description, moveRequested);
        _changed = changed;
        _offLabel.text = "끔";
        _onLabel.text = "켬";
        HeritageFonts.TryApply(_offLabel);
        HeritageFonts.TryApply(_onLabel);
        _offButton.onClick.RemoveAllListeners();
        _onButton.onClick.RemoveAllListeners();
        _offButton.onClick.AddListener(() => SetValue(false, true));
        _onButton.onClick.AddListener(() => SetValue(true, true));
        SetValue(value, false);
    }

    public void SetValue(bool value, bool notify)
    {
        bool changed = _value != value;
        _value = value;
        _offBackground.color = value ? Idle : Active;
        _onBackground.color = value ? Active : Idle;
        _offLabel.fontStyle = value ? FontStyles.Normal : FontStyles.Bold;
        _onLabel.fontStyle = value ? FontStyles.Bold : FontStyles.Normal;
        if (_offUnderline != null) _offUnderline.SetActive(!value);
        if (_onUnderline != null) _onUnderline.SetActive(value);
        if (notify && changed) _changed?.Invoke(value);
    }

    public override void Nudge(int direction) => SetValue(direction > 0, true);
}
