using UnityEngine;

/*
 * 이동 동기화 기능의 도메인 타입입니다.
 *
 * wire DTO(UpdateCharacterStateRequest, CharacterSnapshotRecord)를 게임 코드에 그대로
 * 노출하지 않기 위한 경계입니다. 대신 Unity가 바로 쓸 수 있는 Vector3를 씁니다.
 *
 * CharacterStateFlags와 CharacterActionState는 다시 선언하지 않고 wire enum을 그대로
 * 재사용합니다. RoomModels가 RoomState / PacketResultCode / LeaveReasonCode를 그대로
 * 쓰는 것과 같은 판단입니다 — 값 계약이 1:1로 같은데 이름만 바꾼 enum을 하나 더 두면
 * 매핑 코드만 늘고 어긋날 자리가 생깁니다.
 *
 * EntityId도 전용 struct로 감싸지 않고 ushort를 씁니다. 이 저장소는 PlayerId를 ulong,
 * SkinId를 uint 그대로 쓰는 것이 관례라 여기만 wrapper를 두면 호출부가 어색해집니다.
 * 대신 인자 이름을 entityId / playerId로 분명히 구분합니다.
 */

/// <summary>
/// 캐릭터 한 명의 상태입니다. 로컬 송신과 원격 수신 양쪽에서 같은 타입을 씁니다.
/// </summary>
public readonly struct CharacterState
{
    public CharacterState(
        Vector3 position,
        float yaw,
        Vector3 velocity,
        CharacterStateFlags flags,
        CharacterActionState actionState,
        ushort actionSequence,
        uint actionStartTick)
    {
        Position = position;
        Yaw = yaw;
        Velocity = velocity;
        Flags = flags;
        ActionState = actionState;
        ActionSequence = actionSequence;
        ActionStartTick = actionStartTick;
    }

    public Vector3 Position { get; }

    /// <summary>Y축 회전(도)입니다. 송신 경계에서 [0, 360)으로 정규화됩니다.</summary>
    public float Yaw { get; }

    public Vector3 Velocity { get; }
    public CharacterStateFlags Flags { get; }
    public CharacterActionState ActionState { get; }
    public ushort ActionSequence { get; }
    public uint ActionStartTick { get; }

    public bool IsGrounded => (Flags & CharacterStateFlags.Grounded) != 0;
    public bool IsSprinting => (Flags & CharacterStateFlags.Sprinting) != 0;
    public bool IsJumping => (Flags & CharacterStateFlags.Jumping) != 0;
    public bool IsFalling => (Flags & CharacterStateFlags.Falling) != 0;

    /// <summary>수평 속력(m/s)입니다. Animator Speed 환산의 근거입니다.</summary>
    public float HorizontalSpeed => new Vector2(Velocity.x, Velocity.z).magnitude;
}

/// <summary>
/// 서버 snapshot 한 건입니다. 보간은 <see cref="ReceivedAt"/>(로컬 시각)을 시간축으로
/// 쓰고 <see cref="ServerTick"/>은 순서·최신성 판단에만 씁니다.
/// </summary>
/// <remarks>
/// serverTick을 시간축으로 쓰면 서버가 딸꾹질해서 두 tick을 5ms 간격으로 뱉는 순간
/// 캐릭터가 순간이동합니다. 도착 시각으로 재생하고 tick으로 정렬하는 것이 정석입니다.
/// </remarks>
public readonly struct CharacterSnapshot
{
    public CharacterSnapshot(uint serverTick, float receivedAt, CharacterState state)
    {
        ServerTick = serverTick;
        ReceivedAt = receivedAt;
        State = state;
    }

    public uint ServerTick { get; }

    /// <summary>이 snapshot을 받은 로컬 시각(초)입니다.</summary>
    public float ReceivedAt { get; }

    public CharacterState State { get; }
}

/// <summary>
/// <c>uint</c> tick과 <c>ushort</c> sequence의 wrap-around 안전 비교입니다.
/// </summary>
/// <remarks>
/// 30Hz에서 uint32 tick은 약 4.5년, ushort sequence는 액션 65535번이면 한 바퀴 돕니다.
/// 실무에서 마주칠 일은 드물지만 단순 <c>&gt;</c> 비교는 그 순간 조용히 틀리고, 증상은
/// "가끔 캐릭터가 멈춘다"로 나타나 원인을 찾기 어렵습니다. 헬퍼 한 줄이 훨씬 쌉니다.
/// </remarks>
public static class SequenceComparison
{
    /// <summary><paramref name="value"/>가 <paramref name="baseline"/>보다 새로우면 true.</summary>
    public static bool IsNewer(uint value, uint baseline) => unchecked((int)(value - baseline)) > 0;

    /// <summary><paramref name="value"/>가 <paramref name="baseline"/>보다 새로우면 true.</summary>
    public static bool IsNewer(ushort value, ushort baseline) =>
        unchecked((short)(value - baseline)) > 0;
}

/// <summary>
/// 이동 동기화 진단 수치입니다. 개발 HUD와 테스트가 읽습니다.
/// </summary>
public sealed class MovementDiagnostics
{
    /// <summary>반영한 snapshot 수입니다.</summary>
    public int SnapshotsApplied { get; internal set; }

    /// <summary>서버 tick이 최신이 아니라 통째로 버린 snapshot 수입니다.</summary>
    public int SnapshotsDroppedStale { get; internal set; }

    /// <summary>
    /// 모르는 EntityId라 건너뛴 record 수입니다. 계속 증가하면 EntityId 매핑 규칙이
    /// 서버와 어긋났다는 신호입니다.
    /// </summary>
    public int UnknownEntityRecords { get; internal set; }

    /// <summary>정원을 넘는 record 수를 받은 횟수입니다.</summary>
    public int OverCapacitySnapshots { get; internal set; }

    /// <summary>보낸 3003 수입니다.</summary>
    public int LocalStatesSent { get; internal set; }

    /// <summary>송신이 실패한 횟수입니다.</summary>
    public int LocalSendFailures { get; internal set; }

    /// <summary>마지막 snapshot을 받은 로컬 시각(초)입니다. 아직 없으면 음수입니다.</summary>
    public float LastSnapshotReceivedAt { get; internal set; } = -1f;

    internal void Reset()
    {
        SnapshotsApplied = 0;
        SnapshotsDroppedStale = 0;
        UnknownEntityRecords = 0;
        OverCapacitySnapshots = 0;
        LocalStatesSent = 0;
        LocalSendFailures = 0;
        LastSnapshotReceivedAt = -1f;
    }
}
