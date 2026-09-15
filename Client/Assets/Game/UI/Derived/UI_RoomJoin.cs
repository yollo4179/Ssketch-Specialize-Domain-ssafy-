using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 방 코드 검색 판정입니다. 서버가 6자리 코드를 내려 주므로 코드는 <b>정확히 일치</b>할
/// 때만 맞다고 봅니다. 숫자가 아닌 입력은 방 제목에서 찾습니다.
/// </summary>
public static class RoomCodeFilter
{
    public static bool Match(RoomSummary room, string query)
    {
        if (room == null)
            return false;

        string trimmed = (query ?? string.Empty).Trim();
        if (trimmed.Length == 0)
            return true;

        if (uint.TryParse(trimmed, out uint code) && RoomCodes.IsValid(code))
            return room.RoomCode == code;

        return !string.IsNullOrEmpty(room.RoomTitle) &&
            room.RoomTitle.IndexOf(trimmed, StringComparison.OrdinalIgnoreCase) >= 0;
    }
}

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

    /// <summary>마지막으로 서버에서 받은 목록입니다. 검색은 이것을 걸러서 합니다.</summary>
    private readonly List<RoomSummary> _allRooms = new List<RoomSummary>();

    private Button _refreshButton;
    private Button _searchButton;
    private Button _backButton;
    private TextMeshProUGUI _roomCountLabel;
    private TMP_InputField _roomCodeInput;
    private RectTransform _roomContent;
    private ScrollRect _roomScrollView;
    private Coroutine _scrollResetRoutine;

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
    public event Action<uint> CodeSearchRequested;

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
        if (_scrollResetRoutine != null)
        {
            StopCoroutine(_scrollResetRoutine);
            _scrollResetRoutine = null;
        }
        ClearRows();
        _allRooms.Clear();
        _roomCodeInput.text = string.Empty;
    }

    /// <summary>서버에서 받은 목록을 보관하고, 지금 검색어에 맞는 것만 그립니다.</summary>
    public void ShowRooms(IReadOnlyList<RoomSummary> rooms)
    {
        _allRooms.Clear();
        if (rooms != null)
        {
            for (int i = 0; i < rooms.Count; i++)
                _allRooms.Add(rooms[i]);
        }

        RenderFiltered();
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
        _searchButton.onClick.AddListener(SubmitQuery);
        _backButton.onClick.AddListener(OnBackClicked);

        // Enter로도 검색합니다(디자인 킷 §4).
        _roomCodeInput.onSubmit.AddListener(OnRoomCodeSubmitted);
    }

    /// <summary>새로고침은 검색어를 지우지 않습니다. 목록만 다시 받습니다.</summary>
    private void OnRefreshClicked() => RefreshRequested?.Invoke();
    private void OnBackClicked() => BackRequested?.Invoke();
    private void OnRoomCodeSubmitted(string _) => SubmitQuery();

    /// <summary>
    /// 사람이 검색을 누르거나 Enter를 쳤습니다. <b>여기서만</b> 코드 입장을 시작합니다.
    /// </summary>
    /// <remarks>
    /// 그리기(<see cref="RenderFiltered"/>)와 <b>나눠 두는 것이 핵심</b>입니다. 예전에는
    /// 한 메서드가 둘 다 했는데, 목록을 다시 받을 때마다 부르는 <see cref="ShowRooms"/>가
    /// 그 메서드를 부르기 때문에 <b>새로고침이 입장을 다시 걸었습니다.</b>
    ///
    /// 그 결과가 잠긴 화면이었습니다. 새로고침이 도는 동안에는 MainMenuEntryPoint의
    /// 조회 토큰이 아직 살아 있어서, 다시 걸린 코드 입장이 "이미 뭔가 하는 중"으로
    /// 걸러져 아무 요청도 나가지 않습니다. 그런데 화면은 이미 "들어가는 중..."으로
    /// 바뀌고 버튼이 전부 꺼진 뒤라, 되돌리는 쪽이 없어 <b>뒤로 가기까지 막힙니다.</b>
    ///
    /// 동작으로 봐도 새로고침은 목록을 다시 받는 일이지 입장이 아닙니다.
    /// </remarks>
    private void SubmitQuery()
    {
        if (!TryParseRoomCode(_roomCodeInput.text, out uint requestedCode))
        {
            RenderFiltered();
            return;
        }

        _roomCountLabel.text = $"코드 {requestedCode} 방으로 들어가는 중...";
        SetInteractable(false);
        CodeSearchRequested?.Invoke(requestedCode);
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

    private void RenderFiltered()
    {
        ClearRows();

        string query = _roomCodeInput.text;

        // 여기서는 그리기만 합니다. 6자리 코드를 넣어 둔 채 목록을 다시 받아도 그냥
        // 그 코드로 걸러 보여 주고, 입장은 사람이 검색/Enter 를 눌렀을 때
        // (SubmitQuery) 시작합니다 — 새로고침이 입장을 다시 걸면 화면이 잠깁니다.
        bool hasQuery = !string.IsNullOrWhiteSpace(query);
        int matched = 0;

        foreach (RoomSummary room in _allRooms)
        {
            if (!RoomCodeFilter.Match(room, query))
                continue;

            UI_StartRoomRow row = Instantiate(_roomRowPrefab, _roomContent, false);
            row.gameObject.SetActive(true);
            row.SetRoom(room);
            row.JoinRequested += OnRowJoinRequested;
            _rows.Add(row);
            ++matched;
        }

        if (matched == 0)
        {
            // 코드를 넣은 사람에게 "제목에서 못 찾았다"고 답하면 엉뚱합니다. 목록에
            // 없는 방일 뿐이고, 비공개 방이면 원래 목록에 안 뜹니다 — 검색을 누르면
            // 서버에 직접 물어봅니다.
            if (TryParseRoomCode(query, out uint pendingCode))
                _roomCountLabel.text = $"코드 {pendingCode} 인 방이 목록에 없습니다. 검색을 누르면 바로 들어갑니다.";
            else
                _roomCountLabel.text = hasQuery
                    ? "제목에서 찾지 못했습니다. 바로 들어가려면 6자리 방 코드를 넣어 주세요."
                    : "현재 참가 가능한 방이 없습니다.";
        }
        else
        {
            // 기준 시안은 정상 목록에서 별도 개수 문구를 두지 않습니다. 이 자리는
            // 로딩·빈 목록·검색 실패·오류 안내에만 사용합니다.
            _roomCountLabel.text = string.Empty;
        }

        SetInteractable(true);
        ResetScrollToTop();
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
            _searchButton.onClick.RemoveListener(SubmitQuery);
        if (_backButton != null)
            _backButton.onClick.RemoveListener(OnBackClicked);
        if (_roomCodeInput != null)
            _roomCodeInput.onSubmit.RemoveListener(OnRoomCodeSubmitted);

        ClearRows();
    }
}
