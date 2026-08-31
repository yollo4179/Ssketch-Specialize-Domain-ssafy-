using UnityEngine;

/// <summary>
/// 걸어가서 E로 날씨를 바꾸는 월드 콘솔입니다. <see cref="DayNightButton"/>과 같은
/// <see cref="IInteractable"/> 패턴이며, 낮/밤 콘솔 옆에 별도로 섭니다 — 날씨는
/// 낮/밤과 곱해지는 축이라 버튼도 따로 두는 편이 상태를 이해하기 쉽습니다.
///
/// 날씨 종류를 이 파일이 알지 못하는 것은 의도한 것입니다. 목록은 전부
/// <see cref="WeatherConfig"/>가 들고 있고, 여기서는 "다음으로 넘긴다"만 합니다.
/// 그래서 날씨를 추가해도 이 파일은 고칠 필요가 없습니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class WeatherButton : MonoBehaviour, IInteractable
{
    [SerializeField] private float _interactionRange = 3f;
    [SerializeField] private Renderer _panelRenderer;

    public float InteractionRange => _interactionRange;

    public bool HoldsInteractorInPlace => false;

    public string InteractPromptText =>
        WeatherController.Instance != null
            ? "E : 날씨 변경 (" + WeatherController.Instance.NextLabel + ")"
            : "E : 날씨 변경";

    public void Configure(Renderer panelRenderer)
    {
        _panelRenderer = panelRenderer;
        UpdatePanel();
    }

    private void Start() => UpdatePanel();

    public bool CanInteract(Vector3 interactorPosition) => WeatherController.Instance != null;

    public void Interact()
    {
        WeatherController.Instance?.CycleWeather();
        UpdatePanel();
    }

    private void UpdatePanel()
    {
        if (_panelRenderer == null) return;

        if (WeatherController.Instance == null)
        {
            _panelRenderer.material.color = Color.white;
            return;
        }

        _panelRenderer.material.color = ColorOfIndex(
            WeatherController.Instance.CurrentIndex, WeatherController.Instance.WeatherCount);
    }

    /// <summary>
    /// 패널 색은 현재 날씨 인덱스에서 색상환을 따라 뽑습니다. 날씨를 목록에 추가해도
    /// 색을 따로 정해줄 필요가 없고, 개수가 몇이든 서로 구분되는 색이 나옵니다.
    /// </summary>
    private static Color ColorOfIndex(int index, int count)
    {
        if (count <= 0) return Color.white;
        float hue = (index % count) / (float)count;
        return Color.HSVToRGB(hue, 0.55f, 0.9f);
    }
}
