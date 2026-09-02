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
            default:
                return NetworkDebugDomain.Unknown;
        }
    }
}
