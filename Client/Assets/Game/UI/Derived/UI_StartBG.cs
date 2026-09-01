using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class UI_StartBG : UIWindow
{
    private enum RoomAction { None, Create, Join }
    private enum eButtons { CreateRoomButton, JoinRoomButton, SettingsButton, ExitButton, ConnectButton, CancelButton }
    private enum eTexts { CreateRoomLabel, JoinRoomLabel, SettingsLabel, ExitLabel, ConnectLabel, CancelLabel, NicknameGuideLabel, StatusLabel }
    private enum eInputFields { NicknameInput }
    private enum eObjects { MenuPanel, MainMenuButtons, NicknamePanel }

    private Button _createRoomButton, _joinRoomButton, _settingsButton, _exitButton, _connectButton, _cancelButton;
    private TextMeshProUGUI _createRoomLabel, _joinRoomLabel, _settingsLabel, _exitLabel;
    private TextMeshProUGUI _connectLabel, _cancelLabel, _nicknameGuideLabel, _statusLabel;
    private TMP_InputField _nicknameInput;
    private GameObject _mainMenuButtons, _nicknamePanel;
    private RoomAction _roomAction;

    public event Action<string> CreateRoomRequested;
    public event Action<string> JoinRoomRequested;
    public event Action SettingsRequested;
    public event Action ExitRequested;

    protected override void OnInitialize()
    {
        base.OnInitialize();
        Bind<Button>(typeof(eButtons));
        Bind<TextMeshProUGUI>(typeof(eTexts));
        Bind<TMP_InputField>(typeof(eInputFields));
        Bind<GameObject>(typeof(eObjects));

        _createRoomButton = GetButton((int)eButtons.CreateRoomButton);
        _joinRoomButton = GetButton((int)eButtons.JoinRoomButton);
        _settingsButton = GetButton((int)eButtons.SettingsButton);
        _exitButton = GetButton((int)eButtons.ExitButton);
        _connectButton = GetButton((int)eButtons.ConnectButton);
        _cancelButton = GetButton((int)eButtons.CancelButton);
        _createRoomLabel = Get<TextMeshProUGUI>((int)eTexts.CreateRoomLabel);
        _joinRoomLabel = Get<TextMeshProUGUI>((int)eTexts.JoinRoomLabel);
        _settingsLabel = Get<TextMeshProUGUI>((int)eTexts.SettingsLabel);
        _exitLabel = Get<TextMeshProUGUI>((int)eTexts.ExitLabel);
        _connectLabel = Get<TextMeshProUGUI>((int)eTexts.ConnectLabel);
        _cancelLabel = Get<TextMeshProUGUI>((int)eTexts.CancelLabel);
        _nicknameGuideLabel = Get<TextMeshProUGUI>((int)eTexts.NicknameGuideLabel);
        _statusLabel = Get<TextMeshProUGUI>((int)eTexts.StatusLabel);
        _nicknameInput = Get<TMP_InputField>((int)eInputFields.NicknameInput);
        _mainMenuButtons = GetObject((int)eObjects.MainMenuButtons);
        _nicknamePanel = GetObject((int)eObjects.NicknamePanel);

        ValidateConfiguration();
        ApplyFonts();
        _createRoomLabel.text = "방 생성";
        _joinRoomLabel.text = "방 참가";
        _settingsLabel.text = "설정";
        _exitLabel.text = "나가기";
        _cancelLabel.text = "뒤로";
        _nicknameGuideLabel.text = "닉네임을 입력해 주세요. (최대 20자)";
        _nicknameInput.characterLimit = LobbyProtocolLimits.MaximumTextLength;
        _nicknameInput.lineType = TMP_InputField.LineType.SingleLine;

        _createRoomButton.onClick.AddListener(OnCreateRoomClicked);
        _joinRoomButton.onClick.AddListener(OnJoinRoomClicked);
        _settingsButton.onClick.AddListener(OnSettingsClicked);
        _exitButton.onClick.AddListener(OnExitClicked);
        _connectButton.onClick.AddListener(OnConnectClicked);
        _cancelButton.onClick.AddListener(OnCancelClicked);
        _nicknameInput.onSubmit.AddListener(OnNicknameSubmitted);
        ShowMainMenu();
    }

    private void ApplyFonts()
    {
        UIFonts.TryApplyDefault(_createRoomLabel); UIFonts.TryApplyDefault(_joinRoomLabel);
        UIFonts.TryApplyDefault(_settingsLabel); UIFonts.TryApplyDefault(_exitLabel);
        UIFonts.TryApplyDefault(_connectLabel); UIFonts.TryApplyDefault(_cancelLabel);
        UIFonts.TryApplyDefault(_nicknameGuideLabel); UIFonts.TryApplyDefault(_statusLabel);
    }

    private void ValidateConfiguration()
    {
        if (_createRoomButton == null || _joinRoomButton == null || _settingsButton == null ||
            _exitButton == null || _connectButton == null || _cancelButton == null ||
            _nicknameInput == null || _mainMenuButtons == null || _nicknamePanel == null || _statusLabel == null)
            throw new InvalidOperationException("시작 화면 UI 바인딩에 실패했습니다.");
    }

    private void OnCreateRoomClicked() => ShowNicknameInput(RoomAction.Create);
    private void OnJoinRoomClicked() => ShowNicknameInput(RoomAction.Join);
    private void OnSettingsClicked() => SettingsRequested?.Invoke();
    private void OnExitClicked() => ExitRequested?.Invoke();

    public void SetConnecting(bool isConnecting, string status)
    {
        _nicknameInput.interactable = !isConnecting;
        _connectButton.interactable = !isConnecting;
        _cancelButton.interactable = !isConnecting;
        _statusLabel.text = status ?? string.Empty;
    }

    public void ShowConnectionError(string message)
    {
        SetConnecting(false, message);
        _nicknameInput.ActivateInputField();
    }

    private void ShowMainMenu()
    {
        _roomAction = RoomAction.None;
        _mainMenuButtons.SetActive(true);
        _nicknamePanel.SetActive(false);
    }

    private void ShowNicknameInput(RoomAction action)
    {
        _roomAction = action;
        _mainMenuButtons.SetActive(false);
        _nicknamePanel.SetActive(true);
        _connectLabel.text = action == RoomAction.Create ? "방 생성" : "방 참가";
        SetConnecting(false, string.Empty);
        _nicknameInput.Select();
        _nicknameInput.ActivateInputField();
    }

    private void OnConnectClicked() => SubmitNickname();
    private void OnNicknameSubmitted(string _) => SubmitNickname();

    private void SubmitNickname()
    {
        string nickname = _nicknameInput.text.Trim();
        if (!NicknameValidator.TryValidate(nickname, out string error))
        {
            ShowConnectionError(error);
            return;
        }

        if (_roomAction == RoomAction.Create) CreateRoomRequested?.Invoke(nickname);
        else if (_roomAction == RoomAction.Join) JoinRoomRequested?.Invoke(nickname);
    }

    private void OnCancelClicked() => ShowMainMenu();

    private void OnDestroy()
    {
        if (_createRoomButton != null) _createRoomButton.onClick.RemoveListener(OnCreateRoomClicked);
        if (_joinRoomButton != null) _joinRoomButton.onClick.RemoveListener(OnJoinRoomClicked);
        if (_settingsButton != null) _settingsButton.onClick.RemoveListener(OnSettingsClicked);
        if (_exitButton != null) _exitButton.onClick.RemoveListener(OnExitClicked);
        if (_connectButton != null) _connectButton.onClick.RemoveListener(OnConnectClicked);
        if (_cancelButton != null) _cancelButton.onClick.RemoveListener(OnCancelClicked);
        if (_nicknameInput != null) _nicknameInput.onSubmit.RemoveListener(OnNicknameSubmitted);
    }
}
