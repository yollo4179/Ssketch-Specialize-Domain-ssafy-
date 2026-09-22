using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>캐릭터 머리 위에서 카메라를 향하는 월드 공간 닉네임 표지입니다.</summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(100)]
public sealed class PlayerNameplate : MonoBehaviour
{
    public const string AnchorName = "NicknamePlaceholder";

    // 마커가 없는 구형 프리팹의 머리 뼈 위에 적용하는 기본 높이입니다.
    private const float PlateCenterAboveHead = 1.0f;
    private const float WorldScale = 0.01f;
    private const float PlateHeight = 42f;
    private const float BackgroundHeight = 30f;
    private const float BackgroundHorizontalInset = 5f;
    private const float HorizontalPadding = 28f;
    private const float MinimumPlateWidth = 72f;
    private const float MaximumPlateWidth = 300f;

    private Transform _anchor;
    private bool _usesPlaceholder;
    private RectTransform _plate;
    private Canvas _canvas;
    private TextMeshProUGUI _label;
    private Camera _camera;

    /// <summary>
    /// 플레이어 신원과 이름표를 오브젝트에 연결합니다. 같은 오브젝트에 다시 호출해도
    /// 이름표를 중복 생성하지 않으므로 풀링된 로컬 캐릭터에도 안전합니다.
    /// </summary>
    public static PlayerNameplate Attach(GameObject character, CharacterRig rig, RoomPlayer player)
    {
        if (character == null) throw new System.ArgumentNullException(nameof(character));
        if (rig == null) throw new System.ArgumentNullException(nameof(rig));
        if (player == null) return null;

        PlayerObjectIdentity identity = character.GetComponent<PlayerObjectIdentity>();
        if (identity == null) identity = character.AddComponent<PlayerObjectIdentity>();
        identity.Configure(player);

        PlayerNameplate nameplate = character.GetComponent<PlayerNameplate>();
        if (nameplate == null) nameplate = character.AddComponent<PlayerNameplate>();
        nameplate.Configure(character.transform.Find(AnchorName), rig.Head, identity.Nickname);
        return nameplate;
    }

    private void Configure(Transform placeholder, Transform head, string nickname)
    {
        RebindAnchor(placeholder, head);
        EnsureLabel();
        _label.text = string.IsNullOrWhiteSpace(nickname) ? "Player" : nickname;
        ResizePlateToText();
        enabled = true;
    }

    /// <summary>스킨 교체 후 이름표의 배치 마커를 다시 연결합니다.</summary>
    public void RebindAnchor(Transform placeholder, Transform head)
    {
        _usesPlaceholder = placeholder != null;
        _anchor = _usesPlaceholder ? placeholder : head != null ? head : transform;
    }

    private void EnsureLabel()
    {
        if (_label != null) return;

        Transform existing = transform.Find("PlayerNameplate");
        GameObject plateObject = existing != null && existing.GetComponent<Canvas>() != null
            ? existing.gameObject
            : new GameObject(
                "PlayerNameplate",
                typeof(RectTransform),
                typeof(Canvas));
        plateObject.transform.SetParent(transform, false);

        _plate = plateObject.GetComponent<RectTransform>();
        _plate.sizeDelta = new Vector2(MaximumPlateWidth, PlateHeight);
        _plate.localScale = Vector3.one * WorldScale;

        _canvas = plateObject.GetComponent<Canvas>();
        _canvas.renderMode = RenderMode.WorldSpace;
        _canvas.overrideSorting = true;
        _canvas.sortingOrder = 100;

        Transform backgroundTransform = plateObject.transform.Find("Background");
        GameObject backgroundObject = backgroundTransform != null
            ? backgroundTransform.gameObject
            : new GameObject(
                "Background",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image));
        backgroundObject.transform.SetParent(plateObject.transform, false);
        backgroundObject.transform.SetAsFirstSibling();

        RectTransform backgroundRect = backgroundObject.GetComponent<RectTransform>();
        backgroundRect.anchorMin = new Vector2(0f, 0.5f);
        backgroundRect.anchorMax = new Vector2(1f, 0.5f);
        backgroundRect.pivot = new Vector2(0.5f, 0.5f);
        backgroundRect.anchoredPosition = Vector2.zero;
        backgroundRect.sizeDelta = new Vector2(-BackgroundHorizontalInset * 2f, BackgroundHeight);

        Image background = backgroundObject.GetComponent<Image>();
        background.color = new Color32(15, 20, 28, 110);
        background.raycastTarget = false;

        Image oldBackground = plateObject.GetComponent<Image>();
        if (oldBackground != null)
        {
            oldBackground.enabled = false;
            Destroy(oldBackground);
        }

        Transform labelTransform = plateObject.transform.Find("NicknameLabel");
        GameObject labelObject = labelTransform != null
            ? labelTransform.gameObject
            : new GameObject(
                "NicknameLabel",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(TextMeshProUGUI));
        labelObject.transform.SetParent(plateObject.transform, false);

        _label = labelObject.GetComponent<TextMeshProUGUI>();
        RectTransform labelRect = _label.rectTransform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = new Vector2(HorizontalPadding * 0.5f, 0f);
        labelRect.offsetMax = new Vector2(-HorizontalPadding * 0.5f, -3f);
        _label.alignment = TextAlignmentOptions.Center;
        _label.fontSize = 18f;
        _label.fontStyle = FontStyles.Bold;
        _label.color = Color.white;
        _label.outlineColor = new Color32(8, 10, 14, 230);
        _label.outlineWidth = 0.18f;
        _label.textWrappingMode = TextWrappingModes.NoWrap;
        _label.richText = false;
        _label.overflowMode = TextOverflowModes.Ellipsis;
        _label.raycastTarget = false;
        UIFonts.TryApplyDefault(_label);
    }

    private void ResizePlateToText()
    {
        Vector2 preferred = _label.GetPreferredValues(_label.text);
        float width = Mathf.Clamp(
            preferred.x + HorizontalPadding,
            MinimumPlateWidth,
            MaximumPlateWidth);
        _plate.sizeDelta = new Vector2(width, PlateHeight);
    }

    private void LateUpdate()
    {
        if (_label == null || _anchor == null) return;

        if (_camera == null || !_camera.isActiveAndEnabled)
            _camera = Camera.main;

        _plate.position = _anchor.position +
            (_usesPlaceholder ? Vector3.zero : Vector3.up * PlateCenterAboveHead);
        if (_camera != null)
        {
            _canvas.worldCamera = _camera;
            _plate.rotation = _camera.transform.rotation;
        }
    }
}
