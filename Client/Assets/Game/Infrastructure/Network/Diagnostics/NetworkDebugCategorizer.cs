public sealed class NetworkDebugCategorizer
{
    public NetworkDebugDomain GetDomain(PacketId packetId)
    {
        switch (packetId)
        {
            case PacketId.CanvasCommandRequest:
            case PacketId.CanvasCommandNotification:
            case PacketId.HostCanvasCommitRequest:
            case PacketId.CanvasCommitNotification:
            case PacketId.CanvasCommandResponse:
            case PacketId.HostCanvasResultRequest:
                return NetworkDebugDomain.Drawing;
            case PacketId.WorldCommandRequest:
            case PacketId.WorldCommandNotification:
            case PacketId.HostWorldTransactionRequest:
            case PacketId.WorldTransactionNotification:
            case PacketId.WorldCommandResponse:
            case PacketId.HostCommandResultRequest:
            case PacketId.ProtocolCapabilityRequest:
            case PacketId.ProtocolCapabilityResponse:
            case PacketId.AuthorityContextNotification:
            case PacketId.SimulationReadyRequest:
            case PacketId.SimulationStartedNotification:
            case PacketId.SimulationEndedNotification:
                return NetworkDebugDomain.GameFlow;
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
                return NetworkDebugDomain.PlayerMovement;
            // 상호작용은 30Hz가 아니라 사람이 누를 때만 오므로 PlayerMovement의
            // 고빈도 필터에 걸리지 않게 별도 도메인으로 둡니다.
            case PacketId.CharacterInteractionRequest:
            case PacketId.CharacterInteractionResponse:
            case PacketId.CharacterInteractionNotification:
                return NetworkDebugDomain.Combat;
            default:
                return NetworkDebugDomain.Unknown;
        }
    }
}
