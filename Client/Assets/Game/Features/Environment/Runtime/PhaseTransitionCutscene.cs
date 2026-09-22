using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 페이즈가 바뀌는 사이에 하루를 몰아서 보여 줍니다 — 낮 → 노을 → 밤.
/// </summary>
/// <remarks>
/// <para>
/// <b>왜 사이인가.</b> 예전에는 저녁·일몰이 밤 페이즈의 앞부분이라, 밤이 시작해도 한참
/// 노을이었습니다. 노을을 페이즈 <b>사이</b>로 옮기면(<see cref="SkyClock.TransitionSpan"/>)
/// 낮은 끝까지 한낮이고 밤은 첫 프레임부터 한밤중이 됩니다. 대신 그 사이를 아무도 보지
/// 못하게 되므로, 이 컷신이 3.5초에 몰아서 보여 줍니다.
/// </para>
/// <para>
/// <b>3.5초인 이유는 서버입니다.</b> 페이즈 전환에서 서버는 전원의 TransitionReady 를
/// 기다리다가 <c>TransitionTimeoutSeconds = 5</c>초가 지나면 그냥 넘어갑니다
/// (<c>Server/Model/Room/Services/GameLoop/GameLoopService.h</c>). 컷신이 그보다 길면
/// 서버가 먼저 다음 페이즈를 시작해 컷신이 잘리고, 클라이언트마다 다른 그림이 남습니다.
/// </para>
/// <para>
/// <b>카메라를 뺏지 않습니다.</b> 깊이가 더 높은 카메라를 새로 띄워 그 위에 그리고 끝나면
/// 지웁니다 — 추적 대상·각도·커서 잠금을 되돌릴 일이 없습니다.
/// <see cref="EvaluationCutscene"/>과 같은 방식입니다.
/// </para>
/// <para>
/// 조작은 <see cref="PlayerActionGate.IsCutscenePlaying"/>으로 막습니다. 화면을 못 보는
/// 동안 엉뚱한 데로 걸어가거나 떨어지는 사고를 막기 위해서입니다.
/// </para>
/// <para>
/// <b>카메라를 돌리지 않습니다 — 멀미 때문입니다.</b> 처음에는 해가 지는 쪽으로 천천히
/// 돌렸다가 끝에서 되돌렸는데, 그 왕복 회전에서 멀미가 났습니다. 돌아오는 구간이 가는
/// 구간보다 짧아 휙 채는 것이 특히 나빴습니다. 지금은 <b>검은 화면 뒤에서 한 번 컷</b>
/// 하고, 보이는 동안에는 카메라가 완전히 멈춰 있습니다 — 영화가 시점을 바꾸는 방식이고,
/// 컷은 화면이 흐르지 않으므로 멀미를 만들지 않습니다.
/// </para>
/// </remarks>
[DisallowMultipleComponent]
public sealed class PhaseTransitionCutscene : MonoBehaviour
{
    /// <summary>
    /// 컷신 길이(초)입니다. 서버의 전환 대기 상한 5초보다 짧아야 합니다.
    /// </summary>
    public const float DefaultSeconds = 3.5f;

    /// <summary>
    /// 서버에 준비를 알리기까지 기다리는 시간(초)입니다. 컷신 길이보다 <b>짧습니다</b>.
    /// </summary>
    /// <remarks>
    /// <b>5초 타이머는 서버가 전환을 시작할 때부터 돕니다</b>(<c>GameLoopService.cpp</c>의
    /// <c>ScheduleTransitionTimeout</c>). 컷신이 끝날 때까지(3.5초) 준비를 미루면 남는
    /// 여유가 1.5초뿐인데, 그 안에 2906 전파·준비 패킷 왕복이 들어가고 페이즈 경계의
    /// 무거운 작업(평가 전시장 세우기, 그림 옮기기, 빈 캔버스 재생성)까지 겹칩니다.
    /// 히치 한 번이면 넘깁니다.
    ///
    /// 그래서 <b>화면은 3.5초를 다 쓰고, 준비만 먼저 보냅니다.</b> 서버가 그 사이에 다음
    /// 페이즈를 시작해도 화면은 아직 컷신이 덮고 있고, 하늘 스윕은 목표 시각까지 가던
    /// 길을 마저 갑니다 — 끊기는 곳이 없습니다.
    /// </remarks>
    public const float ReadySeconds = 2.6f;

    /// <summary>화면이 검어지는 데 걸리는 시간(초)입니다. 이 뒤에서 시점을 바꿉니다.</summary>
    private const float BlackInSeconds = 0.3f;

    /// <summary>검은 화면에서 다시 밝아지는 데 걸리는 시간(초)입니다.</summary>
    private const float RevealSeconds = 0.4f;

    /// <summary>끝에서 다시 검어지는 데 걸리는 시간(초)입니다.</summary>
    private const float BlackOutSeconds = 0.25f;

    /// <summary>원래 시점으로 돌아온 뒤 밝아지는 데 걸리는 시간(초)입니다.</summary>
    private const float RestoreSeconds = 0.25f;

    /// <summary>레터박스 막대 하나가 차지하는 화면 높이 비율입니다.</summary>
    private const float BarHeightRatio = 0.12f;

    /// <summary>
    /// 카메라가 올려다보는 각도(도)입니다. 음수가 위쪽입니다.
    /// </summary>
    /// <remarks>
    /// <b>많이 올리면 안 됩니다.</b> -18도로 두었더니 지평선이 화면 밖으로 밀려나고,
    /// 그 아래를 하늘 사진의 어두운 밑면이 채워 화면 절반이 검게 나왔습니다. 노을은
    /// 지평선에서 지므로 <b>지평선이 보이는 높이</b>가 맞습니다.
    /// </remarks>
    private const float SkyPitchDeg = -6f;

    private static PhaseTransitionCutscene _active;

    /// <summary>컷신이 끝나기를 기다리는 쪽에게 알립니다.</summary>
    private readonly System.Threading.Tasks.TaskCompletionSource<bool> _completion =
        new System.Threading.Tasks.TaskCompletionSource<bool>();

    /// <summary>서버에 준비를 알려도 되는 시점을 기다리는 쪽에게 알립니다.</summary>
    private readonly System.Threading.Tasks.TaskCompletionSource<bool> _readyGate =
        new System.Threading.Tasks.TaskCompletionSource<bool>();

    private Camera _camera;
    private RectTransform _overlayRoot;
    private CanvasGroup _overlay;
    private RectTransform _topBar;
    private RectTransform _bottomBar;
    private TextMeshProUGUI _caption;

    private Image _fade;
    private UI_TimeTransition _timeTransition;
    private bool _overlayLivesInPopupRoot;

    private float _elapsed;
    private float _seconds = DefaultSeconds;

    /// <summary>플레이어가 보고 있던 각도입니다. 끝에서 이 각도로 돌려놓고 밝힙니다.</summary>
    private Quaternion _playerRotation;

    /// <summary>컷신이 보여 주는 각도입니다(해가 지는 쪽).</summary>
    private Quaternion _skyRotation;

    /// <summary>지금 하늘 쪽을 보고 있습니까. 컷은 검은 화면 뒤에서 한 번씩만 일어납니다.</summary>
    private bool _lookingAtSky;

    /// <summary>지금 전환 컷신이 도는 중입니까.</summary>
    public static bool IsPlaying => _active != null;

    /// <summary>
    /// 컷신이 끝나면 완료되는 대기입니다.
    /// </summary>
    /// <remarks>
    /// 결과는 <see cref="Stop"/>이 메인 스레드에서 채웁니다. 그래서 이것을 기다리던
    /// 코드도 메인 스레드에서 이어집니다 — 네트워크 전송을 다른 스레드에서 하지 않기
    /// 위해서입니다(<c>Task.Delay</c>로 기다리면 그렇게 됩니다).
    /// </remarks>
    public System.Threading.Tasks.Task Completion => _completion.Task;

    /// <summary>
    /// 서버에 <c>TransitionReady</c>를 보내도 되는 시점입니다(<see cref="ReadySeconds"/>).
    /// 컷신이 그 전에 끊기면 그때 바로 열립니다.
    /// </summary>
    public System.Threading.Tasks.Task ReadyGate => _readyGate.Task;

    /// <summary>
    /// 전환 컷신을 시작합니다. 이미 도는 중이면 그것을 그대로 돌려줍니다.
    /// </summary>
    /// <remarks>
    /// 같은 전환을 온라인·오프라인 양쪽에서 부를 수 있어(서버 2906 / 로컬
    /// <c>AdvancePhase</c>) 두 번 열리는 것을 여기서 막습니다.
    /// </remarks>
    public static PhaseTransitionCutscene Play(
        GamePhase from, GamePhase to, float seconds = DefaultSeconds)
    {
        if (_active != null) return _active;

        // 메인 카메라가 없으면(로딩 중, 테스트 씬) 화면에 그릴 곳이 없습니다. 하늘만
        // 몰아 두고 컷신은 건너뜁니다 — 시각이 안 맞는 것보다는 낫습니다.
        Camera source = Camera.main;
        SkyClock.TransitionSpan(from, to, out _, out float endHour);

        if (source == null)
        {
            DayNightController.Instance?.SweepTo(endHour, seconds, to);
            return null;
        }

        var host = new GameObject("PhaseTransitionCutscene");
        var cutscene = host.AddComponent<PhaseTransitionCutscene>();
        cutscene._seconds = Mathf.Max(0.2f, seconds);
        cutscene.Build(source, from, to);

        DayNightController.Instance?.SweepTo(endHour, cutscene._seconds, to);
        PlayerActionGate.IsCutscenePlaying = true;

        _active = cutscene;
        return cutscene;
    }

    /// <summary>
    /// 컷신을 끝냅니다. 기다리던 쪽(온라인 전환)도 여기서 풀립니다.
    /// </summary>
    /// <remarks>
    /// <b>하늘 스윕은 여기서 놓지 않습니다.</b> 온라인에서는 컷신이 끝난 뒤에야 서버에
    /// 준비를 알리고, 다음 페이즈는 그보다 더 뒤에 시작합니다 — 여기서 놓으면 그 틈에
    /// 하늘이 이전 페이즈의 끝 시각으로 되감깁니다. 놓는 시점은
    /// <see cref="DayNightController.SweepTo"/>가 페이즈를 보고 정합니다.
    /// </remarks>
    public void Stop()
    {
        if (_active == this) _active = null;

        PlayerActionGate.IsCutscenePlaying = false;
        _readyGate.TrySetResult(true);
        _completion.TrySetResult(true);

        if (this != null) Destroy(gameObject);
    }

    private void Build(Camera source, GamePhase from, GamePhase to)
    {
        transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);

        var cameraHost = new GameObject("CutsceneCamera");
        cameraHost.transform.SetParent(transform, worldPositionStays: false);

        _camera = cameraHost.AddComponent<Camera>();
        _camera.CopyFrom(source);

        // 원래 카메라보다 뒤에 그려야 화면을 덮습니다. 원본은 건드리지 않습니다.
        _camera.depth = source.depth + 1;

        _playerRotation = source.transform.rotation;
        _skyRotation = SkyRotation(source.transform.rotation);

        BuildOverlay(CaptionFor(from, to));
        if ((from == GamePhase.Day && to == GamePhase.Night) ||
            (from == GamePhase.Night && to == GamePhase.Morning) ||
            (from == GamePhase.Morning && to == GamePhase.Day))
        {
            _timeTransition = new UI_TimeTransition(_overlay.transform, from, to);
            // 시간 표시도 컷씬의 검은 화면 아래에서 등장하고 사라지게 합니다.
            _fade.transform.SetAsLastSibling();
        }
    }

    /// <summary>
    /// 해(또는 달)가 있는 쪽을 올려다보는 각도입니다.
    /// </summary>
    /// <remarks>
    /// 노을은 해가 있는 쪽에서 가장 붉습니다. 등지고 서 있으면 컷신이 파란 하늘만
    /// 보여 주므로, 지금 서 있는 자리에서 <b>몸만 돌려</b> 해 쪽을 봅니다. 자리를 옮기지
    /// 않는 것은 벽이나 지형을 뚫고 들어가지 않기 위해서입니다.
    /// </remarks>
    private static Quaternion SkyRotation(Quaternion fallback)
    {
        DayNightController sky = DayNightController.Instance;
        if (sky == null) return Quaternion.Euler(SkyPitchDeg, fallback.eulerAngles.y, 0f);

        Vector3 toBody = sky.SunDirection;
        Vector3 flat = new Vector3(toBody.x, 0f, toBody.z);
        float yaw = flat.sqrMagnitude > 0.0001f
            ? Quaternion.LookRotation(flat, Vector3.up).eulerAngles.y
            : fallback.eulerAngles.y;

        return Quaternion.Euler(SkyPitchDeg, yaw, 0f);
    }

    private static string CaptionFor(GamePhase from, GamePhase to)
    {
        if (from == GamePhase.Day && to == GamePhase.Night) return "해가 집니다";
        if (from == GamePhase.Night && to == GamePhase.Morning) return "동이 틉니다";
        if (from == GamePhase.Morning && to == GamePhase.Day) return "아침이 밝았습니다";

        // 허용되지 않은 순서지만 화면을 비워 두지는 않습니다.
        return "시간이 흐릅니다";
    }

    private void BuildOverlay(string caption)
    {
        RectTransform popupRoot = GameInstance.Current?.Services?.UI?.Root?.PopupRoot;
        var canvasHost = new GameObject("Overlay", typeof(RectTransform));
        _overlayRoot = canvasHost.GetComponent<RectTransform>();

        if (popupRoot != null)
        {
            // 페이즈 전환은 Popup 레이어 소속입니다. 별도 Canvas/sortingOrder를 만들면
            // UIRoot 계층을 우회하므로 부모 Canvas를 그대로 사용합니다.
            _overlayRoot.SetParent(popupRoot, worldPositionStays: false);
            _overlayRoot.anchorMin = Vector2.zero;
            _overlayRoot.anchorMax = Vector2.one;
            _overlayRoot.offsetMin = Vector2.zero;
            _overlayRoot.offsetMax = Vector2.zero;
            canvasHost.layer = popupRoot.gameObject.layer;
            _overlayLivesInPopupRoot = true;
        }
        else
        {
            // 공용 앱을 만들지 않는 독립 테스트/프리뷰만 기존 자체 Canvas로 표시합니다.
            _overlayRoot.SetParent(transform, worldPositionStays: false);
            var canvas = canvasHost.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasHost.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
        }

        _overlay = canvasHost.AddComponent<CanvasGroup>();
        _overlay.interactable = false;
        _overlay.blocksRaycasts = false;

        _topBar = CreateBar(canvasHost.transform, top: true);
        _bottomBar = CreateBar(canvasHost.transform, top: false);
        _caption = CreateCaption(canvasHost.transform, caption);

        // 화면 전체를 덮는 검은 판입니다. 막대·자막보다 뒤에 만들어 맨 위에 그려지게
        // 합니다 — 시점이 바뀌는 순간을 이것이 가립니다.
        _fade = CreateFade(canvasHost.transform);
    }

    /// <summary>
    /// 레터박스 막대 하나입니다.
    /// </summary>
    /// <remarks>
    /// <b>높이를 픽셀로 주지 않고 앵커로 잡습니다.</b> <c>Screen.height</c>로 계산한
    /// 픽셀을 <c>sizeDelta</c>에 넣으면 <see cref="CanvasScaler"/>가 그 값을 캔버스
    /// 단위로 보고 한 번 더 축소합니다 — 12%로 준 막대가 실제로는 5.6%로 나왔습니다.
    /// 앵커는 비율이라 해상도와 무관합니다.
    /// </remarks>
    private static RectTransform CreateBar(Transform parent, bool top)
    {
        var host = new GameObject(top ? "TopBar" : "BottomBar", typeof(RectTransform));
        host.transform.SetParent(parent, worldPositionStays: false);

        var rect = (RectTransform)host.transform;
        rect.anchorMin = top ? new Vector2(0f, 1f - BarHeightRatio) : new Vector2(0f, 0f);
        rect.anchorMax = top ? new Vector2(1f, 1f) : new Vector2(1f, BarHeightRatio);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        var image = host.AddComponent<Image>();
        image.color = Color.black;
        image.raycastTarget = false;
        return rect;
    }

    private static Image CreateFade(Transform parent)
    {
        var host = new GameObject("Fade", typeof(RectTransform));
        host.transform.SetParent(parent, worldPositionStays: false);

        var rect = (RectTransform)host.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        var image = host.AddComponent<Image>();
        image.color = new Color(0f, 0f, 0f, 0f);
        image.raycastTarget = false;
        return image;
    }

    private static TextMeshProUGUI CreateCaption(Transform parent, string text)
    {
        var host = new GameObject("Caption", typeof(RectTransform));
        host.transform.SetParent(parent, worldPositionStays: false);

        // 아래 레터박스 막대 바로 위에 올립니다. 막대와 마찬가지로 비율로 잡아야
        // 해상도가 달라져도 글자가 막대에 묻히지 않습니다.
        var rect = (RectTransform)host.transform;
        rect.anchorMin = new Vector2(0f, BarHeightRatio);
        rect.anchorMax = new Vector2(1f, BarHeightRatio);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.sizeDelta = new Vector2(0f, 120f);
        rect.anchoredPosition = new Vector2(0f, 24f);

        var label = host.AddComponent<TextMeshProUGUI>();
        label.font = UIFonts.Default;
        label.text = text;
        label.fontSize = 46f;
        label.alignment = TextAlignmentOptions.Center;
        label.color = new Color(1f, 0.96f, 0.88f, 0f);
        label.raycastTarget = false;
        return label;
    }

    /// <summary>
    /// 컷신의 진행입니다. 시간대를 넷으로 나눠 각각 할 일이 다릅니다.
    /// </summary>
    /// <remarks>
    /// <code>
    ///  0.00 ──0.30──  검어짐        (플레이어가 보던 그대로)
    ///  0.30           ▸ 컷: 해가 지는 쪽으로
    ///  0.30 ──0.70──  밝아짐        (레터박스·자막 등장)
    ///  0.70 ──3.05──  고정          (카메라 완전 정지, 하늘만 흐름)
    ///  3.05 ──3.30──  검어짐
    ///  3.30           ▸ 컷: 원래 보던 쪽으로
    ///  3.30 ──3.50──  밝아짐        (끝나면 원래 카메라가 같은 그림을 이어받음)
    /// </code>
    /// 마지막에 원래 각도로 돌려놓고 밝히는 것은, 이 카메라가 사라질 때 드러나는
    /// 플레이어 카메라의 그림과 <b>같은 그림</b>이어야 튀지 않기 때문입니다.
    /// </remarks>
    private void Update()
    {
        _elapsed += Time.deltaTime;

        if (_elapsed >= ReadySeconds) _readyGate.TrySetResult(true);

        float blackOutAt = _seconds - (BlackOutSeconds + RestoreSeconds);
        float restoreAt = _seconds - RestoreSeconds;

        UpdateCamera(restoreAt);
        UpdateFade(blackOutAt, restoreAt);
        UpdateFrame(blackOutAt);
        _timeTransition?.Render(Mathf.Clamp01(_elapsed / _seconds));

        if (_elapsed >= _seconds) Stop();
    }

    /// <summary>
    /// 시점을 바꿉니다. <b>검은 화면 뒤에서 한 번씩만</b> 바꾸고, 그 외에는 건드리지
    /// 않습니다 — 보이는 동안 카메라가 움직이면 멀미가 납니다.
    /// </summary>
    private void UpdateCamera(float restoreAt)
    {
        if (_camera == null) return;

        bool shouldLookAtSky = _elapsed >= BlackInSeconds && _elapsed < restoreAt;
        if (shouldLookAtSky == _lookingAtSky) return;

        _lookingAtSky = shouldLookAtSky;
        _camera.transform.rotation = shouldLookAtSky ? _skyRotation : _playerRotation;
    }

    private void UpdateFade(float blackOutAt, float restoreAt)
    {
        if (_fade == null) return;

        float alpha;
        if (_elapsed < BlackInSeconds)
        {
            alpha = Mathf.Clamp01(_elapsed / BlackInSeconds);
        }
        else if (_elapsed < BlackInSeconds + RevealSeconds)
        {
            alpha = 1f - Mathf.Clamp01((_elapsed - BlackInSeconds) / RevealSeconds);
        }
        else if (_elapsed < blackOutAt)
        {
            alpha = 0f;
        }
        else if (_elapsed < restoreAt)
        {
            alpha = Mathf.Clamp01((_elapsed - blackOutAt) / Mathf.Max(0.01f, restoreAt - blackOutAt));
        }
        else
        {
            alpha = 1f - Mathf.Clamp01((_elapsed - restoreAt) / Mathf.Max(0.01f, _seconds - restoreAt));
        }

        Color color = _fade.color;
        color.a = Mathf.SmoothStep(0f, 1f, alpha);
        _fade.color = color;
    }

    /// <summary>레터박스와 자막입니다. 검은 화면 뒤에서 자리를 잡습니다.</summary>
    private void UpdateFrame(float blackOutAt)
    {
        bool framed = _elapsed >= BlackInSeconds && _elapsed < blackOutAt;
        float visible = framed ? 1f : 0f;

        // 검은 화면 뒤에서 켜고 끕니다 — 막대가 스르륵 늘어나는 것도 시야가 움직이는
        // 느낌을 줍니다.
        if (_topBar != null && _topBar.gameObject.activeSelf != framed)
            _topBar.gameObject.SetActive(framed);
        if (_bottomBar != null && _bottomBar.gameObject.activeSelf != framed)
            _bottomBar.gameObject.SetActive(framed);

        if (_caption == null) return;

        // 자막만 부드럽게 옅어지게 둡니다 — 글자는 움직이지 않으므로 멀미와 무관하고,
        // 딱 끊기면 오히려 눈에 띕니다.
        Color color = _caption.color;
        color.a = Mathf.MoveTowards(color.a, visible, Time.deltaTime / RevealSeconds);
        _caption.color = color;
    }

    private void OnDestroy()
    {
        // Stop 을 거치지 않고 파괴되는 경우(씬 언로드, 도메인 리로드)에도 잠금이 남지
        // 않게 합니다. 조작이 풀리지 않으면 그 판은 통째로 못 움직입니다.
        if (_active == this) _active = null;
        PlayerActionGate.IsCutscenePlaying = false;

        // 기다리던 쪽이 영원히 멈추지 않게 합니다 — 씬이 통째로 내려가도 전환은
        // 계속되어야 합니다.
        _readyGate.TrySetResult(true);
        _completion.TrySetResult(true);

        // PopupRoot는 DontDestroyOnLoad인 UIRoot 아래에 있으므로 컷신 호스트가 사라질 때
        // 외부로 옮긴 화면도 직접 정리해야 다음 씬까지 남지 않습니다.
        if (_overlayLivesInPopupRoot && _overlayRoot != null)
            Destroy(_overlayRoot.gameObject);
    }
}
