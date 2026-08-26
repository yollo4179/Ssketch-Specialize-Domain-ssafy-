public static class AppCompositionRoot
{
    public static AppServices Build(
        UIRoot uiRoot,
        PrefabCatalog prefabCatalog)
    {
        UIManager uiManager = new UIManager(uiRoot);
        SceneFlowManager sceneFlowManager = new SceneFlowManager(
            new UnitySceneLoader());
        InputManager inputManager = new InputManager();
        AssetManager assetManager = new AssetManager(prefabCatalog);
        PrefabFactory prefabFactory = new PrefabFactory(assetManager);
        PoolManager poolManager = new PoolManager(prefabFactory);

        return new AppServices(
            uiManager,
            sceneFlowManager,
            inputManager,
            assetManager,
            prefabFactory,
            poolManager);
    }
}
