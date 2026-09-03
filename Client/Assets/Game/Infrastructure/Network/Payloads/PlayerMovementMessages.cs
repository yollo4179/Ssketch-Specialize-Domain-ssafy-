using System;
using System.Collections.Generic;

/*
 * SSketch PlayerMovement UDP Packet Specification v1.0 (3003 / 3004)과 1:1 대응하는
 * wire DTO입니다.
 *
 * 이 파일에는 Unity 타입이 없습니다 (HowToUseNetworkClasses.md §13.3). Vector3 대신
 * float 셋을 쓰는 것은 취향이 아니라 규칙입니다 — 네트워크 계층이 UnityEngine에
 * 의존하면 순수 테스트 어셈블리에서 코덱을 돌릴 수 없습니다.
 *
 * 도메인 타입(Vector3, Quaternion)으로의 변환은 기능 서비스 경계에서 합니다.
 */

/// <summary>
/// 캐릭터의 <b>지속</b> 상태 bit flags입니다 (명세 §6).
///
/// 애니메이션 클립 이름은 wire에 넣지 않습니다. 서버는 논리 상태만 전달하고 Unity가
/// Animator Controller로 표현합니다.
/// </summary>
[Flags]
public enum CharacterStateFlags : ushort
{
    None = 0,
    Grounded = 1 << 0,
    Sprinting = 1 << 1,
    Jumping = 1 << 2,
    Falling = 1 << 3,

    /// <summary>
    /// 현재 계약이 정의한 비트 전부입니다. 4~15번 비트는 예약이며 수신 시 버립니다 —
    /// 서버가 새 상태를 먼저 추가해도 클라이언트가 죽지 않게 하기 위한 것입니다.
    /// </summary>
    Known = Grounded | Sprinting | Jumping | Falling
}

/// <summary>
/// 순간/상체 행동 상태입니다 (명세 §6). 지속 상태가 아니라 <b>한 번 재생</b>되는
/// 동작이며, 재생 여부는 <c>ActionSequence</c>가 바뀌었는지로 판단합니다.
/// </summary>
public enum CharacterActionState : byte
{
    None = 0,
    Interact = 1,
    Emote = 2
}

/// <summary>웨이팅 룸 관련 고정값입니다.</summary>
public static class CharacterStateProtocol
{
    /// <summary>명세 §4: 헤더를 제외한 3003 본문 크기입니다.</summary>
    public const int UpdateBodySize = 43;

    /// <summary>명세 §5.1: <c>serverTick(4)</c> + <c>entityCount(1)</c>.</summary>
    public const int SnapshotHeaderSize = 5;

    /// <summary>명세 §5.2: <c>CharacterSnapshotRecord</c> 한 건의 크기입니다.</summary>
    public const int SnapshotRecordSize = 39;

    /// <summary>
    /// 한 datagram에 담을 수 있는 record 수의 <b>구조적</b> 상한입니다.
    ///
    /// 명세는 "0~6 검증"이라고 적지만 그 6은 <b>웨이팅 룸 정원</b>이지 wire의 성질이
    /// 아닙니다. 코덱에 정원을 박으면 방 인원이 8명으로 늘어나는 순간 정상 패킷을
    /// 거부하게 됩니다. 그래서 코덱은 MTU 예산이 허용하는 한계만 강제하고, "이 방에
    /// 몇 명이 있어야 하는가"는 방 상태를 아는 기능 서비스가 검사합니다.
    /// </summary>
    public static readonly int MaximumRecordsPerDatagram =
        (UdpPacketHeader.RecommendedMaxPayloadSize - SnapshotHeaderSize) / SnapshotRecordSize;
}

// ---------------------------------------------------------------- C2S (3003)

/// <summary>
/// 로컬 캐릭터의 최신 상태입니다. 약 1/30초마다 UDP datagram 하나로 보냅니다.
/// </summary>
public sealed class UpdateCharacterStateRequest : INetworkMessage
{
    public UpdateCharacterStateRequest(
        ushort entityIdentifier,
        uint clientTick,
        float positionX, float positionY, float positionZ,
        float yaw,
        float velocityX, float velocityY, float velocityZ,
        CharacterStateFlags flags,
        CharacterActionState actionState,
        ushort actionSequence,
        uint actionStartTick)
    {
        EntityIdentifier = entityIdentifier;
        ClientTick = clientTick;
        PositionX = positionX;
        PositionY = positionY;
        PositionZ = positionZ;
        Yaw = yaw;
        VelocityX = velocityX;
        VelocityY = velocityY;
        VelocityZ = velocityZ;
        Flags = flags;
        ActionState = actionState;
        ActionSequence = actionSequence;
        ActionStartTick = actionStartTick;
    }

    /// <summary>Room 내부 Entity 식별자입니다. TCP 방 입장으로 사전 매핑된 값입니다.</summary>
    public ushort EntityIdentifier { get; }

    /// <summary>클라이언트가 이 상태를 만든 tick입니다. 진단/시간 비교용입니다.</summary>
    public uint ClientTick { get; }

    public float PositionX { get; }
    public float PositionY { get; }
    public float PositionZ { get; }

    /// <summary>Y축 회전 각도(도)입니다. 송신 전에 [0, 360)으로 정규화합니다.</summary>
    public float Yaw { get; }

    public float VelocityX { get; }
    public float VelocityY { get; }
    public float VelocityZ { get; }

    public CharacterStateFlags Flags { get; }
    public CharacterActionState ActionState { get; }

    /// <summary>Action 발생 순번입니다. 값이 같으면 원격에서 다시 재생하지 않습니다.</summary>
    public ushort ActionSequence { get; }

    /// <summary>Action이 시작된 tick입니다. 늦게 받은 쪽이 진행률을 보정하는 데 씁니다.</summary>
    public uint ActionStartTick { get; }
}

// ---------------------------------------------------------------- S2C Broad (3004)

/// <summary>Room snapshot 안의 Entity 한 건입니다 (명세 §5.2, 39 bytes).</summary>
public sealed class CharacterSnapshotRecord
{
    public CharacterSnapshotRecord(
        ushort entityIdentifier,
        float positionX, float positionY, float positionZ,
        float yaw,
        float velocityX, float velocityY, float velocityZ,
        CharacterStateFlags flags,
        CharacterActionState actionState,
        ushort actionSequence,
        uint actionStartTick)
    {
        EntityIdentifier = entityIdentifier;
        PositionX = positionX;
        PositionY = positionY;
        PositionZ = positionZ;
        Yaw = yaw;
        VelocityX = velocityX;
        VelocityY = velocityY;
        VelocityZ = velocityZ;
        Flags = flags;
        ActionState = actionState;
        ActionSequence = actionSequence;
        ActionStartTick = actionStartTick;
    }

    public ushort EntityIdentifier { get; }
    public float PositionX { get; }
    public float PositionY { get; }
    public float PositionZ { get; }
    public float Yaw { get; }
    public float VelocityX { get; }
    public float VelocityY { get; }
    public float VelocityZ { get; }
    public CharacterStateFlags Flags { get; }
    public CharacterActionState ActionState { get; }
    public ushort ActionSequence { get; }
    public uint ActionStartTick { get; }
}

/// <summary>
/// 서버가 Room에 보관한 최신 CharacterState를 약 30Hz로 묶어 보내는 알림입니다.
/// </summary>
/// <remarks>
/// Jira가 말하는 <c>SnapshotSequence</c>는 이 본문이 아니라 <b>8바이트 헤더의
/// sequence</b>입니다. 그 값은 codec을 태우기 전에 파이프라인이 소비하므로 이 DTO에는
/// 없습니다. 클라이언트의 최신성 판단 기준은 <see cref="ServerTick"/>입니다.
/// </remarks>
public sealed class RoomCharacterSnapshotNotification : INetworkMessage
{
    public RoomCharacterSnapshotNotification(
        uint serverTick, IReadOnlyList<CharacterSnapshotRecord> characters)
    {
        ServerTick = serverTick;
        Characters = characters ?? throw new ArgumentNullException(nameof(characters));
    }

    /// <summary>서버가 이 snapshot을 만든 tick입니다. 클라이언트 보간의 시간축 기준입니다.</summary>
    public uint ServerTick { get; }

    public IReadOnlyList<CharacterSnapshotRecord> Characters { get; }
}
