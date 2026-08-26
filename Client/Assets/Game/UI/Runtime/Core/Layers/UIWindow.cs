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

    public void OnPointerDown(PointerEventData eventData)
    {
        FocusRequested?.Invoke(this);
    }
}
