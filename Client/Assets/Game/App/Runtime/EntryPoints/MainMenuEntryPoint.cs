using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

public sealed class MainMenuEntryPoint : MonoBehaviour
{
    [SerializeField] private UI_StartBG _startView;
    private ProjectConfig _projectConfig;
    private UIManager _uiManager;
    private SceneFlowManager _sceneFlow;
    private bool _isRegistered;
    private LoginService _loginService;
    private LobbyService _lobbyService;
    private RoomService _roomService;
    private CancellationTokenSource _loginCancellation;

    private void Start()
    {
        if (_startView == null)
        {
            throw new InvalidOperationException(
                "MainMenuEntryPoint에 시작 화면이 연결되지 않았습니다.");
        }

        AppServices services = GameInstance.Instance.Services;
        _uiManager = services.UI;
        _sceneFlow = services.SceneFlow;
        _loginService = services.Login;
        _lobbyService = services.Lobby;
        _roomService = services.Room;
        _projectConfig = services.ProjectConfig;
        _uiManager.RegisterAll(new List<UIBase> { _startView });
        _isRegistered = true;

        _startView.CreateRoomRequested += OnCreateRoomRequested;
        _startView.JoinLobbyRequested += OnJoinLobbyRequested;
        _startView.JoinRoomRequested += OnJoinRoomRequested;
        _startView.RefreshRoomsRequested += OnRefreshRoomsRequested;
        _startView.RoomFlowCancelled += OnRoomFlowCancelled;
        _startView.SettingsRequested += OnSettingsRequested;
        _startView.ExitRequested += OnExitRequested;

        _uiManager.Open<UI_StartBG>();
    }

    private void OnDestroy()
    {
        if (_startView == null)
        {
            return;
        }

        _startView.CreateRoomRequested -= OnCreateRoomRequested;
        _startView.JoinLobbyRequested -= OnJoinLobbyRequested;
        _startView.JoinRoomRequested -= OnJoinRoomRequested;
        _startView.RefreshRoomsRequested -= OnRefreshRoomsRequested;
        _startView.RoomFlowCancelled -= OnRoomFlowCancelled;
        _startView.SettingsRequested -= OnSettingsRequested;
        _startView.ExitRequested -= OnExitRequested;
        _loginCancellation?.Cancel();
        _loginCancellation?.Dispose();

        if (_isRegistered && _uiManager != null)
        {
            _uiManager.Unregister(_startView);
            _isRegistered = false;
        }

        Destroy(_startView.gameObject);
    }

    private void OnCreateRoomRequested(StartCreateRoomRequest request) => ConnectAndCreateRoom(request);

    private void OnJoinLobbyRequested(string nickname) => ConnectAndLoadRooms(nickname);

    private void OnJoinRoomRequested(ulong roomId, string password) => JoinRoom(roomId, password);

    private void OnRefreshRoomsRequested() => RefreshRooms();

    private void OnRoomFlowCancelled() => DisconnectRoomFlow();

    private async void ConnectAndCreateRoom(StartCreateRoomRequest request)
    {
        if (_loginCancellation != null) return;

        _loginCancellation = new CancellationTokenSource();
        CancellationToken token = _loginCancellation.Token;
        _startView.SetConnecting(true, "서버에 연결 중...");

        try
        {
            await _loginService.ConnectAsync(token);

            _startView.SetConnecting(true, "닉네임을 확인 중...");
            LoginResult result = await _loginService.LoginAsync(
                request.Nickname, _projectConfig.RequestTimeout, token);

            if (!result.IsSuccess)
            {
                await DisconnectAfterLoginFailureAsync();
                _startView.ShowConnectionError(result.Message);
                return;
            }

            if (!await CreateRoomAsync(request, token))
            {
                return;
            }

            _sceneFlow.Load(eSceneId.WaitingRoom);
        }
        catch (OperationCanceledException)
        {
            await _loginService.DisconnectAsync(DisconnectReason.UserRequested);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            await DisconnectAfterLoginFailureAsync();
            if (_startView != null)
                _startView.ShowConnectionError("서버에 접속할 수 없습니다. 잠시 후 다시 시도해 주세요.");
        }
        finally
        {
            _loginCancellation?.Dispose();
            _loginCancellation = null;
        }
    }

    private async Task DisconnectAfterLoginFailureAsync()
    {
        await _loginService.DisconnectAsync(DisconnectReason.AuthenticationFailed);
    }

    private async void ConnectAndLoadRooms(string nickname)
    {
        if (_loginCancellation != null) return;
        _loginCancellation = new CancellationTokenSource();
        CancellationToken token = _loginCancellation.Token;
        _startView.SetConnecting(true, "서버에 연결 중...");
        try
        {
            await _loginService.ConnectAsync(token);
            _startView.SetConnecting(true, "닉네임을 확인 중...");
            LoginResult login = await _loginService.LoginAsync(
                nickname, _projectConfig.RequestTimeout, token);
            if (!login.IsSuccess)
            {
                await DisconnectAfterLoginFailureAsync();
                _startView.ShowConnectionError(login.Message);
                return;
            }
            await LoadRoomsAsync(token);
        }
        catch (OperationCanceledException) { await _loginService.DisconnectAsync(DisconnectReason.UserRequested); }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            await DisconnectAfterLoginFailureAsync();
            if (_startView != null) _startView.ShowConnectionError("서버에 접속할 수 없습니다. 잠시 후 다시 시도해 주세요.");
        }
        finally { ReleaseOperation(); }
    }

    private async Task<bool> CreateRoomAsync(StartCreateRoomRequest request, CancellationToken token)
    {
        _startView.SetConnecting(true, "방을 생성 중...");
        CreateRoomCommand command = new CreateRoomCommand(
            request.MaximumPlayers,
            request.GameModeId,
            request.Title,
            request.IsPrivate,
            request.Password);
        LobbyResult<ulong> result = await _lobbyService.CreateRoomAsync(
            command, _projectConfig.RequestTimeout, token);

        if (result.IsSuccess)
        {
            return true;
        }

        await ShowRoomFailureAndDisconnectAsync(
            $"방을 생성하지 못했습니다. ({result.Error})");
        return false;
    }

    private async Task LoadRoomsAsync(CancellationToken token)
    {
        _startView.SetConnecting(true, "방 목록을 불러오는 중...");
        LobbyResult<IReadOnlyList<RoomSummary>> listResult =
            await _lobbyService.GetRoomsAsync(_projectConfig.RequestTimeout, token);
        if (!listResult.IsSuccess)
        {
            await ShowRoomFailureAndDisconnectAsync(
                $"방 목록을 불러오지 못했습니다. ({listResult.Error})");
            return;
        }
        _startView.ShowRoomList(listResult.Value);
    }

    private async void RefreshRooms()
    {
        if (_loginCancellation != null) return;
        _loginCancellation = new CancellationTokenSource();
        try { await LoadRoomsAsync(_loginCancellation.Token); }
        catch (OperationCanceledException) { }
        catch (Exception exception) { Debug.LogException(exception); _startView.ShowConnectionError("방 목록을 갱신하지 못했습니다."); }
        finally { ReleaseOperation(); }
    }

    private async void JoinRoom(ulong roomId, string password)
    {
        if (_loginCancellation != null) return;
        _loginCancellation = new CancellationTokenSource();
        try
        {
            _startView.SetConnecting(true, "방에 참가 중...");
            RoomCommandResult result = await _roomService.JoinAsync(
                roomId, password, _projectConfig.RequestTimeout, _loginCancellation.Token);
            if (result.IsSuccess) { _sceneFlow.Load(eSceneId.WaitingRoom); return; }
            _startView.ShowConnectionError(RoomJoinErrorMessage(result.Result));
            if (result.Result == PacketResultCode.RoomNotFound || result.Result == PacketResultCode.RoomFull || result.Result == PacketResultCode.InvalidState)
                await LoadRoomsAsync(_loginCancellation.Token);
        }
        catch (OperationCanceledException) { }
        catch (Exception exception) { Debug.LogException(exception); _startView.ShowConnectionError("방 참가 요청에 실패했습니다."); }
        finally { ReleaseOperation(); }
    }

    private async void DisconnectRoomFlow()
    {
        if (_loginCancellation != null) return;
        try { await _loginService.DisconnectAsync(DisconnectReason.UserRequested); }
        catch (Exception exception) { Debug.LogException(exception); }
    }

    private void ReleaseOperation()
    {
        _loginCancellation?.Dispose();
        _loginCancellation = null;
    }

    private static string RoomJoinErrorMessage(PacketResultCode result) => result switch
    {
        PacketResultCode.PasswordMismatch => "방 비밀번호가 올바르지 않습니다.",
        PacketResultCode.RoomFull => "방의 정원이 가득 찼습니다.",
        PacketResultCode.RoomNotFound => "선택한 방이 더 이상 존재하지 않습니다.",
        PacketResultCode.InvalidState => "현재 참가할 수 없는 상태의 방입니다.",
        PacketResultCode.AlreadyInRoom => "이미 다른 방에 참가한 상태입니다.",
        _ => $"방에 참가하지 못했습니다. ({result})"
    };

    private async Task ShowRoomFailureAndDisconnectAsync(string message)
    {
        await _loginService.DisconnectAsync(DisconnectReason.UserRequested);
        if (_startView != null)
        {
            _startView.ShowConnectionError(message);
        }
    }

    private static void OnSettingsRequested()
    {
        Debug.Log("Settings UI is not implemented yet.");
    }

    private static void OnExitRequested()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
