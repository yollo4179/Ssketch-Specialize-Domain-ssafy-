using System;

public sealed class AppServices : IDisposable
{
    private bool _disposed;

    internal AppServices(
        UIManager ui,
        SceneFlowManager sceneFlow,
        InputManager input,
        AssetManager assets,
        PrefabFactory prefabs,
        PoolManager pools,
        ProjectConfig projectConfig,
        UserProfileManager userProfileManager,
        INetworkClient network,
        IUdpNetworkClient udpNetwork,
        INetworkDebugStream networkDebug,
        UserSessionManager userSession,
        LoginService login,
        LobbyService lobby,
        RoomService room,
        GameLoopClientService gameLoop,
        RoomEntityIdRegistry entityIds,
        PlayerMovementService playerMovement,
        HostAuthoritySession hostSession,
        PlayerInputStream playerInput,
        WorldSnapshotService worldSnapshots,
        WorldEventService worldEvents,
        RoomInteractionService interaction,
        WorldObjectService worldObjects,
        HostAuthorityObjectService hostObjects,
        HostAuthorityWeaponObjectController hostWeaponObjects,
        ArtworkOwnershipService artworkOwnership,
        ChatService chat,
        IVivoxSdkGateway vivox,
        VoiceChatService voiceChat,
        IVivoxAccessTokenClient vivoxTokens,
        AudioManager audio,
        SettingsService settings)
    {
        UI = ui ?? throw new ArgumentNullException(
            nameof(ui), "UIManager가 전달되지 않았습니다.");
        SceneFlow = sceneFlow ?? throw new ArgumentNullException(
            nameof(sceneFlow), "SceneFlowManager가 전달되지 않았습니다.");
        Input = input ?? throw new ArgumentNullException(
            nameof(input), "InputManager가 전달되지 않았습니다.");
        Assets = assets ?? throw new ArgumentNullException(
            nameof(assets), "AssetManager가 전달되지 않았습니다.");
        Prefabs = prefabs ?? throw new ArgumentNullException(
            nameof(prefabs), "PrefabFactory가 전달되지 않았습니다.");
        Pools = pools ?? throw new ArgumentNullException(
            nameof(pools), "PoolManager가 전달되지 않았습니다.");
        ProjectConfig = projectConfig ?? throw new ArgumentNullException(nameof(projectConfig));
        UserProfileManager = userProfileManager ?? throw new ArgumentNullException(nameof(userProfileManager));
        UserProfile = userProfileManager;
        Network = network ?? throw new ArgumentNullException(nameof(network));
        // PlayerId 는 지연 평가입니다 — UserSession 이 아래에서야 대입되고, 그리기는
        // 방에 들어간 뒤에나 이 값을 봅니다. 사보타주 판정(내 그림인가)이 여기 달립니다.
        Drawing = new DrawingService(network, LogPrinter.LogException,
            () => Room?.Current?.RoomId ?? 0, () => UserSession?.PlayerId ?? 0);
        UdpNetwork = udpNetwork ?? throw new ArgumentNullException(nameof(udpNetwork));
        NetworkDebug = networkDebug ?? throw new ArgumentNullException(nameof(networkDebug));
        UserSession = userSession ?? throw new ArgumentNullException(nameof(userSession));
        Login = login ?? throw new ArgumentNullException(nameof(login));
        Lobby = lobby ?? throw new ArgumentNullException(nameof(lobby));
        Room = room ?? throw new ArgumentNullException(nameof(room));
        GameLoop = gameLoop ?? throw new ArgumentNullException(nameof(gameLoop));
        NightItems = new NightItemGrantService(network, GameLoop, UserSession);
        Room.Exited += OnDrawingRoomExited;
        Room.Changed += OnDrawingRoomChanged;
        EntityIds = entityIds ?? throw new ArgumentNullException(nameof(entityIds));
        PlayerMovement = playerMovement ?? throw new ArgumentNullException(nameof(playerMovement));
        HostSession = hostSession ?? throw new ArgumentNullException(nameof(hostSession));
        PlayerInput = playerInput ?? throw new ArgumentNullException(nameof(playerInput));
        WorldSnapshots = worldSnapshots ?? throw new ArgumentNullException(nameof(worldSnapshots));
        WorldEvents = worldEvents ?? throw new ArgumentNullException(nameof(worldEvents));
        Interaction = interaction ?? throw new ArgumentNullException(nameof(interaction));
        WorldObjects = worldObjects ?? throw new ArgumentNullException(nameof(worldObjects));
        HostObjects = hostObjects ?? throw new ArgumentNullException(nameof(hostObjects));
        HostWeaponObjects = hostWeaponObjects ?? throw new ArgumentNullException(nameof(hostWeaponObjects));
        ArtworkOwnership = artworkOwnership ?? throw new ArgumentNullException(nameof(artworkOwnership));
        Chat = chat ?? throw new ArgumentNullException(nameof(chat));
        Vivox = vivox ?? throw new ArgumentNullException(nameof(vivox));
        VoiceChat = voiceChat ?? throw new ArgumentNullException(nameof(voiceChat));
        VivoxTokens = vivoxTokens ?? throw new ArgumentNullException(nameof(vivoxTokens));
        Audio = audio ?? throw new ArgumentNullException(nameof(audio));
        Settings = settings ?? throw new ArgumentNullException(nameof(settings));
    }

    public UIManager UI { get; }
    public SceneFlowManager SceneFlow { get; }
    public InputManager Input { get; }
    public AssetManager Assets { get; }
    public PrefabFactory Prefabs { get; }
    public PoolManager Pools { get; }
    public ProjectConfig ProjectConfig { get; }
    public IReadOnlyUserProfile UserProfile { get; }
    public UserProfileManager UserProfileManager { get; }
    public INetworkClient Network { get; }
    public DrawingService Drawing { get; }
    public IUdpNetworkClient UdpNetwork { get; }
    public INetworkDebugStream NetworkDebug { get; }
    public UserSessionManager UserSession { get; }
    public LoginService Login { get; }
    public LobbyService Lobby { get; }
    public RoomService Room { get; }
    /// <summary>서버 권위 2900~2908 GameLoop의 앱 수명 스냅샷입니다.</summary>
    public GameLoopClientService GameLoop { get; }
    public INightItemGrantService NightItems { get; }

    /// <summary>Room 내부 EntityId ↔ PlayerId 대응표입니다. 원격 캐릭터 조회에 씁니다.</summary>
    public RoomEntityIdRegistry EntityIds { get; }

    /// <summary>로컬 상태 30Hz 송신과 원격 snapshot 보관을 담당합니다.</summary>
    public PlayerMovementService PlayerMovement { get; }

    /// <summary>
    /// 호스트 권위 월드의 세대와 시간축입니다. 이동·공격의 모든 전제가 여기서 나옵니다.
    /// </summary>
    public HostAuthoritySession HostSession { get; }

    /// <summary>로컬 입력을 tick 명령으로 기록하고 30Hz로 올립니다.</summary>
    public PlayerInputStream PlayerInput { get; }

    /// <summary>호스트가 확정한 캐릭터·물체 상태입니다.</summary>
    public WorldSnapshotService WorldSnapshots { get; }

    /// <summary>호스트가 확정한 발사·넉백·상태 효과·생성/삭제 사건입니다.</summary>
    public WorldEventService WorldEvents { get; }

    /// <summary>상호작용 요청과 서버 확정 결과를 다룹니다.</summary>
    public RoomInteractionService Interaction { get; }

    /// <summary>그림처럼 여러 사람이 함께 쓰는 오브젝트의 상태와 명령입니다.</summary>
    public WorldObjectService WorldObjects { get; }

    /// <summary>2404~2409 호스트 권위 오브젝트 요청·확정 경로입니다.</summary>
    public HostAuthorityObjectService HostObjects { get; }
    public HostAuthorityWeaponObjectController HostWeaponObjects { get; }

    /// <summary>2414/2415 그림 소유권입니다 — 점수가 누구에게 가는지를 서버가 정합니다.</summary>
    public ArtworkOwnershipService ArtworkOwnership { get; }

    public ChatService Chat { get; }
    public IVivoxSdkGateway Vivox { get; }
    public VoiceChatService VoiceChat { get; }
    public IVivoxAccessTokenClient VivoxTokens { get; }
    public AudioManager Audio { get; }
    public SettingsService Settings { get; }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Room.Exited -= OnDrawingRoomExited;
        Room.Changed -= OnDrawingRoomChanged;
        Settings.Dispose();

        // DisposeAsync는 호출 즉시 cancellation/socket close를 수행한다. Unity 종료를
        // 비동기로 막지 않기 위해 완료를 기다리지는 않는다.
        VoiceChat.Dispose();
        VivoxTokens.Dispose();
        Vivox.Dispose();
        // Room의 이벤트를 구독하는 쪽부터 정리한다.
        HostWeaponObjects.Dispose();
        ArtworkOwnership.Dispose();
        HostObjects.Dispose();
        WorldObjects.Dispose();
        Interaction.Dispose();
        Drawing.Dispose();

        // 호스트 권위 경로는 만든 순서의 역순으로 정리한다. 세션이 먼저 사라지면
        // 나머지가 WorldChanged 구독을 해제할 상대를 잃는다.
        WorldEvents.Dispose();
        WorldSnapshots.Dispose();
        PlayerInput.Dispose();
        HostSession.Dispose();

        PlayerMovement.Dispose();
        EntityIds.Dispose();
        Chat.Dispose();
        NightItems.Dispose();
        GameLoop.Dispose();
        Room.Dispose();
        Login.Dispose();
        _ = Network.DisposeAsync();
        _ = UdpNetwork.DisposeAsync();
        UserSession.Clear();

        // Instance를 먼저 제거한 뒤 원본 Asset 참조를 해제한다.
        Pools.Dispose();
        Assets.Dispose();
        UI.Clear();
    }

    private void OnDrawingRoomExited(RoomExitedInfo info) => Drawing.Reset();
    private void OnDrawingRoomChanged(RoomSnapshot snapshot, RoomChange change)
    {
        if (Drawing.HostPlayerId == 0) return;
        foreach (var player in snapshot.Players) if (player.Id == Drawing.HostPlayerId) return;
        Drawing.Reset(); // Physics host loss ends drawing; lobby host transfer is not authority migration.
    }
}
