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

        MessageRegistry registry = MessageRegistry.CreateDefault();
        IMessageSerializer serializer = new BinaryMessageSerializer(registry);
        MessageDispatcher dispatcher = new MessageDispatcher();
        MainThreadMessageQueue queue = new MainThreadMessageQueue();
        NetworkDebugStream networkDebug = new NetworkDebugStream();
        INetworkClient network = new TcpNetworkClient(
            new TcpTransport(),
            new PacketEncoder(NetworkLimits.Default),
            new PacketDecoder(NetworkLimits.Default),
            serializer,
            registry,
            dispatcher,
            queue,
            new NetworkRequestManager(),
            networkDebug);
        return new AppServices(
            uiManager,
            sceneFlowManager,
            inputManager,
            assetManager,
            prefabFactory,
            poolManager,
            network,
            networkDebug);
    }
}
