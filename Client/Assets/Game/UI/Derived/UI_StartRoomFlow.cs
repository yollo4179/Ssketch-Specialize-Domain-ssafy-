using System;
using UnityEngine;

public sealed class UI_StartRoomFlow : MonoBehaviour
{
    [SerializeField] private UI_CreateRoom _createRoomView;
    [SerializeField] private UI_RoomJoin _roomJoinView;
    [SerializeField] private UI_RoomPasswordModal _roomPasswordModal;

    public UI_CreateRoom CreateRoomView => _createRoomView;
    public UI_RoomJoin RoomJoinView => _roomJoinView;
    public UI_RoomPasswordModal RoomPasswordModal => _roomPasswordModal;

    private void Awake()
    {
        if (_createRoomView == null || _roomJoinView == null ||
            _roomPasswordModal == null)
        {
            throw new InvalidOperationException(
                "UI_StartRoomFlow의 방 생성·참가 UI 연결을 확인해 주세요.");
        }
    }
}
