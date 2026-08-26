using System;

public static class SceneCatalog
{
    public static string GetSceneName(eSceneId sceneId)
    {
        return sceneId switch
        {
            eSceneId.Start => "StartScene",
            eSceneId.Loading => "LoadingScene",
            eSceneId.InGame => "InGameScene",
            _ => throw new ArgumentOutOfRangeException(
                nameof(sceneId), sceneId, "등록되지 않은 씬 ID입니다.")
        };
    }
}
