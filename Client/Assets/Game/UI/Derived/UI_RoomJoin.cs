using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class UI_RoomJoin : UIWindow
{
    private enum Buttons
    {
        RefreshButton,
        SearchButton,
        BackButton
    }

    private enum Texts
    {
        RoomListHeaderLabel,
        RoomListTitleLabel,
        RoomCodeFieldLabel,
        RoomCountLabel,
        BackLabel,
        ColumnTitleLabel,
        ColumnRoundLabel,
        ColumnPlayersLabel,
        ColumnStateLabel
    }

    private enum InputFields
    {
        RoomCodeInput
    }

    private enum RectTransforms
    {
        RoomContent
    }

    private enum ScrollRects
    {
        RoomScrollView
    }

    [SerializeField] private UI_StartRoomRow _roomRowPrefab;

    private readonly List<UI_StartRoomRow> _rows = new List<UI_StartRoomRow>();

    /// <summary>마지막으로 서버에서 받은 목록입니다. 코드 입력값과 무관하게 전체를 표시합니다.</summary>
    private readonly List<RoomSummary> _allRooms = new List<RoomSummary>();

    private Button _refreshButton;
    private Button _searchButton;
    private Button _backButton;
    private TextMeshProUGUI _roomCountLabel;
    private TMP_InputField _roomCodeInput;
    private RectTransform _roomContent;
    private ScrollRect _roomScrollView;
    private Coroutine _scrollResetRoutine;
    private const float JoinErrorToastDuration = 1.5f;
    private const float JoinErrorToastFadeInDuration = 0.15f;
    private const float JoinErrorToastFadeOutDuration = 0.25f;
    private RectTransform _joinErrorToast;
    private CanvasGroup _joinErrorToastGroup;
    private TextMeshProUGUI _joinErrorToastLabel;
    private Coroutine _joinErrorToastRoutine;

    public event Action RefreshRequested;
    public event Action BackRequested;
    public event Action<RoomSummary> JoinRequested;

    /// <summary>
    /// 목록에서 못 찾은 숫자를 서버에 물어봐 달라는 요청입니다. 목록은 불러온 시점의
    /// 사본이라, 그 뒤에 만들어졌거나 목록에 안 따라온 방은 여기서 걸러집니다.
    ///
    /// 방을 가리키는 값은 <b>6자리 방 코드뿐</b>입니티. 방 번호(<c>RoomIdentifier</c>)로는
    /// 들어가지 않습니다 — 1,2,3… 으로 연속되는 값이라 찍어 넣는 것만으로 남의 방에
    /// 들어갈 수 있습니다.
    /// </summary>
    public event Action<uint> CodeJoinRequested;

    protected override void OnInitialize()
    {
        base.OnInitialize();

        Bind<Button>(typeof(Buttons));
        Bind<TextMeshProUGUI>(typeof(Texts));
        Bind<TMP_InputField>(typeof(InputFields));
        Bind<RectTransform>(typeof(RectTransforms));
        Bind<ScrollRect>(typeof(ScrollRects));

        CacheBindings();
        ValidateConfiguration();
        ApplyPresentation();
        RegisterListeners();
    }

    protected override void OnOpened()
    {
        base.OnOpened();
        ResetScrollToTop();
    }

    protected override void OnClosed()
    {
        base.OnClosed();
        HideJoinErrorToast();
        if (_scrollResetRoutine != null)
        {
            StopCoroutine(_scrollResetRoutine);
            _scrollResetRoutine = null;
        }
        ClearRows();
        _allRooms.Clear();
        _roomCodeInput.text = string.Empty;
    }

    /// <summary>서버에서 받은 목록을 보관하고 전체를 그립니다. 코드 입력란은 입장 전용입니다.</summary>
    public void ShowRooms(IReadOnlyList<RoomSummary> rooms)
    {
        _allRooms.Clear();
        if (rooms != null)
        {
            for (int i = 0; i < rooms.Count; i++)
                _allRooms.Add(rooms[i]);
        }

        RenderRooms();
    }

    public void ShowLoading(string message)
    {
        _roomCountLabel.text = message ?? string.Empty;
        SetInteractable(false);
    }

    public void ShowError(string message)
    {
        _roomCountLabel.text = message ?? string.Empty;
        SetInteractable(true);
    }

    /// <summary>입장 오류는 목록 안내와 분리해 배경이 있는 2초 알림으로 표시합니다.</summary>
    public void ShowJoinErrorToast(string message)
    {
        HideJoinErrorToast();
        _roomCountLabel.text = _rows.Count == 0 ? "현재 표시할 방이 없습니다." : string.Empty;
        SetInteractable(true);
        if (!isActiveAndEnabled || string.IsNullOrWhiteSpace(message)) return;

        if (_joinErrorToast == null)
        {
            GameObject panel = new GameObject("JoinErrorToast", typeof(RectTransform), typeof(Image),
                typeof(CanvasGroup));
            _joinErrorToast = panel.GetComponent<RectTransform>();
            _joinErrorToastGroup = panel.GetComponent<CanvasGroup>();
            _joinErrorToastGroup.interactable = false;
            _joinErrorToastGroup.blocksRaycasts = false;
            _joinErrorToast.SetParent(_roomCountLabel.transform.parent, false);
            _joinErrorToast.anchorMin = new Vector2(0.10f, 0.38f);
            _joinErrorToast.anchorMax = new Vector2(0.90f, 0.56f);
            _joinErrorToast.offsetMin = Vector2.zero;
            _joinErrorToast.offsetMax = Vector2.zero;
            Image background = panel.GetComponent<Image>();
            background.color = new Color32(0x3A, 0x2A, 0x1A, 0xFA);
            background.raycastTarget = false;

            _joinErrorToastLabel = new GameObject("JoinErrorToastLabel", typeof(RectTransform),
                typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            _joinErrorToastLabel.transform.SetParent(_joinErrorToast, false);
            _joinErrorToastLabel.rectTransform.anchorMin = Vector2.zero;
            _joinErrorToastLabel.rectTransform.anchorMax = Vector2.one;
            _joinErrorToastLabel.rectTransform.offsetMin = new Vector2(24f, 12f);
            _joinErrorToastLabel.rectTransform.offsetMax = new Vector2(-24f, -12f);
            _joinErrorToastLabel.alignment = TextAlignmentOptions.Center;
            _joinErrorToastLabel.color = new Color32(0xF5, 0xED, 0xDA, 0xFF);
            _joinErrorToastLabel.fontSize = 33f;
            _joinErrorToastLabel.enableAutoSizing = true;
            _joinErrorToastLabel.fontSizeMin = 21f;
            _joinErrorToastLabel.fontSizeMax = 33f;
            _joinErrorToastLabel.richText = false;
            _joinErrorToastLabel.raycastTarget = false;
            RoomBrowserFonts.TryApply(_joinErrorToastLabel);
        }

        _joinErrorToastLabel.text = message;
        _joinErrorToast.SetAsLastSibling();
        _joinErrorToastGroup.alpha = 0f;
        _joinErrorToast.gameObject.SetActive(true);
        _joinErrorToastRoutine = StartCoroutine(DismissJoinErrorToast());
    }

    private IEnumerator DismissJoinErrorToast()
    {
        float startedAt = Time.unscaledTime;
        while (true)
        {
            float elapsed = Time.unscaledTime - startedAt;
            if (elapsed >= JoinErrorToastDuration) break;

            if (elapsed < JoinErrorToastFadeInDuration)
                _joinErrorToastGroup.alpha = Mathf.Clamp01(elapsed / JoinErrorToastFadeInDuration);
            else
                _joinErrorToastGroup.alpha = Mathf.Clamp01(
                    (JoinErrorToastDuration - elapsed) / JoinErrorToastFadeOutDuration);
            yield return null;
        }
        _joinErrorToastGroup.alpha = 0f;
        _joinErrorToastRoutine = null;
        if (_joinErrorToast != null) _joinErrorToast.gameObject.SetActive(false);
    }

    private void HideJoinErrorToast()
    {
        if (_joinErrorToastRoutine != null) StopCoroutine(_joinErrorToastRoutine);
        _joinErrorToastRoutine = null;
        if (_joinErrorToastGroup != null) _joinErrorToastGroup.alpha = 0f;
        if (_joinErrorToast != null) _joinErrorToast.gameObject.SetActive(false);
    }

    private void OnDisable() => HideJoinErrorToast();

    public void SetInteractable(bool value)
    {
        _refreshButton.interactable = value;
        _searchButton.interactable = value;
        _backButton.interactable = value;
        _roomCodeInput.interactable = value;

        foreach (UI_StartRoomRow row in _rows)
        {
            if (row != null)
                row.SetInteractable(value);
        }
    }

    private void CacheBindings()
    {
        _refreshButton = GetButton((int)Buttons.RefreshButton);
        _searchButton = GetButton((int)Buttons.SearchButton);
        _backButton = GetButton((int)Buttons.BackButton);
        _roomCountLabel = Get<TextMeshProUGUI>((int)Texts.RoomCountLabel);
        _roomCodeInput = Get<TMP_InputField>((int)InputFields.RoomCodeInput);
        _roomContent = Get<RectTransform>((int)RectTransforms.RoomContent);
        _roomScrollView = Get<ScrollRect>((int)ScrollRects.RoomScrollView);
    }

    private void ValidateConfiguration()
    {
        if (_refreshButton == null || _searchButton == null || _backButton == null ||
            _roomCountLabel == null || _roomCodeInput == null ||
            _roomContent == null || _roomScrollView == null || _roomRowPrefab == null)
        {
            throw new InvalidOperationException(
                "방 목록 UI의 고정 자식 이름 또는 방 목록 행 프리팹 연결을 확인해 주세요.");
        }
    }

    private void ApplyPresentation()
    {
        TextMeshProUGUI header = Get<TextMeshProUGUI>((int)Texts.RoomListHeaderLabel);
        TextMeshProUGUI title = Get<TextMeshProUGUI>((int)Texts.RoomListTitleLabel);
        TextMeshProUGUI roomCode = Get<TextMeshProUGUI>((int)Texts.RoomCodeFieldLabel);
        TextMeshProUGUI back = Get<TextMeshProUGUI>((int)Texts.BackLabel);
        TextMeshProUGUI columnTitle = Get<TextMeshProUGUI>((int)Texts.ColumnTitleLabel);
        TextMeshProUGUI columnRound = Get<TextMeshProUGUI>((int)Texts.ColumnRoundLabel);
        TextMeshProUGUI columnPlayers = Get<TextMeshProUGUI>((int)Texts.ColumnPlayersLabel);
        TextMeshProUGUI columnState = Get<TextMeshProUGUI>((int)Texts.ColumnStateLabel);

        header.text = "게임 참가";
        title.text = "방 목록";
        roomCode.text = "방 코드";
        back.text = "뒤로 가기";
        columnTitle.text = "방 제목";
        columnRound.text = "라운드";
        columnPlayers.text = "인원";
        columnState.text = "방 상태";

        RoomBrowserFonts.TryApply(header);
        RoomBrowserFonts.TryApply(title);
        RoomBrowserFonts.TryApply(roomCode);
        RoomBrowserFonts.TryApply(back);
        RoomBrowserFonts.TryApply(columnTitle);
        RoomBrowserFonts.TryApply(columnRound);
        RoomBrowserFonts.TryApply(columnPlayers);
        RoomBrowserFonts.TryApply(columnState);
        RoomBrowserFonts.TryApply(_roomCountLabel);
        ApplyCodeJoinButtonPresentation(_searchButton);

        _roomCodeInput.GetComponent<RectTransform>().anchorMax = new Vector2(0.86f, 0.92f);

        _roomCodeInput.characterLimit = LobbyProtocolLimits.MaximumTextLength;
        _roomCodeInput.lineType = TMP_InputField.LineType.SingleLine;
        _roomCodeInput.contentType = TMP_InputField.ContentType.IntegerNumber;
        _roomCodeInput.ForceLabelUpdate();

        _roomScrollView.movementType = ScrollRect.MovementType.Clamped;
        _roomScrollView.horizontal = false;
        _roomScrollView.vertical = true;
        _roomCountLabel.richText = false;
    }

    private void RegisterListeners()
    {
        _refreshButton.onClick.AddListener(OnRefreshClicked);
        _searchButton.onClick.AddListener(SubmitCodeJoin);
        _backButton.onClick.AddListener(OnBackClicked);

        // Enter로도 방 코드 입장을 요청합니다.
        _roomCodeInput.onSubmit.AddListener(OnRoomCodeSubmitted);
    }

    /// <summary>코드 입력값과 무관하게 목록만 다시 받습니다. 입력값은 유지합니다.</summary>
    private void OnRefreshClicked() => RefreshRequested?.Invoke();
    private void OnBackClicked() => BackRequested?.Invoke();
    private void OnRoomCodeSubmitted(string _) => SubmitCodeJoin();

    /// <summary>
    /// 사람이 입장 버튼을 누르거나 Enter를 쳤습니다. <b>여기서만</b> 코드 입장을 시작합니다.
    /// </summary>
    /// <remarks>목록 표시와 분리된 입장 전용 기능입니다.</remarks>
    private void SubmitCodeJoin()
    {
        if (!TryParseRoomCode(_roomCodeInput.text, out uint requestedCode))
        {
            ShowJoinErrorToast("입장하려면 6자리 방 코드를 입력해 주세요.");
            return;
        }

        HideJoinErrorToast();
        _roomCountLabel.text = $"코드 {requestedCode} 방으로 들어가는 중...";
        SetInteractable(false);
        CodeJoinRequested?.Invoke(requestedCode);
    }

    /// <summary>
    /// 불러온 목록에서 같은 방을 찾습니다. 코드 조회는 방 번호만 주므로, 제목·정원이
    /// 들어 있는 목록 쪽이 있으면 그걸 씁니다.
    /// </summary>
    /// <summary>이미 불러온 목록에 같은 코드의 방이 있으면 서버에 다시 물을 이유가 없습니다.</summary>
    public bool TryGetLoadedRoomByCode(uint roomCode, out RoomSummary room)
    {
        foreach (RoomSummary candidate in _allRooms)
        {
            if (candidate == null || candidate.RoomCode != roomCode) continue;
            room = candidate;
            return true;
        }

        room = null;
        return false;
    }

    public bool TryGetLoadedRoom(ulong roomIdentifier, out RoomSummary room)
    {
        foreach (RoomSummary candidate in _allRooms)
        {
            if (candidate == null || candidate.RoomIdentifier != roomIdentifier) continue;
            room = candidate;
            return true;
        }

        room = null;
        return false;
    }

    /// <summary>
    /// 방 코드는 6자리입니다(<see cref="RoomCodes"/>). 그 범위 밖의 숫자는 방 번호일 수는
    /// 있지만, 방 번호로는 입장시키지 않으므로 여기서 걸러냅니다.
    /// </summary>
    private static bool TryParseRoomCode(string query, out uint roomCode)
    {
        roomCode = 0;
        string trimmed = (query ?? string.Empty).Trim();
        return uint.TryParse(trimmed, out roomCode) && RoomCodes.IsValid(roomCode);
    }
    private void OnRowJoinRequested(RoomSummary room) => JoinRequested?.Invoke(room);

    private void RenderRooms()
    {
        ClearRows();

        foreach (RoomSummary room in _allRooms)
        {
            if (room == null)
                continue;

            UI_StartRoomRow row = Instantiate(_roomRowPrefab, _roomContent, false);
            row.gameObject.SetActive(true);
            // 방 목록은 새로 고칠 때마다 다시 찍습니다. UIBase 의 훑기 뒤입니다.
            UIClickSfx.Attach(row.gameObject);
            row.SetRoom(room);
            row.JoinRequested += OnRowJoinRequested;
            _rows.Add(row);
        }

        _roomCountLabel.text = _rows.Count == 0
            ? "현재 표시할 방이 없습니다."
            : string.Empty;

        SetInteractable(true);
        ResetScrollToTop();
    }

    /// <summary>기존 SearchButton 바인딩은 유지하되 화면에는 코드 입장 버튼으로 표시합니다.</summary>
    public static void ApplyCodeJoinButtonPresentation(Button button)
    {
        RectTransform buttonRect = button.GetComponent<RectTransform>();
        buttonRect.anchorMin = new Vector2(0.88f, 0.81f);
        buttonRect.anchorMax = new Vector2(0.995f, 0.92f);
        buttonRect.anchoredPosition = Vector2.zero;
        buttonRect.sizeDelta = Vector2.zero;

        Transform icon = button.transform.Find("SearchButtonIcon");
        if (icon != null) icon.gameObject.SetActive(false);

        Transform existing = button.transform.Find("CodeJoinLabel");
        TextMeshProUGUI label = existing != null
            ? existing.GetComponent<TextMeshProUGUI>()
            : new GameObject("CodeJoinLabel", typeof(RectTransform), typeof(TextMeshProUGUI))
                .GetComponent<TextMeshProUGUI>();
        label.transform.SetParent(button.transform, false);
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.offsetMin = new Vector2(6f, 4f);
        label.rectTransform.offsetMax = new Vector2(-6f, -4f);
        label.text = "입장";
        label.alignment = TextAlignmentOptions.Center;
        label.fontSize = 30f;
        label.enableAutoSizing = true;
        label.fontSizeMin = 18f;
        label.fontSizeMax = 30f;
        label.color = new Color32(0x3A, 0x2A, 0x1A, 0xFF);
        label.raycastTarget = false;
        RoomBrowserFonts.TryApply(label);
    }

    private void ResetScrollToTop()
    {
        ApplyScrollTop();

        // ContentSizeFitter와 VerticalLayoutGroup은 행 생성 다음 프레임에 최종 높이를
        // 확정합니다. 즉시 한 번만 맞추면 6개 fixture에서 맨 아래 5행으로 튈 수 있습니다.
        if (isActiveAndEnabled)
        {
            if (_scrollResetRoutine != null)
                StopCoroutine(_scrollResetRoutine);
            _scrollResetRoutine = StartCoroutine(ResetScrollToTopNextFrame());
        }
    }

    private IEnumerator ResetScrollToTopNextFrame()
    {
        yield return null;
        ApplyScrollTop();
        _scrollResetRoutine = null;
    }

    private void ApplyScrollTop()
    {
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(_roomContent);
        _roomContent.anchoredPosition = Vector2.zero;
        _roomScrollView.StopMovement();
        _roomScrollView.verticalNormalizedPosition = 1f;
    }

    private void ClearRows()
    {
        foreach (UI_StartRoomRow row in _rows)
        {
            if (row == null)
                continue;

            row.JoinRequested -= OnRowJoinRequested;
            Destroy(row.gameObject);
        }

        _rows.Clear();
    }

    private void OnDestroy()
    {
        if (_refreshButton != null)
            _refreshButton.onClick.RemoveListener(OnRefreshClicked);
        if (_searchButton != null)
            _searchButton.onClick.RemoveListener(SubmitCodeJoin);
        if (_backButton != null)
            _backButton.onClick.RemoveListener(OnBackClicked);
        if (_roomCodeInput != null)
            _roomCodeInput.onSubmit.RemoveListener(OnRoomCodeSubmitted);

        ClearRows();
    }
}
