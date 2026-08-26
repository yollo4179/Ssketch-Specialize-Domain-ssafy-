public class UIFixed : UIBase
{
    /*
     * HUD, 조준점, 상태 표시처럼 항상 같은 레이어에 머무는 UI입니다.
     * 포커스나 내부 Z-order 경쟁 없이 UIManager가 Open/Close만 관리합니다.
     */
    public sealed override eUILayer Layer => eUILayer.Fixed;
}
