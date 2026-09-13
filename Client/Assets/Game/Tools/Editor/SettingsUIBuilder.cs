#if UNITY_EDITOR
using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>SETTINGS_UI.md의 1920×1080 기준 배치를 일곱 설정 UI 프리팹으로 생성합니다.</summary>
public static class SettingsUIBuilder
{
    private const string PrefabFolder = "Assets/Game/UI/Prefabs/";
    private const string TextureFolder = "Assets/Game/UI/RoomBrowser/Textures/";
    private const string FontPath = "Assets/Game/Shared/Fonts/Resources/Fonts/HeritageCare SDF.asset";
    private const string ActionsPath = "Assets/Game/Features/Player/Input/PlayerControls.inputactions";
    private const string StartScenePath = "Assets/Game/App/Scenes/StartScene.unity";
    private const string MixerFolder = "Assets/Game/Infrastructure/Audio/Resources";
    private const string MixerPath = MixerFolder + "/GameAudioMixer.mixer";
    private const string ProfanityFolder = "Assets/Game/Features/Room/Config/Resources";
    private const string ProfanityPath = ProfanityFolder + "/ProfanityWordList.asset";
    private const string PcPipelinePath = "Assets/Settings/PC_RPAsset.asset";
    private const string PcRendererPath = "Assets/Settings/PC_Renderer.asset";
    private const string LowPipelinePath = "Assets/Settings/Low_RPAsset.asset";
    private const string LowRendererPath = "Assets/Settings/Low_Renderer.asset";
    private const string HighPipelinePath = "Assets/Settings/High_RPAsset.asset";
    private const string HighRendererPath = "Assets/Settings/High_Renderer.asset";
    private const string FramePath = TextureFolder + "window_frame_9slice.png";
    private const string ModalPath = TextureFolder + "window_password_modal_blank.png";
    private const string WoodPath = TextureFolder + "button_wood_blank.png";
    private const string WoodHoverPath = TextureFolder + "button_wood_hover.png";
    private const string WoodPressedPath = TextureFolder + "button_wood_pressed.png";
    private const string PaperPath = TextureFolder + "input_paper_blank.png";
    private const string SelectorPath = TextureFolder + "selector_paper_arrows_blank.png";
    private const string ScrollbarPath = TextureFolder + "scrollbar_vertical.png";
    private const string BuiltinSprite = "UI/Skin/UISprite.psd";
    private const string BuiltinBackground = "UI/Skin/Background.psd";
    private const string BuiltinKnob = "UI/Skin/Knob.psd";

    private static readonly Color Ink = Hex("3A2A1A");
    private static readonly Color InkDim = Hex("746556");
    private static readonly Color Crayon = Hex("C8452F");
    private static readonly Color Paper = new Color32(246, 240, 224, 242);
    private static readonly Color Field = new Color32(222, 216, 203, 242);
    private static readonly Color Leaf = new Color32(167, 187, 137, 255);

    [MenuItem("Tools/SSketch/설정 UI 재생성")]
    public static void Build()
    {
        HeritageCareTmpFontAssetGenerator.EnsureFontAsset();
        SettingsIconGenerator.EnsureIcons();
        AssetDatabase.Refresh();
        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath)
            ?? throw new InvalidOperationException("문화재돌봄체 TMP 에셋을 찾지 못했습니다.");

        EnsureAudioMixer();
        EnsureProfanityWordList();
        EnsureQualityLevels();
        BuildSelectorRow(font);
        BuildToggleRow(font);
        BuildSliderRow(font);
        BuildKeyBindRow(font);
        BuildModal(font);
        BuildToast(font);
        BuildSettings(font);
        BindActiveStartScene();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[SettingsUIBuilder] 설정 UI 프리팹 7종을 갱신했습니다.");
    }

    private static void EnsureAudioMixer()
    {
        if (!AssetDatabase.IsValidFolder(MixerFolder))
        {
            string parent = "Assets/Game/Infrastructure/Audio";
            if (!AssetDatabase.IsValidFolder(parent))
                throw new InvalidOperationException("오디오 폴더를 찾지 못했습니다.");
            AssetDatabase.CreateFolder(parent, "Resources");
        }
        if (AssetDatabase.LoadAssetAtPath<UnityEngine.Audio.AudioMixer>(MixerPath) != null)
            return;

        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        Type mixerType = Type.GetType("UnityEditor.Audio.AudioMixerController, UnityEditor.CoreModule")
            ?? throw new InvalidOperationException("AudioMixerController 타입을 찾지 못했습니다.");
        object mixer = mixerType.GetMethod("CreateMixerControllerAtPath", flags)?.Invoke(null, new object[] { MixerPath })
            ?? throw new InvalidOperationException("AudioMixer 에셋을 만들지 못했습니다.");
        object master = mixerType.GetProperty("masterGroup", flags)?.GetValue(mixer);
        MethodInfo createGroup = mixerType.GetMethod("CreateNewGroup", flags);
        MethodInfo addChild = mixerType.GetMethod("AddChildToParent", flags);
        object bgm = createGroup?.Invoke(mixer, new object[] { "BGM", false });
        object sfx = createGroup?.Invoke(mixer, new object[] { "SFX", false });
        addChild?.Invoke(mixer, new[] { bgm, master });
        addChild?.Invoke(mixer, new[] { sfx, master });

        Type exposedType = Type.GetType("UnityEditor.Audio.ExposedAudioParameter, UnityEditor.CoreModule")
            ?? throw new InvalidOperationException("ExposedAudioParameter 타입을 찾지 못했습니다.");
        Array exposed = Array.CreateInstance(exposedType, 3);
        SetExposedParameter(exposed, 0, master, "MasterVolume", flags);
        SetExposedParameter(exposed, 1, bgm, "BgmVolume", flags);
        SetExposedParameter(exposed, 2, sfx, "SfxVolume", flags);
        mixerType.GetProperty("exposedParameters", flags)?.SetValue(mixer, exposed);
        EditorUtility.SetDirty((UnityEngine.Object)mixer);
    }

    private static void SetExposedParameter(Array array, int index, object group, string name, BindingFlags flags)
    {
        Type groupType = group.GetType();
        object guid = groupType.GetMethod("GetGUIDForVolume", flags)?.Invoke(group, null);
        Type exposedType = array.GetType().GetElementType();
        object parameter = Activator.CreateInstance(exposedType);
        exposedType.GetField("guid", flags)?.SetValue(parameter, guid);
        exposedType.GetField("name", flags)?.SetValue(parameter, name);
        array.SetValue(parameter, index);
    }

    private static void EnsureProfanityWordList()
    {
        if (!AssetDatabase.IsValidFolder(ProfanityFolder))
            AssetDatabase.CreateFolder("Assets/Game/Features/Room/Config", "Resources");
        if (AssetDatabase.LoadAssetAtPath<ProfanityWordList>(ProfanityPath) != null)
            return;
        ProfanityWordList list = ScriptableObject.CreateInstance<ProfanityWordList>();
        SerializedObject serialized = new SerializedObject(list);
        SerializedProperty words = serialized.FindProperty("_words");
        string[] defaults = { "시발", "씨발", "병신", "개새끼", "좆" };
        words.arraySize = defaults.Length;
        for (int i = 0; i < defaults.Length; i++) words.GetArrayElementAtIndex(i).stringValue = defaults[i];
        serialized.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.CreateAsset(list, ProfanityPath);
    }

    private static void EnsureQualityLevels()
    {
        if (AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(LowPipelinePath) == null)
        {
            AssetDatabase.CopyAsset(PcRendererPath, LowRendererPath);
            AssetDatabase.CopyAsset(PcPipelinePath, LowPipelinePath);
        }
        if (AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(HighPipelinePath) == null)
        {
            AssetDatabase.CopyAsset(PcRendererPath, HighRendererPath);
            AssetDatabase.CopyAsset(PcPipelinePath, HighPipelinePath);
        }
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        UniversalRenderPipelineAsset low = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(LowPipelinePath);
        UniversalRenderPipelineAsset medium = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PcPipelinePath);
        UniversalRenderPipelineAsset high = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(HighPipelinePath);
        ConfigurePipeline(low, AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(LowRendererPath), .8f, 20f, 512);
        ConfigurePipeline(medium, AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(PcRendererPath), 1f, 50f, 1024);
        ConfigurePipeline(high, AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(HighRendererPath), 1f, 80f, 2048);

        UnityEngine.Object qualityAsset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset").FirstOrDefault();
        if (qualityAsset == null) throw new InvalidOperationException("QualitySettings.asset을 열지 못했습니다.");
        SerializedObject quality = new SerializedObject(qualityAsset);
        SerializedProperty levels = quality.FindProperty("m_QualitySettings");
        if (levels.arraySize != 3)
        {
            while (levels.arraySize > 1) levels.DeleteArrayElementAtIndex(0);
            while (levels.arraySize < 3) levels.InsertArrayElementAtIndex(levels.arraySize);
        }
        SetQualityEntry(levels.GetArrayElementAtIndex(0), "낮음", low, 20, 0, 1f);
        SetQualityEntry(levels.GetArrayElementAtIndex(1), "보통", medium, 50, 1, 2f);
        SetQualityEntry(levels.GetArrayElementAtIndex(2), "높음", high, 80, 2, 2f);
        quality.FindProperty("m_CurrentQuality").intValue = 1;
        quality.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(qualityAsset);
    }

    private static void ConfigurePipeline(UniversalRenderPipelineAsset pipeline, ScriptableRendererData renderer,
        float renderScale, float shadowDistance, int shadowResolution)
    {
        if (pipeline == null || renderer == null) throw new InvalidOperationException("URP 품질 에셋 생성에 실패했습니다.");
        SerializedObject serialized = new SerializedObject(pipeline);
        SerializedProperty renderers = serialized.FindProperty("m_RendererDataList");
        renderers.GetArrayElementAtIndex(0).objectReferenceValue = renderer;
        serialized.FindProperty("m_RenderScale").floatValue = renderScale;
        serialized.FindProperty("m_ShadowDistance").floatValue = shadowDistance;
        serialized.FindProperty("m_MainLightShadowmapResolution").intValue = shadowResolution;
        serialized.FindProperty("m_AdditionalLightsShadowmapResolution").intValue = shadowResolution;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(pipeline);
    }

    private static void SetQualityEntry(SerializedProperty entry, string name, UniversalRenderPipelineAsset pipeline,
        int shadowDistance, int shadowResolution, float lodBias)
    {
        entry.FindPropertyRelative("name").stringValue = name;
        entry.FindPropertyRelative("customRenderPipeline").objectReferenceValue = pipeline;
        entry.FindPropertyRelative("shadowDistance").floatValue = shadowDistance;
        entry.FindPropertyRelative("shadowResolution").intValue = shadowResolution;
        entry.FindPropertyRelative("antiAliasing").intValue = 0;
        entry.FindPropertyRelative("lodBias").floatValue = lodBias;
        SerializedProperty excluded = entry.FindPropertyRelative("excludedTargetPlatforms");
        excluded.arraySize = 0;
    }

    private static void BuildSelectorRow(TMP_FontAsset font)
    {
        GameObject root = CreateRowRoot("UI_SettingsRowSelector", out Button focus);
        UI_SettingsRowSelector row = root.AddComponent<UI_SettingsRowSelector>();
        CreateRowCopy(root.transform, font, out TextMeshProUGUI label, out TextMeshProUGUI desc);
        RectTransform control = Rect(root.transform, "Selector", 970, 9, 440, 50);
        Image background = AddImage(control.gameObject, LoadSprite(SelectorPath), Color.white);
        background.type = Image.Type.Sliced;
        UIOptionSelector selector = control.gameObject.AddComponent<UIOptionSelector>();
        Button previous = PaperButton(control, "PreviousButton", "‹", font, 0, 0, 54, 50, 30);
        Button next = PaperButton(control, "NextButton", "›", font, 386, 0, 54, 50, 30);
        TextMeshProUGUI value = Text(control, "ValueLabel", font, string.Empty, 25, TextAlignmentOptions.Center, Ink, 54, 0, 332, 50);
        Assign(selector, ("_previousButton", previous), ("_nextButton", next), ("_valueLabel", value));
        Assign(row, ("_label", label), ("_description", desc), ("_focusButton", focus), ("_selector", selector));
        Save(root, "UI_SettingsRowSelector.prefab");
    }

    private static void BuildToggleRow(TMP_FontAsset font)
    {
        GameObject root = CreateRowRoot("UI_SettingsRowToggle", out Button focus);
        UI_SettingsRowToggle row = root.AddComponent<UI_SettingsRowToggle>();
        CreateRowCopy(root.transform, font, out TextMeshProUGUI label, out TextMeshProUGUI desc);
        RectTransform holder = Rect(root.transform, "ToggleChoice", 1060, 10, 260, 48);
        Button off = PaperButton(holder, "OffButton", "끔", font, 0, 0, 126, 48, 23);
        Button on = PaperButton(holder, "OnButton", "켬", font, 134, 0, 126, 48, 23);
        Assign(row, ("_label", label), ("_description", desc), ("_focusButton", focus),
            ("_offButton", off), ("_onButton", on),
            ("_offLabel", off.GetComponentInChildren<TextMeshProUGUI>()),
            ("_onLabel", on.GetComponentInChildren<TextMeshProUGUI>()),
            ("_offBackground", off.GetComponent<Image>()), ("_onBackground", on.GetComponent<Image>()));
        Save(root, "UI_SettingsRowToggle.prefab");
    }

    private static void BuildSliderRow(TMP_FontAsset font)
    {
        GameObject root = CreateRowRoot("UI_SettingsRowSlider", out Button focus);
        UI_SettingsRowSlider row = root.AddComponent<UI_SettingsRowSlider>();
        CreateRowCopy(root.transform, font, out TextMeshProUGUI label, out TextMeshProUGUI desc);
        RectTransform sliderRect = Rect(root.transform, "Slider", 970, 17, 394, 34);
        Slider slider = sliderRect.gameObject.AddComponent<Slider>();
        Image track = AddImage(sliderRect.gameObject, Builtin(BuiltinBackground), new Color32(205, 196, 177, 255));
        track.type = Image.Type.Sliced;
        RectTransform fillArea = Rect(sliderRect, "Fill Area", 8, 11, 378, 12);
        RectTransform fill = Rect(fillArea, "Fill", 0, 0, 378, 12);
        Image fillImage = AddImage(fill.gameObject, Builtin(BuiltinSprite), Leaf); fillImage.type = Image.Type.Sliced;
        RectTransform handleArea = Rect(sliderRect, "Handle Slide Area", 8, 0, 378, 34);
        RectTransform handle = Rect(handleArea, "Handle", -10, 0, 34, 34);
        Image handleImage = AddImage(handle.gameObject, Builtin(BuiltinKnob), Paper);
        slider.fillRect = fill; slider.handleRect = handle; slider.targetGraphic = handleImage;
        slider.direction = Slider.Direction.LeftToRight;
        TextMeshProUGUI value = Text(root.transform, "ValueLabel", font, "50", 25, TextAlignmentOptions.Right, Ink, 1370, 8, 58, 50);
        Assign(row, ("_label", label), ("_description", desc), ("_focusButton", focus),
            ("_slider", slider), ("_valueLabel", value));
        Save(root, "UI_SettingsRowSlider.prefab");
    }

    private static void BuildKeyBindRow(TMP_FontAsset font)
    {
        GameObject root = CreateRowRoot("UI_SettingsRowKeyBind", out Button focus);
        UI_SettingsRowKeyBind row = root.AddComponent<UI_SettingsRowKeyBind>();
        CreateRowCopy(root.transform, font, out TextMeshProUGUI label, out TextMeshProUGUI desc);
        Button primary = PaperButton(root.transform, "PrimaryButton", "없음", font, 970, 10, 211, 48, 22);
        Button secondary = PaperButton(root.transform, "SecondaryButton", "없음", font, 1199, 10, 211, 48, 22);
        Assign(row, ("_label", label), ("_description", desc), ("_focusButton", focus),
            ("_primaryButton", primary), ("_secondaryButton", secondary),
            ("_primaryLabel", primary.GetComponentInChildren<TextMeshProUGUI>()),
            ("_secondaryLabel", secondary.GetComponentInChildren<TextMeshProUGUI>()));
        Save(root, "UI_SettingsRowKeyBind.prefab");
    }

    private static GameObject CreateRowRoot(string name, out Button focus)
    {
        GameObject root = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(CanvasGroup), typeof(LayoutElement));
        RectTransform rect = (RectTransform)root.transform;
        rect.sizeDelta = new Vector2(1440, 66);
        LayoutElement layout = root.GetComponent<LayoutElement>(); layout.minHeight = 66; layout.preferredHeight = 66;
        Image image = root.GetComponent<Image>(); image.color = new Color(1, 1, 1, 0.015f);
        focus = root.GetComponent<Button>(); focus.targetGraphic = image; focus.transition = Selectable.Transition.ColorTint;
        ColorBlock colors = focus.colors; colors.normalColor = Color.white; colors.highlightedColor = new Color(1f, .95f, .86f, .55f); colors.selectedColor = colors.highlightedColor; colors.pressedColor = new Color(.93f, .84f, .70f, .7f); focus.colors = colors;
        return root;
    }

    private static void CreateRowCopy(Transform root, TMP_FontAsset font, out TextMeshProUGUI label, out TextMeshProUGUI desc)
    {
        label = Text(root, "Label", font, string.Empty, 27, TextAlignmentOptions.BottomLeft, Ink, 30, 2, 850, 35, true);
        desc = Text(root, "Description", font, string.Empty, 17, TextAlignmentOptions.TopLeft, InkDim, 30, 37, 850, 27);
    }

    private static void BuildModal(TMP_FontAsset font)
    {
        GameObject root = Root("UI_SettingsModal");
        UI_SettingsModal modal = root.AddComponent<UI_SettingsModal>();
        Image dim = AddImage(Stretch(root.transform, "Dim").gameObject, null, new Color32(74, 70, 64, 153)); dim.raycastTarget = true;
        RectTransform frame = Center(root.transform, "Frame", 1040, 650);
        Image frameImage = AddImage(frame.gameObject, LoadSprite(ModalPath), Color.white); frameImage.type = Image.Type.Sliced;
        // 기호는 텍스트가 아니라 스프라이트입니다. 문화재돌봄체에 ↶ ✎ ▣ 글리프가 없습니다.
        RectTransform symbolRect = Rect(frame, "SymbolIcon", 487, 68, 66, 66);
        Image symbol = AddImage(symbolRect.gameObject, LoadSprite(SettingsIconGenerator.RevertIconPath), Crayon);
        symbol.preserveAspect = true;
        symbol.raycastTarget = false;
        TextMeshProUGUI title = Text(frame, "TitleLabel", font, "설정을 되돌릴까요?", 42, TextAlignmentOptions.Center, Ink, 140, 160, 760, 62, true);
        TextMeshProUGUI body = Text(frame, "BodyLabel", font, string.Empty, 24, TextAlignmentOptions.Center, InkDim, 140, 230, 760, 52);
        Slider countdown = CreateCountdown(frame, 220, 316, 600, 16);
        TextMeshProUGUI countdownLabel = Text(frame, "CountdownLabel", font, "15초 뒤 이전 설정으로 돌아갑니다.", 22, TextAlignmentOptions.Center, Crayon, 220, 340, 600, 42);
        Button left = PaperButton(frame, "LeftButton", "이전 설정으로", font, 156, 484, 220, 58, 23);
        Button middle = PaperButton(frame, "MiddleButton", "저장 안 함", font, 410, 484, 220, 58, 23);
        Button primary = WoodButton(frame, "PrimaryButton", "이대로 사용", font, 664, 480, 240, 66, 25);
        Assign(modal,
            ("_symbolIcon", symbol),
            ("_resetSprite", LoadSprite(SettingsIconGenerator.RevertIconPath)),
            ("_discardSprite", LoadSprite(SettingsIconGenerator.PencilIconPath)),
            ("_revertSprite", LoadSprite(SettingsIconGenerator.MonitorIconPath)),
            ("_titleLabel", title), ("_bodyLabel", body),
            ("_countdownLabel", countdownLabel), ("_countdownSlider", countdown),
            ("_leftButton", left), ("_middleButton", middle), ("_primaryButton", primary),
            ("_leftLabel", left.GetComponentInChildren<TextMeshProUGUI>()),
            ("_middleLabel", middle.GetComponentInChildren<TextMeshProUGUI>()),
            ("_primaryLabel", primary.GetComponentInChildren<TextMeshProUGUI>()));
        root.SetActive(false);
        Save(root, "UI_SettingsModal.prefab");
    }

    private static Slider CreateCountdown(Transform parent, float x, float y, float w, float h)
    {
        RectTransform root = Rect(parent, "CountdownSlider", x, y, w, h);
        Slider slider = root.gameObject.AddComponent<Slider>();
        Image bg = AddImage(root.gameObject, Builtin(BuiltinSprite), new Color32(215, 204, 184, 255)); bg.type = Image.Type.Sliced;
        RectTransform fillArea = Rect(root, "Fill Area", 0, 0, w, h);
        RectTransform fill = Rect(fillArea, "Fill", 0, 0, w, h);
        Image fi = AddImage(fill.gameObject, Builtin(BuiltinSprite), Crayon); fi.type = Image.Type.Sliced;
        slider.fillRect = fill; slider.interactable = false; slider.minValue = 0; slider.maxValue = 15; slider.value = 15;
        return slider;
    }

    private static void BuildToast(TMP_FontAsset font)
    {
        GameObject root = Root("UI_SettingsToast");
        UI_SettingsToast toast = root.AddComponent<UI_SettingsToast>();
        CanvasGroup group = root.AddComponent<CanvasGroup>();
        RectTransform panel = Rect(root.transform, "ToastPanel", 610, 890, 700, 68);
        Image panelImage = AddImage(panel.gameObject, LoadSprite(PaperPath), Color.white); panelImage.type = Image.Type.Sliced;
        TextMeshProUGUI message = Text(panel, "MessageLabel", font, "설정을 적용했어요.", 24, TextAlignmentOptions.Center, Ink, 20, 6, 660, 56, true);
        Assign(toast, ("_messageLabel", message), ("_canvasGroup", group));
        root.SetActive(false);
        Save(root, "UI_SettingsToast.prefab");
    }

    private static void BuildSettings(TMP_FontAsset font)
    {
        GameObject root = Root("UI_Settings");
        UI_Settings settings = root.AddComponent<UI_Settings>();
        RawImage backdrop = Stretch(root.transform, "BlurredBackdrop").gameObject.AddComponent<RawImage>();
        backdrop.texture = null;
        backdrop.color = new Color(.08f, .065f, .045f, .42f);
        backdrop.raycastTarget = true;
        GameObject foreground = Stretch(root.transform, "Foreground").gameObject;
        UI_SettingsBackdropBlur blur = root.AddComponent<UI_SettingsBackdropBlur>();
        Assign(blur, ("_image", backdrop), ("_foreground", foreground));

        RectTransform board = Center(foreground.transform, "BoardFrame", 1824, 918);
        Image boardImage = AddImage(board.gameObject, LoadSprite(FramePath), Color.white); boardImage.type = Image.Type.Sliced;
        RectTransform shell = Center(board, "SettingsShell", 1480, 702);

        TextMeshProUGUI title = Text(shell, "TitleLabel", font, "설정", 50, TextAlignmentOptions.Left, Ink, 30, 0, 360, 60, true);
        TextMeshProUGUI description = Text(shell, "TabDescriptionLabel", font, "게임 화면이 보이는 방식을 정합니다.", 21, TextAlignmentOptions.Left, InkDim, 30, 59, 970, 38);
        TextMeshProUGUI dirty = Text(shell, "DirtyLabel", font, "변경됨", 21, TextAlignmentOptions.Right, Crayon, 1160, 20, 252, 40, true);
        // 연필은 DirtyLabel의 자식입니다. RefreshDirty가 라벨 오브젝트만 껐다 켜므로
        // 자식으로 두면 표시 상태가 저절로 따라갑니다.
        RectTransform dirtyMark = Rect(dirty.transform, "DirtyMark", 258, 7, 26, 26);
        Image dirtyImage = AddImage(dirtyMark.gameObject, LoadSprite(SettingsIconGenerator.PencilIconPath), Crayon);
        dirtyImage.preserveAspect = true;
        dirtyImage.raycastTarget = false;
        dirty.gameObject.SetActive(false);

        Button[] tabs = new Button[4]; TextMeshProUGUI[] tabLabels = new TextMeshProUGUI[4]; GameObject[] underlines = new GameObject[4];
        string[] names = { "화면", "조작", "소리", "게임플레이" };
        for (int i = 0; i < 4; i++)
        {
            float x = 30 + i * 360;
            tabs[i] = PaperButton(shell, "Tab" + i, names[i], font, x, 104, 342, 66, 27);
            tabs[i].GetComponent<Image>().color = new Color(1, 1, 1, .10f);
            tabLabels[i] = tabs[i].GetComponentInChildren<TextMeshProUGUI>();
            RectTransform underline = Rect(tabs[i].transform, "Underline", 75, 57, 192, 6);
            AddImage(underline.gameObject, Builtin(BuiltinSprite), Crayon).type = Image.Type.Sliced;
            underline.gameObject.SetActive(i == 0); underlines[i] = underline.gameObject;
        }

        RectTransform keyHeadings = Rect(shell, "KeyHeadings", 30, 176, 1410, 30);
        Text(keyHeadings, "PrimaryHeading", font, "기본 키", 18, TextAlignmentOptions.Center, InkDim, 940, 0, 211, 30, true);
        Text(keyHeadings, "SecondaryHeading", font, "보조 키", 18, TextAlignmentOptions.Center, InkDim, 1169, 0, 211, 30, true);
        keyHeadings.gameObject.SetActive(false);

        RectTransform viewport = Rect(shell, "SettingsViewport", 30, 210, 1410, 394);
        // 잘라내기는 RectMask2D로 합니다. Mask(스텐실)를 쓰면 마스크 그래픽이 실제로
        // 그려져야 스텐실이 기록되는데, UI 정점 색은 8비트로 양자화되므로 알파를
        // 0.001로 두면 0이 되어 마스크 셰이더의 clip(a - 0.001)이 전부 버립니다.
        // 그러면 스텐실이 비어 목록 전체가 사라집니다. RectMask2D는 그래픽이 필요 없습니다.
        Image viewportImage = AddImage(viewport.gameObject, null, new Color(1, 1, 1, 0f));
        viewportImage.raycastTarget = true;   // 휠 스크롤 입력을 받기 위한 것입니다. 그리지는 않습니다.
        viewport.gameObject.AddComponent<RectMask2D>();
        RectTransform content = Rect(viewport, "RowContent", 0, 0, 1380, 394);
        content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(0, 1); content.pivot = new Vector2(0, 1);
        VerticalLayoutGroup layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 12; layout.childAlignment = TextAnchor.UpperLeft; layout.childControlHeight = true; layout.childControlWidth = true; layout.childForceExpandHeight = false; layout.childForceExpandWidth = true;
        ContentSizeFitter fitter = content.gameObject.AddComponent<ContentSizeFitter>(); fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        ScrollRect scroll = viewport.gameObject.AddComponent<ScrollRect>(); scroll.viewport = viewport; scroll.content = content; scroll.horizontal = false; scroll.vertical = true; scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 42;

        RectTransform scrollBarRect = Rect(shell, "VerticalScrollbar", 1450, 210, 18, 394);
        Scrollbar scrollBar = scrollBarRect.gameObject.AddComponent<Scrollbar>();
        AddImage(scrollBarRect.gameObject, null, new Color(1, 1, 1, .03f));
        RectTransform sliding = Stretch(scrollBarRect, "Sliding Area");
        RectTransform handle = Stretch(sliding, "Handle");
        Image handleImage = AddImage(handle.gameObject, LoadSprite(ScrollbarPath), Color.white); handleImage.type = Image.Type.Sliced;
        scrollBar.handleRect = handle; scrollBar.targetGraphic = handleImage; scrollBar.direction = Scrollbar.Direction.BottomToTop; scroll.verticalScrollbar = scrollBar; scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;

        RectTransform qte = Rect(content, "QteNotice", 0, 0, 1380, 54);
        LayoutElement qteLayout = qte.gameObject.AddComponent<LayoutElement>(); qteLayout.preferredHeight = 54;
        TextMeshProUGUI qteText = Text(qte, "QteNoticeText", font, "잠금장치 미니게임은 항상 Q W E R A S D F를 사용합니다. 화면에 표시된 글자를 그대로 누르세요.", 17, TextAlignmentOptions.Center, InkDim, 20, 0, 1340, 54);
        qte.gameObject.SetActive(false);
        TextMeshProUGUI groupHeading = Text(shell, "GroupHeadingPrefab", font, "이동", 18, TextAlignmentOptions.Left, new Color32(125, 77, 37, 255), 0, 0, 1380, 32, true);
        LayoutElement groupLayout = groupHeading.gameObject.AddComponent<LayoutElement>(); groupLayout.preferredHeight = 32;
        groupHeading.gameObject.SetActive(false);

        Button back = WoodButton(shell, "BackButton", "← 뒤로 가기", font, 0, 630, 220, 58, 25);
        TextMeshProUGUI hints = Text(shell, "KeyboardHints", font, "↑ ↓  항목 이동     ← →  값 변경     Enter  선택     Esc  뒤로", 18, TextAlignmentOptions.Center, InkDim, 400, 637, 680, 46);
        Button reset = PaperButton(shell, "ResetButton", "이 탭 기본값", font, 1120, 637, 150, 44, 20);
        Button apply = WoodButton(shell, "ApplyButton", "적용", font, 1284, 630, 196, 58, 25);
        apply.interactable = false;

        Assign(settings, ("_titleLabel", title), ("_tabDescriptionLabel", description), ("_dirtyLabel", dirty),
            ("_rowContent", content), ("_scrollRect", scroll), ("_keyHeadings", keyHeadings.gameObject),
            ("_qteNotice", qte.gameObject), ("_groupHeadingPrefab", groupHeading), ("_backButton", back), ("_resetButton", reset), ("_applyButton", apply),
            ("_selectorPrefab", AssetDatabase.LoadAssetAtPath<UI_SettingsRowSelector>(PrefabFolder + "UI_SettingsRowSelector.prefab")),
            ("_togglePrefab", AssetDatabase.LoadAssetAtPath<UI_SettingsRowToggle>(PrefabFolder + "UI_SettingsRowToggle.prefab")),
            ("_sliderPrefab", AssetDatabase.LoadAssetAtPath<UI_SettingsRowSlider>(PrefabFolder + "UI_SettingsRowSlider.prefab")),
            ("_keyBindPrefab", AssetDatabase.LoadAssetAtPath<UI_SettingsRowKeyBind>(PrefabFolder + "UI_SettingsRowKeyBind.prefab")),
            ("_playerActions", AssetDatabase.LoadAssetAtPath<InputActionAsset>(ActionsPath)));
        AssignArray(settings, "_tabButtons", tabs.Cast<UnityEngine.Object>().ToArray());
        AssignArray(settings, "_tabLabels", tabLabels.Cast<UnityEngine.Object>().ToArray());
        AssignArray(settings, "_tabUnderlines", underlines.Cast<UnityEngine.Object>().ToArray());
        root.SetActive(false);
        Save(root, "UI_Settings.prefab");
    }

    private static GameObject Root(string name)
    {
        GameObject root = new GameObject(name, typeof(RectTransform));
        StretchFull((RectTransform)root.transform);
        return root;
    }

    private static void BindActiveStartScene()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != StartScenePath)
        {
            Debug.LogWarning("설정 프리팹은 생성했지만 현재 씬이 StartScene이 아니어서 씬 연결은 건너뛰었습니다.");
            return;
        }

        MainMenuEntryPoint entry = UnityEngine.Object.FindFirstObjectByType<MainMenuEntryPoint>(FindObjectsInactive.Include);
        if (entry == null)
            throw new InvalidOperationException("StartScene에서 MainMenuEntryPoint를 찾지 못했습니다.");

        UI_Settings settings = ReplaceScenePrefab<UI_Settings>(entry.transform, "UI_Settings.prefab");
        UI_SettingsModal modal = ReplaceScenePrefab<UI_SettingsModal>(entry.transform, "UI_SettingsModal.prefab");
        UI_SettingsToast toast = ReplaceScenePrefab<UI_SettingsToast>(entry.transform, "UI_SettingsToast.prefab");
        Assign(entry, ("_settingsView", settings), ("_settingsModal", modal), ("_settingsToast", toast));
        EditorUtility.SetDirty(entry);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    private static T ReplaceScenePrefab<T>(Transform parent, string file) where T : Component
    {
        Transform existing = parent.Find(typeof(T).Name);
        if (existing != null)
            UnityEngine.Object.DestroyImmediate(existing.gameObject);
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFolder + file)
            ?? throw new InvalidOperationException(file + "을 찾지 못했습니다.");
        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        instance.name = typeof(T).Name;
        return instance.GetComponent<T>() ?? throw new InvalidOperationException(file + "에 " + typeof(T).Name + "이 없습니다.");
    }

    private static RectTransform Rect(Transform parent, string name, float x, float y, float width, float height)
    {
        GameObject go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false);
        RectTransform rect = (RectTransform)go.transform; rect.anchorMin = new Vector2(0, 1); rect.anchorMax = new Vector2(0, 1); rect.pivot = new Vector2(0, 1); rect.anchoredPosition = new Vector2(x, -y); rect.sizeDelta = new Vector2(width, height); return rect;
    }

    private static RectTransform Center(Transform parent, string name, float width, float height)
    {
        GameObject go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false);
        RectTransform rect = (RectTransform)go.transform; rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f); rect.anchoredPosition = Vector2.zero; rect.sizeDelta = new Vector2(width, height); return rect;
    }

    private static RectTransform Stretch(Transform parent, string name)
    { GameObject go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false); RectTransform rect = (RectTransform)go.transform; StretchFull(rect); return rect; }

    private static void StretchFull(RectTransform rect)
    { rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.pivot = new Vector2(.5f, .5f); rect.offsetMin = rect.offsetMax = Vector2.zero; }

    private static TextMeshProUGUI Text(Transform parent, string name, TMP_FontAsset font, string value, float size,
        TextAlignmentOptions alignment, Color color, float x, float y, float width, float height, bool bold = false)
    {
        RectTransform rect = Rect(parent, name, x, y, width, height);
        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>(); text.font = font; text.text = value; text.fontSize = size; text.enableAutoSizing = false; text.alignment = alignment; text.color = color; text.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal; text.raycastTarget = false; text.textWrappingMode = TextWrappingModes.NoWrap; text.overflowMode = TextOverflowModes.Ellipsis; return text;
    }

    private static Button PaperButton(Transform parent, string name, string value, TMP_FontAsset font, float x, float y, float width, float height, float size)
    {
        RectTransform rect = Rect(parent, name, x, y, width, height);
        Image image = AddImage(rect.gameObject, LoadSprite(PaperPath), Color.white); image.type = Image.Type.Sliced;
        Button button = rect.gameObject.AddComponent<Button>(); button.targetGraphic = image;
        ColorBlock colors = button.colors; colors.normalColor = Color.white; colors.highlightedColor = new Color(1f, .92f, .80f, 1f); colors.selectedColor = colors.highlightedColor; colors.pressedColor = new Color(.88f, .80f, .68f, 1f); colors.disabledColor = new Color(.75f, .75f, .75f, .55f); button.colors = colors;
        Text(rect, "Label", font, value, size, TextAlignmentOptions.Center, Ink, 8, 4, width - 16, height - 8, true);
        return button;
    }

    private static Button WoodButton(Transform parent, string name, string value, TMP_FontAsset font, float x, float y, float width, float height, float size)
    {
        RectTransform rect = Rect(parent, name, x, y, width, height);
        Image image = AddImage(rect.gameObject, LoadSprite(WoodPath), Color.white);
        Button button = rect.gameObject.AddComponent<Button>(); button.targetGraphic = image; button.transition = Selectable.Transition.SpriteSwap;
        button.spriteState = new SpriteState { highlightedSprite = LoadSprite(WoodHoverPath), selectedSprite = LoadSprite(WoodHoverPath), pressedSprite = LoadSprite(WoodPressedPath), disabledSprite = LoadSprite(WoodPath) };
        ColorBlock colors = button.colors; colors.disabledColor = new Color(.72f, .72f, .72f, .56f); button.colors = colors;
        Text(rect, "Label", font, value, size, TextAlignmentOptions.Center, Ink, 12, 4, width - 24, height - 8, true);
        return button;
    }

    private static Image AddImage(GameObject go, Sprite sprite, Color color)
    { Image image = go.GetComponent<Image>() ?? go.AddComponent<Image>(); image.sprite = sprite; image.color = color; return image; }

    private static Sprite Builtin(string path) => AssetDatabase.GetBuiltinExtraResource<Sprite>(path);
    private static Sprite LoadSprite(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(path) ?? AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault() ?? throw new InvalidOperationException("스프라이트를 찾지 못했습니다: " + path);

    private static void Save(GameObject root, string file)
    {
        if (root.GetComponent<UI_SettingsRowBase>() != null)
            root.SetActive(false);
        PrefabUtility.SaveAsPrefabAsset(root, PrefabFolder + file);
        UnityEngine.Object.DestroyImmediate(root);
    }

    private static void Assign(UnityEngine.Object target, params (string Field, UnityEngine.Object Value)[] entries)
    {
        SerializedObject serialized = new SerializedObject(target);
        foreach ((string field, UnityEngine.Object value) in entries)
        { SerializedProperty property = serialized.FindProperty(field) ?? throw new InvalidOperationException(target.GetType().Name + "에 " + field + " 필드가 없습니다."); property.objectReferenceValue = value; }
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void AssignArray(UnityEngine.Object target, string field, UnityEngine.Object[] values)
    {
        SerializedObject serialized = new SerializedObject(target); SerializedProperty property = serialized.FindProperty(field) ?? throw new InvalidOperationException(field);
        property.arraySize = values.Length; for (int i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i]; serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Color Hex(string value)
    { if (!ColorUtility.TryParseHtmlString("#" + value, out Color color)) throw new InvalidOperationException(value); return color; }
}
#endif
