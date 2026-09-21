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

/// <summary>SETTINGS_UI.md의 1920×1080 기준 배치를 아홉 설정 UI 프리팹으로 생성합니다.</summary>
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
    private const string IconLockPath = TextureFolder + "icon_lock.png";
    private const string BuiltinSprite = "UI/Skin/UISprite.psd";
    private const string BuiltinBackground = "UI/Skin/Background.psd";
    private const string BuiltinKnob = "UI/Skin/Knob.psd";

    private static readonly Color Ink = Hex("3A2A1A");
    private static readonly Color InkDim = Hex("746556");
    private static readonly Color Crayon = Hex("C8452F");
    private static readonly Color Paper = new Color32(246, 240, 224, 242);
    private static readonly Color Field = new Color32(222, 216, 203, 242);
    private static readonly Color Leaf = new Color32(167, 187, 137, 255);
    // 프로토타입 CSS의 납작한 종이 계열 색입니다.
    private static readonly Color SlotFill = new Color32(218, 213, 202, 209);
    private static readonly Color SlotBorder = new Color32(98, 82, 67, 89);
    private static readonly Color PaperDeep = new Color32(223, 209, 186, 255);
    private static readonly Color ToggleBorder = new Color32(110, 83, 56, 92);
    private static readonly Color TrackBorder = new Color32(189, 169, 133, 255);
    private static readonly Color KeycapBorder = new Color32(121, 78, 43, 143);
    private static readonly Color LeafDark = new Color32(111, 143, 97, 255);
    private static readonly Color Wood = new Color32(120, 64, 21, 255);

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
        BuildDropdownRow(font);
        BuildDropdownList(font);
        BuildKeyBindRow(font);
        BuildModal(font);
        BuildToast(font);
        BuildSettings(font);
        BindActiveStartScene();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        LogPrinter.Log(LogTag.SettingsUIBuilder, "[SettingsUIBuilder] 설정 UI 프리팹 9종을 갱신했습니다.");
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
        CreateRowCopy(root.transform, font, out TextMeshProUGUI label, out TextMeshProUGUI desc, out GameObject lockIcon);
        RectTransform control = Panel(root.transform, "Selector", 970, 9, 440, 50,
            SlotFill, SlotBorder, 1f, out _, out _);
        UIOptionSelector selector = control.gameObject.AddComponent<UIOptionSelector>();
        Button previous = GlyphButton(control, "PreviousButton", "‹", font, 0, 0, 54, 50, 26, out _);
        Button next = GlyphButton(control, "NextButton", "›", font, 386, 0, 54, 50, 26, out _);
        TextMeshProUGUI value = Text(control, "ValueLabel", font, string.Empty, 25, TextAlignmentOptions.Center, Ink, 54, 0, 332, 50);
        Assign(selector, ("_previousButton", previous), ("_nextButton", next), ("_valueLabel", value));
        Assign(row, ("_label", label), ("_description", desc), ("_focusButton", focus), ("_lockIcon", lockIcon), ("_selector", selector));
        Save(root, "UI_SettingsRowSelector.prefab");
    }

    private static void BuildToggleRow(TMP_FontAsset font)
    {
        GameObject root = CreateRowRoot("UI_SettingsRowToggle", out Button focus);
        UI_SettingsRowToggle row = root.AddComponent<UI_SettingsRowToggle>();
        CreateRowCopy(root.transform, font, out TextMeshProUGUI label, out TextMeshProUGUI desc, out GameObject lockIcon);
        // 프로토타입의 2택 토글입니다. 바깥 종이 테두리 안에 선택지 둘을 3px 여백으로 넣습니다.
        RectTransform holder = Panel(root.transform, "ToggleChoice", 1060, 10, 260, 48,
            PaperDeep, ToggleBorder, 1f, out _, out _);
        Button off = ToggleChoice(holder, "OffButton", "끔", font, 4, 4, 125, 40, out TextMeshProUGUI offLabel, out Image offFill, out GameObject offUnderline);
        Button on = ToggleChoice(holder, "OnButton", "켬", font, 131, 4, 125, 40, out TextMeshProUGUI onLabel, out Image onFill, out GameObject onUnderline);
        Assign(row, ("_label", label), ("_description", desc), ("_focusButton", focus), ("_lockIcon", lockIcon),
            ("_offButton", off), ("_onButton", on),
            ("_offLabel", offLabel), ("_onLabel", onLabel),
            ("_offBackground", offFill), ("_onBackground", onFill),
            ("_offUnderline", offUnderline), ("_onUnderline", onUnderline));
        Save(root, "UI_SettingsRowToggle.prefab");
    }

    /// <summary>토글의 선택지 하나입니다. 면 색은 스크립트가 바꾸므로 Button 색 전이는 쓰지 않습니다.</summary>
    private static Button ToggleChoice(Transform parent, string name, string text, TMP_FontAsset font,
        float x, float y, float width, float height,
        out TextMeshProUGUI label, out Image fill, out GameObject underline)
    {
        RectTransform rect = Rect(parent, name, x, y, width, height);
        fill = AddImage(rect.gameObject, Builtin(BuiltinSprite), new Color32(248, 239, 223, 122));
        fill.type = Image.Type.Sliced;
        label = Text(rect, "Label", font, text, 20, TextAlignmentOptions.Center, Ink, 0, 0, width, height);
        underline = CrayonUnderline(rect, width, height, 3f);
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = fill;
        // 고른 쪽 색은 UI_SettingsRowToggle이 직접 칠합니다. 여기서 색 전이를 켜면
        // 마우스를 올렸다 뗄 때 normalColor가 그 색을 덮어씁니다.
        button.transition = Selectable.Transition.None;
        return NoNavigation(button);
    }

    private static void BuildSliderRow(TMP_FontAsset font)
    {
        GameObject root = CreateRowRoot("UI_SettingsRowSlider", out Button focus);
        UI_SettingsRowSlider row = root.AddComponent<UI_SettingsRowSlider>();
        CreateRowCopy(root.transform, font, out TextMeshProUGUI label, out TextMeshProUGUI desc, out GameObject lockIcon);
        // 프로토타입: 10px 트랙 + 지나온 구간은 짙은 잎색 + 26px 둥근 손잡이(목재 테두리).
        RectTransform sliderRect = Rect(root.transform, "Slider", 970, 8, 364, 34);
        Slider slider = sliderRect.gameObject.AddComponent<Slider>();
        RectTransform trackRect = Panel(sliderRect, "Track", 0, 12, 364, 10,
            PaperDeep, TrackBorder, 1f, out _, out _);
        trackRect.gameObject.GetComponent<Image>().raycastTarget = true;
        // Slider가 Fill과 Handle의 앵커를 매 프레임 덮어씁니다(가로는 값, 세로는 0~1 확장).
        // 그래서 두 사각형의 sizeDelta는 "부모 크기에 더할 값"으로 둬야 합니다 —
        // 여기에 실제 크기를 적으면 채움이 끝까지 차고 손잡이가 세로로 늘어납니다.
        RectTransform fillArea = Rect(sliderRect, "Fill Area", 1, 13, 362, 8);
        RectTransform fill = Rect(fillArea, "Fill", 0, 0, 0, 0);
        Image fillImage = AddImage(fill.gameObject, Builtin(BuiltinSprite), LeafDark); fillImage.type = Image.Type.Sliced;
        RectTransform handleArea = Rect(sliderRect, "Handle Slide Area", 13, 4, 338, 26);
        RectTransform handle = Rect(handleArea, "Handle", -13, 0, 26, 0);
        // 손잡이도 테두리를 겹쳐 만듭니다. 목재 테두리 3px + 크림색 안쪽.
        Image handleImage = AddImage(handle.gameObject, Builtin(BuiltinKnob), Wood);
        RectTransform handleInner = Rect(handle, "Fill", 3, 3, 20, 20);
        AddImage(handleInner.gameObject, Builtin(BuiltinKnob), new Color32(247, 237, 219, 255)).raycastTarget = false;
        slider.fillRect = fill; slider.handleRect = handle; slider.targetGraphic = handleImage;
        slider.direction = Slider.Direction.LeftToRight;
        NoNavigation(slider);
        TextMeshProUGUI value = Text(root.transform, "ValueLabel", font, "50", 25, TextAlignmentOptions.Right, Ink, 1352, 8, 58, 50);
        Assign(row, ("_label", label), ("_description", desc), ("_focusButton", focus), ("_lockIcon", lockIcon),
            ("_slider", slider), ("_valueLabel", value));
        Save(root, "UI_SettingsRowSlider.prefab");
    }

    /// <summary>
    /// 드롭다운 행입니다. 닫힌 상자의 자리·크기는 선택기와 같게 둡니다 — 화면 탭에서 두
    /// 행이 위아래로 붙어 있어 조작부 x가 다르면 눈에 띄게 어긋납니다.
    /// </summary>
    private static void BuildDropdownRow(TMP_FontAsset font)
    {
        GameObject root = CreateRowRoot("UI_SettingsRowDropdown", out Button focus);
        UI_SettingsRowDropdown row = root.AddComponent<UI_SettingsRowDropdown>();
        CreateRowCopy(root.transform, font, out TextMeshProUGUI label, out TextMeshProUGUI desc, out GameObject lockIcon);
        RectTransform control = Panel(root.transform, "Field", 970, 9, 440, 50,
            SlotFill, SlotBorder, 1f, out _, out Image border);
        // 상자 전체가 누르는 자리입니다. Panel은 테두리의 raycast를 꺼 두므로 다시 켭니다.
        border.raycastTarget = true;
        Button field = control.gameObject.AddComponent<Button>();
        field.targetGraphic = border;
        ColorBlock colors = field.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, .95f, .86f, 1f);
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = new Color(.88f, .82f, .72f, 1f);
        colors.disabledColor = new Color(.75f, .75f, .75f, .55f);
        field.colors = colors;
        NoNavigation(field);

        // 값 칸은 바로 위 선택기와 <b>같은 사각형</b>입니다(x 54, 폭 332, 가운데 정렬).
        // 화면 탭에서 두 행이 위아래로 붙어 있어 값 글자의 가운데가 어긋나면 눈에 띕니다.
        // 선택기의 왼쪽 화살표 자리(54px)는 드롭다운에 없지만 비워 둡니다.
        TextMeshProUGUI value = Text(control, "ValueLabel", font, string.Empty, 25,
            TextAlignmentOptions.Center, Ink, 54, 0, 332, 50);

        // 문화재돌봄체에 ▼(U+25BC)가 없어 □로 찍힙니다. 선택기가 쓰는 ›(U+203A)를
        // -90도 돌려 아래를 가리키게 합니다. 사각형도 선택기의 NextButton과 같게 둬서
        // 두 행의 화살표가 같은 열에 오게 합니다.
        TextMeshProUGUI arrow = Text(control, "Arrow", font, "›", 26,
            TextAlignmentOptions.Center, Ink, 386, 0, 54, 50);

        // Rect 헬퍼의 pivot은 왼쪽 위입니다. 그대로 돌리면 글리프가 그 모서리를 축으로
        // 돌아 49px쯤 왼쪽으로 밀려납니다 — 실제로 선택기 화살표보다 안쪽에 찍혔습니다.
        // 자기 가운데를 축으로 돌도록 pivot을 옮기고 위치를 그만큼 보정합니다.
        var arrowRect = (RectTransform)arrow.transform;
        arrowRect.pivot = new Vector2(.5f, .5f);
        arrowRect.anchoredPosition = new Vector2(386f + 54f / 2f, -(0f + 50f / 2f));
        arrowRect.localRotation = Quaternion.Euler(0f, 0f, -90f);
        arrow.raycastTarget = false;

        Assign(row, ("_label", label), ("_description", desc), ("_focusButton", focus),
            ("_lockIcon", lockIcon), ("_field", field), ("_valueLabel", value));
        Save(root, "UI_SettingsRowDropdown.prefab");
    }

    /// <summary>
    /// 드롭다운이 펼치는 목록입니다. 설정 창 루트 아래에 하나만 놓이며, 화면 전체를 덮는
    /// 투명한 판(바깥을 눌러 닫기) 위에 목록 상자를 얹습니다.
    /// </summary>
    private static void BuildDropdownList(TMP_FontAsset font)
    {
        GameObject root = new GameObject("UI_SettingsDropdownList", typeof(RectTransform));
        UI_SettingsDropdownList list = root.AddComponent<UI_SettingsDropdownList>();
        RectTransform rootRect = (RectTransform)root.transform;
        StretchFull(rootRect);

        RectTransform blockerRect = Stretch(rootRect, "Blocker");
        Image blockerImage = AddImage(blockerRect.gameObject, null, new Color(0, 0, 0, 0f));
        blockerImage.raycastTarget = true;
        Button blocker = blockerRect.gameObject.AddComponent<Button>();
        blocker.targetGraphic = blockerImage;
        blocker.transition = Selectable.Transition.None;
        NoNavigation(blocker);

        // 상자 크기와 자리는 여는 쪽이 정합니다. pivot이 (0,1)이어야 "상자 왼쪽 위를
        // 행 왼쪽 아래에 맞춘다"가 성립합니다 — Rect 헬퍼가 그 pivot을 씁니다.
        RectTransform panel = Panel(rootRect, "Panel", 0, 0, 440, 100,
            Paper, SlotBorder, 1f, out Image panelFill, out _);
        panel.anchorMin = panel.anchorMax = new Vector2(.5f, .5f);

        // Panel 헬퍼는 안쪽 면을 "만들 때의 크기"로 고정해 둡니다. 여는 쪽이 항목 수에
        // 맞춰 상자 높이를 바꾸므로, 여기서만 안쪽 면을 부모에 맞춰 늘어나게 바꿉니다.
        // 안 그러면 테두리만 길어지고 종이색은 처음 높이(100px)까지만 칠해집니다.
        var fillRect = (RectTransform)panelFill.transform;
        fillRect.anchorMin = Vector2.zero; fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = new Vector2(1f, 1f); fillRect.offsetMax = new Vector2(-1f, -1f);

        RectTransform content = Rect(panel, "Content", 6, 6, 428, 88);
        content.anchorMin = Vector2.zero; content.anchorMax = Vector2.one;
        content.pivot = new Vector2(.5f, .5f);
        content.offsetMin = new Vector2(6f, 6f); content.offsetMax = new Vector2(-6f, -6f);
        VerticalLayoutGroup layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 2f; layout.childAlignment = TextAnchor.UpperLeft;
        layout.childControlHeight = true; layout.childControlWidth = true;
        layout.childForceExpandHeight = false; layout.childForceExpandWidth = true;

        RectTransform itemRect = Rect(content, "Item", 0, 0, 428, 44);
        LayoutElement itemLayout = itemRect.gameObject.AddComponent<LayoutElement>();
        itemLayout.minHeight = 44; itemLayout.preferredHeight = 44;
        Image itemFill = AddImage(itemRect.gameObject, Builtin(BuiltinSprite), new Color32(248, 239, 223, 0));
        itemFill.type = Image.Type.Sliced;
        // 가운데 정렬입니다. 닫힌 상자의 값(상자 기준 x=220)과 항목 글자의 가운데가
        // 같은 자리에 오도록, 상자 안쪽 여백 6px + 항목 안쪽 214px = 220 으로 맞춥니다.
        Text(itemRect, "Label", font, string.Empty, 22, TextAlignmentOptions.Center, Ink, 10, 0, 408, 44);
        Button item = itemRect.gameObject.AddComponent<Button>();
        item.targetGraphic = itemFill;
        // 고른 칸의 면 색은 UI_SettingsDropdownList가 직접 칠합니다. 색 전이를 켜면
        // 마우스를 올렸다 뗄 때 normalColor가 그 색을 덮어씁니다(토글과 같은 이유).
        item.transition = Selectable.Transition.None;
        NoNavigation(item);
        itemRect.gameObject.SetActive(false);

        Assign(list, ("_panel", panel), ("_content", content), ("_itemTemplate", item), ("_blocker", blocker));
        root.SetActive(false);
        PrefabUtility.SaveAsPrefabAsset(root, PrefabFolder + "UI_SettingsDropdownList.prefab");
        UnityEngine.Object.DestroyImmediate(root);
    }

    private static void BuildKeyBindRow(TMP_FontAsset font)
    {
        GameObject root = CreateRowRoot("UI_SettingsRowKeyBind", out Button focus);
        UI_SettingsRowKeyBind row = root.AddComponent<UI_SettingsRowKeyBind>();
        CreateRowCopy(root.transform, font, out TextMeshProUGUI label, out TextMeshProUGUI desc, out GameObject lockIcon);
        Button primary = Keycap(root.transform, "PrimaryButton", font, 970, 10, 211, 48,
            out TextMeshProUGUI primaryLabel, out Image primaryBorder);
        Button secondary = Keycap(root.transform, "SecondaryButton", font, 1199, 10, 211, 48,
            out TextMeshProUGUI secondaryLabel, out Image secondaryBorder);
        Assign(row, ("_label", label), ("_description", desc), ("_focusButton", focus), ("_lockIcon", lockIcon),
            ("_primaryButton", primary), ("_secondaryButton", secondary),
            ("_primaryLabel", primaryLabel), ("_secondaryLabel", secondaryLabel),
            ("_primaryBorder", primaryBorder), ("_secondaryBorder", secondaryBorder));
        Save(root, "UI_SettingsRowKeyBind.prefab");
    }

    /// <summary>
    /// 하단 키보드 안내입니다. 프로토타입처럼 키 이름을 작은 종이 칩에 넣고 설명을 옆에 붙입니다.
    /// 글자 폭이 항목마다 달라서 좌표를 박지 않고 가로 레이아웃에 맡깁니다.
    /// </summary>
    private static RectTransform BuildHotkeyGuide(Transform parent, TMP_FontAsset font,
        float centerX, float y, float height)
    {
        RectTransform root = Rect(parent, "KeyboardHints", centerX, y, 0f, height);
        // 글 길이에 맞춰 줄었다 늘었다 하고, 가운데를 기준으로 벌어집니다.
        root.pivot = new Vector2(.5f, 1f);
        root.anchoredPosition = new Vector2(centerX, -y);
        root.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        Image background = AddImage(root.gameObject, Builtin(BuiltinSprite), new Color32(234, 219, 200, 82));
        background.type = Image.Type.Sliced; background.raycastTarget = false;

        HorizontalLayoutGroup group = root.gameObject.AddComponent<HorizontalLayoutGroup>();
        group.childAlignment = TextAnchor.MiddleCenter; group.spacing = 13;
        group.padding = new RectOffset(13, 13, 7, 7);
        group.childControlWidth = true; group.childControlHeight = true;
        group.childForceExpandWidth = false; group.childForceExpandHeight = false;

        (string Key, string Description)[] hints =
        {
            ("↑ ↓", "항목 이동"), ("← →", "값 변경"), ("Enter·Space", "선택"), ("Esc", "상위 / 뒤로")
        };
        foreach ((string key, string description) in hints)
            AddHotkeyHint(root, font, key, description);
        return root;
    }

    private static void AddHotkeyHint(Transform parent, TMP_FontAsset font, string key, string description)
    {
        RectTransform pair = Rect(parent, "Hint_" + key, 0, 0, 0, 28);
        HorizontalLayoutGroup group = pair.gameObject.AddComponent<HorizontalLayoutGroup>();
        group.childAlignment = TextAnchor.MiddleLeft; group.spacing = 6;
        group.childControlWidth = true; group.childControlHeight = true;
        group.childForceExpandWidth = false; group.childForceExpandHeight = false;
        pair.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

        RectTransform cap = Rect(pair, "Key", 0, 0, 0, 28);
        Image capImage = AddImage(cap.gameObject, Builtin(BuiltinSprite), new Color32(234, 219, 200, 128));
        capImage.type = Image.Type.Sliced; capImage.raycastTarget = false;
        HorizontalLayoutGroup capGroup = cap.gameObject.AddComponent<HorizontalLayoutGroup>();
        capGroup.childAlignment = TextAnchor.MiddleCenter;
        capGroup.padding = new RectOffset(7, 7, 2, 2);
        capGroup.childControlWidth = true; capGroup.childControlHeight = true;
        capGroup.childForceExpandWidth = false; capGroup.childForceExpandHeight = false;
        cap.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        Text(cap, "KeyLabel", font, key, 17, TextAlignmentOptions.Center, Ink, 0, 0, 0, 24, true);

        Text(pair, "DescriptionLabel", font, description, 17, TextAlignmentOptions.Left, InkDim, 0, 0, 0, 24);
    }

    /// <summary>키캡입니다. 종이 면에 2px 갈색 테두리를 두릅니다(프로토타입 `.keycap`).</summary>
    private static Button Keycap(Transform parent, string name, TMP_FontAsset font,
        float x, float y, float width, float height, out TextMeshProUGUI label, out Image border)
    {
        RectTransform rect = Panel(parent, name, x, y, width, height,
            new Color32(234, 219, 200, 191), KeycapBorder, 2f, out _, out border);
        label = Text(rect, "Label", font, "없음", 22, TextAlignmentOptions.Center, Ink, 0, 0, width, height);
        Image hit = rect.gameObject.GetComponent<Image>();
        hit.raycastTarget = true;
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = hit;
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.25f, 1.1f, .95f, 1f);
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = new Color(.85f, .78f, .68f, 1f);
        button.colors = colors;
        return NoNavigation(button);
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
        NoNavigation(focus);
        return root;
    }

    private static void CreateRowCopy(Transform root, TMP_FontAsset font, out TextMeshProUGUI label, out TextMeshProUGUI desc, out GameObject lockIcon)
    {
        // 라벨과 자물쇠를 한 줄에 붙여 놓습니다. 글자 폭이 값마다 달라서 자물쇠 위치를
        // 고정 좌표로 둘 수 없으므로 가로 레이아웃에 맡깁니다.
        RectTransform line = Rect(root, "LabelLine", 30, 2, 850, 35);
        HorizontalLayoutGroup group = line.gameObject.AddComponent<HorizontalLayoutGroup>();
        group.childAlignment = TextAnchor.LowerLeft; group.spacing = 10;
        group.childControlWidth = true; group.childControlHeight = true;
        group.childForceExpandWidth = false; group.childForceExpandHeight = false;

        label = Text(line, "Label", font, string.Empty, 27, TextAlignmentOptions.BottomLeft, Ink, 0, 0, 0, 35, true);
        RectTransform lockRect = Rect(line, "LockIcon", 0, 0, 21, 21);
        AddImage(lockRect.gameObject, LoadSprite(IconLockPath), Ink).preserveAspect = true;
        LayoutElement lockLayout = lockRect.gameObject.AddComponent<LayoutElement>();
        lockLayout.preferredWidth = 21; lockLayout.preferredHeight = 21;
        lockRect.gameObject.SetActive(false);
        lockIcon = lockRect.gameObject;

        desc = Text(root, "Description", font, string.Empty, 17, TextAlignmentOptions.TopLeft, InkDim, 30, 37, 850, 27);
    }

    private static void BuildModal(TMP_FontAsset font)
    {
        GameObject root = Root("UI_SettingsModal");
        UI_SettingsModal modal = root.AddComponent<UI_SettingsModal>();
        Image dim = AddImage(Stretch(root.transform, "Dim").gameObject, null, new Color32(74, 70, 64, 153)); dim.raycastTarget = true;
        RectTransform frame = Center(root.transform, "Frame", 1100, 650);
        Image frameImage = AddImage(frame.gameObject, LoadSprite(ModalPath), Color.white); frameImage.type = Image.Type.Sliced;

        // 프레임도 내용에 맞춰 늘어납니다. 650으로 고정하면 카운트다운과 요약 상자가
        // 붙는 화면 설정 확인 모달에서 내용이 종이 밖으로 삐져나옵니다.
        // 여백은 나무 테두리와 찢어진 종이 가장자리가 차지하는 몫입니다.
        VerticalLayoutGroup frameLayout = frame.gameObject.AddComponent<VerticalLayoutGroup>();
        frameLayout.childAlignment = TextAnchor.MiddleCenter;
        frameLayout.padding = new RectOffset(170, 170, 155, 155);
        frameLayout.childControlWidth = true; frameLayout.childControlHeight = true;
        frameLayout.childForceExpandWidth = false; frameLayout.childForceExpandHeight = false;
        ContentSizeFitter frameFitter = frame.gameObject.AddComponent<ContentSizeFitter>();
        frameFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        LayoutElement frameSize = frame.gameObject.AddComponent<LayoutElement>();
        frameSize.minHeight = 650f; frameSize.preferredWidth = 1100f;

        // 내용은 세로 레이아웃에 맡깁니다. 좌표를 박아 두면 버튼이 둘일 때와 셋일 때,
        // 카운트다운이 있을 때와 없을 때 간격이 제각각이 됩니다(프로토타입은 흐름 배치).
        RectTransform inner = Center(frame, "Inner", 720, 0);
        LayoutElement innerSize = inner.gameObject.AddComponent<LayoutElement>();
        innerSize.preferredWidth = 720f; innerSize.flexibleWidth = 0f;
        VerticalLayoutGroup layout = inner.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.childAlignment = TextAnchor.MiddleCenter; layout.spacing = 18;
        layout.childControlWidth = true; layout.childControlHeight = true;
        // 폭을 강제하지 않습니다. 강제하면 자식의 flexibleWidth=0이 무시되어 동그라미가
        // 720까지 늘어납니다. 글줄은 각자 preferredWidth로 720을 받습니다.
        layout.childForceExpandWidth = false; layout.childForceExpandHeight = false;
        inner.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // 기호는 손으로 그린 동그라미 안에 넣습니다. 문화재돌봄체에 ↶ ✎ ▣ 글리프가 없어
        // 텍스트로 찍을 수 없고, 동그라미도 스프라이트입니다.
        RectTransform ring = Rect(inner, "SymbolRing", 0, 0, 76, 76);
        AddImage(ring.gameObject, LoadSprite(SettingsIconGenerator.RingIconPath), Crayon).raycastTarget = false;
        LayoutElement ringLayout = ring.gameObject.AddComponent<LayoutElement>();
        ringLayout.preferredWidth = 76; ringLayout.preferredHeight = 76;
        ringLayout.flexibleWidth = 0;
        RectTransform symbolRect = Center(ring, "SymbolIcon", 44, 44);
        Image symbol = AddImage(symbolRect.gameObject, LoadSprite(SettingsIconGenerator.RevertIconPath), Crayon);
        symbol.preserveAspect = true; symbol.raycastTarget = false;

        TextMeshProUGUI title = ModalText(inner, "TitleLabel", font, "설정을 되돌릴까요?", 42, Ink, true);
        TextMeshProUGUI body = ModalText(inner, "BodyLabel", font, "본문", 23, InkDim, false);
        RectTransform summary = Panel(inner, "Summary", 0, 0, 650, 58,
            new Color32(234, 219, 200, 148), new Color32(121, 79, 45, 71), 1f, out _, out _);
        LayoutElement summaryLayout = summary.gameObject.AddComponent<LayoutElement>();
        summaryLayout.preferredWidth = 650f; summaryLayout.preferredHeight = 58f; summaryLayout.flexibleWidth = 0f;
        TextMeshProUGUI summaryLabel = Text(summary, "SummaryLabel", font, "1920 × 1080 · 전체화면",
            26, TextAlignmentOptions.Center, Ink, 22, 0, 606, 58);

        Slider countdown = CreateCountdown(inner, 0, 0, 470, 13);
        TextMeshProUGUI countdownLabel = ModalText(inner, "CountdownLabel", font, "15초 뒤 이전 설정으로 돌아갑니다.", 22, Crayon, false);

        RectTransform actions = Rect(inner, "Actions", 0, 0, 720, 66);
        HorizontalLayoutGroup actionLayout = actions.gameObject.AddComponent<HorizontalLayoutGroup>();
        actionLayout.childAlignment = TextAnchor.MiddleCenter; actionLayout.spacing = 16;
        actionLayout.childControlWidth = false; actionLayout.childControlHeight = false;
        actionLayout.childForceExpandWidth = false; actionLayout.childForceExpandHeight = false;
        LayoutElement actionsLayout = actions.gameObject.AddComponent<LayoutElement>();
        actionsLayout.preferredWidth = 720f; actionsLayout.preferredHeight = 66f; actionsLayout.flexibleWidth = 0f;

        Button left = PaperButton(actions, "LeftButton", "이전 설정으로", font, 0, 0, 220, 56, 23);
        Button middle = PaperButton(actions, "MiddleButton", "저장 안 함", font, 0, 0, 220, 56, 23);
        Button primary = PaperButton(actions, "PrimaryButton", "이대로 사용", font, 0, 0, 244, 56, 25, true);

        Assign(modal,
            ("_symbolIcon", symbol),
            ("_resetSprite", LoadSprite(SettingsIconGenerator.RevertIconPath)),
            ("_discardSprite", LoadSprite(SettingsIconGenerator.PencilIconPath)),
            ("_revertSprite", LoadSprite(SettingsIconGenerator.MonitorIconPath)),
            ("_titleLabel", title), ("_bodyLabel", body),
            ("_summary", summary.gameObject), ("_summaryLabel", summaryLabel),
            ("_countdownLabel", countdownLabel), ("_countdownSlider", countdown),
            ("_leftButton", left), ("_middleButton", middle), ("_primaryButton", primary),
            ("_leftLabel", left.GetComponentInChildren<TextMeshProUGUI>()),
            ("_middleLabel", middle.GetComponentInChildren<TextMeshProUGUI>()),
            ("_primaryLabel", primary.GetComponentInChildren<TextMeshProUGUI>()));
        root.SetActive(false);
        Save(root, "UI_SettingsModal.prefab");
    }

    /// <summary>모달 본문 글줄입니다. 줄바꿈을 허용하고 높이를 글에 맞춥니다.</summary>
    private static TextMeshProUGUI ModalText(Transform parent, string name, TMP_FontAsset font,
        string value, float size, Color color, bool bold)
    {
        TextMeshProUGUI text = Text(parent, name, font, value, size, TextAlignmentOptions.Center, color, 0, 0, 720, 0, bold);
        text.textWrappingMode = TextWrappingModes.Normal;
        text.overflowMode = TextOverflowModes.Overflow;
        ContentSizeFitter fitter = text.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        LayoutElement element = text.gameObject.AddComponent<LayoutElement>();
        element.preferredWidth = 720f; element.flexibleWidth = 0f;
        return text;
    }

    private static Slider CreateCountdown(Transform parent, float x, float y, float w, float h)
    {
        RectTransform root = Rect(parent, "CountdownSlider", x, y, w, h);
        Slider slider = root.gameObject.AddComponent<Slider>();
        Image bg = AddImage(root.gameObject, Builtin(BuiltinSprite), new Color32(215, 204, 184, 255)); bg.type = Image.Type.Sliced;
        // 설정 슬라이더와 같은 이유로 Fill의 sizeDelta는 0입니다. 실제 크기를 적으면
        // 채움이 트랙 밖까지 그려져 막대가 두 배로 보입니다.
        RectTransform fillArea = Rect(root, "Fill Area", 1, 1, w - 2f, h - 2f);
        RectTransform fill = Rect(fillArea, "Fill", 0, 0, 0, 0);
        Image fi = AddImage(fill.gameObject, Builtin(BuiltinSprite), Crayon); fi.type = Image.Type.Sliced;
        slider.fillRect = fill; slider.interactable = false; slider.minValue = 0; slider.maxValue = 15; slider.value = 15;
        LayoutElement layout = root.gameObject.AddComponent<LayoutElement>();
        layout.preferredWidth = w; layout.preferredHeight = h; layout.flexibleWidth = 0;
        return slider;
    }

    private static void BuildToast(TMP_FontAsset font)
    {
        GameObject root = Root("UI_SettingsToast");
        UI_SettingsToast toast = root.AddComponent<UI_SettingsToast>();
        CanvasGroup group = root.AddComponent<CanvasGroup>();

        // 프로토타입처럼 글 길이에 맞춰 줄었다 늘었다 합니다. 폭을 박아 두면
        // "적용했어요." 한 마디에도 화면을 가로지르는 띠가 뜹니다.
        RectTransform panel = Rect(root.transform, "ToastPanel", 0, 890, 0, 0);
        panel.anchorMin = panel.anchorMax = new Vector2(.5f, 1f);
        panel.pivot = new Vector2(.5f, 1f);
        panel.anchoredPosition = new Vector2(0f, -890f);
        Image panelImage = AddImage(panel.gameObject, Builtin(BuiltinSprite), new Color32(246, 237, 221, 245));
        panelImage.type = Image.Type.Sliced; panelImage.raycastTarget = false;

        HorizontalLayoutGroup layout = panel.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.padding = new RectOffset(24, 24, 13, 15);
        layout.childControlWidth = true; layout.childControlHeight = true;
        layout.childForceExpandWidth = false; layout.childForceExpandHeight = false;
        ContentSizeFitter fitter = panel.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        LayoutElement minimum = panel.gameObject.AddComponent<LayoutElement>();
        minimum.minWidth = 250f;

        TextMeshProUGUI message = Text(panel, "MessageLabel", font, "설정을 적용했어요.", 22, TextAlignmentOptions.Center, Ink, 0, 0, 0, 32);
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
            // 탭은 글자만 있는 버튼입니다. PaperButton을 쓰면 테두리 상자가 항상 보여
            // 네 칸 모두 눌린 것처럼 됩니다 — 프로토타입은 선택된 탭에만 표시가 붙습니다.
            RectTransform tabRect = Rect(shell, "Tab" + i, x, 104, 342, 66);
            Image tabImage = AddImage(tabRect.gameObject, Builtin(BuiltinSprite), new Color32(234, 219, 200, 255));
            tabImage.type = Image.Type.Sliced;
            tabs[i] = tabRect.gameObject.AddComponent<Button>();
            tabs[i].targetGraphic = tabImage;
            ColorBlock tabColors = tabs[i].colors;
            tabColors.normalColor = new Color(1, 1, 1, 0f);
            tabColors.highlightedColor = new Color(1, 1, 1, .28f);
            tabColors.selectedColor = new Color(1, 1, 1, .28f);
            tabColors.pressedColor = new Color(1, 1, 1, .42f);
            tabColors.disabledColor = new Color(1, 1, 1, 0f);
            tabs[i].colors = tabColors;
            NoNavigation(tabs[i]);
            tabLabels[i] = Text(tabRect, "Label", font, names[i], 27, TextAlignmentOptions.Center, Ink, 0, 0, 342, 66);

            // 선택 표시는 종이 칩과 크레용 밑줄 한 쌍입니다. 한 오브젝트로 묶어 두면
            // UI_Settings가 기존 밑줄 배열 하나만 켜고 꺼도 둘이 함께 따라갑니다.
            RectTransform selected = Rect(tabRect, "Selected", 0, 0, 342, 66);
            selected.SetAsFirstSibling();   // 라벨 뒤에 깔립니다.
            RectTransform chip = Rect(selected, "Chip", 0, 0, 342, 66);
            Image chipImage = AddImage(chip.gameObject, Builtin(BuiltinSprite), new Color32(246, 237, 221, 107));
            chipImage.type = Image.Type.Sliced; chipImage.raycastTarget = false;
            RectTransform underline = Rect(selected, "Underline", 75, 57, 192, 6);
            Image underlineImage = AddImage(underline.gameObject, Builtin(BuiltinSprite), Crayon);
            underlineImage.type = Image.Type.Sliced; underlineImage.raycastTarget = false;
            selected.gameObject.SetActive(i == 0); underlines[i] = selected.gameObject;
        }

        // 머리말은 키캡 바로 위에 와야 합니다. 키캡은 행 안에서 x=970/1199이고 행은
        // 뷰포트(shell x=30) 안에 있으므로 shell 기준 1000/1229입니다. 머리말 상자도
        // shell x=30에서 시작하므로 지역 좌표로는 970/1199가 됩니다.
        RectTransform keyHeadings = Rect(shell, "KeyHeadings", 30, 176, 1410, 30);
        Text(keyHeadings, "PrimaryHeading", font, "기본 키", 18, TextAlignmentOptions.Center, InkDim, 970, 0, 211, 30, true);
        Text(keyHeadings, "SecondaryHeading", font, "보조 키", 18, TextAlignmentOptions.Center, InkDim, 1199, 0, 211, 30, true);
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
        // 휠은 SmoothScrollRect가 한 칸에 행 두 줄(156)씩 미끄러지듯 옮깁니다. 기본 ScrollRect는 한 칸에
        // scrollDeltaPerTick(6) × 감도(42) = 252를 순간이동해 뷰포트(394)의 64%를 한 번에
        // 건너뛰었습니다. 감도는 드래그·옛 입력 모듈 경로에만 남습니다.
        SmoothScrollRect scroll = viewport.gameObject.AddComponent<SmoothScrollRect>(); scroll.viewport = viewport; scroll.content = content; scroll.horizontal = false; scroll.vertical = true; scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 42; scroll.WheelStep = 156;

        // 프로토타입의 스크롤바는 "홈이 파인 트랙 + 목재 손잡이"입니다. 트랙을 거의 투명하게
        // 두면 손잡이만 허공에 뜬 막대로 보입니다.
        RectTransform scrollBarRect = Panel(shell, "VerticalScrollbar", 1446, 208, 18, 398,
            new Color32(209, 190, 159, 107), new Color32(101, 66, 37, 71), 1f, out _, out _);
        Scrollbar scrollBar = scrollBarRect.gameObject.AddComponent<Scrollbar>();
        RectTransform sliding = Stretch(scrollBarRect, "Sliding Area");
        RectTransform handle = Stretch(sliding, "Handle");
        Image handleImage = AddImage(handle.gameObject, LoadSprite(ScrollbarPath), Color.white); handleImage.type = Image.Type.Sliced;
        scrollBar.handleRect = handle; scrollBar.targetGraphic = handleImage; scrollBar.direction = Scrollbar.Direction.BottomToTop;
        scroll.verticalScrollbar = scrollBar;
        // ExpandViewport를 쓰면 스크롤바가 뜰 때 뷰포트 폭이 줄어 행이 통째로 밀립니다.
        // 스크롤바는 뷰포트 밖에 따로 놓여 있으므로 숨기기만 합니다.
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

        RectTransform qte = Rect(content, "QteNotice", 0, 0, 1380, 54);
        LayoutElement qteLayout = qte.gameObject.AddComponent<LayoutElement>(); qteLayout.preferredHeight = 54;
        TextMeshProUGUI qteText = Text(qte, "QteNoticeText", font, "잠금장치 미니게임은 항상 Q W E R A S D F를 사용합니다. 화면에 표시된 글자를 그대로 누르세요.", 17, TextAlignmentOptions.Center, InkDim, 20, 0, 1340, 54);
        qte.gameObject.SetActive(false);
        TextMeshProUGUI groupHeading = Text(shell, "GroupHeadingPrefab", font, "이동", 18, TextAlignmentOptions.Left, new Color32(125, 77, 37, 255), 0, 0, 1380, 32, true);
        LayoutElement groupLayout = groupHeading.gameObject.AddComponent<LayoutElement>(); groupLayout.preferredHeight = 32;
        groupHeading.gameObject.SetActive(false);

        Button back = WoodButton(shell, "BackButton", "← 뒤로 가기", font, 0, 630, 220, 58, 25);
        // 뒤로 가기(0~220)와 오른쪽 버튼 묶음(1088~1480) 사이 가운데에 놓습니다.
        // 폭을 720으로 박아 두면 오른쪽 끝이 "이 탭 기본값"과 겹칩니다.
        BuildHotkeyGuide(shell, font, 654, 634, 42);
        Button reset = PaperButton(shell, "ResetButton", "이 탭 기본값", font, 1088, 634, 180, 48, 20);
        Button apply = WoodButton(shell, "ApplyButton", "적용", font, 1284, 630, 196, 58, 25);
        apply.interactable = false;
        NoNavigation(back); NoNavigation(reset); NoNavigation(apply);
        back.gameObject.AddComponent<UI_SettingsFooterFocus>();
        reset.gameObject.AddComponent<UI_SettingsFooterFocus>();
        apply.gameObject.AddComponent<UI_SettingsFooterFocus>();

        Assign(settings, ("_titleLabel", title), ("_tabDescriptionLabel", description), ("_dirtyLabel", dirty),
            ("_rowContent", content), ("_scrollRect", scroll), ("_keyHeadings", keyHeadings.gameObject),
            ("_qteNotice", qte.gameObject), ("_groupHeadingPrefab", groupHeading), ("_backButton", back), ("_resetButton", reset), ("_applyButton", apply),
            ("_selectorPrefab", AssetDatabase.LoadAssetAtPath<UI_SettingsRowSelector>(PrefabFolder + "UI_SettingsRowSelector.prefab")),
            ("_togglePrefab", AssetDatabase.LoadAssetAtPath<UI_SettingsRowToggle>(PrefabFolder + "UI_SettingsRowToggle.prefab")),
            ("_sliderPrefab", AssetDatabase.LoadAssetAtPath<UI_SettingsRowSlider>(PrefabFolder + "UI_SettingsRowSlider.prefab")),
            ("_dropdownPrefab", AssetDatabase.LoadAssetAtPath<UI_SettingsRowDropdown>(PrefabFolder + "UI_SettingsRowDropdown.prefab")),
            ("_dropdownListPrefab", AssetDatabase.LoadAssetAtPath<UI_SettingsDropdownList>(PrefabFolder + "UI_SettingsDropdownList.prefab")),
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
            LogPrinter.LogWarning("설정 프리팹은 생성했지만 현재 씬이 StartScene이 아니어서 씬 연결은 건너뛰었습니다.");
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

    /// <summary>
    /// 종이 버튼입니다. 프로토타입의 `.paper-button`처럼 <b>깔끔한 둥근 사각형</b>이고,
    /// 찢어진 종이 스프라이트를 쓰지 않습니다.
    /// </summary>
    /// <remarks>
    /// `input_paper_blank.png`는 방 만들기의 넓은 입력칸용으로 그린 그림이라, 취소·
    /// 이 탭 기본값처럼 작은 버튼에 넣으면 찢긴 가장자리가 눌려 지저분해집니다.
    /// 테두리 한 장 + 안쪽 면으로 그립니다.
    /// </remarks>
    /// <summary>
    /// 모달 바닥에 서는 종이 버튼입니다. <paramref name="primary"/>면 주행동입니다.
    /// </summary>
    /// <remarks>
    /// <b>모달의 버튼 셋은 재질이 같습니다.</b> 전에는 보조 둘만 종이였고 주행동만
    /// 목재라, 한 줄에 선 셋 중 하나만 다른 물건처럼 보였습니다 - "저장하고 나가기만
    /// 목재라 통일성이 없다"는 지적이 여기서 나왔습니다.
    ///
    /// 셋을 목재로 올리지 않고 <b>주행동을 종이로 내린</b> 이유는 `SETTINGS_UI.md` §2.3
    /// 입니다. "목재는 바깥 프레임과 하단 주요 버튼에만"이고, 검토서 P1 이 "목재 자산
    /// 과다 사용"을 이미 지적했습니다. 설정 화면 안에서 목재를 늘리는 쪽은 그 결론을
    /// 거스릅니다.
    ///
    /// 구분은 <b>토글이 하는 방식 그대로</b>입니다(원 지적의 "토글 참고"). 토글은 고른
    /// 쪽을 다른 재질로 바꾸지 않고 잎색으로 물들이고 글자를 굵게 합니다. 주행동도 같은
    /// 종이 위에 <see cref="Leaf"/> 면과 굵은 글자, 그리고 조금 넓은 폭으로만 다릅니다.
    /// 높이는 셋이 같아야 합니다 - 높이가 어긋나면 색을 맞춰도 한 벌로 안 읽힙니다.
    ///
    /// 면과 테두리는 토글과 같은 색입니다(<see cref="PaperDeep"/>·<see cref="ToggleBorder"/>).
    /// 전에 쓰던 알파 148 면과 알파 82 테두리는 밝은 종이 모달 위에서 거의 배경에 묻혔고,
    /// 반투명한 면은 <see cref="Button.colors"/>의 곱셈 전이까지 죽입니다 - 밑색이 비칠수록
    /// 곱해 봐야 눌리는 티가 안 납니다.
    /// </remarks>
    private static Button PaperButton(Transform parent, string name, string value, TMP_FontAsset font,
        float x, float y, float width, float height, float size, bool primary = false)
    {
        RectTransform rect = Panel(parent, name, x, y, width, height,
            primary ? Leaf : PaperDeep, primary ? LeafDark : ToggleBorder, 1f, out Image fill, out _);
        Image hit = rect.gameObject.GetComponent<Image>();
        hit.raycastTarget = true;
        Button button = rect.gameObject.AddComponent<Button>();
        // 테두리가 아니라 안쪽 면을 물들입니다. 테두리를 물들이면 호버할 때 윤곽만 번집니다.
        button.targetGraphic = fill;
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.18f, 1.08f, .96f, 1f);
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = new Color(.88f, .82f, .72f, 1f);
        colors.disabledColor = new Color(.75f, .75f, .75f, .55f);
        button.colors = colors;
        // 글자는 Ink 입니다. 전에 쓰던 InkDim 은 PaperDeep 위에서 명암비가 3.7:1 까지
        // 떨어집니다. 주행동만 굵게 해 위계를 냅니다.
        Text(rect, "Label", font, value, size, TextAlignmentOptions.Center, Ink, 8, 4,
            width - 16, height - 8, primary);
        return NoNavigation(button);
    }

    private static Button WoodButton(Transform parent, string name, string value, TMP_FontAsset font, float x, float y, float width, float height, float size)
    {
        RectTransform rect = Rect(parent, name, x, y, width, height);
        Image image = AddImage(rect.gameObject, LoadSprite(WoodPath), Color.white);
        Button button = rect.gameObject.AddComponent<Button>(); button.targetGraphic = image; button.transition = Selectable.Transition.SpriteSwap;
        button.spriteState = new SpriteState { highlightedSprite = LoadSprite(WoodHoverPath), selectedSprite = LoadSprite(WoodHoverPath), pressedSprite = LoadSprite(WoodPressedPath), disabledSprite = LoadSprite(WoodPath) };
        ColorBlock colors = button.colors; colors.disabledColor = new Color(.72f, .72f, .72f, .56f); button.colors = colors;
        Text(rect, "Label", font, value, size, TextAlignmentOptions.Center, Ink, 12, 4, width - 24, height - 8, true);
        return NoNavigation(button);
    }

    /// <summary>
    /// Unity 자동 내비게이션을 끕니다. 켜 두면 <c>Selectable.OnMove</c>가 우리 이동 처리와
    /// <b>동시에</b> 돌아, 행이 값을 바꾸는 순간 포커스가 자식 버튼으로 튑니다.
    /// 설정 창의 이동은 전부 IMoveHandler(행·탭·하단 전달자)가 맡습니다.
    /// </summary>
    private static T NoNavigation<T>(T selectable) where T : Selectable
    {
        Navigation navigation = selectable.navigation;
        navigation.mode = Navigation.Mode.None;
        selectable.navigation = navigation;
        return selectable;
    }

    private static Image AddImage(GameObject go, Sprite sprite, Color color)
    { Image image = go.GetComponent<Image>() ?? go.AddComponent<Image>(); image.sprite = sprite; image.color = color; return image; }

    /// <summary>
    /// 프로토타입의 납작한 종이 면입니다. 테두리 한 장 위에 안쪽 면을 얹어 만듭니다 —
    /// Unity <see cref="Image"/>는 테두리를 그리지 못해서 두 장을 겹치는 방법을 씁니다.
    /// </summary>
    /// <remarks>
    /// 선택기·토글·키캡은 목재가 아니라 종이입니다. 목재는 바깥 프레임과 하단 주요 버튼에만
    /// 씁니다 — 디자인 킷과 `SETTINGS_UI.md` §2.3, 검토서 P1("목재 자산 과다 사용").
    /// </remarks>
    private static RectTransform Panel(Transform parent, string name, float x, float y, float width, float height,
        Color fill, Color border, float thickness, out Image fillImage, out Image borderImage)
    {
        RectTransform root = Rect(parent, name, x, y, width, height);
        borderImage = AddImage(root.gameObject, Builtin(BuiltinSprite), border);
        borderImage.type = Image.Type.Sliced;
        borderImage.raycastTarget = false;

        RectTransform inner = Rect(root, "Fill", thickness, thickness, width - thickness * 2f, height - thickness * 2f);
        fillImage = AddImage(inner.gameObject, Builtin(BuiltinSprite), fill);
        fillImage.type = Image.Type.Sliced;
        fillImage.raycastTarget = false;
        return root;
    }

    /// <summary>고른 항목 아래에 긋는 붉은 크레용 밑줄입니다. 좌우 30%를 비웁니다.</summary>
    private static GameObject CrayonUnderline(Transform parent, float width, float height, float bottom)
    {
        float inset = width * .3f;
        RectTransform rect = Rect(parent, "Underline", inset, height - bottom - 3f, width - inset * 2f, 3f);
        Image image = AddImage(rect.gameObject, Builtin(BuiltinSprite), Crayon);
        image.type = Image.Type.Sliced;
        image.raycastTarget = false;
        return rect.gameObject;
    }

    /// <summary>배경 없이 글자만 있는 버튼입니다. 눌림·비활성은 글자 색으로 표현합니다.</summary>
    private static Button GlyphButton(Transform parent, string name, string glyph, TMP_FontAsset font,
        float x, float y, float width, float height, float size, out TextMeshProUGUI label)
    {
        RectTransform rect = Rect(parent, name, x, y, width, height);
        Image hit = AddImage(rect.gameObject, null, new Color(1, 1, 1, 0f));
        hit.raycastTarget = true;
        label = Text(rect, "Label", font, glyph, size, TextAlignmentOptions.Center, Ink, 0, 0, width, height);
        Button button = rect.gameObject.AddComponent<Button>();
        // 글자를 targetGraphic으로 삼습니다. 투명한 배경을 물들여 봐야 보이지 않습니다.
        button.targetGraphic = label;
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, .55f, .42f, 1f);
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = new Color(.78f, .35f, .24f, 1f);
        colors.disabledColor = new Color(1f, 1f, 1f, .25f);
        button.colors = colors;
        return NoNavigation(button);
    }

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
