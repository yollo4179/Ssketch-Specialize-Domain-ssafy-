using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class UI_WaitingRoom : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI _title;
    [SerializeField] private TextMeshProUGUI _details;
    [SerializeField] private TextMeshProUGUI _status;
    [SerializeField] private RectTransform _playersRoot;
    [SerializeField] private Button _commandButton;
    [SerializeField] private TextMeshProUGUI _commandLabel;
    [SerializeField] private Button _leaveButton;
    [SerializeField] private UI_WaitingRoomPlayerRow _playerRowPrefab;
    [SerializeField] private GameObject _contentRoot;
    [SerializeField] private Button _toggleButton;
    private readonly List<UI_WaitingRoomPlayerRow> _rows = new List<UI_WaitingRoomPlayerRow>();
    private CharacterSkinCatalog _skinCatalog;
    private TextMeshProUGUI _toggleLabel;
    private string _toggleSummary = "대기방";
    private bool _expanded;

    public event Action CommandRequested;
    public event Action LeaveRequested;
    public event Action<ulong> KickRequested;
    public event Action<uint> SkinChangeRequested;

    private void Awake()
    {
        if (_title == null || _details == null || _status == null || _playersRoot == null ||
            _commandButton == null || _commandLabel == null || _leaveButton == null || _playerRowPrefab == null ||
            _contentRoot == null || _toggleButton == null)
            throw new InvalidOperationException("UI_WaitingRoom Prefab의 UI 참조를 확인해 주세요.");

        _toggleLabel = _toggleButton.GetComponentInChildren<TextMeshProUGUI>(true);
        if (_toggleLabel == null)
            throw new InvalidOperationException("대기방 드롭다운 버튼에 Label을 연결해 주세요.");

        ApplyCompactLayout();
        _commandButton.onClick.AddListener(OnCommand);
        _leaveButton.onClick.AddListener(OnLeave);
        _toggleButton.onClick.AddListener(ToggleContent);
        SetExpanded(false);
    }

    /// <summary>스킨 번호를 캐릭터 이름으로 보여 주기 위해 표를 받습니다.</summary>
    public void ConfigureSkins(CharacterSkinCatalog skinCatalog) => _skinCatalog = skinCatalog;

    public void Render(RoomSnapshot room, ulong localPlayerId, bool busy)
    {
        ClearRows();
        if (room == null)
        {
            _title.text = "방 정보가 없습니다"; _details.text = "대기실 정보를 불러올 수 없습니다.";
            _toggleSummary = "대기방 정보 없음";
            RefreshToggleLabel();
            _commandButton.interactable = false; _leaveButton.interactable = false; return;
        }
        bool localIsHost = room.HostPlayerId == localPlayerId;
        RoomPlayer me = Find(room, localPlayerId);
        _title.text = string.IsNullOrWhiteSpace(room.Title) ? "제목 없는 방" : room.Title;
        _details.text = $"방 ID  {room.RoomId}     인원  {room.PlayerCount}/{room.MaximumPlayers}     " +
            $"라운드  {room.MaxDay}     공개  {(room.IsPrivate ? "비공개" : "공개")}     상태  {StateText(room.State)}";

        LayoutElement playersLayout = _playersRoot.GetComponent<LayoutElement>();
        if (playersLayout != null)
            playersLayout.preferredHeight = room.MaximumPlayers * 42f
                + Mathf.Max(0, room.MaximumPlayers - 1) * 4f + 8f;

        int readyPlayers = 0;
        for (int i = 0; i < room.Players.Count; i++)
            if (room.Players[i].Id == room.HostPlayerId || room.Players[i].IsReady) readyPlayers++;
        _toggleSummary =
            $"{_title.text}  ·  {room.PlayerCount}/{room.MaximumPlayers}명  ·  준비 {readyPlayers}/{room.PlayerCount}";
        RefreshToggleLabel();

        for (int i = 0; i < room.MaximumPlayers; i++)
        {
            UI_WaitingRoomPlayerRow row = Instantiate(_playerRowPrefab, _playersRoot, false);
            row.KickRequested += OnKickRequested; row.SkinChangeRequested += OnSkinRequested;
            row.Render(i < room.Players.Count ? room.Players[i] : null, i + 1,
                room.HostPlayerId, localPlayerId, localIsHost, busy, _skinCatalog);
            _rows.Add(row);
        }
        bool waiting = room.State == RoomState.Waiting;
        _commandButton.interactable = !busy && waiting && (localIsHost ? room.AreAllGuestsReady : me != null);
        _commandLabel.text = busy ? "처리 중..." : localIsHost ? "게임 시작" :
            me != null && me.IsReady ? "준비 해제" : "준비";
        _leaveButton.interactable = !busy;
    }

    public void ShowStatus(string message, bool isError = false)
    {
        _status.text = message ?? string.Empty;
        _status.color = isError ? new Color(1f, .45f, .4f) : new Color(.65f, .8f, 1f);
    }

    private void ClearRows()
    {
        for (int i = 0; i < _rows.Count; i++)
        {
            UI_WaitingRoomPlayerRow row = _rows[i]; if (row == null) continue;
            row.KickRequested -= OnKickRequested; row.SkinChangeRequested -= OnSkinRequested;
            Destroy(row.gameObject);
        }
        _rows.Clear();
    }
    private void OnCommand() => CommandRequested?.Invoke();
    private void OnLeave() => LeaveRequested?.Invoke();
    private void OnKickRequested(ulong id) => KickRequested?.Invoke(id);
    private void OnSkinRequested(uint id) => SkinChangeRequested?.Invoke(id);
    private void ToggleContent() => SetExpanded(!_expanded);

    private void SetExpanded(bool expanded)
    {
        _expanded = expanded;
        _contentRoot.SetActive(expanded);
        RefreshToggleLabel();
    }

    private void RefreshToggleLabel()
    {
        if (_toggleLabel != null)
            _toggleLabel.text = $"{_toggleSummary}  {(_expanded ? "▲" : "▼")}";
    }

    private void ApplyCompactLayout()
    {
        float panelWidth = 560f;
        float panelHeight = 340f;
        if (transform is RectTransform rootRect)
        {
            // 요청한 비율: 화면의 약 1/3 × 1/3. 극단적인 해상도에서만 최소/최대값으로
            // 눌러서 버튼과 네 명의 준비 상태가 읽히도록 합니다.
            panelWidth = Mathf.Clamp(rootRect.rect.width / 3f, 480f, 640f);
            panelHeight = Mathf.Clamp(rootRect.rect.height / 3f, 300f, 380f);
        }

        // 캐릭터가 가려지지 않도록 방 정보는 상단 드롭다운 아래의 작은 패널로 제한합니다.
        if (_contentRoot.transform is RectTransform contentRect)
        {
            contentRect.anchorMin = contentRect.anchorMax = new Vector2(.5f, 1f);
            contentRect.pivot = new Vector2(.5f, 1f);
            contentRect.anchoredPosition = new Vector2(0f, -58f);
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
            toggleRect.sizeDelta = new Vector2(panelWidth, 36f);
        }

        // 방 제목은 드롭다운 헤더에 이미 표시하므로 펼친 패널에서는 중복 표시하지 않습니다.
        _title.gameObject.SetActive(false);
        _details.fontSize = 14f;
        _status.fontSize = 14f;
        SetPreferredHeight(_details, 32f);
        SetPreferredHeight(_status, 24f);

        Transform playersHeader = _playersRoot.parent.Find("PlayersHeaderLabel");
        if (playersHeader != null)
        {
            TextMeshProUGUI headerLabel = playersHeader.GetComponent<TextMeshProUGUI>();
            if (headerLabel != null) headerLabel.fontSize = 15f;
            SetPreferredHeight(playersHeader, 26f);
        }

        VerticalLayoutGroup playersLayout = _playersRoot.GetComponent<VerticalLayoutGroup>();
        if (playersLayout != null)
        {
            playersLayout.padding = new RectOffset(4, 4, 4, 4);
            playersLayout.spacing = 4f;
        }

        // 시작/준비와 방 나가기는 정보 패널을 접어도 사용할 수 있도록 화면에 분리합니다.
        if (_commandButton.transform.parent is RectTransform actionsRect)
        {
            actionsRect.SetParent(transform, false);
            actionsRect.anchorMin = actionsRect.anchorMax = new Vector2(.5f, 0f);
            actionsRect.pivot = new Vector2(.5f, 0f);
            actionsRect.anchoredPosition = new Vector2(0f, 18f);
            actionsRect.sizeDelta = new Vector2(280f, 42f);
        }
    }

    private static void SetPreferredHeight(Component component, float height)
    {
        LayoutElement element = component.GetComponent<LayoutElement>();
        if (element != null) element.preferredHeight = height;
    }
    private void OnDestroy()
    {
        ClearRows();
        if (_commandButton != null) _commandButton.onClick.RemoveListener(OnCommand);
        if (_leaveButton != null) _leaveButton.onClick.RemoveListener(OnLeave);
        if (_toggleButton != null) _toggleButton.onClick.RemoveListener(ToggleContent);
    }
    private static RoomPlayer Find(RoomSnapshot room, ulong id)
    { for (int i = 0; i < room.Players.Count; i++) if (room.Players[i].Id == id) return room.Players[i]; return null; }
    private static string StateText(RoomState state) => state switch
    { RoomState.Waiting => "대기", RoomState.Loading => "로딩", RoomState.Playing => "게임 중", RoomState.Finished => "종료", _ => state.ToString() };
}
