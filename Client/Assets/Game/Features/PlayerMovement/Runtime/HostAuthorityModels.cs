using System;
using UnityEngine;

/*
 * 호스트 권위 이동 기능의 도메인 타입입니다.
 *
 * wire DTO(HostCharacterStateRecord, PlayerInputCommand)를 게임 코드에 그대로 노출하지
 * 않기 위한 경계입니다. 대신 Unity가 바로 쓸 수 있는 Vector3를 씁니다.
 *
 * 기존 3003/3004 경로의 CharacterState와 이름이 비슷하지만 담는 것이 다릅니다. 저쪽은
 * 클라이언트가 스스로 계산한 결과이고, 이쪽은 호스트가 확정한 사실입니다. 특히 속도를
 * 모터와 외력으로 나눠 들고 있는 것이 결정적인 차이입니다 — 재조정할 때 둘을 합쳐 두면
 * 넉백이 조작 입력으로 되살아납니다.
 *
 * 두 경로는 한동안 공존합니다. 어느 쪽이 권위인지는 AuthorityContext가 정하며, 표준안
 * 금지사항에 따라 둘을 동시에 활성화하지 않습니다.
 */

/// <summary>
/// 호스트가 확정한 캐릭터 한 명의 상태입니다.
/// </summary>
/// <remarks>
/// 로컬 예측 결과도 같은 타입으로 표현합니다. 예측과 확정이 같은 모양이어야 재조정에서
/// 둘을 직접 비교할 수 있습니다.
/// </remarks>
public readonly struct HostCharacterState
{
    public HostCharacterState(
        Vector3 position,
        float yaw,
        Vector3 motorVelocity,
        Vector3 externalVelocity,
        HostCharacterFlags flags,
        HostMovementMode movementMode,
        float moveSpeedRate,
        uint stunUntilTick,
        uint nextJumpTick,
        uint stateRevision,
        uint lastResolvedInputTick,
        uint lastEffectIdentifier,
        uint carriedPaintingEntityIdentifier)
    {
        Position = position;
        Yaw = yaw;
        MotorVelocity = motorVelocity;
        ExternalVelocity = externalVelocity;
        Flags = flags;
        MovementMode = movementMode;
        MoveSpeedRate = moveSpeedRate;
        StunUntilTick = stunUntilTick;
        NextJumpTick = nextJumpTick;
        StateRevision = stateRevision;
        LastResolvedInputTick = lastResolvedInputTick;
        LastEffectIdentifier = lastEffectIdentifier;
        CarriedPaintingEntityIdentifier = carriedPaintingEntityIdentifier;
    }

    public Vector3 Position { get; }

    /// <summary>Y축 몸 방향(도)입니다.</summary>
    public float Yaw { get; }

    /// <summary>조작과 중력 성분입니다.</summary>
    public Vector3 MotorVelocity { get; }

    /// <summary>넉백 등 외력 성분입니다.</summary>
    public Vector3 ExternalVelocity { get; }

    public HostCharacterFlags Flags { get; }
    public HostMovementMode MovementMode { get; }

    /// <summary>이동속도 배율입니다. 1이 100%이며 운반 감속 등이 반영돼 있습니다.</summary>
    public float MoveSpeedRate { get; }

    public uint StunUntilTick { get; }
    public uint NextJumpTick { get; }
    public uint StateRevision { get; }

    /// <summary>호스트가 이 Entity의 입력을 어디까지 확정했는지입니다.</summary>
    public uint LastResolvedInputTick { get; }

    /// <summary>
    /// 이 상태에 이미 반영된 마지막 motion effect입니다.
    /// </summary>
    /// <remarks>
    /// 넉백을 두 번 더하지 않기 위한 유일한 근거입니다. 트랜잭션으로 온 effect의 ID가
    /// 이 값 이하면 그 넉백은 이미 위치와 속도에 들어 있습니다.
    /// </remarks>
    public uint LastEffectIdentifier { get; }

    public uint CarriedPaintingEntityIdentifier { get; }

    public Vector3 TotalVelocity => MotorVelocity + ExternalVelocity;

    public bool IsGrounded => (Flags & HostCharacterFlags.Grounded) != 0;
    public bool IsSprinting => (Flags & HostCharacterFlags.Sprinting) != 0;
    public bool IsJumping => (Flags & HostCharacterFlags.Jumping) != 0;
    public bool IsFalling => (Flags & HostCharacterFlags.Falling) != 0;
    public bool IsStunned => (Flags & HostCharacterFlags.Stunned) != 0;
    public bool IsCarrying => (Flags & HostCharacterFlags.Carrying) != 0;

    /// <summary>주어진 Host tick에서 권위 기절 시간이 아직 남아 있는지 확인합니다.</summary>
    public bool IsStunnedAt(uint hostTick) =>
        StunUntilTick != 0 && SequenceComparison.IsNewer(StunUntilTick, hostTick);

    /// <summary>true면 연속 이동이 아니므로 보간하지 말고 그대로 붙입니다.</summary>
    public bool IsTeleport => (Flags & HostCharacterFlags.Teleport) != 0;

    /// <summary>수평 속력(m/s)입니다. Animator Speed 환산의 근거입니다.</summary>
    public float HorizontalSpeed
    {
        get
        {
            Vector3 total = TotalVelocity;
            return new Vector2(total.x, total.z).magnitude;
        }
    }

    /// <summary>wire 레코드를 도메인 상태로 옮깁니다.</summary>
    public static HostCharacterState FromRecord(HostCharacterStateRecord record)
    {
        if (record == null) throw new ArgumentNullException(nameof(record));

        return new HostCharacterState(
            new Vector3(record.PositionX, record.PositionY, record.PositionZ),
            record.Yaw,
            new Vector3(record.MotorVelocityX, record.MotorVelocityY, record.MotorVelocityZ),
            new Vector3(record.ExternalVelocityX, record.ExternalVelocityY, record.ExternalVelocityZ),
            record.Flags,
            record.MovementMode,

            // 10000 = 100%입니다. 0이면 "설정되지 않음"으로 보고 1을 씁니다 — 곱하기
            // 0은 캐릭터가 영영 못 움직인다는 뜻이라 기본값으로 삼을 수 없습니다.
            record.MoveSpeedRateBasisPoints == 0 ? 1f : record.MoveSpeedRateBasisPoints / 10000f,
            record.StunUntilTick,
            record.NextJumpTick,
            record.StateRevision,
            record.LastResolvedInputTick,
            record.LastEffectIdentifier,
            record.CarriedPaintingEntityIdentifier);
    }
}

/// <summary>
/// 호스트가 확정한 상태 하나와 그것을 받은 시각입니다.
/// </summary>
/// <remarks>
/// 화면 보간의 시간축은 <see cref="HostTick"/>입니다. <see cref="ReceivedAt"/>은 패킷 도착
/// 상태를 진단하는 데만 씁니다. Unity 메인 스레드가 여러 패킷을 한 프레임에 처리하더라도
/// 호스트가 확정한 tick 간격은 변하지 않기 때문입니다.
/// </remarks>
public readonly struct HostCharacterSnapshot
{
    public HostCharacterSnapshot(uint hostTick, float receivedAt, HostCharacterState state)
    {
        HostTick = hostTick;
        ReceivedAt = receivedAt;
        State = state;
    }

    public uint HostTick { get; }

    /// <summary>이 상태를 받은 로컬 시각(초)입니다.</summary>
    public float ReceivedAt { get; }

    public HostCharacterState State { get; }
}

/// <summary>
/// 원격 Entity 하나의 최근 확정 상태를 담는 고정 크기 링 버퍼입니다.
/// </summary>
/// <remarks>
/// 기존 <see cref="CharacterSnapshotBuffer"/>와 알고리즘이 같지만 담는 타입이 다릅니다.
/// 제네릭으로 합치지 않은 이유는 두 경로가 <b>한시적으로만</b> 공존하기 때문입니다 —
/// 3003/3004 경로가 걷히면 그쪽 버퍼도 함께 사라집니다. 지금 공통 조상을 만들면 그때
/// 남는 것은 쓰는 곳이 하나뿐인 제네릭 껍데기입니다.
/// </remarks>
public sealed class HostSnapshotBuffer
{
    /// <summary>
    /// 보관할 상태 수입니다. 기본 80ms 지연을 30Hz로 그리려면 최소 4개가 필요하고,
    /// 도착 지터와 한두 datagram 유실까지 보간 구간 안에 두기 위해 8개를 보관합니다.
    /// </summary>
    public const int Capacity = 8;

    private readonly HostCharacterSnapshot[] _snapshots = new HostCharacterSnapshot[Capacity];

    /// <summary>다음에 덮어쓸 칸이자 가장 오래된 칸입니다.</summary>
    private int _head;

    public HostSnapshotBuffer(uint entityIdentifier) => EntityIdentifier = entityIdentifier;

    public uint EntityIdentifier { get; }

    public int Count { get; private set; }

    public bool HasAny => Count > 0;

    /// <summary>
    /// 이 Entity에 대해 반영한 가장 높은 hostTick입니다.
    /// </summary>
    /// <remarks>
    /// 최신성을 <b>Entity별로</b> 판단하는 것이 표준안의 요구입니다. 스냅샷이 부분으로
    /// 쪼개져 오므로 패킷 하나를 통째로 판단하면 부분에만 들어 있던 Entity가 영영
    /// 갱신되지 않습니다.
    /// </remarks>
    public uint LatestHostTick { get; private set; }

    public bool HasLatestHostTick { get; private set; }

    public HostCharacterSnapshot Latest
    {
        get
        {
            if (Count == 0)
                throw new InvalidOperationException(
                    $"Entity {EntityIdentifier} has no confirmed state yet.");
            return GetFromNewest(0);
        }
    }

    public float LastReceivedAt => Count == 0 ? -1f : GetFromNewest(0).ReceivedAt;

    /// <summary>0이 가장 최근입니다.</summary>
    public bool TryGetFromNewest(int indexFromNewest, out HostCharacterSnapshot snapshot)
    {
        if (indexFromNewest < 0 || indexFromNewest >= Count)
        {
            snapshot = default;
            return false;
        }

        snapshot = GetFromNewest(indexFromNewest);
        return true;
    }

    /// <summary>
    /// 더 새로운 상태만 받아들입니다. 오래되거나 중복이면 false를 돌려주고 버립니다.
    /// </summary>
    public bool TryPush(in HostCharacterSnapshot snapshot)
    {
        if (HasLatestHostTick && !SequenceComparison.IsNewer(snapshot.HostTick, LatestHostTick))
            return false;

        _snapshots[_head] = snapshot;
        _head = (_head + 1) % Capacity;
        if (Count < Capacity) Count++;

        LatestHostTick = snapshot.HostTick;
        HasLatestHostTick = true;
        return true;
    }

    public void Clear()
    {
        Count = 0;
        _head = 0;
        LatestHostTick = 0;
        HasLatestHostTick = false;
    }

    /// <summary>
    /// <paramref name="renderTime"/>을 감싸는 상태 두 개와 그 사이 계수를 찾습니다.
    /// </summary>
    /// <remarks>
    /// 정책은 담지 않습니다 — 얼마나 뒤를 그릴지, 외삽을 얼마나 허용할지는 호출자의
    /// 설정값입니다. <paramref name="t"/>가 1을 넘으면 renderTime이 가장 최근 상태보다
    /// 미래라는 뜻입니다.
    /// </remarks>
    public bool TrySample(
        float renderTime,
        out HostCharacterSnapshot from,
        out HostCharacterSnapshot to,
        out float t)
    {
        from = default;
        to = default;
        t = 0f;

        if (Count == 0) return false;

        if (Count == 1)
        {
            from = to = GetFromNewest(0);
            return true;
        }

        for (int newer = 0; newer < Count - 1; newer++)
        {
            HostCharacterSnapshot candidateTo = GetFromNewest(newer);
            HostCharacterSnapshot candidateFrom = GetFromNewest(newer + 1);

            if (renderTime < candidateFrom.ReceivedAt) continue;

            from = candidateFrom;
            to = candidateTo;
            t = Normalize(renderTime, candidateFrom.ReceivedAt, candidateTo.ReceivedAt);
            return true;
        }

        // renderTime이 버퍼의 가장 오래된 상태보다도 과거입니다. 보간 지연을 버퍼가
        // 감당하지 못하는 상황이라 가장 오래된 값으로 고정합니다.
        from = to = GetFromNewest(Count - 1);
        return true;
    }

    /// <summary>
    /// 호스트 tick 시간축에서 <paramref name="renderTick"/>을 감싸는 상태와 보간 계수를 찾습니다.
    /// </summary>
    /// <remarks>
    /// uint tick의 wrap-around는 <paramref name="renderTick"/>과 가장 가까운 연속 값으로 펼칩니다.
    /// <paramref name="t"/>가 1보다 크면 가장 최근 확정 상태 이후를 외삽해야 한다는 뜻입니다.
    /// </remarks>
    public bool TrySampleHostTick(
        double renderTick,
        out HostCharacterSnapshot from,
        out HostCharacterSnapshot to,
        out float t)
    {
        from = default;
        to = default;
        t = 0f;

        if (Count == 0) return false;

        if (Count == 1)
        {
            from = to = GetFromNewest(0);
            return true;
        }

        for (int newer = 0; newer < Count - 1; newer++)
        {
            HostCharacterSnapshot candidateTo = GetFromNewest(newer);
            HostCharacterSnapshot candidateFrom = GetFromNewest(newer + 1);
            double fromTick = HostTickRenderClock.UnwrapNear(candidateFrom.HostTick, renderTick);

            if (renderTick < fromTick) continue;

            uint tickSpan = unchecked(candidateTo.HostTick - candidateFrom.HostTick);
            if (tickSpan == 0u)
            {
                from = candidateFrom;
                to = candidateTo;
                t = 1f;
                return true;
            }

            from = candidateFrom;
            to = candidateTo;
            t = (float)Math.Max(0.0, (renderTick - fromTick) / tickSpan);
            return true;
        }

        from = to = GetFromNewest(Count - 1);
        return true;
    }

    private HostCharacterSnapshot GetFromNewest(int indexFromNewest)
    {
        int index = (_head - 1 - indexFromNewest) % Capacity;
        if (index < 0) index += Capacity;
        return _snapshots[index];
    }

    private static float Normalize(float value, float start, float end)
    {
        float span = end - start;

        // 같은 프레임에 두 상태가 들어오면 span이 0이 됩니다. 나누면 무한대가 되고
        // 그 값이 Vector3.Lerp를 거쳐 Transform까지 흘러갑니다.
        if (span <= 0f) return 1f;

        float normalized = (value - start) / span;
        return normalized < 0f ? 0f : normalized;
    }
}

/// <summary>
/// 패킷 도착 시각과 독립적으로 일정한 속도로 흐르는 원격 캐릭터용 호스트 tick 시계입니다.
/// </summary>
/// <remarks>
/// 세션의 추정 tick은 정수이므로 매 프레임 그대로 쓰면 60Hz 계단 현상이 생깁니다. 이 시계는
/// 로컬 프레임 시간으로 소수 tick을 진행하고, 세션 추정값과 1tick 넘게 어긋날 때만 천천히
/// 보정합니다. 큰 시계 변경은 월드 전환이나 재동기화로 보고 즉시 맞춥니다.
/// </remarks>
public sealed class HostTickRenderClock
{
    private const double QuantizationDeadZoneTicks = 1.0;
    private const double MaximumCorrectionTicksPerSecond = 2.0;
    private const double SnapThresholdSeconds = 0.5;

    private bool _initialized;
    private float _lastLocalTime;
    private double _renderTick;

    public double Advance(
        float localTime,
        uint estimatedHostTick,
        ushort simulationHz,
        float interpolationDelaySeconds)
    {
        double hz = Math.Max(1.0, simulationHz);
        double delayTicks = Math.Max(0f, interpolationDelaySeconds) * hz;

        if (!_initialized)
        {
            _initialized = true;
            _lastLocalTime = localTime;
            _renderTick = estimatedHostTick - delayTicks;
            return _renderTick;
        }

        float elapsed = localTime - _lastLocalTime;
        if (elapsed < 0f) elapsed = 0f;
        _lastLocalTime = localTime;
        _renderTick += elapsed * hz;

        double desiredTick = UnwrapNear(estimatedHostTick, _renderTick) - delayTicks;
        double errorTicks = desiredTick - _renderTick;
        double snapThresholdTicks = hz * SnapThresholdSeconds;
        if (Math.Abs(errorTicks) >= snapThresholdTicks)
        {
            _renderTick = desiredTick;
            return _renderTick;
        }

        // EstimatedHostTick의 정수 내림 때문에 생기는 1tick 이내 오차는 건드리지 않습니다.
        double correctionError = Math.Abs(errorTicks) <= QuantizationDeadZoneTicks
            ? 0.0
            : errorTicks - Math.Sign(errorTicks) * QuantizationDeadZoneTicks;
        double maximumCorrection = MaximumCorrectionTicksPerSecond * elapsed;
        _renderTick += Math.Max(-maximumCorrection, Math.Min(maximumCorrection, correctionError));
        return _renderTick;
    }

    public void Reset()
    {
        _initialized = false;
        _lastLocalTime = 0f;
        _renderTick = 0.0;
    }

    /// <summary>uint tick을 <paramref name="reference"/>에 가장 가까운 연속 tick으로 펼칩니다.</summary>
    public static double UnwrapNear(uint tick, double reference)
    {
        double referenceWhole = Math.Floor(reference);
        uint wrappedReference = unchecked((uint)(long)referenceWhole);
        int signedDistance = unchecked((int)(tick - wrappedReference));
        return referenceWhole + signedDistance;
    }
}

/// <summary>
/// 호스트 권위 이동 경로의 진단 수치입니다. 개발 HUD와 테스트가 읽습니다.
/// </summary>
public sealed class HostAuthorityDiagnostics
{
    /// <summary>보낸 입력 batch 수입니다.</summary>
    public int InputBatchesSent { get; internal set; }

    /// <summary>batch에 실린 명령 수의 누계입니다. 재전송 때문에 batch 수보다 큽니다.</summary>
    public int InputCommandsSent { get; internal set; }

    /// <summary>송신이 실패한 횟수입니다.</summary>
    public int InputSendFailures { get; internal set; }

    /// <summary>아직 확정되지 않아 history에 남아 있는 명령 수입니다.</summary>
    public int UnresolvedCommands { get; internal set; }

    /// <summary>
    /// history가 상한을 넘겨 가장 오래된 명령을 버린 횟수입니다.
    /// </summary>
    /// <remarks>
    /// 이 값이 오르면 재전송으로 메울 수 있는 범위를 넘어선 것입니다. 원인은 대개
    /// 호스트 정지이거나 확정 tick이 돌아오지 않는 것이며, resync를 검토해야 합니다.
    /// </remarks>
    public int InputHistoryOverflows { get; internal set; }

    /// <summary>확정 ACK 기준 안전 범위로 입력 목표 tick을 제한한 횟수입니다.</summary>
    public int InputTicksClamped { get; internal set; }

    /// <summary>반영한 스냅샷 부분(part) 수입니다.</summary>
    public int SnapshotPartsApplied { get; internal set; }

    /// <summary>다른 월드 세대라서 통째로 버린 스냅샷 수입니다.</summary>
    public int SnapshotsDroppedWrongEpoch { get; internal set; }

    /// <summary>더 새롭지 않아 버린 레코드 수입니다.</summary>
    public int RecordsDroppedStale { get; internal set; }

    /// <summary>
    /// TCP Spawn 없이 UDP에만 나타나 무시한 레코드 수입니다.
    /// </summary>
    /// <remarks>
    /// 표준안: unknown UDP가 Spawn을 만들지 않습니다. 이 값이 계속 오르면 트랜잭션
    /// 경로가 끊겼거나 EntityId 규칙이 어긋난 것입니다.
    /// </remarks>
    public int UnknownEntityRecords { get; internal set; }

    /// <summary>확정 트랜잭션을 적용한 수입니다.</summary>
    public int TransactionsApplied { get; internal set; }

    /// <summary>eventSequence가 건너뛴 것을 관찰한 횟수입니다.</summary>
    public int TransactionGaps { get; internal set; }

    /// <summary>이미 반영된 effect라 다시 더하지 않은 넉백 수입니다.</summary>
    public int MotionEffectsAlreadyApplied { get; internal set; }

    /// <summary>마지막 스냅샷을 받은 로컬 시각(초)입니다. 아직 없으면 음수입니다.</summary>
    public float LastSnapshotReceivedAt { get; internal set; } = -1f;

    /// <summary>마지막으로 측정한 왕복 시간(ms)입니다. 아직 없으면 음수입니다.</summary>
    public float RoundTripMilliseconds { get; internal set; } = -1f;

    /// <summary>보낸 시계 probe 수입니다.</summary>
    public int ClockProbesSent { get; internal set; }

    /// <summary>받은 시계 응답 수입니다.</summary>
    public int ClockRepliesApplied { get; internal set; }

    /// <summary>짝이 맞지 않아 버린 시계 응답 수입니다.</summary>
    public int ClockRepliesDropped { get; internal set; }


    internal void Reset()
    {
        InputBatchesSent = 0;
        InputCommandsSent = 0;
        InputSendFailures = 0;
        UnresolvedCommands = 0;
        InputHistoryOverflows = 0;
        InputTicksClamped = 0;
        SnapshotPartsApplied = 0;
        SnapshotsDroppedWrongEpoch = 0;
        RecordsDroppedStale = 0;
        UnknownEntityRecords = 0;
        TransactionsApplied = 0;
        TransactionGaps = 0;
        MotionEffectsAlreadyApplied = 0;
        LastSnapshotReceivedAt = -1f;
        RoundTripMilliseconds = -1f;
        ClockProbesSent = 0;
        ClockRepliesApplied = 0;
        ClockRepliesDropped = 0;
    }
}
