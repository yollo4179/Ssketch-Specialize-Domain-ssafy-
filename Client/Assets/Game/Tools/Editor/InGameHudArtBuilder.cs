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

/// <summary>v8 artwork import and visual-only prefabs. Never wires gameplay or edits an existing scene.</summary>
public static class InGameHudArtBuilder
{
    internal const string TextureFolder = "Assets/Game/UI/Shared/Textures/Woodland/";
    private const string PrefabFolder = "Assets/Game/UI/InGame/Prefabs/Visuals/";
    private const string FontFolder = "Assets/Game/Shared/Fonts/Resources/Fonts/";
    private static readonly Color Ink = Hex("3e3023");
    private static readonly Color Muted = Hex("746249");
    [Serializable] private class Manifest { public SpriteSpec[] sprites; }
    [Serializable] private class SpriteSpec { public string name; public int width, height, border; public string kind; }

    [MenuItem("Tools/SSketch/InGame HUD Art/Import and Build Visual Prefabs")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode first.");
        var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(TextureFolder + "sprites.json"));
        foreach (var entry in manifest.sprites)
        {
            string path = TextureFolder + entry.name + ".png";
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 200;
            importer.spriteBorder = Vector4.one * entry.border;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.isReadable = false;
            importer.sRGBTexture = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 2048;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }
        Directory.CreateDirectory(PrefabFolder);
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        // All temporary objects belong to an isolated preview scene, never StartScene.
        var preview = EditorSceneManager.NewPreviewScene();
        try
        {
            Save(Palette(preview));
            Save(Toolbar(preview));
            Save(Qte(preview));
        }
        finally { EditorSceneManager.ClosePreviewScene(preview); }
        Debug.Log(Validate());
    }

    internal static Color Hex(string value) { Color c; ColorUtility.TryParseHtmlString("#" + value, out c); return c; }
    internal static RectTransform Rect(string name, Transform parent, float x, float y, float w, float h)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
        return rt;
    }
    internal static RectTransform Root(string name, Scene scene, float w, float h)
    {
        var root = Rect(name, null, 0, 0, w, h);
        root.gameObject.SetActive(false); // No shared dynamic-font mutation during authoring.
        SceneManager.MoveGameObjectToScene(root.gameObject, scene);
        return root;
    }
    internal static Image Pic(string name, Transform parent, string sprite, float x, float y, float w, float h, float multiplier = 1)
    {
        var image = Rect(name, parent, x, y, w, h).gameObject.AddComponent<Image>();
        image.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(TextureFolder + sprite + ".png");
        if (!image.sprite) throw new InvalidOperationException("Missing sprite: " + sprite);
        image.type = image.sprite.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple;
        image.pixelsPerUnitMultiplier = multiplier;
        image.preserveAspect = image.type == Image.Type.Simple;
        image.raycastTarget = false;
        return image;
    }
    internal static TextMeshProUGUI Label(string name, Transform parent, string value, float x, float y, float w, float h,
        float size, bool bold = false, Color? color = null, TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft)
    {
        var text = Rect(name, parent, x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
        text.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontFolder + (bold ? "HeritageCare Bold SDF.asset" : "HeritageCare SDF.asset"));
        text.text = value;
        text.fontSize = size;
        text.color = color ?? Ink;
        text.alignment = align;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Ellipsis;
        text.raycastTarget = false;
        return text;
    }
    internal static void Key(Transform parent, string name, string text, float x, float y, float w = 30, float h = 31)
    {
        var key = Pic(name, parent, "keycap", x, y, w, h);
        Label("Label", key.transform, text, 1, 0, w - 2, h - 2, 21, true, null, TextAlignmentOptions.Center);
    }
    private static RectTransform Palette(Scene scene)
    {
        var root = Root("PF_InGamePaletteVisual", scene, 320, 342);
        Pic("BrushIcon", root, "icon-brush", 0, 2, 27, 27).color = Hex("fff2d3");
        Label("Title", root, "나의 화구", 35, 0, 162, 34, 27, true, Hex("fff2d3"));
        Label("SelectedColorLabel", root, "검정 · 1", 207, 0, 113, 34, 21, false, Hex("fff2d3"), TextAlignmentOptions.MidlineRight);
        var board = Pic("PaletteBoard", root, "palette", 0, 42, 320, 300).transform;
        var names = new[] { "black", "red", "orange", "yellow", "green", "blue", "purple", "white" };
        float[] xs = { 39, 20, 44, 121, 207, 249, 172, 106 };
        float[] ys = { 41, 110, 183, 229, 205, 130, 96, 108 };
        for (int i = 0; i < names.Length; i++)
        {
            var slot = Rect("ColorSlot_" + (i + 1), board, xs[i], ys[i], 50, 48);
            Pic("Paint", slot, "paint-" + names[i], 0, 0, 50, 48);
            var ring = Pic("SelectedRing", slot, "paint-selected-ring", -8, -8, 66, 64);
            var check = Pic("SelectedCheck", slot, "icon-check", 14, 12, 23, 23);
            ring.gameObject.SetActive(i == 0);
            check.gameObject.SetActive(i == 0);
            Key(slot, "KeyHint", (i + 1).ToString(), 32, 28, 26, 28);
        }
        var stamp = Label("Stamp", board, "SSketch", 131, 167, 100, 26, 21, false, Hex("8c734b"));
        stamp.rectTransform.localRotation = Quaternion.Euler(0, 0, 9);
        return root;
    }
    private static RectTransform Toolbar(Scene scene)
    {
        var root = Root("PF_InGameDrawingToolbarVisual", scene, 320, 484);
        Pic("PaperFrame", root, "paper-frame", 0, 0, 320, 484);
        Label("Title", root, "도구", 24, 23, 80, 31, 25, true);
        Key(root, "CycleKey", "B", 181, 23);
        Label("CycleHint", root, "바꾸기", 220, 23, 76, 31, 20);
        var icons = new[] { "brush", "spray", "pen" };
        for (int i = 0; i < 3; i++)
        {
            var tool = Pic("Tool_" + icons[i], root, i == 0 ? "tool-selected" : "tool-normal", 24 + i * 94, 68, 84, 54);
            Pic("Icon", tool.transform, "icon-" + icons[i], 27, 12, 30, 30).color = Hex(i == 0 ? "873e2e" : "705338");
        }
        Label("ToolName", root, "일반 붓", 24, 135, 272, 37, 27, true);
        Label("ToolDescription", root, "부드럽게 이어 그리기", 24, 173, 272, 25, 20, false, Muted);
        var eraser = Pic("EraserState", root, "inset", 24, 210, 272, 48);
        Pic("Icon", eraser.transform, "icon-eraser", 10, 12, 24, 24).color = Ink;
        Label("Label", eraser.transform, "지우개", 42, 5, 78, 36, 23);
        Key(eraser.transform, "KeyHint", "X", 132, 8);
        Label("State", eraser.transform, "OFF", 208, 8, 53, 31, 19, false, Muted, TextAlignmentOptions.MidlineRight);
        Label("WidthLabel", root, "다음 선 굵기", 24, 276, 200, 27, 21);
        Label("WidthValue", root, "20%", 224, 276, 72, 27, 20, false, Muted, TextAlignmentOptions.MidlineRight);
        Pic("WidthTrack", root, "rounded-white", 24, 322, 272, 6).color = Hex("ded9c9");
        Pic("WidthFill", root, "rounded-white", 24, 322, 54, 6).color = Hex("a4553d");
        Pic("WidthThumb", root, "circle-white", 70, 317, 16, 16).color = Hex("a4553d");
        var preview = Pic("StrokePreview", root, "rounded-white", 24, 348, 272, 40);
        preview.color = Hex("fff6e1");
        Pic("Stroke", preview.transform, "rounded-white", 10, 17, 67, 6).color = Hex("1f1c21");
        Label("WheelHint", preview.transform, "휠로 조절", 131, 6, 131, 28, 20, false, Muted, TextAlignmentOptions.MidlineRight);
        Pic("Divider", root, "rounded-white", 24, 408, 272, 1).color = Hex("ded1b2");
        var undo = Rect("UndoDisabled", root, 24, 419, 272, 32);
        undo.gameObject.AddComponent<CanvasGroup>().alpha = .55f;
        Pic("Icon", undo, "icon-undo", 0, 5, 22, 22).color = Ink;
        Label("Label", undo, "한 획 되돌리기", 28, 0, 166, 32, 20);
        Key(undo, "KeyHint", "Ctrl+Z", 203, 0, 69, 31);
        return root;
    }
    private static RectTransform Qte(Scene scene)
    {
        var root = Root("PF_InGameQteVisual", scene, 520, 112);
        Pic("WoodFrame", root, "wood-frame", 0, 0, 520, 112, 20f / 12f);
        Label("Title", root, "자물쇠 풀기", 22, 12, 330, 28, 22, true);
        Label("RemainingTime", root, "3.2초", 394, 9, 104, 34, 24, true, null, TextAlignmentOptions.MidlineRight);
        var letters = new[] { "W", "A", "S", "D", "W", "D", "A", "S", "W", "A" };
        for (int i = 0; i < 10; i++)
        {
            var key = Pic("Key_" + (i + 1), root, i < 4 ? "qte-done" : i == 4 ? "qte-next" : "qte-pending", 33 + i * 46, 47, 40, 40);
            Label("Label", key.transform, letters[i], 0, 0, 40, 38, 25, false,
                Hex(i < 4 ? "244c30" : i == 4 ? "544022" : "30333a"), TextAlignmentOptions.Center);
            if (i < 4) Pic("DoneCheck", key.transform, "icon-check", 27, 27, 11, 11).color = Hex("244c30");
            if (i == 4) Pic("NextUnderline", key.transform, "rounded-white", 10, 33, 20, 3).color = Hex("9e4d31");
        }
        Pic("TimeTrack", root, "rounded-white", 22, 94, 476, 6).color = Hex("96794d");
        Pic("TimeFill", root, "rounded-white", 22, 94, 305, 6).color = Hex("f4df9c");
        return root;
    }
    internal static void Save(RectTransform root, string folder = PrefabFolder)
    {
        // Save active root without enabling TMP in the temporary scene.
        var parent = new GameObject("InactiveAuthoringRoot");
        SceneManager.MoveGameObjectToScene(parent, root.gameObject.scene);
        parent.SetActive(false);
        root.SetParent(parent.transform, false);
        root.gameObject.SetActive(true);
        bool success;
        Directory.CreateDirectory(folder);
        PrefabUtility.SaveAsPrefabAsset(root.gameObject, folder + root.name + ".prefab", out success);
        UnityEngine.Object.DestroyImmediate(parent);
        if (!success) throw new InvalidOperationException("Prefab save failed.");
    }

    [MenuItem("Tools/SSketch/InGame HUD Art/Validate")]
    public static void LogValidation() { Debug.Log(Validate()); }
    public static string Validate()
    {
        var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(TextureFolder + "sprites.json"));
        int images = 0, labels = 0;
        foreach (var spec in manifest.sprites)
        {
            string path = TextureFolder + spec.name + ".png";
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            var ts = new TextureImporterSettings(); ti.ReadTextureSettings(ts);
            if (!sprite || sprite.rect.width != spec.width || sprite.rect.height != spec.height ||
                sprite.border != Vector4.one * spec.border || sprite.pixelsPerUnit != 200 || ti.mipmapEnabled ||
                !ti.alphaIsTransparency || ti.textureCompression != TextureImporterCompression.Uncompressed ||
                ts.spriteMeshType != SpriteMeshType.FullRect || ti.npotScale != TextureImporterNPOTScale.None)
                throw new InvalidOperationException("Import mismatch: " + path);
        }
        foreach (var path in Directory.GetFiles(PrefabFolder, "PF_InGame*Visual.prefab"))
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(path.Replace('\\', '/'));
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) != 0)
                    throw new InvalidOperationException("Missing script: " + t.name);
            foreach (var image in root.GetComponentsInChildren<Image>(true))
            { if (!image.sprite || image.raycastTarget) throw new InvalidOperationException("Invalid visual image."); images++; }
            foreach (var label in root.GetComponentsInChildren<TMP_Text>(true))
            { if (!label.font || label.raycastTarget) throw new InvalidOperationException("Invalid visual text."); labels++; }
            if (root.GetComponentInChildren<Canvas>(true) || root.GetComponentInChildren<Selectable>(true))
                throw new InvalidOperationException("Visual prefab must not own Canvas or input.");
        }
        return "HUD art validated: " + manifest.sprites.Length + " sprites, " + images + " Images, " + labels + " TMP labels. Visual only; no gameplay wiring.";
    }

    [MenuItem("Tools/SSketch/InGame HUD Art/Render and Validate Preview")]
    public static void RenderPreview()
    {
        Validate();
        var scene = EditorSceneManager.NewPreviewScene();
        var previousRt = RenderTexture.active;
        RenderTexture rt = null;
        Texture2D capture = null;
        TMP_FontAsset regular = null, bold = null;
        try
        {
            var cameraObject = new GameObject("HUD Art Preview Camera", typeof(Camera));
            SceneManager.MoveGameObjectToScene(cameraObject, scene);
            var camera = cameraObject.GetComponent<Camera>();
            camera.scene = scene;
            camera.enabled = false;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Hex("343c32");
            camera.orthographic = true;
            camera.nearClipPlane = .01f;
            camera.farClipPlane = 100;
            camera.allowHDR = false;
            camera.allowMSAA = false;
            var lightObject = new GameObject("Preview Light", typeof(Light));
            lightObject.GetComponent<Light>().type = LightType.Directional;
            SceneManager.MoveGameObjectToScene(lightObject, scene);

            var canvasObject = new GameObject("Visual Review Canvas", typeof(RectTransform));
            canvasObject.SetActive(false);
            SceneManager.MoveGameObjectToScene(canvasObject, scene);
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1;
            canvas.referencePixelsPerUnit = 100;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.referencePixelsPerUnit = 100;
            var content = canvasObject.transform;

            string[] names = { "PF_InGamePaletteVisual", "PF_InGameDrawingToolbarVisual", "PF_InGameQteVisual" };
            Vector2[] positions = { new Vector2(48, 48), new Vector2(48, 410), new Vector2(448, 550) };
            for (int i = 0; i < names.Length; i++)
            {
                var instance = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFolder + names[i] + ".prefab"), content, false);
                instance.name = names[i];
                instance.GetComponent<RectTransform>().anchoredPosition = new Vector2(positions[i].x, -positions[i].y);
            }
            Label("ReviewTitle", content, "SSketch · Unity UI 에셋", 448, 48, 690, 50, 36, true, Hex("fff2d3"));
            Label("ReviewSubtitle", content, "신규 목재 · 34개 스프라이트 · 조립형 프리팹 3종", 448, 108, 740, 34, 23, false, Hex("d5c9ad"));
            Pic("WideWood", content, "wood-frame", 448, 175, 680, 82, 20f / 16f);
            Label("WoodLabel", content, "목재 프레임 · 9-slice", 476, 191, 624, 50, 30, true);
            Pic("WidePaper", content, "paper-frame", 448, 282, 680, 72, 18f / 12f);
            Label("PaperLabel", content, "크기를 바꿔도 모서리는 유지됩니다", 476, 294, 624, 46, 25);
            for (int i = 0; i < 3; i++)
            {
                Pic("State_" + i, content, i == 0 ? "tool-selected" : "tool-normal", 448 + i * 104, 392, 88, 62);
                Pic("StateIcon_" + i, content, "icon-" + new[] { "brush", "spray", "pen" }[i], 477 + i * 104, 408, 30, 30).color = Ink;
            }
            Label("StateCaption", content, "도구 선택 / 기본 상태", 448, 466, 600, 35, 22, false, Hex("d5c9ad"));
            Label("QteCaption", content, "완료 · 다음 입력 · 대기 상태 분리", 448, 681, 680, 35, 22, false, Hex("d5c9ad"));
            string[] icons = { "brush", "spray", "pen", "eraser", "undo", "sun", "moon", "lock", "bell", "gun", "star", "check" };
            for (int i = 0; i < icons.Length; i++)
                Pic("IconSample_" + icons[i], content, "icon-" + icons[i], 448 + i * 56, 757, 32, 32).color = Hex("ead7ae");
            Label("Footer", content, "텍스트와 키 표시는 TMP · 게임 동작 연결 전 시각 전용", 448, 840, 740, 40, 22, false, Hex("d5c9ad"));

            // Preview-only fonts: never populate or save the user's dirty shared TMP atlas.
            regular = TMP_FontAsset.CreateFontAsset(AssetDatabase.LoadAssetAtPath<Font>(FontFolder + "HeritageCare-Regular.ttf"));
            bold = TMP_FontAsset.CreateFontAsset(AssetDatabase.LoadAssetAtPath<Font>(FontFolder + "HeritageCare-Bold.ttf"));
            foreach (var label in canvasObject.GetComponentsInChildren<TMP_Text>(true))
                label.font = label.font.name.Contains("Bold") ? bold : regular;
            rt = new RenderTexture(1280, 960, 24, RenderTextureFormat.ARGB32);
            rt.Create();
            camera.targetTexture = rt;
            canvasObject.SetActive(true);
            Canvas.ForceUpdateCanvases();
            var overflow = new System.Collections.Generic.List<string>();
            foreach (var label in canvasObject.GetComponentsInChildren<TMP_Text>())
            {
                label.ForceMeshUpdate();
                if (label.isTextOverflowing || label.isTextTruncated)
                    overflow.Add(label.transform.parent.name + "/" + label.name + ": " + label.text);
            }
            if (overflow.Count > 0) throw new InvalidOperationException("Text overflow: " + string.Join("; ", overflow));
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = rt;
            capture = new Texture2D(1280, 960, TextureFormat.RGBA32, false);
            capture.ReadPixels(new Rect(0, 0, 1280, 960), 0, 0);
            capture.Apply();
            string output = Path.GetFullPath("Art/UI/Prototypes/InGameHUD/unity-ui-assets-preview.png");
            File.WriteAllBytes(output, capture.EncodeToPNG());
            Debug.Log("HUD art rendered with zero truncated/overflowing TMP labels: " + output);
        }
        finally
        {
            RenderTexture.active = previousRt;
            EditorSceneManager.ClosePreviewScene(scene);
            if (rt) { rt.Release(); UnityEngine.Object.DestroyImmediate(rt); }
            if (capture) UnityEngine.Object.DestroyImmediate(capture);
            DestroyPreviewFont(regular);
            DestroyPreviewFont(bold);
        }
    }
    private static void DestroyPreviewFont(TMP_FontAsset font)
    {
        if (!font) return;
        foreach (var texture in font.atlasTextures) if (texture) UnityEngine.Object.DestroyImmediate(texture);
        if (font.material) UnityEngine.Object.DestroyImmediate(font.material);
        UnityEngine.Object.DestroyImmediate(font);
    }
}
#endif
