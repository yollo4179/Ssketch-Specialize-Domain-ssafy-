using UnityEngine.EventSystems;
using UnityEngine;

/// <summary>설정 탭 줄의 좌우 이동을 창에 전달합니다.</summary>
public sealed class UI_SettingsTabFocus : MonoBehaviour, IMoveHandler
{
    private UI_Settings _owner;
    private int _index;

    public void Configure(UI_Settings owner, int index)
    {
        _owner = owner;
        _index = index;
    }

    public void OnMove(AxisEventData eventData)
    {
        if (_owner == null) return;
        _owner.OnTabMove(_index, eventData.moveDir);
        eventData.Use();
    }
}
