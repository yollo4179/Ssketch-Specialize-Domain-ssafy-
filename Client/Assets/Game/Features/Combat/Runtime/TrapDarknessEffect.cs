using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 시야 방해 함정에 걸린 사람의 화면을 어둡게 만듭니다.
/// </summary>
/// <remarks>
/// <para>
/// 화면 위에 검은 판을 덮는 방식이 아니라 <b>카메라가 내 캐릭터만 그리게</b> 합니다.
/// 배경을 검정 단색으로 지우고 컬링 마스크를 전용 레이어로 좁히면, 검은 공간에 캐릭터
/// 하나만 서 있는 화면이 그대로 나옵니다. 덮는 방식으로는 "나만 보인다"를 만들 수 없습니다.
/// </para>
/// <para>
/// <b>전환은 검은 화면을 한 번 거칩니다.</b> 컬링 마스크는 켜고 끄는 값이라 서서히 바꿀
/// 수가 없습니다 — 그대로 바꾸면 세상이 한 프레임에 사라지고 다시 한 프레임에 돌아와
/// 툭툭 끊깁니다. 그래서 검은 덮개를 먼저 짙게 덮고, 완전히 가려진 순간에 마스크를
/// 바꾸고, 다시 덮개를 걷습니다. 눈앞이 캄캄해졌다가 어둠에 적응하는 것처럼 읽힙니다.
/// </para>
/// <para>
/// <b>1인칭에서는 완전한 암전이 됩니다.</b> 1인칭에서는 내 몸이
/// <see cref="LocalFirstPersonVisibility"/>에 의해 이미 숨겨져 있어, 그릴 것이 남지
/// 않기 때문입니다. 의도된 동작입니다.
/// </para>
/// <para>
/// HUD 는 그대로 보입니다. 컬링 마스크는 <c>ScreenSpaceOverlay</c> 캔버스에 영향을 주지
/// 않고, 검은 덮개도 <b>HUD 보다 낮은 정렬 순서</b>의 전용 캔버스에 그려 HUD 아래에
/// 깔립니다 — <c>OnGUI</c> 로 그리면 UI 위에 덮여 함정 개수까지 가려집니다.
/// </para>
/// </remarks>
[DisallowMultipleComponent]
public sealed class TrapDarknessEffect : MonoBehaviour
{
    /// <summary>
    /// 효과 동안 내 캐릭터를 잠시 올려 두는 레이어입니다.
    /// </summary>
    /// <remarks>
    /// 이름 없는 빈 레이어를 씁니다. 프로젝트의 물리 판정은 전부 <c>~0</c>(전체)이라
    /// 레이어가 바뀌어도 충돌·레이캐스트가 달라지지 않습니다. 효과가 끝나면 원래
    /// 레이어로 되돌립니다.
    /// </remarks>
    private const int DarknessLayer = 30;

    /// <summary>검은 덮개가 짙어지거나 걷히는 데 걸리는 시간(초)입니다.</summary>
    private const float FadeSeconds = 0.35f;

    private static readonly Color VoidColor = new Color(0.02f, 0.02f, 0.03f);

    public static TrapDarknessEffect Local { get; private set; }

    private Transform _visualRoot;
    private float _until;

    /// <summary>검은 덮개의 짙기입니다. 1이면 화면이 완전히 가려집니다.</summary>
    private float _cover;

    /// <summary>카메라를 이미 어둠 설정으로 바꿔 두었는지입니다.</summary>
    private bool _worldHidden;

    /// <summary>
    /// 덮개를 그리는 전용 캔버스의 정렬 순서입니다. HUD(기본 0)보다 낮게 둡니다.
    /// </summary>
    /// <remarks>
    /// 처음에는 <c>OnGUI</c> 로 그렸는데, IMGUI 는 uGUI 캔버스 <b>위에</b> 그려져
    /// 함정 개수 표시까지 함께 어두워졌습니다. 정렬 순서를 쓸 수 있는 캔버스로 옮깁니다.
    /// </remarks>
    private const int CoverSortingOrder = -100;

    private Image _coverImage;
    private Camera _camera;
    private CameraClearFlags _savedClearFlags;
    private Color _savedBackground;
    private int _savedCullingMask;
    private int[] _savedLayers;
    private Transform[] _affected;

    /// <summary>남은 시간(초)입니다. 0이면 걸려 있지 않습니다.</summary>
    public float Remaining => Mathf.Max(0f, _until - Time.time);

    private void Awake() => Local = this;

    private void OnDestroy()
    {
        RestoreCamera();
        if (_coverImage != null) Destroy(_coverImage.canvas.gameObject);
        if (Local == this) Local = null;
    }

    /// <summary>캐릭터 모델 루트를 알려 줍니다. 이 부분만 어둠 속에 남습니다.</summary>
    public void Configure(Transform visualRoot) => _visualRoot = visualRoot;

    /// <summary>어둠을 겁니다. 이미 걸려 있으면 <b>더 긴 쪽</b>이 남습니다.</summary>
    public void Apply(float seconds)
    {
        if (seconds <= 0f) return;

        float until = Time.time + seconds;
        if (until > _until) _until = until;
    }

    /// <summary>페이즈 전환처럼 즉시 걷어내야 할 때 씁니다. 전환 연출도 건너뜁니다.</summary>
    public void Clear()
    {
        _until = 0f;
        _cover = 0f;
        RestoreCamera();
        DrawCover();
    }

    /// <summary>
    /// 덮개 짙기를 옮기고, <b>완전히 가려진 순간에만</b> 카메라 설정을 바꿉니다.
    /// </summary>
    /// <remarks>
    /// 순서가 핵심입니다. 가려지기 전에 마스크를 바꾸면 세상이 사라지는 것이 그대로
    /// 보이고, 가려진 뒤에 바꾸면 전환이 눈에 띄지 않습니다.
    /// </remarks>
    private void LateUpdate()
    {
        bool wantDark = Time.time < _until;
        float step = Time.unscaledDeltaTime / Mathf.Max(0.01f, FadeSeconds);

        // 바꿔야 할 것이 남았으면 덮고, 다 바꿨으면 걷습니다.
        bool needsSwap = wantDark != _worldHidden;
        _cover = Mathf.MoveTowards(_cover, needsSwap ? 1f : 0f, step);

        if (needsSwap && _cover >= 1f)
        {
            if (wantDark) HideWorld();
            else RestoreCamera();
        }

        if (_worldHidden) KeepHidden();
        DrawCover();
    }

    /// <summary>
    /// 검은 덮개를 갱신합니다. 필요할 때만 캔버스를 만듭니다.
    /// </summary>
    /// <remarks>
    /// 한 번 만든 캔버스는 지우지 않고 알파만 0으로 둡니다 — 효과가 걸릴 때마다 캔버스를
    /// 만들고 부수면 연출 도중에 한 프레임 비는 일이 생깁니다.
    /// </remarks>
    private void DrawCover()
    {
        if (_coverImage == null)
        {
            if (_cover <= 0.001f) return;
            BuildCover();
            if (_coverImage == null) return;
        }

        Color color = VoidColor;
        color.a = _cover;
        _coverImage.color = color;
        _coverImage.enabled = _cover > 0.001f;
    }

    private void BuildCover()
    {
        GameObject canvasObject = new GameObject("TrapDarknessCover");
        canvasObject.transform.SetParent(null);

        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = CoverSortingOrder;

        GameObject imageObject = new GameObject("Cover");
        imageObject.transform.SetParent(canvasObject.transform, false);

        _coverImage = imageObject.AddComponent<Image>();

        // 클릭을 먹지 않게 합니다. 어두워진 동안에도 아이템은 쓸 수 있어야 합니다.
        _coverImage.raycastTarget = false;

        RectTransform rect = _coverImage.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private void HideWorld()
    {
        _camera = Camera.main;
        if (_camera == null) return;

        // 되돌릴 값을 바꾸기 <b>전에</b> 기억합니다. 이미 검게 바꿔 둔 값을 "원래 값"으로
        // 기억하면 효과가 끝나도 화면이 검은 채로 남습니다.
        _savedClearFlags = _camera.clearFlags;
        _savedBackground = _camera.backgroundColor;
        _savedCullingMask = _camera.cullingMask;

        MoveVisualToDarknessLayer();
        _worldHidden = true;
        KeepHidden();
    }

    /// <summary>시점 전환이 카메라 설정을 건드리므로 매 프레임 다시 확인합니다.</summary>
    private void KeepHidden()
    {
        if (_camera == null)
        {
            _worldHidden = false;
            return;
        }

        _camera.clearFlags = CameraClearFlags.SolidColor;
        _camera.backgroundColor = VoidColor;
        _camera.cullingMask = 1 << DarknessLayer;
    }

    private void MoveVisualToDarknessLayer()
    {
        if (_visualRoot == null) return;

        _affected = _visualRoot.GetComponentsInChildren<Transform>(true);
        _savedLayers = new int[_affected.Length];

        for (int i = 0; i < _affected.Length; i++)
        {
            _savedLayers[i] = _affected[i].gameObject.layer;
            _affected[i].gameObject.layer = DarknessLayer;
        }
    }

    private void RestoreCamera()
    {
        if (!_worldHidden) return;
        _worldHidden = false;

        if (_camera != null)
        {
            _camera.clearFlags = _savedClearFlags;
            _camera.backgroundColor = _savedBackground;
            _camera.cullingMask = _savedCullingMask;
        }

        if (_affected != null && _savedLayers != null)
        {
            for (int i = 0; i < _affected.Length; i++)
            {
                if (_affected[i] != null) _affected[i].gameObject.layer = _savedLayers[i];
            }
        }

        _affected = null;
        _savedLayers = null;
    }

}
