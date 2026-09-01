using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class StartCreateRoomRequest
{
    public StartCreateRoomRequest(string title, byte maximumPlayers,
        byte gameModeId, bool isPrivate, string password)
    { Title = title; MaximumPlayers = maximumPlayers; GameModeId = gameModeId; IsPrivate = isPrivate; Password = password; }
    public string Title { get; }
    public byte MaximumPlayers { get; }
    public byte GameModeId { get; }
    public bool IsPrivate { get; }
    public string Password { get; }
}

public sealed class UI_StartBG : UIWindow
{
    private enum eButtons { CreateRoomButton, JoinRoomButton, RandomJoinButton, SettingsButton, NicknameButton, ExitButton, ConnectButton, CancelButton }
    private enum eTexts { CreateRoomLabel, JoinRoomLabel, RandomJoinLabel, SettingsLabel, NicknameLabel, ExitLabel, ConnectLabel, CancelLabel, NicknameGuideLabel, StatusLabel, WelcomeLabel }
    private enum eInputFields { NicknameInput }
    private enum eObjects { MenuPanel, WelcomeBox, NicknamePanel }
    private enum eRectTransforms { WelcomeBox }

    [SerializeField] private UI_StartRoomFlow _roomFlow;
    private Button _createButton, _joinButton, _randomJoinButton, _settingsButton, _nicknameButton, _exitButton, _connectButton, _cancelButton;
    private TMP_InputField _nickname;
    private TextMeshProUGUI _nicknameLabel, _randomJoinLabel, _connectLabel, _nicknameGuide, _status, _welcomeLabel;
    private GameObject _welcomeBox;
    private RectTransform _welcomeBoxRect;
    private GameObject _menuPanel, _nicknamePanel;
    private readonly List<UI_StartRoomRow> _rows = new List<UI_StartRoomRow>();
    private RoomSummary _selectedRoom;
    private string _profileNickname = string.Empty;

    public event Action<StartCreateRoomRequest> CreateRoomRequested;
    public event Action JoinLobbyRequested;
    public event Action RandomJoinRequested;
    public event Action SettingsRequested;
    public event Action<string> NicknameSubmitted;
    public event Action<ulong, string> JoinRoomRequested;
    public event Action RefreshRoomsRequested;
    public event Action RoomFlowCancelled;
    public event Action ExitRequested;

    protected override void OnInitialize()
    {
        base.OnInitialize();
        Bind<Button>(typeof(eButtons)); Bind<TextMeshProUGUI>(typeof(eTexts));
        Bind<TMP_InputField>(typeof(eInputFields)); Bind<GameObject>(typeof(eObjects));
        Bind<RectTransform>(typeof(eRectTransforms));
        _createButton = GetButton((int)eButtons.CreateRoomButton);
        _joinButton = GetButton((int)eButtons.JoinRoomButton);
        _randomJoinButton = GetButton((int)eButtons.RandomJoinButton);
        _settingsButton = GetButton((int)eButtons.SettingsButton);
        _nicknameButton = GetButton((int)eButtons.NicknameButton);
        _exitButton = GetButton((int)eButtons.ExitButton);
        _connectButton = GetButton((int)eButtons.ConnectButton);
        _cancelButton = GetButton((int)eButtons.CancelButton);
        _nicknameLabel = Get<TextMeshProUGUI>((int)eTexts.NicknameLabel);
        _randomJoinLabel = Get<TextMeshProUGUI>((int)eTexts.RandomJoinLabel);
        _connectLabel = Get<TextMeshProUGUI>((int)eTexts.ConnectLabel);
        _nicknameGuide = Get<TextMeshProUGUI>((int)eTexts.NicknameGuideLabel);
        _status = Get<TextMeshProUGUI>((int)eTexts.StatusLabel);
        _welcomeLabel = Get<TextMeshProUGUI>((int)eTexts.WelcomeLabel);
        _nickname = Get<TMP_InputField>((int)eInputFields.NicknameInput);
        _menuPanel = GetObject((int)eObjects.MenuPanel);
        _welcomeBox = GetObject((int)eObjects.WelcomeBox);
        _nicknamePanel = GetObject((int)eObjects.NicknamePanel);
        _welcomeBoxRect = Get<RectTransform>((int)eRectTransforms.WelcomeBox);
        if (_roomFlow == null) throw new InvalidOperationException("StartScene의 UI_StartBG에 UI_StartRoomFlow 프리팹을 연결해 주세요.");
        ValidateFixedBindings();

        Get<TextMeshProUGUI>((int)eTexts.CreateRoomLabel).text = "방 생성";
        Get<TextMeshProUGUI>((int)eTexts.JoinRoomLabel).text = "방 참가";
        _randomJoinLabel.text = "랜덤 참가";
        Get<TextMeshProUGUI>((int)eTexts.SettingsLabel).text = "설정";
        _nicknameLabel.text = "닉네임 생성";
        Get<TextMeshProUGUI>((int)eTexts.ExitLabel).text = "나가기";
        Get<TextMeshProUGUI>((int)eTexts.CancelLabel).text = "뒤로";
        _status.richText = false;
        Configure(_nickname, LobbyProtocolLimits.MaximumTextLength, TMP_InputField.ContentType.Standard);
        _roomFlow.CreateNickname.gameObject.SetActive(false);
        Configure(_roomFlow.RoomTitle, LobbyProtocolLimits.MaximumTextLength, TMP_InputField.ContentType.Standard);
        Configure(_roomFlow.MaximumPlayers, 1, TMP_InputField.ContentType.IntegerNumber);
        Configure(_roomFlow.GameMode, 3, TMP_InputField.ContentType.IntegerNumber);
        Configure(_roomFlow.CreatePassword, LobbyProtocolLimits.MaximumPasswordBytes, TMP_InputField.ContentType.Password);
        Configure(_roomFlow.JoinPassword, LobbyProtocolLimits.MaximumPasswordBytes, TMP_InputField.ContentType.Password);
        _roomFlow.MaximumPlayers.text = "6"; _roomFlow.GameMode.text = "0";

        _createButton.onClick.AddListener(ShowCreate); _joinButton.onClick.AddListener(SubmitJoinLobby);
        _randomJoinButton.onClick.AddListener(SubmitRandomJoin);
        _settingsButton.onClick.AddListener(OnSettings);
        _nicknameButton.onClick.AddListener(ShowNicknameEditor); _exitButton.onClick.AddListener(OnExit);
        _connectButton.onClick.AddListener(SubmitNickname); _cancelButton.onClick.AddListener(CancelNicknameEditor);
        _roomFlow.CreateSubmit.onClick.AddListener(SubmitCreate); _roomFlow.CreateBack.onClick.AddListener(CancelRoomFlow);
        _roomFlow.Refresh.onClick.AddListener(OnRefresh); _roomFlow.JoinSubmit.onClick.AddListener(SubmitSelected);
        _roomFlow.JoinBack.onClick.AddListener(CancelRoomFlow); _roomFlow.PrivateRoom.onValueChanged.AddListener(OnPrivateChanged);
        _roomFlow.CreatePassword.gameObject.SetActive(false);
        foreach (Button button in GetComponentsInChildren<Button>(true)) ConfigureHover(button);
        ApplyProfileNickname(string.Empty);
    }

    private bool HasProfile => NicknameValidator.TryValidate(_profileNickname, out _);

    private void ValidateFixedBindings()
    {
        if (_createButton == null || _joinButton == null || _randomJoinButton == null ||
            _settingsButton == null || _nicknameButton == null ||
            _exitButton == null || _connectButton == null || _cancelButton == null ||
            _nickname == null || _nicknameLabel == null || _randomJoinLabel == null ||
            _connectLabel == null ||
            _nicknameGuide == null || _status == null || _welcomeLabel == null ||
            _menuPanel == null || _welcomeBox == null || _nicknamePanel == null ||
            _welcomeBoxRect == null)
        {
            throw new InvalidOperationException(
                "StartScene의 고정 UI 자식 이름과 UI_StartBG 바인딩 enum을 확인해 주세요.");
        }
    }

    public void ApplyProfileNickname(string nickname)
    {
        _profileNickname = NicknameValidator.TryValidate(nickname ?? string.Empty, out _)
            ? nickname.Trim()
            : string.Empty;
        _nicknameLabel.text = HasProfile ? "닉네임 변경" : "닉네임 생성";
        string welcomeMessage = HasProfile ? $"{_profileNickname}님, 어서 오세요!" : string.Empty;
        _welcomeLabel.text = welcomeMessage;
        _welcomeBox.SetActive(HasProfile);
        if (HasProfile)
        {
            Vector2 preferred = _welcomeLabel.GetPreferredValues(welcomeMessage);
            _welcomeLabel.rectTransform.sizeDelta = preferred;
            _welcomeBoxRect.sizeDelta = new Vector2(preferred.x + 24f, preferred.y + 16f);
        }
        _createButton.interactable = HasProfile;
        _joinButton.interactable = HasProfile;
        _randomJoinButton.interactable = HasProfile;
        _settingsButton.interactable = HasProfile;
        ShowMain();
    }

    public void ShowProfileSaveError(string message)
    {
        _nicknamePanel.SetActive(true);
        _status.text = message ?? string.Empty;
    }

    public void SetConnecting(bool busy, string message) { SetInteractable(!busy); SetStatus(message); }
    public void ShowConnectionError(string message) { SetInteractable(true); SetStatus(message); }

    public void ShowRoomList(IReadOnlyList<RoomSummary> rooms)
    {
        _menuPanel.SetActive(false); _nicknamePanel.SetActive(false); _roomFlow.CreatePanel.SetActive(false); _roomFlow.RoomPanel.SetActive(true);
        SetInteractable(true);
        ClearRows(); _selectedRoom = null; _roomFlow.Selection.text = "참가할 방을 선택해 주세요.";
        _roomFlow.JoinPassword.gameObject.SetActive(false); _roomFlow.JoinPassword.text = string.Empty; _roomFlow.JoinSubmit.interactable = false;
        if (rooms == null || rooms.Count == 0) { _roomFlow.RoomStatus.text = "현재 생성된 방이 없습니다."; return; }
        _roomFlow.RoomStatus.text = $"방 {rooms.Count}개";
        foreach (RoomSummary room in rooms)
        {
            UI_StartRoomRow row = Instantiate(_roomFlow.RoomRowPrefab, _roomFlow.RoomContent, false);
            row.gameObject.SetActive(true); ConfigureHover(row.GetComponentInChildren<Button>(true));
            row.SetRoom(room); row.Selected += SelectRoom; _rows.Add(row);
        }
    }

    public void ShowRandomJoinProgress()
    {
        ShowMain();
        _randomJoinLabel.text = "랜덤 참가 중...";
        SetInteractable(false);
    }

    public void ShowMainMenu()
    {
        _randomJoinLabel.text = "랜덤 참가";
        SetInteractable(true);
        ShowMain();
    }

    private void ShowCreate()
    {
        if (!HasProfile) { ShowNicknameEditor(); return; }
        _menuPanel.SetActive(false); _nicknamePanel.SetActive(false); _roomFlow.RoomPanel.SetActive(false); _roomFlow.CreatePanel.SetActive(true); _roomFlow.CreateStatus.text = string.Empty; _roomFlow.RoomTitle.ActivateInputField();
    }

    private void ShowNicknameEditor()
    {
        _menuPanel.SetActive(false); _roomFlow.CreatePanel.SetActive(false); _roomFlow.RoomPanel.SetActive(false); _nicknamePanel.SetActive(true);
        _nickname.text = _profileNickname; _connectLabel.text = HasProfile ? "닉네임 변경" : "닉네임 생성";
        _nicknameGuide.text = HasProfile ? "변경할 닉네임을 입력해 주세요." : "사용할 닉네임을 입력해 주세요.";
        SetConnecting(false, string.Empty); _nickname.ActivateInputField();
    }

    private void ShowMain() { _menuPanel.SetActive(true); _nicknamePanel.SetActive(false); _roomFlow.CreatePanel.SetActive(false); _roomFlow.RoomPanel.SetActive(false); }
    private void CancelNicknameEditor() => ShowMain();
    private void CancelRoomFlow() { ShowMain(); RoomFlowCancelled?.Invoke(); }

    private void SubmitNickname()
    {
        string value = _nickname.text.Trim();
        if (!NicknameValidator.TryValidate(value, out string error)) { ShowConnectionError(error); return; }
        NicknameSubmitted?.Invoke(value);
    }

    private void SubmitJoinLobby()
    {
        if (!HasProfile) { ShowNicknameEditor(); return; }
        JoinLobbyRequested?.Invoke();
    }

    private void SubmitRandomJoin()
    {
        if (!HasProfile) { ShowNicknameEditor(); return; }
        RandomJoinRequested?.Invoke();
    }

    private void SubmitCreate()
    {
        if (!HasProfile) { _roomFlow.CreateStatus.text = "닉네임을 먼저 생성해 주세요."; return; }
        string title = _roomFlow.RoomTitle.text.Trim(), password = _roomFlow.CreatePassword.text;
        if (string.IsNullOrWhiteSpace(title)) { _roomFlow.CreateStatus.text = "방 제목을 입력해 주세요."; return; }
        if (Encoding.UTF8.GetByteCount(title) > LobbyProtocolLimits.MaximumRoomTitleBytes) { _roomFlow.CreateStatus.text = "방 제목은 UTF-8 60바이트 이하여야 합니다."; return; }
        if (!byte.TryParse(_roomFlow.MaximumPlayers.text, out byte max) || max < 1 || max > 6) { _roomFlow.CreateStatus.text = "최대 인원은 1~6명이어야 합니다."; return; }
        if (!byte.TryParse(_roomFlow.GameMode.text, out byte mode)) { _roomFlow.CreateStatus.text = "게임 모드 ID는 0~255 숫자여야 합니다."; return; }
        if (_roomFlow.PrivateRoom.isOn && string.IsNullOrEmpty(password)) { _roomFlow.CreateStatus.text = "비공개 방은 비밀번호가 필요합니다."; return; }
        if (Encoding.UTF8.GetByteCount(password) > LobbyProtocolLimits.MaximumPasswordBytes) { _roomFlow.CreateStatus.text = "비밀번호는 UTF-8 20바이트 이하여야 합니다."; return; }
        CreateRoomRequested?.Invoke(new StartCreateRoomRequest(title, max, mode, _roomFlow.PrivateRoom.isOn, _roomFlow.PrivateRoom.isOn ? password : string.Empty));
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
        _nicknameButton.interactable = value;
        _randomJoinButton.interactable = value && HasProfile;
        _settingsButton.interactable = value && HasProfile;
        _createButton.interactable = value && HasProfile;
        _joinButton.interactable = value && HasProfile;
        _exitButton.interactable = value;
        _connectButton.interactable = value; _cancelButton.interactable = value; _roomFlow.CreateSubmit.interactable = value;
        _roomFlow.CreateBack.interactable = value; _roomFlow.Refresh.interactable = value; _roomFlow.JoinBack.interactable = value;
        _roomFlow.JoinSubmit.interactable = value && _selectedRoom != null;
    }
    private void SetStatus(string value) { value ??= string.Empty; if (_roomFlow.CreatePanel.activeSelf) _roomFlow.CreateStatus.text = value; else if (_roomFlow.RoomPanel.activeSelf) _roomFlow.RoomStatus.text = value; else _status.text = value; }
    private static void ConfigureHover(Button button)
    {
        if (button == null) return;
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.2f, 1.2f, 1.2f, 1f);
        colors.selectedColor = new Color(1.1f, 1.1f, 1.1f, 1f);
        colors.pressedColor = new Color(0.75f, 0.85f, 1f, 1f);
        colors.fadeDuration = 0.08f;
        button.colors = colors;
    }
    private void OnPrivateChanged(bool value) { _roomFlow.CreatePassword.gameObject.SetActive(value); if (!value) _roomFlow.CreatePassword.text = string.Empty; }
    private void OnRefresh() => RefreshRoomsRequested?.Invoke();
    private void OnSettings() => SettingsRequested?.Invoke();
    private void OnExit() => ExitRequested?.Invoke();

    private void OnDestroy()
    {
        if (_createButton != null) _createButton.onClick.RemoveListener(ShowCreate);
        if (_joinButton != null) _joinButton.onClick.RemoveListener(SubmitJoinLobby);
        if (_randomJoinButton != null) _randomJoinButton.onClick.RemoveListener(SubmitRandomJoin);
        if (_settingsButton != null) _settingsButton.onClick.RemoveListener(OnSettings);
        if (_nicknameButton != null) _nicknameButton.onClick.RemoveListener(ShowNicknameEditor);
        if (_exitButton != null) _exitButton.onClick.RemoveListener(OnExit);
        if (_connectButton != null) _connectButton.onClick.RemoveListener(SubmitNickname);
        if (_cancelButton != null) _cancelButton.onClick.RemoveListener(CancelNicknameEditor);
        if (_roomFlow == null) return;
        if (_roomFlow.CreateSubmit != null) _roomFlow.CreateSubmit.onClick.RemoveListener(SubmitCreate);
        if (_roomFlow.CreateBack != null) _roomFlow.CreateBack.onClick.RemoveListener(CancelRoomFlow);
        if (_roomFlow.Refresh != null) _roomFlow.Refresh.onClick.RemoveListener(OnRefresh);
        if (_roomFlow.JoinSubmit != null) _roomFlow.JoinSubmit.onClick.RemoveListener(SubmitSelected);
        if (_roomFlow.JoinBack != null) _roomFlow.JoinBack.onClick.RemoveListener(CancelRoomFlow);
        if (_roomFlow.PrivateRoom != null) _roomFlow.PrivateRoom.onValueChanged.RemoveListener(OnPrivateChanged);
    }

    private static void Configure(TMP_InputField input, int limit, TMP_InputField.ContentType type) { input.characterLimit = limit; input.lineType = TMP_InputField.LineType.SingleLine; input.contentType = type; input.ForceLabelUpdate(); }
    private void ClearRows() { foreach (UI_StartRoomRow row in _rows) if (row != null) { row.Selected -= SelectRoom; Destroy(row.gameObject); } _rows.Clear(); }
}
