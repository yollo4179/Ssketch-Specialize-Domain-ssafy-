using System;

/// <summary>
/// 서버 <c>Packets/Common/PacketIdentifier.h</c>와 1:1 대응하는 패킷 번호입니다.
/// 값을 바꾸면 Wire 계약이 깨지므로 서버 헤더와 함께 수정해야 합니다.
/// </summary>
public enum PacketId : ushort
{
    /// <summary>연결 관리 대역(1~99). 연결 유지 확인용이며 서버 계약에 추가가 필요합니다
    /// (<c>PACKET_SPEC.md</c> §4).</summary>
    Ping = 1,                            // C2S
    Pong = 2,                            // S2C

    LoginRequest = 900,                  // C2S
    LoginResponse = 901,                 // S2C

    ChatRequest = 0x0801,                // C2S
    ChatNotification = 0x0802,           // S2C Broad
    VoiceTokenRequest = 0x0805,          // C2S
    VoiceTokenResponse = 0x0806,         // S2C

    RoomCreateRequest = 1000,            // C2S
    RoomCreateResponse = 1001,           // S2C
    RoomListRequest = 1002,              // C2S
    RoomListResponse = 1003,             // S2C
    RoomJoinRequest = 1004,              // C2S
    RoomJoinResponse = 1005,             // S2C
    RoomJoinNotification = 1006,         // Broad
    RoomLeaveRequest = 1007,             // C2S
    RoomLeaveNotification = 1008,        // Broad
    RoomDeletedNotification = 1009,      // Broad
    GameReadyRequest = 1010,             // C2S
    GameReadyResponse = 1011,            // S2C
    GameReadyNotification = 1012,        // Broad
    PlayerKickRequest = 1013,            // C2S
    PlayerKickResponse = 1014,           // S2C
    PlayerKickNotification = 1015,       // Broad
    GameStartRequest = 1016,             // C2S
    GameStartResponse = 1017,            // S2C
    GameStartNotification = 1018,        // Broad
    PlayerSkinChangeRequest = 1019,      // C2S
    RoomLeaveResponse = 1020,            // S2C
    HostChangedNotification = 1021,      // Broad
    PlayerSkinChangeResponse = 1022,     // S2C
    PlayerSkinChangeNotification = 1023  // Broad
}

public enum ChatChannel : byte
{
    Room = 0,
    Team = 1,
    System = 2
}

public enum VoiceTokenAction : byte
{
    Login = 0,
    Join = 1
}

/// <summary>서버 <c>Packets/Common/PacketResultCode.h</c>와 1:1 대응합니다.</summary>
public enum PacketResultCode : ushort
{
    Success = 0,
    InvalidPacket = 1,
    InvalidNickname = 2,
    RoomNotFound = 10,
    RoomFull = 11,
    NotRoomHost = 12,
    InvalidState = 13,
    PasswordMismatch = 14,
    InvalidRoomTitle = 15,
    InvalidPassword = 16,
    AlreadyInRoom = 17,
    NotInRoom = 18,
    EmptyRoomTitle = 19,
    RoomTitleTooLong = 20,
    InvalidRoomTitleCharacter = 21,
    PasswordRequired = 22,
    PasswordTooLong = 23,
    InvalidPasswordCharacter = 24,
    PublicRoomPasswordNotAllowed = 25,
    VoiceNotAvailable = 90,
    VoiceInvalidAction = 91,
    VoiceIdentityMismatch = 92,
    VoiceChannelDenied = 93,
    VoiceTokenGenerationFailed = 94,
    VoiceTokenExpired = 95,
    InternalError = 500
}

/// <summary>서버 <c>RoomTypes.h</c>의 <c>RoomState</c>와 대응합니다.</summary>
public enum RoomState : byte
{
    Waiting = 0,
    Loading = 1,
    Playing = 2,
    Finished = 3
}

/// <summary>서버 <c>RoomPacket::LeaveReasonCode</c>와 대응합니다.</summary>
public enum LeaveReasonCode : ushort
{
    SelfLeave = 0,
    Kicked = 1,
    Disconnected = 2,
    RoomClosed = 3,
    HostLeft = 4
}

/// <summary>
/// TCP Wire 헤더 규격입니다. 서버 <c>TCPPacketHeader.h</c>와 동일한
/// <c>uint16 size</c>, <c>uint16 packetId</c> 4바이트이며
/// 모든 정수는 Little Endian입니다.
/// </summary>
/// <remarks>
/// <c>size</c>는 헤더와 가변 payload를 <b>모두 포함한 전체 패킷 크기</b>입니다
/// (<c>CLIENT_ROOM_DATA_CONTRACT_2026-08-28.md</c> 1절).
/// </remarks>
public static class PacketHeader
{
    public const int Size = 4;

    /// <summary><c>size</c>가 <c>uint16</c>이므로 단일 패킷의 절대 상한입니다.</summary>
    public const int MaxPacketSize = ushort.MaxValue;

    public const int MaxPayloadSize = MaxPacketSize - Size;
}

/// <summary>디코딩된 한 개의 패킷 프레임입니다.</summary>
public sealed class PacketEnvelope
{
    public PacketEnvelope(PacketId packetId, byte[] payload, uint sequence)
    {
        PacketId = packetId;
        Payload = payload ?? Array.Empty<byte>();
        Sequence = sequence;
    }

    public PacketId PacketId { get; }

    /// <summary>헤더를 제외한 본문입니다.</summary>
    public byte[] Payload { get; }

    /// <summary>
    /// 현재 서버 TCP 헤더에는 sequence 필드가 없으므로 TCP 수신 패킷에서는 0입니다.
    /// UDP 등 sequence를 지원하는 전송 계층과의 모델 호환을 위해 유지합니다.
    /// </summary>
    public uint Sequence { get; }
}

public sealed class NetworkLimits
{
    public static readonly NetworkLimits Default =
        new NetworkLimits(PacketHeader.MaxPayloadSize, 1024 * 1024);

    public NetworkLimits(int maxPayloadSize, int maxBufferedBytes)
    {
        if (maxPayloadSize < 0 || maxPayloadSize > PacketHeader.MaxPayloadSize)
            throw new ArgumentOutOfRangeException(nameof(maxPayloadSize),
                $"Payload limit must be between 0 and {PacketHeader.MaxPayloadSize}.");
        if (maxBufferedBytes < PacketHeader.Size + maxPayloadSize)
            throw new ArgumentOutOfRangeException(nameof(maxBufferedBytes));
        MaxPayloadSize = maxPayloadSize;
        MaxBufferedBytes = maxBufferedBytes;
    }

    public int MaxPayloadSize { get; }
    public int MaxBufferedBytes { get; }
}
