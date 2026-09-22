
/*
  - Fixed: 게임 중 항상 유지되는 HUD, 조준점, 체력바
  - Window: 메인 메뉴, 인벤토리, 평가처럼 열고 닫는 일반 화면
  - Popup: 보상 알림 같은 팝업
  - EscapeMenu: ESC 메뉴와 그 안에서 여는 설정 화면
  - Modal: 반드시 응답해야 하는 확인창
  - System: 로딩, 페이드처럼 항상 최상단인 화면
 */

public enum eUILayer
{
    Fixed,
    Window,
    Popup,
    EscapeMenu,
    Modal,
    Toast,
    System
}
