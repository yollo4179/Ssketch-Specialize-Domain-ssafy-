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
        ApplyCompactLayout();
        _commandButton.onClick.AddListener(OnCommand);
        _leaveButton.onClick.AddListener(OnLeave);
        _toggleButton.onClick.AddListener(ToggleContent);
    }

    public void Render(RoomSnapshot room, ulong localPlayerId, bool busy)
    {
        ClearRows();
        if (room == null)
        {
            _title.text = "방 정보가 없습니다"; _details.text = "대기실 정보를 불러올 수 없습니다.";
            _commandButton.interactable = false; _leaveButton.interactable = false; return;
        }
        bool localIsHost = room.HostPlayerId == localPlayerId;
        RoomPlayer me = Find(room, localPlayerId);
        _title.text = string.IsNullOrWhiteSpace(room.Title) ? "제목 없는 방" : room.Title;
        _details.text = $"방 ID  {room.RoomId}     인원  {room.PlayerCount}/{room.MaximumPlayers}     " +
            $"모드  {room.GameModeId}     공개  {(room.IsPrivate ? "비공개" : "공개")}     상태  {StateText(room.State)}";
        for (int i = 0; i < room.MaximumPlayers; i++)
        {
            UI_WaitingRoomPlayerRow row = Instantiate(_playerRowPrefab, _playersRoot, false);
            row.KickRequested += OnKickRequested; row.SkinChangeRequested += OnSkinRequested;
            row.Render(i < room.Players.Count ? room.Players[i] : null, i + 1,
                room.HostPlayerId, localPlayerId, localIsHost, busy);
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
    private void ToggleContent() => _contentRoot.SetActive(!_contentRoot.activeSelf);

    private void ApplyCompactLayout()
    {
        // 방 정보는 화면 중앙의 작은 패널로 제한합니다.
        if (_contentRoot.transform is RectTransform contentRect)
        {
            contentRect.anchorMin = contentRect.anchorMax = contentRect.pivot =
                new Vector2(.5f, .5f);
            contentRect.anchoredPosition = Vector2.zero;
            contentRect.sizeDelta = new Vector2(720f, 680f);
        }

        // 시작/준비와 방 나가기는 정보 패널을 접어도 사용할 수 있도록 화면에 분리합니다.
        if (_commandButton.transform.parent is RectTransform actionsRect)
        {
            actionsRect.SetParent(transform, false);
            actionsRect.anchorMin = actionsRect.anchorMax = new Vector2(.5f, 0f);
            actionsRect.pivot = new Vector2(.5f, 0f);
            actionsRect.anchoredPosition = new Vector2(0f, 28f);
            actionsRect.sizeDelta = new Vector2(360f, 56f);
        }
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
