using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class UI_StartBG : UIWindow
{
    private enum eButtons { CreateRoomButton, JoinRoomButton, RandomJoinButton, SettingsButton, MakersButton, NicknameButton, ExitButton, ConnectButton, CancelButton }
    private enum eTexts { CreateRoomLabel, JoinRoomLabel, RandomJoinLabel, SettingsLabel, NicknameLabel, ExitLabel, ConnectLabel, CancelLabel, NicknameGuideLabel, StatusLabel, WelcomeLabel }
    private enum eInputFields { NicknameInput }
    private enum eObjects { MenuPanel, WelcomeBox, NicknamePanel }
    private enum eRectTransforms { WelcomeBox }

    [SerializeField] private UI_StartRoomFlow _roomFlow;
    private Button _createButton, _joinButton, _randomJoinButton, _settingsButton, _makersButton, _nicknameButton, _exitButton, _connectButton, _cancelButton;
    private TMP_InputField _nickname;
    private TextMeshProUGUI _nicknameLabel, _randomJoinLabel, _connectLabel, _nicknameGuide, _status, _welcomeLabel;
    private GameObject _welcomeBox;
    private RectTransform _welcomeBoxRect;
    private GameObject _menuPanel, _nicknamePanel;
    private string _profileNickname = string.Empty;

    public event Action CreateRoomScreenRequested;
    public event Action JoinLobbyRequested;
    public event Action RandomJoinRequested;
    public event Action SettingsRequested;
    public event Action MakersRequested;
    public event Action<string> NicknameSubmitted;
    public event Action ExitRequested;

    public UI_CreateRoom CreateRoomView =>
        _roomFlow != null ? _roomFlow.CreateRoomView : null;
    public UI_RoomJoin RoomJoinView => _roomFlow != null ? _roomFlow.RoomJoinView : null;
    public UI_RoomPasswordModal RoomPasswordModal =>
        _roomFlow != null ? _roomFlow.RoomPasswordModal : null;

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
        _makersButton = GetButton((int)eButtons.MakersButton);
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

        _createButton.onClick.AddListener(OnCreateRoomScreen); _joinButton.onClick.AddListener(SubmitJoinLobby);
        _randomJoinButton.onClick.AddListener(SubmitRandomJoin);
        _settingsButton.onClick.AddListener(OnSettings);
        _makersButton.onClick.AddListener(OnMakers);
        _nicknameButton.onClick.AddListener(ShowNicknameEditor); _exitButton.onClick.AddListener(OnExit);
        _connectButton.onClick.AddListener(SubmitNickname); _cancelButton.onClick.AddListener(CancelNicknameEditor);
        foreach (Button button in GetComponentsInChildren<Button>(true)) ConfigureHover(button);
        ApplyProfileNickname(string.Empty);
    }

    private bool HasProfile => NicknameValidator.TryValidate(_profileNickname, out _);

    private void ValidateFixedBindings()
    {
        if (_createButton == null || _joinButton == null || _randomJoinButton == null ||
            _settingsButton == null || _nicknameButton == null ||
            _makersButton == null || _exitButton == null || _connectButton == null || _cancelButton == null ||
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
            _welcomeLabel.rectTransform.sizeDelta = new Vector2(
                Mathf.Clamp(preferred.x, 230f, 390f), 62f);
            _welcomeBoxRect.sizeDelta = new Vector2(
                Mathf.Clamp(preferred.x + 80f, 350f, 510f), 112f);
        }
        _createButton.interactable = HasProfile;
        _joinButton.interactable = HasProfile;
        _randomJoinButton.interactable = HasProfile;
        _settingsButton.interactable = HasProfile;
        ShowMain();
    }

    public void ShowProfileSaveError(string message)
    {
        _menuPanel.SetActive(false);
        _welcomeBox.SetActive(false);
        _nicknamePanel.SetActive(true);
        _status.text = message ?? string.Empty;
    }

    public void SetConnecting(bool busy, string message) { SetInteractable(!busy); SetStatus(message); }
    public void ShowConnectionError(string message) { SetInteractable(true); SetStatus(message); }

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

    private void ShowNicknameEditor()
    {
        _menuPanel.SetActive(false);
        _welcomeBox.SetActive(false);
        _nicknamePanel.SetActive(true);
        _nickname.text = _profileNickname; _connectLabel.text = HasProfile ? "닉네임 변경" : "닉네임 생성";
        _nicknameGuide.text = HasProfile ? "변경할 닉네임을 입력해 주세요." : "사용할 닉네임을 입력해 주세요.";
        SetConnecting(false, string.Empty); _nickname.ActivateInputField();
    }

    private void ShowMain()
    {
        _menuPanel.SetActive(true);
        _nicknamePanel.SetActive(false);
        _welcomeBox.SetActive(HasProfile);
    }
    private void CancelNicknameEditor() => ShowMain();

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

    private void OnCreateRoomScreen()
    {
        if (!HasProfile) { ShowNicknameEditor(); return; }
        CreateRoomScreenRequested?.Invoke();
    }

    private void SubmitRandomJoin()
    {
        if (!HasProfile) { ShowNicknameEditor(); return; }
        RandomJoinRequested?.Invoke();
    }

    private void SetInteractable(bool value)
    {
        _nicknameButton.interactable = value;
        _randomJoinButton.interactable = value && HasProfile;
        _settingsButton.interactable = value && HasProfile;
        _makersButton.interactable = value;
        _createButton.interactable = value && HasProfile;
        _joinButton.interactable = value && HasProfile;
        _exitButton.interactable = value;
        _connectButton.interactable = value;
        _cancelButton.interactable = value;
    }
    private void SetStatus(string value) => _status.text = value ?? string.Empty;
    private static void ConfigureHover(Button button)
    {
        if (button == null) return;
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.08f, 1.06f, 1.02f, 1f);
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = new Color(0.82f, 0.76f, 0.68f, 1f);
        colors.fadeDuration = 0.08f;
        button.colors = colors;
    }
    private void OnSettings() => SettingsRequested?.Invoke();
    private void OnMakers() => MakersRequested?.Invoke();
    private void OnExit() => ExitRequested?.Invoke();

    private void OnDestroy()
    {
        if (_createButton != null) _createButton.onClick.RemoveListener(OnCreateRoomScreen);
        if (_joinButton != null) _joinButton.onClick.RemoveListener(SubmitJoinLobby);
        if (_randomJoinButton != null) _randomJoinButton.onClick.RemoveListener(SubmitRandomJoin);
        if (_settingsButton != null) _settingsButton.onClick.RemoveListener(OnSettings);
        if (_makersButton != null) _makersButton.onClick.RemoveListener(OnMakers);
        if (_nicknameButton != null) _nicknameButton.onClick.RemoveListener(ShowNicknameEditor);
        if (_exitButton != null) _exitButton.onClick.RemoveListener(OnExit);
        if (_connectButton != null) _connectButton.onClick.RemoveListener(SubmitNickname);
        if (_cancelButton != null) _cancelButton.onClick.RemoveListener(CancelNicknameEditor);
    }

    private static void Configure(TMP_InputField input, int limit, TMP_InputField.ContentType type) { input.characterLimit = limit; input.lineType = TMP_InputField.LineType.SingleLine; input.contentType = type; input.ForceLabelUpdate(); }
}
