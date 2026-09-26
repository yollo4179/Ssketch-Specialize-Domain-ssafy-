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

/// <summary>
/// 사람이 불러 줄 수 있는 6자리 방 코드입니다. 서버 <c>RoomTypes.h</c>의
/// <c>MinRoomCode</c>·<c>MaxRoomCode</c>와 같은 값이며 규격은 `PACKET_SPEC.md` §3.4입니다.
/// 같은 시점에 살아 있는 방 사이에서만 유일하고 방이 사라지면 회수되므로
/// <b>영구 식별자가 아닙니다</b> — 방을 가리키는 영구 식별자는 RoomIdentifier뿐입니다.
/// </summary>
public static class RoomCodes
{
    public const uint Invalid = 0;
    public const uint Minimum = 100_000;
    public const uint Maximum = 999_999;

    /// <summary>6자리 범위를 벗어난 값은 "코드 없음"으로 취급합니다.</summary>
    public static bool IsValid(uint roomCode) =>
        roomCode >= Minimum && roomCode <= Maximum;

    /// <summary>표시용 문자열입니다. 코드가 없으면 빈 문자열입니다.</summary>
    public static string ToDisplayString(uint roomCode) =>
        IsValid(roomCode) ? roomCode.ToString() : string.Empty;
}

// ---------------------------------------------------------------- 값 타입

/// <summary>RoomList 응답의 방 1건입니다. 비밀번호와 참가자 상세는 포함되지 않습니다.</summary>
public sealed class RoomSummary
{
    public RoomSummary(ulong roomIdentifier, RoomState state, byte playerCount,
        byte maximumPlayers, byte maxDay, bool isPrivateRoom,
        string roomTitle, string hostNickname = "", uint roomCode = RoomCodes.Invalid)
    {
        RoomIdentifier = roomIdentifier;
        RoomCode = roomCode;
        State = state;
        PlayerCount = playerCount;
        MaximumPlayers = maximumPlayers;
        MaxDay = maxDay;
        IsPrivateRoom = isPrivateRoom;
        RoomTitle = roomTitle;
        HostNickname = hostNickname;
    }

    public ulong RoomIdentifier { get; }

    /// <summary>6자리 방 코드입니다. <see cref="RoomCodes"/> 참조.</summary>
    public uint RoomCode { get; }
    public RoomState State { get; }
    public byte PlayerCount { get; }
    public byte MaximumPlayers { get; }
    public byte MaxDay { get; }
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
    public RoomCreateRequest(byte maximumPlayers, byte maxDay,
        bool isPrivateRoom, string roomTitle, string password, bool isAiEvaluatorEnabled = false)
    {
        MaximumPlayers = maximumPlayers;
        MaxDay = maxDay;
        IsPrivateRoom = isPrivateRoom;
        RoomTitle = roomTitle;
        Password = password;
        IsAiEvaluatorEnabled = isAiEvaluatorEnabled;
    }

    public byte MaximumPlayers { get; }
    public byte MaxDay { get; }
    public bool IsPrivateRoom { get; }
    public string RoomTitle { get; }

    /// <summary>공개 방이면 빈 문자열입니다.</summary>
    public string Password { get; }

    /// <summary>방을 만들 때 "인공지능 평가자"를 켰는지입니다. 서버는 켠 방에서만 AI 판정(2304)을
    /// 받습니다 — 호스트가 AI 를 끈 방에 점수를 밀어 넣지 못하게 하기 위해서입니다.</summary>
    public bool IsAiEvaluatorEnabled { get; }
}

/// <summary>1000 <c>roomOptions</c> 의 비트입니다. 모르는 비트가 서 있으면 서버가 거부합니다.</summary>
public static class RoomCreateOptions
{
    public const byte AiEvaluator = 0x01;
    public const byte KnownBits = AiEvaluator;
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

/// <summary>
/// 방 코드로 방을 찾습니다. 목록에 없는 방도 찾힐 수 있습니다 — 코드는 서버가
/// 살아 있는 방 전체에서 찾습니다.
/// </summary>
public sealed class RoomFindByCodeRequest : INetworkMessage
{
    public RoomFindByCodeRequest(uint roomCode) => RoomCode = roomCode;
    public uint RoomCode { get; }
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
        ushort creatorEntityIdentifier, uint roomCode = RoomCodes.Invalid)
    {
        Result = result;
        RoomIdentifier = roomIdentifier;
        CreatorEntityIdentifier = creatorEntityIdentifier;
        RoomCode = roomCode;
    }

    public PacketResultCode Result { get; }
    public ulong RoomIdentifier { get; }
    /// <summary>Room 자체가 아니라 생성과 동시에 Spawn된 방장 캐릭터 EntityId입니다.</summary>
    public ushort CreatorEntityIdentifier { get; }

    /// <summary>방장이 남에게 알려 줄 수 있는 6자리 코드입니다. 실패 시 0입니다.</summary>
    public uint RoomCode { get; }
}

public sealed class RoomJoinResponse : INetworkMessage
{
    public RoomJoinResponse(PacketResultCode result, ulong roomIdentifier,
        ulong hostPlayerIdentifier, byte maximumPlayers, byte playerCount, RoomState state,
        byte maxDay, bool isPrivateRoom, string roomTitle,
        IReadOnlyList<PlayerSummary> players)
    {
        Result = result;
        RoomIdentifier = roomIdentifier;
        HostPlayerIdentifier = hostPlayerIdentifier;
        MaximumPlayers = maximumPlayers;
        PlayerCount = playerCount;
        State = state;
        MaxDay = maxDay;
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
    public byte MaxDay { get; }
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

/// <summary>
/// 코드가 가리키는 방의 <c>RoomIdentifier</c> 입니다. 코드는 방이 사라지면 회수되므로
/// 영구 식별자가 아닙니다. 입장은 돌려받은 <c>RoomIdentifier</c> 로 합니다.
/// </summary>
public sealed class RoomFindByCodeResponse : INetworkMessage
{
    public RoomFindByCodeResponse(PacketResultCode result, ulong roomIdentifier)
    {
        Result = result;
        RoomIdentifier = roomIdentifier;
    }
    public PacketResultCode Result { get; }
    public ulong RoomIdentifier { get; }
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
