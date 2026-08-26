public class UIToast : UIBase
{
    /*
     * 경험치, 재화, 친구 접속처럼 짧게 표시되고 자동으로 사라지는 알림입니다.
     * 메시지 병합, 표시 시간, 대기 순서는 ToastQueue가 담당합니다.
     */
    public sealed override eUILayer Layer => eUILayer.Toast;
}
