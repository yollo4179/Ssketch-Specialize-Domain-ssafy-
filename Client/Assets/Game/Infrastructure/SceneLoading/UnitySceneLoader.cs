using System;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class UnitySceneLoader : ISceneLoader
{
    public void Load(string sceneName)
    {
        ValidateSceneName(sceneName);
        SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
    }

    public AsyncOperation LoadAsync(string sceneName)
    {
        ValidateSceneName(sceneName);

        AsyncOperation operation = SceneManager.LoadSceneAsync(
            sceneName,
            LoadSceneMode.Single);

        return operation ?? throw new InvalidOperationException(
            $"씬 비동기 로딩을 시작하지 못했습니다: {sceneName}");
    }

    private static void ValidateSceneName(string sceneName)
    {
        if (string.IsNullOrWhiteSpace(sceneName))
        {
            throw new ArgumentException(
                "씬 이름은 비어 있을 수 없습니다.",
                nameof(sceneName));
        }
    }
}
