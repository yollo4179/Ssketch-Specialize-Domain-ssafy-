using System;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>WaitingRoom 화면과 RoomService 명령/알림을 연결합니다.</summary>
[DisallowMultipleComponent]
public sealed class WaitingRoomEntryPoint : MonoBehaviour
{
    private const string ChatAction = "Chat";

    private enum eBasicPromptState
    {
        None,
        Default,
        PlayerList,
        Chat,
        Menu
    }

    private static readonly InteractionPromptHint[] ChatHints =
    {
        new InteractionPromptHint(eInteractionPromptKey.Escape, "채팅 나가기")
    };

    private static readonly InteractionPromptHint[] MenuHints =
    {
        new InteractionPromptHint(eInteractionPromptKey.Escape, "메뉴 닫기")
    };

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

    [Header("Ready Pad Placement")]
    [Tooltip("켜면 빈 평지를 자동으로 찾고, 끄면 아래 로컬 위치를 사용합니다.")]
    [SerializeField] private bool _readyPadUseAutomaticPlacement = true;
    [Tooltip("WillowCreekForest 루트 기준 위치입니다. 지형 스냅 사용 시 Y는 지면으로부터의 높이 오프셋입니다.")]
    [SerializeField] private Vector3 _readyPadLocalPosition = new(0f, 0f, -15f);
    [Tooltip("WillowCreekForest의 로컬 Y축 기준 회전 각도입니다.")]
    [SerializeField] private float _readyPadYaw;
    [Tooltip("고정 위치의 X/Z를 유지하면서 Ready Pad를 Terrain 표면에 맞춥니다.")]
    [SerializeField] private bool _readyPadSnapToTerrain = true;

    [Header("Skin Change Pad Placement")]
    [Tooltip("켜면 Ready Pad와 겹치지 않는 빈 평지를 자동으로 찾고, 끄면 아래 로컬 위치를 사용합니다.")]
    [SerializeField] private bool _skinPadUseAutomaticPlacement;
    [Tooltip("WillowCreekForest 루트 기준 위치입니다. Y는 Terrain 표면으로부터의 높이 오프셋입니다.")]
    [SerializeField] private Vector3 _skinPadLocalPosition = new(3.33f, .6f, 11.32f);
    [SerializeField] private float _skinPadYaw;
    [SerializeField] private bool _skinPadSnapToTerrain = true;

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
    private AppServices _services;
    private UI_InteractionPrompt _interactionPrompt;
    private GameInstance _gameInstance;
    private Func<bool> _escapeHandler;
    private eBasicPromptState _basicPromptState;
    private string _chatPromptKeyLabel;

    private void OnEnable()
    {
        PlayerCameraController.SuppressViewToggle = true;
        ApplyPlayerListCursorState(_view != null && _view.IsPlayerListExpanded);
        if (_gameInstance != null && _escapeHandler != null && !InGameMenuController.OwnsEscape)
            _gameInstance.EscapeHandler = _escapeHandler;
    }

    private void OnDisable()
    {
        ReleaseEscapeHandler();
        ReleaseChatInputBlocking();
        PlayerActionGate.IsUIBlocking = false;
        PlayerCameraController.SuppressCursorLock = false;
        PlayerCameraController.SuppressViewToggle = false;
    }

    private void Update()
    {
        if (_services == null) return;

        RefreshBasicInteractionHints();

        if (PlayerActionGate.IsMenuBlocking)
        {
            _chatView?.ReleaseInputFocus();
            ReleaseChatInputBlocking();
            return;
        }

        if (_chatView != null && _chatView.HasInputFocus)
        {
            if (_services.Input.GetKeyState(Key.Escape) == eKeyState.Down)
            {
                _chatView.ReleaseInputFocus();
                RefreshBasicInteractionHints();
            }
            return;
        }

        bool playerListOwnsInput = _view != null && _view.IsPlayerListExpanded;
        if ((!PlayerActionGate.IsUIBlocking || playerListOwnsInput) &&
            PlayerInputReader.Local?.WasPressedThisFrame(
                ChatAction, allowWhileUiBlocking: true) == true)
        {
            _chatView?.FocusInput();
            RefreshBasicInteractionHints();
            return;
        }

        if (_services.Input.GetKeyState(Key.Tab) == eKeyState.Down)
        {
            _view?.TogglePlayerList();
            ApplyPlayerListCursorState(_view != null && _view.IsPlayerListExpanded);
            RefreshBasicInteractionHints();
            return;
        }

        if (_services.Input.GetKeyState(Key.V) == eKeyState.Down)
            _voiceView?.TryToggleMute();
    }

    private void LateUpdate()
    {
        if (PlayerActionGate.IsMenuBlocking) return;
        ApplyPlayerListCursorState(_view != null && _view.IsPlayerListExpanded);
    }

    private void Start()
    {
        _gameInstance = GameInstance.Instance;
        AppServices services = _gameInstance.Services;
        _services = services;
        _sceneFlow = services.SceneFlow;
        _loginService = services.Login;
        _room = services.Room;
        _session = services.UserSession; _config = services.ProjectConfig;
        _chat = services.Chat;

        // WaitingRoom도 실제 캐릭터가 존재하는 동기화 공간입니다. 개울 지형과 로컬 캐릭터를
        // 먼저 만들고, TCP Room 명단을 기준으로 원격 캐릭터 스포너를 연결합니다.
        DevWaitingRoomStage stage = DevWaitingRoomStage.EnsureBuilt(
            _playerInputConfig,
            _playerMovementConfig,
            _playerAnimationConfig,
            _playerNetworkConfig,
            _characterPrefab,
            _mapLayoutConfig,
            _creekLayout,
            _skinCatalog,
            _waitingYardConfig,
            _readyPadUseAutomaticPlacement,
            _readyPadLocalPosition,
            _readyPadYaw,
            _readyPadSnapToTerrain);

        // 플레이 중에도 계속 보이는 음성 참가자 오버레이이므로 FixedRoot 아래에 생성합니다.
        _voiceView = UI_RoomVoice.Create(services.UI.Root.FixedRoot);
        _voiceView.Configure(services.VoiceChat, services.Room);
        if (_viewPrefab == null)
            throw new InvalidOperationException("WaitingRoomEntryPoint에 UI_WaitingRoom Prefab을 연결해 주세요.");
        _view = Instantiate(_viewPrefab, services.UI.Root.FixedRoot, false);
        _view.ConfigureSkins(_skinCatalog);
        _escapeHandler = TryClosePlayerList;
        _gameInstance.EscapeHandler = _escapeHandler;
        InGameMenuController.Install(transform);
        _interactionPrompt = CreateInteractionPromptUI(services);
        stage.ConfigureStartPad(
            _view.TryRequestGameStart,
            GetWaitingRoomKeyState,
            _interactionPrompt);
        stage.ConfigureSkinChangePad(
            _view.TryRequestLocalSkinStep,
            GetWaitingRoomKeyState,
            _interactionPrompt,
            _skinPadUseAutomaticPlacement,
            _skinPadLocalPosition,
            _skinPadYaw,
            _skinPadSnapToTerrain);
        if (_chatPrefab == null)
            throw new InvalidOperationException("WaitingRoomEntryPoint requires a UI_RoomChat prefab.");
        _chatView = Instantiate(_chatPrefab, services.UI.Root.FixedRoot, false);
        _chatView.ConfigureSettings(services.Settings);
        _chatView.SendRequested += OnChatSendRequested;
        _chat.MessageReceived += OnChatMessageReceived;
        _view.CommandRequested += OnCommandRequested;
        _view.KickRequested += OnKickRequested;
        _view.SkinChangeRequested += OnSkinChangeRequested;
        _room.Changed += OnRoomChanged;
        _room.GameStarted += OnGameStarted;
        _room.Exited += OnRoomExited;

        // 들어와 보니 방이 이미 없는 경우입니다. 여기서 그냥 Render 하면 "대기방 정보
        // 없음"이 뜬 채로 <b>아무 버튼도 듣지 않는 막다른 화면</b>이 됩니다 — 방을 잃은
        // 순간의 Exited 는 이 씬이 구독하기 전에 이미 지나갔으므로 OnRoomExited 도
        // 영영 안 불립니다(매치가 끝나고 돌아왔을 때 이렇게 됐습니다).
        //
        // 방이 없으면 대기방은 할 일이 없습니다. 방을 잃었을 때와 똑같이 처리합니다.
        if (_room.Current == null)
        {
            LogPrinter.LogWarning(
                "[WaitingRoom] 들어왔는데 방이 없습니다 — 메인 화면으로 돌아갑니다. " +
                "방을 잃은 이유는 앞선 [Room] 경고에 있습니다.");
            OnRoomExited(new RoomExitedInfo(LeaveReasonCode.RoomClosed));
            return;
        }

        Render();
        RefreshBasicInteractionHints();
    }

    private void OnDestroy()
    {
        ReleaseEscapeHandler();
        _commandCancellation?.Cancel(); _commandCancellation?.Dispose();
        if (_room != null)
        {
            _room.Changed -= OnRoomChanged; _room.GameStarted -= OnGameStarted;
            _room.Exited -= OnRoomExited;
        }
        if (_chat != null) _chat.MessageReceived -= OnChatMessageReceived;
        if (_chatView != null)
        {
            _chatView.ReleaseInputFocus();
            _chatView.SendRequested -= OnChatSendRequested;
            Destroy(_chatView.gameObject);
        }
        if (_voiceView != null) Destroy(_voiceView.gameObject);
        if (_interactionPrompt != null)
        {
            _services?.UI.Unregister(_interactionPrompt);
            Destroy(_interactionPrompt.gameObject);
        }
        if (_view == null) return;
        _view.CommandRequested -= OnCommandRequested;
        _view.KickRequested -= OnKickRequested;
        _view.SkinChangeRequested -= OnSkinChangeRequested;
        Destroy(_view.gameObject);
    }

    private static UI_InteractionPrompt CreateInteractionPromptUI(AppServices services)
    {
        GameObject promptObject = services.Prefabs.Create(ePrefabId.INTERACTION_PROMPT);
        UI_InteractionPrompt prompt = promptObject.GetComponent<UI_InteractionPrompt>();
        if (prompt == null)
            throw new InvalidOperationException(
                "INTERACTION_PROMPT 프리팹에 UI_InteractionPrompt 컴포넌트가 없습니다.");

        services.UI.RegisterAll(new List<UIBase> { prompt });
        services.UI.Open<UI_InteractionPrompt>();
        return prompt;
    }

    private eKeyState GetWaitingRoomKeyState(Key key) =>
        _chatView != null && _chatView.HasInputFocus
            ? eKeyState.None
            : _services.Input.GetKeyState(key);

    private static void ReleaseChatInputBlocking() => PlayerActionGate.IsChatBlocking = false;

    /// <summary>대기방의 기본 키 안내를 현재 열린 UI에 맞게 원자적으로 교체합니다.</summary>
    private void RefreshBasicInteractionHints()
    {
        if (_interactionPrompt == null) return;

        eBasicPromptState next = PlayerActionGate.IsMenuBlocking
            ? eBasicPromptState.Menu
            : _chatView != null && _chatView.HasInputFocus
                ? eBasicPromptState.Chat
                : _view != null && _view.IsPlayerListExpanded
                    ? eBasicPromptState.PlayerList
                    : eBasicPromptState.Default;
        string chatKeyLabel = ResolveChatBindingLabel();
        if (_basicPromptState == next && _chatPromptKeyLabel == chatKeyLabel) return;

        _basicPromptState = next;
        _chatPromptKeyLabel = chatKeyLabel;
        switch (next)
        {
            case eBasicPromptState.Menu:
                _interactionPrompt.SetHints(this, MenuHints);
                break;
            case eBasicPromptState.Chat:
                _interactionPrompt.SetHints(this, ChatHints);
                break;
            case eBasicPromptState.PlayerList:
                _interactionPrompt.SetHints(this, CreatePlayerListHints(chatKeyLabel));
                break;
            default:
                _interactionPrompt.SetHints(this, CreateDefaultHints(chatKeyLabel));
                break;
        }
    }

    private static string ResolveChatBindingLabel()
    {
        string label = PlayerInputReader.Local?.GetBindingDisplayString(ChatAction);
        return string.IsNullOrWhiteSpace(label) ? "없음" : label;
    }

    private static InteractionPromptHint[] CreateDefaultHints(string chatKeyLabel) => new[]
    {
        new InteractionPromptHint(eInteractionPromptKey.Move, "이동"),
        new InteractionPromptHint(eInteractionPromptKey.Shift, "달리기"),
        new InteractionPromptHint(eInteractionPromptKey.Space, "점프"),
        new InteractionPromptHint(eInteractionPromptKey.T, "채팅", keyLabel: chatKeyLabel),
        new InteractionPromptHint(eInteractionPromptKey.V, "마이크 켜기/끄기"),
        new InteractionPromptHint(eInteractionPromptKey.Tab, "플레이어 목록 보기"),
        new InteractionPromptHint(eInteractionPromptKey.Escape, "메뉴")
    };

    private static InteractionPromptHint[] CreatePlayerListHints(string chatKeyLabel) => new[]
    {
        new InteractionPromptHint(eInteractionPromptKey.T, "채팅", keyLabel: chatKeyLabel),
        new InteractionPromptHint(eInteractionPromptKey.V, "마이크 켜기/끄기"),
        new InteractionPromptHint(eInteractionPromptKey.Tab, "플레이어 목록 닫기"),
        new InteractionPromptHint(eInteractionPromptKey.Escape, "플레이어 목록 닫기")
    };

    private bool TryClosePlayerList()
    {
        if (_view == null || !_view.ClosePlayerList()) return false;
        ApplyPlayerListCursorState(false);
        return true;
    }

    private static void ApplyPlayerListCursorState(bool expanded)
    {
        // 인게임과 같은 기본 상태(Locked + hidden)를 사용하고, 목록을 조작할 때만
        // 커서를 풀어 표시합니다.
        // 참가자 목록은 비모달 UI이므로 설정된 이동/채팅/카메라 명령은 계속 허용합니다.
        PlayerCameraController.SuppressCursorLock = expanded;
        Cursor.lockState = expanded ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = expanded;
    }

    private void ReleaseEscapeHandler()
    {
        if (_gameInstance != null && _gameInstance.EscapeHandler == _escapeHandler)
            _gameInstance.EscapeHandler = null;
    }

    private void OnCommandRequested()
    {
        RoomSnapshot room = _room.Current;
        if (room == null || room.State != RoomState.Waiting) return;
        RoomPlayer me = FindLocalPlayer(room);
        bool localIsHost = room.HostPlayerId == _session.PlayerId;
        bool nextReady = me == null || !me.IsReady;
        LogPrinter.Log(LogTag.WaitingRoom, localIsHost
            ? $"[WaitingRoom][Start] click player={_session.PlayerId}, allGuestsReady={room.AreAllGuestsReady}"
            : $"[WaitingRoom][Ready] click player={_session.PlayerId}, ready={nextReady}");
        RunCommand(localIsHost
            ? () => _room.StartAsync(_config.RequestTimeout, CommandToken)
            : () => _room.SetReadyAsync(nextReady,
                _config.RequestTimeout, CommandToken), "대기실 상태를 변경했습니다.");
    }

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
            LogPrinter.Log(LogTag.WaitingRoom, $"[WaitingRoom][Command] result={result.Result}");
            if (_view != null)
                _view.ShowStatus(result.IsSuccess ? successMessage :
                    $"요청에 실패했습니다: {result.Result}", !result.IsSuccess);
        }
        catch (OperationCanceledException) { }
        catch (Exception exception)
        {
            LogPrinter.LogException(exception);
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
            LogPrinter.LogException(exception);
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
            LogPrinter.LogException(exception);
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
