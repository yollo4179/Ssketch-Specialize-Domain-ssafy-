using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

public sealed class MainMenuEntryPoint : MonoBehaviour
{
    [SerializeField] private UI_StartBG _startView;
    [SerializeField] private UI_RandomJoinFailureToast _randomJoinFailureToast;
    [SerializeField] private UI_Settings _settingsView;
    [SerializeField] private UI_SettingsModal _settingsModal;
    [SerializeField] private UI_SettingsToast _settingsToast;
    private UI_CreateRoom _createRoomView;
    private UI_RoomJoin _roomJoinView;
    private UI_RoomPasswordModal _roomPasswordModal;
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
        _createRoomView = _startView != null ? _startView.CreateRoomView : null;
        _roomJoinView = _startView != null ? _startView.RoomJoinView : null;
        _roomPasswordModal = _startView != null ? _startView.RoomPasswordModal : null;
        if (_startView == null || _createRoomView == null || _roomJoinView == null ||
            _roomPasswordModal == null || _randomJoinFailureToast == null ||
            _settingsView == null || _settingsModal == null || _settingsToast == null)
        {
            throw new InvalidOperationException(
                "MainMenuEntryPoint에 시작 화면, 방 UI와 설정 창·모달·알림을 연결해 주세요.");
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
        _uiManager.RegisterAll(new List<UIBase>
        {
            _startView,
            _createRoomView,
            _roomJoinView,
            _roomPasswordModal,
            _randomJoinFailureToast,
            _settingsView,
            _settingsModal,
            _settingsToast
        });
        _isRegistered = true;

        _settingsView.Configure(services.Settings, _uiManager, _settingsModal, _settingsToast);

        _startView.CreateRoomScreenRequested += OnCreateRoomScreenRequested;
        _startView.JoinLobbyRequested += OnJoinLobbyRequested;
        _startView.RandomJoinRequested += OnRandomJoinRequested;
        _startView.SettingsRequested += OnSettingsRequested;
        _startView.MakersRequested += OnMakersRequested;
        _startView.NicknameSubmitted += OnNicknameSubmitted;
        _startView.NicknameEditorRequested += OnNicknameEditorRequested;
        _startView.ExitRequested += OnExitRequested;
        _createRoomView.CreateRequested += OnCreateRoomRequested;
        _createRoomView.BackRequested += OnCreateRoomBackRequested;
        _roomJoinView.JoinRequested += OnRoomJoinRequested;
        _roomJoinView.CodeJoinRequested += OnRoomCodeJoinRequested;
        _roomJoinView.RefreshRequested += OnRefreshRoomsRequested;
        _roomJoinView.BackRequested += OnRoomJoinBackRequested;
        _roomPasswordModal.JoinRequested += OnPasswordJoinRequested;
        _roomPasswordModal.CancelRequested += OnPasswordCancelRequested;
        _randomJoinFailureToast.DismissRequested += OnRandomJoinFailureToastDismissRequested;
        _settingsToast.DismissRequested += OnSettingsToastDismissRequested;
        _userProfile.Changed += OnUserProfileChanged;

        _uiManager.Open<UI_StartBG>();
        OnUserProfileChanged();

        // 첫 실행이면 메뉴 대신 닉네임 카드부터 띄웁니다. 프로필이 이미 있으면
        // 아무 일도 하지 않으므로 두 번째 실행부터는 바로 메뉴가 보입니다.
        _startView.ShowNicknameSetupIfMissing();
    }

    private void OnDestroy()
    {
        if (_startView == null)
        {
            return;
        }

        _startView.CreateRoomScreenRequested -= OnCreateRoomScreenRequested;
        _startView.JoinLobbyRequested -= OnJoinLobbyRequested;
        _startView.RandomJoinRequested -= OnRandomJoinRequested;
        _startView.SettingsRequested -= OnSettingsRequested;
        _startView.MakersRequested -= OnMakersRequested;
        _startView.NicknameSubmitted -= OnNicknameSubmitted;
        _startView.NicknameEditorRequested -= OnNicknameEditorRequested;
        _startView.ExitRequested -= OnExitRequested;
        if (_createRoomView != null)
        {
            _createRoomView.CreateRequested -= OnCreateRoomRequested;
            _createRoomView.BackRequested -= OnCreateRoomBackRequested;
        }
        if (_roomJoinView != null)
        {
            _roomJoinView.JoinRequested -= OnRoomJoinRequested;
            _roomJoinView.CodeJoinRequested -= OnRoomCodeJoinRequested;
            _roomJoinView.RefreshRequested -= OnRefreshRoomsRequested;
            _roomJoinView.BackRequested -= OnRoomJoinBackRequested;
        }
        if (_roomPasswordModal != null)
        {
            _roomPasswordModal.JoinRequested -= OnPasswordJoinRequested;
            _roomPasswordModal.CancelRequested -= OnPasswordCancelRequested;
        }
        if (_randomJoinFailureToast != null)
            _randomJoinFailureToast.DismissRequested -= OnRandomJoinFailureToastDismissRequested;
        if (_settingsToast != null)
            _settingsToast.DismissRequested -= OnSettingsToastDismissRequested;
        if (_userProfile != null)
            _userProfile.Changed -= OnUserProfileChanged;
        _loginCancellation?.Cancel();
        _loginCancellation?.Dispose();

        if (_isRegistered && _uiManager != null)
        {
            _uiManager.Unregister(_startView);
            _uiManager.Unregister(_createRoomView);
            _uiManager.Unregister(_roomJoinView);
            _uiManager.Unregister(_roomPasswordModal);
            _uiManager.Unregister(_randomJoinFailureToast);
            _uiManager.Unregister(_settingsView);
            _uiManager.Unregister(_settingsModal);
            _uiManager.Unregister(_settingsToast);
            _isRegistered = false;
        }

        if (_startView != null)
            Destroy(_startView.gameObject);
        if (_createRoomView != null)
            Destroy(_createRoomView.gameObject);
        if (_roomJoinView != null)
            Destroy(_roomJoinView.gameObject);
        if (_roomPasswordModal != null)
            Destroy(_roomPasswordModal.gameObject);
        if (_randomJoinFailureToast != null)
            Destroy(_randomJoinFailureToast.gameObject);
        if (_settingsView != null)
            Destroy(_settingsView.gameObject);
        if (_settingsModal != null)
            Destroy(_settingsModal.gameObject);
        if (_settingsToast != null)
            Destroy(_settingsToast.gameObject);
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
            LogPrinter.LogException(exception);
            _startView.ShowProfileSaveError("닉네임을 저장하지 못했습니다. 다시 시도해 주세요.");
        }
    }

    private void OnCreateRoomRequested(StartCreateRoomRequest request)
    {
        if (_userProfile.HasNickname)
            ConnectAndCreateRoom(request, _userProfile.Nickname);
    }

    /// <summary>로비에서 간판 하나가 여는 화면입니다.</summary>
    private enum LobbyScreen { None, CreateRoom, RoomJoin, Settings, Credits }

    /// <summary>
    /// 지정한 화면만 남기고 나머지 로비 화면을 닫습니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 로비 화면들은 간판을 가리지 않고 <b>옆에 겹치도록</b> 놓여 있습니다. 간판이 계속
    /// 눌리는 것이 의도이고(다른 메뉴로 가는 유일한 출구입니다), 그래서 화면이 떠 있는
    /// 채로 다른 간판을 누를 수 있습니다. 그때 새 화면만 열면 <b>둘이 겹쳐 뜹니다.</b>
    /// </para>
    /// <para>
    /// 예전에는 각 처리기가 자기가 아는 화면만 닫았습니다 — 방 만들기는 방 목록만 닫고,
    /// 설정은 아무것도 닫지 않는 식이라 조합에 따라 구멍이 생겼습니다. 닫는 규칙을 한
    /// 곳에 모아 두면 화면이 늘어나도 여기만 고치면 됩니다.
    /// </para>
    /// <para>
    /// 닉네임 카드는 여기서 다루지 않습니다. 그 카드는 스스로 간판(<c>MenuPanel</c>)을
    /// 꺼서, 떠 있는 동안에는 다른 간판을 누를 수 없습니다.
    /// </para>
    /// </remarks>
    private void ShowOnly(LobbyScreen screen)
    {
        if (screen != LobbyScreen.CreateRoom) _uiManager.Close<UI_CreateRoom>();
        if (screen != LobbyScreen.RoomJoin)
        {
            // 비밀번호 모달은 방 목록에 딸린 것이라 목록과 함께 사라져야 합니다.
            _uiManager.Close<UI_RoomPasswordModal>();
            _uiManager.Close<UI_RoomJoin>();
        }
        if (screen != LobbyScreen.Settings) _uiManager.Close<UI_Settings>();
        if (screen != LobbyScreen.Credits) _startView.HideCredits();
    }

    private void OnCreateRoomScreenRequested()
    {
        if (!_userProfile.HasNickname)
            return;

        // 방 만들기 패널은 좌측 로고와 간판을 가리지 않고 오른쪽에 겹칩니다.
        // 간판은 계속 보이고 계속 눌립니다 - 다른 메뉴로 넘어가는 유일한 출구입니다.
        ShowOnly(LobbyScreen.CreateRoom);
        _createRoomView.Prepare();
        _uiManager.Open<UI_CreateRoom>();
    }

    private void OnCreateRoomBackRequested()
    {
        // 메인 메뉴는 열린 채였으므로 다시 열지 않습니다.
        _loginCancellation?.Cancel();
        _uiManager.Close<UI_CreateRoom>();
        _startView.ShowMainMenu();
    }

    private void OnJoinLobbyRequested()
    {
        if (!_userProfile.HasNickname) return;

        // 접속과 목록 조회는 시간이 걸립니다. 그 사이에도 떠 있던 화면은 바로 닫아야
        // 합니다 — 목록이 도착할 때 닫으면 설정 창이 몇 초 동안 겹쳐 남습니다.
        ShowOnly(LobbyScreen.RoomJoin);
        ConnectAndLoadRooms(_userProfile.Nickname);
    }

    private void OnRandomJoinRequested()
    {
        if (!_userProfile.HasNickname) return;

        // 랜덤 참가는 화면을 열지 않고 바로 방으로 들어갑니다. 떠 있던 것은 닫습니다.
        ShowOnly(LobbyScreen.None);
        ConnectAndJoinRandomRoom(_userProfile.Nickname);
    }

    private void OnRefreshRoomsRequested() => RefreshRooms();

    private void OnRoomJoinRequested(RoomSummary room)
    {
        if (room == null)
            return;

        if (room.IsPrivateRoom)
        {
            _roomPasswordModal.Prepare(room);
            _uiManager.Open<UI_RoomPasswordModal>();
            return;
        }

        JoinRoom(room, string.Empty, false);
    }

    /// <summary>
    /// 목록에 없는 코드를 서버에 물어 방을 찾고 그대로 들어갑니다.
    /// </summary>
    /// <remarks>
    /// 1024 는 <c>RoomIdentifier</c> 만 돌려줍니다 — 제목도 비공개 여부도 없습니다. 그래서
    /// 비공개는 미리 물어보지 못하고, 입장을 시도해 서버가 <c>PasswordRequired</c> 를
    /// 돌려주면 그때 비밀번호 창을 엽니다.
    /// </remarks>
    /// <summary>
    /// 목록에 없는 6자리 방 코드를 서버에 물어 방을 찾고 그대로 들어갑니다.
    /// </summary>
    /// <remarks>
    /// 방 번호(<c>RoomIdentifier</c>)로는 들어가지 않습니다. 1,2,3… 으로 연속되는 값이라
    /// 찍어 넣는 것만으로 남의 방에 들어갈 수 있습니다. 6자리 코드는 방마다 무작위로
    /// 발급되며 방이 사라지면 회수됩니다.
    ///
    /// 1024 는 <c>RoomIdentifier</c> 만 돌려줍니다 — 제목도 비공개 여부도 없습니다. 그래서
    /// 비공개는 미리 물어보지 못하고, 입장을 시도해 서버가 <c>PasswordRequired</c> 를
    /// 돌려주면 그때 비밀번호 창을 엽니다.
    /// </remarks>
    private async void OnRoomCodeJoinRequested(uint roomCode)
    {
        if (_loginCancellation != null) return;

        // 목록에 같은 코드가 이미 있으면 서버에 다시 물지 않고 바로 들어간다.
        // 제목·정원이 들어 있는 그쪽 요약을 쓰는 것이 화면에도 낫다.
        if (_roomJoinView.TryGetLoadedRoomByCode(roomCode, out RoomSummary listed))
        {
            OnRoomJoinRequested(listed);
            return;
        }

        _loginCancellation = new CancellationTokenSource();
        try
        {
            RoomFindResult found = await _roomService.FindRoomByCodeAsync(
                roomCode, _projectConfig.RequestTimeout, _loginCancellation.Token);

            if (!found.IsSuccess)
            {
                _roomJoinView.ShowJoinErrorToast(found.Result == PacketResultCode.RoomNotFound
                    ? $"코드 {roomCode} 인 방이 없습니다."
                    : $"방을 찾지 못했습니다. ({found.Result})");

                // 치우지 않고 나가면 _loginCancellation 이 남아 다음 조회가 영영 막힌다.
                ClearLoginCancellation();
                return;
            }

            // 입장으로 넘기기 전에 조회용 토큰을 먼저 치우고, 그 뒤로는 이 메서드가
            // 토큰을 다시 건드리지 않는다. JoinRoom 은 async void 라 첫 await 에서 제어가
            // 돌아오는데, 그때는 이미 JoinRoom 이 자기 CTS 를 넣어 둔 뒤다. 여기서
            // finally 로 한 번 더 치우면 진행 중인 입장의 토큰을 Dispose 해 버린다.
            ClearLoginCancellation();
            JoinRoom(BuildCodeRoom(found.RoomIdentifier, roomCode), string.Empty, false);
            return;
        }
        catch (OperationCanceledException) { }
        catch (Exception exception)
        {
            LogPrinter.LogException(exception);
            _roomJoinView.ShowJoinErrorToast("방을 찾는 중 오류가 발생했습니다.");
        }

        ClearLoginCancellation();
    }

    private void ClearLoginCancellation()
    {
        _loginCancellation?.Dispose();
        _loginCancellation = null;
    }

    /// <summary>
    /// 코드 조회는 방 번호만 주므로, 입장에 필요한 최소한의 정보만 채웁니다.
    /// 목록에 같은 방이 있으면 제목·정원이 들어 있는 그쪽을 씁니다.
    /// </summary>
    private RoomSummary BuildCodeRoom(ulong roomIdentifier, uint roomCode)
    {
        if (_roomJoinView.TryGetLoadedRoom(roomIdentifier, out RoomSummary known)) return known;

        return new RoomSummary(roomIdentifier, RoomState.Waiting, 0, 0, 0, false,
            $"코드 {roomCode}", string.Empty, roomCode);
    }

    private void OnPasswordJoinRequested(RoomSummary room, string password) =>
        JoinRoom(room, password, true);

    private void OnPasswordCancelRequested() =>
        _uiManager.Close<UI_RoomPasswordModal>();

    private void OnRoomJoinBackRequested()
    {
        // 메인 화면은 열린 채였으므로 다시 열지 않습니다.
        _uiManager.Close<UI_RoomPasswordModal>();
        _uiManager.Close<UI_RoomJoin>();
        // 초기 목록 로딩 때 메인 화면에 걸어 둔 busy 문구와 버튼 잠금을 반드시 해제합니다.
        _startView.ShowMainMenu();
        DisconnectRoomFlow();
    }

    private async void ConnectAndCreateRoom(StartCreateRoomRequest request, string nickname)
    {
        if (_loginCancellation != null) return;

        _loginCancellation = new CancellationTokenSource();
        CancellationToken token = _loginCancellation.Token;
        _createRoomView.SetBusy("서버에 연결 중...");

        try
        {
            await _loginService.ConnectAsync(token);

            _createRoomView.SetBusy("닉네임을 확인 중...");
            LoginResult result = await _loginService.LoginAsync(
                nickname, _projectConfig.RequestTimeout, token);

            if (!result.IsSuccess)
            {
                await DisconnectAfterLoginFailureAsync();
                _createRoomView.ShowError(result.Message);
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
            LogPrinter.LogException(exception);
            await DisconnectAfterLoginFailureAsync();
            if (_createRoomView != null)
                _createRoomView.ShowError("서버에 접속할 수 없습니다. 잠시 후 다시 시도해 주세요.");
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
                ShowMainFailureNotice(login.Message);
                return;
            }
            await LoadRoomsAsync(token);
        }
        catch (OperationCanceledException) { await _loginService.DisconnectAsync(DisconnectReason.UserRequested); }
        catch (Exception exception)
        {
            LogPrinter.LogException(exception);
            await DisconnectAfterLoginFailureAsync();
            ShowMainFailureNotice("서버에 접속할 수 없습니다. 잠시 후 다시 시도해 주세요.");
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
                ShowMainFailureNotice(login.Message);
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
            LogPrinter.LogException(exception);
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
                    room.RoomIdentifier, string.Empty, room.RoomCode,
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
            LogPrinter.LogException(exception);
        }

        ShowMainFailureNotice(message);
    }

    private void ShowMainFailureNotice(string message)
    {
        if (_startView == null)
            return;

        _startView.ShowMainMenu();
        if (_randomJoinFailureToast == null || _uiManager == null)
            return;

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
        _createRoomView.SetBusy("방을 생성 중...");
        CreateRoomCommand command = new CreateRoomCommand(
            request.MaximumPlayers,
            request.MaxDay,
            request.Title,
            request.IsPrivate,
            request.Password,
            request.AiEvaluatorEnabled);
        LobbyResult<ulong> result = await _lobbyService.CreateRoomAsync(
            command, _projectConfig.RequestTimeout, token);

        if (result.IsSuccess)
        {
            // 서버도 이 값을 받아 AI 를 켠 방에서만 판정(2304)을 받습니다. 판정을 할지는
            // 호스트가 될 이 클라이언트가 방 ID 와 함께 기억해 두고 아침 평가 때 정합니다.
            AiEvaluatorRoomSetting.Remember(result.Value, request.AiEvaluatorEnabled);
            return true;
        }

        await _loginService.DisconnectAsync(DisconnectReason.UserRequested);
        _createRoomView.ShowError($"방을 생성하지 못했습니다. ({result.Error})");
        return false;
    }

    private async Task LoadRoomsAsync(CancellationToken token)
    {
        bool isInitialLoad = !_roomJoinView.IsOpen;
        if (isInitialLoad)
            _startView.SetConnecting(true, "방 목록을 불러오는 중...");
        else
            _roomJoinView.ShowLoading("방 목록을 불러오는 중...");

        LobbyResult<IReadOnlyList<RoomSummary>> listResult =
            await _lobbyService.GetRoomsAsync(_projectConfig.RequestTimeout, token);
        if (!listResult.IsSuccess)
        {
            string message = $"방 목록을 불러오지 못했습니다. ({listResult.Error})";
            if (isInitialLoad)
                await ShowRoomFailureAndDisconnectAsync(message);
            else
                _roomJoinView.ShowError(message);
            return;
        }

        _roomJoinView.ShowRooms(listResult.Value);
        if (isInitialLoad)
        {
            // 방 목록도 방 만들기처럼 메인 화면 위에 겹칩니다. 간판은 계속 눌립니다.
            // 목록 뒤의 메인 화면에는 초기 로딩 busy 상태를 남기지 않습니다.
            _startView.ShowMainMenu();
            ShowOnly(LobbyScreen.RoomJoin);
            _uiManager.Open<UI_RoomJoin>();
        }
    }

    private async void RefreshRooms()
    {
        if (_loginCancellation != null) return;
        _loginCancellation = new CancellationTokenSource();
        try { await LoadRoomsAsync(_loginCancellation.Token); }
        catch (OperationCanceledException) { }
        catch (Exception exception) { LogPrinter.LogException(exception); _roomJoinView.ShowError("방 목록을 갱신하지 못했습니다."); }
        finally { ReleaseOperation(); }
    }

    private async void JoinRoom(RoomSummary room, string password, bool fromPasswordModal)
    {
        if (_loginCancellation != null || room == null) return;
        _loginCancellation = new CancellationTokenSource();
        try
        {
            if (fromPasswordModal)
                _roomPasswordModal.SetBusy("비밀번호를 확인하고 있습니다...");
            else
                _roomJoinView.ShowLoading($"'{room.RoomTitle}' 방에 참가 중...");

            RoomCommandResult result = await _roomService.JoinAsync(
                room.RoomIdentifier, password, room.RoomCode,
                _projectConfig.RequestTimeout, _loginCancellation.Token);
            if (result.IsSuccess) { _sceneFlow.Load(eSceneId.WaitingRoom); return; }

            // 코드로 찾은 방은 비공개 여부를 미리 알 수 없습니다. 서버가 비밀번호를
            // 요구하면 실패 문구 대신 입력창을 엽니다.
            if (!fromPasswordModal && result.Result == PacketResultCode.PasswordRequired)
            {
                _roomPasswordModal.Prepare(room);
                _uiManager.Open<UI_RoomPasswordModal>();
                return;
            }

            string message = RoomJoinErrorMessage(result.Result);
            if (fromPasswordModal && result.Result == PacketResultCode.PasswordMismatch)
            {
                _roomPasswordModal.ShowError(message);
                return;
            }

            if (_roomPasswordModal.IsOpen)
                _uiManager.Close<UI_RoomPasswordModal>();
            _roomJoinView.ShowJoinErrorToast(message);
            if (result.Result == PacketResultCode.RoomNotFound || result.Result == PacketResultCode.RoomFull || result.Result == PacketResultCode.InvalidState)
                await LoadRoomsAsync(_loginCancellation.Token);
        }
        catch (OperationCanceledException) { }
        catch (Exception exception)
        {
            LogPrinter.LogException(exception);
            if (fromPasswordModal)
                _roomPasswordModal.ShowError("방 참가 요청에 실패했습니다.");
            else
                _roomJoinView.ShowJoinErrorToast("방 참가 요청에 실패했습니다.");
        }
        finally { ReleaseOperation(); }
    }

    private async void DisconnectRoomFlow()
    {
        if (_loginCancellation != null) return;
        try { await _loginService.DisconnectAsync(DisconnectReason.UserRequested); }
        catch (Exception exception) { LogPrinter.LogException(exception); }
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
        PacketResultCode.PasswordRequired => "비밀번호가 필요한 방입니다.",
        _ => $"방에 참가하지 못했습니다. ({result})"
    };

    private static bool IsRetryableRandomJoinFailure(PacketResultCode result) =>
        result == PacketResultCode.RoomNotFound ||
        result == PacketResultCode.RoomFull ||
        result == PacketResultCode.InvalidState;

    private void OnSettingsRequested()
    {
        _startView.ShowMainMenu();
        ShowOnly(LobbyScreen.Settings);
        _uiManager.Open<UI_Settings>();
    }

    private void OnSettingsToastDismissRequested()
    {
        if (_uiManager != null)
            _uiManager.Close<UI_SettingsToast>();
    }

    /// <summary>"제작진" 간판입니다. 만든 사람 목록은 StartScene 안에 있는 판이라
    /// 화면 전환 없이 그 자리에서 덮어 띄웁니다.</summary>
    private void OnMakersRequested()
    {
        ShowOnly(LobbyScreen.Credits);
        _startView.ShowCredits();
    }

    /// <summary>닉네임 카드가 열리기 전에 다른 로비 화면을 모두 닫습니다.</summary>
    private void OnNicknameEditorRequested() => ShowOnly(LobbyScreen.None);

    private async Task ShowRoomFailureAndDisconnectAsync(string message)
    {
        await _loginService.DisconnectAsync(DisconnectReason.UserRequested);
        if (_startView != null)
        {
            ShowMainFailureNotice(message);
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
