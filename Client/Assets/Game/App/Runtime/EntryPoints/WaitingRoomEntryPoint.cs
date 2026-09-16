using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>WaitingRoom 화면과 RoomService 명령/알림을 연결합니다.</summary>
[DisallowMultipleComponent]
public sealed class WaitingRoomEntryPoint : MonoBehaviour
{
    [SerializeField] private UI_WaitingRoom _viewPrefab;
    [SerializeField] private UI_RoomChat _chatPrefab;

    [Header("Waiting Room Character Stage")]
    [Tooltip("대기실에서 조종하고 다른 참가자에게도 표시할 캐릭터입니다. "
        + "InGameEntryPoint 의 '조종할 캐릭터'와 반드시 같은 값이어야 합니다 — "
        + "대기실에서 본 모습 그대로 게임에 들어가야 합니다.")]
    [SerializeField] private ePrefabId _characterPrefab = ePrefabId.LOCAL_PLAYER_PIG;
    [SerializeField] private PlayerInputConfig _playerInputConfig;
    [SerializeField] private PlayerMovementConfig _playerMovementConfig;
    [SerializeField] private PlayerAnimationConfig _playerAnimationConfig;
    [SerializeField] private PlayerNetworkConfig _playerNetworkConfig;
    [Tooltip("대기실 바닥 크기와 숲·산 지형 배치를 정의합니다. 개울 배치표가 없을 때만 씁니다.")]
    [SerializeField] private MapLayoutConfig _mapLayoutConfig;
    [Tooltip("대기실로 쓰는 개울 숲 배치표입니다. 검증된 대기방 프리팹을 물고 있습니다.")]
    [SerializeField] private WillowCreekLayout _creekLayout;
    [Tooltip("방 스킨 번호를 캐릭터로 옥기는 표입니다.")]
    [SerializeField] private CharacterSkinCatalog _skinCatalog;
    [Tooltip("화판·거울 배치값입니다. 비워 두면 기본값을 씁니다.")]
    [SerializeField] private WaitingYardConfig _waitingYardConfig;

    private SceneFlowManager _sceneFlow;
    private LoginService _loginService;
    private RoomService _room;
    private UserSessionManager _session;
    private ProjectConfig _config;
    private UI_WaitingRoom _view;
    private UI_RoomChat _chatView;
    private ChatService _chat;
    private UI_RoomVoice _voiceView;
    private CancellationTokenSource _commandCancellation;

    private void OnEnable()
    {
        // 대기실은 캐릭터를 조종하면서도 준비·채팅 UI를 계속 사용해야 합니다.
        // 좌클릭이 카메라 커서 잠금으로 먼저 소비되지 않도록 이 씬에서는 UI 커서를 유지합니다.
        PlayerCameraController.SuppressCursorLock = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void OnDisable()
    {
        PlayerCameraController.SuppressCursorLock = false;
    }

    private void Start()
    {
        AppServices services = GameInstance.Instance.Services;
        _sceneFlow = services.SceneFlow;
        _loginService = services.Login;
        _room = services.Room;
        _session = services.UserSession; _config = services.ProjectConfig;
        _chat = services.Chat;

        // WaitingRoom도 실제 캐릭터가 존재하는 동기화 공간입니다. 개울 지형과 로컬 캐릭터를
        // 먼저 만들고, TCP Room 명단을 기준으로 원격 캐릭터 스포너를 연결합니다.
        DevWaitingRoomStage.EnsureBuilt(
            _playerInputConfig,
            _playerMovementConfig,
            _playerAnimationConfig,
            _playerNetworkConfig,
            _characterPrefab,
            _mapLayoutConfig,
            _creekLayout,
            _skinCatalog,
            _waitingYardConfig);

        // 대기방에서만 사용하는 이동 가능한 창이므로 WindowRoot 아래에 생성합니다.
        _voiceView = UI_RoomVoice.Create(services.UI.Root.WindowRoot);
        _voiceView.Configure(services.VoiceChat, services.Room);
        if (_viewPrefab == null)
            throw new InvalidOperationException("WaitingRoomEntryPoint에 UI_WaitingRoom Prefab을 연결해 주세요.");
        _view = Instantiate(_viewPrefab, services.UI.Root.FixedRoot, false);
        _view.ConfigureSkins(_skinCatalog);
        if (_chatPrefab == null)
            throw new InvalidOperationException("WaitingRoomEntryPoint requires a UI_RoomChat prefab.");
        _chatView = Instantiate(_chatPrefab, services.UI.Root.FixedRoot, false);
        _chatView.ConfigureSettings(services.Settings);
        _chatView.SendRequested += OnChatSendRequested;
        _chat.MessageReceived += OnChatMessageReceived;
        _view.CommandRequested += OnCommandRequested;
        _view.LeaveRequested += OnLeaveRequested;
        _view.KickRequested += OnKickRequested;
        _view.SkinChangeRequested += OnSkinChangeRequested;
        _room.Changed += OnRoomChanged;
        _room.GameStarted += OnGameStarted;
        _room.Exited += OnRoomExited;
        Render();
    }

    private void OnDestroy()
    {
        _commandCancellation?.Cancel(); _commandCancellation?.Dispose();
        if (_room != null)
        {
            _room.Changed -= OnRoomChanged; _room.GameStarted -= OnGameStarted;
            _room.Exited -= OnRoomExited;
        }
        if (_chat != null) _chat.MessageReceived -= OnChatMessageReceived;
        if (_chatView != null)
        {
            _chatView.SendRequested -= OnChatSendRequested;
            Destroy(_chatView.gameObject);
        }
        if (_voiceView != null) Destroy(_voiceView.gameObject);
        if (_view == null) return;
        _view.CommandRequested -= OnCommandRequested;
        _view.LeaveRequested -= OnLeaveRequested;
        _view.KickRequested -= OnKickRequested;
        _view.SkinChangeRequested -= OnSkinChangeRequested;
        Destroy(_view.gameObject);
    }

    private void OnCommandRequested()
    {
        RoomSnapshot room = _room.Current;
        if (room == null || room.State != RoomState.Waiting) return;
        RoomPlayer me = FindLocalPlayer(room);
        bool localIsHost = room.HostPlayerId == _session.PlayerId;
        bool nextReady = me == null || !me.IsReady;
        Debug.Log(localIsHost
            ? $"[WaitingRoom][Start] click player={_session.PlayerId}, allGuestsReady={room.AreAllGuestsReady}"
            : $"[WaitingRoom][Ready] click player={_session.PlayerId}, ready={nextReady}");
        RunCommand(localIsHost
            ? () => _room.StartAsync(_config.RequestTimeout, CommandToken)
            : () => _room.SetReadyAsync(nextReady,
                _config.RequestTimeout, CommandToken), "대기실 상태를 변경했습니다.");
    }

    private void OnLeaveRequested() => RunCommand(
        () => _room.LeaveAsync(_config.RequestTimeout, CommandToken), "방을 나갑니다.");
    private void OnKickRequested(ulong playerId) => RunCommand(
        () => _room.KickAsync(playerId, _config.RequestTimeout, CommandToken),
        $"플레이어 {playerId} 강퇴를 요청했습니다.");
    private void OnSkinChangeRequested(uint skinId) => RunCommand(
        () => _room.ChangeSkinAsync(skinId, _config.RequestTimeout, CommandToken),
        $"스킨을 {skinId}(으)로 변경했습니다.");
    private CancellationToken CommandToken => _commandCancellation.Token;

    private async void RunCommand(Func<Task<RoomCommandResult>> command, string successMessage)
    {
        if (_commandCancellation != null || _room.Current == null) return;
        _commandCancellation = new CancellationTokenSource(); Render();
        _view.ShowStatus("서버 응답을 기다리는 중입니다...");
        try
        {
            RoomCommandResult result = await command();
            Debug.Log($"[WaitingRoom][Command] result={result.Result}");
            if (_view != null)
                _view.ShowStatus(result.IsSuccess ? successMessage :
                    $"요청에 실패했습니다: {result.Result}", !result.IsSuccess);
        }
        catch (OperationCanceledException) { }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            if (_view != null) _view.ShowStatus("요청 처리 중 오류가 발생했습니다.", true);
        }
        finally
        {
            _commandCancellation?.Dispose(); _commandCancellation = null;
            if (_view != null) Render();
        }
    }

    private void OnRoomChanged(RoomSnapshot room, RoomChange change) => Render();
    private async void OnChatSendRequested(string content)
    {
        if (_room.Current == null || _chatView == null) return;
        try { await _chat.SendRoomMessageAsync(content, destroyCancellationToken); }
        catch (OperationCanceledException) { }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            _view?.ShowStatus("채팅 메시지를 전송하지 못했습니다.", true);
        }
    }
    private void OnChatMessageReceived(RoomChatMessage message)
    {
        RoomSnapshot room = _room.Current;
        if (room == null || _chatView == null) return;
        RoomPlayer sender = null;
        for (int i = 0; i < room.Players.Count; i++)
            if (room.Players[i].Id == message.SenderPlayerId) { sender = room.Players[i]; break; }
        string name = sender != null && !string.IsNullOrWhiteSpace(sender.Nickname)
            ? sender.Nickname : $"Player {message.SenderPlayerId}";
        _chatView.AddMessage(name, message.Content, _session.IsMe(message.SenderPlayerId));
    }
    /// <summary>
    /// 서버가 준 시드를 받아 둡니다. 인게임의 숲·산 배치가 이 값으로 정해져야
    /// 참가자 모두가 같은 풍경을 봅니다.
    /// </summary>
    private void OnGameStarted(GameStartInfo info)
    {
        WorldSeed.Bind(info.RandomSeed);
        _sceneFlow.Load(eSceneId.InGame);
    }
    private async void OnRoomExited(RoomExitedInfo info)
    {
        // A room exit ends the server login session as well. Waiting for the
        // transport shutdown prevents the Start scene from reusing an already
        // authenticated TCP session and sending a duplicate LoginRequest.
        try
        {
            await _loginService.DisconnectAsync(DisconnectReason.UserRequested);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
        }
        finally
        {
            _sceneFlow.Load(eSceneId.Start);
        }
    }
    private void Render()
    {
        if (_view != null) _view.Render(_room.Current, _session.PlayerId, _commandCancellation != null);
        if (_chatView != null) _chatView.SetInteractable(_room.Current != null);
    }
    private RoomPlayer FindLocalPlayer(RoomSnapshot room)
    {
        if (room == null) return null;
        for (int i = 0; i < room.Players.Count; i++)
            if (_session.IsMe(room.Players[i].Id)) return room.Players[i];
        return null;
    }
}
