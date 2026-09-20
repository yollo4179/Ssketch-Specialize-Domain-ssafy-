using System;
using UnityEngine;
using UnityEngine.EventSystems;

public sealed class UI_SettingsRowSelector : UI_SettingsRowBase
{
    [SerializeField] private UIOptionSelector _selector;

    public void Configure(string label, string description, string[] values, int index,
        Action<int> changed, Action<UI_SettingsRowBase, MoveDirection> moveRequested)
    {
        base.Configure(label, description, moveRequested);
        _selector.ApplyFont(_label.font);
        _selector.ValueChanged += changed;
        _selector.Configure(values, index);
        _selector.SetWrapAround(false);
    }

    public void SetIndex(int index) => _selector.SetIndexSilently(index);

    /// <summary>
    /// 잠긴 행에서는 좌우 화살표 버튼도 함께 끕니다. 기반 클래스는 포커스 버튼만 끄기
    /// 때문에, 이 덮어쓰기가 없으면 <b>흐리게 잠긴 행을 마우스로는 그대로 바꿀 수
    /// 있습니다</b> — 방향키만 막히고 화살표 클릭은 통했습니다.
    /// </summary>
    public override void SetInteractable(bool value)
    {
        base.SetInteractable(value);
        if (_selector != null) _selector.SetInteractable(value);
    }

    public override void Nudge(int direction) => _selector.MoveBy(direction);

    public override void OnSelect(BaseEventData eventData)
    {
        base.OnSelect(eventData);
    }
}
