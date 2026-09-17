/// <summary>
/// 배경음악 식별자입니다.
/// </summary>
/// <remarks>
/// <see cref="eSfxId"/>·<see cref="ePrefabId"/>와 같은 관례입니다 — 코드는 번호만 알고
/// 실제 곡은 <see cref="AudioCatalog"/>이 물고 있습니다.
///
/// <b>번호는 한 번 정하면 바꾸지 않습니다.</b> 카탈로그가 번호로 곡을 물고 있어서,
/// 다시 매기면 <b>곡이 조용히 뒤바뀝니다</b> — 컴파일도 통과하고 로그도 남지 않습니다.
///
/// 효과음과 달리 <b>한 번에 한 곡만</b> 흐릅니다. 새 곡을 걸면 앞 곡이 페이드로
/// 사라집니다(<see cref="AudioManager.PlayBgm"/>).
/// </remarks>
public enum eBgmId
{
    NONE = 0,

    // 100~199: 화면 — 시작 화면, 로비, 대기실처럼 게임 밖 화면입니다.

    /// <summary>시작 화면과 로비의 잔잔한 피아노입니다.</summary>
    /// <remarks>
    /// <b>로비가 같은 번호를 쓰는 것은 의도입니다.</b> 방 목록을 열고 닫을 때마다 곡이
    /// 끊고 다시 시작하면 메뉴를 오가는 동안 음악이 계속 버벅입니다 — 같은 번호를 걸면
    /// <see cref="AudioManager.PlayBgm"/>이 아무것도 하지 않아 그대로 이어집니다.
    /// </remarks>
    START_MENU = 100,

    /// <summary>대기방의 신나는 곡입니다.</summary>
    WAITING_ROOM = 101,

    // 200~299: 인게임 페이즈 — 낮·밤·아침. 페이즈가 바뀔 때 갈아 끼웁니다.

    /// <summary>낮에 그림을 그리는 동안의 평화로운 곡입니다.</summary>
    DAY_DRAWING = 200,

    /// <summary>밤의 약간 긴장되는 곡입니다 — 보강과 사보타주가 오가는 시간입니다.</summary>
    NIGHT_SABOTAGE = 201,

    /// <summary>아침 평가의 간단한 곡입니다.</summary>
    MORNING_REVIEW = 202,

    // 300~399: 특수 — 결투장, 엔딩처럼 한 장면 전용입니다.

    /// <summary>엔딩 축제의 카메라가 도는 동안 흐르는 매우 잔잔한 곡입니다.</summary>
    ENDING_CUTSCENE = 300,
}
