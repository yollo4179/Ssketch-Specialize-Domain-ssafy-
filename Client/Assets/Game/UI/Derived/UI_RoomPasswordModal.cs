using System;
using System.Text;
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
    private TMP_InputField _passwordInput;
    private RoomSummary _room;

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
        _passwordInput = Get<TMP_InputField>((int)InputFields.PasswordInput);

        ValidateConfiguration();

        TextMeshProUGUI submitLabel =
            Get<TextMeshProUGUI>((int)Texts.PasswordSubmitLabel);
        TextMeshProUGUI cancelLabel =
            Get<TextMeshProUGUI>((int)Texts.PasswordCancelLabel);
        submitLabel.text = "참가";
        cancelLabel.text = "취소";
        UIFonts.TryApplyDefault(_roomLabel);
        UIFonts.TryApplyDefault(submitLabel);
        UIFonts.TryApplyDefault(cancelLabel);

        _passwordInput.characterLimit = LobbyProtocolLimits.MaximumTextLength;
        _passwordInput.lineType = TMP_InputField.LineType.SingleLine;
        _passwordInput.contentType = TMP_InputField.ContentType.Password;
        _passwordInput.ForceLabelUpdate();

        _submitButton.onClick.AddListener(OnSubmitClicked);
        _cancelButton.onClick.AddListener(OnCancelClicked);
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
        _roomLabel.text = $"'{room.RoomTitle}' 방의 비밀번호를 입력해 주세요.";
        SetInteractable(true);
    }

    public void ShowError(string message)
    {
        string title = _room != null ? $"'{_room.RoomTitle}'" : "선택한 방";
        _roomLabel.text = $"{title}\n{message}";
        SetInteractable(true);
        _passwordInput.Select();
        _passwordInput.ActivateInputField();
    }

    public void SetBusy(string message)
    {
        if (!string.IsNullOrWhiteSpace(message))
            _roomLabel.text = message;
        SetInteractable(false);
    }

    private void ValidateConfiguration()
    {
        if (_submitButton == null || _cancelButton == null ||
            _roomLabel == null || _passwordInput == null)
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
        if (!IsValidPassword(password))
        {
            ShowError("비밀번호는 영문과 숫자 1~20자여야 합니다.");
            return;
        }

        JoinRequested?.Invoke(_room, password);
    }

    private static bool IsValidPassword(string password)
    {
        if (string.IsNullOrEmpty(password) ||
            password.Length > LobbyProtocolLimits.MaximumTextLength ||
            Encoding.UTF8.GetByteCount(password) > LobbyProtocolLimits.MaximumPasswordBytes)
        {
            return false;
        }

        foreach (char character in password)
        {
            bool isAsciiLetterOrDigit =
                character >= '0' && character <= '9' ||
                character >= 'A' && character <= 'Z' ||
                character >= 'a' && character <= 'z';
            if (!isAsciiLetterOrDigit)
                return false;
        }

        return true;
    }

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
    }
}
