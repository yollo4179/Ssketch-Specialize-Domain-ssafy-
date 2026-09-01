using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

public sealed class MainMenuEntryPoint : MonoBehaviour
{
    [SerializeField] private UI_StartBG _startView;
    [SerializeField] private UI_RandomJoinFailureToast _randomJoinFailureToast;
    private ProjectConfig _projectConfig;
    private UIManager _uiManager;
    private SceneFlowManager _sceneFlow;
    private bool _isRegistered;
    private LoginService _loginService;
    private LobbyService _lobbyService;
    private RoomService _roomService;
    private IReadOnlyUserProfile _userProfile;
    private UserProfileManager _userProfileManager;
    private CancellationTokenSource _loginCancellation;
    private readonly RandomJoinRoomSelector _randomJoinRoomSelector =
        new RandomJoinRoomSelector();

    private void Start()
    {
        if (_startView == null || _randomJoinFailureToast == null)
        {
            throw new InvalidOperationException(
                "MainMenuEntryPoint에 시작 화면과 랜덤 참가 실패 알림 UI를 모두 연결해 주세요.");
        }

        AppServices services = GameInstance.Instance.Services;
        _uiManager = services.UI;
        _sceneFlow = services.SceneFlow;
        _loginService = services.Login;
        _lobbyService = services.Lobby;
        _roomService = services.Room;
        _userProfile = services.UserProfile;
        _userProfileManager = services.UserProfileManager;
        _projectConfig = services.ProjectConfig;
        _uiManager.RegisterAll(new List<UIBase> { _startView, _randomJoinFailureToast });
        _isRegistered = true;

        _startView.CreateRoomRequested += OnCreateRoomRequested;
        _startView.JoinLobbyRequested += OnJoinLobbyRequested;
        _startView.RandomJoinRequested += OnRandomJoinRequested;
        _startView.SettingsRequested += OnSettingsRequested;
        _startView.NicknameSubmitted += OnNicknameSubmitted;
        _startView.JoinRoomRequested += OnJoinRoomRequested;
        _startView.RefreshRoomsRequested += OnRefreshRoomsRequested;
        _startView.RoomFlowCancelled += OnRoomFlowCancelled;
        _startView.ExitRequested += OnExitRequested;
        _randomJoinFailureToast.DismissRequested += OnRandomJoinFailureToastDismissRequested;
        _userProfile.Changed += OnUserProfileChanged;

        _uiManager.Open<UI_StartBG>();
        OnUserProfileChanged();
    }

    private void OnDestroy()
    {
        if (_startView == null)
        {
            return;
        }

        _startView.CreateRoomRequested -= OnCreateRoomRequested;
        _startView.JoinLobbyRequested -= OnJoinLobbyRequested;
        _startView.RandomJoinRequested -= OnRandomJoinRequested;
        _startView.SettingsRequested -= OnSettingsRequested;
        _startView.NicknameSubmitted -= OnNicknameSubmitted;
        _startView.JoinRoomRequested -= OnJoinRoomRequested;
        _startView.RefreshRoomsRequested -= OnRefreshRoomsRequested;
        _startView.RoomFlowCancelled -= OnRoomFlowCancelled;
        _startView.ExitRequested -= OnExitRequested;
        if (_randomJoinFailureToast != null)
            _randomJoinFailureToast.DismissRequested -= OnRandomJoinFailureToastDismissRequested;
        if (_userProfile != null)
            _userProfile.Changed -= OnUserProfileChanged;
        _loginCancellation?.Cancel();
        _loginCancellation?.Dispose();

        if (_isRegistered && _uiManager != null)
        {
            _uiManager.Unregister(_startView);
            _uiManager.Unregister(_randomJoinFailureToast);
            _isRegistered = false;
        }

        if (_startView != null)
            Destroy(_startView.gameObject);
        if (_randomJoinFailureToast != null)
            Destroy(_randomJoinFailureToast.gameObject);
    }

    private void OnUserProfileChanged() =>
        _startView.ApplyProfileNickname(_userProfile.Nickname);

    private void OnNicknameSubmitted(string nickname)
    {
        try
        {
            if (!_userProfileManager.ChangeNickname(nickname))
                OnUserProfileChanged();
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            _startView.ShowProfileSaveError("닉네임을 저장하지 못했습니다. 다시 시도해 주세요.");
        }
    }

    private void OnCreateRoomRequested(StartCreateRoomRequest request)
    {
        if (_userProfile.HasNickname)
            ConnectAndCreateRoom(request, _userProfile.Nickname);
    }

    private void OnJoinLobbyRequested()
    {
        if (_userProfile.HasNickname)
            ConnectAndLoadRooms(_userProfile.Nickname);
    }

    private void OnRandomJoinRequested()
    {
        if (_userProfile.HasNickname)
            ConnectAndJoinRandomRoom(_userProfile.Nickname);
    }

    private void OnJoinRoomRequested(ulong roomId, string password) => JoinRoom(roomId, password);

    private void OnRefreshRoomsRequested() => RefreshRooms();

    private void OnRoomFlowCancelled() => DisconnectRoomFlow();

    private async void ConnectAndCreateRoom(StartCreateRoomRequest request, string nickname)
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
                nickname, _projectConfig.RequestTimeout, token);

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

    private async void ConnectAndJoinRandomRoom(string nickname)
    {
        if (_loginCancellation != null) return;

        _loginCancellation = new CancellationTokenSource();
        CancellationToken token = _loginCancellation.Token;
        _startView.ShowRandomJoinProgress();

        try
        {
            await _loginService.ConnectAsync(token);
            _startView.SetConnecting(true, "닉네임을 확인 중...");
            LoginResult login = await _loginService.LoginAsync(
                nickname, _projectConfig.RequestTimeout, token);
            if (!login.IsSuccess)
            {
                await DisconnectAfterLoginFailureAsync();
                ShowRandomJoinFailureNotice(login.Message);
                return;
            }

            await JoinRandomRoomAsync(token);
        }
        catch (OperationCanceledException)
        {
            await _loginService.DisconnectAsync(DisconnectReason.UserRequested);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            await ShowRandomJoinFailureAndDisconnectAsync(
                "랜덤 참가 요청에 실패했습니다. 잠시 후 다시 시도해 주세요.");
        }
        finally
        {
            ReleaseOperation();
        }
    }

    private async Task JoinRandomRoomAsync(CancellationToken token)
    {
        const int maximumListAttempts = 2;

        for (int listAttempt = 0; listAttempt < maximumListAttempts; listAttempt++)
        {
            _startView.SetConnecting(true, "참가 가능한 공개 대기방을 찾는 중...");
            LobbyResult<IReadOnlyList<RoomSummary>> listResult =
                await _lobbyService.GetRoomsAsync(_projectConfig.RequestTimeout, token);
            if (!listResult.IsSuccess)
            {
                await ShowRandomJoinFailureAndDisconnectAsync(
                    $"방 목록을 불러오지 못했습니다. ({listResult.Error})");
                return;
            }

            IReadOnlyList<RoomSummary> rooms =
                listResult.Value ?? Array.Empty<RoomSummary>();
            IReadOnlyList<RoomSummary> candidates =
                _randomJoinRoomSelector.CreateCandidates(rooms);
            if (candidates.Count == 0)
            {
                await ShowRandomJoinFailureAndDisconnectAsync(
                    "랜덤 참가 가능한 공개 대기방이 없습니다.");
                return;
            }

            foreach (RoomSummary room in candidates)
            {
                _startView.SetConnecting(true, $"'{room.RoomTitle}' 방에 참가 중...");
                RoomCommandResult joinResult = await _roomService.JoinAsync(
                    room.RoomIdentifier, string.Empty,
                    _projectConfig.RequestTimeout, token);

                if (joinResult.IsSuccess)
                {
                    _sceneFlow.Load(eSceneId.WaitingRoom);
                    return;
                }

                if (!IsRetryableRandomJoinFailure(joinResult.Result))
                {
                    await ShowRandomJoinFailureAndDisconnectAsync(
                        RoomJoinErrorMessage(joinResult.Result));
                    return;
                }
            }
        }

        await ShowRandomJoinFailureAndDisconnectAsync(
            "선택된 방이 이미 닫혔거나 가득 찼습니다. 잠시 후 다시 시도해 주세요.");
    }

    private async Task ShowRandomJoinFailureAndDisconnectAsync(string message)
    {
        try
        {
            await _loginService.DisconnectAsync(DisconnectReason.UserRequested);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
        }

        ShowRandomJoinFailureNotice(message);
    }

    private void ShowRandomJoinFailureNotice(string message)
    {
        if (_startView == null || _randomJoinFailureToast == null || _uiManager == null)
            return;

        _startView.ShowMainMenu();
        _randomJoinFailureToast.SetMessage(message);
        _uiManager.Open<UI_RandomJoinFailureToast>();
    }

    private void OnRandomJoinFailureToastDismissRequested()
    {
        if (_uiManager != null)
            _uiManager.Close<UI_RandomJoinFailureToast>();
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

    private static bool IsRetryableRandomJoinFailure(PacketResultCode result) =>
        result == PacketResultCode.RoomNotFound ||
        result == PacketResultCode.RoomFull ||
        result == PacketResultCode.InvalidState;

    private static void OnSettingsRequested()
    {
        Debug.Log("Settings UI is not implemented yet.");
    }

    private async Task ShowRoomFailureAndDisconnectAsync(string message)
    {
        await _loginService.DisconnectAsync(DisconnectReason.UserRequested);
        if (_startView != null)
        {
            _startView.ShowConnectionError(message);
        }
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
