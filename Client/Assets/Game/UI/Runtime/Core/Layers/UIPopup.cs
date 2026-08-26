using UnityEngine;


//나중에 PopupDismissMode를 확장할 수 있도록 enum으로 정의합니다.
public enum ePopupDismissMode
{
    Manual,
    Auto,
    AutoOrInput
}

public class UIPopup : UIBase
{
    /*
     * 퀘스트 완료, 업적 달성, 보상 획득처럼 플레이를 막지 않는 강조 알림입니다.
     * 닫기 정책만 제공하며 타이머 실행과 Close 처리는 UIManager 계층이 담당합니다.
     */
    [SerializeField] private ePopupDismissMode _dismissMode = ePopupDismissMode.Manual;
    [SerializeField, Min(0f)] private float _dismissDuration = 3f;

    public sealed override eUILayer Layer => eUILayer.Popup;
    public ePopupDismissMode DismissMode => _dismissMode;
    public float DismissDuration => _dismissDuration;
}
