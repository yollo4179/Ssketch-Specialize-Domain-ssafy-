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

    public override void Nudge(int direction) => _selector.MoveBy(direction);

    public override void OnSelect(BaseEventData eventData)
    {
        base.OnSelect(eventData);
    }
}
