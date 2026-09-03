public static class AppCompositionRoot
{
    /// <param name="projectConfig">
    /// 서버 접속·heartbeat 수치입니다. 비어 있으면 코드 기본값으로 돕니다.
    /// </param>
    public static AppServices Build(
        UIRoot uiRoot,
        PrefabCatalog prefabCatalog,
        ProjectConfig projectConfig)
    {
        if (projectConfig == null)
        {
            throw new System.ArgumentNullException(
                nameof(projectConfig),
                "GameInstance에 ProjectConfig Asset이 연결되지 않았습니다.");
        }
        UIManager uiManager = new UIManager(uiRoot);
        SceneFlowManager sceneFlowManager = new SceneFlowManager(
            new UnitySceneLoader());
        InputManager inputManager = new InputManager();
        AssetManager assetManager = new AssetManager(prefabCatalog);
        PrefabFactory prefabFactory = new PrefabFactory(assetManager);
        PoolManager poolManager = new PoolManager(prefabFactory);

        // 디버그 스트림은 네트워크 클라이언트와 AppServices가 같은 인스턴스를 봐야 하므로
        // 여기서 만들어 양쪽에 넘긴다.
        NetworkDebugStream networkDebug = new NetworkDebugStream();

        // 나머지 조립 절차는 NetworkClientFactory가 갖는다 — 앱과 테스트가 같은 구성을
        // 쓰기 위해서다.
        INetworkClient network = NetworkClientFactory.Create(
            NetworkLimits.Default,
            networkDebug);
        IUdpNetworkClient udpNetwork = NetworkClientFactory.CreateUdp(
            new NetworkLimits(1200 - PacketHeader.Size, 1200),
            networkDebug);

        UserSessionManager userSession = new UserSessionManager();
        UserProfileManager userProfileManager = new UserProfileManager();
        userProfileManager.Initialize();
        LoginService login = new LoginService(network, udpNetwork, projectConfig, userSession);
        LobbyService lobby = new LobbyService(network, userSession);
        RoomService room = new RoomService(network, userSession, lobby);
        ChatService chat = new ChatService(network);
        IVivoxSdkGateway vivox = new VivoxSdkGateway(
            projectConfig.VivoxServer,
            projectConfig.VivoxDomain,
            projectConfig.VivoxIssuer);
        IVivoxAccessTokenClient vivoxTokens = new NetworkVivoxAccessTokenClient(
            network,
            projectConfig.RequestTimeout);
        var vivoxTokenProvider = new ServerVivoxTokenProvider(
            vivoxTokens,
            userSession,
            room);
        VoiceChatService voiceChat = new VoiceChatService(
            vivox,
            userSession,
            room,
            fallbackAuthentication: null,
            tokenProvider: vivoxTokenProvider);

        return new AppServices(
            uiManager,
            sceneFlowManager,
            inputManager,
            assetManager,
            prefabFactory,
            poolManager,
            projectConfig,
            userProfileManager,
            network,
            udpNetwork,
            networkDebug,
            userSession,
            login,
            lobby,
            room,
            chat,
            vivox,
            voiceChat,
            vivoxTokens);
    }
}
