using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class LoadingSceneBuilder
{
    private const string LoadingScenePath =
        "Assets/Game/App/Scenes/LoadingScene.unity";

    private const string StartScenePath =
        "Assets/Game/App/Scenes/StartScene.unity";

    private const string CommonFontPath =
        "Assets/Game/Shared/Fonts/Resources/Fonts/StartFont SDF.asset";

    [MenuItem("Tools/Game UI/Rebuild Loading Scene")]
    public static void Build()
    {
        Scene scene = EditorSceneManager.NewScene(
            NewSceneSetup.EmptyScene,
            Application.isBatchMode
                ? NewSceneMode.Single
                : NewSceneMode.Additive);

        GameObject entryObject = new GameObject(
            "LoadingSceneEntryPoint",
            typeof(LoadingSceneEntryPoint));
        AppSceneBuilder.AddBootstrap(entryObject);

        GameObject viewObject = new GameObject(
            "UI_Loading",
            typeof(RectTransform),
            typeof(UI_Loading));

        RectTransform viewRect = viewObject.GetComponent<RectTransform>();
        Stretch(viewRect);

        Image background = CreateImage(
            "Background",
            viewRect,
            new Color(0.035f, 0.045f, 0.075f, 1f));
        Stretch(background.rectTransform);
        background.raycastTarget = true;

        Slider progressSlider = CreateProgressSlider(viewRect);
        TextMeshProUGUI progressLabel = CreateProgressLabel(viewRect);

        SerializedObject entry = new SerializedObject(
            entryObject.GetComponent<LoadingSceneEntryPoint>());
        entry.FindProperty("_loadingView").objectReferenceValue =
            viewObject.GetComponent<UI_Loading>();
        entry.ApplyModifiedPropertiesWithoutUndo();

        progressSlider.value = 0f;
        progressLabel.text = "0%";

        EditorSceneManager.SaveScene(scene, LoadingScenePath);
        if (!Application.isBatchMode)
        {
            EditorSceneManager.CloseScene(scene, true);
        }
        RegisterInBuildSettings();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        LogPrinter.Log(LogTag.SceneBuilder, $"Loading scene rebuilt: {LoadingScenePath}");
    }

    private static Slider CreateProgressSlider(Transform parent)
    {
        GameObject sliderObject = new GameObject(
            "ProgressSlider",
            typeof(RectTransform),
            typeof(Slider));
        sliderObject.transform.SetParent(parent, false);

        RectTransform sliderRect = sliderObject.GetComponent<RectTransform>();
        sliderRect.anchorMin = new Vector2(0.2f, 0.43f);
        sliderRect.anchorMax = new Vector2(0.8f, 0.48f);
        sliderRect.offsetMin = Vector2.zero;
        sliderRect.offsetMax = Vector2.zero;

        Image track = CreateImage(
            "Track",
            sliderRect,
            new Color(1f, 1f, 1f, 0.18f));
        Stretch(track.rectTransform);

        GameObject fillAreaObject = new GameObject(
            "FillArea",
            typeof(RectTransform));
        fillAreaObject.transform.SetParent(sliderRect, false);
        RectTransform fillArea = fillAreaObject.GetComponent<RectTransform>();
        Stretch(fillArea);
        fillArea.offsetMin = new Vector2(4f, 4f);
        fillArea.offsetMax = new Vector2(-4f, -4f);

        Image fill = CreateImage(
            "Fill",
            fillArea,
            new Color(0.3f, 0.85f, 1f, 1f));
        Stretch(fill.rectTransform);

        Slider slider = sliderObject.GetComponent<Slider>();
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.wholeNumbers = false;
        slider.transition = Selectable.Transition.None;
        slider.targetGraphic = track;
        slider.fillRect = fill.rectTransform;
        slider.handleRect = null;
        slider.direction = Slider.Direction.LeftToRight;

        return slider;
    }

    private static TextMeshProUGUI CreateProgressLabel(Transform parent)
    {
        GameObject labelObject = new GameObject(
            "ProgressLabel",
            typeof(RectTransform),
            typeof(TextMeshProUGUI));
        labelObject.transform.SetParent(parent, false);

        RectTransform labelRect = labelObject.GetComponent<RectTransform>();
        labelRect.anchorMin = new Vector2(0.35f, 0.5f);
        labelRect.anchorMax = new Vector2(0.65f, 0.58f);
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;

        TextMeshProUGUI label = labelObject.GetComponent<TextMeshProUGUI>();
        label.alignment = TextAlignmentOptions.Center;
        label.fontSize = 40f;
        label.color = Color.white;
        label.raycastTarget = false;

        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
            CommonFontPath);
        if (font != null)
        {
            label.font = font;
            label.fontSharedMaterial = font.material;
        }

        return label;
    }

    private static Image CreateImage(
        string name,
        Transform parent,
        Color color)
    {
        GameObject imageObject = new GameObject(
            name,
            typeof(RectTransform),
            typeof(Image));
        imageObject.transform.SetParent(parent, false);

        Image image = imageObject.GetComponent<Image>();
        image.color = color;
        return image;
    }

    private static void Stretch(RectTransform rectTransform)
    {
        rectTransform.anchorMin = Vector2.zero;
        rectTransform.anchorMax = Vector2.one;
        rectTransform.offsetMin = Vector2.zero;
        rectTransform.offsetMax = Vector2.zero;
    }

    private static void RegisterInBuildSettings()
    {
        List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes
            .Where(scene => scene.path != LoadingScenePath)
            .ToList();

        int startIndex = scenes.FindIndex(scene => scene.path == StartScenePath);
        int insertionIndex = startIndex >= 0 ? startIndex + 1 : 0;
        scenes.Insert(
            insertionIndex,
            new EditorBuildSettingsScene(LoadingScenePath, true));

        EditorBuildSettings.scenes = scenes.ToArray();
    }
}
