using System;
using System.Collections.Generic;

/*
 * 통신 설계 표준안(SSketch 호스트 권위 전환 v3, protocol_manifest.json)의 wire DTO입니다.
 *
 * offset 표를 그대로 옮겼습니다. 표준안 구조체는 전부 pack(1)이라 정렬 패딩이 없고,
 * 예를 들어 CharacterStateRecord는 offset 54의 u8 다음 55에 u16이 옵니다. 이 파일과
 * 코덱은 그 배치를 그대로 지킵니다 — C# struct layout에 기대지 않고 바이트를 직접 씁니다.
 *
 * 이 파일에는 Unity 타입이 없습니다 (HowToUseNetworkClasses.md §13.3). Vector3 대신
 * float 셋을 쓰는 것은 취향이 아니라 규칙이며, 도메인 타입 변환은 기능 서비스 경계에서
 * 합니다.
 *
 * 표준안이 EntityId를 uint32로 정의하므로 이 계층도 uint를 씁니다. 기존 3003/3004
 * 경로의 ushort EntityId와는 다른 번호 공간이며, 섞어 쓰지 않습니다.
 */

// ------------------------------------------------------------------ 공통 구조

/// <summary>
/// 표준안 <c>WorldContext</c>(12 bytes)입니다. 모든 호스트 권위 패킷의 머리에 붙어
/// "어느 방의 몇 번째 월드, 몇 번째 권위 임대인가"를 고정합니다.
/// </summary>
/// <remarks>
/// 이 값이 없으면 이전 매치의 늦은 datagram이 새 매치의 상태를 덮어씁니다. 수신 측은
/// 상태를 바꾸기 <b>전에</b> 세 값을 모두 대조해야 합니다.
/// </remarks>
public readonly struct HostWorldContext : IEquatable<HostWorldContext>
{
    public HostWorldContext(uint roomIdentifier, uint worldEpoch, uint authorityEpoch)
    {
        RoomIdentifier = roomIdentifier;
        WorldEpoch = worldEpoch;
        AuthorityEpoch = authorityEpoch;
    }

    /// <summary>현재 방 ID입니다. Session 매핑과 대조합니다.</summary>
    public uint RoomIdentifier { get; }

    /// <summary>매치/월드 incarnation입니다. 새 월드에서 바뀝니다.</summary>
    public uint WorldEpoch { get; }

    /// <summary>권위 임대 세대입니다. 이전 호스트가 보낸 패킷을 막는 fencing 값입니다.</summary>
    public uint AuthorityEpoch { get; }

    public bool IsValid => RoomIdentifier != 0 && WorldEpoch != 0;

    public bool Equals(HostWorldContext other) =>
        RoomIdentifier == other.RoomIdentifier &&
        WorldEpoch == other.WorldEpoch &&
        AuthorityEpoch == other.AuthorityEpoch;

    public override bool Equals(object obj) => obj is HostWorldContext other && Equals(other);

    public override int GetHashCode() =>
        unchecked((int)(RoomIdentifier * 486187739u ^ WorldEpoch * 2654435761u ^ AuthorityEpoch));

    public override string ToString() =>
        $"room {RoomIdentifier} / world {WorldEpoch} / authority {AuthorityEpoch}";

    public static bool operator ==(HostWorldContext left, HostWorldContext right) => left.Equals(right);
    public static bool operator !=(HostWorldContext left, HostWorldContext right) => !left.Equals(right);
}

// ------------------------------------------------------------------ enum 계약

/// <summary>
/// 한 tick 내내 눌려 있는 입력입니다 (<c>InputCommand.heldButtons</c>).
/// </summary>
[Flags]
public enum HeldInputButtons : ushort
{
    None = 0,
    Sprint = 1 << 0,
    InteractHold = 1 << 1,

    /// <summary>조준 중입니다. 이 비트가 서 있는 tick에서 호스트는 캐릭터가 이동 방향이
    /// 아니라 <c>aimYaw</c> 방향을 보도록 확정합니다.
    ///
    /// 각도만으로는 부족합니다 — <c>aimYaw</c>는 조준 여부와 무관하게 늘 실려 오므로,
    /// "지금 저 각도를 봐야 하는가"는 이 비트만 답합니다(PACKET_SPEC.md §9.4).</summary>
    Aiming = 1 << 2,

    /// <summary>이 계약이 정의한 비트 전부입니다. 나머지는 예약이며 수신 시 버립니다.</summary>
    Known = Sprint | InteractHold | Aiming
}

/// <summary>
/// 그 tick에 <b>새로</b> 눌린 입력입니다 (<c>InputCommand.pressedButtons</c>).
/// </summary>
/// <remarks>
/// held와 분리된 이유는 edge가 유실되면 안 되기 때문입니다. 30Hz 송신 사이에 눌렀다 뗀
/// 점프는 held로는 표현되지 않습니다. 표준안이 "jump/fire edge는 재사용하지 않는다"고
/// 정한 것도 같은 이유입니다.
/// </remarks>
[Flags]
public enum PressedInputButtons : ushort
{
    None = 0,
    Jump = 1 << 0,
    Fire = 1 << 1,

    Known = Jump | Fire
}

/// <summary>
/// 호스트가 확정한 캐릭터의 지속 상태입니다 (<c>CharacterStateRecord.flags</c>).
/// </summary>
[Flags]
public enum HostCharacterFlags : ushort
{
    None = 0,
    Grounded = 1 << 0,
    Sprinting = 1 << 1,
    Jumping = 1 << 2,
    Falling = 1 << 3,
    Stunned = 1 << 4,
    Carrying = 1 << 5,

    /// <summary>
    /// 이 tick의 위치가 연속 이동이 아니라 순간이동이라는 표시입니다. 보간하지 말고
    /// 그대로 붙이라는 뜻입니다.
    /// </summary>
    Teleport = 1 << 6,

    Known = Grounded | Sprinting | Jumping | Falling | Stunned | Carrying | Teleport
}

/// <summary>캐릭터가 지금 어떤 조작 모드인지입니다 (<c>movementMode</c>).</summary>
public enum HostMovementMode : byte
{
    Normal = 0,
    Stunned = 1,
    Vehicle = 2,
    Spectator = 3
}

/// <summary>동적 물체/투사체의 물리 상태 표시입니다 (<c>BodyStateRecord.flags</c>).</summary>
[Flags]
public enum HostBodyFlags : ushort
{
    None = 0,
    Sleeping = 1 << 0,
    Kinematic = 1 << 1,
    Teleport = 1 << 2,

    Known = Sleeping | Kinematic | Teleport
}

/// <summary>
/// 월드 트랜잭션 안의 변경 레코드 종류입니다 (표준안 <c>changes</c> 표).
/// </summary>
/// <remarks>
/// 클라이언트는 모르는 종류를 <b>버리되 연결을 끊지 않습니다.</b> ChangeHeader가 길이를
/// 함께 싣기 때문에 모르는 레코드도 정확히 건너뛸 수 있습니다. 이것이 종류마다 패킷을
/// 새로 파지 않고 트랜잭션 하나로 묶는 이유입니다.
/// </remarks>
public enum WorldChangeKind : ushort
{
    None = 0,
    Spawn = 1,
    Despawn = 2,
    Inventory = 3,
    Painting = 4,
    MotionEffect = 5,
    Shot = 6,
    Door = 7,
    Attempt = 8,
    EditLease = 9,
    Phase = 10,
    ItemOffer = 11,
    StatusEffect = 12,
    Vehicle = 13,
    Projectile = 14,
    QteChallenge = 15,
    ThiefConfirmed = 16
}

/// <summary>
/// <c>WorldCommandRequest</c>(2707)의 <c>commandKind</c>입니다 (표준안
/// <c>WorldCommandKind</c>).
/// </summary>
/// <remarks>
/// <para>
/// <b>변경 종류(<see cref="WorldChangeKind"/>)와 완전히 별개의 번호 공간입니다.</b>
/// 같은 숫자가 양쪽에서 다른 뜻입니다 — 명령 10은 "캔버스 편집 시작"이고 변경 10은
/// "페이즈 전환"입니다. 이것을 모르고 한쪽 표만 보면 번호가 비어 있다고 착각합니다.
/// </para>
/// <para>
/// 드로잉 담당이 <c>DrawingService</c>에서 10·11을 숫자 그대로 씁니다. 이 열거형은
/// 그 코드를 바꾸지 않고 <b>번호 공간 전체를 한곳에 적어 두기 위한</b> 것입니다 —
/// 다음 사람이 빈 번호를 찾을 때 표준안 헤더를 열지 않아도 되게.
/// </para>
/// </remarks>
public enum HostWorldCommandKind : ushort
{
    None = 0,
    Interact = 1,
    PickupItem = 2,
    DropItem = 3,
    UseNonFireItem = 4,
    SelectItem = 5,
    BeginTheft = 6,
    CancelTheft = 7,
    DropPainting = 8,
    PlacePainting = 9,
    BeginCanvasEdit = 10,
    EndCanvasEdit = 11,
    InstallDefense = 12,
    BeginBreakIn = 13,
    QteInput = 14,
    CancelBreakIn = 15,
    ReportThief = 16
}

/// <summary>표준안 <c>HostResultCode</c>입니다. 기존 <c>PacketResultCode</c>와 별개입니다.</summary>
public enum HostResultCode : ushort
{
    Success = 0,
    InvalidPacket = 1,
    VersionMismatch = 2,
    WrongEpoch = 3,
    NotAuthority = 4,
    NotOwner = 5,
    UnknownEntity = 6,
    InvalidTick = 7,
    RevisionMismatch = 8,
    DeniedByState = 9,
    Cooldown = 10,
    OutOfRange = 11,
    NotAvailable = 12,
    Expired = 13,
    ResyncRequired = 14,
    HostUnavailable = 15,
    Unsupported = 16,
    Pending = 17,
    RateLimited = 18
}

/// <summary>시뮬레이션이 끝난 이유입니다 (<c>SimulationEndedPacket.reason</c>).</summary>
public enum SimulationEndReason : ushort
{
    Unknown = 0,
    HostLeft = 1,
    HostStalled = 2,
    ProtocolFailure = 3,
    NormalEnd = 4
}

/// <summary>2602/2603이 확정하는 인게임 단계입니다.</summary>
public enum AuthorityGamePhase : byte
{
    Loading = 0,
    BaselineReady = 1,
    Countdown = 2,
    Playing = 3,
    Result = 4,
    Teardown = 5
}

/// <summary>발사 방식입니다 (<c>ShotChange.attackMode</c>).</summary>
public enum HostAttackMode : byte
{
    Melee = 0,
    Hitscan = 1,
    Projectile = 2
}

/// <summary>Spawn된 Entity의 종류입니다 (<c>SpawnChange.entityKind</c>).</summary>
public enum HostEntityKind : ushort
{
    None = 0,
    Player = 1,
    Item = 2,
    Painting = 3,
    Projectile = 4,
    Door = 5,
    Vehicle = 6,
    Effect = 7
}

// ------------------------------------------------------------------ 크기 상수

/// <summary>
/// 표준안 offset 표에서 뽑은 고정 크기입니다.
/// </summary>
/// <remarks>
/// <b>여기의 Body 크기는 헤더를 제외한 payload 기준입니다.</b> 표준안 표의 size는 8바이트
/// 헤더를 포함하므로 그대로 쓰면 8바이트씩 어긋납니다. 코덱은 payload만 다루기 때문에
/// 뺀 값을 씁니다.
/// </remarks>
public static class HostAuthorityProtocol
{
    /// <summary>표준안이 제안한 protocol version입니다.</summary>
    public const ushort ProtocolVersion = 4;

    /// <summary>표준안이 제안한 schema version입니다.</summary>
    public const ushort SchemaVersion = 3;

    /// <summary>서버 <c>HostAuthorityPacket::SchemaHash</c>와 반드시 같아야 합니다.</summary>
    public const ulong SchemaHash = 0x53534B4452370003UL;

    public const int WorldContextSize = 12;
    public const int Vector3Size = 12;
    public const int QuaternionSize = 16;

    /// <summary>표준안 <c>InputCommand</c> 한 건입니다.</summary>
    public const int InputCommandSize = 36;

    /// <summary>2000 payload의 고정부입니다 — world(12) + actorEntityId(4) + commandCount(1).</summary>
    public const int InputBatchPrefixBodySize = WorldContextSize + 4 + 1;

    /// <summary>표준안이 정한 한 batch의 명령 수 상한입니다.</summary>
    public const int MaximumCommandsPerBatch = 8;

    /// <summary>표준안 <c>CharacterStateRecord</c> 한 건입니다.</summary>
    public const int CharacterStateRecordSize = 91;

    /// <summary>표준안 <c>BodyStateRecord</c> 한 건입니다.</summary>
    public const int BodyStateRecordSize = 62;

    /// <summary>2003 payload의 고정부입니다 — world + snapshotId + hostTick + watermark + 4×u8.</summary>
    public const int WorldSnapshotPrefixBodySize = WorldContextSize + 4 + 4 + 4 + 4;

    /// <summary>표준안이 정한 부분 snapshot 수 상한입니다.</summary>
    public const int MaximumSnapshotParts = 32;

    /// <summary>표준안 <c>ChangeHeader</c>입니다 — kind(2) + payloadBytes(2) + audience(4).</summary>
    public const int ChangeHeaderSize = 8;

    /// <summary>2710 payload의 고정부입니다.</summary>
    public const int WorldTransactionPrefixBodySize = WorldContextSize + 4 + 4 + 4 + 8 + 2;

    /// <summary>2505 payload입니다 — world + probeId + actorEntityId + clientSendUs.</summary>
    public const int ClockProbeBodySize = WorldContextSize + 4 + 4 + 8;

    /// <summary>2508 payload입니다.</summary>
    public const int ClockReplyBodySize = WorldContextSize + 4 + 4 + 8 + 8 + 8 + 4 + 8;

    /// <summary>2502 payload입니다.</summary>
    public const int AuthorityContextBodySize = WorldContextSize + 4 + 4 + 2 + 2 + 2 + 4 + 8 + 1;

    /// <summary>2503 payload입니다.</summary>
    public const int SimulationReadyBodySize = WorldContextSize + 8;

    /// <summary>2600 payload입니다.</summary>
    public const int SimulationStartedBodySize = WorldContextSize + 4 + 4;

    /// <summary>2601 payload입니다.</summary>
    public const int SimulationEndedBodySize = WorldContextSize + 2;

    /// <summary>2602/2603 payload입니다 — world + revision + phase + tick + seed.</summary>
    public const int GameLifecycleBodySize = WorldContextSize + 4 + 1 + 4 + 4;

    /// <summary>2604 payload입니다 — world + lifecycleRevision + baselineRevision + ready.</summary>
    public const int GameLifecycleReadyRequestBodySize = WorldContextSize + 4 + 4 + 1;

    /// <summary>2605 payload입니다 — 2604에 actorEntityId(uint16)를 더합니다.</summary>
    public const int GameLifecycleReadyNotificationBodySize =
        WorldContextSize + 2 + 4 + 4 + 1;

    /// <summary>
    /// 한 datagram에 담을 수 있는 CharacterStateRecord 수의 <b>구조적</b> 상한입니다.
    /// </summary>
    /// <remarks>
    /// 표준안은 characterCount를 "0~4"로 적지만 그 4는 <b>기획 정원</b>이지 wire의
    /// 성질이 아닙니다. 코덱에 정원을 박으면 인원이 늘어나는 순간 정상 패킷을 거부하게
    /// 되므로, 코덱은 MTU 예산만 강제하고 "이 방에 몇 명이어야 하는가"는 방 상태를 아는
    /// 기능 서비스가 검사합니다 (기존 3004 코덱과 같은 판단입니다).
    /// </remarks>
    public static readonly int MaximumCharactersPerDatagram =
        (UdpPacketHeader.RecommendedMaxPayloadSize - WorldSnapshotPrefixBodySize) /
        CharacterStateRecordSize;

    /// <summary>한 datagram에 담을 수 있는 BodyStateRecord 수의 구조적 상한입니다.</summary>
    public static readonly int MaximumBodiesPerDatagram =
        (UdpPacketHeader.RecommendedMaxPayloadSize - WorldSnapshotPrefixBodySize) /
        BodyStateRecordSize;

    /// <summary>
    /// <c>aimYaw</c> 인코딩입니다 — 0~65535가 한 바퀴입니다.
    /// </summary>
    public static ushort EncodeAimYaw(float degrees)
    {
        if (float.IsNaN(degrees) || float.IsInfinity(degrees)) return 0;

        float wrapped = degrees % 360f;
        if (wrapped < 0f) wrapped += 360f;

        // 반올림 결과가 65536이면 0으로 접습니다. 359.999도와 0도는 같은 방향이므로
        // 이 접힘은 오차가 아니라 정확한 표현입니다.
        int raw = (int)Math.Round(wrapped * 65536.0 / 360.0);
        return unchecked((ushort)(raw & 0xFFFF));
    }

    /// <summary><c>aimYaw</c>를 도로 되돌립니다.</summary>
    public static float DecodeAimYaw(ushort raw) => (float)(raw * 360.0 / 65536.0);

    /// <summary><c>aimPitch</c> 인코딩입니다 — 도 단위 ×100, -9000~9000으로 clamp합니다.</summary>
    public static short EncodeAimPitch(float degrees)
    {
        if (float.IsNaN(degrees)) return 0;

        double scaled = Math.Round(degrees * 100.0);
        if (scaled > 9000.0) scaled = 9000.0;
        else if (scaled < -9000.0) scaled = -9000.0;
        return (short)scaled;
    }

    /// <summary><c>aimPitch</c>를 도로 되돌립니다.</summary>
    public static float DecodeAimPitch(short raw) => raw * 0.01f;

    /// <summary><c>viewOrigin</c> 인코딩입니다 — m를 cm로 바꿔 int16에 담습니다(±327m).
    /// 카메라는 캐릭터에서 몇 m 안에 있으므로 범위는 충분하고, cm 해상도면
    /// 조준 오차가 사실상 보이지 않습니다.</summary>
    public static short EncodeViewOrigin(float meters)
    {
        if (float.IsNaN(meters)) return 0;

        double scaled = Math.Round(meters * 100.0);
        if (scaled > short.MaxValue) scaled = short.MaxValue;
        else if (scaled < short.MinValue) scaled = short.MinValue;
        return (short)scaled;
    }

    /// <summary><c>viewOrigin</c>을 m로 되돌립니다.</summary>
    public static float DecodeViewOrigin(short raw) => raw * 0.01f;

    /// <summary>
    /// <c>moveX</c>/<c>moveZ</c> 인코딩입니다 — -1~1을 -127~127로 옮깁니다.
    /// </summary>
    /// <remarks>
    /// -128을 쓰지 않는 이유는 대칭성입니다. -128까지 쓰면 왼쪽이 오른쪽보다 1/127만큼
    /// 빨라지고, 그 차이는 "가만히 두면 캐릭터가 왼쪽으로 흐른다"로 나타납니다.
    /// </remarks>
    public static sbyte EncodeMoveAxis(float value)
    {
        if (float.IsNaN(value)) return 0;
        if (value > 1f) value = 1f;
        else if (value < -1f) value = -1f;

        int scaled = (int)Math.Round(value * 127.0);
        if (scaled > 127) scaled = 127;
        else if (scaled < -127) scaled = -127;
        return (sbyte)scaled;
    }

    /// <summary><c>moveX</c>/<c>moveZ</c>를 -1~1로 되돌립니다.</summary>
    public static float DecodeMoveAxis(sbyte value) => value / 127f;
}

// ------------------------------------------------------------------ 2000 입력 batch

/// <summary>
/// 한 tick의 입력 명령입니다 (v4.1 <c>InputCommand</c>, 30 bytes).
/// </summary>
/// <remarks>
/// <b>같은 tick의 명령 내용은 불변입니다.</b> 재전송할 때 값을 다시 만들면 호스트가 이미
/// 확정한 tick과 어긋납니다. 그래서 이 타입은 readonly struct이고, 클라이언트는 만든
/// 명령을 history에 그대로 보관했다가 다시 실어 보냅니다.
/// </remarks>
public readonly struct PlayerInputCommand
{
    public PlayerInputCommand(
        uint inputTick,
        sbyte moveX,
        sbyte moveZ,
        ushort aimYaw,
        short aimPitch,
        HeldInputButtons heldButtons,
        PressedInputButtons pressedButtons,
        uint shotIdentifier,
        uint viewTick,
        uint equippedObjectEntityIdentifier = 0,
        uint equipmentRevision = 0,
        short viewOriginX = 0,
        short viewOriginY = 0,
        short viewOriginZ = 0)
    {
        InputTick = inputTick;
        MoveX = moveX;
        MoveZ = moveZ;
        AimYaw = aimYaw;
        AimPitch = aimPitch;
        HeldButtons = heldButtons;
        PressedButtons = pressedButtons;
        ShotIdentifier = shotIdentifier;
        ViewTick = viewTick;
        EquippedObjectEntityIdentifier = equippedObjectEntityIdentifier;
        EquipmentRevision = equipmentRevision;
        ViewOriginX = viewOriginX;
        ViewOriginY = viewOriginY;
        ViewOriginZ = viewOriginZ;
    }

    /// <summary>호스트 시간축에서 이 입력을 적용할 목표 tick입니다.</summary>
    public uint InputTick { get; }

    /// <summary>월드 X 입력 -127~127입니다. 카메라 기준 입력은 송신 전에 변환합니다.</summary>
    public sbyte MoveX { get; }

    /// <summary>월드 Z 입력 -127~127입니다.</summary>
    public sbyte MoveZ { get; }

    /// <summary>0~65535가 한 바퀴인 조준 yaw입니다.</summary>
    public ushort AimYaw { get; }

    /// <summary>도 단위 ×100의 조준 pitch입니다 (-9000~9000).</summary>
    public short AimPitch { get; }

    /// <summary>조준선이 나가는 원점의 캐릭터 기준 오프셋입니다(cm, 월드 축).
    ///
    /// aimYaw/aimPitch는 방향만 주므로 이 값이 없으면 호스트가 원점을 눈높이로 가정하게 되고,
    /// 견착 카메라는 어깨 너머로 비껴 있어 두 시선이 평행해집니다. 평행선은 만나지
    /// 않으므로 탄착이 조준선에서 일정하게 빗나갑니다(PACKET_SPEC.md §9.4).</summary>
    public short ViewOriginX { get; }
    public short ViewOriginY { get; }
    public short ViewOriginZ { get; }

    public HeldInputButtons HeldButtons { get; }
    public PressedInputButtons PressedButtons { get; }

    /// <summary>Fire edge일 때 actor별 단조 증가 번호이며, 그 외에는 0입니다.</summary>
    public uint ShotIdentifier { get; }

    /// <summary>발사 순간 원격 대상을 어느 시간축으로 보고 있었는지입니다.</summary>
    public uint ViewTick { get; }

    /// <summary>Fire를 만든 순간 장착 중이던 동적 Object입니다.</summary>
    public uint EquippedObjectEntityIdentifier { get; }

    /// <summary>TCP 장비 확정과 UDP Fire의 재정렬을 막는 revision fence입니다.</summary>
    public uint EquipmentRevision { get; }

    public bool HasFire => (PressedButtons & PressedInputButtons.Fire) != 0;
    public bool HasJump => (PressedButtons & PressedInputButtons.Jump) != 0;
}

/// <summary>
/// 2000 — 확정되지 않은 최근 입력들을 30Hz로 올립니다.
/// </summary>
/// <remarks>
/// 한 번에 1~8개를 싣습니다. 유실에 대비해 <b>이미 보낸 명령도 확정 전까지 다시</b>
/// 싣기 때문입니다. 호스트는 tick T에서 각 플레이어의 T 명령 하나만 처리하므로 중복이
/// 추가 이동을 만들지 않습니다.
/// </remarks>
public sealed class PlayerInputBatchRequest : INetworkMessage
{
    public PlayerInputBatchRequest(
        HostWorldContext world, uint actorEntityIdentifier, IReadOnlyList<PlayerInputCommand> commands)
    {
        World = world;
        ActorEntityIdentifier = actorEntityIdentifier;
        Commands = commands ?? throw new ArgumentNullException(nameof(commands));
    }

    public HostWorldContext World { get; }

    /// <summary>C→R에서는 소유자 확인용이고, R→H에서는 서버가 Session으로 확정한 값입니다.</summary>
    public uint ActorEntityIdentifier { get; }

    public IReadOnlyList<PlayerInputCommand> Commands { get; }
}

/// <summary>
/// 2001 — 릴레이 서버가 2000의 actor를 세션 기준으로 확정한 뒤 Unity 호스트에 전달합니다.
/// 본문 배치는 2000과 동일하며, 호스트는 이 메시지만 권위 시뮬레이션 입력으로 사용합니다.
/// </summary>
public sealed class PlayerInputBatchNotification : INetworkMessage
{
    public PlayerInputBatchNotification(
        HostWorldContext world, uint actorEntityIdentifier, IReadOnlyList<PlayerInputCommand> commands)
    {
        World = world;
        ActorEntityIdentifier = actorEntityIdentifier;
        Commands = commands ?? throw new ArgumentNullException(nameof(commands));
    }

    public HostWorldContext World { get; }
    public uint ActorEntityIdentifier { get; }
    public IReadOnlyList<PlayerInputCommand> Commands { get; }
}

// ------------------------------------------------------------------ 2003 월드 스냅샷

/// <summary>
/// 호스트가 확정한 캐릭터 한 명의 상태입니다 (표준안 <c>CharacterStateRecord</c>, 91 bytes).
/// </summary>
public sealed class HostCharacterStateRecord
{
    public HostCharacterStateRecord(
        uint entityIdentifier,
        uint stateRevision,
        uint lastResolvedInputTick,
        float positionX, float positionY, float positionZ,
        float yaw,
        float motorVelocityX, float motorVelocityY, float motorVelocityZ,
        float externalVelocityX, float externalVelocityY, float externalVelocityZ,
        HostCharacterFlags flags,
        HostMovementMode movementMode,
        ushort moveSpeedRateBasisPoints,
        uint stunUntilTick,
        uint nextJumpTick,
        uint jumpBufferUntilTick,
        uint coyoteUntilTick,
        ushort actionIdentifier,
        uint actionSequence,
        uint actionStartTick,
        uint lastEffectIdentifier,
        uint carriedPaintingEntityIdentifier)
    {
        EntityIdentifier = entityIdentifier;
        StateRevision = stateRevision;
        LastResolvedInputTick = lastResolvedInputTick;
        PositionX = positionX;
        PositionY = positionY;
        PositionZ = positionZ;
        Yaw = yaw;
        MotorVelocityX = motorVelocityX;
        MotorVelocityY = motorVelocityY;
        MotorVelocityZ = motorVelocityZ;
        ExternalVelocityX = externalVelocityX;
        ExternalVelocityY = externalVelocityY;
        ExternalVelocityZ = externalVelocityZ;
        Flags = flags;
        MovementMode = movementMode;
        MoveSpeedRateBasisPoints = moveSpeedRateBasisPoints;
        StunUntilTick = stunUntilTick;
        NextJumpTick = nextJumpTick;
        JumpBufferUntilTick = jumpBufferUntilTick;
        CoyoteUntilTick = coyoteUntilTick;
        ActionIdentifier = actionIdentifier;
        ActionSequence = actionSequence;
        ActionStartTick = actionStartTick;
        LastEffectIdentifier = lastEffectIdentifier;
        CarriedPaintingEntityIdentifier = carriedPaintingEntityIdentifier;
    }

    public uint EntityIdentifier { get; }

    /// <summary>운반/기절/순간이동 같은 구조적 상태의 revision입니다.</summary>
    public uint StateRevision { get; }

    /// <summary>
    /// 입력 또는 fallback으로 확정된 tick 경계입니다.
    /// </summary>
    /// <remarks>
    /// <b>수신 ACK가 아닙니다.</b> 클라이언트가 입력 history를 지우는 유일한 근거이며,
    /// "이 tick까지는 호스트가 이미 결론을 냈다"는 뜻입니다.
    /// </remarks>
    public uint LastResolvedInputTick { get; }

    public float PositionX { get; }
    public float PositionY { get; }
    public float PositionZ { get; }

    /// <summary>Y축 몸 방향(도)입니다.</summary>
    public float Yaw { get; }

    /// <summary>조작과 중력 성분입니다. 외력과 중복되지 않습니다.</summary>
    public float MotorVelocityX { get; }
    public float MotorVelocityY { get; }
    public float MotorVelocityZ { get; }

    /// <summary>넉백 등 분리된 외력 성분입니다. 총 속도 = motor + external입니다.</summary>
    public float ExternalVelocityX { get; }
    public float ExternalVelocityY { get; }
    public float ExternalVelocityZ { get; }

    public HostCharacterFlags Flags { get; }
    public HostMovementMode MovementMode { get; }

    /// <summary>10000이 100%입니다. 운반 감속 등 호스트 modifier가 반영됩니다.</summary>
    public ushort MoveSpeedRateBasisPoints { get; }

    /// <summary>기절 종료 tick입니다. 0이면 기절이 아닙니다.</summary>
    public uint StunUntilTick { get; }

    public uint NextJumpTick { get; }
    public uint JumpBufferUntilTick { get; }
    public uint CoyoteUntilTick { get; }

    /// <summary>게임 논리 action 정의입니다. Animator clip hash가 아닙니다.</summary>
    public ushort ActionIdentifier { get; }

    public uint ActionSequence { get; }
    public uint ActionStartTick { get; }

    /// <summary>이 모터에 이미 반영된 마지막 호스트 motion effect ID입니다.</summary>
    public uint LastEffectIdentifier { get; }

    /// <summary>운반 중인 그림 Entity입니다. 없으면 0입니다.</summary>
    public uint CarriedPaintingEntityIdentifier { get; }
}

/// <summary>
/// 동적 물체/투사체 하나의 상태입니다 (표준안 <c>BodyStateRecord</c>, 62 bytes).
/// </summary>
public sealed class HostBodyStateRecord
{
    public HostBodyStateRecord(
        uint entityIdentifier,
        uint stateRevision,
        float positionX, float positionY, float positionZ,
        float rotationX, float rotationY, float rotationZ, float rotationW,
        float linearVelocityX, float linearVelocityY, float linearVelocityZ,
        float angularVelocityX, float angularVelocityY, float angularVelocityZ,
        HostBodyFlags flags)
    {
        EntityIdentifier = entityIdentifier;
        StateRevision = stateRevision;
        PositionX = positionX;
        PositionY = positionY;
        PositionZ = positionZ;
        RotationX = rotationX;
        RotationY = rotationY;
        RotationZ = rotationZ;
        RotationW = rotationW;
        LinearVelocityX = linearVelocityX;
        LinearVelocityY = linearVelocityY;
        LinearVelocityZ = linearVelocityZ;
        AngularVelocityX = angularVelocityX;
        AngularVelocityY = angularVelocityY;
        AngularVelocityZ = angularVelocityZ;
        Flags = flags;
    }

    public uint EntityIdentifier { get; }
    public uint StateRevision { get; }
    public float PositionX { get; }
    public float PositionY { get; }
    public float PositionZ { get; }
    public float RotationX { get; }
    public float RotationY { get; }
    public float RotationZ { get; }
    public float RotationW { get; }
    public float LinearVelocityX { get; }
    public float LinearVelocityY { get; }
    public float LinearVelocityZ { get; }
    public float AngularVelocityX { get; }
    public float AngularVelocityY { get; }
    public float AngularVelocityZ { get; }
    public HostBodyFlags Flags { get; }
}

/// <summary>
/// 2003 — 호스트가 확정한 tick 하나의 월드 상태입니다.
/// </summary>
/// <remarks>
/// 부분(part)으로 쪼개질 수 있지만 <b>재조립을 강제하지 않습니다.</b> 부분 하나만 받아도
/// 그 안의 Entity는 갱신할 수 있습니다. 그래서 최신성 판단은 패킷 단위가 아니라
/// <b>Entity별 hostTick</b>으로 합니다 — 이 점이 기존 3004(방 전체를 한 덩어리로 판단)와
/// 결정적으로 다릅니다.
/// </remarks>
public sealed class WorldSnapshotNotification : INetworkMessage
{
    public WorldSnapshotNotification(
        HostWorldContext world,
        uint snapshotIdentifier,
        uint hostTick,
        uint eventWatermark,
        byte partIndex,
        byte partCount,
        IReadOnlyList<HostCharacterStateRecord> characters,
        IReadOnlyList<HostBodyStateRecord> bodies)
    {
        World = world;
        SnapshotIdentifier = snapshotIdentifier;
        HostTick = hostTick;
        EventWatermark = eventWatermark;
        PartIndex = partIndex;
        PartCount = partCount;
        Characters = characters ?? throw new ArgumentNullException(nameof(characters));
        Bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
    }

    public HostWorldContext World { get; }

    /// <summary>같은 capture에서 나온 부분들을 묶는 ID입니다.</summary>
    public uint SnapshotIdentifier { get; }

    /// <summary>완료된 고정 simulation tick입니다. 서버 relay tick이 아닙니다.</summary>
    public uint HostTick { get; }

    /// <summary>이 상태의 전제가 되는 마지막 world transaction 순번입니다.</summary>
    public uint EventWatermark { get; }

    public byte PartIndex { get; }
    public byte PartCount { get; }

    public IReadOnlyList<HostCharacterStateRecord> Characters { get; }
    public IReadOnlyList<HostBodyStateRecord> Bodies { get; }
}

/// <summary>
/// 2002 — Unity 호스트가 물리 처리까지 끝낸 확정 월드 상태를 릴레이 서버에 올립니다.
/// 서버는 출처와 epoch를 검증한 뒤 같은 본문을 2003로 참가자 전원에게 전달합니다.
/// </summary>
public sealed class HostWorldSnapshotRequest : INetworkMessage
{
    public HostWorldSnapshotRequest(
        HostWorldContext world,
        uint snapshotIdentifier,
        uint hostTick,
        uint eventWatermark,
        byte partIndex,
        byte partCount,
        IReadOnlyList<HostCharacterStateRecord> characters,
        IReadOnlyList<HostBodyStateRecord> bodies)
    {
        World = world;
        SnapshotIdentifier = snapshotIdentifier;
        HostTick = hostTick;
        EventWatermark = eventWatermark;
        PartIndex = partIndex;
        PartCount = partCount;
        Characters = characters ?? throw new ArgumentNullException(nameof(characters));
        Bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
    }

    public HostWorldContext World { get; }
    public uint SnapshotIdentifier { get; }
    public uint HostTick { get; }
    public uint EventWatermark { get; }
    public byte PartIndex { get; }
    public byte PartCount { get; }
    public IReadOnlyList<HostCharacterStateRecord> Characters { get; }
    public IReadOnlyList<HostBodyStateRecord> Bodies { get; }
}

// ------------------------------------------------------------------ 2505~2508 시계

/// <summary>2505 — 호스트 시계와의 왕복을 시작합니다.</summary>
public sealed class HostClockProbeRequest : INetworkMessage
{
    public HostClockProbeRequest(
        HostWorldContext world, uint probeIdentifier, uint actorEntityIdentifier,
        ulong clientSendMicroseconds)
    {
        World = world;
        ProbeIdentifier = probeIdentifier;
        ActorEntityIdentifier = actorEntityIdentifier;
        ClientSendMicroseconds = clientSendMicroseconds;
    }

    public HostWorldContext World { get; }
    public uint ProbeIdentifier { get; }
    public uint ActorEntityIdentifier { get; }

    /// <summary>클라이언트 <b>단조</b> 시계의 t0입니다. 벽시계를 쓰면 NTP 보정에 튑니다.</summary>
    public ulong ClientSendMicroseconds { get; }
}

/// <summary>2506 — 서버가 검증한 시계 probe를 현재 권위 호스트에게 전달합니다.</summary>
public sealed class HostClockProbeNotification : INetworkMessage
{
    public HostClockProbeNotification(
        HostWorldContext world, uint probeIdentifier, uint actorEntityIdentifier,
        ulong clientSendMicroseconds)
    {
        World = world;
        ProbeIdentifier = probeIdentifier;
        ActorEntityIdentifier = actorEntityIdentifier;
        ClientSendMicroseconds = clientSendMicroseconds;
    }

    public HostWorldContext World { get; }
    public uint ProbeIdentifier { get; }
    public uint ActorEntityIdentifier { get; }
    public ulong ClientSendMicroseconds { get; }
}

/// <summary>2507 — 권위 호스트가 완료 tick과 단조 시각을 서버에 돌려줍니다.</summary>
public sealed class HostClockReplyRequest : INetworkMessage
{
    public HostClockReplyRequest(
        HostWorldContext world,
        uint probeIdentifier,
        uint actorEntityIdentifier,
        ulong clientSendMicroseconds,
        ulong hostReceiveMicroseconds,
        ulong hostSendMicroseconds,
        uint hostTick,
        ulong hostTickEndMicroseconds)
    {
        World = world;
        ProbeIdentifier = probeIdentifier;
        ActorEntityIdentifier = actorEntityIdentifier;
        ClientSendMicroseconds = clientSendMicroseconds;
        HostReceiveMicroseconds = hostReceiveMicroseconds;
        HostSendMicroseconds = hostSendMicroseconds;
        HostTick = hostTick;
        HostTickEndMicroseconds = hostTickEndMicroseconds;
    }

    public HostWorldContext World { get; }
    public uint ProbeIdentifier { get; }
    public uint ActorEntityIdentifier { get; }
    public ulong ClientSendMicroseconds { get; }
    public ulong HostReceiveMicroseconds { get; }
    public ulong HostSendMicroseconds { get; }
    public uint HostTick { get; }
    public ulong HostTickEndMicroseconds { get; }
}

/// <summary>2508 — 호스트가 되돌려 준 왕복 측정값입니다.</summary>
public sealed class HostClockProbeResponse : INetworkMessage
{
    public HostClockProbeResponse(
        HostWorldContext world,
        uint probeIdentifier,
        uint actorEntityIdentifier,
        ulong clientSendMicroseconds,
        ulong hostReceiveMicroseconds,
        ulong hostSendMicroseconds,
        uint hostTick,
        ulong hostTickEndMicroseconds)
    {
        World = world;
        ProbeIdentifier = probeIdentifier;
        ActorEntityIdentifier = actorEntityIdentifier;
        ClientSendMicroseconds = clientSendMicroseconds;
        HostReceiveMicroseconds = hostReceiveMicroseconds;
        HostSendMicroseconds = hostSendMicroseconds;
        HostTick = hostTick;
        HostTickEndMicroseconds = hostTickEndMicroseconds;
    }

    public HostWorldContext World { get; }
    public uint ProbeIdentifier { get; }
    public uint ActorEntityIdentifier { get; }

    /// <summary>원 요청의 t0입니다. 그대로 되돌아옵니다.</summary>
    public ulong ClientSendMicroseconds { get; }

    /// <summary>호스트 단조 시계의 t1(수신)입니다.</summary>
    public ulong HostReceiveMicroseconds { get; }

    /// <summary>호스트 단조 시계의 t2(송신)입니다.</summary>
    public ulong HostSendMicroseconds { get; }

    /// <summary><see cref="HostSendMicroseconds"/> 시점에 완료돼 있던 tick입니다.</summary>
    public uint HostTick { get; }

    /// <summary><see cref="HostTick"/>이 끝난 순간의 단조 시각입니다.</summary>
    public ulong HostTickEndMicroseconds { get; }
}

// ------------------------------------------------------------------ 2602~2605 인게임 생명주기

/// <summary>게임 단계와 그 단계가 효력을 갖는 호스트 tick입니다.</summary>
public readonly struct AuthorityGameLifecycleRecord
{
    public AuthorityGameLifecycleRecord(
        uint lifecycleRevision,
        AuthorityGamePhase phase,
        uint effectiveTick,
        uint randomSeed)
    {
        LifecycleRevision = lifecycleRevision;
        Phase = phase;
        EffectiveTick = effectiveTick;
        RandomSeed = randomSeed;
    }

    public uint LifecycleRevision { get; }
    public AuthorityGamePhase Phase { get; }
    public uint EffectiveTick { get; }
    public uint RandomSeed { get; }
}

/// <summary>2602 — 권위 호스트가 중계 서버에 게임 단계 확정을 요청합니다.</summary>
public sealed class HostGameLifecycleRequest : INetworkMessage
{
    public HostGameLifecycleRequest(
        HostWorldContext world, AuthorityGameLifecycleRecord record)
    {
        World = world;
        Record = record;
    }

    public HostWorldContext World { get; }
    public AuthorityGameLifecycleRecord Record { get; }
}

/// <summary>2603 — 서버가 검증한 게임 단계를 모든 클라이언트에 알립니다.</summary>
public sealed class GameLifecycleNotification : INetworkMessage
{
    public GameLifecycleNotification(
        HostWorldContext world, AuthorityGameLifecycleRecord record)
    {
        World = world;
        Record = record;
    }

    public HostWorldContext World { get; }
    public AuthorityGameLifecycleRecord Record { get; }
}

/// <summary>2604 — 클라이언트가 해당 단계의 baseline 적용 완료를 알립니다.</summary>
public sealed class GameLifecycleReadyRequest : INetworkMessage
{
    public GameLifecycleReadyRequest(
        HostWorldContext world,
        uint lifecycleRevision,
        uint baselineRevision,
        bool isReady)
    {
        World = world;
        LifecycleRevision = lifecycleRevision;
        BaselineRevision = baselineRevision;
        IsReady = isReady;
    }

    public HostWorldContext World { get; }
    public uint LifecycleRevision { get; }
    public uint BaselineRevision { get; }
    public bool IsReady { get; }
}

/// <summary>2605 — 서버가 참가자의 단계 준비 상태를 권위 호스트에 전달합니다.</summary>
public sealed class GameLifecycleReadyNotification : INetworkMessage
{
    public GameLifecycleReadyNotification(
        HostWorldContext world,
        ushort actorEntityIdentifier,
        uint lifecycleRevision,
        uint baselineRevision,
        bool isReady)
    {
        World = world;
        ActorEntityIdentifier = actorEntityIdentifier;
        LifecycleRevision = lifecycleRevision;
        BaselineRevision = baselineRevision;
        IsReady = isReady;
    }

    public HostWorldContext World { get; }
    public ushort ActorEntityIdentifier { get; }
    public uint LifecycleRevision { get; }
    public uint BaselineRevision { get; }
    public bool IsReady { get; }
}

// ------------------------------------------------------------------ 2502~2601 권위 제어/생명주기

/// <summary>
/// 2502 — 새 월드의 권위 구성입니다. 이동 계층이 동작하기 위한 최소 전제입니다.
/// </summary>
public sealed class AuthorityContextNotification : INetworkMessage
{
    public AuthorityContextNotification(
        HostWorldContext world,
        uint hostPlayerIdentifier,
        uint selfEntityIdentifier,
        ushort simulationHz,
        ushort inputSendHz,
        ushort snapshotHz,
        uint dynamicEntityBase,
        ulong contentHash,
        byte maximumPlayers)
    {
        World = world;
        HostPlayerIdentifier = hostPlayerIdentifier;
        SelfEntityIdentifier = selfEntityIdentifier;
        SimulationHz = simulationHz;
        InputSendHz = inputSendHz;
        SnapshotHz = snapshotHz;
        DynamicEntityBase = dynamicEntityBase;
        ContentHash = contentHash;
        MaximumPlayers = maximumPlayers;
    }

    public HostWorldContext World { get; }

    /// <summary>물리 권위를 가진 플레이어입니다. 로비 방장과 역할이 다릅니다.</summary>
    public uint HostPlayerIdentifier { get; }

    /// <summary>수신자가 조종할 캐릭터 Entity입니다.</summary>
    public uint SelfEntityIdentifier { get; }

    /// <summary>호스트 고정 시뮬레이션 주파수입니다(초기 제안 60).</summary>
    public ushort SimulationHz { get; }

    /// <summary>입력 batch 송신 주파수입니다(초기 제안 30).</summary>
    public ushort InputSendHz { get; }

    /// <summary>스냅샷 수신 주파수입니다(초기 제안 30).</summary>
    public ushort SnapshotHz { get; }

    /// <summary>호스트가 동적으로 발급하는 EntityId의 시작값입니다(초기 제안 1024).</summary>
    public uint DynamicEntityBase { get; }

    /// <summary>모터/맵/아이템 정적 설정이 같은지 확인하는 hash입니다.</summary>
    public ulong ContentHash { get; }

    public byte MaximumPlayers { get; }
}

/// <summary>2503 — 로딩이 끝나 시뮬레이션에 들어갈 준비가 됐음을 알립니다.</summary>
public sealed class SimulationReadyRequest : INetworkMessage
{
    public SimulationReadyRequest(HostWorldContext world, ulong contentHash)
    {
        World = world;
        ContentHash = contentHash;
    }

    public HostWorldContext World { get; }

    /// <summary>실제로 로딩한 정의/맵의 hash입니다.</summary>
    public ulong ContentHash { get; }
}

/// <summary>2600 — 시뮬레이션이 시작됐습니다. 클라이언트 tick 시간축의 원점입니다.</summary>
public sealed class SimulationStartedNotification : INetworkMessage
{
    public SimulationStartedNotification(HostWorldContext world, uint startHostTick, uint randomSeed)
    {
        World = world;
        StartHostTick = startHostTick;
        RandomSeed = randomSeed;
    }

    public HostWorldContext World { get; }
    public uint StartHostTick { get; }

    /// <summary>호스트 게임 RNG seed입니다. 보안 보장이 아니라 연출 재현용입니다.</summary>
    public uint RandomSeed { get; }
}

/// <summary>2601 — 시뮬레이션이 끝났습니다. 호스트 이탈이면 세션 종료입니다.</summary>
public sealed class SimulationEndedNotification : INetworkMessage
{
    public SimulationEndedNotification(HostWorldContext world, SimulationEndReason reason)
    {
        World = world;
        Reason = reason;
    }

    public HostWorldContext World { get; }
    public SimulationEndReason Reason { get; }
}

// ------------------------------------------------------------------ 2710 월드 트랜잭션

/// <summary>
/// 트랜잭션 안의 변경 레코드 하나입니다 (표준안 <c>ChangeHeader</c> + payload).
/// </summary>
/// <remarks>
/// payload를 파싱하지 않고 <b>바이트 그대로</b> 들고 있습니다. 종류마다 타입을 세우면
/// 코덱 하나가 게임 전체의 도메인을 알아야 하고, 다른 담당자가 종류를 추가할 때마다 이
/// 파일이 충돌합니다. 해석은 그 종류를 아는 기능 서비스가
/// <see cref="WorldChangePayloads"/>로 합니다.
/// </remarks>
public sealed class WorldChangeRecord
{
    public WorldChangeRecord(WorldChangeKind kind, uint audienceEntityIdentifier, byte[] payload)
    {
        Kind = kind;
        AudienceEntityIdentifier = audienceEntityIdentifier;
        Payload = payload ?? Array.Empty<byte>();
    }

    public WorldChangeKind Kind { get; }

    /// <summary>0이면 공개이고, 그 외에는 해당 플레이어에게만 의미가 있습니다.</summary>
    public uint AudienceEntityIdentifier { get; }

    /// <summary>ChangeHeader를 제외한 종류별 본문입니다.</summary>
    public byte[] Payload { get; }
}

/// <summary>
/// 2710 — 호스트가 확정한 사실들의 묶음입니다.
/// </summary>
/// <remarks>
/// 오브젝트 생성/삭제, 상태 효과 적용/해제, 발사와 넉백이 모두 이 하나로 옵니다.
/// <see cref="EventSequence"/>는 world 안에서 연속 증가하므로 누락과 역순을 감지할 수
/// 있고, 스냅샷의 <c>eventWatermark</c>와 짝을 이룹니다.
/// </remarks>
public sealed class WorldTransactionNotification : INetworkMessage
{
    public WorldTransactionNotification(
        HostWorldContext world,
        uint eventSequence,
        uint hostTick,
        uint actorEntityIdentifier,
        ulong requestIdentifier,
        IReadOnlyList<WorldChangeRecord> changes)
    {
        World = world;
        EventSequence = eventSequence;
        HostTick = hostTick;
        ActorEntityIdentifier = actorEntityIdentifier;
        RequestIdentifier = requestIdentifier;
        Changes = changes ?? throw new ArgumentNullException(nameof(changes));
    }

    public HostWorldContext World { get; }

    /// <summary>world별로 연속 증가하는 transaction 순번입니다.</summary>
    public uint EventSequence { get; }

    /// <summary>결과가 적용 완료된 tick입니다.</summary>
    public uint HostTick { get; }

    /// <summary>원 요청자입니다. 자동 게임 결과는 0일 수 있습니다.</summary>
    public uint ActorEntityIdentifier { get; }

    /// <summary>원 명령 ID입니다. 자동/Fire 입력에서 비롯된 결과는 0입니다.</summary>
    public ulong RequestIdentifier { get; }

    public IReadOnlyList<WorldChangeRecord> Changes { get; }
}

// ------------------------------------------- 방 인원 변동 (2504, Host only)

/// <summary>서버 <c>HostAuthorityPacket::MembershipState</c>와 값이 같아야 합니다.</summary>
public enum HostMembershipState : byte
{
    Joined = 0,
    Disconnected = 1,
    Resumed = 2,
}

/// <summary>
/// 시뮬레이션 중 방 인원이 바뀌었습니다. 권위 호스트만 받습니다.
///
/// <b>쓰는 곳이 없어도 등록은 해야 합니다.</b> 등록되지 않은 번호는
/// <c>TcpNetworkClient.Pump</c>가 "Unhandled packet"으로 세고, 한 연결에 64번 쌓이면
/// 프로토콜 불일치로 판단해 <b>연결을 끗습니다</b>. 재접속이 쟦아지면 닿습니다.
/// </summary>
public sealed class MembershipChangeNotification : INetworkMessage
{
    public MembershipChangeNotification(
        HostWorldContext world,
        uint actorEntityIdentifier,
        uint playerIdentifier,
        HostMembershipState state,
        ulong ingressOrder)
    {
        World = world;
        ActorEntityIdentifier = actorEntityIdentifier;
        PlayerIdentifier = playerIdentifier;
        State = state;
        IngressOrder = ingressOrder;
    }

    public HostWorldContext World { get; }
    public uint ActorEntityIdentifier { get; }
    public uint PlayerIdentifier { get; }
    public HostMembershipState State { get; }

    /// <summary>호스트가 순서를 되살리는 근거입니다.</summary>
    public ulong IngressOrder { get; }

    /// <summary>헤더를 뷄 크기입니다. 서버 구조체 37 = 8바이트 헤더 + 29.</summary>
    public const int BodySize = 12 + 4 + 4 + 1 + 8;
}

public sealed class MembershipChangeNotificationCodec : IPayloadCodec<MembershipChangeNotification>
{
    public byte[] Encode(MembershipChangeNotification message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));

        PacketWriter writer = new PacketWriter(MembershipChangeNotification.BodySize);
        HostAuthorityCodecUtility.WriteWorldContext(writer, message.World);
        writer.WriteUInt32(message.ActorEntityIdentifier);
        writer.WriteUInt32(message.PlayerIdentifier);
        writer.WriteUInt8((byte)message.State);
        writer.WriteUInt64(message.IngressOrder);
        return writer.ToArray();
    }

    // 모르는 State 값이어도 던지지 않습니다 — 역직렬화 예외는 이 파이프라인에서
    // 세션 종료로 이어집니다. 서버가 상태를 더 늘려도 받는 쪽이 조용히 무시하면 됩니다.
    public MembershipChangeNotification Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        HostWorldContext world = HostAuthorityCodecUtility.ReadWorldContext(ref reader);
        uint actor = reader.ReadUInt32();
        uint player = reader.ReadUInt32();
        byte state = reader.ReadUInt8();
        ulong ingressOrder = reader.ReadUInt64();
        reader.EnsureFullyConsumed(nameof(MembershipChangeNotification));

        return new MembershipChangeNotification(
            world, actor, player, (HostMembershipState)state, ingressOrder);
    }
}
