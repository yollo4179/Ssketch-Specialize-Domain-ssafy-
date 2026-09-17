using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class UI_WaitingRoom : MonoBehaviour
{
    private const float StandardFontSize = 25f;
    private const float PlayerRowSpacing = 6f;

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

    public event Action CommandRequested;
    public event Action LeaveRequested;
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
        _leaveButton.onClick.AddListener(OnLeave);
        // 방 나가기는 월드의 RoomLeavePad가 대체합니다. 버튼의 상태와 이벤트는 Pad가
        // 기존 명령 경로를 그대로 사용할 수 있도록 유지하고 화면에서만 숨깁니다.
        _leaveButton.transform.parent.gameObject.SetActive(false);
        // 플레이어 목록은 마우스 클릭 대신 WaitingRoomEntryPoint의 Tab 입력으로 엽니다.
        SetExpanded(false);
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
            ? $"방 코드  {RoomCodes.ToDisplayString(room.RoomCode)}"
            : string.Empty;
        _canChangeLocalSkin = !busy && me != null;
        if (me != null) _localSkinId = me.SkinId;
        _title.text = string.IsNullOrWhiteSpace(room.Title) ? "제목 없는 방" : room.Title;
        _details.text = $"방 ID  {room.RoomId}     인원  {room.PlayerCount}/{room.MaximumPlayers}     " +
            $"라운드  {room.MaxDay}     공개  {(room.IsPrivate ? "비공개" : "공개")}     상태  {StateText(room.State)}";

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
        _status.color = isError ? new Color(1f, .45f, .4f) : new Color(.65f, .8f, 1f);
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

    /// <summary>RoomLeavePad의 Q 입력을 기존 방 나가기 버튼과 같은 이벤트로 전달합니다.</summary>
    public bool TryRequestLeave()
    {
        if (_leaveButton == null || !_leaveButton.interactable) return false;
        OnLeave();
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
    private void OnLeave() => LeaveRequested?.Invoke();
    private void OnKickRequested(ulong id) => KickRequested?.Invoke(id);
    private void SetExpanded(bool expanded)
    {
        _expanded = expanded;
        _contentRoot.SetActive(expanded);
        RefreshToggleLabel();
    }

    private void RefreshToggleLabel()
    {
        if (_toggleLabel != null)
            _toggleLabel.text = $"[Tab]  {_toggleSummary}  {(_expanded ? "▲" : "▼")}";
    }

    private void ApplyCompactLayout()
    {
        float panelWidth = 800f;
        float panelHeight = 440f;
        if (transform is RectTransform rootRect)
        {
            // 25pt 텍스트에서 이름·역할·스킨 칸과 네 명의 행이 읽히는 크기입니다.
            panelWidth = Mathf.Clamp(rootRect.rect.width * .46f, 760f, 980f);
            panelHeight = Mathf.Clamp(rootRect.rect.height * .4f, 420f, 500f);
        }

        // 캐릭터가 가려지지 않도록 방 정보는 상단 드롭다운 아래의 작은 패널로 제한합니다.
        if (_contentRoot.transform is RectTransform contentRect)
        {
            contentRect.anchorMin = contentRect.anchorMax = new Vector2(.5f, 1f);
            contentRect.pivot = new Vector2(.5f, 1f);
            contentRect.anchoredPosition = new Vector2(0f, -68f);
            contentRect.sizeDelta = new Vector2(panelWidth, panelHeight);

            VerticalLayoutGroup layout = _contentRoot.GetComponent<VerticalLayoutGroup>();
            if (layout != null)
            {
                layout.padding = new RectOffset(12, 12, 10, 10);
                layout.spacing = 6f;
            }
        }

        if (_toggleButton.transform is RectTransform toggleRect)
        {
            toggleRect.anchorMin = toggleRect.anchorMax = new Vector2(.5f, 1f);
            toggleRect.pivot = new Vector2(.5f, 1f);
            toggleRect.anchoredPosition = new Vector2(0f, -12f);
            toggleRect.sizeDelta = new Vector2(panelWidth, 48f);
        }

        // 방 제목은 드롭다운 헤더에 이미 표시하므로 펼친 패널에서는 중복 표시하지 않습니다.
        _title.gameObject.SetActive(false);
        _toggleLabel.fontSize = StandardFontSize;
        _toggleLabel.overflowMode = TextOverflowModes.Ellipsis;
        _details.fontSize = StandardFontSize;
        _status.fontSize = StandardFontSize;
        SetPreferredHeight(_details, 40f);
        SetPreferredHeight(_status, 36f);

        Transform playersHeader = _playersRoot.parent.Find("PlayersHeaderLabel");
        if (playersHeader != null)
        {
            TextMeshProUGUI headerLabel = playersHeader.GetComponent<TextMeshProUGUI>();
            if (headerLabel != null) headerLabel.fontSize = StandardFontSize;
            SetPreferredHeight(playersHeader, 38f);
        }

        VerticalLayoutGroup playersLayout = _playersRoot.GetComponent<VerticalLayoutGroup>();
        if (playersLayout != null)
        {
            playersLayout.padding = new RectOffset(4, 4, 4, 4);
            playersLayout.spacing = PlayerRowSpacing;
        }

    }

    private void CreateRoomCodeLabel()
    {
        _roomCodePanel = new GameObject(
            "RoomCodePanel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        _roomCodePanel.layer = gameObject.layer;
        RectTransform panelRect = _roomCodePanel.GetComponent<RectTransform>();
        panelRect.SetParent(transform, false);
        panelRect.anchorMin = panelRect.anchorMax = new Vector2(1f, 1f);
        panelRect.pivot = new Vector2(1f, 1f);
        panelRect.anchoredPosition = new Vector2(-24f, -20f);
        panelRect.sizeDelta = new Vector2(340f, 56f);

        Image background = _roomCodePanel.GetComponent<Image>();
        background.color = new Color(.025f, .045f, .075f, .82f);
        background.raycastTarget = false;

        GameObject labelObject = new GameObject(
            "RoomCodeLabel", typeof(RectTransform), typeof(CanvasRenderer),
            typeof(TextMeshProUGUI));
        labelObject.layer = gameObject.layer;
        RectTransform labelRect = labelObject.GetComponent<RectTransform>();
        labelRect.SetParent(panelRect, false);
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = new Vector2(16f, 0f);
        labelRect.offsetMax = new Vector2(-16f, 0f);

        _roomCodeLabel = labelObject.GetComponent<TextMeshProUGUI>();
        _roomCodeLabel.font = _details.font;
        _roomCodeLabel.fontSharedMaterial = _details.fontSharedMaterial;
        _roomCodeLabel.fontSize = StandardFontSize;
        _roomCodeLabel.fontStyle = FontStyles.Bold;
        _roomCodeLabel.alignment = TextAlignmentOptions.MidlineRight;
        _roomCodeLabel.color = Color.white;
        _roomCodeLabel.raycastTarget = false;
        _roomCodePanel.SetActive(false);
    }

    private static void SetPreferredHeight(Component component, float height)
    {
        LayoutElement element = component.GetComponent<LayoutElement>();
        if (element != null) element.preferredHeight = height;
    }
    private void OnDestroy()
    {
        ClearRows();
        if (_leaveButton != null) _leaveButton.onClick.RemoveListener(OnLeave);
    }
    private static RoomPlayer Find(RoomSnapshot room, ulong id)
    { for (int i = 0; i < room.Players.Count; i++) if (room.Players[i].Id == id) return room.Players[i]; return null; }
    private static string StateText(RoomState state) => state switch
    { RoomState.Waiting => "대기", RoomState.Loading => "로딩", RoomState.Playing => "게임 중", RoomState.Finished => "종료", _ => state.ToString() };
}
