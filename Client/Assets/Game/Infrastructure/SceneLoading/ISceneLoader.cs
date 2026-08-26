using UnityEngine;

public interface ISceneLoader
{
    void Load(string sceneName);
    AsyncOperation LoadAsync(string sceneName);
}
