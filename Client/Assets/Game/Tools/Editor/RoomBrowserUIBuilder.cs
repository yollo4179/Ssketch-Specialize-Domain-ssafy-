#if UNITY_EDITOR
using System.Collections.Generic;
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
/// 자식 GameObject 이름은 각 화면의 바인딩 enum과 <b>대소문자까지</b> 같아야 합니다
/// (`UI_DEVELOPMENT_RULES.md` §5).
///
/// 새 구성은 전부 창(<c>CreateWindow</c>/<c>RoomListWindow</c>/<c>PasswordWindow</c>) 아래에
/// 둡니다. 화면 루트에 남아 있던 옛 자식은 <see cref="ClearLegacyChildren"/>가 지웁니다 —
/// 이름이 겹치면 <c>Bind</c>가 재귀 탐색에서 <b>먼저 만난 옛 오브젝트</b>를 잡아 버립니다.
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
    private const string IconLockPath = TextureFolder + "icon_lock.png";
    private const string IconSearchPath = TextureFolder + "icon_search.png";
    private const string IconRefreshPath = TextureFolder + "icon_refresh.png";
    private const string IconBackPath = TextureFolder + "icon_back.png";
    private const string IconPlayPath = TextureFolder + "icon_play.png";
    private const string ScrollbarPath = TextureFolder + "scrollbar_vertical.png";

    /*---------- 색 (디자인 킷 §1) ----------*/
    private static readonly Color Ink = Hex("3A2A1A");
    private static readonly Color Crayon = Hex("C8452F");
    private static readonly Color ModalDim = new Color(74f / 255f, 70f / 255f, 64f / 255f, 0.60f);

    /*---------- 글자 크기 (1920×1080 기준) ----------*/
    private const float HeaderFontSize = 30f;
    private const float TitleFontSize = 58f;
    private const float FieldFontSize = 32f;
    private const float ValueFontSize = 32f;
    private const float StatusFontSize = 26f;
    private const float ButtonFontSize = 36f;
    private const float RowFontSize = 30f;

    /// <summary>목록 열 폭 비율입니다. 헤더와 행이 같은 값을 씁니다.</summary>
    private static readonly float[] ColumnWidths = { 0.07f, 0.43f, 0.13f, 0.13f, 0.24f };

    /// <summary>방 목록 행 하나의 높이입니다.</summary>
    private const float RowHeight = 116f;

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
        ConfigureSprite(WindowFramePath, new Vector4(96, 96, 96, 96));
        ConfigureSprite(WindowCreatePath, new Vector4(64, 64, 64, 64));
        ConfigureSprite(WindowPasswordPath, new Vector4(64, 64, 64, 64));

        // 이 스프라이트들은 세로 절반이 투명 여백이라, 테두리를 크게 잡으면 여백만
        // 고정되고 그림이 사라집니다. 작게 잡아 가운데가 늘어나게 둡니다.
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

            RectTransform rootRect = (RectTransform)root;
            rootRect.anchorMin = new Vector2(0f, 1f);
            rootRect.anchorMax = new Vector2(1f, 1f);
            rootRect.pivot = new Vector2(0.5f, 1f);
            rootRect.sizeDelta = new Vector2(0f, RowHeight);

            LayoutElement layout = prefab.GetComponent<LayoutElement>()
                ?? prefab.AddComponent<LayoutElement>();
            layout.preferredHeight = RowHeight;
            layout.minHeight = RowHeight;
            layout.flexibleHeight = 0f;

            // 행 루트에 옛 배경 이미지가 있으면 종이 뒤로 어두운 띠가 비칩니다.
            // 클릭 판정은 자식 배경이 받으므로 꺼도 됩니다.
            HideRootBackground(root);

            Image background = GetOrCreateImage(root, "RowBackground", root);
            background.sprite = LoadSprite(RowPaperPath);
            background.type = Image.Type.Sliced;
            StretchFull(background.rectTransform);
            background.transform.SetAsFirstSibling();

            Button rowButton = prefab.GetComponent<Button>() ?? prefab.AddComponent<Button>();
            ApplyWoodTransition(rowButton, background, RowPaperPath, RowPaperPath, RowPaperPath);

            Image lockIcon = GetOrCreateImage(root, "LockIcon", root);
            lockIcon.sprite = LoadSprite(IconLockPath);
            lockIcon.type = Image.Type.Simple;
            lockIcon.preserveAspect = true;
            PlaceColumn(lockIcon.rectTransform, 0);

            TextMeshProUGUI title = GetOrCreateText(root, "TitleLabel", font);
            PlaceColumn(title.rectTransform, 1);
            ConfigureLabel(title, RowFontSize, TextAlignmentOptions.Left, Ink, true);

            TextMeshProUGUI round = GetOrCreateText(root, "RoundLabel", font);
            PlaceColumn(round.rectTransform, 2);
            ConfigureLabel(round, RowFontSize, TextAlignmentOptions.Center, Ink);

            TextMeshProUGUI players = GetOrCreateText(root, "PlayersLabel", font);
            PlaceColumn(players.rectTransform, 3);
            ConfigureLabel(players, RowFontSize, TextAlignmentOptions.Center, Ink);

            Image chip = GetOrCreateImage(root, "StateChip", root);
            chip.sprite = LoadSprite(StatusChipPath);
            chip.type = Image.Type.Sliced;
            PlaceColumn(chip.rectTransform, 4);
            chip.rectTransform.offsetMin = new Vector2(12f, 14f);
            chip.rectTransform.offsetMax = new Vector2(-12f, -14f);

            TextMeshProUGUI state = GetOrCreateText(chip.transform, "StateLabel", font);
            StretchFull(state.rectTransform);
            ConfigureLabel(state, RowFontSize - 2f, TextAlignmentOptions.Center, Ink);

            // 행 프리팹에도 옛 자식이 남습니다 - 지우지 않으면 회색 패널과 옛 라벨이
            // 새 열 위에 겹쳐 보입니다.
            ClearLegacyChildren(root, "RowBackground", "LockIcon", "TitleLabel",
                "RoundLabel", "PlayersLabel", "StateChip");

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
        rect.offsetMin = new Vector2(10f, 8f);
        rect.offsetMax = new Vector2(-10f, -8f);
    }

    /*==================== 세 화면 ====================*/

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
        // 방 만들기는 모달이 아니라 오른쪽에 겹치는 패널입니다. 화면 전체를 덮는 배경을
        // 두면 뒤쪽 간판이 가려집니다(디자인 킷 §5).
        StretchFull((RectTransform)root);
        HideRootBackground(root);

        Image window = GetOrCreateImage(root, "CreateWindow", root);
        window.sprite = LoadSprite(WindowCreatePath);
        window.type = Image.Type.Sliced;
        SetAnchors(window.rectTransform, 0.49f, 0.13f, 0.99f, 0.88f);

        ClearLegacyChildren(root, "CreateWindow");

        Transform panel = window.transform;
        RectTransform content = GetOrCreateRect(panel, "Content");
        SetAnchors(content, 0.17f, 0.17f, 0.90f, 0.88f);
        ClearLegacyChildren(panel, "Content");

        TextMeshProUGUI header = GetOrCreateText(content, "CreateHeaderLabel", font);
        SetAnchors(header.rectTransform, 0f, 0.92f, 1f, 1f);
        ConfigureLabel(header, HeaderFontSize, TextAlignmentOptions.Left, Ink);

        TextMeshProUGUI title = GetOrCreateText(content, "CreateTitleLabel", font);
        SetAnchors(title.rectTransform, 0f, 0.79f, 1f, 0.92f);
        ConfigureLabel(title, TitleFontSize, TextAlignmentOptions.Left, Ink);

        // 라벨 + 컨트롤 네 줄. 위에서부터 같은 간격으로 내려갑니다.
        float[] rowTops = { 0.72f, 0.58f, 0.44f, 0.30f };
        const float rowHeight = 0.14f;

        BuildFieldRow(content, "RoomNameFieldLabel", font, rowTops[0], rowHeight, out RectTransform nameSlot);
        TMP_InputField roomTitleInput = CreateInput(nameSlot, "RoomTitleInput", font, out Image titleBackground);
        StretchFull(titleBackground.rectTransform);
        CreateErrorBorder(titleBackground.transform, "RoomTitleErrorBorder");

        BuildFieldRow(content, "RoundFieldLabel", font, rowTops[1], rowHeight, out RectTransform roundSlot);
        CreateSelector(roundSlot, "RoundSelector", font);

        BuildFieldRow(content, "VisibilityFieldLabel", font, rowTops[2], rowHeight, out RectTransform visibilitySlot);
        CreateSelector(visibilitySlot, "VisibilitySelector", font);

        BuildFieldRow(content, "PasswordFieldLabel", font, rowTops[3], rowHeight, out RectTransform passwordSlot);
        // 입력 컴포넌트와 배경 이미지가 같은 오브젝트라 이름도 하나입니다(UI_CreateRoom.Images 주석).
        CreateInput(passwordSlot, "CreatePasswordInput", font, out Image passwordBackground);
        StretchFull(passwordBackground.rectTransform);
        CreateErrorBorder(passwordBackground.transform, "PasswordErrorBorder");

        Image lockIcon = GetOrCreateImage(passwordBackground.transform, "PasswordLockIcon",
            passwordBackground.transform);
        lockIcon.sprite = LoadSprite(IconLockPath);
        lockIcon.type = Image.Type.Simple;
        lockIcon.preserveAspect = true;
        SetAnchors(lockIcon.rectTransform, 0.03f, 0.2f, 0.12f, 0.8f);

        // 닉네임은 프로필에서 옵니다. 바인딩 계약만 남기고 화면에서는 감춥니다.
        CreateInput(content, "CreateNicknameInput", font, out Image nicknameBackground);
        SetAnchors(nicknameBackground.rectTransform, 0f, 0f, 0.01f, 0.01f);
        nicknameBackground.gameObject.SetActive(false);

        TextMeshProUGUI status = GetOrCreateText(content, "CreateStatusLabel", font);
        SetAnchors(status.rectTransform, 0f, 0.13f, 1f, 0.20f);
        ConfigureLabel(status, StatusFontSize, TextAlignmentOptions.Left, Crayon);

        Button submit = CreateWoodButton(content, "CreateSubmitButton", "CreateSubmitLabel", font);
        SetAnchors((RectTransform)submit.transform, 0.40f, 0f, 1f, 0.12f);
        Image playIcon = GetOrCreateImage(submit.transform, "SubmitIcon", submit.transform);
        playIcon.sprite = LoadSprite(IconPlayPath);
        playIcon.type = Image.Type.Simple;
        playIcon.preserveAspect = true;
        SetAnchors(playIcon.rectTransform, 0.06f, 0.25f, 0.18f, 0.75f);

        // 시안에는 없지만 창을 닫을 길이 필요합니다. 패널이 열려 있는 동안 좌측 간판은
        // 잠기므로(MainMenuEntryPoint), 이 버튼이 유일한 출구입니다.
        Button back = CreateWoodButton(content, "CreateBackButton", "CreateBackLabel", font);
        SetAnchors((RectTransform)back.transform, 0f, 0f, 0.26f, 0.12f);
        GetOrCreateText(back.transform, "CreateBackLabel", font).text = "뒤로";
    }

    private static void BuildRoomJoin(Transform root, TMP_FontAsset font)
    {
        StretchFull((RectTransform)root);
        HideRootBackground(root);

        Image window = GetOrCreateImage(root, "RoomListWindow", root);
        window.sprite = LoadSprite(WindowFramePath);
        window.type = Image.Type.Sliced;
        SetAnchors(window.rectTransform, 0.05f, 0.09f, 0.95f, 0.93f);

        ClearLegacyChildren(root, "RoomListWindow");

        Transform panel = window.transform;
        RectTransform content = GetOrCreateRect(panel, "Content");
        SetAnchors(content, 0.09f, 0.12f, 0.91f, 0.88f);
        ClearLegacyChildren(panel, "Content");

        TextMeshProUGUI header = GetOrCreateText(content, "RoomListHeaderLabel", font);
        SetAnchors(header.rectTransform, 0f, 0.91f, 0.30f, 0.99f);
        ConfigureLabel(header, HeaderFontSize, TextAlignmentOptions.Left, Ink);

        TextMeshProUGUI title = GetOrCreateText(content, "RoomListTitleLabel", font);
        SetAnchors(title.rectTransform, 0f, 0.79f, 0.22f, 0.92f);
        ConfigureLabel(title, TitleFontSize, TextAlignmentOptions.Left, Ink);

        CreateIconButton(content, "RefreshButton", IconRefreshPath);
        SetAnchors((RectTransform)content.Find("RefreshButton"), 0.23f, 0.81f, 0.29f, 0.92f);

        TextMeshProUGUI codeLabel = GetOrCreateText(content, "RoomCodeFieldLabel", font);
        SetAnchors(codeLabel.rectTransform, 0.52f, 0.81f, 0.64f, 0.92f);
        ConfigureLabel(codeLabel, FieldFontSize, TextAlignmentOptions.Right, Ink);

        CreateInput(content, "RoomCodeInput", font, out Image codeBackground);
        SetAnchors(codeBackground.rectTransform, 0.66f, 0.81f, 0.93f, 0.92f);

        CreateIconButton(content, "SearchButton", IconSearchPath);
        SetAnchors((RectTransform)content.Find("SearchButton"), 0.94f, 0.81f, 1f, 0.92f);

        TextMeshProUGUI count = GetOrCreateText(content, "RoomCountLabel", font);
        SetAnchors(count.rectTransform, 0f, 0.72f, 0.55f, 0.78f);
        ConfigureLabel(count, StatusFontSize, TextAlignmentOptions.Left, Ink);

        // 헤더 행과 목록 행은 같은 열 비율을 씁니다.
        Image columnHeader = GetOrCreateImage(content, "ColumnHeader", content);
        columnHeader.color = new Color(1f, 1f, 1f, 0f);
        SetAnchors(columnHeader.rectTransform, 0f, 0.63f, 1f, 0.71f);

        string[] headerNames =
        {
            null, "ColumnTitleLabel", "ColumnRoundLabel",
            "ColumnPlayersLabel", "ColumnStateLabel"
        };
        for (int i = 1; i < headerNames.Length; i++)
        {
            TextMeshProUGUI label = GetOrCreateText(columnHeader.transform, headerNames[i], font);
            PlaceColumn(label.rectTransform, i);
            ConfigureLabel(label, FieldFontSize,
                i == 1 ? TextAlignmentOptions.Left : TextAlignmentOptions.Center, Ink);
        }

        ScrollRect scroll = GetOrCreateScrollRect(content, "RoomScrollView");
        RectTransform scrollRect = (RectTransform)scroll.transform;
        SetAnchors(scrollRect, 0f, 0.12f, 1f, 0.62f);

        // 뷰포트를 따로 두지 않고 스크롤 사각형 자체를 뷰포트로 씁니다.
        // 넘치는 행을 잘라내려면 마스크가 필요합니다.
        RectMask2D mask = scrollRect.GetComponent<RectMask2D>()
            ?? scrollRect.gameObject.AddComponent<RectMask2D>();
        mask.enabled = true;

        RectTransform contentRect = GetOrCreateRect(scroll.transform, "RoomContent");
        contentRect.anchorMin = new Vector2(0f, 1f);
        contentRect.anchorMax = new Vector2(1f, 1f);
        contentRect.pivot = new Vector2(0.5f, 1f);
        contentRect.offsetMin = new Vector2(0f, contentRect.offsetMin.y);
        contentRect.offsetMax = new Vector2(0f, 0f);

        scroll.content = contentRect;
        scroll.viewport = scrollRect;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;

        VerticalLayoutGroup layout = contentRect.GetComponent<VerticalLayoutGroup>()
            ?? contentRect.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 10f;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        ContentSizeFitter fitter = contentRect.GetComponent<ContentSizeFitter>()
            ?? contentRect.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        Button back = CreateWoodButton(content, "BackButton", "BackLabel", font);
        SetAnchors((RectTransform)back.transform, 0.72f, 0f, 1f, 0.10f);
        Image backIcon = GetOrCreateImage(back.transform, "BackIcon", back.transform);
        backIcon.sprite = LoadSprite(IconBackPath);
        backIcon.type = Image.Type.Simple;
        backIcon.preserveAspect = true;
        SetAnchors(backIcon.rectTransform, 0.05f, 0.25f, 0.18f, 0.75f);
    }

    private static void BuildPasswordModal(Transform root, TMP_FontAsset font)
    {
        StretchFull((RectTransform)root);

        // 모달만은 배경 딤을 씁니다(디자인 킷 §1).
        Image dim = root.GetComponent<Image>() ?? root.gameObject.AddComponent<Image>();
        dim.enabled = true;
        dim.sprite = null;
        dim.color = ModalDim;
        dim.raycastTarget = true;

        Image window = GetOrCreateImage(root, "PasswordWindow", root);
        window.sprite = LoadSprite(WindowPasswordPath);
        window.type = Image.Type.Sliced;
        SetAnchors(window.rectTransform, 0.27f, 0.26f, 0.73f, 0.74f);

        ClearLegacyChildren(root, "PasswordWindow");

        Transform panel = window.transform;
        RectTransform content = GetOrCreateRect(panel, "Content");
        SetAnchors(content, 0.13f, 0.20f, 0.87f, 0.86f);
        ClearLegacyChildren(panel, "Content");

        Image lockIcon = GetOrCreateImage(content, "PasswordLockHeaderIcon", content);
        lockIcon.sprite = LoadSprite(IconLockPath);
        lockIcon.type = Image.Type.Simple;
        lockIcon.preserveAspect = true;
        SetAnchors(lockIcon.rectTransform, 0.43f, 0.78f, 0.57f, 0.97f);

        TextMeshProUGUI roomLabel = GetOrCreateText(content, "PasswordRoomLabel", font);
        SetAnchors(roomLabel.rectTransform, 0f, 0.62f, 1f, 0.76f);
        ConfigureLabel(roomLabel, TitleFontSize - 10f, TextAlignmentOptions.Center, Ink);

        TextMeshProUGUI guide = GetOrCreateText(content, "PasswordGuideLabel", font);
        SetAnchors(guide.rectTransform, 0f, 0.50f, 1f, 0.60f);
        ConfigureLabel(guide, FieldFontSize, TextAlignmentOptions.Center, Ink);

        CreateInput(content, "PasswordInput", font, out Image passwordBackground);
        SetAnchors(passwordBackground.rectTransform, 0.04f, 0.31f, 0.96f, 0.45f);

        Image inputLock = GetOrCreateImage(passwordBackground.transform, "PasswordInputLockIcon",
            passwordBackground.transform);
        inputLock.sprite = LoadSprite(IconLockPath);
        inputLock.type = Image.Type.Simple;
        inputLock.preserveAspect = true;
        SetAnchors(inputLock.rectTransform, 0.02f, 0.2f, 0.09f, 0.8f);

        Button cancel = CreateWoodButton(content, "PasswordCancelButton", "PasswordCancelLabel", font);
        SetAnchors((RectTransform)cancel.transform, 0.06f, 0.04f, 0.46f, 0.20f);

        Button submit = CreateWoodButton(content, "PasswordSubmitButton", "PasswordSubmitLabel", font);
        SetAnchors((RectTransform)submit.transform, 0.54f, 0.04f, 0.94f, 0.20f);
    }

    /*==================== 부품 ====================*/

    /// <summary>라벨과 컨트롤 자리를 한 줄로 놓고, 컨트롤이 들어갈 빈 자리를 돌려줍니다.</summary>
    private static void BuildFieldRow(
        RectTransform content, string labelName, TMP_FontAsset font,
        float top, float height, out RectTransform controlSlot)
    {
        float bottom = top - height;

        TextMeshProUGUI label = GetOrCreateText(content, labelName, font);
        SetAnchors(label.rectTransform, 0f, bottom, 0.30f, top);
        ConfigureLabel(label, FieldFontSize, TextAlignmentOptions.Left, Ink);

        controlSlot = GetOrCreateRect(content, labelName + "Slot");
        SetAnchors(controlSlot, 0.32f, bottom, 1f, top);
    }

    private static TMP_InputField CreateInput(
        Transform parent, string name, TMP_FontAsset font, out Image background)
    {
        background = GetOrCreateImage(parent, name, parent);
        background.sprite = LoadSprite(InputPaperPath);
        background.type = Image.Type.Sliced;
        background.color = Color.white;

        TMP_InputField input = background.GetComponent<TMP_InputField>()
            ?? background.gameObject.AddComponent<TMP_InputField>();

        RectTransform area = GetOrCreateRect(background.transform, "TextArea");
        StretchFull(area);
        area.offsetMin = new Vector2(92f, 6f);
        area.offsetMax = new Vector2(-20f, -6f);

        RectMask2D mask = area.GetComponent<RectMask2D>()
            ?? area.gameObject.AddComponent<RectMask2D>();
        mask.enabled = true;

        TextMeshProUGUI placeholder = GetOrCreateText(area, "Placeholder", font);
        StretchFull(placeholder.rectTransform);
        ConfigureLabel(placeholder, ValueFontSize, TextAlignmentOptions.Left,
            new Color(Ink.r, Ink.g, Ink.b, 0.45f));

        TextMeshProUGUI text = GetOrCreateText(area, "Text", font);
        StretchFull(text.rectTransform);
        ConfigureLabel(text, ValueFontSize, TextAlignmentOptions.Left, Ink);

        input.textViewport = area;
        input.textComponent = text;
        input.placeholder = placeholder;
        input.targetGraphic = background;
        return input;
    }

    private static void CreateErrorBorder(Transform parent, string name)
    {
        Image border = GetOrCreateImage(parent, name, parent);
        border.sprite = LoadSprite(InputPaperPath);
        border.type = Image.Type.Sliced;
        border.color = Crayon;
        border.raycastTarget = false;
        StretchFull(border.rectTransform);
        border.rectTransform.offsetMin = new Vector2(-4f, -4f);
        border.rectTransform.offsetMax = new Vector2(4f, 4f);
        border.transform.SetAsFirstSibling();
        // 평소에는 꺼 둡니다. 검증에 걸릴 때만 화면이 켭니다.
        border.gameObject.SetActive(false);
    }

    private static void CreateSelector(Transform parent, string name, TMP_FontAsset font)
    {
        Image background = GetOrCreateImage(parent, name, parent);
        background.sprite = LoadSprite(SelectorPath);
        background.type = Image.Type.Sliced;
        StretchFull(background.rectTransform);

        UIOptionSelector selector = background.GetComponent<UIOptionSelector>()
            ?? background.gameObject.AddComponent<UIOptionSelector>();

        Button previous = GetOrCreateButton(background.transform, "PreviousButton");
        Button next = GetOrCreateButton(background.transform, "NextButton");
        SetAnchors((RectTransform)previous.transform, 0.02f, 0.15f, 0.14f, 0.85f);
        SetAnchors((RectTransform)next.transform, 0.86f, 0.15f, 0.98f, 0.85f);
        MakeArrow(previous, true);
        MakeArrow(next, false);

        TextMeshProUGUI value = GetOrCreateText(background.transform, "ValueLabel", font);
        SetAnchors(value.rectTransform, 0.16f, 0f, 0.84f, 1f);
        ConfigureLabel(value, ValueFontSize, TextAlignmentOptions.Center, Ink);

        AssignSerialized(selector,
            ("_previousButton", previous),
            ("_nextButton", next),
            ("_valueLabel", value));
    }

    /// <summary>
    /// 선택기 화살표입니다. 전용 스프라이트가 없어 재생 아이콘을 좌우로 뒤집어 씁니다.
    /// </summary>
    private static void MakeArrow(Button button, bool pointsLeft)
    {
        Image image = button.GetComponent<Image>();
        image.sprite = LoadSprite(IconPlayPath);
        image.type = Image.Type.Simple;
        image.preserveAspect = true;
        image.color = Ink;
        button.targetGraphic = image;
        button.transition = Selectable.Transition.ColorTint;

        Vector3 scale = button.transform.localScale;
        scale.x = pointsLeft ? -Mathf.Abs(scale.x) : Mathf.Abs(scale.x);
        button.transform.localScale = scale;
    }

    private static Button CreateWoodButton(
        Transform parent, string buttonName, string labelName, TMP_FontAsset font)
    {
        Button button = GetOrCreateButton(parent, buttonName);
        Image background = button.GetComponent<Image>();
        background.sprite = LoadSprite(ButtonBlankPath);
        background.type = Image.Type.Sliced;
        background.color = Color.white;
        ApplyWoodTransition(button, background, ButtonBlankPath, ButtonHoverPath, ButtonPressedPath);

        TextMeshProUGUI label = GetOrCreateText(button.transform, labelName, font);
        StretchFull(label.rectTransform);
        ConfigureLabel(label, ButtonFontSize, TextAlignmentOptions.Center, Ink);
        return button;
    }

    private static void CreateIconButton(Transform parent, string name, string iconPath)
    {
        Button button = GetOrCreateButton(parent, name);
        Image background = button.GetComponent<Image>();
        background.sprite = LoadSprite(iconPath);
        background.type = Image.Type.Simple;
        background.preserveAspect = true;
        background.color = Color.white;
        button.targetGraphic = background;
        button.transition = Selectable.Transition.ColorTint;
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

        button.spriteState = new SpriteState
        {
            highlightedSprite = LoadSprite(hoverPath),
            pressedSprite = LoadSprite(pressedPath),
            selectedSprite = LoadSprite(normalPath),
            disabledSprite = LoadSprite(normalPath)
        };

        ColorBlock colors = button.colors;
        colors.disabledColor = new Color(0.75f, 0.75f, 0.75f, 0.6f);
        colors.fadeDuration = 0.08f;
        button.colors = colors;
    }

    /*==================== 정리와 헬퍼 ====================*/

    /// <summary>
    /// 옛 자식을 지웁니다. 화면 루트에서는 창만, 창 안에서는 Content 만 남깁니다.
    /// 두 단계로 지우는 이유는, 이전 판이 라벨을 창 바로 아래에 만들었기 때문입니다 —
    /// 루트만 정리하면 창 안의 옛 라벨이 살아남아 다시 이름이 겹칩니다.
    /// 이름이 겹친 채로 두면 <c>Bind</c>가 옛 오브젝트를 먼저 찾아 새 화면이 조용히
    /// 엉뚱한 것에 묶입니다 — 눈으로는 잡기 어려운 종류입니다.
    /// </summary>
    private static void ClearLegacyChildren(Transform root, params string[] keepNames)
    {
        HashSet<string> keep = new HashSet<string>(keepNames);
        List<GameObject> doomed = new List<GameObject>();
        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (!keep.Contains(child.name))
                doomed.Add(child.gameObject);
        }

        foreach (GameObject target in doomed)
            UnityEngine.Object.DestroyImmediate(target);
    }

    /// <summary>화면 루트의 배경 이미지를 끕니다(모달이 아닌 화면용).</summary>
    private static void HideRootBackground(Transform root)
    {
        Image background = root.GetComponent<Image>();
        if (background != null)
            background.enabled = false;
    }

    /// <param name="truncate">
    /// 넘치는 글자를 <c>...</c>로 자를지 여부입니다. 기본은 자르지 않습니다 —
    /// TMP는 상자 높이가 한 줄보다 작으면 Ellipsis 모드에서 <b>한 글자도 그리지 않습니다.</b>
    /// 그래서 상자를 조금만 작게 잡아도 라벨이 통째로 사라집니다. 실제로 머리말과
    /// 모달 제목이 그렇게 사라졌습니다. 잘라내기가 정말 필요한 곳(방 목록의 제목 열)만
    /// true를 넘깁니다.
    /// </param>
    private static void ConfigureLabel(
        TextMeshProUGUI label, float fontSize, TextAlignmentOptions alignment, Color color,
        bool truncate = false)
    {
        label.fontSize = fontSize;
        label.enableAutoSizing = false;
        label.alignment = alignment;
        label.color = color;
        label.raycastTarget = false;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = truncate
            ? TextOverflowModes.Ellipsis
            : TextOverflowModes.Overflow;
    }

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
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    /// <summary>부모 대비 비율로 자리를 잡습니다. 해상도가 달라져도 비율이 유지됩니다.</summary>
    private static void SetAnchors(
        RectTransform rect, float minX, float minY, float maxX, float maxY)
    {
        rect.anchorMin = new Vector2(minX, minY);
        rect.anchorMax = new Vector2(maxX, maxY);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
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
