using System;
using UnityEngine.EventSystems;

public class UIWindow : UIBase, IPointerDownHandler
{
    /*
     * 인벤토리, 캐릭터 정보, 스킬 트리처럼 게임 플레이와 함께 열 수 있는 일반 창입니다.
     * 클릭되면 포커스를 요청하고, 실제 Z-order 변경은 UIManager가 수행합니다.
     */
    internal event Action<UIWindow> FocusRequested;

    public sealed override eUILayer Layer => eUILayer.Window;

    /// <summary>
    /// 이 창이 가장 위에 있을 때 Esc 입력을 처리합니다. 입력은 GameInstance가 한 곳에서
    /// 읽으므로 닫을 수 있는 창만 이 메서드를 재정의합니다.
    /// </summary>
    public virtual void OnEscape()
    {
        // 기본 창은 Esc 동작이 없습니다.
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        FocusRequested?.Invoke(this);
    }
}
