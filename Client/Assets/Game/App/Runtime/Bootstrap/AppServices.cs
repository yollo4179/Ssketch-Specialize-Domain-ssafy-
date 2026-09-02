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
        ChatService chat,
        IVivoxSdkGateway vivox,
        VoiceChatService voiceChat,
        IVivoxAccessTokenClient vivoxTokens)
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
        UdpNetwork = udpNetwork ?? throw new ArgumentNullException(nameof(udpNetwork));
        NetworkDebug = networkDebug ?? throw new ArgumentNullException(nameof(networkDebug));
        UserSession = userSession ?? throw new ArgumentNullException(nameof(userSession));
        Login = login ?? throw new ArgumentNullException(nameof(login));
        Lobby = lobby ?? throw new ArgumentNullException(nameof(lobby));
        Room = room ?? throw new ArgumentNullException(nameof(room));
        Chat = chat ?? throw new ArgumentNullException(nameof(chat));
        Vivox = vivox ?? throw new ArgumentNullException(nameof(vivox));
        VoiceChat = voiceChat ?? throw new ArgumentNullException(nameof(voiceChat));
        VivoxTokens = vivoxTokens ?? throw new ArgumentNullException(nameof(vivoxTokens));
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
    public IUdpNetworkClient UdpNetwork { get; }
    public INetworkDebugStream NetworkDebug { get; }
    public UserSessionManager UserSession { get; }
    public LoginService Login { get; }
    public LobbyService Lobby { get; }
    public RoomService Room { get; }
    public ChatService Chat { get; }
    public IVivoxSdkGateway Vivox { get; }
    public VoiceChatService VoiceChat { get; }
    public IVivoxAccessTokenClient VivoxTokens { get; }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        // DisposeAsync는 호출 즉시 cancellation/socket close를 수행한다. Unity 종료를
        // 비동기로 막지 않기 위해 완료를 기다리지는 않는다.
        VoiceChat.Dispose();
        VivoxTokens.Dispose();
        Vivox.Dispose();
        Chat.Dispose();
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
}
