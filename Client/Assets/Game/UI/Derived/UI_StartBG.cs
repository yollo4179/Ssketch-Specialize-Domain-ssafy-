using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class UI_StartBG : UIWindow
{

    /*For Access Enum for children*/
    private enum eButtons
    {
        StartButton,
        SettingsButton,
        ExitButton,
        ConnectButton,
        CancelButton
    }

    private enum eTexts
    {
        StartLabel,
        SettingsLabel,
        ExitLabel,
        ConnectLabel,
        CancelLabel,
        NicknameGuideLabel,
        StatusLabel
    }

    private enum eInputFields { NicknameInput }
    private enum eObjects { MenuPanel, MainMenuButtons, NicknamePanel }
    /*For Access Enum for children*/



    /*For eButtons*/
    private Button _startButton;
    private Button _settingsButton;
    private Button _exitButton;
    private Button _connectButton;
    private Button _cancelButton;
    /*For eButtons*/


    /*For Labels*/
    private TextMeshProUGUI _startLabel;
    private TextMeshProUGUI _settingsLabel;
    private TextMeshProUGUI _exitLabel;
    private TextMeshProUGUI _connectLabel;
    private TextMeshProUGUI _cancelLabel;
    private TextMeshProUGUI _nicknameGuideLabel;
    private TextMeshProUGUI _statusLabel;
    private TMP_InputField _nicknameInput;
    private GameObject _mainMenuButtons;
    private GameObject _nicknamePanel;
    /*For Labels*/

    /*For Events*/
    public event Action StartRequested;
    public event Action SettingsRequested;
    public event Action ExitRequested;
    public event Action<string> ConnectRequested;
    /*For Events*/
    
    protected override void OnInitialize()
    {
        base.OnInitialize();

        Bind<Button>(typeof(eButtons));
        Bind<TextMeshProUGUI>(typeof(eTexts));
        Bind<TMP_InputField>(typeof(eInputFields));
        Bind<GameObject>(typeof(eObjects));

        _startButton = GetButton((int)eButtons.StartButton);
        _settingsButton = GetButton((int)eButtons.SettingsButton);
        _exitButton = GetButton((int)eButtons.ExitButton);
        _connectButton = GetButton((int)eButtons.ConnectButton);
        _cancelButton = GetButton((int)eButtons.CancelButton);
        _startLabel = Get<TextMeshProUGUI>((int)eTexts.StartLabel);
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

        UIFonts.TryApplyDefault(_startLabel);
        UIFonts.TryApplyDefault(_settingsLabel);
        UIFonts.TryApplyDefault(_exitLabel);
        UIFonts.TryApplyDefault(_connectLabel);
        UIFonts.TryApplyDefault(_cancelLabel);
        UIFonts.TryApplyDefault(_nicknameGuideLabel);
        UIFonts.TryApplyDefault(_statusLabel);

        _startLabel.text = "시작하기";
        _settingsLabel.text = "설정";
        _exitLabel.text = "나가기";
        _connectLabel.text = "접속하기";
        _cancelLabel.text = "뒤로";
        _nicknameGuideLabel.text = "닉네임을 입력해 주세요 (최대 20자)";
        _nicknameInput.characterLimit = LobbyProtocolLimits.MaximumTextLength;
        _nicknameInput.lineType = TMP_InputField.LineType.SingleLine;

        _startButton.onClick.AddListener(OnStartClicked);
        _settingsButton.onClick.AddListener(OnSettingsClicked);
        _exitButton.onClick.AddListener(OnExitClicked);
        _connectButton.onClick.AddListener(OnConnectClicked);
        _cancelButton.onClick.AddListener(OnCancelClicked);
        _nicknameInput.onSubmit.AddListener(OnNicknameSubmitted);

        ShowMainMenu();

    }

    private void OnDestroy()
    {
        if (_startButton != null)
        {
            _startButton.onClick.RemoveListener(OnStartClicked);
        }

        if (_settingsButton != null)
        {
            _settingsButton.onClick.RemoveListener(OnSettingsClicked);
        }

        if (_exitButton != null)
        {
            _exitButton.onClick.RemoveListener(OnExitClicked);
        }

        if (_connectButton != null) _connectButton.onClick.RemoveListener(OnConnectClicked);
        if (_cancelButton != null) _cancelButton.onClick.RemoveListener(OnCancelClicked);
        if (_nicknameInput != null) _nicknameInput.onSubmit.RemoveListener(OnNicknameSubmitted);

    }

    private void ValidateConfiguration()
    {
        if (_startButton == null)
        {
            throw new InvalidOperationException("시작 버튼 바인딩에 실패했습니다.");
        }

        if (_settingsButton == null)
        {
            throw new InvalidOperationException("설정 버튼 바인딩에 실패했습니다.");
        }

        if (_exitButton == null)
        {
            throw new InvalidOperationException("나가기 버튼 바인딩에 실패했습니다.");
        }

        if (_startLabel == null)
        {
            throw new InvalidOperationException("시작 버튼 텍스트 바인딩에 실패했습니다.");
        }

        if (_settingsLabel == null)
        {
            throw new InvalidOperationException("설정 버튼 텍스트 바인딩에 실패했습니다.");
        }

        if (_exitLabel == null)
        {
            throw new InvalidOperationException("나가기 버튼 텍스트 바인딩에 실패했습니다.");
        }

        if (_connectButton == null || _cancelButton == null || _nicknameInput == null ||
            _mainMenuButtons == null || _nicknamePanel == null || _statusLabel == null)
        {
            throw new InvalidOperationException("닉네임 접속 UI 바인딩에 실패했습니다.");
        }

    }

    private void OnStartClicked()
    {
        StartRequested?.Invoke();
        ShowNicknameInput();
    }

    private void OnSettingsClicked()
    {
        SettingsRequested?.Invoke();
    }

    private void OnExitClicked()
    {
        ExitRequested?.Invoke();
    }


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
        _mainMenuButtons.SetActive(true);
        _nicknamePanel.SetActive(false);
    }

    private void ShowNicknameInput()
    {
        _mainMenuButtons.SetActive(false);
        _nicknamePanel.SetActive(true);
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

        ConnectRequested?.Invoke(nickname);
    }

    private void OnCancelClicked() => ShowMainMenu();

}
