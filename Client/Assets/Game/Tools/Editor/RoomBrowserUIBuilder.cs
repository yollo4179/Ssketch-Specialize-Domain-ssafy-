#if UNITY_EDITOR
using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 방 만들기·방 목록·비밀번호 모달의 낮 테마 구성을 프리팹에 적용합니다.
/// 명세는 `Client/Docs/UI/ROOM_BROWSER_UI.md`입니다.
/// </summary>
/// <remarks>
/// 프리팹 YAML을 손으로 고치지 않기 위한 스크립트입니다(`MainPageUIBuilder`와 같은 방식).
/// 프리팹 자체는 <b>새로 만들지 않고 기존 것을 고칩니다</b> — GUID가 바뀌면
/// <c>UI_StartBG._roomFlow</c>와 <c>UI_RoomJoin._roomRowPrefab</c> 참조가 끊깁니다.
///
/// 자식 GameObject 이름은 각 화면의 바인딩 enum과 <b>대소문자까지 정확히</b> 같아야
/// 합니다. 이름을 바꾸면 enum도 함께 고쳐야 합니다(`UI_DEVELOPMENT_RULES.md` §5).
/// </remarks>
public static class RoomBrowserUIBuilder
{
    private const string TextureFolder = "Assets/Game/UI/RoomBrowser/Textures/";
    private const string FlowPrefabPath = "Assets/Game/UI/Prefabs/UI_StartRoomFlow.prefab";
    private const string RowPrefabPath = "Assets/Game/UI/Prefabs/UI_StartRoomRow.prefab";
    private const string FontPath =
        "Assets/Game/Shared/Fonts/Resources/Fonts/StartFont SDF.asset";

    /*---------- 스프라이트 ----------*/
    private const string WindowFramePath = TextureFolder + "window_frame_9slice.png";
    private const string WindowCreatePath = TextureFolder + "window_create_room_blank.png";
    private const string WindowPasswordPath = TextureFolder + "window_password_modal_blank.png";
    private const string ButtonBlankPath = TextureFolder + "button_wood_blank.png";
    private const string ButtonHoverPath = TextureFolder + "button_wood_hover.png";
    private const string ButtonPressedPath = TextureFolder + "button_wood_pressed.png";
    private const string InputPaperPath = TextureFolder + "input_paper_blank.png";
    private const string SelectorPath = TextureFolder + "selector_paper_arrows_blank.png";
    private const string RowPaperPath = TextureFolder + "room_row_paper_blank.png";
    private const string StatusChipPath = TextureFolder + "status_chip_tintable.png";
    private const string ScrollbarPath = TextureFolder + "scrollbar_vertical.png";
    private const string IconLockPath = TextureFolder + "icon_lock.png";
    private const string IconSearchPath = TextureFolder + "icon_search.png";
    private const string IconRefreshPath = TextureFolder + "icon_refresh.png";
    private const string IconBackPath = TextureFolder + "icon_back.png";
    private const string IconPlayPath = TextureFolder + "icon_play.png";

    /*---------- 색 (디자인 킷 §1) ----------*/
    private static readonly Color Ink = Hex("3A2A1A");
    private static readonly Color Crayon = Hex("C8452F");

    /// <summary>목록 열 폭 비율입니다. 헤더와 행이 같은 값을 씁니다.</summary>
    private static readonly float[] ColumnWidths = { 0.07f, 0.43f, 0.13f, 0.13f, 0.24f };

    [MenuItem("Tools/SSketch/Room Browser UI 재생성")]
    public static void Build()
    {
        ConfigureTextures();

        // 재임포트가 끝난 뒤에 스프라이트를 읽어야 합니다. 그 전에는 LoadSprite 가 null 입니다.
        AssetDatabase.Refresh();

        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath)
            ?? throw new InvalidOperationException($"폰트를 찾지 못했습니다: {FontPath}");

        BuildRowPrefab(font);
        BuildFlowPrefab(font);

        AssetDatabase.SaveAssets();
        Debug.Log("[RoomBrowserUIBuilder] 방 UI 프리팹을 갱신했습니다.");
    }

    /*==================== 텍스처 임포트 ====================*/

    /// <summary>
    /// 아트 README의 공통 설정을 적용합니다. 9-slice 대상은 테두리를 남기도록
    /// border를 함께 지정합니다 — 지정하지 않으면 Sliced로 깔아도 늘어납니다.
    /// </summary>
    private static void ConfigureTextures()
    {
        // 창과 판은 모서리 장식이 크므로 넉넉히 남깁니다.
        ConfigureSprite(WindowFramePath, new Vector4(96, 96, 96, 96));
        ConfigureSprite(WindowCreatePath, new Vector4(64, 64, 64, 64));
        ConfigureSprite(WindowPasswordPath, new Vector4(64, 64, 64, 64));

        ConfigureSprite(ButtonBlankPath, new Vector4(32, 24, 32, 24));
        ConfigureSprite(ButtonHoverPath, new Vector4(32, 24, 32, 24));
        ConfigureSprite(ButtonPressedPath, new Vector4(32, 24, 32, 24));
        ConfigureSprite(InputPaperPath, new Vector4(24, 20, 24, 20));
        ConfigureSprite(SelectorPath, new Vector4(48, 20, 48, 20));
        ConfigureSprite(RowPaperPath, new Vector4(24, 16, 24, 16));
        ConfigureSprite(StatusChipPath, new Vector4(20, 16, 20, 16));
        ConfigureSprite(ScrollbarPath, new Vector4(8, 16, 8, 16));

        // 아이콘은 Simple + Preserve Aspect로 쓰므로 border가 없습니다.
        ConfigureSprite(IconLockPath, Vector4.zero);
        ConfigureSprite(IconSearchPath, Vector4.zero);
        ConfigureSprite(IconRefreshPath, Vector4.zero);
        ConfigureSprite(IconBackPath, Vector4.zero);
        ConfigureSprite(IconPlayPath, Vector4.zero);
    }

    private static void ConfigureSprite(string path, Vector4 border)
    {
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter
            ?? throw new InvalidOperationException($"UI 이미지를 찾지 못했습니다: {path}");

        // 주의: ReadTextureSettings 는 "지금 값"의 스냅샷을 뜹니다. importer 프로퍼티를 먼저
        // 바꾸고 나중에 SetTextureSettings 를 부르면 그 스냅샷이 방금 바꾼 값을 덮어씁니다.
        // 그래서 스냅샷 쪽을 고쳐서 되돌려 주고, 스냅샷에 없는 것만 importer 에 직접 씁니다.
        TextureImporterSettings settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);

        bool changed =
            settings.textureType != TextureImporterType.Sprite ||
            settings.spriteMode != (int)SpriteImportMode.Single ||
            settings.spriteMeshType != SpriteMeshType.FullRect ||
            settings.alphaIsTransparency == false ||
            settings.mipmapEnabled ||
            importer.filterMode != FilterMode.Bilinear ||
            importer.textureCompression != TextureImporterCompression.CompressedHQ ||
            importer.spriteBorder != border;

        settings.textureType = TextureImporterType.Sprite;
        settings.spriteMode = (int)SpriteImportMode.Single;
        settings.spriteMeshType = SpriteMeshType.FullRect;
        settings.alphaIsTransparency = true;
        settings.mipmapEnabled = false;
        // Sprite 타입은 ToNearest 를 받지 않습니다. 스냅샷에 남아 있으면 임포트할 때마다
        // "npotScale 을 None 으로 되돌렸다"는 경고가 텍스처 수만큼 찍힙니다.
        settings.npotScale = TextureImporterNPOTScale.None;
        importer.SetTextureSettings(settings);

        importer.spriteBorder = border;
        importer.filterMode = FilterMode.Bilinear;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
        importer.maxTextureSize = 2048;

        if (changed)
            importer.SaveAndReimport();
    }

    /*==================== 방 목록 행 ====================*/

    private static void BuildRowPrefab(TMP_FontAsset font)
    {
        GameObject prefab = PrefabUtility.LoadPrefabContents(RowPrefabPath);
        try
        {
            Transform root = prefab.transform;
            UI_StartRoomRow row = prefab.GetComponent<UI_StartRoomRow>()
                ?? prefab.AddComponent<UI_StartRoomRow>();

            Image background = GetOrCreateImage(root, "RowBackground", root);
            background.sprite = LoadSprite(RowPaperPath);
            background.type = Image.Type.Sliced;
            StretchFull(background.rectTransform);

            Button rowButton = prefab.GetComponent<Button>() ?? prefab.AddComponent<Button>();
            rowButton.targetGraphic = background;
            ApplyWoodTransition(rowButton, background, RowPaperPath, RowPaperPath, RowPaperPath);

            Image lockIcon = GetOrCreateImage(root, "LockIcon", root);
            lockIcon.sprite = LoadSprite(IconLockPath);
            lockIcon.type = Image.Type.Simple;
            lockIcon.preserveAspect = true;
            PlaceColumn(lockIcon.rectTransform, 0);

            TextMeshProUGUI title = GetOrCreateText(root, "TitleLabel", font);
            PlaceColumn(title.rectTransform, 1);
            title.alignment = TextAlignmentOptions.Left;
            title.color = Ink;

            TextMeshProUGUI round = GetOrCreateText(root, "RoundLabel", font);
            PlaceColumn(round.rectTransform, 2);
            round.alignment = TextAlignmentOptions.Center;
            round.color = Ink;

            TextMeshProUGUI players = GetOrCreateText(root, "PlayersLabel", font);
            PlaceColumn(players.rectTransform, 3);
            players.alignment = TextAlignmentOptions.Center;
            players.color = Ink;

            Image chip = GetOrCreateImage(root, "StateChip", root);
            chip.sprite = LoadSprite(StatusChipPath);
            chip.type = Image.Type.Sliced;
            PlaceColumn(chip.rectTransform, 4);

            TextMeshProUGUI state = GetOrCreateText(chip.transform, "StateLabel", font);
            StretchFull(state.rectTransform);
            state.alignment = TextAlignmentOptions.Center;

            AssignSerialized(row,
                ("_rowButton", rowButton),
                ("_lockIcon", lockIcon),
                ("_titleLabel", title),
                ("_roundLabel", round),
                ("_playersLabel", players),
                ("_stateChipImage", chip),
                ("_stateLabel", state));

            PrefabUtility.SaveAsPrefabAsset(prefab, RowPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefab);
        }
    }

    /// <summary>열 하나를 <see cref="ColumnWidths"/> 비율대로 가로 배치합니다.</summary>
    private static void PlaceColumn(RectTransform rect, int columnIndex)
    {
        float start = 0f;
        for (int i = 0; i < columnIndex; i++)
            start += ColumnWidths[i];

        rect.anchorMin = new Vector2(start, 0f);
        rect.anchorMax = new Vector2(start + ColumnWidths[columnIndex], 1f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = new Vector2(8f, 6f);
        rect.offsetMax = new Vector2(-8f, -6f);
    }

    /*==================== 방 만들기 / 목록 / 모달 ====================*/

    private static void BuildFlowPrefab(TMP_FontAsset font)
    {
        GameObject prefab = PrefabUtility.LoadPrefabContents(FlowPrefabPath);
        try
        {
            Transform root = prefab.transform;

            BuildCreateRoom(FindRequired(root, "UI_CreateRoom"), font);
            BuildRoomJoin(FindRequired(root, "UI_RoomJoin"), font);
            BuildPasswordModal(FindRequired(root, "UI_RoomPasswordModal"), font);

            PrefabUtility.SaveAsPrefabAsset(prefab, FlowPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefab);
        }
    }

    private static void BuildCreateRoom(Transform root, TMP_FontAsset font)
    {
        Image window = GetOrCreateImage(root, "CreateWindow", root);
        window.sprite = LoadSprite(WindowCreatePath);
        window.type = Image.Type.Sliced;
        StretchFull(window.rectTransform);

        Transform panel = window.transform;

        GetOrCreateText(panel, "CreateHeaderLabel", font).color = Ink;
        GetOrCreateText(panel, "CreateTitleLabel", font).color = Crayon;
        GetOrCreateText(panel, "RoomNameFieldLabel", font).color = Ink;
        GetOrCreateText(panel, "RoundFieldLabel", font).color = Ink;
        GetOrCreateText(panel, "VisibilityFieldLabel", font).color = Ink;
        GetOrCreateText(panel, "PasswordFieldLabel", font).color = Ink;
        GetOrCreateText(panel, "CreateStatusLabel", font).color = Crayon;

        CreateInput(panel, "RoomTitleInput", font, out Image titleBackground);
        CreateErrorBorder(titleBackground.transform, "RoomTitleErrorBorder");

        CreateInput(panel, "CreateNicknameInput", font, out _);

        CreateSelector(panel, "RoundSelector", font);
        CreateSelector(panel, "VisibilitySelector", font);

        CreateInput(panel, "CreatePasswordInput", font, out Image passwordBackground);
        passwordBackground.gameObject.name = "PasswordFieldBackground";
        CreateErrorBorder(passwordBackground.transform, "PasswordErrorBorder");

        Image lockIcon = GetOrCreateImage(passwordBackground.transform, "PasswordLockIcon",
            passwordBackground.transform);
        lockIcon.sprite = LoadSprite(IconLockPath);
        lockIcon.preserveAspect = true;

        Button submit = CreateWoodButton(panel, "CreateSubmitButton", "CreateSubmitLabel", font);
        Image playIcon = GetOrCreateImage(submit.transform, "SubmitIcon", submit.transform);
        playIcon.sprite = LoadSprite(IconPlayPath);
        playIcon.preserveAspect = true;

        CreateWoodButton(panel, "CreateBackButton", "CreateBackLabel", font);
    }

    private static void BuildRoomJoin(Transform root, TMP_FontAsset font)
    {
        Image window = GetOrCreateImage(root, "RoomListWindow", root);
        window.sprite = LoadSprite(WindowFramePath);
        window.type = Image.Type.Sliced;
        StretchFull(window.rectTransform);

        Transform panel = window.transform;

        GetOrCreateText(panel, "RoomListHeaderLabel", font).color = Ink;
        GetOrCreateText(panel, "RoomListTitleLabel", font).color = Crayon;
        GetOrCreateText(panel, "RoomCodeFieldLabel", font).color = Ink;
        GetOrCreateText(panel, "RoomCountLabel", font).color = Ink;

        CreateIconButton(panel, "RefreshButton", IconRefreshPath);
        CreateIconButton(panel, "SearchButton", IconSearchPath);

        Button back = CreateWoodButton(panel, "BackButton", "BackLabel", font);
        Image backIcon = GetOrCreateImage(back.transform, "BackIcon", back.transform);
        backIcon.sprite = LoadSprite(IconBackPath);
        backIcon.preserveAspect = true;

        CreateInput(panel, "RoomCodeInput", font, out _);

        // 헤더 행. 행과 같은 열 비율을 써야 눈으로 줄이 맞습니다.
        Transform header = GetOrCreateImage(panel, "ColumnHeader", panel).transform;
        string[] headerNames =
        {
            null, "ColumnTitleLabel", "ColumnRoundLabel",
            "ColumnPlayersLabel", "ColumnStateLabel"
        };
        for (int i = 1; i < headerNames.Length; i++)
        {
            TextMeshProUGUI label = GetOrCreateText(header, headerNames[i], font);
            PlaceColumn(label.rectTransform, i);
            label.alignment = i == 1 ? TextAlignmentOptions.Left : TextAlignmentOptions.Center;
            label.color = Ink;
        }

        ScrollRect scroll = GetOrCreateScrollRect(panel, "RoomScrollView");
        RectTransform content = GetOrCreateRect(scroll.transform, "RoomContent");
        scroll.content = content;
        scroll.viewport = scroll.GetComponent<RectTransform>();

        VerticalLayoutGroup layout = content.GetComponent<VerticalLayoutGroup>()
            ?? content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 8f;
        layout.childForceExpandHeight = false;
        layout.childControlHeight = false;

        ContentSizeFitter fitter = content.GetComponent<ContentSizeFitter>()
            ?? content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
    }

    private static void BuildPasswordModal(Transform root, TMP_FontAsset font)
    {
        Image window = GetOrCreateImage(root, "PasswordWindow", root);
        window.sprite = LoadSprite(WindowPasswordPath);
        window.type = Image.Type.Sliced;
        StretchFull(window.rectTransform);

        Transform panel = window.transform;

        Image lockIcon = GetOrCreateImage(panel, "PasswordLockHeaderIcon", panel);
        lockIcon.sprite = LoadSprite(IconLockPath);
        lockIcon.preserveAspect = true;

        GetOrCreateText(panel, "PasswordRoomLabel", font).color = Ink;
        GetOrCreateText(panel, "PasswordGuideLabel", font).color = Ink;

        CreateInput(panel, "PasswordInput", font, out _);
        CreateWoodButton(panel, "PasswordCancelButton", "PasswordCancelLabel", font);
        CreateWoodButton(panel, "PasswordSubmitButton", "PasswordSubmitLabel", font);
    }

    /*==================== 부품 ====================*/

    private static void CreateInput(
        Transform parent, string name, TMP_FontAsset font, out Image background)
    {
        background = GetOrCreateImage(parent, name, parent);
        background.sprite = LoadSprite(InputPaperPath);
        background.type = Image.Type.Sliced;

        TMP_InputField input = background.GetComponent<TMP_InputField>()
            ?? background.gameObject.AddComponent<TMP_InputField>();

        RectTransform area = GetOrCreateRect(background.transform, "TextArea");
        StretchFull(area);
        area.offsetMin = new Vector2(16f, 8f);
        area.offsetMax = new Vector2(-16f, -8f);

        RectMask2D mask = area.GetComponent<RectMask2D>() ?? area.gameObject.AddComponent<RectMask2D>();
        mask.enabled = true;

        TextMeshProUGUI placeholder = GetOrCreateText(area, "Placeholder", font);
        placeholder.color = new Color(Ink.r, Ink.g, Ink.b, 0.45f);
        TextMeshProUGUI text = GetOrCreateText(area, "Text", font);
        text.color = Ink;

        input.textViewport = area;
        input.textComponent = text;
        input.placeholder = placeholder;
        input.targetGraphic = background;
    }

    private static void CreateErrorBorder(Transform parent, string name)
    {
        Image border = GetOrCreateImage(parent, name, parent);
        border.sprite = LoadSprite(InputPaperPath);
        border.type = Image.Type.Sliced;
        border.color = Crayon;
        StretchFull(border.rectTransform);
        // 평소에는 꺼 둡니다. 검증에 걸릴 때만 화면이 켭니다.
        border.gameObject.SetActive(false);
    }

    private static void CreateSelector(Transform parent, string name, TMP_FontAsset font)
    {
        Image background = GetOrCreateImage(parent, name, parent);
        background.sprite = LoadSprite(SelectorPath);
        background.type = Image.Type.Sliced;

        UIOptionSelector selector = background.GetComponent<UIOptionSelector>()
            ?? background.gameObject.AddComponent<UIOptionSelector>();

        Button previous = GetOrCreateButton(background.transform, "PreviousButton");
        Button next = GetOrCreateButton(background.transform, "NextButton");
        AnchorSide(previous.GetComponent<RectTransform>(), true);
        AnchorSide(next.GetComponent<RectTransform>(), false);

        TextMeshProUGUI value = GetOrCreateText(background.transform, "ValueLabel", font);
        StretchFull(value.rectTransform);
        value.alignment = TextAlignmentOptions.Center;
        value.color = Ink;

        AssignSerialized(selector,
            ("_previousButton", previous),
            ("_nextButton", next),
            ("_valueLabel", value));
    }

    private static Button CreateWoodButton(
        Transform parent, string buttonName, string labelName, TMP_FontAsset font)
    {
        Button button = GetOrCreateButton(parent, buttonName);
        Image background = button.GetComponent<Image>();
        background.sprite = LoadSprite(ButtonBlankPath);
        background.type = Image.Type.Sliced;
        ApplyWoodTransition(button, background, ButtonBlankPath, ButtonHoverPath, ButtonPressedPath);

        RectTransform rect = button.GetComponent<RectTransform>();
        if (rect.sizeDelta.x < 160f || rect.sizeDelta.y < 56f)
            rect.sizeDelta = new Vector2(Mathf.Max(rect.sizeDelta.x, 160f), 56f);

        TextMeshProUGUI label = GetOrCreateText(button.transform, labelName, font);
        StretchFull(label.rectTransform);
        label.alignment = TextAlignmentOptions.Center;
        label.color = Ink;
        return button;
    }

    private static void CreateIconButton(Transform parent, string name, string iconPath)
    {
        Button button = GetOrCreateButton(parent, name);
        Image background = button.GetComponent<Image>();
        background.sprite = LoadSprite(iconPath);
        background.type = Image.Type.Simple;
        background.preserveAspect = true;
        button.targetGraphic = background;
    }

    /// <summary>
    /// 목재 버튼의 상태를 스프라이트 교체로 표현합니다. 비활성 스프라이트는 원본이 없어
    /// 색을 낮춰 대신합니다(아트 README 권장값 RGB 75% / Alpha 60%).
    /// </summary>
    private static void ApplyWoodTransition(
        Button button, Image target, string normalPath, string hoverPath, string pressedPath)
    {
        button.targetGraphic = target;
        button.transition = Selectable.Transition.SpriteSwap;

        SpriteState state = new SpriteState
        {
            highlightedSprite = LoadSprite(hoverPath),
            pressedSprite = LoadSprite(pressedPath),
            selectedSprite = LoadSprite(normalPath),
            disabledSprite = LoadSprite(normalPath)
        };
        button.spriteState = state;

        ColorBlock colors = button.colors;
        colors.disabledColor = new Color(0.75f, 0.75f, 0.75f, 0.6f);
        colors.fadeDuration = 0.08f;
        button.colors = colors;
    }

    /*==================== 헬퍼 ====================*/

    private static Sprite LoadSprite(string path) =>
        AssetDatabase.LoadAssetAtPath<Sprite>(path)
            ?? throw new InvalidOperationException($"Sprite 임포트에 실패했습니다: {path}");

    private static Image GetOrCreateImage(Transform searchRoot, string name, Transform parent)
    {
        Transform existing = FindOptional(searchRoot, name);
        GameObject target = existing != null
            ? existing.gameObject
            : new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        if (existing == null)
            target.transform.SetParent(parent, false);
        return target.GetComponent<Image>() ?? target.AddComponent<Image>();
    }

    private static Button GetOrCreateButton(Transform parent, string name)
    {
        Transform existing = FindOptional(parent, name);
        GameObject target = existing != null
            ? existing.gameObject
            : new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer),
                typeof(Image), typeof(Button));
        if (existing == null)
            target.transform.SetParent(parent, false);
        return target.GetComponent<Button>() ?? target.AddComponent<Button>();
    }

    private static TextMeshProUGUI GetOrCreateText(
        Transform parent, string name, TMP_FontAsset font)
    {
        Transform existing = FindOptional(parent, name);
        GameObject target = existing != null
            ? existing.gameObject
            : new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer),
                typeof(TextMeshProUGUI));
        if (existing == null)
            target.transform.SetParent(parent, false);

        TextMeshProUGUI text = target.GetComponent<TextMeshProUGUI>()
            ?? target.AddComponent<TextMeshProUGUI>();
        text.font = font;
        return text;
    }

    private static RectTransform GetOrCreateRect(Transform parent, string name)
    {
        Transform existing = FindOptional(parent, name);
        GameObject target = existing != null
            ? existing.gameObject
            : new GameObject(name, typeof(RectTransform));
        if (existing == null)
            target.transform.SetParent(parent, false);
        return (RectTransform)target.transform;
    }

    private static ScrollRect GetOrCreateScrollRect(Transform parent, string name)
    {
        RectTransform rect = GetOrCreateRect(parent, name);
        return rect.GetComponent<ScrollRect>() ?? rect.gameObject.AddComponent<ScrollRect>();
    }

    private static Transform FindOptional(Transform root, string name) =>
        root.GetComponentsInChildren<Transform>(true)
            .FirstOrDefault(child => child.name == name);

    private static Transform FindRequired(Transform root, string name) =>
        FindOptional(root, name)
            ?? throw new InvalidOperationException($"UI 자식을 찾지 못했습니다: {name}");

    private static void StretchFull(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void AnchorSide(RectTransform rect, bool left)
    {
        rect.anchorMin = new Vector2(left ? 0f : 1f, 0.5f);
        rect.anchorMax = new Vector2(left ? 0f : 1f, 0.5f);
        rect.pivot = new Vector2(left ? 0f : 1f, 0.5f);
        rect.sizeDelta = new Vector2(48f, 48f);
        rect.anchoredPosition = new Vector2(left ? 8f : -8f, 0f);
    }

    /// <summary>
    /// [SerializeField] 참조를 코드로 연결합니다. 이름이 틀리면 조용히 null로 남는 대신
    /// 예외를 던져 빌드 단계에서 잡히게 합니다.
    /// </summary>
    private static void AssignSerialized(
        UnityEngine.Object target, params (string Field, UnityEngine.Object Value)[] entries)
    {
        SerializedObject serialized = new SerializedObject(target);
        foreach ((string field, UnityEngine.Object value) in entries)
        {
            SerializedProperty property = serialized.FindProperty(field)
                ?? throw new InvalidOperationException(
                    $"{target.GetType().Name}에 직렬화 필드 {field}가 없습니다.");
            property.objectReferenceValue = value;
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Color Hex(string value)
    {
        if (!ColorUtility.TryParseHtmlString("#" + value, out Color color))
            throw new InvalidOperationException($"색 값을 해석하지 못했습니다: {value}");
        return color;
    }
}
#endif
