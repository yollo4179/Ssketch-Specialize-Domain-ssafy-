using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 음량·감도·시야각처럼 값 자체가 숫자인 설정을 슬라이더로 조절하는 행입니다.
/// 값 라벨 칸이 58px뿐이라 숫자만 들어갑니다 — 해상도처럼 긴 값은
/// <see cref="UI_SettingsRowDropdown"/>을 씁니다.
/// </summary>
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

    /// <summary>
    /// 잠긴 행에서는 슬라이더 자체도 못 움직이게 합니다. 기반 클래스는 포커스 버튼만
    /// 끄기 때문에, 이 덮어쓰기가 없으면 <b>흐리게 잠긴 행을 마우스로는 그대로 끌 수
    /// 있습니다</b>(테두리 없는 창에서 해상도를 바꿀 수 있던 원인).
    /// </summary>
    public override void SetInteractable(bool value)
    {
        base.SetInteractable(value);
        if (_slider != null) _slider.interactable = value;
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
