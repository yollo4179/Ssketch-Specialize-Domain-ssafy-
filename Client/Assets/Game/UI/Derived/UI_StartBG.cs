using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class StartCreateRoomRequest
{
    public StartCreateRoomRequest(string nickname, string title, byte maximumPlayers,
        byte gameModeId, bool isPrivate, string password)
    { Nickname = nickname; Title = title; MaximumPlayers = maximumPlayers; GameModeId = gameModeId; IsPrivate = isPrivate; Password = password; }
    public string Nickname { get; }
    public string Title { get; }
    public byte MaximumPlayers { get; }
    public byte GameModeId { get; }
    public bool IsPrivate { get; }
    public string Password { get; }
}

public sealed class UI_StartBG : UIWindow
{
    private enum eButtons { CreateRoomButton, JoinRoomButton, SettingsButton, ExitButton, ConnectButton, CancelButton }
    private enum eTexts { CreateRoomLabel, JoinRoomLabel, SettingsLabel, ExitLabel, ConnectLabel, CancelLabel, NicknameGuideLabel, StatusLabel }
    private enum eInputFields { NicknameInput }
    private enum eObjects { MenuPanel, MainMenuButtons, NicknamePanel }

    [SerializeField] private UI_StartRoomFlow _roomFlow;
    private Button _createButton, _joinButton, _settingsButton, _exitButton, _connectButton, _cancelButton;
    private TMP_InputField _nickname;
    private TextMeshProUGUI _connectLabel, _nicknameGuide, _status;
    private GameObject _mainButtons, _nicknamePanel;
    private readonly List<UI_StartRoomRow> _rows = new List<UI_StartRoomRow>();
    private RoomSummary _selectedRoom;

    public event Action<StartCreateRoomRequest> CreateRoomRequested;
    public event Action<string> JoinLobbyRequested;
    public event Action<ulong, string> JoinRoomRequested;
    public event Action RefreshRoomsRequested;
    public event Action RoomFlowCancelled;
    public event Action SettingsRequested;
    public event Action ExitRequested;

    protected override void OnInitialize()
    {
        base.OnInitialize();
        Bind<Button>(typeof(eButtons)); Bind<TextMeshProUGUI>(typeof(eTexts));
        Bind<TMP_InputField>(typeof(eInputFields)); Bind<GameObject>(typeof(eObjects));
        _createButton = GetButton(0); _joinButton = GetButton(1); _settingsButton = GetButton(2); _exitButton = GetButton(3);
        _connectButton = GetButton(4); _cancelButton = GetButton(5); _connectLabel = Get<TextMeshProUGUI>(4);
        _nicknameGuide = Get<TextMeshProUGUI>(6); _status = Get<TextMeshProUGUI>(7); _nickname = Get<TMP_InputField>(0);
        _mainButtons = GetObject(1); _nicknamePanel = GetObject(2);
        if (_roomFlow == null) throw new MissingReferenceException("StartScene의 UI_StartBG에 UI_StartRoomFlow 프리팹을 연결해 주세요.");

        Get<TextMeshProUGUI>(0).text = "방 생성"; Get<TextMeshProUGUI>(1).text = "방 참가";
        Get<TextMeshProUGUI>(2).text = "설정"; Get<TextMeshProUGUI>(3).text = "나가기"; Get<TextMeshProUGUI>(5).text = "뒤로";
        _nicknameGuide.text = "닉네임을 입력하면 서버의 방 목록을 불러옵니다.";
        Configure(_nickname, LobbyProtocolLimits.MaximumTextLength, TMP_InputField.ContentType.Standard);
        Configure(_roomFlow.CreateNickname, LobbyProtocolLimits.MaximumTextLength, TMP_InputField.ContentType.Standard);
        Configure(_roomFlow.RoomTitle, LobbyProtocolLimits.MaximumTextLength, TMP_InputField.ContentType.Standard);
        Configure(_roomFlow.MaximumPlayers, 1, TMP_InputField.ContentType.IntegerNumber);
        Configure(_roomFlow.GameMode, 3, TMP_InputField.ContentType.IntegerNumber);
        Configure(_roomFlow.CreatePassword, LobbyProtocolLimits.MaximumPasswordBytes, TMP_InputField.ContentType.Password);
        Configure(_roomFlow.JoinPassword, LobbyProtocolLimits.MaximumPasswordBytes, TMP_InputField.ContentType.Password);
        _roomFlow.MaximumPlayers.text = "6"; _roomFlow.GameMode.text = "0";

        _createButton.onClick.AddListener(ShowCreate); _joinButton.onClick.AddListener(ShowJoinLogin);
        _settingsButton.onClick.AddListener(OnSettings); _exitButton.onClick.AddListener(OnExit);
        _connectButton.onClick.AddListener(SubmitJoinLogin); _cancelButton.onClick.AddListener(Cancel);
        _roomFlow.CreateSubmit.onClick.AddListener(SubmitCreate); _roomFlow.CreateBack.onClick.AddListener(Cancel);
        _roomFlow.Refresh.onClick.AddListener(OnRefresh); _roomFlow.JoinSubmit.onClick.AddListener(SubmitSelected);
        _roomFlow.JoinBack.onClick.AddListener(Cancel); _roomFlow.PrivateRoom.onValueChanged.AddListener(OnPrivateChanged);
        _roomFlow.CreatePassword.gameObject.SetActive(false); ShowMain();
    }

    public void SetConnecting(bool busy, string message) { SetInteractable(!busy); SetStatus(message); }
    public void ShowConnectionError(string message) { SetInteractable(true); SetStatus(message); }

    public void ShowRoomList(IReadOnlyList<RoomSummary> rooms)
    {
        _mainButtons.SetActive(false); _nicknamePanel.SetActive(false); _roomFlow.CreatePanel.SetActive(false); _roomFlow.RoomPanel.SetActive(true);
        ClearRows(); _selectedRoom = null; _roomFlow.Selection.text = "참가할 방을 선택해 주세요.";
        _roomFlow.JoinPassword.gameObject.SetActive(false); _roomFlow.JoinPassword.text = string.Empty; _roomFlow.JoinSubmit.interactable = false;
        if (rooms == null || rooms.Count == 0) { _roomFlow.RoomStatus.text = "현재 생성된 방이 없습니다."; return; }
        _roomFlow.RoomStatus.text = $"방 {rooms.Count}개";
        foreach (RoomSummary room in rooms)
        {
            UI_StartRoomRow row = Instantiate(_roomFlow.RoomRowPrefab, _roomFlow.RoomContent, false);
            row.gameObject.SetActive(true); row.SetRoom(room); row.Selected += SelectRoom; _rows.Add(row);
        }
    }

    private void ShowCreate() { _mainButtons.SetActive(false); _nicknamePanel.SetActive(false); _roomFlow.RoomPanel.SetActive(false); _roomFlow.CreatePanel.SetActive(true); _roomFlow.CreateStatus.text = string.Empty; _roomFlow.CreateNickname.ActivateInputField(); }
    private void ShowJoinLogin() { _mainButtons.SetActive(false); _roomFlow.CreatePanel.SetActive(false); _roomFlow.RoomPanel.SetActive(false); _nicknamePanel.SetActive(true); _connectLabel.text = "방 목록 조회"; SetConnecting(false, string.Empty); _nickname.ActivateInputField(); }
    private void ShowMain() { _mainButtons.SetActive(true); _nicknamePanel.SetActive(false); _roomFlow.CreatePanel.SetActive(false); _roomFlow.RoomPanel.SetActive(false); }
    private void Cancel() { ShowMain(); RoomFlowCancelled?.Invoke(); }

    private void SubmitJoinLogin()
    {
        string value = _nickname.text.Trim();
        if (!NicknameValidator.TryValidate(value, out string error)) { ShowConnectionError(error); return; }
        JoinLobbyRequested?.Invoke(value);
    }

    private void SubmitCreate()
    {
        string nickname = _roomFlow.CreateNickname.text.Trim(), title = _roomFlow.RoomTitle.text.Trim(), password = _roomFlow.CreatePassword.text;
        if (!NicknameValidator.TryValidate(nickname, out string error)) { _roomFlow.CreateStatus.text = error; return; }
        if (string.IsNullOrWhiteSpace(title)) { _roomFlow.CreateStatus.text = "방 제목을 입력해 주세요."; return; }
        if (Encoding.UTF8.GetByteCount(title) > LobbyProtocolLimits.MaximumRoomTitleBytes) { _roomFlow.CreateStatus.text = "방 제목은 UTF-8 60바이트 이하여야 합니다."; return; }
        if (!byte.TryParse(_roomFlow.MaximumPlayers.text, out byte max) || max < 1 || max > 6) { _roomFlow.CreateStatus.text = "최대 인원은 1~6명이어야 합니다."; return; }
        if (!byte.TryParse(_roomFlow.GameMode.text, out byte mode)) { _roomFlow.CreateStatus.text = "게임 모드 ID는 0~255 숫자여야 합니다."; return; }
        if (_roomFlow.PrivateRoom.isOn && string.IsNullOrEmpty(password)) { _roomFlow.CreateStatus.text = "비공개 방은 비밀번호가 필요합니다."; return; }
        if (Encoding.UTF8.GetByteCount(password) > LobbyProtocolLimits.MaximumPasswordBytes) { _roomFlow.CreateStatus.text = "비밀번호는 UTF-8 20바이트 이하여야 합니다."; return; }
        CreateRoomRequested?.Invoke(new StartCreateRoomRequest(nickname, title, max, mode, _roomFlow.PrivateRoom.isOn, _roomFlow.PrivateRoom.isOn ? password : string.Empty));
    }

    private void SelectRoom(RoomSummary room)
    {
        _selectedRoom = room; _roomFlow.Selection.text = $"선택: {room.RoomTitle} ({room.PlayerCount}/{room.MaximumPlayers})";
        _roomFlow.JoinPassword.text = string.Empty; _roomFlow.JoinPassword.gameObject.SetActive(room.IsPrivateRoom); _roomFlow.JoinSubmit.interactable = true;
        if (room.IsPrivateRoom) _roomFlow.JoinPassword.ActivateInputField();
    }

    private void SubmitSelected()
    {
        if (_selectedRoom == null) return;
        string password = _selectedRoom.IsPrivateRoom ? _roomFlow.JoinPassword.text : string.Empty;
        if (_selectedRoom.IsPrivateRoom && string.IsNullOrEmpty(password)) { _roomFlow.RoomStatus.text = "비밀번호를 입력해 주세요."; return; }
        if (Encoding.UTF8.GetByteCount(password) > LobbyProtocolLimits.MaximumPasswordBytes) { _roomFlow.RoomStatus.text = "비밀번호는 UTF-8 20바이트 이하여야 합니다."; return; }
        JoinRoomRequested?.Invoke(_selectedRoom.RoomIdentifier, password);
    }

    private void SetInteractable(bool value)
    {
        _connectButton.interactable = value; _cancelButton.interactable = value; _roomFlow.CreateSubmit.interactable = value;
        _roomFlow.CreateBack.interactable = value; _roomFlow.Refresh.interactable = value; _roomFlow.JoinBack.interactable = value;
        _roomFlow.JoinSubmit.interactable = value && _selectedRoom != null;
    }
    private void SetStatus(string value) { value ??= string.Empty; if (_roomFlow.CreatePanel.activeSelf) _roomFlow.CreateStatus.text = value; else if (_roomFlow.RoomPanel.activeSelf) _roomFlow.RoomStatus.text = value; else _status.text = value; }
    private void OnPrivateChanged(bool value) { _roomFlow.CreatePassword.gameObject.SetActive(value); if (!value) _roomFlow.CreatePassword.text = string.Empty; }
    private void OnRefresh() => RefreshRoomsRequested?.Invoke();
    private void OnSettings() => SettingsRequested?.Invoke();
    private void OnExit() => ExitRequested?.Invoke();
    private static void Configure(TMP_InputField input, int limit, TMP_InputField.ContentType type) { input.characterLimit = limit; input.lineType = TMP_InputField.LineType.SingleLine; input.contentType = type; input.ForceLabelUpdate(); }
    private void ClearRows() { foreach (UI_StartRoomRow row in _rows) if (row != null) { row.Selected -= SelectRoom; Destroy(row.gameObject); } _rows.Clear(); }
}
