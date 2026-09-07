public sealed class NetworkDebugCategorizer
{
    public NetworkDebugDomain GetDomain(PacketId packetId)
    {
        switch (packetId)
        {
            case PacketId.HeartbeatRequest:
            case PacketId.HeartbeatResponse:
                return NetworkDebugDomain.System;
            case PacketId.LoginRequest:
            case PacketId.LoginResponse:
                return NetworkDebugDomain.Authentication;
            case PacketId.RoomListRequest:
            case PacketId.RoomListResponse:
                return NetworkDebugDomain.Lobby;
            case PacketId.RoomCreateRequest:
            case PacketId.RoomCreateResponse:
            case PacketId.RoomJoinRequest:
            case PacketId.RoomJoinResponse:
            case PacketId.RoomLeaveRequest:
            case PacketId.RoomLeaveResponse:
            case PacketId.RoomJoinNotification:
            case PacketId.RoomLeaveNotification:
            case PacketId.RoomDeletedNotification:
            case PacketId.GameReadyRequest:
            case PacketId.GameReadyResponse:
            case PacketId.GameReadyNotification:
            case PacketId.PlayerKickRequest:
            case PacketId.PlayerKickResponse:
            case PacketId.PlayerKickNotification:
            case PacketId.GameStartRequest:
            case PacketId.GameStartResponse:
            case PacketId.GameStartNotification:
            case PacketId.HostChangedNotification:
            case PacketId.PlayerSkinChangeRequest:
            case PacketId.PlayerSkinChangeResponse:
            case PacketId.PlayerSkinChangeNotification:
                return NetworkDebugDomain.Room;
            case PacketId.UpdateCharacterStateRequest:
            case PacketId.RoomCharacterSnapshotNotification:
            case PacketId.PlayerInputBatchRequest:
            case PacketId.PlayerInputBatchNotification:
            case PacketId.HostWorldSnapshotRequest:
            case PacketId.WorldSnapshotNotification:
                return NetworkDebugDomain.PlayerMovement;
            // 상호작용은 30Hz가 아니라 사람이 누를 때만 오므로 PlayerMovement의
            // 고빈도 필터에 걸리지 않게 별도 도메인으로 둡니다.
            case PacketId.CharacterInteractionRequest:
            case PacketId.CharacterInteractionResponse:
            case PacketId.CharacterInteractionNotification:
            case PacketId.HostObjectSpawnRequest:
            case PacketId.ObjectSpawnNotification:
            case PacketId.HostObjectDespawnRequest:
            case PacketId.ObjectDespawnNotification:
            case PacketId.HostStateEffectApplyRequest:
            case PacketId.StateEffectAppliedNotification:
            case PacketId.HostStateEffectRemoveRequest:
            case PacketId.StateEffectRemovedNotification:
                return NetworkDebugDomain.Combat;
            case PacketId.HostGameLifecycleRequest:
            case PacketId.GameLifecycleNotification:
            case PacketId.GameLifecycleReadyRequest:
            case PacketId.GameLifecycleReadyNotification:
                return NetworkDebugDomain.Room;
            default:
                return NetworkDebugDomain.Unknown;
        }
    }
}
