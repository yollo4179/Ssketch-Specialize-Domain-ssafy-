using UnityEngine;

public sealed class FusionSceneLoader : ISceneLoader
{
    private readonly UnitySceneLoader _fallback = new UnitySceneLoader();

    public void Load(string sceneName)
    {
        _fallback.Load(sceneName);
    }

    public AsyncOperation LoadAsync(string sceneName)
    {
        return _fallback.LoadAsync(sceneName);
    }
}
