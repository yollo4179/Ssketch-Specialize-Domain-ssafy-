using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 화면과 페이즈를 보고 배경음악을 갈아 끼웁니다. <see cref="BgmPlan"/>이 정한 대로만
/// 겁니다.
/// </summary>
/// <remarks>
/// <b>씬 에셋을 건드리지 않습니다.</b> 여섯 화면에 오브젝트를 하나씩 심으면 씬 여섯 개를
/// 저장해야 하고, 그중 하나라도 다른 사람이 편집 중이면 충돌합니다. 그래서
/// <see cref="RuntimeInitializeOnLoadMethod"/>로 스스로 일어납니다 —
/// <c>HostAuthorityPlaytestRunner</c>가 같은 이유로 쓰는 방식입니다.
///
/// <b>페이즈는 물어봅니다(구독하지 않습니다).</b> <see cref="PhaseController"/>는 낮·밤·
/// 아침이 바뀔 때 알리는 이벤트가 없고, 온라인은 서버 Phase, 오프라인은 자체 타이머로
/// 경로가 갈립니다. 매 프레임 <see cref="PhaseController.Current"/>를 읽어 <b>바뀐
/// 순간만</b> 곡을 겁니다 — <c>DayNightController</c>가 하늘을 맞추는 방식과 같습니다.
///
/// <b><see cref="PhaseController.Instance"/>를 쓰지 않습니다.</b> 그쪽은 없으면 새로
/// 만들고, 그 <c>Awake</c>가 <c>MatchResult.Clear</c>를 부릅니다 — 음악을 걸려다
/// 엔딩 성적표를 지우게 됩니다. 아직 없으면 그냥 이번 프레임을 넘깁니다.
///
/// <b>메인 화면의 낮·밤 스킨도 같은 방식으로 봅니다.</b>
/// <see cref="MainPageSkin.Changed"/> 이벤트가 있지만, 그 컴포넌트는 씬이 올라온 뒤
/// <c>UI_StartBG</c> 프리팹과 함께 생기므로 구독하려면 "아직 없음"을 따로 다뤄야 합니다.
/// 이미 매 프레임 도는 관찰이 있으니 <see cref="MainPageSkin.IsNight"/>를 같이 읽습니다.
/// </remarks>
[DisallowMultipleComponent]
public sealed class BgmDirector : MonoBehaviour
{
    private const string HostName = "@BgmDirector";

    private static BgmDirector _instance;

    private AudioManager _audio;

    /// <summary>마지막으로 건 곡입니다. 같은 곡을 다시 걸지 않으려고 들고 있습니다.</summary>
    private eBgmId _applied = eBgmId.NONE;

    /// <summary>곡을 정할 수 없는 씬(로딩·개발용)에서는 아무것도 하지 않습니다.</summary>
    private bool _sceneHasPlan;

    private string _sceneName = string.Empty;

    /// <summary>메인 화면의 낮·밤 스킨입니다. 시작 화면이 아니면 null 입니다.</summary>
    private MainPageSkin _mainPageSkin;

    /// <summary>
    /// 마지막으로 본 스킨 상태입니다.
    /// </summary>
    /// <remarks>
    /// <b>로비로 넘어가도 들고 갑니다.</b> 로비에는 스킨 컴포넌트가 없으므로, 여기
    /// 기억해 둔 값이 없으면 밤에 방 목록을 열 때마다 곡이 낮으로 돌아갑니다. 시작
    /// 화면을 한 번도 지나지 않고 들어온 경우(개발 중 로비에서 바로 Play)에는
    /// <see cref="MainPageSkin"/>이 저장해 둔 취향을 읽어 맞춥니다.
    /// </remarks>
    private bool _mainPageNight;

    /// <summary>
    /// 첫 씬이 올라온 뒤 스스로 일어납니다.
    /// </summary>
    /// <remarks>
    /// <c>AfterSceneLoad</c>인 것은 <see cref="GameInstance"/>의 서비스 조립이 끝난 뒤에
    /// 붙기 위해서입니다. 더 일찍 깨면 서비스가 없어 자기 <see cref="AudioManager"/>를
    /// 만들게 되는데, 그래도 소리는 나지만(믹서·<c>AudioRoot</c>는 전역) 같은 창구를
    /// 쓰는 편이 설정·로그를 한곳에 모읍니다.
    /// </remarks>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (_instance != null) return;

        var host = new GameObject(HostName);
        DontDestroyOnLoad(host);
        _instance = host.AddComponent<BgmDirector>();
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;
        _mainPageNight = MainPageSkin.PrefersNight;
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        AdoptScene(SceneManager.GetActiveScene().name);
    }

    private void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // 겹쳐 로드한 씬(Additive)은 화면을 바꾸지 않습니다. 배경음악은 "지금 보는
        // 화면"을 따라가야 하므로 주 씬 교체만 셉니다.
        if (mode != LoadSceneMode.Single) return;

        AdoptScene(scene.name);
    }

    private void AdoptScene(string sceneName)
    {
        _sceneName = sceneName;
        _sceneHasPlan = BgmPlan.TryResolve(sceneName, GamePhase.Day, _mainPageNight, false, out _);

        // 씬이 바뀌면 앞 씬의 컴포넌트는 파괴됩니다. 들고 있던 참조를 그대로 두면
        // 파괴된 객체를 계속 읽습니다.
        _mainPageSkin = null;
        Apply();
    }

    private void Update() => Apply();

    private void Apply()
    {
        if (!_sceneHasPlan) return;

        PhaseController phase = PhaseController.Current;

        // 인게임인데 페이즈 컨트롤러가 아직 없으면 낮으로 단정하지 않고 기다립니다.
        // 씬이 올라오는 도중 한 프레임 낮 곡을 걸었다가 곧 밤으로 바꾸면, 페이드가
        // 겹쳐 두 곡이 같이 들립니다.
        if (phase == null && _sceneName == SceneCatalog.GetSceneName(eSceneId.InGame))
        {
            return;
        }

        TrackMainPageSkin();

        GamePhase current = phase != null ? phase.CurrentPhase : GamePhase.Day;
        if (!BgmPlan.TryResolve(
                _sceneName, current, _mainPageNight, IsDeathmatchRunning(), out eBgmId id))
            return;
        if (id == _applied) return;

        Audio?.PlayBgm(id);
        _applied = id;
    }

    /// <summary>
    /// 결투가 도는 중입니까.
    /// </summary>
    /// <remarks>
    /// <b>무대가 실제로 서 있는지로 봅니다.</b> 서버 페이즈만 보면 2904 를 받은 순간부터
    /// 참이 되는데, 결투장을 세우지 못하는 경우(참가자를 못 찾는 등)에도 곡만 바뀌어
    /// 화면과 어긋납니다. 무대가 없으면 곡도 바꾸지 않습니다.
    ///
    /// <see cref="DuelArenaMood"/> 는 결투장이 서는 동안에만 씬에 존재합니다.
    /// </remarks>
    private static bool IsDeathmatchRunning() =>
        UnityEngine.Object.FindFirstObjectByType<DuelArenaMood>() != null;

    /// <summary>
    /// 메인 화면의 낮·밤 스킨을 따라갑니다.
    /// </summary>
    /// <remarks>
    /// <b>꺼진 오브젝트까지 찾습니다</b>(<see cref="FindObjectsInactive.Include"/>).
    /// 방 목록·방 만들기로 들어가면 <c>UI_StartBG</c>가 통째로 꺼지는데, 기본 탐색은
    /// 꺼진 것을 건너뛰어 그 순간 스킨을 잃고 곡이 낮으로 돌아갑니다.
    ///
    /// 찾은 뒤에는 참조를 들고 있습니다 — 매 프레임 탐색하지 않기 위해서입니다.
    /// </remarks>
    private void TrackMainPageSkin()
    {
        if (_sceneName != SceneCatalog.GetSceneName(eSceneId.Start)) return;

        if (_mainPageSkin == null)
        {
            // 스킨은 씬이 올라온 뒤 UI 프리팹과 함께 생깁니다. 찾을 때까지 매 프레임
            // 봅니다 — 시작 화면에서만 도는 탐색이고, 찾으면 멈춥니다.
            _mainPageSkin = FindFirstObjectByType<MainPageSkin>(FindObjectsInactive.Include);
            if (_mainPageSkin == null) return;
        }

        _mainPageNight = _mainPageSkin.IsNight;
    }

    /// <summary>
    /// 소리를 내는 창구입니다.
    /// </summary>
    /// <remarks>
    /// <b><see cref="GameInstance.Instance"/>를 부르지 않습니다.</b> 그쪽은 없으면 빈
    /// <c>GameInstance</c>를 만들고, <c>ProjectConfig</c> 없이 만들어진 것은 서비스
    /// 조립에 실패합니다 — 음악 하나 때문에 그 씬의 EntryPoint 전체가 무너집니다.
    /// 이미 있는 것만 찾아 쓰고, 없으면 자기 것을 만듭니다(믹서와 <c>AudioRoot</c>는
    /// 전역이라 결과는 같습니다).
    /// </remarks>
    private AudioManager Audio
    {
        get
        {
            if (_audio != null) return _audio;

            GameInstance instance = FindFirstObjectByType<GameInstance>();
            AppServices services = instance != null ? instance.Services : null;

            _audio = services != null ? services.Audio : new AudioManager();
            return _audio;
        }
    }
}
