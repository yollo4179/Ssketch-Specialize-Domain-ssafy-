using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 메인 화면(StartScene)의 낮·밤 스킨을 바꿉니다. 배경·로고·간판 스프라이트를 짝지어
/// 들고 있다가 화면이 눌리면 한 번에 갈아 끼웁니다.
/// </summary>
/// <remarks>
/// <para>
/// <b>화면을 하나 더 만들지 않는 이유</b>는 버튼과 흐름이 낮·밤에 완전히 같기 때문입니다.
/// 같은 <see cref="UI_StartBG"/>를 두 벌로 늘리면 버튼 하나를 고칠 때 두 곳을 고쳐야 하고,
/// 한쪽만 고쳐 둔 채로 넘어가는 일이 반드시 생깁니다. 여기서는 <b>그림만</b> 바뀝니다.
/// </para>
/// <para>
/// 어떤 이미지가 어떤 스프라이트를 갖는지는 <c>Tools/UI/Build Main Page V2</c>
/// (<c>MainPageUIBuilder</c>)가 채웁니다. 배치의 주인이 그 도구 하나로 남아 있어야
/// 간판을 옮길 때 두 군데를 손대지 않습니다.
/// </para>
/// <para>
/// 밤 그림이 없는 항목(닉네임 간판)은 <see cref="Swap.NightTint"/>로 어둡게 눌러
/// 밤 배경에서 혼자 밝게 뜨지 않게 합니다.
/// </para>
/// <para>
/// <b>전환은 화면 아무 곳이나 누르면 됩니다.</b> 눈에 보이는 토글 버튼을 우상단에
/// 두었더니 그림이 화려한 배경에 묻혀 찾지 못했습니다. 그래서 배경 전체를 클릭 영역
/// (<see cref="_toggleArea"/>)으로 두고, 그 영역을 간판들보다 <b>아래</b>에 깔았습니다 —
/// uGUI 는 맨 위 그래픽이 클릭을 먼저 먹으므로 간판·팝업을 누르면 전환되지 않고
/// 원래 동작만 일어납니다.
/// </para>
/// </remarks>
[DisallowMultipleComponent]
public sealed class MainPageSkin : MonoBehaviour
{
    /// <summary>이미지 한 장의 낮·밤 짝입니다.</summary>
    [Serializable]
    public struct Swap
    {
        public Image Target;
        public Sprite Day;

        [Tooltip("밤 전용 그림입니다. 비워 두면 낮 그림에 NightTint 만 걸립니다.")]
        public Sprite Night;

        [Tooltip("낮에 곱할 색입니다. 알파가 0이면 흰색(원본 그대로)으로 봅니다.")]
        public Color DayTint;

        [Tooltip("밤에 곱할 색입니다. 알파가 0이면 흰색으로 봅니다. 밤 전용 그림이 "
            + "있으면 무시합니다 — 그림 자체가 이미 밤입니다.")]
        public Color NightTint;

        [Tooltip("낮·밤 그림의 내부 구도가 달라 같은 상자에 넣으면 그림이 어긋나는 것만 "
            + "켭니다. 켜면 아래 네 값으로 상자를 스킨마다 바꿉니다.")]
        public bool MoveRect;

        public Vector2 DaySize;
        public Vector2 DayPosition;
        public Vector2 NightSize;
        public Vector2 NightPosition;
    }

    /// <summary>선택을 기억하는 키입니다. 취향이라 다시 켰을 때 그대로여야 합니다.</summary>
    private const string PreferenceKey = "SSketch.MainPage.Night";

    /// <summary>
    /// 지난번에 밤 스킨을 골라 두었습니까. <b>이 컴포넌트가 없어도</b> 읽을 수 있습니다.
    /// </summary>
    /// <remarks>
    /// 배경음악(<c>BgmDirector</c>)이 씁니다 — 로비처럼 스킨 컴포넌트가 없는 화면에서도
    /// 낮·밤 중 맞는 곡을 걸어야 합니다.
    /// </remarks>
    public static bool PrefersNight => PlayerPrefs.GetInt(PreferenceKey, 0) != 0;

    [SerializeField] private Swap[] _swaps = Array.Empty<Swap>();

    [Tooltip("누르면 낮·밤이 바뀌는 영역입니다. 화면을 덮는 투명 버튼이며 "
        + "간판들보다 아래에 깔려 있습니다.")]
    [SerializeField] private Button _toggleArea;

    [Header("전환 연출")]
    [Tooltip("전환 중 화면을 덮는 검은 판입니다. 모든 것 위(맨 마지막 자식)에 있어야 "
        + "닉네임 카드·제작진 판까지 함께 어두워집니다.")]
    [SerializeField] private Image _fadeOverlay;

    [SerializeField] private float _fadeOutSeconds = 0.16f;
    [SerializeField] private float _fadeInSeconds = 0.22f;

    /// <summary>페이드가 도는 중입니다. 도는 동안 토글을 다시 받지 않습니다.</summary>
    private Coroutine _fade;

    /// <summary>지금 밤 스킨입니까.</summary>
    public bool IsNight { get; private set; }

    /// <summary>스킨이 바뀌었습니다. 화면 밖에서 색을 맞춰야 하는 쪽이 씁니다.</summary>
    public event Action<bool> Changed;

    private void Awake()
    {
        IsNight = PlayerPrefs.GetInt(PreferenceKey, 0) != 0;
        Apply(IsNight, remember: false);
    }

    private void OnEnable()
    {
        if (_toggleArea != null) _toggleArea.onClick.AddListener(Toggle);
    }

    private void OnDisable()
    {
        if (_toggleArea != null) _toggleArea.onClick.RemoveListener(Toggle);

        // 방 목록·방 생성으로 넘어갈 때 UI_StartBG 가 통째로 꺼집니다. 페이드 도중이면
        // 코루틴이 거기서 멈춰 검은 판이 남고, 돌아왔을 때 화면이 새까맣습니다.
        if (_fade != null)
        {
            StopCoroutine(_fade);
            _fade = null;
        }
        if (_fadeOverlay != null)
        {
            SetFade(0f);
            _fadeOverlay.raycastTarget = false;
        }
    }

    /// <summary>
    /// 낮↔밤을 뒤집습니다. 화면을 검게 덮었다가 그림을 갈아 끼우고 다시 밝힙니다.
    /// </summary>
    /// <remarks>
    /// 그림 여러 장이 같은 프레임에 한꺼번에 바뀌면 배경·로고·간판이 제각각 튀어
    /// 보입니다. 검은 화면 뒤에서 바꾸면 그 순간이 가려집니다.
    /// </remarks>
    public void Toggle()
    {
        if (_fade != null) return;

        // 판이 없거나 화면이 꺼져 있으면 코루틴이 돌지 않습니다 — 그냥 바꿉니다.
        if (_fadeOverlay == null || !isActiveAndEnabled)
        {
            Apply(!IsNight, remember: true);
            return;
        }

        _fade = StartCoroutine(SwitchWithFade(!IsNight));
    }

    private IEnumerator SwitchWithFade(bool night)
    {
        // 검은 동안의 클릭은 판이 먹습니다. 안 그러면 어두워지는 사이에 한 번 더 눌려
        // 곧바로 되돌아갑니다.
        _fadeOverlay.raycastTarget = true;

        yield return FadeTo(1f, _fadeOutSeconds);
        Apply(night, remember: true);
        yield return FadeTo(0f, _fadeInSeconds);

        _fadeOverlay.raycastTarget = false;
        _fade = null;
    }

    private IEnumerator FadeTo(float target, float seconds)
    {
        float from = _fadeOverlay.color.a;
        if (seconds > 0f)
        {
            // 메뉴는 timeScale 에 매이면 안 됩니다.
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                SetFade(Mathf.Lerp(from, target, t / seconds));
                yield return null;
            }
        }
        SetFade(target);
    }

    private void SetFade(float alpha)
    {
        Color color = _fadeOverlay.color;
        color.a = alpha;
        _fadeOverlay.color = color;

        // 완전히 투명하면 그릴 것이 없습니다. 화면 전체를 덮는 판이라 켜 두면
        // 매 프레임 헛되이 그려집니다.
        _fadeOverlay.enabled = alpha > 0.001f;
    }

    /// <summary>스킨을 적용합니다.</summary>
    /// <param name="remember">사용자가 직접 고른 것이면 true — 다음 실행에도 유지됩니다.</param>
    public void Apply(bool night, bool remember)
    {
        IsNight = night;

        foreach (Swap swap in _swaps)
        {
            if (swap.Target == null) continue;

            Sprite sprite = night && swap.Night != null ? swap.Night : swap.Day;
            if (sprite != null) swap.Target.sprite = sprite;

            swap.Target.color = night
                ? (swap.Night != null ? Color.white : Resolve(swap.NightTint))
                : Resolve(swap.DayTint);

            if (swap.MoveRect)
            {
                RectTransform rect = swap.Target.rectTransform;
                rect.sizeDelta = night ? swap.NightSize : swap.DaySize;
                rect.anchoredPosition = night ? swap.NightPosition : swap.DayPosition;
            }

            SyncAspect(swap.Target);
            MatchLogoSize(swap, night);
        }

        if (remember)
        {
            PlayerPrefs.SetInt(PreferenceKey, night ? 1 : 0);
            PlayerPrefs.Save();
        }

        Changed?.Invoke(night);
    }

    /// <summary>알파가 0인 색은 "지정 안 함"으로 보고 원본 그대로(흰색) 씁니다.</summary>
    private static Color Resolve(Color tint) => tint.a > 0f ? tint : Color.white;

    private static void MatchLogoSize(Swap swap, bool night)
    {
        if (!swap.MoveRect || swap.Target.name != "MainPageLogoDog" ||
            swap.DaySize.x <= 0f || swap.DaySize.y <= 0f)
            return;

        // 밤 원본은 더 세로로 길어 비율을 유지하면 낮보다 폭이 좁아집니다.
        // 낮 상자를 기준으로 밤 그림을 채워 두 스킨의 표시 크기를 맞춥니다.
        swap.Target.rectTransform.sizeDelta = new Vector2(
            swap.DaySize.x * (night ? 0.96f : 1f), swap.DaySize.y * (night ? 1.1f : 1f));
        swap.Target.preserveAspect = !night || swap.Night == null;
    }

    /// <summary>
    /// 배경처럼 <see cref="AspectRatioFitter"/>로 화면을 덮는 이미지는 스프라이트가 바뀌면
    /// 비율도 다시 알려 줘야 합니다. 안 그러면 낮 그림의 비율로 밤 그림을 늘립니다.
    /// </summary>
    private static void SyncAspect(Image image)
    {
        AspectRatioFitter fitter = image.GetComponent<AspectRatioFitter>();
        if (fitter == null || image.sprite == null) return;

        Rect rect = image.sprite.rect;
        if (rect.height > 0f) fitter.aspectRatio = rect.width / rect.height;
    }
}
