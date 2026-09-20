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
        GameLoopClientService gameLoop = new GameLoopClientService(
            network, room, userSession);

        // 이동 동기화. EntityId 표는 TCP 방 상태에서 나오고(명세 §8), 상태 송수신은 UDP다.
        // 표를 서비스보다 먼저 만들어야 서비스가 생성 시점의 방 명단을 그대로 읽는다.
        RoomEntityIdRegistry entityIds = new RoomEntityIdRegistry(room);
        PlayerMovementService playerMovement = new PlayerMovementService(
            udpNetwork, entityIds, room, userSession);

        // 호스트 권위 경로(통신 설계 표준안 v3). 위의 3003/3004와 <b>동시에 활성화하지
        // 않는다</b> — 어느 쪽이 권위인지는 2502 AuthorityContext가 정하고, 그것을 받기
        // 전에는 아래 서비스들이 아무것도 보내지 않는다.
        //
        // 순서가 중요하다. 세션이 세대와 시간축을 쥐고 있고, 입력은 그 시간축을 읽어야
        // 목표 tick을 적을 수 있으며, 스냅샷은 확정 tick을 입력에 되돌려 줘야 history가
        // 줄어든다.
        // room 을 넘기는 이유는 퇴장 때 시계 probe(2505)를 멈추기 위해서입니다.
        HostAuthoritySession hostSession = new HostAuthoritySession(
            network, udpNetwork, room: room);
        PlayerInputStream playerInput = new PlayerInputStream(udpNetwork, hostSession);
        WorldSnapshotService worldSnapshots = new WorldSnapshotService(
            udpNetwork, hostSession, playerInput);
        WorldEventService worldEvents = new WorldEventService(
            network, hostSession, worldSnapshots);

        // 상호작용은 공유 상태를 바꾸므로 TCP다. 연출만 UDP CharacterState로 흐른다.
        RoomInteractionService interaction = new RoomInteractionService(
            network, entityIds, room, userSession);

        // 공용 오브젝트(그림 등)도 공유 상태라 TCP다. 존재와 소유권 모두 서버가 정한다.
        HostAuthorityObjectService hostObjects = new HostAuthorityObjectService(network, hostSession);
        WorldObjectService worldObjects = new WorldObjectService(
            network, entityIds, room, userSession, hostSession, hostObjects);
        HostAuthorityWeaponObjectController hostWeaponObjects =
            new HostAuthorityWeaponObjectController(hostObjects, hostSession);

        // 그림 소유권(2414/2415)은 오브젝트 상태와 따로 옵니다 — 같은 그림이라도 "어디에
        // 있나"는 호스트가, "누구 것이냐"는 서버가 정하기 때문입니다.
        ArtworkOwnershipService artworkOwnership =
            new ArtworkOwnershipService(network, hostSession, userSession, gameLoop);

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
        AudioManager audio = new AudioManager();
        SettingsService settings = new SettingsService();
        settings.AttachAudio(audio);
        settings.AttachVoice(vivox, voiceChat);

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
            gameLoop,
            entityIds,
            playerMovement,
            hostSession,
            playerInput,
            worldSnapshots,
            worldEvents,
            interaction,
            worldObjects,
            hostObjects,
            hostWeaponObjects,
            artworkOwnership,
            chat,
            vivox,
            voiceChat,
            vivoxTokens,
            audio,
            settings);
    }
}
