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

    /// <summary>시작 화면 <b>낮 스킨</b>과 로비의 잔잔한 피아노입니다.</summary>
    /// <remarks>
    /// <b>로비가 같은 번호를 쓰는 것은 의도입니다.</b> 방 목록을 열고 닫을 때마다 곡이
    /// 끊고 다시 시작하면 메뉴를 오가는 동안 음악이 계속 버벅입니다 — 같은 번호를 걸면
    /// <see cref="AudioManager.PlayBgm"/>이 아무것도 하지 않아 그대로 이어집니다.
    /// </remarks>
    START_MENU_DAY = 100,

    /// <summary>대기방의 신나는 곡입니다.</summary>
    WAITING_ROOM = 101,

    /// <summary>시작 화면 <b>밤 스킨</b>의 곡입니다 — 달빛 숲.</summary>
    /// <remarks>
    /// 메인 화면은 아무 곳이나 누르면 낮↔밤 그림이 바뀝니다(<see cref="MainPageSkin"/>).
    /// 그림만 바뀌고 음악은 그대로면 밤 화면에서 낮 곡이 흘러 어긋납니다.
    ///
    /// <b>번호가 102 인 것은 101 이 이미 대기방이기 때문입니다.</b> 낮 곡을 101 로 밀고
    /// 붙여 쓰는 쪽이 보기 좋지만, 번호를 다시 매기면 카탈로그가 물고 있는 곡이 조용히
    /// 뒤바뀝니다 — 컴파일도 통과하고 로그도 남지 않습니다.
    /// </remarks>
    START_MENU_NIGHT = 102,

    // 200~299: 인게임 페이즈 — 낮·밤·아침. 페이즈가 바뀔 때 갈아 끼웁니다.

    /// <summary>낮에 그림을 그리는 동안의 평화로운 곡입니다.</summary>
    DAY_DRAWING = 200,

    /// <summary>밤의 약간 긴장되는 곡입니다 — 보강과 사보타주가 오가는 시간입니다.</summary>
    NIGHT_SABOTAGE = 201,

    /// <summary>아침 평가의 간단한 곡입니다.</summary>
    MORNING_REVIEW = 202,

    /// <summary>최상위 동점을 가리는 결투장의 곡입니다.</summary>
    /// <remarks>
    /// 결투는 서버 페이즈(<see cref="ServerGameLoopPhase.Deathmatch"/>)라 낮·밤·아침
    /// 어디에도 속하지 않습니다. 그래서 <see cref="BgmPlan.ForPhase"/>의 기본값(낮)으로
    /// 떨어지지 않도록 따로 받습니다 — <b>그냥 두면 결투 내내 아침 평가 곡이
    /// 흐릅니다.</b>
    /// </remarks>
    DEATHMATCH = 203,

    // 300~399: 특수 — 결투장, 엔딩처럼 한 장면 전용입니다.

    /// <summary>엔딩 축제의 카메라가 도는 동안 흐르는 매우 잔잔한 곡입니다.</summary>
    ENDING_CUTSCENE = 300,
}
