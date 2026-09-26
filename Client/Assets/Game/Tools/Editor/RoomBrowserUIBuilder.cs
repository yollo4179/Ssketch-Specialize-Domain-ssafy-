#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 방 만들기·방 목록·비밀번호 모달의 낮 테마 구성을 프리팹에 적용합니다.
/// 명세는 `Client/Docs/UI/ROOM_BROWSER_UI.md`이고, 수치는 작업 명세서 v3를 따릅니다.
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
/// 둡니다. 옛 자식은 <see cref="ClearLegacyChildren"/>가 지웁니다 — 이름이 겹치면
/// <c>Bind</c>가 재귀 탐색에서 <b>먼저 만난 옛 오브젝트</b>를 잡아 버립니다.
/// </remarks>
public static class RoomBrowserUIBuilder
{
    private const string TextureFolder = "Assets/Game/UI/RoomBrowser/Textures/";
    private const string FlowPrefabPath = "Assets/Game/UI/Prefabs/UI_StartRoomFlow.prefab";
    private const string RowPrefabPath = "Assets/Game/UI/Prefabs/UI_StartRoomRow.prefab";
    private const string FontPath =
        "Assets/Game/Shared/Fonts/Resources/Fonts/Binggrae SDF.asset";

    /*---------- 프로젝트 스프라이트 ----------*/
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

    /*---------- Unity 기본 스프라이트 ----------
     * 명세 v3가 요구하는 "회색 filled 9-slice box"와 "작은 삼각형"에 해당하는 아트가
     * 낮 테마 세트에 없습니다. 아트가 나오기 전까지 Unity 기본 UI 스프라이트로 형태를
     * 맞춥니다. 전부 9-slice라 늘려도 모서리가 유지됩니다. */
    private const string BuiltinInputPath = "UI/Skin/InputFieldBackground.psd";
    private const string BuiltinRoundedPath = "UI/Skin/UISprite.psd";
    private const string BuiltinTrianglePath = "UI/Skin/DropdownArrow.psd";

    /*---------- 색 (디자인 킷 §1 · 명세 v3) ----------*/
    private static readonly Color Ink = Hex("3A2A1A");
    private static readonly Color Crayon = Hex("C8452F");
    private static readonly Color FieldFill = Hex("D8D3C9");
    private static readonly Color WaitingChip = Hex("C8D8A9");
    private static readonly Color WaitingChipText = Hex("3A2A1A");
    private static readonly Color PlayingChip = Hex("E8B5AC");
    private static readonly Color PlayingChipText = Hex("8C2F22");
    private static readonly Color Dimmer = new Color32(74, 70, 64, 153);
    private static readonly Color PaperButton = Hex("F0E7D2");
    private static readonly Color GridLine = new Color32(88, 75, 60, 86);

    /*---------- 글자 크기 (1920×1080 기준) ----------*/
    private const float HeaderFontSize = 30f;
    private const float TitleFontSize = 58f;
    private const float FieldFontSize = 32f;
    private const float ValueFontSize = 32f;
    private const float StatusFontSize = 26f;
    private const float ButtonFontSize = 34f;
    private const float RowFontSize = 30f;

    /*---------- 방 생성 폼 공통 레이아웃 ----------*/
    private const float CreateControlLeft = 0.32f;
    private const float CreateControlRight = 0.96f;

    /// <summary>
    /// 목록 열 폭 비율입니다. 헤더와 행이 <b>같은 값</b>을 씁니다 (명세 v3 §3).
    /// 자물쇠 · 제목 · 라운드 · 인원 · 상태.
    /// </summary>
    private static readonly float[] ColumnWidths = { 0.09f, 0.39f, 0.17f, 0.15f, 0.20f };

    /// <summary>방 목록 행 하나의 높이입니다. 5행이 한 화면에 들어가는 값입니다.</summary>
    private const float RowHeight = 82f;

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
        LogPrinter.Log(LogTag.RoomBrowserUIBuilder, "[RoomBrowserUIBuilder] 방 UI 프리팹을 갱신했습니다.");
    }

    /*==================== 텍스처 임포트 ====================*/

    private static void ConfigureTextures()
    {
        // 테두리는 "잘라 낸 그림" 기준입니다. 투명 여백을 서브 스프라이트로 잘라 두었으므로
        // 이제 테두리를 그림 안쪽에 제대로 잡을 수 있습니다. 여백이 남아 있던 시절에는
        // 테두리를 키우면 여백만 고정돼 그림이 사라졌습니다.
        ConfigureSprite(WindowFramePath, new Vector4(150, 150, 150, 150));
        ConfigureSprite(WindowCreatePath, new Vector4(64, 64, 64, 64));
        ConfigureSprite(WindowPasswordPath, new Vector4(64, 64, 64, 64));

        // 작은 버튼에서 좌우/상하 border 합이 Rect보다 커지면 양 끝이 겹쳐 X자처럼
        // 보입니다. 실제 최소 버튼(약 270×66)에 들어가는 값으로 제한합니다.
        ConfigureSprite(ButtonBlankPath, new Vector4(64, 24, 64, 24));
        ConfigureSprite(ButtonHoverPath, new Vector4(64, 24, 64, 24));
        ConfigureSprite(ButtonPressedPath, new Vector4(64, 24, 64, 24));
        ConfigureSprite(InputPaperPath, new Vector4(170, 120, 170, 120));
        ConfigureSprite(SelectorPath, new Vector4(240, 110, 240, 110));
        ConfigureSprite(RowPaperPath, new Vector4(96, 24, 96, 24));
        ConfigureSprite(StatusChipPath, new Vector4(190, 110, 190, 110));
        ConfigureSprite(ScrollbarPath, new Vector4(0, 200, 0, 200));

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
        TextureImporterSettings settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);

        // 투명 여백을 잘라 둔 서브 스프라이트가 이미 있으면 Single 로 되돌리지 않는다.
        // 되돌리면 원본 전체(여백 포함)를 쓰게 되어 널판이 다시 얇아진다.
        //
        // spritesheet 는 Unity 6에서 obsolete 이고 ISpriteEditorDataProvider 가 후계다.
        // 여기서 필요한 것은 "잘라 둔 rect 가 있는가"와 "그 rect 의 border 지정" 둘뿐이라
        // 데이터 프로바이더를 여는 것보다 이 API 가 훨씬 짧다. 동작은 그대로이므로
        // 이 구간에서만 경고를 끈다 - 콘솔에 새 경고를 남기지 않기 위해서다.
#pragma warning disable 618
        bool hasCroppedSprite = importer.spritesheet != null && importer.spritesheet.Length > 0;


        bool changed =
            settings.textureType != TextureImporterType.Sprite ||
            settings.spriteMode != (int)(hasCroppedSprite
                ? SpriteImportMode.Multiple
                : SpriteImportMode.Single) ||
            settings.spriteMeshType != SpriteMeshType.FullRect ||
            settings.alphaIsTransparency == false ||
            settings.mipmapEnabled ||
            importer.filterMode != FilterMode.Bilinear ||
            importer.textureCompression != TextureImporterCompression.CompressedHQ ||
            importer.spriteBorder != border;

        settings.textureType = TextureImporterType.Sprite;
        settings.spriteMode = (int)(hasCroppedSprite
            ? SpriteImportMode.Multiple
            : SpriteImportMode.Single);
        settings.spriteMeshType = SpriteMeshType.FullRect;
        settings.alphaIsTransparency = true;
        settings.mipmapEnabled = false;
        // Sprite 타입은 ToNearest 를 받지 않습니다. 스냅샷에 남아 있으면 임포트할 때마다
        // "npotScale 을 None 으로 되돌렸다"는 경고가 텍스처 수만큼 찍힙니다.
        settings.npotScale = TextureImporterNPOTScale.None;
        importer.SetTextureSettings(settings);

        if (hasCroppedSprite)
        {
            // Multiple 모드에서는 importer.spriteBorder 가 아니라 서브 스프라이트의
            // border 를 봐야 한다.
            SpriteMetaData[] sheet = importer.spritesheet;
            for (int i = 0; i < sheet.Length; i++)
                sheet[i].border = border;
            importer.spritesheet = sheet;
        }
        else
        {
            importer.spriteBorder = border;
        }
#pragma warning restore 618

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
            // 목표 시안의 행은 별도 종이 띠가 아니라 게시판 종이 위의 표 셀입니다.
            // 아주 낮은 알파는 클릭 판정만 유지하고 격자선과 본문을 선명하게 보이게 합니다.
            background.sprite = null;
            background.type = Image.Type.Simple;
            background.color = new Color(1f, 1f, 1f, 0.01f);
            StretchFull(background.rectTransform);
            background.transform.SetAsFirstSibling();

            Button rowButton = prefab.GetComponent<Button>() ?? prefab.AddComponent<Button>();
            rowButton.targetGraphic = background;
            rowButton.transition = Selectable.Transition.ColorTint;
            ColorBlock interaction = rowButton.colors;
            interaction.normalColor = Color.white;
            interaction.highlightedColor = new Color(0.96f, 0.91f, 0.80f, 1f);
            interaction.selectedColor = interaction.highlightedColor;
            interaction.pressedColor = new Color(0.88f, 0.80f, 0.66f, 1f);
            interaction.fadeDuration = 0.08f;
            rowButton.colors = interaction;

            // 들어갈 수 없는 방이라고 행 배경까지 흐리게 만들지 않습니다. 방 정보는 계속
            // 읽혀야 하고, 못 들어가는 이유는 상태 칩 색이 알립니다(명세 v3 AC-07).
            ColorBlock rowColors = rowButton.colors;
            rowColors.disabledColor = Color.white;
            rowButton.colors = rowColors;

            // 자물쇠는 행 왼쪽에 붙이지 않고 자기 열 안에 가운데로 둡니다(명세 v3 AC-05).
            RectTransform lockCell = GetOrCreateRect(root, "LockCell");
            PlaceColumn(lockCell, 0);
            Image lockIcon = GetOrCreateImage(lockCell, "LockIcon", lockCell);
            lockIcon.sprite = LoadSprite(IconLockPath);
            lockIcon.type = Image.Type.Simple;
            lockIcon.preserveAspect = true;
            CenterWithSize(lockIcon.rectTransform, 40f, 40f);

            TextMeshProUGUI title = MakeCellLabel(root, "TitleLabel", font, 1,
                TextAlignmentOptions.Center, truncate: true);
            TextMeshProUGUI round = MakeCellLabel(root, "RoundLabel", font, 2,
                TextAlignmentOptions.Center);
            TextMeshProUGUI players = MakeCellLabel(root, "PlayersLabel", font, 3,
                TextAlignmentOptions.Center);

            RectTransform statusCell = GetOrCreateRect(root, "StatusCell");
            PlaceColumn(statusCell, 4);
            Image chip = GetOrCreateImage(statusCell, "StateChip", statusCell);
            chip.sprite = LoadBuiltinSprite(BuiltinRoundedPath);
            chip.type = Image.Type.Sliced;
            SetAnchors(chip.rectTransform, 0.05f, 0.14f, 0.95f, 0.86f);

            TextMeshProUGUI state = GetOrCreateText(chip.transform, "StateLabel", font);
            StretchFull(state.rectTransform);
            ConfigureLabel(state, RowFontSize, TextAlignmentOptions.Center, Ink, bold: true);

            AddColumnGridLines(root);
            CreateHorizontalGridLine(root, "GridLineBottom", 0f);

            ClearLegacyChildren(root, "RowBackground", "LockCell", "TitleLabel",
                "RoundLabel", "PlayersLabel", "StatusCell", "GridLineV1",
                "GridLineV2", "GridLineV3", "GridLineV4", "GridLineBottom");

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

    private static TextMeshProUGUI MakeCellLabel(
        Transform root, string name, TMP_FontAsset font, int column,
        TextAlignmentOptions alignment, bool truncate = false)
    {
        TextMeshProUGUI label = GetOrCreateText(root, name, font);
        PlaceColumn(label.rectTransform, column);
        ConfigureLabel(label, RowFontSize, alignment, Ink, truncate: truncate);
        return label;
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
        rect.offsetMin = new Vector2(10f, 6f);
        rect.offsetMax = new Vector2(-10f, -6f);
    }

    /*==================== 세 화면 ====================*/

    private static void BuildFlowPrefab(TMP_FontAsset font)
    {
        GameObject prefab = PrefabUtility.LoadPrefabContents(FlowPrefabPath);
        try
        {
            Transform root = prefab.transform;

            Transform createRoot = FindRequired(root, "UI_CreateRoom");
            Transform listRoot = FindRequired(root, "UI_RoomJoin");
            Transform modalRoot = FindRequired(root, "UI_RoomPasswordModal");

            BuildCreateRoom(createRoot, font);
            BuildRoomJoin(listRoot, font);
            BuildPasswordModal(modalRoot, font);

            // 에디터에서 재생성한 직후 화면이 겹쳐 보이지 않게 초기 상태를 고정합니다.
            createRoot.gameObject.SetActive(false);
            listRoot.gameObject.SetActive(false);
            modalRoot.gameObject.SetActive(false);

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
        // 두면 좌측 로고와 간판이 가려집니다(명세 v3 AC-01).
        StretchFull((RectTransform)root);
        HideRootBackground(root);

        // 실행 피드백: 약 893×821에서도 네 줄과 하단 버튼이 답답해 보였습니다.
        // 글자 크기는 유지하고 좌측 메뉴를 가리지 않는 범위에서 약 1056×950으로 넓힙니다.
        Image window = GetOrCreateImage(root, "CreateWindow", root);
        window.sprite = LoadSprite(WindowCreatePath);
        window.type = Image.Type.Sliced;
        SetAnchors(window.rectTransform, 0.425f, 0.060f, 0.975f, 0.940f);

        ClearLegacyChildren(root, "CreateWindow");

        Transform panel = window.transform;
        // Content 를 통째로 지우고 새로 만듭니다. 이름만 남겨 재사용하면 그 안에
        // 남은 옛 자식(예: ScrollbarArt)이 계속 살아남습니다.
        ClearLegacyChildren(panel);
        RectTransform content = GetOrCreateRect(panel, "Content");
        SetAnchors(content, 0.17f, 0.13f, 0.88f, 0.89f);

        TextMeshProUGUI header = GetOrCreateText(content, "CreateHeaderLabel", font);
        // 작은 머리말을 제목 쪽으로 내려 두 줄이 하나의 제목 묶음으로 보이게 합니다.
        SetAnchors(header.rectTransform, 0f, 0.88f, 1f, 0.96f);
        ConfigureLabel(header, HeaderFontSize, TextAlignmentOptions.Left, Ink);

        TextMeshProUGUI title = GetOrCreateText(content, "CreateTitleLabel", font);
        SetAnchors(title.rectTransform, 0f, 0.78f, 1f, 0.92f);
        ConfigureLabel(title, TitleFontSize, TextAlignmentOptions.Left, Ink, bold: true);

        // 제목과 버튼 사이에 다섯 줄을 균등하게 배치합니다. 네 줄이던 때와 같은 범위
        // (첫 줄 위 0.745 ~ 마지막 줄 아래 0.235)를 쓰고, 줄 높이만 0.105 → 0.09 로
        // 줄였습니다. 줄 사이 틈(0.015)은 네 줄 때(0.03)의 절반입니다.
        float[] rowTops = { 0.745f, 0.640f, 0.535f, 0.430f, 0.325f };
        const float rowHeight = 0.09f;

        BuildFieldRow(content, "RoomNameFieldLabel", font, rowTops[0], rowHeight,
            out RectTransform nameSlot);
        CreateInput(nameSlot, "RoomTitleInput", font, out Image titleBackground);
        StretchFull(titleBackground.rectTransform);
        CreateErrorBorder(titleBackground.transform, "RoomTitleErrorBorder");

        BuildFieldRow(content, "RoundFieldLabel", font, rowTops[1], rowHeight,
            out RectTransform roundSlot);
        CreateSelector(roundSlot, "RoundSelector", font);

        // 게임 규칙에 해당하는 설정이라 라운드 바로 아래에 둡니다. 공개 여부와 비밀번호는
        // 한 묶음이라 떼지 않습니다.
        BuildFieldRow(content, "AiEvaluatorFieldLabel", font, rowTops[2], rowHeight,
            out RectTransform aiEvaluatorSlot);
        CreateSelector(aiEvaluatorSlot, "AiEvaluatorSelector", font);

        // "인공지능 평가자"는 7글자라 라벨 칸(약 225px)에 32pt 로 딱 맞거나 조금 넘칩니다.
        // 잘리지 않도록 넘칠 때만 26pt 까지 줄입니다. 들어가면 다른 줄과 같은 크기입니다.
        TextMeshProUGUI aiEvaluatorLabel =
            content.Find("AiEvaluatorFieldLabel").GetComponent<TextMeshProUGUI>();
        aiEvaluatorLabel.enableAutoSizing = true;
        aiEvaluatorLabel.fontSizeMin = 26f;
        aiEvaluatorLabel.fontSizeMax = FieldFontSize;

        BuildFieldRow(content, "VisibilityFieldLabel", font, rowTops[3], rowHeight,
            out RectTransform visibilitySlot);
        CreateSelector(visibilitySlot, "VisibilitySelector", font);

        BuildFieldRow(content, "PasswordFieldLabel", font, rowTops[4], rowHeight,
            out RectTransform passwordSlot);
        // 입력 컴포넌트와 배경 이미지가 같은 오브젝트라 이름도 하나입니다
        // (UI_CreateRoom.Images 주석 참조).
        CreateInput(passwordSlot, "CreatePasswordInput", font, out Image passwordBackground,
            withLock: true);
        StretchFull(passwordBackground.rectTransform);
        CreateErrorBorder(passwordBackground.transform, "PasswordErrorBorder");

        // 닉네임은 프로필에서 옵니다. 바인딩 계약만 남기고 화면에서는 감춥니다.
        CreateInput(content, "CreateNicknameInput", font, out Image nicknameBackground);
        SetAnchors(nicknameBackground.rectTransform, 0f, 0f, 0.01f, 0.01f);
        nicknameBackground.gameObject.SetActive(false);

        TextMeshProUGUI status = GetOrCreateText(content, "CreateStatusLabel", font);
        SetAnchors(status.rectTransform, 0f, 0.19f, 1f, 0.235f);
        ConfigureLabel(status, StatusFontSize, TextAlignmentOptions.Left, Crayon);

        // 명세 v3: 약 340~370×72~84px, play icon + 텍스트 + 빨간 밑줄을 한 프리팹에.
        Button submit = CreateWoodButton(content, "CreateSubmitButton", "CreateSubmitLabel",
            font, withUnderline: true);
        SetAnchors((RectTransform)submit.transform, 0.52f, 0.06f, 1f, 0.19f);
        Image playIcon = GetOrCreateImage(submit.transform, "SubmitIcon", submit.transform);
        playIcon.sprite = LoadSprite(IconPlayPath);
        playIcon.type = Image.Type.Simple;
        playIcon.preserveAspect = true;
        SetAnchors(playIcon.rectTransform, 0.08f, 0.28f, 0.20f, 0.72f);

        // 실행 피드백에 따라 생성 버튼 옆에 명시적인 퇴로를 둡니다. Esc도 같은 이벤트를
        // 발생시키므로 마우스와 키보드 어느 쪽으로도 닫을 수 있습니다.
        Button back = CreateWoodButton(content, "CreateBackButton", "CreateBackLabel", font);
        SetAnchors((RectTransform)back.transform, 0f, 0.06f, 0.45f, 0.19f);
        TextMeshProUGUI backLabel = GetOrCreateText(back.transform, "CreateBackLabel", font);
        backLabel.text = "뒤로 가기";
        back.gameObject.SetActive(true);
    }

    private static void BuildRoomJoin(Transform root, TMP_FontAsset font)
    {
        StretchFull((RectTransform)root);
        HideRootBackground(root);

        Image window = GetOrCreateImage(root, "RoomListWindow", root);
        window.sprite = LoadSprite(WindowFramePath);
        window.type = Image.Type.Sliced;
        SetAnchors(window.rectTransform, 0.025f, 0.105f, 0.975f, 0.955f);

        ClearLegacyChildren(root, "RoomListWindow");

        Transform panel = window.transform;
        // Content 를 통째로 지우고 새로 만듭니다. 이름만 남겨 재사용하면 그 안에
        // 남은 옛 자식(예: ScrollbarArt)이 계속 살아남습니다.
        ClearLegacyChildren(panel);
        RectTransform content = GetOrCreateRect(panel, "Content");
        SetAnchors(content, 0.09f, 0.13f, 0.91f, 0.89f);

        TextMeshProUGUI header = GetOrCreateText(content, "RoomListHeaderLabel", font);
        // 생성 화면과 같은 제목 간격을 사용합니다.
        SetAnchors(header.rectTransform, 0f, 0.88f, 0.30f, 0.96f);
        ConfigureLabel(header, HeaderFontSize, TextAlignmentOptions.Left, Ink);
        header.text = "게임 참가";

        TextMeshProUGUI title = GetOrCreateText(content, "RoomListTitleLabel", font);
        SetAnchors(title.rectTransform, 0f, 0.80f, 0.22f, 0.92f);
        ConfigureLabel(title, TitleFontSize, TextAlignmentOptions.Left, Ink, bold: true);

        // 명세 v3: Refresh/Search 는 62~76px 정사각 종이 버튼. 아이콘만 떠 있지 않게 합니다.
        Button refresh = CreatePaperIconButton(content, "RefreshButton", IconRefreshPath);
        SetAnchors((RectTransform)refresh.transform, 0.235f, 0.81f, 0.285f, 0.92f);

        TextMeshProUGUI codeLabel = GetOrCreateText(content, "RoomCodeFieldLabel", font);
        SetAnchors(codeLabel.rectTransform, 0.50f, 0.81f, 0.62f, 0.92f);
        ConfigureLabel(codeLabel, FieldFontSize, TextAlignmentOptions.Right, Ink);

        CreateInput(content, "RoomCodeInput", font, out Image codeBackground);
        SetAnchors(codeBackground.rectTransform, 0.64f, 0.81f, 0.86f, 0.92f);

        Button search = CreatePaperIconButton(content, "SearchButton", IconSearchPath);
        UI_RoomJoin.ApplyCodeJoinButtonPresentation(search);

        TextMeshProUGUI count = GetOrCreateText(content, "RoomCountLabel", font);
        // 빈 목록/검색 실패/오류 안내는 표 본문 한가운데에서 읽히게 합니다.
        SetAnchors(count.rectTransform, 0f, 0.12f, 0.965f, 0.708f);
        ConfigureLabel(count, 42f, TextAlignmentOptions.Center, Ink, bold: true);
        count.raycastTarget = false;

        // 헤더 행과 목록 행은 같은 열 비율을 씁니다(명세 v3 AC-04).
        Image columnHeader = GetOrCreateImage(content, "ColumnHeader", content);
        columnHeader.color = new Color(FieldFill.r, FieldFill.g, FieldFill.b, 0.42f);
        columnHeader.raycastTarget = false;
        SetAnchors(columnHeader.rectTransform, 0f, 0.708f, 0.965f, 0.78f);

        RectTransform headerLockCell = GetOrCreateRect(columnHeader.transform, "HeaderLockCell");
        PlaceColumn(headerLockCell, 0);
        Image headerLock = GetOrCreateImage(headerLockCell, "HeaderLockIcon", headerLockCell);
        headerLock.sprite = LoadSprite(IconLockPath);
        headerLock.type = Image.Type.Simple;
        headerLock.preserveAspect = true;
        CenterWithSize(headerLock.rectTransform, 34f, 34f);

        string[] headerNames =
        {
            null, "ColumnTitleLabel", "ColumnRoundLabel",
            "ColumnPlayersLabel", "ColumnStateLabel"
        };
        for (int i = 1; i < headerNames.Length; i++)
        {
            TextMeshProUGUI label = GetOrCreateText(columnHeader.transform, headerNames[i], font);
            PlaceColumn(label.rectTransform, i);
            ConfigureLabel(label, FieldFontSize, TextAlignmentOptions.Center, Ink, bold: true);
        }

        AddColumnGridLines(columnHeader.transform);
        CreateHorizontalGridLine(columnHeader.transform, "GridLineTop", 1f);
        CreateHorizontalGridLine(columnHeader.transform, "GridLineBottom", 0f);

        ScrollRect scroll = GetOrCreateScrollRect(content, "RoomScrollView");
        RectTransform scrollRect = (RectTransform)scroll.transform;
        // 1920×1080 기준 정확히 5 × 82px만 보입니다. 여섯 번째 행은 스크롤 뒤에서 시작합니다.
        SetAnchors(scrollRect, 0f, 0.12f, 0.965f, 0.708f);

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
        layout.spacing = 0f;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        ContentSizeFitter fitter = contentRect.GetComponent<ContentSizeFitter>()
            ?? contentRect.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // 목록 오른쪽의 목재 스크롤 레일입니다. 기능이 아니라 장식이라 클릭을 막지 않습니다.
        Image scrollbarArt = GetOrCreateImage(content, "ScrollbarArt", content);
        scrollbarArt.sprite = LoadSprite(ScrollbarPath);
        scrollbarArt.type = Image.Type.Sliced;
        scrollbarArt.raycastTarget = false;
        SetAnchors(scrollbarArt.rectTransform, 0.975f, 0.12f, 1f, 0.708f);

        // 헤더와 다섯 행을 하나의 표로 읽을 수 있게 외곽선까지 닫습니다.
        CreateVerticalGridLine(content, "GridBorderLeft", 0f, 0.12f, 0.78f);
        CreateVerticalGridLine(content, "GridBorderRight", 0.965f, 0.12f, 0.78f);
        CreateHorizontalGridLine(content, "GridBorderBottom", 0.12f);
        // 새로고침 중 기존 행이 남아 있어도 상태 문구가 행 위에 보이게 합니다.
        count.transform.SetAsLastSibling();

        // 목록과 충분히 떨어진 게시판 왼쪽 아래에 둡니다. Content 안의 작은 잔여 공간에
        // 끼워 넣지 않고 창을 기준으로 배치해 표와의 간격·종이 하단 여백을 함께 보장합니다.
        Button back = CreateWoodButton(panel, "BackButton", "BackLabel", font);
        SetAnchors((RectTransform)back.transform, 0.09f, 0.09f, 0.28f, 0.19f);
        Image backIcon = GetOrCreateImage(back.transform, "BackIcon", back.transform);
        backIcon.sprite = LoadSprite(IconBackPath);
        backIcon.type = Image.Type.Simple;
        backIcon.preserveAspect = true;
        SetAnchors(backIcon.rectTransform, 0.06f, 0.28f, 0.18f, 0.72f);
    }

    private static void BuildPasswordModal(Transform root, TMP_FontAsset font)
    {
        StretchFull((RectTransform)root);

        // 모달만은 배경 딤을 씁니다. 명세 v3: rgba(74,70,64,0.60).
        Image dim = root.GetComponent<Image>() ?? root.gameObject.AddComponent<Image>();
        dim.enabled = true;
        dim.sprite = null;
        dim.color = Dimmer;
        dim.raycastTarget = true;

        // 실행 피드백: 내부 배치와 글자 크기는 유지하고 창 비율만 960×648로 확대합니다.
        Image window = GetOrCreateImage(root, "PasswordWindow", root);
        window.sprite = LoadSprite(WindowPasswordPath);
        window.type = Image.Type.Sliced;
        SetAnchors(window.rectTransform, 0.25f, 0.20f, 0.75f, 0.80f);

        ClearLegacyChildren(root, "PasswordWindow");

        Transform panel = window.transform;
        // Content 를 통째로 지우고 새로 만듭니다. 이름만 남겨 재사용하면 그 안에
        // 남은 옛 자식(예: ScrollbarArt)이 계속 살아남습니다.
        ClearLegacyChildren(panel);
        RectTransform content = GetOrCreateRect(panel, "Content");
        // 창만 확대하고 내부 레이아웃은 확대 전 실제 크기(약 630×388)를 유지합니다.
        // 이전처럼 0.12~0.88 / 0.18~0.86을 그대로 쓰면 Content까지 함께 커져서
        // 프레임과 내용 사이 여백 비율이 달라지지 않습니다.
        SetAnchors(content, 0.17168f, 0.2208f, 0.82832f, 0.8192f);

        // 자물쇠는 종이 안쪽 상단 중앙에 둡니다. 나무 테두리에 걸치지 않게 합니다.
        Image lockIcon = GetOrCreateImage(content, "PasswordLockHeaderIcon", content);
        lockIcon.sprite = LoadSprite(IconLockPath);
        lockIcon.type = Image.Type.Simple;
        lockIcon.preserveAspect = true;
        // 투명 여백이 작은 자물쇠 원본이 Content 끝까지 차면 찢어진 종이를 넘어 나무
        // 프레임에 걸립니다. 아래쪽 기준은 유지하고 위쪽만 줄여 양피지 안에 가둡니다.
        SetAnchors(lockIcon.rectTransform, 0.43f, 0.81f, 0.57f, 0.94f);

        TextMeshProUGUI roomLabel = GetOrCreateText(content, "PasswordRoomLabel", font);
        SetAnchors(roomLabel.rectTransform, 0f, 0.63f, 1f, 0.80f);
        ConfigureLabel(roomLabel, TitleFontSize - 8f, TextAlignmentOptions.Center, Ink,
            bold: true);

        TextMeshProUGUI guide = GetOrCreateText(content, "PasswordGuideLabel", font);
        SetAnchors(guide.rectTransform, 0f, 0.52f, 1f, 0.62f);
        ConfigureLabel(guide, FieldFontSize, TextAlignmentOptions.Center, Ink);

        // 명세 v3: 약 640~670×76~86px, 자물쇠는 필드 안쪽에.
        CreateInput(content, "PasswordInput", font, out Image passwordBackground,
            withLock: true);
        SetAnchors(passwordBackground.rectTransform, 0.03f, 0.30f, 0.97f, 0.46f);

        // 명세 v3: 각 약 285~310×72~82px, 35~45px 간격, 확인에 빨간 밑줄.
        Button cancel = CreateWoodButton(content, "PasswordCancelButton",
            "PasswordCancelLabel", font);
        SetAnchors((RectTransform)cancel.transform, 0.04f, 0.04f, 0.47f, 0.21f);

        Button submit = CreateWoodButton(content, "PasswordSubmitButton",
            "PasswordSubmitLabel", font, withUnderline: true);
        SetAnchors((RectTransform)submit.transform, 0.53f, 0.04f, 0.96f, 0.21f);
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
        // 네 설정 컨트롤이 모두 같은 슬롯 경계를 사용합니다. 입력칸만 자식 폭을 따로
        // 줄이는 이중 계산을 없애 선택기와 입력칸의 오른쪽 끝을 정확히 맞춥니다.
        SetAnchors(controlSlot, CreateControlLeft, bottom, CreateControlRight, top);
    }

    /// <summary>
    /// 명세 v3가 요구하는 "회색 filled 9-slice 입력칸"입니다. 세 화면이 같은 모양을 씁니다.
    /// </summary>
    private static TMP_InputField CreateInput(
        Transform parent, string name, TMP_FontAsset font, out Image background,
        bool withLock = false)
    {
        background = GetOrCreateImage(parent, name, parent);
        background.sprite = LoadBuiltinSprite(BuiltinInputPath);
        background.type = Image.Type.Sliced;
        background.color = FieldFill;

        TMP_InputField input = background.GetComponent<TMP_InputField>()
            ?? background.gameObject.AddComponent<TMP_InputField>();

        // 자물쇠가 들어가는 칸은 글자 시작을 오른쪽으로 밀어 겹치지 않게 합니다.
        float leftPadding = withLock ? 78f : 26f;

        RectTransform area = GetOrCreateRect(background.transform, "TextArea");
        StretchFull(area);
        area.offsetMin = new Vector2(leftPadding, 8f);
        area.offsetMax = new Vector2(-26f, -8f);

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

        if (withLock)
        {
            Image lockIcon = GetOrCreateImage(background.transform, "PasswordLockIcon",
                background.transform);
            lockIcon.sprite = LoadSprite(IconLockPath);
            lockIcon.type = Image.Type.Simple;
            lockIcon.preserveAspect = true;
            lockIcon.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            lockIcon.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            lockIcon.rectTransform.pivot = new Vector2(0f, 0.5f);
            lockIcon.rectTransform.sizeDelta = new Vector2(38f, 38f);
            lockIcon.rectTransform.anchoredPosition = new Vector2(22f, 0f);
        }

        return input;
    }

    private static void CreateErrorBorder(Transform parent, string name)
    {
        Image border = GetOrCreateImage(parent, name, parent);
        border.sprite = LoadBuiltinSprite(BuiltinInputPath);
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

    /// <summary>회색 박스 안에 작은 삼각형 두 개와 가운데 값을 둡니다(명세 v3).</summary>
    private static void CreateSelector(Transform parent, string name, TMP_FontAsset font)
    {
        Image background = GetOrCreateImage(parent, name, parent);
        background.sprite = LoadBuiltinSprite(BuiltinInputPath);
        background.type = Image.Type.Sliced;
        background.color = FieldFill;
        StretchFull(background.rectTransform);

        UIOptionSelector selector = background.GetComponent<UIOptionSelector>()
            ?? background.gameObject.AddComponent<UIOptionSelector>();

        Button previous = GetOrCreateButton(background.transform, "PreviousButton");
        Button next = GetOrCreateButton(background.transform, "NextButton");
        MakeArrow(previous, true);
        MakeArrow(next, false);

        TextMeshProUGUI value = GetOrCreateText(background.transform, "ValueLabel", font);
        SetAnchors(value.rectTransform, 0.18f, 0f, 0.82f, 1f);
        ConfigureLabel(value, ValueFontSize, TextAlignmentOptions.Center, Ink);

        AssignSerialized(selector,
            ("_previousButton", previous),
            ("_nextButton", next),
            ("_valueLabel", value));
    }

    /// <summary>
    /// 선택기 화살표입니다. 박스 밖으로 나오지 않도록 안쪽에 작게 붙입니다(명세 v3).
    /// </summary>
    private static void MakeArrow(Button button, bool pointsLeft)
    {
        Image image = button.GetComponent<Image>();
        image.sprite = LoadBuiltinSprite(BuiltinTrianglePath);
        image.type = Image.Type.Simple;
        image.preserveAspect = true;
        image.color = Ink;
        button.targetGraphic = image;
        button.transition = Selectable.Transition.ColorTint;

        RectTransform rect = (RectTransform)button.transform;
        rect.anchorMin = new Vector2(pointsLeft ? 0f : 1f, 0.5f);
        rect.anchorMax = new Vector2(pointsLeft ? 0f : 1f, 0.5f);
        // 가장자리 pivot으로 회전하면 삼각형의 시각 중심이 위아래로 어긋납니다.
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(42f, 42f);
        rect.anchoredPosition = new Vector2(pointsLeft ? 34f : -34f, 0f);

        // 기본 삼각형은 아래를 향합니다. 좌우로 돌려 씁니다.
        rect.localRotation = Quaternion.Euler(0f, 0f, pointsLeft ? -90f : 90f);
    }

    private static Button CreateWoodButton(
        Transform parent, string buttonName, string labelName, TMP_FontAsset font,
        bool withUnderline = false)
    {
        Button button = GetOrCreateButton(parent, buttonName);
        Image background = button.GetComponent<Image>();
        background.sprite = LoadSprite(ButtonBlankPath);
        background.type = Image.Type.Simple;
        background.preserveAspect = false;
        background.color = Color.white;
        ApplyWoodTransition(button, background, ButtonBlankPath, ButtonHoverPath, ButtonPressedPath);

        TextMeshProUGUI label = GetOrCreateText(button.transform, labelName, font);
        SetAnchors(label.rectTransform, 0.04f, 0.05f, 0.96f, 0.95f);
        ConfigureLabel(label, ButtonFontSize, TextAlignmentOptions.Center, Ink, bold: true);

        // 빨간 크레용 밑줄은 배경에 굽지 않고 따로 둡니다. 그래야 눌림·비활성 상태에서
        // 따로 제어할 수 있습니다(명세 v3).
        Image underline = GetOrCreateImage(button.transform, labelName + "Underline",
            button.transform);
        underline.sprite = LoadBuiltinSprite(BuiltinRoundedPath);
        underline.type = Image.Type.Sliced;
        underline.color = Crayon;
        underline.raycastTarget = false;
        SetAnchors(underline.rectTransform, 0.34f, 0.14f, 0.66f, 0.20f);
        underline.gameObject.SetActive(withUnderline);

        return button;
    }

    /// <summary>정사각 종이 배경 위에 아이콘을 올린 버튼입니다(명세 v3 AC-06).</summary>
    private static Button CreatePaperIconButton(Transform parent, string name, string iconPath)
    {
        Button button = GetOrCreateButton(parent, name);
        Image background = button.GetComponent<Image>();
        background.sprite = LoadBuiltinSprite(BuiltinRoundedPath);
        background.type = Image.Type.Sliced;
        background.color = PaperButton;
        button.targetGraphic = background;
        button.transition = Selectable.Transition.ColorTint;

        Image icon = GetOrCreateImage(button.transform, name + "Icon", button.transform);
        icon.sprite = LoadSprite(iconPath);
        icon.type = Image.Type.Simple;
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        SetAnchors(icon.rectTransform, 0.18f, 0.18f, 0.82f, 0.82f);
        return button;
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

    private static void AddColumnGridLines(Transform parent)
    {
        float x = 0f;
        for (int i = 0; i < ColumnWidths.Length - 1; i++)
        {
            x += ColumnWidths[i];
            CreateVerticalGridLine(parent, $"GridLineV{i + 1}", x, 0f, 1f);
        }
    }

    private static void CreateVerticalGridLine(
        Transform parent, string name, float x, float minY, float maxY)
    {
        Image line = GetOrCreateImage(parent, name, parent);
        line.sprite = null;
        line.color = GridLine;
        line.raycastTarget = false;

        RectTransform rect = line.rectTransform;
        rect.anchorMin = new Vector2(x, minY);
        rect.anchorMax = new Vector2(x, maxY);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(2f, 0f);
    }

    private static void CreateHorizontalGridLine(Transform parent, string name, float y)
    {
        Image line = GetOrCreateImage(parent, name, parent);
        line.sprite = null;
        line.color = GridLine;
        line.raycastTarget = false;

        RectTransform rect = line.rectTransform;
        rect.anchorMin = new Vector2(0f, y);
        rect.anchorMax = new Vector2(1f, y);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(0f, 2f);
    }

    /*==================== 정리와 헬퍼 ====================*/

    /// <summary>
    /// 옛 자식을 지웁니다. 화면 루트에서는 창만, 창 안에서는 Content 만 남깁니다.
    /// 두 단계로 지우는 이유는, 이전 판이 라벨을 창 바로 아래에 만들었기 때문입니다 —
    /// 루트만 정리하면 창 안의 옛 라벨이 살아남아 다시 이름이 겹칩니다.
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
        bool truncate = false, bool bold = false)
    {
        label.fontSize = fontSize;
        // 명세 v3: Auto Size는 끕니다. 부모 Rect가 작을 때 글자가 작아져 목표보다 얇아집니다.
        label.enableAutoSizing = false;
        label.alignment = alignment;
        label.color = color;
        label.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        label.raycastTarget = false;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = truncate
            ? TextOverflowModes.Ellipsis
            : TextOverflowModes.Overflow;
    }

    /// <summary>
    /// 스프라이트를 읽습니다. 투명 여백을 잘라 둔 것은 Multiple 모드라
    /// <c>LoadAssetAtPath</c>가 null 을 돌려주므로 서브 에셋에서 찾습니다.
    /// </summary>
    private static Sprite LoadSprite(string path)
    {
        Sprite direct = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (direct != null)
            return direct;

        Sprite sub = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault();
        return sub ?? throw new InvalidOperationException(
            $"Sprite 임포트에 실패했습니다: {path}");
    }

    private static Sprite LoadBuiltinSprite(string path) =>
        AssetDatabase.GetBuiltinExtraResource<Sprite>(path)
            ?? throw new InvalidOperationException($"기본 UI 스프라이트를 찾지 못했습니다: {path}");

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

    private static Transform FindOptional(Transform root, string name)
    {
        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child.name == name)
                return child;
        }

        return null;
    }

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
        rect.localRotation = Quaternion.identity;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    /// <summary>부모 가운데에 고정 크기로 둡니다(아이콘·상태 pill처럼 크기가 정해진 것).</summary>
    private static void CenterWithSize(RectTransform rect, float width, float height)
    {
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(width, height);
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
