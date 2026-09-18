/// <summary>
/// 어느 화면·페이즈에서 어떤 곡이 흐르는지 정하는 표입니다.
/// </summary>
/// <remarks>
/// <b>재생하지 않습니다.</b> "무엇을 틀지"만 답하고, 실제 재생은
/// <see cref="BgmDirector"/>가 합니다. 규칙이 순수 함수로 남아 있어야 씬을 띄우지 않고
/// EditMode 테스트로 고정할 수 있습니다.
///
/// <b>App 계층에 있는 이유.</b> 이 표는 씬(<c>Infrastructure/SceneLoading</c>)과
/// 페이즈(<c>Features/Drawing</c>)를 한자리에서 알아야 합니다. 그 둘을 함께 아는 것은
/// 흐름을 조립하는 App 뿐입니다 — <c>Infrastructure/Audio</c>에 두면 인프라가 기능을
/// 거꾸로 참조하게 됩니다(<c>Docs/PROJECT_STRUCTURE.md</c> 참조 방향).
/// </remarks>
public static class BgmPlan
{
    /// <summary>
    /// 이 씬에서 흐를 곡입니다.
    /// </summary>
    /// <param name="sceneName">
    /// 지금 활성 씬의 이름입니다. <see cref="SceneCatalog"/>가 내주는 이름과 같습니다.
    /// </param>
    /// <param name="phase">
    /// 인게임 씬의 현재 페이즈입니다. 인게임이 아니면 무시합니다.
    /// </param>
    /// <param name="mainPageNight">
    /// 메인 화면이 밤 스킨입니까(<see cref="MainPageSkin.IsNight"/>). 시작 화면과 로비에만
    /// 씁니다 — <b>로비까지 따라가는 것은 의도입니다.</b> 밤으로 바꿔 두고 방 목록에
    /// 들어갔을 때 곡만 낮으로 돌아오면 같은 화면인데 음악이 뒤바뀐 것처럼 들립니다.
    /// 스킨 선택은 <c>PlayerPrefs</c>에 남으므로 다시 켜도 유지됩니다.
    /// </param>
    /// <param name="id">흐를 곡입니다. 돌려주는 값이 false면 손대지 않은 값입니다.</param>
    /// <returns>
    /// 이 씬에 <b>정해진 곡이 있으면</b> true 입니다. false는 "조용히 하라"가 아니라
    /// <b>"지금 흐르는 것을 그대로 두라"</b>입니다 — 로딩 화면처럼 잠깐 지나가는 씬에서
    /// 음악을 끊으면, 다음 씬이 같은 곡을 다시 거는 동안 짧은 무음이 생깁니다.
    /// 개발용 씬(<c>NetworkTest</c>, <c>Tools/Scenes</c>)도 여기로 떨어집니다.
    /// </returns>
    public static bool TryResolve(
        string sceneName, GamePhase phase, bool mainPageNight, out eBgmId id) =>
        TryResolve(sceneName, phase, mainPageNight, false, out id);

    /// <param name="deathmatch">
    /// 최상위 동점을 가리는 결투가 도는 중입니까.
    /// </param>
    /// <remarks>
    /// 결투는 서버 페이즈라 낮·밤·아침 어디에도 속하지 않습니다. 이것을 따로 받지 않으면
    /// <see cref="ForPhase"/>가 직전 페이즈(아침)의 곡을 그대로 돌려주어 <b>결투 내내
    /// 평가 곡이 흐릅니다.</b>
    /// </remarks>
    public static bool TryResolve(
        string sceneName, GamePhase phase, bool mainPageNight, bool deathmatch,
        out eBgmId id)
    {
        // 결투는 씬이 아니라 페이즈로 옵니다 — 인게임 씬에 그대로 머문 채 무대만
        // 바뀝니다. 그래서 씬 판정보다 먼저 봅니다.
        if (deathmatch)
        {
            id = eBgmId.DEATHMATCH;
            return true;
        }

        if (sceneName == SceneCatalog.GetSceneName(eSceneId.Start) ||
            sceneName == SceneCatalog.GetSceneName(eSceneId.Lobby))
        {
            id = mainPageNight ? eBgmId.START_MENU_NIGHT : eBgmId.START_MENU_DAY;
            return true;
        }

        if (sceneName == SceneCatalog.GetSceneName(eSceneId.WaitingRoom))
        {
            id = eBgmId.WAITING_ROOM;
            return true;
        }

        if (sceneName == SceneCatalog.GetSceneName(eSceneId.InGame))
        {
            id = ForPhase(phase);
            return true;
        }

        if (sceneName == SceneCatalog.GetSceneName(eSceneId.Ending))
        {
            id = eBgmId.ENDING_CUTSCENE;
            return true;
        }

        id = eBgmId.NONE;
        return false;
    }

    /// <summary>
    /// 인게임 페이즈에 붙는 곡입니다.
    /// </summary>
    /// <remarks>
    /// 평가는 <see cref="GamePhase.Morning"/>입니다 — <c>MatchPhaseMap</c>이
    /// <c>Evaluation</c>과 <c>EvaluationResult</c>를 둘 다 아침으로 접기 때문에,
    /// 점수를 매기는 동안과 결과를 보는 동안 같은 곡이 이어집니다.
    /// </remarks>
    public static eBgmId ForPhase(GamePhase phase) => phase switch
    {
        GamePhase.Night => eBgmId.NIGHT_SABOTAGE,
        GamePhase.Morning => eBgmId.MORNING_REVIEW,
        _ => eBgmId.DAY_DRAWING
    };
}
