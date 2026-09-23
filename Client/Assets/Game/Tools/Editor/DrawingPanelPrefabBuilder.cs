#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>
/// 승인된 RightPanelUI 부품(목재 판·주제 카드·8색·붓/지우개·굵기·되돌리기)으로 그리기 HUD를 만든다.
/// 패널은 600x958 설계 단위 하나로 조립하고, 실제 크기는 DrawingHud가 그림 면 오른쪽 여백에
/// 맞춰 균일 축소한다. 좌표는 모두 패널 좌상단 기준이다.
/// </summary>
public static class DrawingPanelPrefabBuilder
{
    private const string Parts = "Assets/Game/UI/InGame/Textures/DrawingTool/RightPanel/";
    private const string Shared = "Assets/Game/UI/Shared/Textures/Woodland/";
    private const string PrefabFolder = "Assets/Game/UI/InGame/Resources/Drawing";
    private const string PrefabPath = PrefabFolder + "/PF_InGameDrawingPanel.prefab";
    private const string PreviewPath = "Art/UI/Source/DrawingPanel/unity-drawing-tool-preview.png";

    /// <summary>right_panel_background.png(957x1529)의 비율을 그대로 쓴 설계 크기.</summary>
    public const float PanelWidth = 600f;
    public const float PanelHeight = 958f;

    /// <summary>화면 슬롯 순서. 슬롯→팔레트 인덱스 대응은 DrawingHud가 소유한다.</summary>
    private static readonly string[] SlotSprites =
    {
        "red", "orange", "yellow", "green", "blue", "purple", "white", "black",
    };

    private static readonly Color Ink = new Color32(58, 40, 24, 255);

    [MenuItem("Tools/SSketch/InGame/Build Drawing Tool UI")]
    public static void Build()
    {
        ConfigureSprites();
        EnsureFolder("Assets/Game/UI/InGame/Resources");
        EnsureFolder(PrefabFolder);

        GameObject rootObject = new GameObject("PF_InGameDrawingPanel", typeof(RectTransform));
        RectTransform root = rootObject.GetComponent<RectTransform>();
        Stretch(root);

        RectTransform panel = Rect("RightPanel", root);
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(1f, 0.5f);
        panel.anchoredPosition = new Vector2(-18f, 0f);
        panel.sizeDelta = new Vector2(PanelWidth, PanelHeight);
        panel.localScale = Vector3.one * 0.94f;

        Pic("PanelBackground", panel, Part("Extras/right_panel_background"), 0f, 0f, PanelWidth, PanelHeight);
        BuildTopic(panel);
        BuildPalette(panel);
        BuildTools(panel);
        BuildLineWidth(panel);
        BuildUndo(panel);
        BuildCursor(root);
        SetLayerRecursively(rootObject, LayerMask.NameToLayer("UI"));

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(rootObject, PrefabPath);
        Object.DestroyImmediate(rootObject);
        if (prefab == null) throw new InvalidOperationException("그리기 HUD 프리팹 저장에 실패했습니다.");
        ValidatePrefab(prefab);
        Selection.activeObject = prefab;
        Debug.Log("[DrawingToolUI] RightPanelUI 기반 그리기 HUD 생성 완료: " + PrefabPath);
    }

    [MenuItem("Tools/SSketch/InGame/Validate Drawing Tool UI")]
    public static void Validate()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null) throw new FileNotFoundException("그리기 HUD 프리팹이 없습니다.", PrefabPath);
        ValidatePrefab(prefab);
        Debug.Log("[DrawingToolUI] 프리팹/입력 구조 검증 통과");
    }

    [MenuItem("Tools/SSketch/InGame/Render Drawing Tool Preview")]
    public static void RenderPreview()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null) throw new FileNotFoundException("그리기 HUD 프리팹이 없습니다.", PrefabPath);
        Scene scene = EditorSceneManager.NewPreviewScene();
        RenderTexture previous = RenderTexture.active;
        RenderTexture target = null;
        Texture2D capture = null;
        try
        {
            GameObject cameraObject = new GameObject("Drawing Tool Preview Camera", typeof(Camera));
            SceneManager.MoveGameObjectToScene(cameraObject, scene);
            Camera camera = cameraObject.GetComponent<Camera>();
            camera.scene = scene;
            camera.enabled = false;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(57, 91, 110, 255);
            camera.nearClipPlane = 0.01f;
            camera.farClipPlane = 100f;

            GameObject canvasObject = new GameObject("PreviewCanvas", typeof(RectTransform),
                typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            SceneManager.MoveGameObjectToScene(canvasObject, scene);
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1f;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // 고정 시점의 실제 그림 면(16:9 기준 x 31.56~68.44%, y 7.63~92.37%).
            Image surface = Rect("DrawingSurfaceQA", canvasObject.transform).gameObject.AddComponent<Image>();
            PositionTopLeft(surface.rectTransform, 606f, 82f, 708f, 916f);
            surface.color = new Color32(225, 229, 218, 255);
            surface.raycastTarget = false;

            GameObject instance = Object.Instantiate(prefab, canvasObject.transform, false);
            Stretch(instance.GetComponent<RectTransform>());
            RectTransform panel = instance.GetComponentsInChildren<RectTransform>(true)
                .First(item => item.name == "RightPanel");
            // DrawingHud.FitPanel과 같은 식: 그림 면 오른쪽 18px 뒤부터 화면 오른쪽 18px 앞까지.
            float scale = Mathf.Min(1f, (1920f - 18f - (1314f + 18f)) / PanelWidth, (1080f - 48f) / PanelHeight);
            panel.localScale = Vector3.one * scale;
            ApplyPreviewFonts(instance);

            target = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            target.Create();
            camera.targetTexture = target;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = target;
            capture = new Texture2D(1920, 1080, TextureFormat.RGBA32, false);
            capture.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            capture.Apply();

            string absolute = Path.Combine(Application.dataPath, "../" + PreviewPath);
            Directory.CreateDirectory(Path.GetDirectoryName(absolute));
            File.WriteAllBytes(absolute, capture.EncodeToPNG());
            Debug.Log("[DrawingToolUI] 실제 그림 면을 포함한 프리뷰 렌더 완료: Client/" + PreviewPath);
        }
        finally
        {
            RenderTexture.active = previous;
            EditorSceneManager.ClosePreviewScene(scene);
            if (target != null) { target.Release(); Object.DestroyImmediate(target); }
            if (capture != null) Object.DestroyImmediate(capture);
        }
    }

    private static void BuildTopic(RectTransform panel)
    {
        RectTransform topic = Rect("TopicGroup", panel);
        PositionTopLeft(topic, 0f, 0f, PanelWidth, 290f);
        Pic("TopicLeafLeft", topic, Part("Topic/leaf_left"), -22f, 120f, 130f, 143f);
        Pic("TopicLeafRight", topic, Part("Topic/leaf_right"), 478f, 104f, 120f, 149f);
        Pic("TopicCard", topic, Part("Topic/topic_card_background"), 70f, 70f, 460f, 206f);
        Pic("TopicPushpin", topic, Part("Topic/pushpin"), 280f, 58f, 44f, 57f);
        TextMeshProUGUI topicCaption = Label("TopicCaption", topic, "오늘의 주제", 150f, 118f, 300f, 38f, 26f, TextAlignmentOptions.Center);
        topicCaption.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 5.7f);
        TextMeshProUGUI subject = Label("TopicLabel", topic, "거대한 탐정", 104f, 166f, 392f, 68f, 44f,
            TextAlignmentOptions.Center);
        subject.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 5.7f);
        subject.enableAutoSizing = true;
        subject.fontSizeMin = 22f;
        subject.fontSizeMax = 44f;
        subject.textWrappingMode = TextWrappingModes.Normal;
        subject.overflowMode = TextOverflowModes.Ellipsis;
    }

    private static void BuildPalette(RectTransform panel)
    {
        RectTransform palette = Rect("PaletteGroup", panel);
        PositionTopLeft(palette, 0f, 0f, PanelWidth, PanelHeight);
        float[] xs = { 124f, 242f, 360f, 478f };
        float[] ys = { 337f, 432f };
        for (int slot = 0; slot < SlotSprites.Length; slot++)
        {
            RectTransform slotRect = Rect("ColorSlot_" + slot, palette);
            Center(slotRect, xs[slot % 4], ys[slot / 4], 100f, 100f);
            Image ring = Inner("SwatchSelected_" + slot, slotRect, Part("Palette/swatch_selection_ring"),
                0f, 0f, 120f, 120f);
            ring.gameObject.SetActive(false);
            Image swatch = Inner("Swatch_" + slot, slotRect, Part("Palette/swatch_" + SlotSprites[slot]),
                0f, 0f, 100f, 100f);
            swatch.raycastTarget = true;
            ConfigureButton(swatch.gameObject.AddComponent<Button>(), swatch);
        }
    }

    private static void BuildTools(RectTransform panel)
    {
        RectTransform tools = Rect("ToolGroup", panel);
        PositionTopLeft(tools, 0f, 0f, PanelWidth, PanelHeight);
        // 붓 아이콘은 대각선으로 길어 지우개와 같은 크기면 원판을 꽉 채우므로 한 단계 작게 둔다.
        RectTransform brush = ToolButton("BrushButton", "Brush", tools, 184f, 581f,
            Part("Tools/brush_icon"), 148f);
        ToolButton("EraserButton", "Eraser", tools, 423f, 581f, Part("Tools/eraser_icon"), 184f);

        // 붓 종류(B 키/붓 다시 누르기)는 기본 붓이 아닐 때만 작은 종이 꼬리표로 알린다.
        Image tag = Inner("BrushTypeTag", brush, Part("Undo/undo_button_background"), 0f, -88f, 132f, 34f);
        Label("BrushTypeLabel", tag.transform, "스프레이", 4f, 1f, 124f, 32f, 20f, TextAlignmentOptions.Center);
        tag.gameObject.SetActive(false);
    }

    private static RectTransform ToolButton(string name, string prefix, RectTransform parent,
        float cx, float cy, Sprite icon, float iconSize)
    {
        // 원형 투명 영역만 입력을 받는다. 바탕은 선택 상태에 따라 켜고 끈다.
        Image hitArea = Centered(name, parent, SharedSprite("circle-white"), cx, cy, 176f, 176f, true);
        hitArea.color = new Color(1f, 1f, 1f, 0f);
        Image baseNormal = Inner(prefix + "BaseNormal", hitArea.transform, Part("Tools/tool_base_normal"),
            0f, 0f, 213f, 213f);
        Image baseSelected = Inner(prefix + "BaseSelected", hitArea.transform,
            Part("Tools/tool_base_selected_blue"), 0f, 0f, 182f, 182f);
        Image ring = Inner(prefix + "Selected", hitArea.transform, Part("Tools/selection_ring"),
            0f, 0f, 196f, 196f);
        Image iconImage = Inner(prefix + "Icon", hitArea.transform, icon, 0f, 0f, iconSize, iconSize);
        bool selected = prefix == "Brush";
        baseNormal.gameObject.SetActive(!selected);
        baseSelected.gameObject.SetActive(selected);
        ring.gameObject.SetActive(selected);
        ConfigureButton(hitArea.gameObject.AddComponent<Button>(), iconImage);
        return hitArea.rectTransform;
    }

    private static void BuildLineWidth(RectTransform panel)
    {
        Image background = Pic("LineWidthPanel", panel, Part("LineWidth/line_width_background"),
            41f, 684f, 518f, 118f);
        Transform card = background.transform;
        Label("WidthCaption", card, "선 굵기", 30f, 6f, 150f, 34f, 26f, TextAlignmentOptions.MidlineLeft);
        Pic("ThinStrokeIcon", card, Part("LineWidth/thin_stroke_icon"), 7f, 42f, 110f, 55f);
        Pic("ThickStrokeIcon", card, Part("LineWidth/thick_stroke_icon"), 393f, 18f, 100f, 48f);
        Label("WidthPercentLabel", card, "20%", 393f, 68f, 110f, 40f, 30f, TextAlignmentOptions.Center);

        Pic("WidthTrack", card, Part("LineWidth/slider_track"), 114f, 42f, 262f, 20f);
        const float slideLeft = 129f;
        const float slideRight = 361f;
        for (int i = 0; i < 5; i++)
        {
            float x = Mathf.Lerp(slideLeft, slideRight, i / 4f);
            Centered("WidthTick_" + i, card, Part("LineWidth/tick_mark"), x, 88f, 18f, 18f);
        }

        GameObject sliderObject = new GameObject("WidthSlider", typeof(RectTransform), typeof(CanvasRenderer),
            typeof(Image), typeof(Slider));
        sliderObject.transform.SetParent(card, false);
        RectTransform sliderRect = sliderObject.GetComponent<RectTransform>();
        // 가로 Slider는 핸들 세로 앵커를 0~1로 펴므로, 영역 높이를 손잡이 지름과 같게 둔다.
        PositionTopLeft(sliderRect, slideLeft - 29f, 23f, slideRight - slideLeft + 58f, 58f);
        Image hitArea = sliderObject.GetComponent<Image>();
        hitArea.sprite = SharedSprite("rounded-white");
        hitArea.color = new Color(1f, 1f, 1f, 0f);
        hitArea.raycastTarget = true;

        RectTransform slideArea = Rect("HandleSlideArea", sliderRect);
        Stretch(slideArea);
        slideArea.offsetMin = new Vector2(29f, 0f);
        slideArea.offsetMax = new Vector2(-29f, 0f);
        Image handle = Image("Handle", slideArea, Part("LineWidth/slider_knob"), true);
        handle.rectTransform.anchorMin = new Vector2(0f, 0f);
        handle.rectTransform.anchorMax = new Vector2(0f, 1f);
        handle.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        handle.rectTransform.sizeDelta = new Vector2(58f, 0f);

        Slider slider = sliderObject.GetComponent<Slider>();
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.value = 0.2f;
        slider.direction = Slider.Direction.LeftToRight;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.navigation = new Navigation { mode = Navigation.Mode.None };
    }

    private static void BuildUndo(RectTransform panel)
    {
        Image undo = Pic("UndoButton", panel, Part("Undo/undo_button_background"), 45f, 820f, 510f, 106f, true);
        ConfigureButton(undo.gameObject.AddComponent<Button>(), undo);
        Pic("UndoIcon", undo.transform, Part("Undo/undo_icon"), 92f, 13f, 78f, 78f);
        Label("UndoLabel", undo.transform, "한 획 되돌리기", 170f, 24f, 300f, 56f, 36f, TextAlignmentOptions.Center);
    }

    private static void BuildCursor(RectTransform root)
    {
        Image cursor = Image("BrushCursor", root, SharedSprite("circle-white"), false);
        cursor.rectTransform.anchorMin = cursor.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        cursor.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        cursor.rectTransform.sizeDelta = new Vector2(22f, 22f);
        Outline outline = cursor.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.55f);
        outline.effectDistance = new Vector2(2f, -2f);
        cursor.gameObject.SetActive(false);
    }

    private static void ValidatePrefab(GameObject prefab)
    {
        if (prefab.GetComponentInChildren<Canvas>(true) != null)
            throw new InvalidOperationException("Drawing HUD 프리팹은 자체 Canvas를 가지면 안 됩니다.");
        if (prefab.GetComponentsInChildren<Button>(true).Length != 11)
            throw new InvalidOperationException("색 8 + 붓 + 지우개 + Undo 버튼 구성이 맞지 않습니다.");
        if (prefab.GetComponentsInChildren<Slider>(true).Length != 1)
            throw new InvalidOperationException("굵기 Slider가 없거나 중복됐습니다.");
        string[] required =
        {
            "RightPanel", "TopicLabel", "BrushButton", "EraserButton", "BrushSelected", "EraserSelected",
            "BrushTypeTag", "BrushTypeLabel", "WidthSlider", "WidthPercentLabel", "UndoButton",
            "UndoIcon", "UndoLabel", "BrushCursor",
        };
        Transform[] all = prefab.GetComponentsInChildren<Transform>(true);
        foreach (string name in required)
            if (all.Count(t => t.name == name) != 1) throw new MissingReferenceException(name + "이 없거나 중복됐습니다.");
        foreach (Image image in prefab.GetComponentsInChildren<Image>(true))
        {
            if (image.sprite == null) throw new MissingReferenceException("Sprite가 비어 있습니다: " + image.name);
            bool ownsInput = image.GetComponent<Button>() != null || image.GetComponent<Slider>() != null ||
                image.name == "Handle";
            if (image.raycastTarget != ownsInput)
                throw new InvalidOperationException("Raycast Target 설정 오류: " + image.name);
        }
    }

    private static void ConfigureSprites()
    {
        string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { Parts.TrimEnd('/') });
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer)) continue;
            bool dirty = importer.textureType != TextureImporterType.Sprite ||
                importer.spriteImportMode != SpriteImportMode.Single ||
                importer.mipmapEnabled || !importer.alphaIsTransparency ||
                importer.textureCompression != TextureImporterCompression.Uncompressed ||
                importer.npotScale != TextureImporterNPOTScale.None;
            if (!dirty) continue;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.spritePixelsPerUnit = 100f;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 2048;
            importer.SaveAndReimport();
        }
    }

    private static void ConfigureButton(Button button, Graphic target)
    {
        button.targetGraphic = target;
        button.transition = Selectable.Transition.ColorTint;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.94f, 0.94f, 0.94f, 1f);
        colors.selectedColor = Color.white;
        colors.pressedColor = new Color(0.78f, 0.78f, 0.78f, 1f);
        colors.disabledColor = new Color(1f, 1f, 1f, 0.45f);
        colors.fadeDuration = 0.08f;
        button.colors = colors;
    }

    private static RectTransform Rect(string name, Transform parent)
    {
        RectTransform rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    private static Image Pic(string name, Transform parent, Sprite sprite,
        float x, float y, float width, float height, bool raycast = false)
    {
        Image image = Image(name, parent, sprite, raycast);
        PositionTopLeft(image.rectTransform, x, y, width, height);
        return image;
    }

    /// <summary>부모 좌상단 기준 (cx, cy)에 중심을 둔다.</summary>
    private static Image Centered(string name, Transform parent, Sprite sprite,
        float cx, float cy, float width, float height, bool raycast = false)
    {
        Image image = Image(name, parent, sprite, raycast);
        Center(image.rectTransform, cx, cy, width, height);
        return image;
    }

    /// <summary>부모 중심 기준 (dx, dy)에 중심을 둔다. 버튼 안의 겹친 부품용이다.</summary>
    private static Image Inner(string name, Transform parent, Sprite sprite,
        float dx, float dy, float width, float height)
    {
        Image image = Image(name, parent, sprite, false);
        RectTransform rect = image.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(dx, dy);
        rect.sizeDelta = new Vector2(width, height);
        return image;
    }

    private static Image Image(string name, Transform parent, Sprite sprite, bool raycast)
    {
        if (sprite == null) throw new MissingReferenceException("Sprite가 없습니다: " + name);
        Image image = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image))
            .GetComponent<Image>();
        image.transform.SetParent(parent, false);
        image.sprite = sprite;
        image.preserveAspect = false;
        image.raycastTarget = raycast;
        return image;
    }

    private static TextMeshProUGUI Label(string name, Transform parent, string text,
        float x, float y, float width, float height, float fontSize, TextAlignmentOptions alignment)
    {
        TextMeshProUGUI label = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer),
            typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.transform.SetParent(parent, false);
        PositionTopLeft(label.rectTransform, x, y, width, height);
        label.text = text;
        label.fontSize = fontSize;
        label.color = Ink;
        label.alignment = alignment;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Overflow;
        label.raycastTarget = false;
        UIFonts.TryApplyBold(label);
        return label;
    }

    private static Sprite Part(string name)
    {
        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Parts + name + ".png");
        if (sprite == null) throw new FileNotFoundException("RightPanelUI Sprite가 없습니다.", name);
        return sprite;
    }

    private static Sprite SharedSprite(string name)
    {
        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Shared + name + ".png");
        if (sprite == null) throw new FileNotFoundException("공용 Sprite가 없습니다.", name);
        return sprite;
    }

    private static void PositionTopLeft(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
    }

    private static void Center(RectTransform rect, float cx, float cy, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(cx, -cy);
        rect.sizeDelta = new Vector2(width, height);
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void SetLayerRecursively(GameObject root, int layer)
    {
        if (layer < 0) return;
        root.layer = layer;
        foreach (Transform child in root.transform) SetLayerRecursively(child.gameObject, layer);
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = path.Substring(0, path.LastIndexOf('/'));
        string name = path.Substring(path.LastIndexOf('/') + 1);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, name);
    }

    private static void ApplyPreviewFonts(GameObject root)
    {
        foreach (TextMeshProUGUI label in root.GetComponentsInChildren<TextMeshProUGUI>(true))
            UIFonts.TryApplyBold(label);
    }
}
#endif
