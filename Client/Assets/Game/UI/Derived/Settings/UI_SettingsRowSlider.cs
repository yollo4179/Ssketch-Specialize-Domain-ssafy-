using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class UI_SettingsRowSlider : UI_SettingsRowBase
{
    [SerializeField] private Slider _slider;
    [SerializeField] private TextMeshProUGUI _valueLabel;
    private Action<int> _changed;

    public void Configure(string label, string description, int min, int max, int value,
        Action<int> changed, Action<UI_SettingsRowBase, MoveDirection> moveRequested)
    {
        base.Configure(label, description, moveRequested);
        _changed = changed;
        HeritageFonts.TryApply(_valueLabel);
        _slider.minValue = min;
        _slider.maxValue = max;
        _slider.wholeNumbers = true;
        _slider.onValueChanged.RemoveAllListeners();
        _slider.SetValueWithoutNotify(value);
        _valueLabel.text = value.ToString();
        _slider.onValueChanged.AddListener(OnValueChanged);
    }

    private void OnValueChanged(float value)
    {
        int rounded = Mathf.RoundToInt(value);
        _valueLabel.text = rounded.ToString();
        _changed?.Invoke(rounded);
    }

    public override void Nudge(int direction) =>
        _slider.value = Mathf.Clamp(_slider.value + Math.Sign(direction), _slider.minValue, _slider.maxValue);

    public override void OnSelect(BaseEventData eventData)
    {
        base.OnSelect(eventData);
    }
}
