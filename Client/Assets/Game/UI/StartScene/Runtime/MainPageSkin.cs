using System;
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
    }

    /// <summary>선택을 기억하는 키입니다. 취향이라 다시 켰을 때 그대로여야 합니다.</summary>
    private const string PreferenceKey = "SSketch.MainPage.Night";

    [SerializeField] private Swap[] _swaps = Array.Empty<Swap>();

    [Tooltip("누르면 낮·밤이 바뀌는 영역입니다. 화면을 덮는 투명 버튼이며 "
        + "간판들보다 아래에 깔려 있습니다.")]
    [SerializeField] private Button _toggleArea;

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
    }

    public void Toggle() => Apply(!IsNight, remember: true);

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

            SyncAspect(swap.Target);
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
