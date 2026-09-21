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
    /// 글씨가 괘선 사이에 떠 보이지 않습니다 — 예전에는 행이 86 높이로 늘어나 줄마다 괘선과
    /// 어긋난 자리에 섰고, 행 사이로 빈 괘선이 끼어 목록이 두 겹으로 읽혔습니다.
    /// </summary>
    private const float DetailsTop = 100f;
    private const float TitleHeight = 44f;
    private const float DetailsHeight = 28f;
    private const float HeaderRuleY = 218.7f;
    private const float RulePitch = 61.7f;
    private const float PlayerRowSpacing = 0f;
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
    private TextMeshProUGUI _playersHeader;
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

        int readyPlayers = 0;
        for (int i = 0; i < room.Players.Count; i++)
            if (room.Players[i].Id == room.HostPlayerId || room.Players[i].IsReady) readyPlayers++;

        // 방 ID는 뺐습니다. 들어오는 데 쓰는 것은 오른쪽 위의 방 코드이고, 내부 번호는
        // 플레이어가 쓸 곳이 없습니다. 제목 아래 한 줄에 상태만 가운뎃점으로 이어 씁니다.
        // "공개  공개"처럼 이름표와 값이 같은 말로 붙어 읽히던 것도 "공개방"으로 풀었습니다.
        // 이 글상자들은 서식 태그가 꺼져 있어 제목과 상태를 한 상자에 섞지 않고 나눴습니다.
        _details.text =
            $"{StateText(room.State)}  ·  준비 {readyPlayers}/{room.PlayerCount}  ·  " +
            $"{room.MaxDay}라운드  ·  {(room.IsPrivate ? "비공개방" : "공개방")}";
        if (_playersHeader != null)
            _playersHeader.text = $"참가자 {room.PlayerCount}/{room.MaximumPlayers}";

        LayoutElement playersLayout = _playersRoot.GetComponent<LayoutElement>();
        if (playersLayout != null)
            playersLayout.preferredHeight = room.MaximumPlayers * UI_WaitingRoomPlayerRow.PreferredHeight
                + Mathf.Max(0, room.MaximumPlayers - 1) * PlayerRowSpacing;
        _toggleSummary =
            $"{_title.text}  ·  {room.PlayerCount}/{room.MaximumPlayers}명  ·  준비 {readyPlayers}/{room.PlayerCount}";
        RefreshToggleLabel();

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

    private void RefreshToggleLabel()
    {
        if (_toggleLabel != null)
            _toggleLabel.text = $"[Tab]  {_toggleSummary}";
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

        // 펼친 동안에는 접힌 바(제목이 있는 쪽)가 숨으므로 패널 맨 위에 제목을 다시 씁니다.
        _title.gameObject.SetActive(true);
        _title.fontSize = 27f;
        _title.fontStyle = FontStyles.Bold;
        _title.color = WoodInk;
        _title.alignment = TextAlignmentOptions.Bottom;
        _title.overflowMode = TextOverflowModes.Ellipsis;
        SetPreferredHeight(_title, TitleHeight);
        _toggleLabel.fontSize = 27f;
        _toggleLabel.fontStyle = FontStyles.Bold;
        _toggleLabel.alignment = TextAlignmentOptions.Center;
        _toggleLabel.overflowMode = TextOverflowModes.Ellipsis;
        // 제목은 첫 괘선(143) 위에, 상태 한 줄은 둘째 괘선(169) 위에 앉습니다.
        _details.fontSize = 20f;
        _details.fontStyle = FontStyles.Normal;
        _details.color = WoodInkDim;
        _details.alignment = TextAlignmentOptions.Bottom;
        _details.overflowMode = TextOverflowModes.Ellipsis;
        _status.fontSize = 22f;
        _status.fontStyle = FontStyles.Bold;
        _status.color = StatusAccent;
        _status.alignment = TextAlignmentOptions.Bottom;
        SetPreferredHeight(_details, DetailsHeight);
        SetPreferredHeight(_status, RulePitch - 8f);

        // 머리말은 목록의 열 이름입니다. 행의 상태·캐릭터 칸과 같은 x에 이름을 달아 두지
        // 않으면 "방장", "돼지"가 무엇을 뜻하는지 알 수 없었습니다.
        Transform playersHeader = _playersRoot.parent.Find("PlayersHeaderLabel");
        if (playersHeader != null)
        {
            _playersHeader = playersHeader.GetComponent<TextMeshProUGUI>();
            if (_playersHeader != null)
            {
                StyleHeader(_playersHeader, TextAlignmentOptions.BottomLeft);
                _playersHeader.margin = new Vector4(UI_WaitingRoomPlayerRow.HorizontalPadding, 0f, 0f, 6f);
                CreateColumnHeading(playersHeader, "상태", UI_WaitingRoomPlayerRow.RoleColumnLeft,
                    UI_WaitingRoomPlayerRow.RoleColumnWidth);
                CreateColumnHeading(playersHeader, "캐릭터", UI_WaitingRoomPlayerRow.SkinColumnLeft,
                    UI_WaitingRoomPlayerRow.SkinColumnWidth);
            }
            SetPreferredHeight(playersHeader, HeaderRuleY - DetailsTop - TitleHeight - DetailsHeight);
        }

        VerticalLayoutGroup playersLayout = _playersRoot.GetComponent<VerticalLayoutGroup>();
        if (playersLayout != null)
        {
            playersLayout.padding = new RectOffset(0, 0, 0, 0);
            playersLayout.spacing = PlayerRowSpacing;
        }

        // 행 묶음이 남는 높이를 다 먹으면 행이 늘어나고 상태 줄이 패널 바닥으로 밀립니다.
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
        // 글자는 고리와 괘선 사이에만 놓습니다. 그림에서 고리는 패널 좌표 41~86,
        // 괘선은 94 에 있습니다 - 그 바깥으로 나가면 글씨가 쇠고리나 밑줄에 겹칩니다.
        captionRect.anchoredPosition = new Vector2(100f, -62f);
        captionRect.sizeDelta = new Vector2(60f, 28f);
        // 기울기를 뺐습니다. 10.6도는 매달린 나무 간판이 비스듬해서 거기 맞춘 것이었는데,
        // 반듯한 노트 띠에서는 글씨만 혼자 기울어 보입니다.
        caption.text = "방 코드";
        caption.alignment = TextAlignmentOptions.MidlineLeft;
        caption.color = WoodInkDim;

        GameObject labelObject = new GameObject(
            "RoomCodeLabel", typeof(RectTransform), typeof(CanvasRenderer),
            typeof(TextMeshProUGUI));
        labelObject.layer = gameObject.layer;
        RectTransform labelRect = labelObject.GetComponent<RectTransform>();
        labelRect.SetParent(panelRect, false);
        labelRect.anchorMin = labelRect.anchorMax = new Vector2(0f, 1f);
        labelRect.pivot = new Vector2(0f, .5f);
        labelRect.anchoredPosition = new Vector2(166f, -62f);
        labelRect.sizeDelta = new Vector2(116f, 40f);

        _roomCodeLabel = labelObject.GetComponent<TextMeshProUGUI>();
        _roomCodeLabel.font = _details.font;
        _roomCodeLabel.fontSharedMaterial = _details.fontSharedMaterial;
        _roomCodeLabel.fontSize = 30f;
        _roomCodeLabel.fontStyle = FontStyles.Bold;
        _roomCodeLabel.alignment = TextAlignmentOptions.Center;
        _roomCodeLabel.color = WoodInk;
        _roomCodeLabel.characterSpacing = 2f;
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

    private static void StyleHeader(TextMeshProUGUI label, TextAlignmentOptions alignment)
    {
        label.fontSize = 19f;
        label.fontStyle = FontStyles.Bold;
        label.color = WoodInkDim;
        label.alignment = alignment;
        label.raycastTarget = false;
    }

    /// <summary>행의 칸과 같은 x·폭으로 머리말 줄에 열 이름을 붙입니다.</summary>
    private void CreateColumnHeading(Transform header, string text, float left, float width)
    {
        TextMeshProUGUI label = CreateRoomCodeText(header, text + "Heading", 19f, FontStyles.Bold);
        StyleHeader(label, TextAlignmentOptions.Bottom);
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
    private static string StateText(RoomState state) => state switch
    { RoomState.Waiting => "대기 중", RoomState.Loading => "로딩 중", RoomState.Playing => "게임 중", RoomState.Finished => "종료", _ => state.ToString() };
}
