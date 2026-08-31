public static class AppCompositionRoot
{
    /// <param name="projectConfig">
    /// 서버 접속·heartbeat 수치입니다. 비어 있으면 코드 기본값(5초/15초)으로 돕니다.
    /// </param>
    public static AppServices Build(
        UIRoot uiRoot,
        PrefabCatalog prefabCatalog,
        ProjectConfig projectConfig = null)
    {
        UIManager uiManager = new UIManager(uiRoot);
        SceneFlowManager sceneFlowManager = new SceneFlowManager(
            new UnitySceneLoader());
        InputManager inputManager = new InputManager();
        AssetManager assetManager = new AssetManager(prefabCatalog);
        PrefabFactory prefabFactory = new PrefabFactory(assetManager);
        PoolManager poolManager = new PoolManager(prefabFactory);

        // 조립 절차는 NetworkClientFactory가 갖는다 — 앱과 테스트가 같은 구성을 쓰기 위해서다.
        INetworkClient network = NetworkClientFactory.Create(
            NetworkLimits.Default,
            projectConfig != null ? projectConfig.CreateHeartbeatOptions() : HeartbeatOptions.Disabled);
        return new AppServices(
            uiManager,
            sceneFlowManager,
            inputManager,
            assetManager,
            prefabFactory,
            poolManager,
            network);
    }
}
