using System;

/// <summary>
/// 서버 <c>Packets/Common/PacketIdentifier.h</c>와 공유하는 패킷 번호입니다.
/// Host-authority 번호는 클라이언트 선행 계약이며 서버 구현 전에 같은 값으로 추가해야
/// 합니다. 값을 바꾸면 Wire 계약이 깨지므로 서버 헤더와 함께 수정해야 합니다.
///
/// Decimal 대역은 <c>SSketch_PlayerMovement_UDP_Packet_Specification.docx</c>의 기존 표와
/// 현재 프로젝트의 확정 확장 대역을 함께 따릅니다.
/// <list type="bullet">
/// <item>0000~0999: Communication / Connection</item>
/// <item>1000~1999: Room / Lobby</item>
/// <item>2000~2999: InGame</item>
/// <item>7000~7999: Object Interaction</item>
/// </list>
/// </summary>
public enum PacketId : ushort
{
    // ------------------------------------- Communication / Connection (0000~0999)
    ChatRequest = 800,                    // C2S
    ChatNotification = 801,               // S2C Broad
    VoiceTokenRequest = 802,              // C2S
    VoiceTokenResponse = 803,             // S2C
    VoiceIdentityNotification = 804,      // S2C
    VoiceMemberListRequest = 805,         // C2S
    VoiceMemberListResponse = 806,        // S2C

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
    RoomJoinNotification = 1006,         // S2C Broad
    RoomLeaveRequest = 1007,             // C2S
    RoomLeaveNotification = 1008,        // S2C Broad
    RoomDeletedNotification = 1009,      // S2C Broad
    GameReadyRequest = 1010,             // C2S
    GameReadyResponse = 1011,            // S2C
    GameReadyNotification = 1012,        // S2C Broad
    PlayerKickRequest = 1013,            // C2S
    PlayerKickResponse = 1014,           // S2C
    PlayerKickNotification = 1015,       // S2C Broad
    GameStartRequest = 1016,             // C2S
    GameStartResponse = 1017,            // S2C
    GameStartNotification = 1018,        // S2C Broad
    PlayerSkinChangeRequest = 1019,      // C2S
    RoomLeaveResponse = 1020,            // S2C
    HostChangedNotification = 1021,      // S2C Broad
    PlayerSkinChangeResponse = 1022,     // S2C
    PlayerSkinChangeNotification = 1023, // S2C Broad
    RoomFindByCodeRequest = 1024,        // C2S
    RoomFindByCodeResponse = 1025,       // S2C

    // ----------------------------------------------------------- InGame (2000~2999)

    // 2000~2099: Player State
    PlayerInputBatchRequest = 2000,       // C2S UDP 30Hz, InputCommand 1~8개
    PlayerInputBatchNotification = 2001,  // S2C UDP (Host only)
    HostWorldSnapshotRequest = 2002,      // C2S UDP (Host only) 30Hz
    WorldSnapshotNotification = 2003,     // S2C UDP Broad

    // 2100~2199: Day Phase / Drawing
    //
    // 서버(`Packets/Draw/DrawPacket.h`)와 같은 뜻입니다. 예전에는 같은 번호를 호스트 권위
    // 캔버스 명령(C2H/H2C, 리스·리비전)으로 썼는데, 서버가 C2S 중계로 구현해 병합하면서
    // 번호는 같고 뜻만 다른 상태가 됐습니다. 팀 관례가 서버 쪽이라 클라이언트를 맞췄고,
    // 그 결과 그림의 권위가 Unity 호스트에서 C++ 서버로 옮겨갑니다.
    //
    // 헤더도 8바이트가 아니라 4바이트입니다 — HostDrawingProtocol.HeaderSize 참고.
    DrawStrokeChunkRequest = 2100,        // C2S
    DrawStrokeChunkNotification = 2101,   // S2C Broad
    DrawClearRequest = 2102,              // C2S
    DrawClearNotification = 2103,         // S2C Broad
    DrawUndoRequest = 2104,               // C2S
    DrawUndoNotification = 2105,          // S2C Broad

    // 2200~2299: Night Phase

    // 2300~2399: Dawn Phase / Evaluation
    //
    // 아침 상호 평가입니다. 표준안에는 점수를 싣는 자리가 없어 처음에는 WorldCommand
    // (2707)의 명령 kind 17과 WorldTransaction(2710)의 변경 kind 17로 만들었는데, 팀이
    // "평가는 2300번대 전용 패킷"으로 정해 여기로 옮겼습니다 — 드로잉(2100/2101)과 같은
    // 관례입니다. 그 결과 점수 집계 주체가 Unity 호스트에서 C++ 서버로 바뀝니다.
    SubmitReviewRequest = 2300,               // C2S
    EvaluationResultNotification = 2301,      // S2C Broad

    // 2302 MatchRankingNotification 과 2303 DeathmatchResultRequest 는 이 파일 아래쪽
    // (2900번대 주석 밑)에 있습니다. 여기만 보고 비어 있다고 착각하지 마십시오.
    //
    // 2304/2305 는 아직 팀 계약이 아닙니다 — AI 판정을 호스트에서 한 번만 내고 방에
    // 뿌리기 위한 로컬 실험이며, 설계는 커밋되지 않는
    // Client/Docs/Project/Dev/AiVerdictLocal/PACKET_DESIGN.md 에 있습니다.
    // PACKET_SPEC.md 와 C++ 코덱 확정은 역할 A 합의 후입니다.
    HostAiVerdictRequest = 2304,              // C2S (현재 호스트만)
    AiVerdictNotification = 2305,             // S2C Broad

    // 2400~2499: Object
    HostObjectSpawnRequest = 2400,           // C2S (Host only)
    ObjectSpawnNotification = 2401,          // S2C Broad
    HostObjectDespawnRequest = 2402,         // C2S (Host only)
    ObjectDespawnNotification = 2403,        // S2C Broad
    ObjectInteractionRequest = 2404,         // C2S
    HostObjectInteractionNotification = 2405,// S2C (Host only)
    HostObjectInteractionResultRequest = 2406, // C2S (Host only)
    ObjectInteractionResponse = 2407,        // S2C (requester only)
    HostObjectStateCommitRequest = 2408,     // C2S (Host only)
    ObjectStateCommitNotification = 2409,    // S2C Broad / owner-filtered records

    // 2414/2415 는 그림 소유권입니다. 2410~2413 은 비어 있는데, 서버(역할 A)의
    // PacketIdentifier.h 가 그렇게 잡혀 있어 그대로 맞춥니다 — 번호는 역할 A 소유입니다.
    ArtworkHouseEntryRequest = 2414,         // C2S (Host only)
    ArtworkOwnershipNotification = 2415,     // S2C Broad

    // 구형 클라이언트 제안 DTO를 참조하는 에디터 테스트의 컴파일 호환용 별칭입니다.
    // 새 송수신 경로에서는 절대 사용하지 말고 위의 2404~2409 이름을 사용합니다.
    [Obsolete("Use ObjectInteractionRequest.")]
    WorldObjectCommandRequest = ObjectInteractionRequest,
    [Obsolete("Use HostObjectInteractionNotification.")]
    WorldObjectCommandResponse = HostObjectInteractionNotification,
    [Obsolete("Use HostObjectInteractionResultRequest.")]
    WorldObjectChangedNotification = HostObjectInteractionResultRequest,
    [Obsolete("Use ObjectInteractionResponse.")]
    WorldObjectSnapshotNotification = ObjectInteractionResponse,

    // 2500~2599: Host
    ProtocolCapabilityRequest = 2500,         // C2S
    ProtocolCapabilityResponse = 2501,        // S2C
    AuthorityContextNotification = 2502,      // S2C
    SimulationReadyRequest = 2503,            // C2S
    MembershipChangeNotification = 2504,      // S2C (Host only)
    HostClockProbeRequest = 2505,              // C2S UDP
    HostClockProbeNotification = 2506,         // S2C UDP (Host only)
    HostClockReplyRequest = 2507,              // C2S UDP (Host only)
    HostClockProbeResponse = 2508,             // S2C UDP
    HostMigrationSeedNotification = 2509,      // S2C TCP (selected Host only)
    HostMigrationReadyRequest = 2510,           // C2S TCP (selected Host only)
    // 2600~2699: LifeCycle
    SimulationStartedNotification = 2600,     // S2C Broad
    SimulationEndedNotification = 2601,       // S2C Broad

    // 2700~2999: Common
    CharacterInteractionRequest = 2700,       // C2S
    CharacterInteractionResponse = 2701,      // S2C
    CharacterInteractionNotification = 2702,  // S2C Broad

    HostStateEffectApplyRequest = 2703,        // C2S (Host only)
    StateEffectAppliedNotification = 2704,     // S2C Broad
    HostStateEffectRemoveRequest = 2705,       // C2S (Host only)
    StateEffectRemovedNotification = 2706,     // S2C Broad
    C2HAttackResultRequest = 2707,             // C2H (현재 물리 Host만 송신)
    AttackResultNotification = 2708,           // S2C Broad
    HostWorldTransactionRequest = 2709,       // H2C
    WorldTransactionNotification = 2710,      // H2C Broad
    WorldCommandResponse = 2711,              // H2C
    HostCommandResultRequest = 2712,          // H2C

    // 구형 서버 호환. 2900 GameLoop를 관측한 뒤에는 런타임 Phase 근거로 사용하지 않습니다.
    GamePhaseUpdateNotification = 2800,       // S2C Broad

    // 2900~2999: Server Authoritative GameLoop
    NightItemGrantedNotification = 2200,     // S2C TCP Broad
    MatchRankingNotification = 2302,         // S2C Broad
    DeathmatchResultRequest = 2303,          // C2S (현재 호스트만)
    GameLoopStartNotification = 2900,         // S2C Broad
    GameLoopEndNotification = 2901,           // S2C Broad
    GameRoundStartNotification = 2902,        // S2C Broad
    GameRoundEndNotification = 2903,          // S2C Broad
    GamePhaseStartNotification = 2904,        // S2C Broad
    GamePhaseEndNotification = 2905,          // S2C Broad
    GamePhaseTransitionNotification = 2906,   // S2C Broad
    GamePhaseTransitionReadyRequest = 2907,   // C2S
    GamePhaseTransitionReadyNotification = 2908, // S2C Broad
    // ------------------------------------------------ Legacy wire fixture (runtime 비활성)
    UpdateCharacterStateRequest = 3003,
    RoomCharacterSnapshotNotification = 3004,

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
    /// 기존 서버 TCP 헤더에는 sequence 필드가 없어 legacy TCP 수신에서는 0입니다.
    /// 새 drawing/world v3 TCP 및 UDP에서는 수신한 sequence를 유지합니다.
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
