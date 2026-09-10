using System;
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

    /// <summary>
    /// 이 게임에서는 <b>라운드 수</b>(3 또는 5)를 싣습니다. 와이어에 라운드 필드가 따로
    /// 없어 기존 <c>gameModeIdentifier</c>를 그렇게 쓰기로 했습니다 —
    /// `Client/Docs/UI/ROOM_BROWSER_UI.md` §3을 봅니다.
    /// </summary>
    public byte GameModeId { get; }
    public bool IsPrivate { get; }
    public string Password { get; }
}

public sealed class UI_CreateRoom : UIWindow
{
    /// <summary>4인 세션 고정입니다 (`GAMEPLAY_SPEC.md`). 서버는 1~6을 받습니다.</summary>
    private const byte FixedMaximumPlayers = 4;

    private static readonly string[] RoundLabels = { "3라운드", "5라운드" };
    private static readonly byte[] RoundValues = { 3, 5 };
    private static readonly string[] VisibilityLabels = { "공개", "비공개" };
    private const int PublicIndex = 0;
    private const int PrivateIndex = 1;

    private enum Buttons
    {
        CreateSubmitButton,
        CreateBackButton
    }

    private enum Texts
    {
        CreateHeaderLabel,
        CreateTitleLabel,
        RoomNameFieldLabel,
        RoundFieldLabel,
        VisibilityFieldLabel,
        PasswordFieldLabel,
        CreateSubmitLabel,
        CreateBackLabel,
        CreateStatusLabel
    }

    private enum InputFields
    {
        CreateNicknameInput,
        RoomTitleInput,
        CreatePasswordInput
    }

    /// <remarks>
    /// <c>CreatePasswordInput</c>이 <see cref="InputFields"/>에도 있는 것은 오타가 아닙니다.
    /// 입력칸의 배경 이미지와 입력 컴포넌트는 <b>같은 GameObject</b>에 붙어 있어서, 같은
    /// 이름으로 타입만 달리 바인딩합니다. 이름을 나누면 오브젝트를 둘로 쪼개야 합니다.
    /// </remarks>
    private enum Images
    {
        CreatePasswordInput,
        PasswordLockIcon,
        RoomTitleErrorBorder,
        PasswordErrorBorder
    }

    private enum Selectors
    {
        RoundSelector,
        VisibilitySelector
    }

    private Button _submitButton;
    private Button _backButton;
    private TMP_InputField _createNicknameInput;
    private TMP_InputField _roomTitleInput;
    private TMP_InputField _passwordInput;
    private TextMeshProUGUI _statusLabel;
    private Image _passwordBackground;
    private Image _passwordLockIcon;
    private Image _roomTitleErrorBorder;
    private Image _passwordErrorBorder;
    private UIOptionSelector _roundSelector;
    private UIOptionSelector _visibilitySelector;

    private Color _passwordBackgroundNormal;
    private Color _passwordLockNormal;

    public event Action<StartCreateRoomRequest> CreateRequested;
    public event Action BackRequested;

    private bool IsPrivateSelected => _visibilitySelector.Index == PrivateIndex;

    protected override void OnInitialize()
    {
        base.OnInitialize();

        Bind<Button>(typeof(Buttons));
        Bind<TextMeshProUGUI>(typeof(Texts));
        Bind<TMP_InputField>(typeof(InputFields));
        Bind<Image>(typeof(Images));
        Bind<UIOptionSelector>(typeof(Selectors));

        CacheBindings();
        ValidateConfiguration();
        ApplyPresentation();
        RegisterListeners();
    }

    protected override void OnOpened()
    {
        base.OnOpened();
        _roomTitleInput.ActivateInputField();
    }

    /// <summary>창을 열 때마다 초기 상태(3라운드·공개·빈 입력)로 되돌립니다.</summary>
    public void Prepare()
    {
        _roomTitleInput.text = string.Empty;
        _passwordInput.text = string.Empty;
        _roundSelector.SetIndexSilently(0);
        _visibilitySelector.SetIndexSilently(PublicIndex);
        ApplyVisibility(PublicIndex);
        ClearErrors();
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

    private void CacheBindings()
    {
        _submitButton = GetButton((int)Buttons.CreateSubmitButton);
        _backButton = GetButton((int)Buttons.CreateBackButton);
        _createNicknameInput = Get<TMP_InputField>((int)InputFields.CreateNicknameInput);
        _roomTitleInput = Get<TMP_InputField>((int)InputFields.RoomTitleInput);
        _passwordInput = Get<TMP_InputField>((int)InputFields.CreatePasswordInput);
        _statusLabel = Get<TextMeshProUGUI>((int)Texts.CreateStatusLabel);
        _passwordBackground = Get<Image>((int)Images.CreatePasswordInput);
        _passwordLockIcon = Get<Image>((int)Images.PasswordLockIcon);
        _roomTitleErrorBorder = Get<Image>((int)Images.RoomTitleErrorBorder);
        _passwordErrorBorder = Get<Image>((int)Images.PasswordErrorBorder);
        _roundSelector = Get<UIOptionSelector>((int)Selectors.RoundSelector);
        _visibilitySelector = Get<UIOptionSelector>((int)Selectors.VisibilitySelector);
    }

    private void ValidateConfiguration()
    {
        if (_submitButton == null || _backButton == null ||
            _createNicknameInput == null || _roomTitleInput == null ||
            _passwordInput == null || _statusLabel == null ||
            _passwordBackground == null || _passwordLockIcon == null ||
            _roomTitleErrorBorder == null || _passwordErrorBorder == null ||
            _roundSelector == null || _visibilitySelector == null)
        {
            throw new InvalidOperationException(
                "방 만들기 UI의 고정 자식 이름과 enum 바인딩을 확인해 주세요.");
        }
    }

    private void ApplyPresentation()
    {
        TextMeshProUGUI header = Get<TextMeshProUGUI>((int)Texts.CreateHeaderLabel);
        TextMeshProUGUI title = Get<TextMeshProUGUI>((int)Texts.CreateTitleLabel);
        TextMeshProUGUI roomName = Get<TextMeshProUGUI>((int)Texts.RoomNameFieldLabel);
        TextMeshProUGUI round = Get<TextMeshProUGUI>((int)Texts.RoundFieldLabel);
        TextMeshProUGUI visibility = Get<TextMeshProUGUI>((int)Texts.VisibilityFieldLabel);
        TextMeshProUGUI password = Get<TextMeshProUGUI>((int)Texts.PasswordFieldLabel);
        TextMeshProUGUI submit = Get<TextMeshProUGUI>((int)Texts.CreateSubmitLabel);
        TextMeshProUGUI back = Get<TextMeshProUGUI>((int)Texts.CreateBackLabel);

        header.text = "게임 호스트";
        title.text = "방 만들기";
        roomName.text = "방 이름";
        round.text = "라운드 선택";
        visibility.text = "공개 여부";
        password.text = "비밀번호";
        submit.text = "방 만들기";
        back.text = "뒤로 가기";

        RoomBrowserFonts.TryApply(header);
        RoomBrowserFonts.TryApply(title);
        RoomBrowserFonts.TryApply(roomName);
        RoomBrowserFonts.TryApply(round);
        RoomBrowserFonts.TryApply(visibility);
        RoomBrowserFonts.TryApply(password);
        RoomBrowserFonts.TryApply(submit);
        RoomBrowserFonts.TryApply(back);
        RoomBrowserFonts.TryApply(_statusLabel);

        _roundSelector.Configure(RoundLabels, 0);
        _visibilitySelector.Configure(VisibilityLabels, PublicIndex);

        Configure(_createNicknameInput, LobbyProtocolLimits.MaximumTextLength,
            TMP_InputField.ContentType.Standard);
        // 닉네임은 프로필에서 오므로 이 창에서는 쓰지 않습니다. 바인딩 계약만 남깁니다.
        _createNicknameInput.gameObject.SetActive(false);

        Configure(_roomTitleInput, LobbyProtocolLimits.MaximumTextLength,
            TMP_InputField.ContentType.Standard);
        Configure(_passwordInput, LobbyProtocolLimits.MaximumTextLength,
            TMP_InputField.ContentType.Password);
        _passwordInput.onValidateInput = RoomPasswordValidator.ValidateInputCharacter;

        SetPlaceholder(_passwordInput, "비공개 선택 시 활성화");
        _passwordBackgroundNormal = _passwordBackground.color;
        _passwordLockNormal = _passwordLockIcon.color;
        _statusLabel.richText = false;

        ClearErrors();
        ApplyVisibility(PublicIndex);
    }

    private void RegisterListeners()
    {
        _submitButton.onClick.AddListener(OnSubmitClicked);
        _backButton.onClick.AddListener(OnBackClicked);
        _visibilitySelector.ValueChanged += ApplyVisibility;
        _roomTitleInput.onValueChanged.AddListener(OnRoomTitleChanged);
        _passwordInput.onValueChanged.AddListener(OnPasswordChanged);
    }

    /// <summary>공개면 비밀번호 칸을 숨기지 않고 비활성으로 흐리게 둡니다.</summary>
    private void ApplyVisibility(int index)
    {
        bool isPrivate = index == PrivateIndex;

        _passwordInput.interactable = isPrivate;
        if (!isPrivate)
        {
            _passwordInput.text = string.Empty;
            SetImageActive(_passwordErrorBorder, false);
        }

        _passwordBackground.color = isPrivate
            ? _passwordBackgroundNormal
            : Dimmed(_passwordBackgroundNormal);
        _passwordLockIcon.color = isPrivate
            ? _passwordLockNormal
            : Dimmed(_passwordLockNormal);
    }

    private void OnRoomTitleChanged(string _) => SetImageActive(_roomTitleErrorBorder, false);
    private void OnPasswordChanged(string _) => SetImageActive(_passwordErrorBorder, false);

    private void OnSubmitClicked()
    {
        ClearErrors();

        string title = _roomTitleInput.text.Trim();
        switch (RoomTitleValidator.Validate(title))
        {
            case RoomTitleValidator.Result.Empty:
                ShowFieldError(_roomTitleErrorBorder, "방 이름을 입력해 주세요.");
                return;
            case RoomTitleValidator.Result.TooLong:
                ShowFieldError(_roomTitleErrorBorder, "방 이름은 20자 이하여야 합니다.");
                return;
            case RoomTitleValidator.Result.InvalidCharacter:
                ShowFieldError(_roomTitleErrorBorder,
                    "방 이름은 한글, 영문, 숫자, 띄어쓰기만 쓸 수 있습니다.");
                return;
        }

        bool isPrivate = IsPrivateSelected;
        string password = _passwordInput.text ?? string.Empty;

        if (isPrivate)
        {
            if (string.IsNullOrEmpty(password))
            {
                ShowFieldError(_passwordErrorBorder, "비공개 방은 비밀번호가 필요합니다.");
                return;
            }

            if (!RoomPasswordValidator.IsValid(password))
            {
                ShowFieldError(_passwordErrorBorder,
                    "비밀번호는 영문과 숫자 1~20자여야 합니다.");
                return;
            }
        }

        CreateRequested?.Invoke(new StartCreateRoomRequest(
            title,
            FixedMaximumPlayers,
            RoundValues[_roundSelector.Index],
            isPrivate,
            isPrivate ? password : string.Empty));
    }

    private void OnBackClicked() => BackRequested?.Invoke();

    /// <summary>방 생성 창에서는 Esc가 화면의 뒤로 가기 버튼과 같은 동작을 합니다.</summary>
    public override void OnEscape() => OnBackClicked();

    private void ShowFieldError(Image border, string message)
    {
        SetImageActive(border, true);
        _statusLabel.text = message;
    }

    private void ClearErrors()
    {
        SetImageActive(_roomTitleErrorBorder, false);
        SetImageActive(_passwordErrorBorder, false);
    }

    private void SetInteractable(bool value)
    {
        _submitButton.interactable = value;
        // 서버 요청 중에도 사용자가 창을 닫고 요청을 취소할 수 있어야 합니다.
        _backButton.interactable = true;
        _roomTitleInput.interactable = value;
        _roundSelector.SetInteractable(value);
        _visibilitySelector.SetInteractable(value);
        _passwordInput.interactable = value && IsPrivateSelected;
    }

    private static void SetImageActive(Image image, bool value)
    {
        if (image != null && image.gameObject.activeSelf != value)
            image.gameObject.SetActive(value);
    }

    /// <summary>비활성 표현입니다. 아트 규칙의 RGB 75% / Alpha 60%.</summary>
    private static Color Dimmed(Color color) =>
        new Color(color.r * 0.75f, color.g * 0.75f, color.b * 0.75f, color.a * 0.6f);

    private static void SetPlaceholder(TMP_InputField input, string text)
    {
        if (input.placeholder is TextMeshProUGUI placeholder)
        {
            placeholder.text = text;
            RoomBrowserFonts.TryApply(placeholder);
        }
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

    private void OnDestroy()
    {
        if (_submitButton != null)
            _submitButton.onClick.RemoveListener(OnSubmitClicked);
        if (_backButton != null)
            _backButton.onClick.RemoveListener(OnBackClicked);
        if (_visibilitySelector != null)
            _visibilitySelector.ValueChanged -= ApplyVisibility;
        if (_roomTitleInput != null)
            _roomTitleInput.onValueChanged.RemoveListener(OnRoomTitleChanged);
        if (_passwordInput != null)
            _passwordInput.onValueChanged.RemoveListener(OnPasswordChanged);
    }
}
