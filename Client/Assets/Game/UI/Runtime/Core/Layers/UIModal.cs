public class UIModal : UIBase
{
    /*
     * 아이템 삭제, 결제, 로그아웃 확인처럼 반드시 응답해야 하는 UI입니다.
     * ModalRoot의 전체 화면 Raycast Target과 InputManager가 뒤쪽 UI 및 게임 입력을 차단합니다.
     */
    public sealed override eUILayer Layer => eUILayer.Modal;
    //public bool BlocksUnderlyingInput => true;

    /// <summary>
    /// Esc를 눌렀을 때의 동작입니다. 기본은 "취소"로 보고 아무것도 하지 않습니다 —
    /// 파생 모달이 자기 취소 경로를 여기에 연결합니다.
    /// </summary>
    /// <remarks>
    /// 키 입력을 각 모달이 직접 읽지 않는 이유는, 모달이 둘 이상 열렸을 때 전부
    /// 반응해 버리기 때문입니다. 입력은 <see cref="GameInstance"/>가 한 곳에서 읽고
    /// <see cref="UIManager.TopModal"/> 하나에만 이 함수를 부릅니다.
    ///
    /// 되돌릴 수 없는 확인창처럼 Esc로 물러서면 안 되는 모달은 이 함수를 덮어쓰지
    /// 않으면 됩니다. 기본 구현이 아무 일도 하지 않습니다.
    /// </remarks>
    public virtual void OnEscape()
    {
        //깡통
    }
}
