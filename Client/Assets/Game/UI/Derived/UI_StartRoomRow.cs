using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class UI_StartRoomRow : MonoBehaviour
{
    [SerializeField] private Button _button;
    [SerializeField] private TextMeshProUGUI _label;
    private RoomSummary _room;

    public event Action<RoomSummary> Selected;

    private void Awake()
    {
        if (_button == null || _label == null)
            throw new MissingReferenceException("UI_StartRoomRow 프리팹 참조가 완전하지 않습니다.");
        _button.onClick.AddListener(OnSelected);
    }

    public void SetRoom(RoomSummary room)
    {
        _room = room ?? throw new ArgumentNullException(nameof(room));
        string state = room.State == RoomState.Waiting ? "대기" : room.State.ToString();
        _label.text = $"{room.RoomTitle} | {room.PlayerCount}/{room.MaximumPlayers} | " +
            $"모드 {room.GameModeIdentifier} | {(room.IsPrivateRoom ? "비공개" : "공개")} | {state}";
        _button.interactable = room.State == RoomState.Waiting && room.PlayerCount < room.MaximumPlayers;
    }

    private void OnSelected() { if (_room != null) Selected?.Invoke(_room); }
    private void OnDestroy() { if (_button != null) _button.onClick.RemoveListener(OnSelected); }
}
