public class UIModal : UIBase
{
    /*
     * 아이템 삭제, 결제, 로그아웃 확인처럼 반드시 응답해야 하는 UI입니다.
     * ModalRoot의 전체 화면 Raycast Target과 InputManager가 뒤쪽 UI 및 게임 입력을 차단합니다.
     */
    public sealed override eUILayer Layer => eUILayer.Modal;
    //public bool BlocksUnderlyingInput => true;
}
