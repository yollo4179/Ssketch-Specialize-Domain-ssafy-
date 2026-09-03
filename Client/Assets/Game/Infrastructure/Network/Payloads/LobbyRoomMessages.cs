using System.Collections.Generic;

/// <summary>
/// 서버 <c>LoginPacket.h</c>, <c>RoomPacket.h</c>와 대응하는 문자열 길이 상한입니다.
/// 값은 UTF-8 byte 수이며 문자 수가 아닙니다 (한글 1자 = 3 bytes).
/// </summary>
public static class LobbyProtocolLimits
{
    public const int MaximumNicknameBytes = 60;
    public const int MaximumRoomTitleBytes = 60;
    public const int MaximumPasswordBytes = 20;

    /// <summary>서버 <c>Player::MaxNicknameLength</c>, <c>Room::MaxRoomTitleLength</c>와 동일합니다.</summary>
    public const int MaximumTextLength = 20;
}

// ---------------------------------------------------------------- 값 타입

/// <summary>RoomList 응답의 방 1건입니다. 비밀번호와 참가자 상세는 포함되지 않습니다.</summary>
public sealed class RoomSummary
{
    public RoomSummary(ulong roomIdentifier, RoomState state, byte playerCount,
        byte maximumPlayers, byte gameModeIdentifier, bool isPrivateRoom,
        string roomTitle, string hostNickname = "")
    {
        RoomIdentifier = roomIdentifier;
        State = state;
        PlayerCount = playerCount;
        MaximumPlayers = maximumPlayers;
        GameModeIdentifier = gameModeIdentifier;
        IsPrivateRoom = isPrivateRoom;
        RoomTitle = roomTitle;
        HostNickname = hostNickname;
    }

    public ulong RoomIdentifier { get; }
    public RoomState State { get; }
    public byte PlayerCount { get; }
    public byte MaximumPlayers { get; }
    public byte GameModeIdentifier { get; }
    public bool IsPrivateRoom { get; }
    public string RoomTitle { get; }
    public string HostNickname { get; }
}

/// <summary>대기실 참가자 1명입니다.</summary>
public sealed class PlayerSummary
{
    public PlayerSummary(ulong playerIdentifier, ushort entityIdentifier,
        bool isReady, uint skinIdentifier, string nickname)
    {
        PlayerIdentifier = playerIdentifier;
        EntityIdentifier = entityIdentifier;
        IsReady = isReady;
        SkinIdentifier = skinIdentifier;
        Nickname = nickname;
    }

    public ulong PlayerIdentifier { get; }
    public ushort EntityIdentifier { get; }
    public bool IsReady { get; }
    public uint SkinIdentifier { get; }
    public string Nickname { get; }
}

// ---------------------------------------------------------------- C2S

public sealed class LoginRequest : INetworkMessage
{
    public LoginRequest(string nickname) => Nickname = nickname;
    public string Nickname { get; }
}

public sealed class RoomListRequest : INetworkMessage { }

public sealed class RoomCreateRequest : INetworkMessage
{
    public RoomCreateRequest(byte maximumPlayers, byte gameModeIdentifier,
        bool isPrivateRoom, string roomTitle, string password)
    {
        MaximumPlayers = maximumPlayers;
        GameModeIdentifier = gameModeIdentifier;
        IsPrivateRoom = isPrivateRoom;
        RoomTitle = roomTitle;
        Password = password;
    }

    public byte MaximumPlayers { get; }
    public byte GameModeIdentifier { get; }
    public bool IsPrivateRoom { get; }
    public string RoomTitle { get; }

    /// <summary>공개 방이면 빈 문자열입니다.</summary>
    public string Password { get; }
}

public sealed class RoomJoinRequest : INetworkMessage
{
    public RoomJoinRequest(ulong roomIdentifier, string password)
    {
        RoomIdentifier = roomIdentifier;
        Password = password;
    }

    public ulong RoomIdentifier { get; }
    public string Password { get; }
}

public sealed class RoomLeaveRequest : INetworkMessage { }

public sealed class GameReadyRequest : INetworkMessage
{
    public GameReadyRequest(bool isReady) => IsReady = isReady;
    public bool IsReady { get; }
}

public sealed class PlayerKickRequest : INetworkMessage
{
    public PlayerKickRequest(ulong targetPlayerIdentifier) =>
        TargetPlayerIdentifier = targetPlayerIdentifier;
    public ulong TargetPlayerIdentifier { get; }
}

public sealed class GameStartRequest : INetworkMessage { }

public sealed class PlayerSkinChangeRequest : INetworkMessage
{
    public PlayerSkinChangeRequest(uint skinIdentifier) => SkinIdentifier = skinIdentifier;
    public uint SkinIdentifier { get; }
}

// ---------------------------------------------------------------- S2C

public sealed class LoginResponse : INetworkMessage
{
    public LoginResponse(PacketResultCode result, ulong playerIdentifier)
    {
        Result = result;
        PlayerIdentifier = playerIdentifier;
    }

    public PacketResultCode Result { get; }

    /// <summary>성공 시 이 클라이언트 자신의 PlayerId입니다.</summary>
    public ulong PlayerIdentifier { get; }
}

public sealed class RoomListResponse : INetworkMessage
{
    public RoomListResponse(PacketResultCode result, IReadOnlyList<RoomSummary> rooms)
    {
        Result = result;
        Rooms = rooms;
    }

    public PacketResultCode Result { get; }
    public IReadOnlyList<RoomSummary> Rooms { get; }
}

public sealed class RoomCreateResponse : INetworkMessage
{
    public RoomCreateResponse(PacketResultCode result, ulong roomIdentifier,
        ushort creatorEntityIdentifier)
    {
        Result = result;
        RoomIdentifier = roomIdentifier;
        CreatorEntityIdentifier = creatorEntityIdentifier;
    }

    public PacketResultCode Result { get; }
    public ulong RoomIdentifier { get; }
    /// <summary>Room 자체가 아니라 생성과 동시에 Spawn된 방장 캐릭터 EntityId입니다.</summary>
    public ushort CreatorEntityIdentifier { get; }
}

public sealed class RoomJoinResponse : INetworkMessage
{
    public RoomJoinResponse(PacketResultCode result, ulong roomIdentifier,
        ulong hostPlayerIdentifier, byte maximumPlayers, byte playerCount, RoomState state,
        byte gameModeIdentifier, bool isPrivateRoom, string roomTitle,
        IReadOnlyList<PlayerSummary> players)
    {
        Result = result;
        RoomIdentifier = roomIdentifier;
        HostPlayerIdentifier = hostPlayerIdentifier;
        MaximumPlayers = maximumPlayers;
        PlayerCount = playerCount;
        State = state;
        GameModeIdentifier = gameModeIdentifier;
        IsPrivateRoom = isPrivateRoom;
        RoomTitle = roomTitle;
        Players = players;
    }

    public PacketResultCode Result { get; }
    public ulong RoomIdentifier { get; }
    public ulong HostPlayerIdentifier { get; }
    public byte MaximumPlayers { get; }
    public byte PlayerCount { get; }
    public RoomState State { get; }
    public byte GameModeIdentifier { get; }
    public bool IsPrivateRoom { get; }
    public string RoomTitle { get; }
    public IReadOnlyList<PlayerSummary> Players { get; }
}

public sealed class RoomLeaveResponse : INetworkMessage
{
    public RoomLeaveResponse(PacketResultCode result) => Result = result;
    public PacketResultCode Result { get; }
}

public sealed class GameReadyResponse : INetworkMessage
{
    public GameReadyResponse(PacketResultCode result, bool isReady)
    {
        Result = result;
        IsReady = isReady;
    }

    public PacketResultCode Result { get; }
    public bool IsReady { get; }
}

public sealed class PlayerKickResponse : INetworkMessage
{
    public PlayerKickResponse(PacketResultCode result, ulong targetPlayerIdentifier)
    {
        Result = result;
        TargetPlayerIdentifier = targetPlayerIdentifier;
    }

    public PacketResultCode Result { get; }
    public ulong TargetPlayerIdentifier { get; }
}

public sealed class GameStartResponse : INetworkMessage
{
    public GameStartResponse(PacketResultCode result) => Result = result;
    public PacketResultCode Result { get; }
}

public sealed class PlayerSkinChangeResponse : INetworkMessage
{
    public PlayerSkinChangeResponse(PacketResultCode result, uint skinIdentifier)
    {
        Result = result;
        SkinIdentifier = skinIdentifier;
    }

    public PacketResultCode Result { get; }

    /// <summary>서버가 확정한 값입니다. 요청 값과 다를 수 있습니다.</summary>
    public uint SkinIdentifier { get; }
}

// ---------------------------------------------------------------- Broad

public sealed class RoomJoinNotification : INetworkMessage
{
    public RoomJoinNotification(ulong playerIdentifier, ushort entityIdentifier, bool isReady,
        uint skinIdentifier, string nickname)
    {
        PlayerIdentifier = playerIdentifier;
        EntityIdentifier = entityIdentifier;
        IsReady = isReady;
        SkinIdentifier = skinIdentifier;
        Nickname = nickname;
    }

    public ulong PlayerIdentifier { get; }
    public ushort EntityIdentifier { get; }
    public bool IsReady { get; }
    public uint SkinIdentifier { get; }
    public string Nickname { get; }
}

public sealed class RoomLeaveNotification : INetworkMessage
{
    public RoomLeaveNotification(ulong playerIdentifier, LeaveReasonCode reasonCode)
    {
        PlayerIdentifier = playerIdentifier;
        ReasonCode = reasonCode;
    }

    public ulong PlayerIdentifier { get; }
    public LeaveReasonCode ReasonCode { get; }
}

public sealed class RoomDeletedNotification : INetworkMessage
{
    public RoomDeletedNotification(ulong roomIdentifier, LeaveReasonCode reasonCode)
    {
        RoomIdentifier = roomIdentifier;
        ReasonCode = reasonCode;
    }

    public ulong RoomIdentifier { get; }
    public LeaveReasonCode ReasonCode { get; }
}

public sealed class GameReadyNotification : INetworkMessage
{
    public GameReadyNotification(ulong playerIdentifier, bool isReady)
    {
        PlayerIdentifier = playerIdentifier;
        IsReady = isReady;
    }

    public ulong PlayerIdentifier { get; }
    public bool IsReady { get; }
}

public sealed class PlayerKickNotification : INetworkMessage
{
    public PlayerKickNotification(ulong targetPlayerIdentifier,
        ulong hostPlayerIdentifier, LeaveReasonCode reasonCode)
    {
        TargetPlayerIdentifier = targetPlayerIdentifier;
        HostPlayerIdentifier = hostPlayerIdentifier;
        ReasonCode = reasonCode;
    }

    public ulong TargetPlayerIdentifier { get; }
    public ulong HostPlayerIdentifier { get; }
    public LeaveReasonCode ReasonCode { get; }
}

public sealed class GameStartNotification : INetworkMessage
{
    public GameStartNotification(uint startServerTick, uint randomSeed, ushort sceneIdentifier)
    {
        StartServerTick = startServerTick;
        RandomSeed = randomSeed;
        SceneIdentifier = sceneIdentifier;
    }

    public uint StartServerTick { get; }
    public uint RandomSeed { get; }
    public ushort SceneIdentifier { get; }
}

public sealed class HostChangedNotification : INetworkMessage
{
    public HostChangedNotification(ulong newHostPlayerIdentifier) =>
        NewHostPlayerIdentifier = newHostPlayerIdentifier;
    public ulong NewHostPlayerIdentifier { get; }
}

public sealed class PlayerSkinChangeNotification : INetworkMessage
{
    public PlayerSkinChangeNotification(ulong playerIdentifier, uint skinIdentifier)
    {
        PlayerIdentifier = playerIdentifier;
        SkinIdentifier = skinIdentifier;
    }

    public ulong PlayerIdentifier { get; }
    public uint SkinIdentifier { get; }
}
