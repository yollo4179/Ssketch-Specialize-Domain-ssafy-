using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// LobbyScene의 기능과 UI를 연결하는 진입점입니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class LobbyEntryPoint : MonoBehaviour
{
    private Button _nextButton;
    private SceneFlowManager _sceneFlow;

    private void Start()
    {
        AppServices services = GameInstance.Instance.Services;
        _sceneFlow = services.SceneFlow;
        _nextButton = SceneNavigationButtonFactory.Create(
            services.UI.Root.FixedRoot);
        _nextButton.onClick.AddListener(OnNextRequested);
    }

    private void OnDestroy()
    {
        if (_nextButton == null)
        {
            return;
        }

        _nextButton.onClick.RemoveListener(OnNextRequested);
        Destroy(_nextButton.gameObject);
    }

    private void OnNextRequested()
    {
        _sceneFlow.Load(eSceneId.WaitingRoom);
    }
}

internal static class SceneNavigationButtonFactory
{
    public static Button Create(RectTransform parent)
    {
        GameObject buttonObject = new GameObject(
            "UI_Test_NextButton",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Button));
        buttonObject.layer = parent.gameObject.layer;

        RectTransform buttonRect =
            buttonObject.GetComponent<RectTransform>();
        buttonRect.SetParent(parent, false);
        buttonRect.anchorMin = Vector2.one;
        buttonRect.anchorMax = Vector2.one;
        buttonRect.pivot = Vector2.one;
        buttonRect.anchoredPosition = new Vector2(-32f, -32f);
        buttonRect.sizeDelta = new Vector2(160f, 56f);

        Image background = buttonObject.GetComponent<Image>();
        background.color = new Color(0.12f, 0.4f, 0.85f, 0.95f);

        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = background;

        GameObject labelObject = new GameObject(
            "Label",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(TextMeshProUGUI));
        labelObject.layer = buttonObject.layer;

        RectTransform labelRect = labelObject.GetComponent<RectTransform>();
        labelRect.SetParent(buttonRect, false);
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;

        TextMeshProUGUI label = labelObject.GetComponent<TextMeshProUGUI>();
        label.text = "다음씬 이동";
        label.alignment = TextAlignmentOptions.Center;
        label.fontSize = 26f;
        label.color = Color.white;
        label.raycastTarget = false;
        UIFonts.TryApplyDefault(label);

        buttonRect.SetAsLastSibling();
        return button;
    }
}
