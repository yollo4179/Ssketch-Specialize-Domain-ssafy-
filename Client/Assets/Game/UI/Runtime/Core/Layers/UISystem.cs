public class UISystem : UIBase
{
    /*
     * 로딩, 화면 페이드처럼 모든 게임 UI보다 위에 표시되어야 하는 시스템 UI입니다.
     * 다른 레이어의 Z-order 변경에 영향을 받지 않습니다.
     */
    public sealed override eUILayer Layer => eUILayer.System;
}
