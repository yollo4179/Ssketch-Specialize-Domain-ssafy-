/// <summary>
/// 효과음 식별자입니다.
/// </summary>
/// <remarks>
/// <see cref="ePrefabId"/>와 같은 관례입니다 — 코드는 <b>번호만</b> 알고, 실제 클립은
/// <see cref="AudioCatalog"/>이 물고 있습니다. 파일 경로를 코드에 적으면 에셋을 옮길
/// 때마다 코드가 깨지고, 그 고장은 실행해 봐야 드러납니다.
///
/// <b>번호는 한 번 정하면 바꾸지 않습니다.</b> 카탈로그 에셋이 번호로 클립을 물고
/// 있어서, 번호를 다시 매기면 <b>소리가 조용히 뒤바뀝니다</b> — 컴파일도 통과하고
/// 로그도 남지 않습니다. 쓰지 않게 된 항목은 지우지 말고 주석으로 표시해 두십시오.
///
/// 구간은 쓰임새로 나눕니다. 새 소리를 넣을 때 아무 데나 붙이지 말고 해당 구간의
/// 다음 번호를 쓰십시오.
/// </remarks>
public enum eSfxId
{
    NONE = 0,

    // 100~199: UI — 화면 조작에 붙는 소리입니다. 2D로 재생합니다(거리 감쇠 없음).

    /// <summary>버튼을 누를 때 나는 소리입니다.</summary>
    /// <remarks>
    /// <b>화면마다 따로 달지 않습니다.</b> <see cref="UIBase"/>가 열릴 때 자기 밑의 버튼을
    /// 전부 훑어 <see cref="UIClickSfx"/>를 겁니다 — 버튼 하나를 새로 놓을 때마다 소리를
    /// 잊지 않으려고 애쓰는 대신, 잊어도 울리게 만든 것입니다.
    /// </remarks>
    UI_BUTTON_CLICK = 100,

    // 200~299: 플레이어 — 걷기·점프·착지처럼 캐릭터 몸에서 나는 소리입니다.

    /// <summary>걸을 때 한 걸음마다 나는 소리입니다.</summary>
    /// <remarks>
    /// <b>내 발소리만이 아닙니다.</b> <see cref="FootstepPlayer"/>가 모든 캐릭터에 붙어
    /// 그 자리에서 울리므로, 남이 다가오는 것을 소리로 알 수 있습니다 — 밤에 남의 집에
    /// 들어가는 게임이라 그것이 규칙의 일부입니다.
    ///
    /// <b>표면을 가리지 않는 기본값입니다.</b> 202 부터 표면별 소리가 있고
    /// <see cref="FootstepPlayer"/>가 바닥을 물어봅니다. 이 둘은 물어볼 바닥이 없을 때
    /// — Terrain 이 없는 씬(대기방·실내·결투장)이나 판정이 실패했을 때 — 씁니다.
    /// </remarks>
    PLAYER_FOOTSTEP_WALK = 200,

    /// <summary>뛸 때 나는 발소리입니다. 걸을 때보다 세고 보폭도 넓습니다.</summary>
    PLAYER_FOOTSTEP_RUN = 201,

    // 202~209: 표면별 발소리. <b>표면마다 걷기·뛰기를 짝으로 붙입니다</b> — 번호는 한 번
    // 정하면 못 바꾸므로(이 파일 머리말), 표면을 늘릴 자리를 짝 단위로 남겨 둡니다.
    //
    // 어느 표면인지는 FootstepPlayer 가 발밑을 보고 정합니다. Terrain 은 스플랫맵의
    // 우세 레이어로, 물은 Water 레이어 콜라이더로 가립니다.

    /// <summary>풀밭을 걸을 때입니다. 메인맵 <c>Ground_Meadow</c> 레이어입니다.</summary>
    PLAYER_FOOTSTEP_WALK_GRASS = 202,

    /// <summary>풀밭을 뛸 때입니다.</summary>
    PLAYER_FOOTSTEP_RUN_GRASS = 203,

    /// <summary>
    /// 흙·맨땅을 걸을 때입니다. <c>Ground_WarmEarth</c>·<c>Ground_LeafLitter</c> 레이어입니다.
    /// </summary>
    PLAYER_FOOTSTEP_WALK_DIRT = 204,

    /// <summary>흙·맨땅을 뛸 때입니다.</summary>
    PLAYER_FOOTSTEP_RUN_DIRT = 205,

    /// <summary>
    /// 바위·자갈을 걸을 때입니다. <c>Ground_ScatteredGravel</c> 레이어입니다.
    /// </summary>
    PLAYER_FOOTSTEP_WALK_ROCK = 206,

    /// <summary>바위·자갈을 뛸 때입니다.</summary>
    PLAYER_FOOTSTEP_RUN_ROCK = 207,

    /// <summary>얕은 물을 걸을 때입니다. 빌트인 <c>Water</c> 레이어 콜라이더입니다.</summary>
    PLAYER_FOOTSTEP_WALK_WATER = 208,

    /// <summary>얕은 물을 뛸 때입니다.</summary>
    PLAYER_FOOTSTEP_RUN_WATER = 209,

    // 210~219: 표면을 더 늘릴 자리입니다(나무 바닥·타일 등). 비워 둡니다.

    // 220~229: 발이 아니라 <b>몸이 스치는</b> 소리입니다. 발소리와 함께, 또는 발소리
    // 없이도 날 수 있어 표면 번호와 짝을 짓지 않습니다.

    /// <summary>풀숲을 헤치고 지나갈 때 나는 스침입니다.</summary>
    /// <remarks>
    /// <b>발소리가 아니라 그 위에 얹는 소리입니다.</b> 발소리는 걸음마다 나지만 이것은
    /// 더 긴 간격으로 납니다 — 걸음마다 울리면 발소리와 뭉쳐 한 덩어리로 들립니다.
    ///
    /// <b>풀 지형 위에서만 납니다.</b> 판정은 발소리와 같은 스플랫맵을 씁니다
    /// (<see cref="FootstepPlayer"/>). 이 맵의 풀은 Terrain 디테일이나 콜라이더가 아니라
    /// <b>텍스처로 칠해져</b> 있어, 실제 풀 오브젝트에 부딪혔는지는 물어볼 방법이 없습니다.
    /// </remarks>
    PLAYER_FOLEY_GRASS_RUSTLE = 220,

    // 300~399: 그리기 — 이젤, 붓, 캔버스 완성.

    // 400~499: 전투 — 발사·타격·기절.

    /// <summary>날아가는 무기가 공기를 가르는 소리입니다.</summary>
    /// <remarks>
    /// <b>발사음이 아니라 비행음입니다.</b> 총구에서 한 번 울리고 끝납니다 — 날아가는
    /// 내내 따라다니지 않습니다. 따라다니게 하려면 투사체마다 <see cref="AudioSource"/>를
    /// 달아야 하는데, 로켓은 풀에서 돌려 쓰므로 소리가 끝나기 전에 반납되면 그 자리에서
    /// 뚝 끊깁니다.
    /// </remarks>
    WEAPON_FLIGHT_WHOOSH = 400,

    /// <summary>섬광탄을 던질 때 손에서 나는 소리입니다.</summary>
    WEAPON_FLASHBANG_THROW = 401,

    /// <summary>섬광탄이 터지는 소리입니다. 던진 자리에서 납니다.</summary>
    WEAPON_FLASHBANG_BURST = 402,

    /// <summary>
    /// 섬광에 눈이 먼 사람에게만 들리는 이명입니다.
    /// </summary>
    /// <remarks>
    /// <b>월드 소리가 아닙니다.</b> 터진 자리가 아니라 <b>맞은 사람의 귀</b>에서 나므로
    /// 거리로 작아지지 않고, 다른 사람에게는 들리지 않습니다.
    ///
    /// <b>효과음 그룹을 타지 않습니다.</b> 이명이 들리는 동안 다른 소리를 줄이는데
    /// (<see cref="AudioManager.Deafen"/>), 같은 그룹에 있으면 이명까지 같이 줄어
    /// 아무 일도 일어나지 않은 것이 됩니다. Master 로 따로 나갑니다.
    /// </remarks>
    PLAYER_TINNITUS = 403,

    /// <summary>연막탄을 던질 때 나는 소리입니다.</summary>
    WEAPON_SMOKE_THROW = 404,

    /// <summary>연막이 퍼지는 소리입니다. 터지는 소리보다 길게 새어 나옵니다.</summary>
    WEAPON_SMOKE_BURST = 405,

    /// <summary>
    /// 연막이 피어 있는 동안 계속 깔리는 "쉭—" 입니다.
    /// </summary>
    /// <remarks>
    /// <b>유일하게 루프로 도는 효과음입니다.</b> 그래서 재생기 풀
    /// (<see cref="AudioRoot"/>)을 쓰지 않습니다 — 풀은 단발용이라 루프를 맡기면 그
    /// 재생기가 연막이 걷힐 때까지 묶여 다른 소리가 못 씁니다. 연막 오브젝트가 자기
    /// <see cref="AudioSource"/> 를 들고 있습니다(<see cref="SmokeCloudAudio"/>).
    ///
    /// 클립도 팩이 아니라 합성입니다 — 팩의 가스 소리는 0.58초 단발이라 이어 붙이면
    /// 뜁니다(<c>SmokeHissClipBuilder</c>).
    /// </remarks>
    WEAPON_SMOKE_LOOP = 406,

    /// <summary>근접무기를 휘두르는 소리입니다. 맞든 안 맞든 납니다.</summary>
    /// <remarks>
    /// <b>맞았는지와 무관합니다.</b> 헛스윙에도 소리가 나야 "휘둘렀다"가 읽히고,
    /// 옆 사람도 누가 무기를 쓰고 있다는 것을 압니다.
    /// </remarks>
    WEAPON_MELEE_SWING = 407,

    /// <summary>근접무기가 사람을 때린 "퍽" 입니다.</summary>
    /// <remarks>
    /// 휘두름(<see cref="WEAPON_MELEE_SWING"/>)과 <b>짝으로</b> 납니다 — 휘두르는 소리만
    /// 나고 맞는 소리가 없으면 때린 사람이 "맞았나?" 를 화면으로만 판단해야 합니다.
    /// </remarks>
    WEAPON_MELEE_HIT = 408,

    // 500~599: 상호작용 — 줍기·놓기·문·승강장.

    // 600~699: 페이즈 — 낮·밤·아침 전환, 평가 시작과 결과 공개.

    // 700~799: 결투장 — 시작, 장외, 승부 확정.
}
