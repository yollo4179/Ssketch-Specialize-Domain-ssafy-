using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 하단 버튼 줄(뒤로 가기 · 이 탭 기본값 · 적용)의 방향키 이동을 창에 전달합니다.
/// </summary>
/// <remarks>
/// 설정 창의 모든 Selectable은 <c>Navigation.None</c>입니다 — Unity의 자동 내비게이션을
/// 켜 두면 행이 값을 바꾸는 동시에 포커스가 엉뚱한 자식 버튼으로 튑니다. 대신 이동은
/// 전부 이런 전달자가 맡습니다(탭 줄은 <see cref="UI_SettingsTabFocus"/>).
/// </remarks>
public sealed class UI_SettingsFooterFocus : MonoBehaviour, IMoveHandler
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
        _owner.OnFooterMove(_index, eventData.moveDir);
        eventData.Use();
    }
}
