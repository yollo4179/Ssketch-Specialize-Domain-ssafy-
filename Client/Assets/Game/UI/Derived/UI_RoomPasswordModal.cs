using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class UI_RoomPasswordModal : UIModal
{
    private enum Buttons
    {
        PasswordSubmitButton,
        PasswordCancelButton
    }

    private enum Texts
    {
        PasswordRoomLabel,
        PasswordGuideLabel,
        PasswordSubmitLabel,
        PasswordCancelLabel
    }

    private enum InputFields
    {
        PasswordInput
    }

    private Button _submitButton;
    private Button _cancelButton;
    private TextMeshProUGUI _roomLabel;
    private TextMeshProUGUI _guideLabel;
    private TMP_InputField _passwordInput;
    private RoomSummary _room;

    private const string DefaultGuide = "비밀번호를 입력하세요";

    public event Action<RoomSummary, string> JoinRequested;
    public event Action CancelRequested;

    protected override void OnInitialize()
    {
        base.OnInitialize();

        Bind<Button>(typeof(Buttons));
        Bind<TextMeshProUGUI>(typeof(Texts));
        Bind<TMP_InputField>(typeof(InputFields));

        _submitButton = GetButton((int)Buttons.PasswordSubmitButton);
        _cancelButton = GetButton((int)Buttons.PasswordCancelButton);
        _roomLabel = Get<TextMeshProUGUI>((int)Texts.PasswordRoomLabel);
        _guideLabel = Get<TextMeshProUGUI>((int)Texts.PasswordGuideLabel);
        _passwordInput = Get<TMP_InputField>((int)InputFields.PasswordInput);

        ValidateConfiguration();

        TextMeshProUGUI submitLabel =
            Get<TextMeshProUGUI>((int)Texts.PasswordSubmitLabel);
        TextMeshProUGUI cancelLabel =
            Get<TextMeshProUGUI>((int)Texts.PasswordCancelLabel);
        submitLabel.text = "확인";
        cancelLabel.text = "취소";
        _guideLabel.text = DefaultGuide;
        RoomBrowserFonts.TryApply(_roomLabel);
        RoomBrowserFonts.TryApply(_guideLabel);
        RoomBrowserFonts.TryApply(submitLabel);
        RoomBrowserFonts.TryApply(cancelLabel);

        _passwordInput.characterLimit = LobbyProtocolLimits.MaximumTextLength;
        _passwordInput.lineType = TMP_InputField.LineType.SingleLine;
        _passwordInput.contentType = TMP_InputField.ContentType.Password;
        _passwordInput.onValidateInput = RoomPasswordValidator.ValidateInputCharacter;
        _passwordInput.ForceLabelUpdate();

        _submitButton.onClick.AddListener(OnSubmitClicked);
        _cancelButton.onClick.AddListener(OnCancelClicked);

        // Enter로도 확인합니다(디자인 킷 §4). Esc는 UIModal.OnEscape가 받습니다.
        _passwordInput.onSubmit.AddListener(OnPasswordSubmitted);
        ConfigureHover(_submitButton);
        ConfigureHover(_cancelButton);
    }

    protected override void OnOpened()
    {
        base.OnOpened();
        _passwordInput.ActivateInputField();
    }

    protected override void OnClosed()
    {
        base.OnClosed();
        _room = null;
        _passwordInput.text = string.Empty;
    }

    public void Prepare(RoomSummary room)
    {
        _room = room ?? throw new ArgumentNullException(nameof(room));
        _passwordInput.text = string.Empty;

        // 제목 줄은 어떤 방인지만 말합니다. 오류와 진행 문구는 안내 줄이 맡습니다 -
        // 제목을 덮어쓰면 사용자가 어느 방에 들어가는 중인지 잃어버립니다.
        _roomLabel.text = room.RoomTitle;
        _guideLabel.text = DefaultGuide;
        SetInteractable(true);
    }

    public void ShowError(string message)
    {
        _guideLabel.text = string.IsNullOrWhiteSpace(message)
            ? "비밀번호가 맞지 않습니다"
            : message;
        SetInteractable(true);
        _passwordInput.Select();
        _passwordInput.ActivateInputField();
    }

    public void SetBusy(string message)
    {
        if (!string.IsNullOrWhiteSpace(message))
            _guideLabel.text = message;
        SetInteractable(false);
    }

    /// <summary>Esc는 취소와 같습니다(디자인 킷 §4). 입력은 GameInstance가 읽습니다.</summary>
    public override void OnEscape() => OnCancelClicked();

    private void ValidateConfiguration()
    {
        if (_submitButton == null || _cancelButton == null ||
            _roomLabel == null || _guideLabel == null || _passwordInput == null)
        {
            throw new InvalidOperationException(
                "비밀방 비밀번호 모달의 enum 이름 바인딩을 확인해 주세요.");
        }
    }

    private void OnSubmitClicked()
    {
        if (_room == null)
            return;

        string password = _passwordInput.text ?? string.Empty;
        if (!RoomPasswordValidator.IsValid(password))
        {
            ShowError("비밀번호는 영문과 숫자 1~20자여야 합니다.");
            return;
        }

        JoinRequested?.Invoke(_room, password);
    }

    private void OnPasswordSubmitted(string _) => OnSubmitClicked();

    private void OnCancelClicked() => CancelRequested?.Invoke();

    private void SetInteractable(bool value)
    {
        _submitButton.interactable = value;
        _cancelButton.interactable = value;
        _passwordInput.interactable = value;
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
        if (_cancelButton != null)
            _cancelButton.onClick.RemoveListener(OnCancelClicked);
        if (_passwordInput != null)
            _passwordInput.onSubmit.RemoveListener(OnPasswordSubmitted);
    }
}
