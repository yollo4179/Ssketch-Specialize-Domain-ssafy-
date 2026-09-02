using System;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class StartCreateRoomRequest
{
    public StartCreateRoomRequest(string title, byte maximumPlayers,
        byte gameModeId, bool isPrivate, string password)
    {
        Title = title;
        MaximumPlayers = maximumPlayers;
        GameModeId = gameModeId;
        IsPrivate = isPrivate;
        Password = password;
    }

    public string Title { get; }
    public byte MaximumPlayers { get; }
    public byte GameModeId { get; }
    public bool IsPrivate { get; }
    public string Password { get; }
}

public sealed class UI_CreateRoom : UIWindow
{
    private enum Buttons
    {
        CreateSubmitButton,
        CreateBackButton
    }

    private enum Texts
    {
        CreateTitleLabel,
        PrivateRoomLabel,
        CreateStatusLabel,
        CreateSubmitLabel,
        CreateBackLabel
    }

    private enum InputFields
    {
        CreateNicknameInput,
        RoomTitleInput,
        MaximumPlayersInput,
        GameModeInput,
        CreatePasswordInput
    }

    private enum Toggles
    {
        PrivateRoomToggle
    }

    private Button _submitButton;
    private Button _backButton;
    private TMP_InputField _createNicknameInput;
    private TMP_InputField _roomTitleInput;
    private TMP_InputField _maximumPlayersInput;
    private TMP_InputField _gameModeInput;
    private TMP_InputField _passwordInput;
    private Toggle _privateRoomToggle;
    private TextMeshProUGUI _statusLabel;

    public event Action<StartCreateRoomRequest> CreateRequested;
    public event Action BackRequested;

    protected override void OnInitialize()
    {
        base.OnInitialize();

        Bind<Button>(typeof(Buttons));
        Bind<TextMeshProUGUI>(typeof(Texts));
        Bind<TMP_InputField>(typeof(InputFields));
        Bind<Toggle>(typeof(Toggles));

        _submitButton = GetButton((int)Buttons.CreateSubmitButton);
        _backButton = GetButton((int)Buttons.CreateBackButton);
        _createNicknameInput =
            Get<TMP_InputField>((int)InputFields.CreateNicknameInput);
        _roomTitleInput = Get<TMP_InputField>((int)InputFields.RoomTitleInput);
        _maximumPlayersInput =
            Get<TMP_InputField>((int)InputFields.MaximumPlayersInput);
        _gameModeInput = Get<TMP_InputField>((int)InputFields.GameModeInput);
        _passwordInput = Get<TMP_InputField>((int)InputFields.CreatePasswordInput);
        _privateRoomToggle = Get<Toggle>((int)Toggles.PrivateRoomToggle);
        _statusLabel = Get<TextMeshProUGUI>((int)Texts.CreateStatusLabel);

        ValidateConfiguration();
        ApplyPresentation();
        RegisterListeners();
    }

    protected override void OnOpened()
    {
        base.OnOpened();
        _roomTitleInput.ActivateInputField();
    }

    public void Prepare()
    {
        _roomTitleInput.text = string.Empty;
        _privateRoomToggle.isOn = false;
        _passwordInput.text = string.Empty;
        _passwordInput.gameObject.SetActive(false);
        _statusLabel.text = string.Empty;
        SetInteractable(true);
    }

    public void SetBusy(string message)
    {
        _statusLabel.text = message ?? string.Empty;
        SetInteractable(false);
    }

    public void ShowError(string message)
    {
        _statusLabel.text = message ?? string.Empty;
        SetInteractable(true);
    }

    private void ValidateConfiguration()
    {
        if (_submitButton == null || _backButton == null ||
            _createNicknameInput == null || _roomTitleInput == null ||
            _maximumPlayersInput == null || _gameModeInput == null ||
            _passwordInput == null || _privateRoomToggle == null ||
            _statusLabel == null)
        {
            throw new InvalidOperationException(
                "방 생성 UI의 고정 자식 이름과 enum 바인딩을 확인해 주세요.");
        }
    }

    private void ApplyPresentation()
    {
        TextMeshProUGUI title = Get<TextMeshProUGUI>((int)Texts.CreateTitleLabel);
        TextMeshProUGUI privateRoom =
            Get<TextMeshProUGUI>((int)Texts.PrivateRoomLabel);
        TextMeshProUGUI submit =
            Get<TextMeshProUGUI>((int)Texts.CreateSubmitLabel);
        TextMeshProUGUI back = Get<TextMeshProUGUI>((int)Texts.CreateBackLabel);

        title.text = "방 생성";
        privateRoom.text = "비공개 방";
        submit.text = "생성";
        back.text = "뒤로";
        UIFonts.TryApplyDefault(title);
        UIFonts.TryApplyDefault(privateRoom);
        UIFonts.TryApplyDefault(_statusLabel);
        UIFonts.TryApplyDefault(submit);
        UIFonts.TryApplyDefault(back);

        Configure(_createNicknameInput, LobbyProtocolLimits.MaximumTextLength,
            TMP_InputField.ContentType.Standard);
        _createNicknameInput.gameObject.SetActive(false);
        Configure(_roomTitleInput, LobbyProtocolLimits.MaximumTextLength,
            TMP_InputField.ContentType.Standard);
        Configure(_maximumPlayersInput, 1, TMP_InputField.ContentType.IntegerNumber);
        Configure(_gameModeInput, 3, TMP_InputField.ContentType.IntegerNumber);
        Configure(_passwordInput, LobbyProtocolLimits.MaximumPasswordBytes,
            TMP_InputField.ContentType.Password);
        _maximumPlayersInput.text = "6";
        _gameModeInput.text = "0";
        _passwordInput.gameObject.SetActive(false);
        _statusLabel.richText = false;
        ConfigureHover(_submitButton);
        ConfigureHover(_backButton);
    }

    private void RegisterListeners()
    {
        _submitButton.onClick.AddListener(OnSubmitClicked);
        _backButton.onClick.AddListener(OnBackClicked);
        _privateRoomToggle.onValueChanged.AddListener(OnPrivateRoomChanged);
    }

    private void OnSubmitClicked()
    {
        string title = _roomTitleInput.text.Trim();
        string password = _passwordInput.text ?? string.Empty;

        if (string.IsNullOrWhiteSpace(title))
        {
            ShowError("방 제목을 입력해 주세요.");
            return;
        }

        if (Encoding.UTF8.GetByteCount(title) >
            LobbyProtocolLimits.MaximumRoomTitleBytes)
        {
            ShowError("방 제목은 UTF-8 60바이트 이하여야 합니다.");
            return;
        }

        if (!byte.TryParse(_maximumPlayersInput.text, out byte maximumPlayers) ||
            maximumPlayers < 1 || maximumPlayers > 6)
        {
            ShowError("최대 인원은 1~6명이어야 합니다.");
            return;
        }

        if (!byte.TryParse(_gameModeInput.text, out byte gameMode))
        {
            ShowError("게임 모드 ID는 0~255 숫자여야 합니다.");
            return;
        }

        if (_privateRoomToggle.isOn && string.IsNullOrEmpty(password))
        {
            ShowError("비공개 방은 비밀번호가 필요합니다.");
            return;
        }

        if (Encoding.UTF8.GetByteCount(password) >
            LobbyProtocolLimits.MaximumPasswordBytes)
        {
            ShowError("비밀번호는 UTF-8 20바이트 이하여야 합니다.");
            return;
        }

        CreateRequested?.Invoke(new StartCreateRoomRequest(
            title,
            maximumPlayers,
            gameMode,
            _privateRoomToggle.isOn,
            _privateRoomToggle.isOn ? password : string.Empty));
    }

    private void OnPrivateRoomChanged(bool value)
    {
        _passwordInput.gameObject.SetActive(value);
        if (!value)
            _passwordInput.text = string.Empty;
    }

    private void OnBackClicked() => BackRequested?.Invoke();

    private void SetInteractable(bool value)
    {
        _submitButton.interactable = value;
        _backButton.interactable = value;
        _roomTitleInput.interactable = value;
        _maximumPlayersInput.interactable = value;
        _gameModeInput.interactable = value;
        _privateRoomToggle.interactable = value;
        _passwordInput.interactable = value;
    }

    private static void Configure(
        TMP_InputField input,
        int limit,
        TMP_InputField.ContentType contentType)
    {
        input.characterLimit = limit;
        input.lineType = TMP_InputField.LineType.SingleLine;
        input.contentType = contentType;
        input.ForceLabelUpdate();
    }

    private static void ConfigureHover(Button button)
    {
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.2f, 1.2f, 1.2f, 1f);
        colors.selectedColor = new Color(1.1f, 1.1f, 1.1f, 1f);
        colors.pressedColor = new Color(0.75f, 0.85f, 1f, 1f);
        colors.fadeDuration = 0.08f;
        button.colors = colors;
    }

    private void OnDestroy()
    {
        if (_submitButton != null)
            _submitButton.onClick.RemoveListener(OnSubmitClicked);
        if (_backButton != null)
            _backButton.onClick.RemoveListener(OnBackClicked);
        if (_privateRoomToggle != null)
            _privateRoomToggle.onValueChanged.RemoveListener(OnPrivateRoomChanged);
    }
}
