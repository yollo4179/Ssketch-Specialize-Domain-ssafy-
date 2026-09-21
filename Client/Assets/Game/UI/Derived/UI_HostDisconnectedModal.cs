using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 게임 도중 호스트가 방을 나갔을 때 게스트에게 표시하는 확인 모달입니다.
/// 확인 이후의 방 퇴장과 씬 이동은 EntryPoint 소유 컨트롤러가 처리합니다.
/// </summary>
public sealed class UI_HostDisconnectedModal : UIModal
{
    private const string PanelTexturePath =
        "Art/UI/Export/DayTheme/window_password_modal_blank";
    private const string ButtonTexturePath =
        "Art/UI/Export/DayTheme/button_wood_blank";

    private enum Buttons { ConfirmButton }
    private enum Texts { TitleLabel, MessageLabel, ConfirmLabel }

    private Button _confirmButton;
    private TextMeshProUGUI _confirmLabel;

    public event Action Confirmed;

    public static UI_HostDisconnectedModal Create()
    {
        var root = new GameObject(nameof(UI_HostDisconnectedModal), typeof(RectTransform));
        int uiLayer = LayerMask.NameToLayer("UI");
        if (uiLayer >= 0) root.layer = uiLayer;
        return root.AddComponent<UI_HostDisconnectedModal>();
    }

    protected override void OnInitialize()
    {
        base.OnInitialize();
        Stretch(RectTransform);

        Image dimmer = CreateRect("Dimmer", RectTransform).gameObject.AddComponent<Image>();
        dimmer.color = new Color(0f, 0f, 0f, 0.62f);
        dimmer.raycastTarget = true;
        Stretch(dimmer.rectTransform);

        RawImage panel = CreateRect("Panel", RectTransform).gameObject.AddComponent<RawImage>();
        panel.texture = LoadTexture(PanelTexturePath);
        panel.raycastTarget = true;
        SetCentered(panel.rectTransform, new Vector2(620f, 465f), Vector2.zero);

        CreateLabel(nameof(Texts.TitleLabel), panel.transform, "경고",
            new Vector2(0f, 116f), new Vector2(390f, 62f), 43f);

        Image separator = CreateRect("Separator", panel.transform).gameObject.AddComponent<Image>();
        separator.color = new Color32(111, 74, 43, 150);
        separator.raycastTarget = false;
        SetCentered(separator.rectTransform, new Vector2(330f, 2f), new Vector2(0f, 72f));

        CreateLabel(nameof(Texts.MessageLabel), panel.transform, "호스트 연결이 끊겼습니다.",
            new Vector2(0f, 17f), new Vector2(430f, 76f), 31f);

        RectTransform buttonRect = CreateRect(nameof(Buttons.ConfirmButton), panel.transform);
        SetCentered(buttonRect, new Vector2(300f, 68f), new Vector2(0f, -101f));
        RawImage buttonImage = buttonRect.gameObject.AddComponent<RawImage>();
        buttonImage.texture = LoadTexture(ButtonTexturePath);
        // 원본 버튼 텍스처의 넓은 투명 여백을 제외하고 나무 버튼 영역만 사용합니다.
        buttonImage.uvRect = new Rect(0.055f, 0.39f, 0.90f, 0.39f);
        buttonImage.raycastTarget = true;
        Button button = buttonRect.gameObject.AddComponent<Button>();
        button.targetGraphic = buttonImage;
        button.transition = Selectable.Transition.ColorTint;
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, 0.94f, 0.78f, 1f);
        colors.pressedColor = new Color(0.78f, 0.68f, 0.53f, 1f);
        colors.disabledColor = new Color(0.65f, 0.65f, 0.65f, 0.75f);
        colors.colorMultiplier = 1f;
        button.colors = colors;

        CreateLabel(nameof(Texts.ConfirmLabel), buttonRect, "확인",
            Vector2.zero, new Vector2(210f, 48f), 28f);

        Bind<Button>(typeof(Buttons));
        Bind<TextMeshProUGUI>(typeof(Texts));
        _confirmButton = Get<Button>((int)Buttons.ConfirmButton);
        _confirmLabel = Get<TextMeshProUGUI>((int)Texts.ConfirmLabel);
        if (_confirmButton == null || _confirmLabel == null)
            throw new InvalidOperationException("호스트 연결 종료 모달 UI 바인딩에 실패했습니다.");

        _confirmButton.onClick.AddListener(OnConfirmClicked);
    }

    protected override void OnOpened()
    {
        SetBusy(false);
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(_confirmButton.gameObject);
    }

    public void SetBusy(bool busy)
    {
        if (_confirmButton == null) return;
        _confirmButton.interactable = !busy;
        _confirmLabel.text = busy ? "이동 중..." : "확인";
    }

    public override void OnEscape()
    {
        // 방을 잃은 상태이므로 ESC로 닫히지 않습니다.
    }

    private void OnConfirmClicked() => Confirmed?.Invoke();

    private void OnDestroy()
    {
        if (_confirmButton != null)
            _confirmButton.onClick.RemoveListener(OnConfirmClicked);
    }

    private static RectTransform CreateRect(string name, Transform parent)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.gameObject.layer = parent.gameObject.layer;
        return rect;
    }

    private static TextMeshProUGUI CreateLabel(string name, Transform parent, string text,
        Vector2 position, Vector2 size, float fontSize)
    {
        RectTransform rect = CreateRect(name, parent);
        SetCentered(rect, size, position);
        TextMeshProUGUI label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        HeritageFonts.TryApply(label);
        label.text = text;
        label.color = new Color32(61, 40, 25, 255);
        label.fontSize = fontSize;
        label.enableAutoSizing = true;
        label.fontSizeMin = 18f;
        label.fontSizeMax = fontSize;
        label.alignment = TextAlignmentOptions.Center;
        label.overflowMode = TextOverflowModes.Ellipsis;
        label.raycastTarget = false;
        return label;
    }

    private static Texture2D LoadTexture(string resourcePath)
    {
        Texture2D texture = Resources.Load<Texture2D>(resourcePath);
        if (texture == null)
            throw new InvalidOperationException($"호스트 연결 종료 모달 에셋을 찾을 수 없습니다: {resourcePath}");
        return texture;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void SetCentered(RectTransform rect, Vector2 size, Vector2 position)
    {
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
    }
}
