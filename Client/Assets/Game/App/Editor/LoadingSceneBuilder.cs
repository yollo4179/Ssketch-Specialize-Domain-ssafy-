using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class LoadingSceneBuilder
{
    private const string PreviewSessionKey = "SSketch.LoadingScenePreview";

    private const string LoadingScenePath =
        "Assets/Game/App/Scenes/LoadingScene.unity";

    private const string StartScenePath =
        "Assets/Game/App/Scenes/StartScene.unity";

    private const string DayBackdropPath =
        "Assets/Game/UI/StartScene/Textures/MainPage/back_ground.png";

    private const string NightBackdropPath =
        "Assets/Game/UI/StartScene/Textures/MainPage/Night/night_background.png";

    private const string ProgressBoardPath =
        "Assets/Game/UI/StartScene/Textures/MainPage/select_blank_v4.png";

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
        Stretch(viewObject.GetComponent<RectTransform>());

        SerializedObject view = new SerializedObject(viewObject.GetComponent<UI_Loading>());
        view.FindProperty("_dayBackdrop").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<Sprite>(DayBackdropPath);
        view.FindProperty("_nightBackdrop").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<Sprite>(NightBackdropPath);
        view.FindProperty("_progressBoardSprite").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<Sprite>(ProgressBoardPath);
        view.ApplyModifiedPropertiesWithoutUndo();

        SerializedObject entry = new SerializedObject(
            entryObject.GetComponent<LoadingSceneEntryPoint>());
        entry.FindProperty("_loadingView").objectReferenceValue =
            viewObject.GetComponent<UI_Loading>();
        entry.ApplyModifiedPropertiesWithoutUndo();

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

    [MenuItem("Tools/Game UI/Preview Loading Progress (5 Seconds)")]
    public static void PreviewProgress()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            LogPrinter.LogWarning("Play Mode를 종료한 뒤 로딩 미리보기를 실행해 주세요.");
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        EditorSceneManager.OpenScene(LoadingScenePath, OpenSceneMode.Single);
        SessionState.SetBool(PreviewSessionKey, true);
        EditorApplication.isPlaying = true;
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
