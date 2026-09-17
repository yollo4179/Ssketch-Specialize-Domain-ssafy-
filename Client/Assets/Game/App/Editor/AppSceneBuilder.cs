using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class AppSceneBuilder
{
    private const string SceneDirectory = "Assets/Game/App/Scenes";
    private const string StartScenePath = SceneDirectory + "/StartScene.unity";
    private const string LoadingScenePath = SceneDirectory + "/LoadingScene.unity";
    private const string LobbyScenePath = SceneDirectory + "/LobbyScene.unity";
    private const string WaitingRoomScenePath =
        SceneDirectory + "/WaitingRoomScene.unity";
    private const string InGameScenePath = SceneDirectory + "/InGameScene.unity";
    private const string PrefabCatalogPath =
        "Assets/Game/Infrastructure/AssetManagement/Catalogs/PrefabCatalog.asset";

    private static readonly string[] AppScenePaths =
    {
        StartScenePath,
        LoadingScenePath,
        LobbyScenePath,
        WaitingRoomScenePath,
        InGameScenePath
    };

    [MenuItem("Tools/Game/Scenes/Rebuild App Scenes")]
    public static void BuildAll()
    {
        LoadingSceneBuilder.Build();
        BuildPlaceholderScene<LobbyEntryPoint>(
            LobbyScenePath,
            "@LobbyEntryPoint");
        BuildPlaceholderScene<WaitingRoomEntryPoint>(
            WaitingRoomScenePath,
            "@WaitingRoomEntryPoint");
        RegisterInBuildSettings();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        LogPrinter.Log(LogTag.SceneBuilder, "App scenes rebuilt and registered in Build Settings.");
    }

    public static SceneAppBootstrap AddBootstrap(GameObject target)
    {
        if (target == null)
        {
            throw new ArgumentNullException(nameof(target));
        }

        PrefabCatalog prefabCatalog =
            AssetDatabase.LoadAssetAtPath<PrefabCatalog>(PrefabCatalogPath);
        if (prefabCatalog == null)
        {
            throw new InvalidOperationException(
                $"PrefabCatalog을 찾을 수 없습니다: {PrefabCatalogPath}");
        }

        SceneAppBootstrap bootstrap =
            target.GetComponent<SceneAppBootstrap>()
            ?? target.AddComponent<SceneAppBootstrap>();
        SerializedObject serializedBootstrap =
            new SerializedObject(bootstrap);
        serializedBootstrap.FindProperty("_prefabCatalog").objectReferenceValue =
            prefabCatalog;
        serializedBootstrap.ApplyModifiedPropertiesWithoutUndo();
        return bootstrap;
    }

    private static void BuildPlaceholderScene<TEntryPoint>(
        string scenePath,
        string entryPointName)
        where TEntryPoint : MonoBehaviour
    {
        Scene scene = EditorSceneManager.NewScene(
            NewSceneSetup.DefaultGameObjects,
            Application.isBatchMode
                ? NewSceneMode.Single
                : NewSceneMode.Additive);

        GameObject entryObject = new GameObject(
            entryPointName,
            typeof(TEntryPoint));
        AddBootstrap(entryObject);

        EditorSceneManager.SaveScene(scene, scenePath);
        if (!Application.isBatchMode)
        {
            EditorSceneManager.CloseScene(scene, true);
        }
    }

    private static void RegisterInBuildSettings()
    {
        foreach (string scenePath in AppScenePaths)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) == null)
            {
                throw new InvalidOperationException(
                    $"Build Settings에 등록할 씬이 없습니다: {scenePath}");
            }
        }

        HashSet<string> appScenePathSet = new HashSet<string>(AppScenePaths);
        List<EditorBuildSettingsScene> otherScenes =
            EditorBuildSettings.scenes
                .Where(scene => !appScenePathSet.Contains(scene.path))
                .ToList();

        List<EditorBuildSettingsScene> scenes = AppScenePaths
            .Select(path => new EditorBuildSettingsScene(path, true))
            .Concat(otherScenes)
            .ToList();

        EditorBuildSettings.scenes = scenes.ToArray();
    }
}
