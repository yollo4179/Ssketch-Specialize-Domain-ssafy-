using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class UI_WaitingRoom : MonoBehaviour
{
    private const float PlayerRowSpacing = 6f;
    private const float PanelTransitionDuration = .14f;
    private const float PanelTransitionOffset = 72f;
    /// <remarks>
    /// 전에는 <c>Art/UI/Extra/room-code</c>(밧줄에 매단 나무 간판)였습니다. 그 그림만
    /// 화풍이 달랐습니다 - 같은 화면의 플레이어 목록(<see cref="PlayerListTexturePath"/>)과
    /// 인게임 HUD는 전부 연한 미색 종이에 얇은 선인데, 방 코드만 진한 갈색 목재에 쇠고리와
    /// 못이 박힌 반사실 채색이라 혼자 튀었습니다(테두리에 노란 매트 찌꺼기까지 남아 있습니다).
    /// `SETTINGS_UI.md` §2.3 의 "목재 자산 과다 사용" 지적과도 같은 줄기입니다.
    ///
    /// 새 그림을 그리는 대신 <b>이미 쓰고 있는</b> 압정 종이를 씁니다. 날짜 HUD의
    /// "오늘의 주제" 카드와 같은 판이라(<see cref="UI_DayStatus"/>) 화풍이 어긋날 수가
    /// 없고, 제목 한 줄 + 값 한 줄이라는 짜임도 방 코드와 똑같습니다.
    /// </remarks>
    private const string RoomCodeBackgroundTexturePath =
        "Art/UI/Extra/main-today-theme";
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
        _details.text = $"방 ID  {room.RoomId}     인원  {room.PlayerCount}/{room.MaximumPlayers}\n" +
            $"라운드  {room.MaxDay}     공개  {(room.IsPrivate ? "비공개" : "공개")}     " +
            $"상태  {StateText(room.State)}";

        LayoutElement playersLayout = _playersRoot.GetComponent<LayoutElement>();
        if (playersLayout != null)
            playersLayout.preferredHeight = room.MaximumPlayers * UI_WaitingRoomPlayerRow.PreferredHeight
                + Mathf.Max(0, room.MaximumPlayers - 1) * PlayerRowSpacing + 16f;

        int readyPlayers = 0;
        for (int i = 0; i < room.Players.Count; i++)
            if (room.Players[i].Id == room.HostPlayerId || room.Players[i].IsReady) readyPlayers++;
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

            VerticalLayoutGroup layout = _contentRoot.GetComponent<VerticalLayoutGroup>();
            if (layout != null)
            {
                layout.padding = new RectOffset(52, 52, 132, 42);
                layout.spacing = 4f;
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
        _toggleLabel.alignment = TextAlignmentOptions.MidlineLeft;
        _toggleLabel.overflowMode = TextOverflowModes.Ellipsis;
        _details.fontSize = 26f;
        _details.fontStyle = FontStyles.Bold;
        _details.color = WoodInkDim;
        _details.alignment = TextAlignmentOptions.Center;
        _status.fontSize = 25f;
        _status.fontStyle = FontStyles.Bold;
        _status.color = StatusAccent;
        SetPreferredHeight(_details, 64f);
        SetPreferredHeight(_status, 36f);

        Transform playersHeader = _playersRoot.parent.Find("PlayersHeaderLabel");
        if (playersHeader != null)
        {
            TextMeshProUGUI headerLabel = playersHeader.GetComponent<TextMeshProUGUI>();
            if (headerLabel != null)
            {
                headerLabel.fontSize = 27f;
                headerLabel.fontStyle = FontStyles.Bold;
                headerLabel.color = WoodInk;
            }
            SetPreferredHeight(playersHeader, 38f);
        }

        VerticalLayoutGroup playersLayout = _playersRoot.GetComponent<VerticalLayoutGroup>();
        if (playersLayout != null)
        {
            playersLayout.padding = new RectOffset(4, 4, 4, 4);
            playersLayout.spacing = PlayerRowSpacing;
        }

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

        RectTransform labelRect = _toggleLabel.rectTransform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = new Vector2(58f, -2f);
        labelRect.offsetMax = new Vector2(-82f, -18f);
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
        // 종이 그림 비율(약 1.36:1)에 맞춥니다. 전에 쓰던 420x140 은 3:1 이라 이 그림을
        // 넣으면 가로로 늘어납니다. 날짜 HUD의 같은 카드가 340x250 이고 그보다 조금 작습니다.
        panelRect.sizeDelta = new Vector2(320f, 235f);

        RawImage background = _roomCodePanel.GetComponent<RawImage>();
        background.texture = Resources.Load<Texture2D>(RoomCodeBackgroundTexturePath);
        background.uvRect = new Rect(0f, 0f, 1f, 1f);
        background.color = Color.white;
        background.raycastTarget = false;

        TextMeshProUGUI caption = CreateRoomCodeText(
            panelRect, "RoomCodeCaption", 22f, FontStyles.Normal);
        RectTransform captionRect = caption.rectTransform;
        captionRect.anchorMin = captionRect.anchorMax = new Vector2(0f, 1f);
        captionRect.pivot = new Vector2(0f, .5f);
        captionRect.anchoredPosition = new Vector2(44f, -76f);
        captionRect.sizeDelta = new Vector2(232f, 34f);
        // 기울기를 뺐습니다. 10.6도는 매달린 나무 간판이 비스듬해서 거기 맞춘 것이었는데,
        // 압정으로 고정한 종이에서는 글씨만 혼자 기울어 보입니다.
        caption.text = "방 코드";
        caption.alignment = TextAlignmentOptions.Center;
        caption.color = WoodInkDim;

        GameObject labelObject = new GameObject(
            "RoomCodeLabel", typeof(RectTransform), typeof(CanvasRenderer),
            typeof(TextMeshProUGUI));
        labelObject.layer = gameObject.layer;
        RectTransform labelRect = labelObject.GetComponent<RectTransform>();
        labelRect.SetParent(panelRect, false);
        labelRect.anchorMin = labelRect.anchorMax = new Vector2(0f, 1f);
        labelRect.pivot = new Vector2(0f, .5f);
        labelRect.anchoredPosition = new Vector2(40f, -118f);
        labelRect.sizeDelta = new Vector2(240f, 72f);

        _roomCodeLabel = labelObject.GetComponent<TextMeshProUGUI>();
        _roomCodeLabel.font = _details.font;
        _roomCodeLabel.fontSharedMaterial = _details.fontSharedMaterial;
        _roomCodeLabel.fontSize = 42f;
        _roomCodeLabel.fontStyle = FontStyles.Bold;
        _roomCodeLabel.alignment = TextAlignmentOptions.Center;
        _roomCodeLabel.color = WoodInk;
        _roomCodeLabel.characterSpacing = 4f;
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
    { RoomState.Waiting => "대기", RoomState.Loading => "로딩", RoomState.Playing => "게임 중", RoomState.Finished => "종료", _ => state.ToString() };
}
