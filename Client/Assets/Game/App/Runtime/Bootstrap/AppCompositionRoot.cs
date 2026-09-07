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
            new NetworkLimits(
                UdpPacketHeader.RecommendedMaxPayloadSize,
                UdpPacketHeader.RecommendedMaxDatagramSize),
            networkDebug);

        UserSessionManager userSession = new UserSessionManager();
        UserProfileManager userProfileManager = new UserProfileManager();
        userProfileManager.Initialize();
        LoginService login = new LoginService(network, udpNetwork, projectConfig, userSession);
        LobbyService lobby = new LobbyService(network, userSession);
        RoomService room = new RoomService(network, userSession, lobby);

        // 이동 동기화. EntityId 표는 TCP 방 상태에서 나오고(명세 §8), 상태 송수신은 UDP다.
        // 표를 서비스보다 먼저 만들어야 서비스가 생성 시점의 방 명단을 그대로 읽는다.
        RoomEntityIdRegistry entityIds = new RoomEntityIdRegistry(room);
        PlayerMovementService playerMovement = new PlayerMovementService(
            udpNetwork, entityIds, room, userSession);

        // 상호작용은 공유 상태를 바꾸므로 TCP다. 연출만 UDP CharacterState로 흐른다.
        RoomInteractionService interaction = new RoomInteractionService(
            network, entityIds, room, userSession);

        // 서버 capability와 authority context가 오기 전에는 비활성입니다. 서비스는 미리
        // 조립해 두어 서버 구현이 들어오면 활성화 호출만 연결하면 됩니다.
        HostAuthorityNetworkService hostAuthorityNetwork = new HostAuthorityNetworkService(
            network, udpNetwork, entityIds, room, userSession);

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
            entityIds,
            playerMovement,
            interaction,
            hostAuthorityNetwork,
            chat,
            vivox,
            voiceChat,
            vivoxTokens);
    }
}
