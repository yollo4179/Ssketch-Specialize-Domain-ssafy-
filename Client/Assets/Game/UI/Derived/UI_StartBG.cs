using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class UI_StartBG : UIWindow
{
    private enum eButtons { CreateRoomButton, JoinRoomButton, RandomJoinButton, SettingsButton, MakersButton, NicknameButton, ExitButton, ConnectButton, CancelButton, CreditsCloseButton }
    private enum eTexts { CreateRoomLabel, JoinRoomLabel, RandomJoinLabel, SettingsLabel, NicknameLabel, ExitLabel, ConnectLabel, CancelLabel, NicknameGuideLabel, StatusLabel, WelcomeLabel, WordCountLabel }
    private enum eInputFields { NicknameInput }
    private enum eObjects { MenuPanel, WelcomeBox, NicknamePanel, CreditsPanel }
    private enum eRectTransforms { WelcomeBox }

    [SerializeField] private UI_StartRoomFlow _roomFlow;
    private Button _createButton, _joinButton, _randomJoinButton, _settingsButton, _makersButton, _nicknameButton, _exitButton, _connectButton, _cancelButton, _creditsCloseButton;
    private TMP_InputField _nickname;
    private TextMeshProUGUI _nicknameCountLabel;
    private TextMeshProUGUI _nicknameLabel, _randomJoinLabel, _connectLabel, _nicknameGuide, _status, _welcomeLabel;
    private GameObject _welcomeBox;
    private RectTransform _welcomeBoxRect;
    private GameObject _menuPanel, _nicknamePanel, _creditsPanel;
    private string _profileNickname = string.Empty;

    /// <summary>환영 상자에 평소 띄우는 문구입니다("OO님, 어서 오세요!").</summary>
    private string _welcomeMessage = string.Empty;

    /// <summary>메인 화면에서 잠깐 보여 주는 연결 진행 문구입니다.
    /// 오류는 이 값에 넣지 않고 별도의 토스트에서 표시합니다.</summary>
    private string _mainProgressMessage = string.Empty;

    public event Action CreateRoomScreenRequested;
    public event Action JoinLobbyRequested;
    public event Action RandomJoinRequested;
    public event Action SettingsRequested;
    public event Action MakersRequested;
    public event Action<string> NicknameSubmitted;

    /// <summary>
    /// 닉네임 카드를 열려고 합니다. 진입점이 먼저 다른 화면을 닫으라고 알리는 신호입니다.
    /// </summary>
    /// <remarks>
    /// 카드는 이 화면이 스스로 엽니다(간판 클릭). 그런데 설정이나 방 목록이 떠 있는지는
    /// 이 화면이 알 수 없으므로, 닫는 일은 그것들을 아는 진입점에 맡깁니다.
    /// </remarks>
    public event Action NicknameEditorRequested;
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
        _creditsCloseButton = GetButton((int)eButtons.CreditsCloseButton);
        _nicknameLabel = Get<TextMeshProUGUI>((int)eTexts.NicknameLabel);
        _randomJoinLabel = Get<TextMeshProUGUI>((int)eTexts.RandomJoinLabel);
        _connectLabel = Get<TextMeshProUGUI>((int)eTexts.ConnectLabel);
        _nicknameGuide = Get<TextMeshProUGUI>((int)eTexts.NicknameGuideLabel);
        _status = Get<TextMeshProUGUI>((int)eTexts.StatusLabel);
        _welcomeLabel = Get<TextMeshProUGUI>((int)eTexts.WelcomeLabel);
        _nicknameCountLabel = Get<TextMeshProUGUI>((int)eTexts.WordCountLabel);
        _nickname = Get<TMP_InputField>((int)eInputFields.NicknameInput);
        _menuPanel = GetObject((int)eObjects.MenuPanel);
        _welcomeBox = GetObject((int)eObjects.WelcomeBox);
        _nicknamePanel = GetObject((int)eObjects.NicknamePanel);
        _creditsPanel = GetObject((int)eObjects.CreditsPanel);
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
        Configure(_nickname, NicknameValidator.MaximumLength, TMP_InputField.ContentType.Standard);
        _nickname.onValueChanged.AddListener(OnNicknameChanged);
        OnNicknameChanged(_nickname.text);

        _createButton.onClick.AddListener(OnCreateRoomScreen); _joinButton.onClick.AddListener(SubmitJoinLobby);
        _randomJoinButton.onClick.AddListener(SubmitRandomJoin);
        _settingsButton.onClick.AddListener(OnSettings);
        _makersButton.onClick.AddListener(OnMakers);
        _nicknameButton.onClick.AddListener(ShowNicknameEditor); _exitButton.onClick.AddListener(OnExit);
        _connectButton.onClick.AddListener(SubmitNickname); _cancelButton.onClick.AddListener(CancelNicknameEditor);
        _creditsCloseButton.onClick.AddListener(HideCredits);
        _creditsPanel.SetActive(false);
        foreach (Button button in GetComponentsInChildren<Button>(true)) ConfigureHover(button);
        ApplyProfileNickname(string.Empty);
    }

    private bool HasProfile => NicknameValidator.TryValidate(_profileNickname, out _);

    private void ValidateFixedBindings()
    {
        if (_createButton == null || _joinButton == null || _randomJoinButton == null ||
            _settingsButton == null || _nicknameButton == null ||
            _makersButton == null || _exitButton == null || _connectButton == null || _cancelButton == null ||
            _creditsCloseButton == null || _creditsPanel == null ||
            _nickname == null || _nicknameLabel == null || _randomJoinLabel == null ||
            _connectLabel == null ||
            _nicknameGuide == null || _status == null || _welcomeLabel == null ||
            _nicknameCountLabel == null ||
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
        _welcomeMessage = HasProfile ? $"{_profileNickname}님, 어서 오세요!" : string.Empty;
        RenderWelcome();
        _createButton.interactable = HasProfile;
        _joinButton.interactable = HasProfile;
        _randomJoinButton.interactable = HasProfile;
        _settingsButton.interactable = HasProfile;
        ShowMain();
    }

    /// <summary>환영 상자에 환영 문구 또는 일시적인 연결 진행 문구를 그립니다.</summary>
    private void RenderWelcome()
    {
        // 닉네임 카드나 제작진 판이 떠 있는 동안에는 상자를 건드리지 않습니다 —
        // ShowMain 이 다시 부를 때 맞춰집니다.
        if (_menuPanel == null || !_menuPanel.activeSelf)
        {
            _welcomeBox.SetActive(false);
            return;
        }

        string message = string.IsNullOrEmpty(_mainProgressMessage)
            ? _welcomeMessage
            : _mainProgressMessage;
        _welcomeLabel.text = message;
        _welcomeBox.SetActive(!string.IsNullOrEmpty(message));
        if (string.IsNullOrEmpty(message)) return;

        Vector2 preferred = _welcomeLabel.GetPreferredValues(message);
        _welcomeLabel.rectTransform.sizeDelta = new Vector2(
            Mathf.Clamp(preferred.x, 230f, 390f), 62f);
        _welcomeBoxRect.sizeDelta = new Vector2(
            Mathf.Clamp(preferred.x + 80f, 350f, 510f), 112f);
    }

    /// <summary>제작진 판을 엽니다. 메뉴는 그대로 두고 위에 덮습니다.</summary>
    public void ShowCredits() => _creditsPanel.SetActive(true);

    /// <summary>제작진 판을 닫습니다. 다른 화면으로 넘어갈 때 진입점이 부릅니다.</summary>
    public void HideCredits() => _creditsPanel.SetActive(false);

    public void ShowProfileSaveError(string message)
    {
        SetMainProgress(string.Empty);
        _menuPanel.SetActive(false);
        _welcomeBox.SetActive(false);
        _nicknamePanel.SetActive(true);
        SetNicknameStatus(message);
    }

    public void SetConnecting(bool busy, string message)
    {
        SetInteractable(!busy);
        if (_nicknamePanel.activeSelf)
            SetNicknameStatus(message);
        else
            SetMainProgress(message);
    }

    private void ShowNicknameError(string message)
    {
        SetInteractable(true);
        SetMainProgress(string.Empty);
        if (_nicknamePanel.activeSelf)
            SetNicknameStatus(message);
    }

    public void ShowRandomJoinProgress()
    {
        ShowMain();
        SetMainProgress("랜덤 참가 중...");
        SetInteractable(false);
    }

    public void ShowMainMenu()
    {
        SetNicknameStatus(string.Empty);
        SetMainProgress(string.Empty);
        SetInteractable(true);
        ShowMain();
    }

    /// <summary>
    /// 저장된 프로필이 없으면 닉네임 카드를 먼저 띄웁니다. 첫 실행에서 메뉴를 보여 줘도
    /// 소용이 없습니다 - 닉네임이 없는 동안 <see cref="ApplyProfileNickname"/>이 만들기·
    /// 참가·랜덤참가·설정 간판을 전부 꺼 두어서, 실제로 눌리는 것은 닉네임 간판 하나뿐
    /// 입니다. 그 하나를 찾아내라고 두는 대신 바로 엽니다.
    /// </summary>
    /// <returns>카드를 띄웠으면 true, 이미 프로필이 있어 메뉴를 그대로 둔 경우 false 입니다.</returns>
    public bool ShowNicknameSetupIfMissing()
    {
        if (HasProfile) return false;
        ShowNicknameEditor();
        return true;
    }

    private void ShowNicknameEditor()
    {
        NicknameEditorRequested?.Invoke();
        _menuPanel.SetActive(false);
        _welcomeBox.SetActive(false);
        _nicknamePanel.SetActive(true);
        SetMainProgress(string.Empty);
        _nickname.text = _profileNickname; _connectLabel.text = HasProfile ? "닉네임 변경" : "닉네임 생성";
        _nicknameGuide.text = "2~8자 / 한글, 영문, 숫자 사용가능";
        // 프로필이 없을 때는 "취소"를 숨깁니다. 돌아갈 메뉴가 없기 때문입니다 - 눌러 봐야
        // 간판이 전부 꺼진 화면으로 나가고, 거기서 할 수 있는 일은 이 카드를 다시 여는
        // 것뿐입니다. 이름을 한 번 정한 뒤로는 되돌릴 자리가 생기므로 다시 보입니다.
        _cancelButton.gameObject.SetActive(HasProfile);
        SetConnecting(false, string.Empty);
        OnNicknameChanged(_nickname.text);
        _nickname.ActivateInputField();
    }

    private void ShowMain()
    {
        _menuPanel.SetActive(true);
        _nicknamePanel.SetActive(false);
        RenderWelcome();
    }
    private void CancelNicknameEditor() => ShowMain();

    private void SubmitNickname()
    {
        string value = _nickname.text;
        if (!NicknameValidator.TryValidate(value, out string error)) { ShowNicknameError(error); return; }
        NicknameSubmitted?.Invoke(value);
    }

    private void OnNicknameChanged(string value)
    {
        if (_nicknameCountLabel != null)
            _nicknameCountLabel.text = $"{(value?.Length ?? 0)}/{NicknameValidator.MaximumLength}";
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
    private void SetNicknameStatus(string value)
    {
        _status.text = value ?? string.Empty;
    }

    private void SetMainProgress(string value)
    {
        _mainProgressMessage = value ?? string.Empty;
        RenderWelcome();
    }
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
        if (_creditsCloseButton != null) _creditsCloseButton.onClick.RemoveListener(HideCredits);
        if (_nickname != null) _nickname.onValueChanged.RemoveListener(OnNicknameChanged);
    }

    private static void Configure(TMP_InputField input, int limit, TMP_InputField.ContentType type) { input.characterLimit = limit; input.lineType = TMP_InputField.LineType.SingleLine; input.contentType = type; input.ForceLabelUpdate(); }
}
