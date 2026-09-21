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
    // v2 / blank_v3 은 나머지 네 간판과 나무색이 달랐다(#E8973A 대 #DEA35C).
    // Unity 정점 색은 Color32 라 1.0 을 넘는 배율이 클램프되고, 파랑을 59 → 92 로
    // 올리는 보정은 곱셈으로 불가능하다. 그래서 색을 에셋 자체에 구워 두었다.
    private const string NicknameSignPath =
        "Assets/Game/UI/StartScene/Textures/MainPage/select_nickname_v3.png";
    private const string WelcomeSignPath =
        "Assets/Game/UI/StartScene/Textures/MainPage/select_blank_v4.png";
    private const string ExitSignPath =
        "Assets/Game/UI/StartScene/Textures/MainPage/select_exit.png";
    private const string OnlineSignPath =
        "Assets/Game/UI/StartScene/Textures/MainPage/select_online.png";
    private const string MakersSignPath =
        "Assets/Game/UI/StartScene/Textures/MainPage/select_maker.png";
    private const string NicknamePrefabPath =
        "Assets/Game/UI/Prefabs/UI_NicknameConnect.prefab";

    // 밤 스킨. 낮 그림과 같은 해상도라 배치를 그대로 두고 그림만 갈아 끼웁니다
    // (MainPageSkin). 닉네임 간판은 밤 세트에 없어 낮 것을 어둡게 눌러 씁니다.
    private const string NightFolder = "Assets/Game/UI/StartScene/Textures/MainPage/Night/";
    private const string NightBackgroundPath = NightFolder + "night_background.png";
    private const string NightLogoPath = NightFolder + "night_logo.png";
    private const string NightHostSignPath = NightFolder + "night_host.png";
    private const string NightEnterSignPath = NightFolder + "night_enter.png";
    private const string NightOnlineSignPath = NightFolder + "night_online.png";
    private const string NightConfigSignPath = NightFolder + "night_config.png";
    private const string NightMakersSignPath = NightFolder + "night_maker.png";
    private const string NightExitSignPath = NightFolder + "night_exit.png";

    /// <summary>밤에 낮 그림을 눌러 쓰는 색입니다(밤 전용 그림이 없는 것들).</summary>
    private static readonly Color NightPaperTint = Hex("A7A3B4");

    /// <summary>
    /// 닉네임 간판이 밤에 쓰는 색입니다. 다른 간판과 나무색이 같아지도록 맞춘 값입니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>기준은 나무색입니다.</b> 그림 전체의 평균으로 맞추면 안 됩니다 — 간판마다 글자
    /// 수와 획 굵기가 달라 어두운 잉크가 차지하는 넓이가 다르고, 그만큼 평균이 흔들립니다.
    /// </para>
    /// <para>
    /// 밤 간판 여섯 장(host/enter/config/exit/maker/online)의 나무색 중앙값은
    /// rgb(217, 139, 77)이고 이 간판의 낮 나무색은 rgb(225, 165, 92)이라 배율이 아래
    /// 값입니다. 공용 <see cref="NightPaperTint"/>(A7A3B4)를 그대로 쓰면 밝기가 밤 간판의
    /// <b>73%</b>에 그치고 파랑이 가장 높아 차갑게 틀어집니다 — 밤 화면에서 이 간판만
    /// 어둡게 죽어 보이던 원인입니다.
    /// </para>
    /// <para>
    /// 그 계산값 (0.9644, 0.8434, 0.8406) 에 <b>0.95를 한 번 더 곱했습니다.</b> 나무색을
    /// 정확히 맞춰 놓아도 이 간판만 떠 보이는데, 원인이 밝기가 아니라 <b>대비</b>이기
    /// 때문입니다 — 밤 간판 여섯 장은 그을음과 그늘이 그림에 구워져 있어 어두운 부분이
    /// 있고, 이 간판은 그게 없어 균일합니다. 실제 화면에서 재면 어두운 쪽(하위 10퍼센타일)이
    /// 다른 간판보다 11퍼센트 밝고 밝은 쪽(상위 10퍼센타일)은 3퍼센트 어둡습니다.
    /// 곱셈 색으로는 대비를 만들 수 없으므로 전체를 조금 낮춰 맞췄습니다.
    /// </para>
    /// <para>
    /// 환영 상자는 낮 그림이 달라 같은 배율이 맞지 않으므로 공용 값을 그대로 씁니다.
    /// </para>
    /// </remarks>
    private static readonly Color NicknameNightTint = new Color(0.9162f, 0.8012f, 0.7986f, 1f);

    private static readonly Color Parchment = Hex("F3E4C3");
    private static readonly Color PaperLight = Hex("FFF8E8");
    private static readonly Color Ink = Hex("27313B");
    private static readonly Color Wood = Hex("8A5634");
    private static readonly Color Sage = Hex("6F8B68");
    private static readonly Color Coral = Hex("D96B57");
    /// <summary>간판 기둥이 서는 x 좌표(기준 해상도 1920 기준, 화면 왼쪽 끝에서부터).
    /// 간판 폭이 470 이라 좌우로 ±235 를 차지합니다.</summary>
    private const float MenuPanelX = 430f;

    /// <summary>간판 기둥의 세로 중심(화면 중앙 기준)입니다.
    /// 일곱 장이던 시절에는 맨 위 간판이 로고를 덮지 않도록 -85 까지 내려야 했습니다.
    /// 다섯 장으로 줄면서 여유가 생겨 -60 으로 올렸습니다.</summary>
    private const float MenuPanelY = -60f;

    /// <summary>간판 사이 간격(px)입니다. 다섯 장이 로고와 환영 상자 사이에 넉넉히
    /// 들어가는 값. 일곱 장일 때는 92 까지 좁혀야 했습니다.</summary>
    private const float SignSpacing = 112f;

    /// <summary>낮 로고 상자입니다. 낮 그림(2172×724)이 3:1 이라 그대로 채웁니다.</summary>
    private static readonly Vector2 LogoDaySize = new Vector2(750f, 250f);
    private static readonly Vector2 LogoDayPosition = new Vector2(30f, -20f);

    /// <summary>
    /// 밤 로고 상자입니다. 밤 그림(1991×789 = 2.523:1)은 낮 그림의 밤 버전이 아니라
    /// 따로 그린 그림이라 종이 안 글자 위치가 다릅니다. 같은 상자에 넣으면 토글할 때
    /// 글자가 튀므로, <b>대문자 "S" 가 낮과 같은 자리·같은 높이에 앉도록</b> 상자를
    /// 따로 계산했습니다. 두 그림에서 잰 값은 이렇습니다(캔버스 비율):
    /// 낮 S 왼쪽 0.1432 · 위 0.1837 · 높이 0.6740,
    /// 밤 S 왼쪽 0.1261 · 위 0.1483 · 높이 0.6946.
    /// 글자 간격까지 같아지지는 않습니다 — 원화가 다르므로 "ketch" 는 조금 어긋납니다.
    /// </summary>
    private static readonly Vector2 LogoNightSize = new Vector2(728f, 243f);
    private static readonly Vector2 LogoNightPosition = new Vector2(60f, -30f);

    [MenuItem("Tools/UI/Build Main Page V2")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            LogPrinter.LogWarning("[MainPageUI] Play Mode를 종료한 뒤 실행해 주세요.");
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
        ConfigureTextureImporter(OnlineSignPath, true);
        ConfigureTextureImporter(MakersSignPath, true);
        ConfigureTextureImporter(NightBackgroundPath, false);
        ConfigureTextureImporter(NightLogoPath, true);
        ConfigureTextureImporter(NightHostSignPath, true);
        ConfigureTextureImporter(NightEnterSignPath, true);
        ConfigureTextureImporter(NightOnlineSignPath, true);
        ConfigureTextureImporter(NightConfigSignPath, true);
        ConfigureTextureImporter(NightMakersSignPath, true);
        ConfigureTextureImporter(NightExitSignPath, true);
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
            ConfigureCredits(view.transform, font);
            ConfigureSkin(view);
            SendBackdropToBack(view.transform);

            EditorUtility.SetDirty(view);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            LogPrinter.Log(LogTag.MainPageUI, "[MainPageUI] StartScene 메인페이지 V2 적용 완료.");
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

        // 낮/밤 클릭 영역은 배경 바로 위(1번)다. 간판·팝업보다 아래여야 그것들을 누를 때
        // 스킨이 같이 바뀌지 않는다 — uGUI 는 맨 위 그래픽이 클릭을 먼저 먹는다.
        Transform toggleArea = root.Find("SkinToggleArea");
        if (toggleArea == null)
            throw new InvalidOperationException("SkinToggleArea 를 찾지 못했습니다.");
        toggleArea.SetSiblingIndex(1);

        // 페이드 판은 거꾸로 맨 위다. 닉네임 카드·제작진 판보다 위에 있어야 전환할 때
        // 화면 전체가 함께 어두워진다.
        Transform fade = root.Find("SkinFadeOverlay");
        if (fade == null)
            throw new InvalidOperationException("SkinFadeOverlay 를 찾지 못했습니다.");
        fade.SetAsLastSibling();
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
        // 박스는 3:1 이다. 낮 그림(2172×724)에 맞춘 값이고, 로고는 낮·밤이 같은 그림이라
        // 여기만 맞으면 된다. 밤 전용 로고를 넣게 되면 그 그림도 캔버스가 3:1 이어야
        // 한다 — preserveAspect 는 피벗(좌상단) 기준으로 밀기 때문에, 비율이 다르면
        // 폭만 줄어들면서 그림이 왼쪽으로 붙는다.
        //
        // 세로는 290 이었다가 250 으로 줄였다. 290 일 때 로고 아래끝(y 301)과 맨 위
        // 간판이 보이기 시작하는 지점(y 288) 사이가 13px 뿐이라 거의 붙어 보였다.
        // 250 이면 그 틈이 53px 이 된다. (간판 원본은 위쪽 15.2% 가 투명이라 박스
        // 상단보다 아래에서 보이기 시작한다.)
        SetRect(logo.rectTransform, new Vector2(0, 1), new Vector2(0, 1),
            new Vector2(0, 1), LogoDayPosition, LogoDaySize);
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
        // 기준을 250 으로 줄여 여지가 1.105 까지 생겼지만 1.02 로 둔다. 이 값을 올리면
        // 작은 창에서 보정이 로고를 도로 키워, 크기를 줄인 효과가 정작 작은 창에서
        // 사라진다(1.10 이면 750×250 이 825×275 가 되어 예전 870×290 과 별 차이가 없다).
        // 작게 보이길 원해서 줄인 것이므로 보정은 최소로 남긴다.
        guardObject.FindProperty("_maxCompensation").floatValue = 1.02f;
        guardObject.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void ConfigureMenu(Transform root, TMP_FontAsset font)
    {
        RectTransform menu = FindRequired(root, "MenuPanel").GetComponent<RectTransform>();
        SetRect(menu, new Vector2(0, 0.5f), new Vector2(0, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(MenuPanelX, MenuPanelY), new Vector2(520, 660));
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
            new Vector2(0.5f, 0.5f), new Vector2(10f, -5f), new Vector2(68f, 480f));
        postShadow.sprite = null;
        postShadow.color = new Color(0.20f, 0.10f, 0.045f, 0.42f);
        postShadow.raycastTarget = false;
        postShadow.transform.SetAsFirstSibling();

        Image post = GetOrCreateImage(menu, "MenuPost");
        SetRect(post.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(62f, 470f));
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

        // 랜덤 참가(RandomJoinButton)와 제작진(MakersButton)은 화면에서 뺐습니다.
        // 지우지 않고 꺼 두는 이유는 UI_StartBG 가 이름으로 바인딩하기 때문입니다 —
        // 오브젝트가 없으면 시작할 때 예외가 납니다. 되살리려면 여기서 켜고 아래
        // 배치에 한 줄 넣으면 됩니다(간판 그림 select_online/select_maker 는 그대로
        // 남아 있습니다).
        Button makers = GetOrCreateButton(menu, "MakersButton");
        makers.gameObject.SetActive(false);
        FindRequired(menu, "RandomJoinButton").gameObject.SetActive(false);
        FindRequired(menu, "JoinRoomButton").gameObject.SetActive(true);

        // 간판 다섯 장을 SignSpacing 간격으로 겁니다. 간판 원본은 위아래가 투명이라
        // 실제로 보이는 높이는 상자(176)의 절반쯤입니다.
        ConfigureSignButton(FindRequired(menu, "CreateRoomButton"), HostSignPath,
            new Vector2(4f, SignSpacing * 2f), 0.8f);

        // "게임 참가" 간판은 방 목록(JoinRoomButton)을 엽니다. 간판을 다섯 장으로 줄이면서
        // "온라인 플레이"를 뺐는데, 그러면 시안의 방 목록 화면에 들어갈 길이 없어집니다.
        // 그래서 남은 참가 간판에 방 목록을 붙였습니다 — 목록에서 고르는 쪽이
        // 방을 안 보고 바로 들어가는 랜덤 참가보다 시안에 맞습니다.
        // 랜덤 참가는 지금 화면에 없습니다(RandomJoinButton 은 꺼 둔 상태).
        ConfigureSignButton(FindRequired(menu, "JoinRoomButton"), EnterSignPath,
            new Vector2(-7f, SignSpacing), -0.7f);
        // 닉네임 간판이 설정보다 위입니다. 둘을 맞바꾼 이유는 순서가 하는 일의 순서와
        // 어긋나 있었기 때문입니다 - 이름부터 정하고 방에 들어가는 흐름인데 설정이
        // 그 사이에 끼어 있었습니다. 기울기는 버튼이 아니라 자리를 따라갑니다:
        // 0.8 / -0.7 / 0.65 / -0.6 / 0.55 로 방향이 번갈아 서며 아래로 갈수록 완만해지는
        // 리듬이라, 버튼을 옮기면서 각도까지 들고 가면 기둥이 한쪽으로 쏠려 보입니다.
        ConfigureSignButton(nickname, NicknameSignPath,
            new Vector2(3f, 0f), 0.65f);
        ConfigureSignButton(FindRequired(menu, "SettingsButton"), ConfigSignPath,
            new Vector2(-6f, -SignSpacing), -0.6f);
        ConfigureSignButton(FindRequired(menu, "ExitButton"), ExitSignPath,
            new Vector2(2f, -SignSpacing * 2f), 0.55f);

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
        image.color = Color.white;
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

    // ---------------------------------------------------------------- 제작진

    /// <summary>
    /// 커밋 로그에서 뽑은 참여자입니다. <b>여기가 원본이라고 보지 마십시오</b> — 표기와
    /// 역할은 팀이 확인해 고쳐야 합니다.
    /// </summary>
    private static readonly string[] CreditNames =
    {
        "김시후", "김재현", "백성수", "이성현", "이진욱", "조민호",
    };

    /// <summary>
    /// "제작진" 간판을 누르면 뜨는 판을 만듭니다. 닉네임 패널과 같은 방식으로 씬에
    /// 만들어 두고 <see cref="UI_StartBG"/>가 켜고 끕니다 — 화면 하나짜리 프리팹을
    /// 새로 만들 만한 무게가 아닙니다.
    /// </summary>
    private static void ConfigureCredits(Transform root, TMP_FontAsset font)
    {
        Image panel = GetOrCreateImage(root, "CreditsPanel");
        Stretch(panel.rectTransform, 0f, 0f);
        panel.sprite = null;
        panel.color = new Color(0.12f, 0.075f, 0.045f, 0.52f);
        panel.raycastTarget = true;

        Image shadow = GetOrCreateImage(panel.transform, "CreditsCardShadow");
        SetRect(shadow.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(13f, -15f), new Vector2(654f, 514f));
        shadow.sprite = null;
        shadow.color = new Color(0.13f, 0.075f, 0.035f, 0.35f);
        shadow.raycastTarget = false;
        shadow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -1.1f);

        Image wood = GetOrCreateImage(panel.transform, "CreditsWoodBacking");
        SetRect(wood.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(650f, 510f));
        wood.sprite = null;
        wood.color = Wood;
        wood.raycastTarget = false;
        wood.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -0.8f);

        Image card = GetOrCreateImage(panel.transform, "CreditsCard");
        SetRect(card.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(620f, 480f));
        card.sprite = null;
        card.color = Parchment;
        card.raycastTarget = true;
        card.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 0.35f);

        Image inset = GetOrCreateImage(card.transform, "CreditsPaperInset");
        Stretch(inset.rectTransform, 13f, 13f);
        inset.sprite = null;
        inset.color = new Color(PaperLight.r, PaperLight.g, PaperLight.b, 0.72f);
        inset.raycastTarget = false;
        inset.transform.SetAsFirstSibling();

        Image titleBoard = GetOrCreateImage(card.transform, "CreditsTitleBoard");
        SetRect(titleBoard.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, 196f), new Vector2(300f, 58f));
        titleBoard.sprite = null;
        titleBoard.color = Wood;
        titleBoard.raycastTarget = false;
        titleBoard.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -1.2f);

        TextMeshProUGUI title = GetOrCreateText(titleBoard.transform, "CreditsTitle", font);
        Stretch(title.rectTransform, 8f, 4f);
        title.text = "제작진";
        title.fontSize = 29f;
        title.fontStyle = FontStyles.Bold;
        title.color = PaperLight;
        title.alignment = TextAlignmentOptions.Center;
        title.raycastTarget = false;

        ConfigurePaperTape(card.transform, "CreditsTapeLeft", new Vector2(-250f, 206f), 16f);
        ConfigurePaperTape(card.transform, "CreditsTapeRight", new Vector2(250f, 206f), -14f);

        TextMeshProUGUI team = GetOrCreateText(card.transform, "CreditsTeamLabel", font);
        SetRect(team.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, 128f), new Vector2(520f, 40f));
        team.text = "SSketch — Sketch Together, Play Together";
        team.fontSize = 20f;
        team.fontStyle = FontStyles.Italic;
        team.color = new Color(Ink.r, Ink.g, Ink.b, 0.75f);
        team.alignment = TextAlignmentOptions.Center;
        team.raycastTarget = false;

        TextMeshProUGUI names = GetOrCreateText(card.transform, "CreditsNamesLabel", font);
        SetRect(names.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(520f, 190f));
        names.text = string.Join("      ", CreditNames.Take(3).ToArray()) + "\n\n" +
            string.Join("      ", CreditNames.Skip(3).ToArray());
        names.fontSize = 30f;
        names.fontStyle = FontStyles.Bold;
        names.color = Ink;
        names.alignment = TextAlignmentOptions.Center;
        names.textWrappingMode = TextWrappingModes.Normal;
        names.raycastTarget = false;

        Button close = GetOrCreateButton(card.transform, "CreditsCloseButton");
        RectTransform closeRect = close.GetComponent<RectTransform>();
        SetRect(closeRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, -178f), new Vector2(220f, 62f));
        Image closeImage = close.GetComponent<Image>();
        closeImage.sprite = null;
        closeImage.color = Sage;
        closeImage.raycastTarget = true;
        close.targetGraphic = closeImage;

        TextMeshProUGUI closeLabel = GetOrCreateText(close.transform, "CreditsCloseLabel", font);
        Stretch(closeLabel.rectTransform, 6f, 6f);
        closeLabel.text = "닫기";
        closeLabel.fontSize = 24f;
        closeLabel.fontStyle = FontStyles.Bold;
        closeLabel.color = PaperLight;
        closeLabel.alignment = TextAlignmentOptions.Center;
        closeLabel.raycastTarget = false;

        // 기본은 닫힌 상태입니다. 열고 닫는 것은 UI_StartBG 의 몫입니다.
        panel.gameObject.SetActive(false);
    }

    // ---------------------------------------------------------------- 낮/밤 스킨

    /// <summary>
    /// 낮·밤 그림 짝을 <see cref="MainPageSkin"/>에 채우고, 화면 전체를 전환 클릭
    /// 영역으로 깔아 둡니다.
    /// </summary>
    /// <remarks>
    /// 짝을 코드가 아니라 컴포넌트에 <b>직렬화해 두는</b> 이유는, 런타임이 경로 문자열로
    /// 에셋을 찾지 않게 하기 위해서입니다(UI_DEVELOPMENT_RULES.md 9절). 경로가 아니라
    /// GUID 참조로 남으므로 그림을 옮겨도 끊기지 않습니다.
    /// </remarks>
    private static void ConfigureSkin(UI_StartBG view)
    {
        Transform root = view.transform;

        // 우상단에 두었던 "밤으로/낮으로" 버튼은 그림이 화려한 배경에 묻혀 사용자가
        // 찾지 못했다. 이름이 같으면 GetOrCreate 가 재사용만 하므로 여기서 지운다 —
        // 안 지우면 옛 버튼이 씬에 남아 계속 떠 있다.
        Transform oldToggle = root.Find("DayNightToggleButton");
        if (oldToggle != null) UnityEngine.Object.DestroyImmediate(oldToggle.gameObject);

        // 대신 화면 전체가 클릭 영역이다. 투명한 Image 라도 uGUI 는 레이캐스트를
        // 받으므로(알파는 보지 않는다) 이것만으로 충분하다.
        Button toggle = GetOrCreateButton(root, "SkinToggleArea");
        Stretch(toggle.GetComponent<RectTransform>(), 0f, 0f);

        Image toggleImage = toggle.GetComponent<Image>();
        toggleImage.sprite = null;
        toggleImage.color = Color.clear;
        toggleImage.raycastTarget = true;
        toggle.targetGraphic = toggleImage;

        // 보이지 않는 판이라 색이 변할 것이 없다. ColorTint 를 켜 두면 UI_StartBG 의
        // 공통 호버 설정이 이 판에도 걸려 화면 전체가 눌린 색으로 덮인다.
        toggle.transition = Selectable.Transition.None;
        Navigation navigation = toggle.navigation;
        navigation.mode = Navigation.Mode.None;
        toggle.navigation = navigation;

        MainPageSkin skin = view.GetComponent<MainPageSkin>()
            ?? view.gameObject.AddComponent<MainPageSkin>();

        Transform menu = FindRequired(root, "MenuPanel");
        var swaps = new (Image Target, string Day, string Night, Color DayTint, Color NightTint,
            bool MoveRect, Vector2 DaySize, Vector2 DayPosition,
            Vector2 NightSize, Vector2 NightPosition)[]
        {
            (FindRequired(root, "MainPageBackdrop").GetComponent<Image>(),
                BackgroundPath, NightBackgroundPath, Color.white, Color.white,
                false, default, default, default, default),

            // 로고만 상자를 스킨마다 바꾼다. 밤 그림은 낮 로고를 밤 스타일로 다시 칠한
            // 것이 아니라 따로 그린 그림이라, 같은 상자에 넣으면 글자가 튄다. 자세한
            // 계산 근거는 LogoNightSize 주석에 있다.
            (FindRequired(root, "MainPageLogoDog").GetComponent<Image>(),
                LogoDogPath, NightLogoPath, Color.white, Color.white,
                true, LogoDaySize, LogoDayPosition, LogoNightSize, LogoNightPosition),
            (FindRequired(menu, "CreateRoomButton").GetComponent<Image>(),
                HostSignPath, NightHostSignPath, Color.white, Color.white,
                false, default, default, default, default),
            // "게임 참가" 간판은 JoinRoomButton 에 붙어 있습니다(위 ConfigureMenu 주석).
            (FindRequired(menu, "JoinRoomButton").GetComponent<Image>(),
                EnterSignPath, NightEnterSignPath, Color.white, Color.white,
                false, default, default, default, default),
            (FindRequired(menu, "SettingsButton").GetComponent<Image>(),
                ConfigSignPath, NightConfigSignPath, Color.white, Color.white,
                false, default, default, default, default),
            (FindRequired(menu, "MakersButton").GetComponent<Image>(),
                MakersSignPath, NightMakersSignPath, Color.white, Color.white,
                false, default, default, default, default),
            (FindRequired(menu, "ExitButton").GetComponent<Image>(),
                ExitSignPath, NightExitSignPath, Color.white, Color.white,
                false, default, default, default, default),

            // 아래 셋은 밤 그림이 없습니다. 낮 그림을 눌러 밤 배경에서 혼자 뜨지 않게 합니다.
            (FindRequired(menu, "NicknameButton").GetComponent<Image>(),
                NicknameSignPath, null, Color.white, NicknameNightTint,
                false, default, default, default, default),
            (FindRequired(root, "WelcomeBox").GetComponent<Image>(),
                WelcomeSignPath, null, Color.white, NightPaperTint,
                false, default, default, default, default),
            (FindRequired(menu, "MenuPost").GetComponent<Image>(),
                null, null, Wood, Hex("4A3222"),
                false, default, default, default, default),
        };

        SerializedObject skinObject = new SerializedObject(skin);
        SerializedProperty array = skinObject.FindProperty("_swaps");
        array.arraySize = swaps.Length;
        for (int i = 0; i < swaps.Length; i++)
        {
            SerializedProperty element = array.GetArrayElementAtIndex(i);
            element.FindPropertyRelative("Target").objectReferenceValue = swaps[i].Target;
            element.FindPropertyRelative("Day").objectReferenceValue = LoadSprite(swaps[i].Day);
            element.FindPropertyRelative("Night").objectReferenceValue = LoadSprite(swaps[i].Night);
            element.FindPropertyRelative("DayTint").colorValue = swaps[i].DayTint;
            element.FindPropertyRelative("NightTint").colorValue = swaps[i].NightTint;
            element.FindPropertyRelative("MoveRect").boolValue = swaps[i].MoveRect;
            element.FindPropertyRelative("DaySize").vector2Value = swaps[i].DaySize;
            element.FindPropertyRelative("DayPosition").vector2Value = swaps[i].DayPosition;
            element.FindPropertyRelative("NightSize").vector2Value = swaps[i].NightSize;
            element.FindPropertyRelative("NightPosition").vector2Value = swaps[i].NightPosition;
        }

        // 전환할 때 화면을 덮는 검은 판. 순서는 SendBackdropToBack 가 맨 위로 확정한다 —
        // 닉네임 카드·제작진 판까지 함께 어두워져야 한다.
        Image fade = GetOrCreateImage(root, "SkinFadeOverlay");
        Stretch(fade.rectTransform, 0f, 0f);
        fade.sprite = null;
        fade.color = new Color(0f, 0f, 0f, 0f);
        fade.raycastTarget = false;
        // 완전히 투명한 동안에는 그리지 않는다. 화면 전체를 덮는 판이라 켜 두면 매
        // 프레임 헛되이 그려진다. 켜고 끄는 것은 MainPageSkin 이 한다.
        fade.enabled = false;

        skinObject.FindProperty("_toggleArea").objectReferenceValue = toggle;
        skinObject.FindProperty("_fadeOverlay").objectReferenceValue = fade;
        skinObject.ApplyModifiedPropertiesWithoutUndo();

        // 에디터에서도 낮 상태로 보이게 맞춰 둡니다 — 저장된 씬이 밤 그림을 물고 있으면
        // 다음 사람이 씬을 열었을 때 "왜 밤이지"부터 묻게 됩니다.
        skin.Apply(false, remember: false);
    }

    private static Sprite LoadSprite(string path) =>
        string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<Sprite>(path)
            ?? throw new InvalidOperationException($"Sprite 임포트에 실패했습니다: {path}");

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
