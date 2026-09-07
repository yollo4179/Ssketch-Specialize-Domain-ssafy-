using System;

/// <summary>
/// 서버 <c>Packets/Common/PacketIdentifier.h</c>와 공유하는 패킷 번호입니다.
/// Host-authority 번호는 클라이언트 선행 계약이며 서버 구현 전에 같은 값으로 추가해야
/// 합니다. 값을 바꾸면 Wire 계약이 깨지므로 서버 헤더와 함께 수정해야 합니다.
///
/// Decimal 대역은 <c>SSketch_PlayerMovement_UDP_Packet_Specification.docx</c>의 기존 표와
/// 현재 프로젝트의 확정 확장 대역을 함께 따릅니다.
/// <list type="bullet">
/// <item>0000~0999: 시작 화면 / 연결 / heartbeat</item>
/// <item>1000~1999: Room / Lobby</item>
/// <item>2000~2999: Daytime(낮) 일반 기능</item>
/// <item>3000~3999: Player 입력 / Movement / 연속 Snapshot(UDP)</item>
/// <item>4000~4999: Drawing / Canvas 벡터 원장</item>
/// <item>5000~5999: Night / Chaos — 아이템·문·절도·QTE 명령</item>
/// <item>6000~6999: Evaluation / 점수 / 결과</item>
/// <item>7000~7999: 공통 InGame — 상호작용·오브젝트 수명·효과·게임 생명 주기</item>
/// <item>8000~8999: 예약</item>
/// <item>9000~9999: Common / System — 권위 협상·시계·baseline·복구</item>
/// <item>10000~10999: Communication — 채팅 / 음성</item>
/// </list>
/// 7000번대의 위치 관련 이벤트는 spawn/teleport/attach 같은 저빈도 구조 변경만 뜻합니다.
/// 매 tick 위치·속도를 7000번대로도 보내 3000번대 snapshot과 중복시키지 않습니다.
/// </summary>
public enum PacketId : ushort
{
    // ---------------------------------------- Start / Connection (0000~0999)
    /// <summary>로그인과 연결 제어 패킷입니다.</summary>
    LoginRequest = 900,                  // C2S
    LoginResponse = 901,                 // S2C
    HeartbeatRequest = 902,              // S2C
    HeartbeatResponse = 903,             // C2S

    // ---------------------------------------------- Room / Lobby (1000~1999)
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
    PlayerSkinChangeNotification = 1023, // Broad

    // 2000 ~ 2999 : Daytime(낮) 일반 기능 예약. 그림의 Canvas 데이터는 4000번대입니다.

    // ------------------------------------------------ Player / Movement (3000~3999)
    //
    // SSketch PlayerMovement UDP Packet Specification v1.0.
    // 이 구간은 TCP가 아니라 UDP로만 오갑니다 — 헤더도 8바이트입니다
    // (<see cref="UdpPacketHeader"/>).
    //
    // 3001 CreateGameSessionRequest / 3002 CreateGameSessionResponse는 명세가 "기존
    // 예약"으로 적어 두었으나 클라이언트에도 서버에도 구현이 없어 비워 둡니다. 번호는
    // 다른 용도로 재사용하지 않습니다.

    UpdateCharacterStateRequest = 3003,       // C2S  UDP  약 30Hz
    RoomCharacterSnapshotNotification = 3004, // S2C  UDP  약 30Hz Broad

    // 3005 ~ 3099 : Movement 보정 및 UDP session 등록 예약

    // 패키지 초안의 3101~3104는 기존 저장소 예약 구간과 충돌하므로 3200번대로 옮깁니다.
    PlayerInputBatchRequest = 3200,          // C2S UDP
    PlayerInputBatchNotification = 3201,     // Relay -> Host UDP
    HostWorldSnapshotRequest = 3202,         // Host -> Relay UDP
    WorldSnapshotNotification = 3203,        // Relay -> Clients UDP

    // 3100 ~ 3199 : 구형 Player Action / Emote 확장 예약. 공통 상호작용은
    // host-authority 공통 계약과 함께 7000번대로 이동했습니다.

    // ------------------------------------------- Common Authority (7000~7099)
    // 공유 상태를 바꾸는 저빈도 명령/결과이므로 모두 TCP입니다. 3000번대 UDP 이동
    // snapshot과 섞지 않습니다.

    CharacterInteractionRequest = 7000,      // C2S  TCP
    CharacterInteractionResponse = 7001,     // S2C  TCP
    CharacterInteractionNotification = 7002, // Broad TCP

    // 7003 ~ 7019 : routed interaction / host result 확장 예약
    HostObjectSpawnRequest = 7020,            // Host -> Relay TCP (계약 예약)
    ObjectSpawnNotification = 7021,           // Relay -> Clients TCP (계약 예약)
    HostObjectDespawnRequest = 7022,          // Host -> Relay TCP (계약 예약)
    ObjectDespawnNotification = 7023,         // Relay -> Clients TCP (계약 예약)
    // 7024 ~ 7039 : object state / attach / ownership 확장 예약
    HostStateEffectApplyRequest = 7040,       // Host -> Relay TCP (계약 예약)
    StateEffectAppliedNotification = 7041,    // Relay -> Clients TCP (계약 예약)
    HostStateEffectRemoveRequest = 7042,      // Host -> Relay TCP (계약 예약)
    StateEffectRemovedNotification = 7043,    // Relay -> Clients TCP (계약 예약)
    // 7044 ~ 7059 : effect stack / refresh / dispel 확장 예약
    HostGameLifecycleRequest = 7060,          // Host -> Relay TCP (계약 예약)
    GameLifecycleNotification = 7061,         // Relay -> Clients TCP (계약 예약)
    GameLifecycleReadyRequest = 7062,         // Client -> Relay TCP (계약 예약)
    GameLifecycleReadyNotification = 7063,    // Relay -> Host TCP (계약 예약)
    // 7064 ~ 7099 : result / recovery / baseline 확장 예약

    // 8000 ~ 8999 : 예약
    // 9000 ~ 9999 : Common / System 권위 협상·시계·baseline·복구 예약

    // ------------------------------------ Communication / Chat / Voice (10000~10999)
    ChatRequest = 10000,                 // C2S
    ChatNotification = 10001,            // S2C Broad
    VoiceTokenRequest = 10002,           // C2S
    VoiceTokenResponse = 10003,          // S2C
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

/// <summary>
/// UDP Wire 헤더 규격입니다. <b>TCP와 크기가 다릅니다</b> — TCP는 4바이트
/// (<see cref="PacketHeader"/>), UDP는 8바이트입니다.
/// </summary>
/// <remarks>
/// TCP는 byte stream을 잘라내기 위해 <c>size</c>가 필요하지만 UDP는 datagram 경계가
/// 이미 보존되므로 <c>size</c>를 길이 <b>검증</b>에만 쓰고, 남는 4바이트를
/// <c>sequence</c>에 배정합니다. 이 값이 명세의 <c>SnapshotSequence</c>이며 구형·중복
/// datagram 판별의 근거입니다.
///
/// <code>
/// Offset 0 : uint16 size      — 헤더를 포함한 datagram 전체 크기
/// Offset 2 : uint16 packetId
/// Offset 4 : uint32 sequence  — 송신자별 증가 순번
/// </code>
///
/// UDP 코드에서 <see cref="PacketHeader.Size"/>를 쓰면 payload가 4바이트 밀립니다.
/// 반드시 이 클래스를 쓰십시오.
/// </remarks>
public static class UdpPacketHeader
{
    public const int Size = 8;

    /// <summary><c>size</c>가 <c>uint16</c>이므로 단일 datagram의 절대 상한입니다.</summary>
    public const int MaxPacketSize = ushort.MaxValue;

    public const int MaxPayloadSize = MaxPacketSize - Size;

    /// <summary>
    /// IP fragmentation을 피하기 위한 권장 datagram 상한입니다. 조각 하나만 유실돼도
    /// datagram 전체가 폐기되므로 wire 상한과는 별개로 이 값을 씁니다
    /// (<c>UDPNetworkStructure.md</c> §4).
    /// </summary>
    public const int RecommendedMaxDatagramSize = 1200;

    public const int RecommendedMaxPayloadSize = RecommendedMaxDatagramSize - Size;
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
