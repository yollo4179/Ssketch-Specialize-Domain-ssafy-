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
    private bool _value;
    private Action<bool> _changed;
    private static readonly Color Active = new Color32(200, 216, 169, 255);
    private static readonly Color Idle = new Color32(240, 231, 210, 235);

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
        if (notify && changed) _changed?.Invoke(value);
    }

    public override void Nudge(int direction) => SetValue(direction > 0, true);
}
