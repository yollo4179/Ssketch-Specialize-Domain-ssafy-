#if UNITY_EDITOR
using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>참고 스크린샷을 바탕으로 StartScene 메인 화면의 시각 구성을 적용합니다.</summary>
public static class MainPageUIBuilder
{
    private const string ScenePath = "Assets/Game/App/Scenes/StartScene.unity";
    private const string BackgroundPath =
        "Assets/Game/UI/StartScene/Textures/MainPage/back_ground.png";
    private const string SelectMenuPath =
        "Assets/Game/UI/StartScene/Textures/MainPage/select.png";
    private const string LogoDogPath =
        "Assets/Game/UI/StartScene/Textures/MainPage/Logo_dog_v2.png";
    private const string HostSignPath =
        "Assets/Game/UI/StartScene/Textures/MainPage/select_host.png";
    private const string EnterSignPath =
        "Assets/Game/UI/StartScene/Textures/MainPage/select_enter.png";
    private const string ConfigSignPath =
        "Assets/Game/UI/StartScene/Textures/MainPage/select_config.png";
    private const string NicknameSignPath =
        "Assets/Game/UI/StartScene/Textures/MainPage/select_nickname_v2.png";
    private const string WelcomeSignPath =
        "Assets/Game/UI/StartScene/Textures/MainPage/select_nickname_blank_v3.png";
    private const string ExitSignPath =
        "Assets/Game/UI/StartScene/Textures/MainPage/select_exit.png";
    private const string NicknamePrefabPath =
        "Assets/Game/UI/Prefabs/UI_NicknameConnect.prefab";

    private static readonly Color Parchment = Hex("F3E4C3");
    private static readonly Color PaperLight = Hex("FFF8E8");
    private static readonly Color Ink = Hex("27313B");
    private static readonly Color Wood = Hex("8A5634");
    private static readonly Color Sage = Hex("6F8B68");
    private static readonly Color Coral = Hex("D96B57");
    /// <summary>간판 기둥이 서는 x 좌표(기준 해상도 1920 기준, 화면 왼쪽 끝에서부터).
    /// 간판 폭이 470 이라 좌우로 ±235 를 차지합니다.</summary>
    private const float MenuPanelX = 430f;

    private static readonly Color GeneratedWoodToneCorrection =
        new Color(0.946f, 1.062f, 1.49f, 1f);

    [MenuItem("Tools/UI/Build Main Page V2")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[MainPageUI] Play Mode를 종료한 뒤 실행해 주세요.");
            return;
        }

        ConfigureTextureImporter(BackgroundPath, false);
        ConfigureTextureImporter(SelectMenuPath, true);
        ConfigureTextureImporter(LogoDogPath, true);
        ConfigureTextureImporter(HostSignPath, true);
        ConfigureTextureImporter(EnterSignPath, true);
        ConfigureTextureImporter(ConfigSignPath, true);
        ConfigureTextureImporter(NicknameSignPath, true);
        ConfigureTextureImporter(WelcomeSignPath, true);
        ConfigureTextureImporter(ExitSignPath, true);
        ConfigureNicknamePrefab();

        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        bool openedHere = !scene.IsValid() || !scene.isLoaded;
        if (openedHere)
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);

        try
        {
            UI_StartBG view = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<UI_StartBG>(true))
                .FirstOrDefault()
                ?? throw new InvalidOperationException("StartScene에서 UI_StartBG를 찾지 못했습니다.");

            Canvas canvas = view.GetComponentInParent<Canvas>();
            ConfigureCanvas(canvas);
            ConfigureBackground(view);
            TMP_FontAsset font = view.GetComponentInChildren<TextMeshProUGUI>(true)?.font;
            ConfigureTitle(view.transform);
            ConfigureMenu(view.transform, font);
            ConfigureWelcome(view.transform, font);
            RemoveLegacySketchbookText(view.transform);
            ConfigureNickname(view.transform, font);
            SendBackdropToBack(view.transform);

            EditorUtility.SetDirty(view);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[MainPageUI] StartScene 메인페이지 V2 적용 완료.");
        }
        finally
        {
            if (openedHere && scene.IsValid() && scene.isLoaded)
                EditorSceneManager.CloseScene(scene, true);
        }
    }

    private static void ConfigureTextureImporter(string path, bool hasTransparency)
    {
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter
            ?? throw new InvalidOperationException($"UI 이미지를 찾지 못했습니다: {path}");
        bool changed = importer.textureType != TextureImporterType.Sprite
            || importer.spriteImportMode != SpriteImportMode.Single
            || importer.maxTextureSize != 2048
            || importer.alphaIsTransparency != hasTransparency;
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = hasTransparency;
        importer.maxTextureSize = 2048;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
        if (changed) importer.SaveAndReimport();
    }

    private static void ConfigureCanvas(Canvas canvas)
    {
        if (canvas == null) throw new InvalidOperationException("StartScene Canvas를 찾지 못했습니다.");
        CanvasScaler scaler = canvas.GetComponent<CanvasScaler>() ?? canvas.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        EditorUtility.SetDirty(scaler);
    }

    private static void ConfigureBackground(UI_StartBG view)
    {
        Sprite background = AssetDatabase.LoadAssetAtPath<Sprite>(BackgroundPath)
            ?? throw new InvalidOperationException("메인페이지 배경 Sprite 임포트에 실패했습니다.");

        // UI_StartBG 는 모든 UI 의 부모라 크기를 건드릴 수 없다. 그래서 배경 이미지를
        // 자식으로 내리고, 뷰 자신은 레터박스 자리를 메우는 단색으로만 남긴다.
        Image backdrop = view.GetComponent<Image>() ?? view.gameObject.AddComponent<Image>();
        backdrop.sprite = null;
        backdrop.color = Ink;
        backdrop.raycastTarget = false;

        Image image = GetOrCreateImage(view.transform, "MainPageBackdrop");
        image.sprite = background;
        image.type = Image.Type.Simple;
        image.preserveAspect = false;
        image.color = Color.white;
        image.raycastTarget = false;
        image.transform.SetAsFirstSibling();

        // 전체 스트레치는 16:9 가 아닌 화면에서 그림을 찌그러뜨린다. EnvelopeParent 는
        // 비율을 지키면서 화면을 덮고, 남는 쪽을 잘라낸다.
        SetRect(image.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1920f, 1080f));
        AspectRatioFitter fitter = image.GetComponent<AspectRatioFitter>()
            ?? image.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fitter.aspectRatio = background.rect.width / background.rect.height;
    }

    /// <summary>배경을 항상 맨 아래(0번)로 내립니다.
    /// uGUI는 <b>뒤 형제가 위에 그려지므로</b> 배경은 반드시 0번이어야 합니다.
    /// 개별 Configure 가 각자 SetSiblingIndex 를 호출하다 서로 밀어내는 일이 있어,
    /// 배치가 모두 끝난 뒤 여기서 한 번에 확정합니다.</summary>
    private static void SendBackdropToBack(Transform root)
    {
        Transform backdrop = root.Find("MainPageBackdrop");
        if (backdrop == null)
            throw new InvalidOperationException("MainPageBackdrop 를 찾지 못했습니다.");
        backdrop.SetAsFirstSibling();
    }

    private static void ConfigureTitle(Transform root)
    {
        foreach (string oldName in new[]
                 { "MainPageTitlePaper", "MainPageTitleUnderline", "MainPageTitle", "MainPageSubtitle" })
        {
            Transform old = root.Find(oldName);
            if (old != null) old.gameObject.SetActive(false);
        }

        Image logo = GetOrCreateImage(root, "MainPageLogoDog");
        // 원본 2172×724 = 3:1. 박스도 3:1 로 맞춰야 preserveAspect 가 여백을 안 만든다.
        // 세로 290 이 상한이다. 로고 위끝(y 1060)에서 맨 위 간판이 실제로 보이기
        // 시작하는 지점(y 752)까지 308 뿐이고, 더 키우면 로고가 간판을 덮는다.
        // (간판 원본은 위쪽 15.2% 가 투명이라 박스 상단 775 보다 아래에서 보이기 시작한다.)
        SetRect(logo.rectTransform, new Vector2(0, 1), new Vector2(0, 1),
            new Vector2(0, 1), new Vector2(30, -20), new Vector2(870, 290));
        logo.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(LogoDogPath)
            ?? throw new InvalidOperationException("Logo_dog.png Sprite 임포트에 실패했습니다.");
        logo.type = Image.Type.Simple;
        logo.preserveAspect = true;
        logo.color = Color.white;
        logo.raycastTarget = false;
        // 0번은 배경(MainPageBackdrop) 자리다. 로고가 0번을 차지하면 배경이 로고 위에
        // 그려져 로고가 사라진다 — 실제로 그렇게 깨졌다. 순서는 SendBackdropToBack 가 확정한다.
        logo.transform.SetSiblingIndex(1);

        // 창을 줄이면 캔버스 스케일이 함께 내려가 로고가 읽히지 않는다. 피벗이 좌상단이라
        // 커져도 화면 밖으로 밀리지 않는다. 값은 여기서 명시한다 — 컴포넌트 기본값에
        // 맡기면 이미 붙어 있는 씬의 값이 갱신되지 않는다.
        MinCanvasScaleGuard guard = logo.GetComponent<MinCanvasScaleGuard>()
            ?? logo.gameObject.AddComponent<MinCanvasScaleGuard>();
        SerializedObject guardObject = new SerializedObject(guard);
        guardObject.FindProperty("_minEffectiveScale").floatValue = 0.85f;
        // 기준 크기를 290 까지 키운 뒤로는 보정 여지가 거의 없다 — 1.02 를 넘기면
        // 작은 창에서 로고가 간판을 덮는다. 대신 작은 화면에서도 로고가 화면 높이의
        // 27% 를 차지해 보정 없이도 충분히 읽힌다.
        guardObject.FindProperty("_maxCompensation").floatValue = 1.02f;
        guardObject.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void ConfigureMenu(Transform root, TMP_FontAsset font)
    {
        RectTransform menu = FindRequired(root, "MenuPanel").GetComponent<RectTransform>();
        SetRect(menu, new Vector2(0, 0.5f), new Vector2(0, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(MenuPanelX, -55), new Vector2(520, 680));
        Image menuImage = menu.GetComponent<Image>();
        menuImage.sprite = null;
        menuImage.color = Color.clear;
        menuImage.raycastTarget = false;

        Image selectMenu = GetOrCreateImage(root, "MainPageSelectMenu");
        SetRect(selectMenu.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(MenuPanelX, -35), new Vector2(520, 780));
        selectMenu.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(SelectMenuPath)
            ?? throw new InvalidOperationException("select.png Sprite 임포트에 실패했습니다.");
        selectMenu.type = Image.Type.Simple;
        selectMenu.preserveAspect = true;
        selectMenu.color = Color.white;
        selectMenu.raycastTarget = false;
        selectMenu.gameObject.SetActive(false);

        Transform oldEasel = root.Find("MainPageMenuEasel");
        if (oldEasel != null) oldEasel.gameObject.SetActive(false);

        Transform oldShadow = root.Find("MainPageMenuShadow");
        if (oldShadow != null) oldShadow.gameObject.SetActive(false);

        Image postShadow = GetOrCreateImage(menu, "MenuPostShadow");
        SetRect(postShadow.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(10f, -5f), new Vector2(68f, 440f));
        postShadow.sprite = null;
        postShadow.color = new Color(0.20f, 0.10f, 0.045f, 0.42f);
        postShadow.raycastTarget = false;
        postShadow.transform.SetAsFirstSibling();

        Image post = GetOrCreateImage(menu, "MenuPost");
        SetRect(post.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(62f, 430f));
        post.sprite = null;
        post.color = Wood;
        post.raycastTarget = false;
        post.transform.SetSiblingIndex(1);

        Image postHighlight = GetOrCreateImage(post.transform, "MenuPostHighlight");
        SetRect(postHighlight.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f),
            new Vector2(0f, 0.5f), new Vector2(7f, 0f), new Vector2(8f, -8f));
        postHighlight.sprite = null;
        postHighlight.color = new Color(1f, 0.76f, 0.42f, 0.24f);
        postHighlight.raycastTarget = false;

        TextMeshProUGUI header = GetOrCreateText(menu, "MenuHeader", font);
        header.gameObject.SetActive(false);

        Transform nickname = FindRequired(root, "NicknameButton");
        nickname.SetParent(menu, false);

        Button makers = GetOrCreateButton(menu, "MakersButton");
        Transform randomJoin = FindRequired(menu, "RandomJoinButton");
        randomJoin.gameObject.SetActive(false);
        makers.gameObject.SetActive(false);

        ConfigureSignButton(FindRequired(menu, "CreateRoomButton"), HostSignPath,
            new Vector2(4f, 212f), 0.8f);
        ConfigureSignButton(FindRequired(menu, "JoinRoomButton"), EnterSignPath,
            new Vector2(-7f, 106f), -0.7f);
        ConfigureSignButton(FindRequired(menu, "SettingsButton"), ConfigSignPath,
            new Vector2(3f, 0f), 0.65f);
        ConfigureSignButton(nickname, NicknameSignPath,
            new Vector2(-6f, -106f), -0.6f);
        nickname.GetComponent<Image>().color = GeneratedWoodToneCorrection;
        ConfigureSignButton(FindRequired(menu, "ExitButton"), ExitSignPath,
            new Vector2(2f, -212f), 0.55f);

        Transform oldNicknamePatch = nickname.Find("NicknamePaperLabel");
        if (oldNicknamePatch != null) oldNicknamePatch.gameObject.SetActive(false);
        TextMeshProUGUI nicknameLabel = nickname.GetComponentInChildren<TextMeshProUGUI>(true);
        if (nicknameLabel != null)
        {
            nicknameLabel.transform.SetParent(nickname, false);
            nicknameLabel.gameObject.SetActive(false);
        }
    }

    private static void ConfigureSignButton(Transform buttonTransform, string spritePath,
        Vector2 position, float angle)
    {
        buttonTransform.gameObject.SetActive(true);
        RectTransform rect = buttonTransform.GetComponent<RectTransform>();
        SetRect(rect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), position, new Vector2(470f, 176f));
        rect.localRotation = Quaternion.Euler(0f, 0f, angle);

        Image image = buttonTransform.GetComponent<Image>();
        image.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath)
            ?? throw new InvalidOperationException($"메뉴 표지판 Sprite 임포트에 실패했습니다: {spritePath}");
        image.type = Image.Type.Simple;
        image.preserveAspect = true;
        image.color = Color.white;
        image.raycastTarget = true;

        // 색만으로는 호버가 안 보인다. 간판 나무색이 이미 밝아(평균 RGB 222/164/92)
        // 1.08 을 곱해도 붉은 채널이 0.87 → 0.94 로 바뀌는 정도다. 밑색을 보정해 둔
        // 닉네임 간판만 상대적으로 변화가 커서 그 버튼에만 호버가 걸린 것처럼 보였다.
        // 크기 변화는 클램프되지 않아 어느 간판에서나 똑같이 읽힌다.
        if (buttonTransform.GetComponent<SignHoverPop>() == null)
            buttonTransform.gameObject.AddComponent<SignHoverPop>();

        Button button = buttonTransform.GetComponent<Button>();
        button.targetGraphic = image;
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.08f, 1.06f, 1.02f, 1f);
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = new Color(0.82f, 0.76f, 0.68f, 1f);
        button.colors = colors;

        foreach (TextMeshProUGUI label in buttonTransform.GetComponentsInChildren<TextMeshProUGUI>(true))
            label.gameObject.SetActive(false);
        Transform accent = buttonTransform.Find("BrushAccent");
        if (accent != null) accent.gameObject.SetActive(false);
    }

    private static void ConfigureWelcome(Transform root, TMP_FontAsset font)
    {
        RectTransform welcome = FindRequired(root, "WelcomeBox").GetComponent<RectTransform>();
        SetRect(welcome, new Vector2(0, 0), new Vector2(0, 0),
            new Vector2(0, 0), new Vector2(28, 18), new Vector2(350, 112));
        Image image = welcome.GetComponent<Image>();
        image.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(WelcomeSignPath)
            ?? throw new InvalidOperationException("하단 환영 표지판 Sprite 임포트에 실패했습니다.");
        image.type = Image.Type.Simple;
        image.preserveAspect = true;
        image.color = GeneratedWoodToneCorrection;
        image.raycastTarget = false;
        TextMeshProUGUI label = FindRequired(welcome, "WelcomeLabel")
            .GetComponent<TextMeshProUGUI>();
        label.font = font;
        SetRect(label.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(270, 62));
        label.fontSize = 21;
        label.fontStyle = FontStyles.Bold;
        label.color = new Color(0.16f, 0.075f, 0.025f, 1f);
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
    }

    private static void RemoveLegacySketchbookText(Transform root)
    {
        foreach (string name in new[] { "SketchbookPrompt", "SketchbookNote", "MainPageVersion" })
        {
            Transform target = root.Find(name);
            if (target != null) UnityEngine.Object.DestroyImmediate(target.gameObject);
        }
    }

    private static void ConfigureNickname(Transform root, TMP_FontAsset font)
    {
        Transform panel = FindRequired(root, "NicknamePanel");
        ConfigureNicknamePanel(panel, font);
    }

    private static void ConfigureNicknamePrefab()
    {
        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(NicknamePrefabPath);
        try
        {
            TMP_FontAsset font = prefabRoot.GetComponentInChildren<TextMeshProUGUI>(true)?.font;
            ConfigureNicknamePanel(prefabRoot.transform, font);
            PrefabUtility.SaveAsPrefabAsset(prefabRoot, NicknamePrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }
    }

    private static void ConfigureNicknamePanel(Transform panel, TMP_FontAsset font)
    {
        Image overlay = panel.GetComponent<Image>();
        overlay.sprite = null;
        overlay.color = new Color(0.12f, 0.075f, 0.045f, 0.52f);
        overlay.raycastTarget = true;

        RectTransform card = FindRequired(panel, "LoginCard").GetComponent<RectTransform>();
        SetRect(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640, 400));
        card.localRotation = Quaternion.Euler(0f, 0f, 0.35f);

        Image shadow = GetOrCreateImage(panel, "NicknameCardShadow");
        SetRect(shadow.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(13f, -15f), new Vector2(674f, 434f));
        shadow.sprite = null;
        shadow.color = new Color(0.13f, 0.075f, 0.035f, 0.35f);
        shadow.raycastTarget = false;
        shadow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -1.1f);

        Image woodBacking = GetOrCreateImage(panel, "NicknameWoodBacking");
        SetRect(woodBacking.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(670f, 430f));
        woodBacking.sprite = null;
        woodBacking.color = Wood;
        woodBacking.raycastTarget = false;
        woodBacking.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -0.8f);

        shadow.transform.SetSiblingIndex(0);
        woodBacking.transform.SetSiblingIndex(1);
        card.SetSiblingIndex(2);

        Image cardImage = card.GetComponent<Image>();
        cardImage.sprite = null;
        cardImage.color = Parchment;
        cardImage.raycastTarget = true;

        Image paperInset = GetOrCreateImage(card, "NicknamePaperInset");
        Stretch(paperInset.rectTransform, 13f, 13f);
        paperInset.sprite = null;
        paperInset.color = new Color(PaperLight.r, PaperLight.g, PaperLight.b, 0.72f);
        paperInset.raycastTarget = false;
        paperInset.transform.SetAsFirstSibling();

        Image titleBoard = GetOrCreateImage(card, "NicknameTitleBoard");
        SetRect(titleBoard.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, 157f), new Vector2(380f, 58f));
        titleBoard.sprite = null;
        titleBoard.color = Wood;
        titleBoard.raycastTarget = false;
        titleBoard.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -1.2f);

        TextMeshProUGUI title = GetOrCreateText(titleBoard.transform, "NicknameCardTitle", font);
        Stretch(title.rectTransform, 8f, 4f);
        title.text = "닉네임 설정";
        title.fontSize = 29f;
        title.fontStyle = FontStyles.Bold;
        title.color = PaperLight;
        title.alignment = TextAlignmentOptions.Center;
        title.raycastTarget = false;

        ConfigurePaperTape(card, "NicknameTapeLeft", new Vector2(-260f, 166f), 16f);
        ConfigurePaperTape(card, "NicknameTapeRight", new Vector2(260f, 166f), -14f);

        foreach (TextMeshProUGUI text in card.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            text.font = font;
            text.color = Ink;
        }
        title.color = PaperLight;

        TextMeshProUGUI guide = FindRequired(card, "NicknameGuideLabel").GetComponent<TextMeshProUGUI>();
        SetRect(guide.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, 96f), new Vector2(540f, 42f));
        guide.fontSize = 21f;
        guide.fontStyle = FontStyles.Bold;
        guide.alignment = TextAlignmentOptions.Center;

        foreach (TMP_InputField input in card.GetComponentsInChildren<TMP_InputField>(true))
        {
            SetRect(input.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(0f, 34f), new Vector2(500f, 66f));
            Image inputImage = input.GetComponent<Image>();
            if (inputImage != null)
            {
                inputImage.sprite = null;
                inputImage.color = new Color(PaperLight.r, PaperLight.g, PaperLight.b, 0.98f);
                inputImage.raycastTarget = true;
                Outline inputOutline = GetOrAddOutline(input.gameObject);
                inputOutline.effectColor = new Color(Wood.r, Wood.g, Wood.b, 0.72f);
                inputOutline.effectDistance = new Vector2(2f, -2f);
            }
            if (input.textComponent != null) input.textComponent.color = Ink;
            if (input.placeholder is TextMeshProUGUI placeholder)
                placeholder.color = new Color(Ink.r, Ink.g, Ink.b, 0.58f);
        }

        TintButton(card, "ConnectButton", Coral, PaperLight);
        TintButton(card, "CancelButton", Sage, PaperLight);

        RectTransform connect = FindRequired(card, "ConnectButton").GetComponent<RectTransform>();
        SetRect(connect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(-116f, -61f), new Vector2(210f, 62f));
        connect.localRotation = Quaternion.Euler(0f, 0f, 0.8f);
        RectTransform cancel = FindRequired(card, "CancelButton").GetComponent<RectTransform>();
        SetRect(cancel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(116f, -61f), new Vector2(210f, 62f));
        cancel.localRotation = Quaternion.Euler(0f, 0f, -0.7f);

        TextMeshProUGUI status = FindRequired(card, "StatusLabel").GetComponent<TextMeshProUGUI>();
        SetRect(status.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, -132f), new Vector2(540f, 40f));
        status.fontSize = 18f;
        status.color = Coral;
        status.alignment = TextAlignmentOptions.Center;
    }

    private static void TintButton(Transform root, string name, Color background, Color foreground)
    {
        Transform target = FindRequired(root, name);
        Image image = target.GetComponent<Image>();
        image.sprite = null;
        image.color = background;
        Outline outline = GetOrAddOutline(target.gameObject);
        outline.effectColor = new Color(0.23f, 0.12f, 0.06f, 0.72f);
        outline.effectDistance = new Vector2(2f, -2f);
        Button button = target.GetComponent<Button>();
        if (button != null)
        {
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = new Color(0.78f, 0.78f, 0.78f, 1f);
            colors.disabledColor = new Color(0.65f, 0.65f, 0.65f, 0.65f);
            colors.colorMultiplier = 1f;
            button.transition = Selectable.Transition.ColorTint;
            button.colors = colors;
        }
        TextMeshProUGUI label = target.GetComponentInChildren<TextMeshProUGUI>(true);
        if (label != null)
        {
            label.color = foreground;
            label.fontStyle = FontStyles.Bold;
            label.fontSize = 23f;
        }
    }

    private static void ConfigurePaperTape(Transform parent, string name, Vector2 position, float angle)
    {
        Image tape = GetOrCreateImage(parent, name);
        SetRect(tape.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), position, new Vector2(78f, 25f));
        tape.sprite = null;
        tape.color = new Color(0.83f, 0.79f, 0.55f, 0.75f);
        tape.raycastTarget = false;
        tape.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
    }

    private static Outline GetOrAddOutline(GameObject target)
    {
        Outline outline = target.GetComponent<Outline>();
        return outline != null ? outline : target.AddComponent<Outline>();
    }

    private static Image GetOrCreateImage(Transform parent, string name)
    {
        Transform existing = parent.Find(name);
        GameObject target = existing != null ? existing.gameObject :
            new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        target.transform.SetParent(parent, false);
        return target.GetComponent<Image>();
    }

    private static Button GetOrCreateButton(Transform parent, string name)
    {
        Transform existing = parent.Find(name);
        GameObject target = existing != null ? existing.gameObject :
            new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        target.transform.SetParent(parent, false);
        return target.GetComponent<Button>();
    }

    private static TextMeshProUGUI GetOrCreateText(Transform parent, string name, TMP_FontAsset font)
    {
        Transform existing = parent.Find(name);
        GameObject target = existing != null ? existing.gameObject :
            new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        target.transform.SetParent(parent, false);
        TextMeshProUGUI text = target.GetComponent<TextMeshProUGUI>();
        text.font = font;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        return text;
    }

    private static Transform FindRequired(Transform root, string name)
    {
        Transform result = root.GetComponentsInChildren<Transform>(true)
            .FirstOrDefault(child => child.name == name);
        return result != null ? result :
            throw new InvalidOperationException($"UI 자식을 찾지 못했습니다: {name}");
    }

    private static void SetRect(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 pivot, Vector2 position, Vector2 size)
    {
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        rect.localScale = Vector3.one;
        rect.localRotation = Quaternion.identity;
    }

    private static void Stretch(RectTransform rect, float horizontal, float vertical)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(-horizontal * 2f, -vertical * 2f);
    }

    private static Color Hex(string value)
    {
        if (!ColorUtility.TryParseHtmlString("#" + value, out Color color))
            throw new ArgumentException($"잘못된 색상 값: {value}");
        return color;
    }
}
#endif
