using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class UI_WaitingRoom : MonoBehaviour
{
    /// <summary>
    /// 펼친 목록 배경(<see cref="PlayerListTexturePath"/>)의 괘선 위치입니다. 패널 위에서부터의
    /// 거리이고, 그림(658×804)을 패널 높이 695로 늘린 값입니다. 행과 머리말을 이 줄에 앉혀야
    /// 글씨가 괘선 사이에 떠 보이지 않습니다 — 예전에는 목록이 남는 높이를 다 먹어 행이 86
    /// 높이로 늘어났고, 줄마다 괘선과 어긋난 자리에 섰습니다.
    /// </summary>
    private const float DetailsTop = 100f;
    private const float DetailsHeight = 72f;
    private const float HeaderRuleY = 218.7f;
    private const float RulePitch = 61.7f;
    private const float PlayerRowSpacing = 0f;

    /// <summary>참가자 목록 안쪽 여백입니다.</summary>
    private const int PlayersListPadding = 4;
    private const float PanelTransitionDuration = .14f;
    private const float PanelTransitionOffset = 72f;
    /// <remarks>
    /// 대기방의 시각 언어는 <b>나선 제본 노트</b>입니다 - 접힌 바도(
    /// <see cref="PlayerListCollapsedTexturePath"/>) 펼친 목록도(
    /// <see cref="PlayerListTexturePath"/>) 같은 노트입니다. 방 코드만 밧줄에 매단 나무
    /// 간판이라 혼자 떠 있었습니다.
    ///
    /// 그래서 <b>접힌 바를 잘라 만든 같은 띠</b>를 씁니다. 종이결·테두리·고리·괘선이
    /// 전부 같은 그림에서 나왔으므로 두 띠가 같은 노트의 두 쪽으로 읽힙니다. 고리는
    /// 같은 간격으로 둘만 남기고, 폭을 줄이면서 접힌 바의 ▼ 자리는 뺐습니다 - 여기서는
    /// 펼칠 것이 없어서 화살표가 있으면 누르라는 뜻이 되어 버립니다.
    /// </remarks>
    private const string RoomCodeBackgroundTexturePath =
        "Art/UI/Extra/room-code-strip";
    private const string PlayerListTexturePath =
        "Art/UI/Extra/player-list";
    private const string PlayerListCollapsedTexturePath =
        "Art/UI/Extra/player-list-collapsed";
    private static readonly Color WoodInk = new Color32(58, 42, 26, 255);
    private static readonly Color WoodInkDim = new Color32(92, 72, 51, 255);
    private static readonly Color StatusAccent = new Color32(238, 52, 0, 255);

    [SerializeField] private TextMeshProUGUI _title;
    [SerializeField] private TextMeshProUGUI _details;
    [SerializeField] private TextMeshProUGUI _status;
    [SerializeField] private RectTransform _playersRoot;
    [SerializeField] private Button _leaveButton;
    [SerializeField] private UI_WaitingRoomPlayerRow _playerRowPrefab;
    [SerializeField] private GameObject _contentRoot;
    [SerializeField] private Button _toggleButton;
    private readonly List<UI_WaitingRoomPlayerRow> _rows = new List<UI_WaitingRoomPlayerRow>();
    private CharacterSkinCatalog _skinCatalog;
    private uint _localSkinId;
    private bool _canChangeLocalSkin;
    private TextMeshProUGUI _toggleLabel;

    /// <summary>"참가자" 머리글입니다. 인원 수를 여기에 붙입니다.</summary>
    private TextMeshProUGUI _playersHeaderLabel;
    private GameObject _roomCodePanel;
    private TextMeshProUGUI _roomCodeLabel;
    private string _toggleSummary = "대기방";
    private bool _expanded;
    private bool _canRequestGameStart;
    private RectTransform _contentRect;
    private RectTransform _toggleRect;
    private CanvasGroup _contentCanvasGroup;
    private CanvasGroup _toggleCanvasGroup;
    private Vector2 _contentRestPosition;
    private Vector2 _toggleRestPosition;
    private Coroutine _panelTransition;

    public event Action CommandRequested;
    public event Action<ulong> KickRequested;
    public event Action<uint> SkinChangeRequested;
    public bool IsPlayerListExpanded => _expanded;

    private void Awake()
    {
        if (_title == null || _details == null || _status == null || _playersRoot == null ||
            _leaveButton == null || _playerRowPrefab == null ||
            _contentRoot == null || _toggleButton == null)
            throw new InvalidOperationException("UI_WaitingRoom Prefab의 UI 참조를 확인해 주세요.");

        _toggleLabel = _toggleButton.GetComponentInChildren<TextMeshProUGUI>(true);
        if (_toggleLabel == null)
            throw new InvalidOperationException("대기방 드롭다운 버튼에 Label을 연결해 주세요.");

        CreateRoomCodeLabel();
        ApplyCompactLayout();
        ApplyNotebookStyle();
        InitializePanelTransition();
        // 방 나가기는 ESC 공통 메뉴에서 처리하므로 기존 Actions 영역은 표시하지 않습니다.
        _leaveButton.transform.parent.gameObject.SetActive(false);
        // 플레이어 목록은 마우스 클릭 대신 WaitingRoomEntryPoint의 Tab 입력으로 엽니다.
        SetExpanded(false, false);
    }

    /// <summary>스킨 번호를 캐릭터 이름으로 보여 주기 위해 표를 받습니다.</summary>
    public void ConfigureSkins(CharacterSkinCatalog skinCatalog) => _skinCatalog = skinCatalog;

    public void Render(RoomSnapshot room, ulong localPlayerId, bool busy)
    {
        ClearRows();
        if (room == null)
        {
            _canChangeLocalSkin = false;
            _canRequestGameStart = false;
            _roomCodePanel.SetActive(false);
            _title.text = "방 정보가 없습니다"; _details.text = "대기실 정보를 불러올 수 없습니다.";
            _toggleSummary = "대기방 정보 없음";
            RefreshToggleLabel();
            _leaveButton.interactable = false; return;
        }
        bool localIsHost = room.HostPlayerId == localPlayerId;
        RoomPlayer me = Find(room, localPlayerId);
        bool hasRoomCode = RoomCodes.IsValid(room.RoomCode);
        _roomCodePanel.SetActive(hasRoomCode);
        _roomCodeLabel.text = hasRoomCode
            ? RoomCodes.ToDisplayString(room.RoomCode)
            : string.Empty;
        _canChangeLocalSkin = !busy && me != null;
        if (me != null) _localSkinId = me.SkinId;
        _title.text = string.IsNullOrWhiteSpace(room.Title) ? "제목 없는 방" : room.Title;
        _details.text =
            $"방 제목 : {Shorten(_title.text, DetailsTitleLimit)}\n" +
            $"총 라운드 : {room.MaxDay}     공개 여부 : {(room.IsPrivate ? "비공개" : "공개")}";

        LayoutElement playersLayout = _playersRoot.GetComponent<LayoutElement>();
        if (playersLayout != null)
            playersLayout.preferredHeight = room.MaximumPlayers * UI_WaitingRoomPlayerRow.PreferredHeight
                + Mathf.Max(0, room.MaximumPlayers - 1) * PlayerRowSpacing;

        int readyPlayers = 0;
        for (int i = 0; i < room.Players.Count; i++)
            if (room.Players[i].Id == room.HostPlayerId || room.Players[i].IsReady) readyPlayers++;
        // 인원·준비 수는 접은 상태에서 유일하게 보이는 정보라 <b>반드시</b> 남겨야 합니다.
        // 제목을 그 뒤에 맞춰 줄입니다.
        string summarySuffix =
            $"  ·  {room.PlayerCount}/{room.MaximumPlayers}명  ·  준비 {readyPlayers}/{room.PlayerCount}";
        _toggleSummary = FitTitle(_toggleLabel, _title.text, summarySuffix) + summarySuffix;
        RefreshToggleLabel();

        if (_playersHeaderLabel != null)
            _playersHeaderLabel.text = $"참가자  ({room.PlayerCount}/{room.MaximumPlayers})";

        for (int i = 0; i < room.MaximumPlayers; i++)
        {
            UI_WaitingRoomPlayerRow row = Instantiate(_playerRowPrefab, _playersRoot, false);
            row.StretchToParentWidth();
            // 사람이 드나들 때마다 행을 다시 찍습니다(내보내기 버튼이 행 안에 있습니다).
            UIClickSfx.Attach(row.gameObject);
            row.KickRequested += OnKickRequested;
            row.Render(i < room.Players.Count ? room.Players[i] : null, i + 1,
                room.HostPlayerId, localPlayerId, localIsHost, busy, _skinCatalog);
            _rows.Add(row);
        }
        bool waiting = room.State == RoomState.Waiting;
        _canRequestGameStart = !busy && waiting && localIsHost && room.AreAllGuestsReady;
        _leaveButton.interactable = !busy;
    }

    public void ShowStatus(string message, bool isError = false)
    {
        _status.text = message ?? string.Empty;
        _status.color = StatusAccent;
    }

    /// <summary>
    /// 현재 명단에서 로컬 플레이어의 기존 좌/우 스킨 버튼 동작을 그대로 실행합니다.
    /// SkinChangePad는 스킨 번호를 직접 계산하지 않고 이 진입점만 호출합니다.
    /// </summary>
    public bool TryRequestLocalSkinStep(int direction)
    {
        if (!_canChangeLocalSkin || direction == 0) return false;

        uint next;
        if (_skinCatalog != null && _skinCatalog.Count > 0)
            next = _skinCatalog.Step(_localSkinId, direction);
        else if (direction < 0 && _localSkinId > 0)
            next = _localSkinId - 1;
        else if (direction > 0 && _localSkinId < uint.MaxValue)
            next = _localSkinId + 1;
        else
            return false;

        SkinChangeRequested?.Invoke(next);
        return true;
    }

    /// <summary>StartPad의 E 입력을 기존 게임 시작 명령 이벤트로 전달합니다.</summary>
    public bool TryRequestGameStart()
    {
        if (!_canRequestGameStart) return false;
        OnCommand();
        return true;
    }

    /// <summary>Tab 단축키가 현재 플레이어 목록을 펼치거나 접습니다.</summary>
    public void TogglePlayerList() => SetExpanded(!_expanded);

    /// <summary>플레이어 목록이 열려 있으면 닫고 처리 여부를 반환합니다.</summary>
    public bool ClosePlayerList()
    {
        if (!_expanded) return false;
        SetExpanded(false);
        return true;
    }

    private void ClearRows()
    {
        for (int i = 0; i < _rows.Count; i++)
        {
            UI_WaitingRoomPlayerRow row = _rows[i]; if (row == null) continue;
            row.KickRequested -= OnKickRequested;
            Destroy(row.gameObject);
        }
        _rows.Clear();
    }
    private void OnCommand() => CommandRequested?.Invoke();
    private void OnKickRequested(ulong id) => KickRequested?.Invoke(id);
    private void SetExpanded(bool expanded, bool animate = true)
    {
        if (_panelTransition != null)
        {
            StopCoroutine(_panelTransition);
            _panelTransition = null;
        }

        _expanded = expanded;
        RefreshToggleLabel();

        if (!animate || !isActiveAndEnabled)
        {
            ApplyPanelStateImmediately(expanded);
            return;
        }

        _panelTransition = StartCoroutine(AnimatePanelTransition(expanded));
    }

    /// <summary>접은 막대에 쓰는 제목 길이 상한입니다.</summary>
    private const int SummaryTitleLimit = 12;

    /// <summary>펼친 방 정보에 쓰는 제목 길이 상한입니다.</summary>
    private const int DetailsTitleLimit = 12;

    /// <summary>방 정보를 왼쪽에서 얼마나 들여 쓸지입니다. 종이 왼쪽 위 장식(잎사귀·
    /// 테이프)을 피하는 값이라, 배경 그림이 바뀌면 여기를 같이 맞춰야 합니다.</summary>
    private const float DetailsLeftInset = 96f;

    /// <summary>
    /// 글자 수로 잘라 말줄임표를 붙입니다.
    /// </summary>
    /// <remarks>
    /// TMP 의 자동 말줄임(Overflow.Ellipsis)을 쓰지 않는 이유는, 여기서는 <b>한 줄 안의
    /// 일부만</b> 잘라야 하기 때문입니다. 줄 전체에 걸면 제목 뒤에 붙는 인원·준비 수까지
    /// 함께 잘려 나갑니다 — 정작 지켜야 할 쪽이 사라집니다.
    ///
    /// 폭이 아니라 글자 수로 재는 것은 한글·영문·숫자가 섞여도 결과가 예측 가능해서입니다.
    /// 폭으로 맞추려면 글꼴과 해상도까지 따라다녀야 합니다.
    /// </remarks>
    /// <summary>
    /// 뒤에 붙는 글(<paramref name="suffix"/>)이 <b>잘리지 않도록</b> 제목을 줄입니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 글자 수가 아니라 <b>실제로 그려지는 폭</b>으로 잽니다. 한글은 27pt 에서 한 자가
    /// 알파벳 두 자에 가깝기 때문에, 글자 수로 상한을 두면 한글 제목에서는 넘치고
    /// 알파벳 제목에서는 쓸데없이 일찍 잘립니다.
    /// </para>
    /// <para>
    /// TMP 의 자동 말줄임에 맡길 수 없습니다. 그쪽은 <b>줄 끝</b>부터 자르므로, 정작
    /// 남겨야 할 인원·준비 수가 먼저 사라집니다 — 지금 증상이 바로 그것입니다.
    /// </para>
    /// </remarks>
    private static string FitTitle(TextMeshProUGUI label, string title, string suffix)
    {
        if (label == null || string.IsNullOrEmpty(title)) return title;

        float available = label.rectTransform.rect.width;
        if (available <= 1f) return Shorten(title, SummaryTitleLimit);   // 레이아웃 전

        if (label.GetPreferredValues(title + suffix).x <= available) return title;

        for (int length = title.Length - 1; length >= 1; length--)
        {
            string candidate = title.Substring(0, length) + "…";
            if (label.GetPreferredValues(candidate + suffix).x <= available) return candidate;
        }
        return "…";
    }

    private static string Shorten(string value, int limit)
    {
        if (string.IsNullOrEmpty(value) || value.Length <= limit) return value;
        return value.Substring(0, Mathf.Max(1, limit - 1)) + "…";
    }

    private void RefreshToggleLabel()
    {
        // [Tab] 안내를 빼서 제목에 쓸 폭을 그만큼 돌려줍니다. 여는 키는 오른쪽 ▼ 와
        // 상호작용 안내가 이미 알려 줍니다.
        if (_toggleLabel != null) _toggleLabel.text = _toggleSummary;
    }

    private void ApplyCompactLayout()
    {
        const float panelWidth = 620f;
        const float panelHeight = 695f;

        // 캐릭터가 가려지지 않도록 방 정보는 상단 드롭다운 아래의 작은 패널로 제한합니다.
        if (_contentRoot.transform is RectTransform contentRect)
        {
            contentRect.anchorMin = contentRect.anchorMax = new Vector2(.5f, 1f);
            contentRect.pivot = new Vector2(.5f, 1f);
            contentRect.anchoredPosition = new Vector2(0f, -12f);
            contentRect.sizeDelta = new Vector2(panelWidth, panelHeight);

            // 요소 사이 간격은 0으로 두고 각 요소의 높이로 괘선에 맞춥니다.
            VerticalLayoutGroup layout = _contentRoot.GetComponent<VerticalLayoutGroup>();
            if (layout != null)
            {
                layout.padding = new RectOffset(52, 52, (int)DetailsTop, 0);
                layout.spacing = 0f;
            }
        }

        if (_toggleButton.transform is RectTransform toggleRect)
        {
            toggleRect.anchorMin = toggleRect.anchorMax = new Vector2(.5f, 1f);
            toggleRect.pivot = new Vector2(.5f, 1f);
            toggleRect.anchoredPosition = new Vector2(0f, -12f);
            toggleRect.sizeDelta = new Vector2(560f, 103f);
        }

        // 방 제목은 드롭다운 헤더에 이미 표시하므로 펼친 패널에서는 중복 표시하지 않습니다.
        _title.gameObject.SetActive(false);
        _toggleLabel.fontSize = 27f;
        _toggleLabel.fontStyle = FontStyles.Bold;
        _toggleLabel.alignment = TextAlignmentOptions.Center;
        _toggleLabel.overflowMode = TextOverflowModes.Ellipsis;
        _details.fontSize = 23f;
        _details.fontStyle = FontStyles.Bold;
        _details.color = WoodInkDim;
        // 가운데 정렬을 쓰지 않습니다. 가운데에 맞추면 줄이 길어질 때 <b>양쪽으로</b>
        // 자라는데, 종이 왼쪽 위에는 잎사귀·테이프 장식이 그려져 있어 왼쪽으로 자란
        // 글자가 그 밑으로 들어갑니다. 왼쪽으로 맞추고 장식을 피할 만큼 들여쓰면
        // 줄은 오른쪽 빈 곳으로만 자랍니다 — 아래 "참가자" 목록과도 줄이 맞습니다.
        // 두 줄이 첫째·둘째 괘선(143, 169)에 하나씩 앉도록 아래 맞춤과 줄 간격을 씁니다.
        _details.alignment = TextAlignmentOptions.BottomLeft;
        _details.margin = new Vector4(DetailsLeftInset, 0f, 0f, 2f);
        _details.lineSpacing = DetailsLineSpacing;
        _status.fontSize = 22f;
        _status.fontStyle = FontStyles.Bold;
        _status.color = StatusAccent;
        _status.alignment = TextAlignmentOptions.Bottom;
        SetPreferredHeight(_details, DetailsHeight);
        SetPreferredHeight(_status, RulePitch - 8f);

        Transform playersHeader = _playersRoot.parent.Find("PlayersHeaderLabel");
        _playersHeaderLabel = playersHeader != null
            ? playersHeader.GetComponent<TextMeshProUGUI>() : null;
        if (playersHeader != null)
        {
            TextMeshProUGUI headerLabel = playersHeader.GetComponent<TextMeshProUGUI>();
            if (headerLabel != null)
            {
                headerLabel.fontSize = 24f;
                headerLabel.fontStyle = FontStyles.Bold;
                headerLabel.color = WoodInk;
                headerLabel.alignment = TextAlignmentOptions.BottomLeft;

                // 머리글은 콘텐츠 루트의 직계 자식이라 왼쪽 여백(52)에서 바로 시작하지만,
                // 이름은 목록 여백과 행 여백을 <b>두 번</b> 더 지나고서야 시작합니다.
                // 그 차이만큼 머리글을 들여써야 "참가자" 와 "1. …" 의 줄이 맞습니다.
                headerLabel.margin = new Vector4(
                    PlayersListPadding + UI_WaitingRoomPlayerRow.HorizontalPadding, 0f, 0f, 6f);

                // 오른쪽 칸 위에 열 이름을 답니다. 없으면 "방장", "돼지"가 무엇을 뜻하는지
                // 알 수 없습니다. x는 행의 칸 위치에 목록 여백만큼 더한 값입니다.
                CreateColumnHeading(playersHeader, "상태",
                    PlayersListPadding + UI_WaitingRoomPlayerRow.RoleColumnLeft,
                    UI_WaitingRoomPlayerRow.RoleColumnWidth);
                CreateColumnHeading(playersHeader, "캐릭터",
                    PlayersListPadding + UI_WaitingRoomPlayerRow.SkinColumnLeft,
                    UI_WaitingRoomPlayerRow.SkinColumnWidth);
            }
            // 머리말은 셋째 괘선(218.7)에 앉습니다.
            SetPreferredHeight(playersHeader, HeaderRuleY - DetailsTop - DetailsHeight);
        }

        VerticalLayoutGroup playersLayout = _playersRoot.GetComponent<VerticalLayoutGroup>();
        if (playersLayout != null)
        {
            // 위아래 여백을 두면 행이 괘선에서 밀려납니다. 좌우만 남깁니다.
            playersLayout.padding = new RectOffset(PlayersListPadding, PlayersListPadding, 0, 0);
            playersLayout.spacing = PlayerRowSpacing;
        }

        // 목록이 남는 높이를 다 먹으면 행이 늘어나고 상태 줄이 패널 바닥으로 밀립니다.
        LayoutElement playersRootLayout = _playersRoot.GetComponent<LayoutElement>();
        if (playersRootLayout != null) playersRootLayout.flexibleHeight = 0f;

    }

    private void InitializePanelTransition()
    {
        _contentRect = (RectTransform)_contentRoot.transform;
        _toggleRect = (RectTransform)_toggleButton.transform;
        _contentCanvasGroup = GetOrAddCanvasGroup(_contentRoot);
        _toggleCanvasGroup = GetOrAddCanvasGroup(_toggleButton.gameObject);
        _contentRestPosition = _contentRect.anchoredPosition;
        _toggleRestPosition = _toggleRect.anchoredPosition;
    }

    private IEnumerator AnimatePanelTransition(bool showExpanded)
    {
        RectTransform outgoingRect = showExpanded ? _toggleRect : _contentRect;
        CanvasGroup outgoingCanvas = showExpanded ? _toggleCanvasGroup : _contentCanvasGroup;
        GameObject outgoingObject = showExpanded ? _toggleButton.gameObject : _contentRoot;
        Vector2 outgoingRest = showExpanded ? _toggleRestPosition : _contentRestPosition;

        RectTransform incomingRect = showExpanded ? _contentRect : _toggleRect;
        CanvasGroup incomingCanvas = showExpanded ? _contentCanvasGroup : _toggleCanvasGroup;
        GameObject incomingObject = showExpanded ? _contentRoot : _toggleButton.gameObject;
        Vector2 incomingRest = showExpanded ? _contentRestPosition : _toggleRestPosition;
        Vector2 upwardOffset = Vector2.up * PanelTransitionOffset;

        incomingObject.SetActive(false);
        outgoingObject.SetActive(true);
        SetPanelVisual(outgoingRect, outgoingCanvas, outgoingRest, 1f, false);
        yield return AnimatePanel(
            outgoingRect,
            outgoingCanvas,
            outgoingRest,
            outgoingRest + upwardOffset,
            1f,
            0f);
        outgoingObject.SetActive(false);

        incomingObject.SetActive(true);
        SetPanelVisual(incomingRect, incomingCanvas, incomingRest + upwardOffset, 0f, false);
        yield return AnimatePanel(
            incomingRect,
            incomingCanvas,
            incomingRest + upwardOffset,
            incomingRest,
            0f,
            1f);
        SetPanelVisual(incomingRect, incomingCanvas, incomingRest, 1f, true);
        _panelTransition = null;
    }

    private static IEnumerator AnimatePanel(
        RectTransform rect,
        CanvasGroup canvasGroup,
        Vector2 from,
        Vector2 to,
        float fromAlpha,
        float toAlpha)
    {
        float elapsed = 0f;
        while (elapsed < PanelTransitionDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsed / PanelTransitionDuration);
            float eased = Mathf.SmoothStep(0f, 1f, progress);
            rect.anchoredPosition = Vector2.LerpUnclamped(from, to, eased);
            canvasGroup.alpha = Mathf.LerpUnclamped(fromAlpha, toAlpha, eased);
            yield return null;
        }

        rect.anchoredPosition = to;
        canvasGroup.alpha = toAlpha;
    }

    private void ApplyPanelStateImmediately(bool showExpanded)
    {
        _contentRoot.SetActive(showExpanded);
        _toggleButton.gameObject.SetActive(!showExpanded);
        SetPanelVisual(_contentRect, _contentCanvasGroup, _contentRestPosition,
            showExpanded ? 1f : 0f, showExpanded);
        SetPanelVisual(_toggleRect, _toggleCanvasGroup, _toggleRestPosition,
            showExpanded ? 0f : 1f, !showExpanded);
    }

    private static void SetPanelVisual(
        RectTransform rect,
        CanvasGroup canvasGroup,
        Vector2 position,
        float alpha,
        bool interactable)
    {
        rect.anchoredPosition = position;
        canvasGroup.alpha = alpha;
        canvasGroup.interactable = interactable;
        canvasGroup.blocksRaycasts = interactable;
    }

    private static CanvasGroup GetOrAddCanvasGroup(GameObject target)
    {
        CanvasGroup canvasGroup = target.GetComponent<CanvasGroup>();
        return canvasGroup != null ? canvasGroup : target.AddComponent<CanvasGroup>();
    }

    private void ApplyNotebookStyle()
    {
        Image contentImage = _contentRoot.GetComponent<Image>();
        if (contentImage != null) contentImage.color = Color.clear;
        RawImage notebookBackground = CreateTextureBackground(
            _contentRoot.transform,
            "PlayerListNotebookBackground",
            PlayerListTexturePath);
        RectTransform notebookRect = notebookBackground.rectTransform;
        notebookRect.offsetMin = new Vector2(-26f, notebookRect.offsetMin.y);
        notebookRect.offsetMax = new Vector2(15f, notebookRect.offsetMax.y);

        Image toggleImage = _toggleButton.GetComponent<Image>();
        if (toggleImage != null) toggleImage.color = Color.clear;
        RawImage collapsedBackground = CreateTextureBackground(
            _toggleButton.transform,
            "PlayerListCollapsedBackground",
            PlayerListCollapsedTexturePath);
        _toggleButton.targetGraphic = collapsedBackground;
        _toggleLabel.color = WoodInk;

        // 고리는 그림 높이의 45% 까지 내려옵니다(바 103 기준 y 46). 전에는 글상자 위가 18
        // 이라 27pt 글자가 y 48 부터 시작해 고리 끝에 바로 붙었습니다 - 가로로 겹친 게
        // 아니라 세로로 붙어 있던 것이라, 왼쪽 여백을 밀면 제목만 일찍 잘리고 붙는 건
        // 그대로입니다. 그래서 글상자를 고리 아래로 내립니다(위 48, 아래 5 → 중심 73).
        // 괘선이 95 에 있으므로 글자는 줄 위에 앉은 모양이 됩니다.
        //
        // 폭은 그대로 둡니다. 대신 가운데 정렬이라 짧은 요약은 바 한가운데 서고, 긴 제목
        // 만 왼쪽으로 번져 고리 아래까지 갑니다 - 그때도 세로가 비켜 있어 겹치지 않습니다.
        RectTransform labelRect = _toggleLabel.rectTransform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = new Vector2(58f, 5f);
        labelRect.offsetMax = new Vector2(-72f, -48f);
    }

    private RawImage CreateTextureBackground(Transform parent, string objectName, string resourcePath)
    {
        GameObject backgroundObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(RawImage),
            typeof(LayoutElement));
        backgroundObject.layer = gameObject.layer;
        backgroundObject.transform.SetParent(parent, false);
        backgroundObject.transform.SetAsFirstSibling();

        RectTransform rect = backgroundObject.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;

        RawImage image = backgroundObject.GetComponent<RawImage>();
        image.texture = Resources.Load<Texture2D>(resourcePath);
        image.color = Color.white;
        image.raycastTarget = false;

        LayoutElement layout = backgroundObject.GetComponent<LayoutElement>();
        layout.ignoreLayout = true;
        return image;
    }

    private void CreateRoomCodeLabel()
    {
        _roomCodePanel = new GameObject(
            "RoomCodePanel", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
        _roomCodePanel.layer = gameObject.layer;
        RectTransform panelRect = _roomCodePanel.GetComponent<RectTransform>();
        panelRect.SetParent(transform, false);
        panelRect.anchorMin = panelRect.anchorMax = new Vector2(1f, 1f);
        panelRect.pivot = new Vector2(1f, 1f);
        panelRect.anchoredPosition = new Vector2(-22f, -15f);
        // 접힌 바와 같은 높이(103)입니다. 둘이 화면 위쪽에 나란히 서므로 높이가 어긋나면
        // 같은 노트에서 나온 것으로 안 보입니다. 폭은 그림 비율(360x119)을 따라 311 입니다.
        panelRect.sizeDelta = new Vector2(311f, 103f);

        RawImage background = _roomCodePanel.GetComponent<RawImage>();
        background.texture = Resources.Load<Texture2D>(RoomCodeBackgroundTexturePath);
        background.uvRect = new Rect(0f, 0f, 1f, 1f);
        background.color = Color.white;
        background.raycastTarget = false;

        TextMeshProUGUI caption = CreateRoomCodeText(
            panelRect, "RoomCodeCaption", 19f, FontStyles.Normal);
        RectTransform captionRect = caption.rectTransform;
        captionRect.anchorMin = captionRect.anchorMax = new Vector2(0f, 1f);
        captionRect.pivot = new Vector2(0f, .5f);
        captionRect.anchoredPosition = new Vector2(55f, -62f);
        captionRect.sizeDelta = new Vector2(64f, 40f);
        // 기울기를 뺐습니다. 10.6도는 매달린 나무 간판이 비스듬해서 거기 맞춘 것이었는데,
        // 반듯한 노트 띠에서는 글씨만 혼자 기울어 보입니다.
        caption.text = "방 코드";
        caption.alignment = TextAlignmentOptions.MidlineLeft;
        caption.color = WoodInkDim;
        caption.textWrappingMode = TextWrappingModes.NoWrap;

        GameObject labelObject = new GameObject(
            "RoomCodeLabel", typeof(RectTransform), typeof(CanvasRenderer),
            typeof(TextMeshProUGUI));
        labelObject.layer = gameObject.layer;
        RectTransform labelRect = labelObject.GetComponent<RectTransform>();
        labelRect.SetParent(panelRect, false);
        labelRect.anchorMin = labelRect.anchorMax = new Vector2(0f, 1f);
        labelRect.pivot = new Vector2(0f, .5f);
        labelRect.anchoredPosition = new Vector2(125f, -62f);
        labelRect.sizeDelta = new Vector2(130f, 64f);

        _roomCodeLabel = labelObject.GetComponent<TextMeshProUGUI>();
        _roomCodeLabel.font = _details.font;
        _roomCodeLabel.fontSharedMaterial = _details.fontSharedMaterial;
        _roomCodeLabel.fontSize = 30f;
        _roomCodeLabel.enableAutoSizing = true;
        _roomCodeLabel.fontSizeMin = 24f;
        _roomCodeLabel.fontSizeMax = 30f;
        _roomCodeLabel.fontStyle = FontStyles.Bold;
        _roomCodeLabel.alignment = TextAlignmentOptions.Center;
        _roomCodeLabel.color = WoodInk;
        _roomCodeLabel.characterSpacing = 2f;
        _roomCodeLabel.textWrappingMode = TextWrappingModes.NoWrap;
        _roomCodeLabel.overflowMode = TextOverflowModes.Ellipsis;
        _roomCodeLabel.raycastTarget = false;
        _roomCodePanel.SetActive(false);
    }

    private TextMeshProUGUI CreateRoomCodeText(
        Transform parent,
        string objectName,
        float fontSize,
        FontStyles fontStyle)
    {
        GameObject textObject = new GameObject(
            objectName, typeof(RectTransform), typeof(CanvasRenderer),
            typeof(TextMeshProUGUI));
        textObject.layer = gameObject.layer;
        textObject.transform.SetParent(parent, false);
        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.font = _details.font;
        text.fontSharedMaterial = _details.fontSharedMaterial;
        text.fontSize = fontSize;
        text.fontStyle = fontStyle;
        text.raycastTarget = false;
        return text;
    }

    /// <summary>방 정보 두 줄의 간격입니다. 두 괘선(143, 169)의 거리에 맞춘 값입니다.</summary>
    private const float DetailsLineSpacing = -14f;

    /// <summary>행의 칸과 같은 x·폭으로 머리말 줄에 열 이름을 붙입니다.</summary>
    private void CreateColumnHeading(Transform header, string text, float left, float width)
    {
        TextMeshProUGUI label = CreateRoomCodeText(header, text + "Heading", 19f, FontStyles.Bold);
        label.color = WoodInkDim;
        label.alignment = TextAlignmentOptions.Bottom;
        label.margin = new Vector4(0f, 0f, 0f, 6f);
        label.text = text;
        RectTransform rect = label.rectTransform;
        rect.anchorMin = new Vector2(0f, 0f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, .5f);
        rect.anchoredPosition = new Vector2(left, 0f);
        rect.sizeDelta = new Vector2(width, 0f);
    }

    private static void SetPreferredHeight(Component component, float height)
    {
        LayoutElement element = component.GetComponent<LayoutElement>();
        if (element != null) element.preferredHeight = height;
    }
    private void OnDestroy()
    {
        if (_panelTransition != null) StopCoroutine(_panelTransition);
        ClearRows();
    }
    private static RoomPlayer Find(RoomSnapshot room, ulong id)
    { for (int i = 0; i < room.Players.Count; i++) if (room.Players[i].Id == id) return room.Players[i]; return null; }
}
