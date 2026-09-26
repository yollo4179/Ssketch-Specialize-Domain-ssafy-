/// <summary>
/// 방을 만들 때 고른 "인공지능 평가자" 켜기/끄기를 <b>방을 만든 사람의 클라이언트에만</b>
/// 기억합니다. 서버와 다른 참가자는 이 값을 모릅니다.
/// </summary>
/// <remarks>
/// <para>
/// AI 판정은 방 호스트만 하므로(<see cref="AiReviewCoordinator"/>) 호스트가 알면 됩니다.
/// 방 ID 와 함께 기억해, 다른 사람의 방에 들어갔을 때는 켜지지 않게 합니다.
/// </para>
/// <para>
/// <b>호스트가 바뀌면 새 호스트는 이 값을 모르므로 꺼진 채로 진행합니다.</b> 경기 중
/// 호스트가 나가면 경기가 끝나므로(서버 HostLeft), 이 일은 대기실에서 방장이 바뀐 뒤
/// 시작한 경기에서만 생깁니다. 그 경기는 사람 평균만 씁니다 — 점수가 틀어지지는 않습니다.
/// 방 설정으로 서버에 싣는 것은 방 생성 패킷(1000) 변경이라 팀 합의가 필요합니다.
/// </para>
/// </remarks>
public static class AiEvaluatorRoomSetting
{
    private static ulong _roomId;
    private static bool _enabled;

    /// <summary>방 생성이 성공했을 때 그 방의 설정을 기억합니다.</summary>
    public static void Remember(ulong roomId, bool enabled)
    {
        _roomId = roomId;
        _enabled = enabled && roomId != 0;
    }

    /// <summary>이 방에서 AI 평가자를 켰는지입니다. 내가 만든 방이 아니면 false.</summary>
    public static bool IsEnabledFor(ulong roomId) =>
        _enabled && roomId != 0 && roomId == _roomId;

    public static void Clear()
    {
        _roomId = 0;
        _enabled = false;
    }
}
