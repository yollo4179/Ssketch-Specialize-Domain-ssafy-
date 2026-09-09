using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

/*
 * v4.1의 2708 공격 확정을 게임 용어의 사건으로 바꾸는 계층입니다.
 *
 * 이동과 달리 이쪽은 이벤트가 맞습니다. 발사와 피격은 초당 수백 번이 아니라 사람이
 * 행동할 때만 일어나고, 소비자(연출·사운드·넉백 적용)는 "지금 상태가 무엇인가"가 아니라
 * "무슨 일이 있었는가"를 알아야 하기 때문입니다 (GameEventWithNetwork.md §5).
 */

/// <summary>호스트가 확정한 발사 한 건입니다.</summary>
public readonly struct ConfirmedShot
{
    public ConfirmedShot(
        uint actorEntityIdentifier,
        uint shotIdentifier,
        uint inputTick,
        uint weaponDefinitionIdentifier,
        HostAttackMode attackMode,
        uint projectileEntityIdentifier,
        Vector3 origin,
        Vector3 endPoint,
        uint hitEntityIdentifier,
        bool isLocalActor)
    {
        ActorEntityIdentifier = actorEntityIdentifier;
        ShotIdentifier = shotIdentifier;
        InputTick = inputTick;
        WeaponDefinitionIdentifier = weaponDefinitionIdentifier;
        AttackMode = attackMode;
        ProjectileEntityIdentifier = projectileEntityIdentifier;
        Origin = origin;
        EndPoint = endPoint;
        HitEntityIdentifier = hitEntityIdentifier;
        IsLocalActor = isLocalActor;
        WeaponEntityIdentifier = 0;
        Outcome = hitEntityIdentifier != 0 ? HostAttackOutcome.Entity : HostAttackOutcome.Miss;
        HitNormal = Vector3.zero;
        Result = HostObjectResultCode.Success;
    }

    public ConfirmedShot(in HostAttackResultRecord result, bool isLocalActor)
    {
        ActorEntityIdentifier = result.ActorEntityIdentifier;
        ShotIdentifier = result.ShotIdentifier;
        InputTick = result.InputTick;
        WeaponEntityIdentifier = result.WeaponEntityIdentifier;
        WeaponDefinitionIdentifier = result.WeaponDefinitionIdentifier;
        AttackMode = result.AttackMode;
        ProjectileEntityIdentifier = 0;
        Origin = new Vector3(result.OriginX, result.OriginY, result.OriginZ);
        EndPoint = new Vector3(result.EndPointX, result.EndPointY, result.EndPointZ);
        HitNormal = new Vector3(result.HitNormalX, result.HitNormalY, result.HitNormalZ);
        HitEntityIdentifier = result.TargetEntityIdentifier;
        Outcome = result.Outcome;
        Result = result.Result;
        IsLocalActor = isLocalActor;
    }

    public uint ActorEntityIdentifier { get; }

    /// <summary>
    /// 내가 보낸 입력의 shotId와 같은 값입니다.
    /// </summary>
    /// <remarks>
    /// 로컬에서 미리 재생한 연출과 짝을 맞추는 유일한 근거입니다. 이것이 없으면 내가
    /// 쏜 총이 화면에서 두 번 발사됩니다 — 한 번은 예측, 한 번은 확정.
    /// </remarks>
    public uint ShotIdentifier { get; }

    public uint InputTick { get; }
    public uint WeaponEntityIdentifier { get; }
    public uint WeaponDefinitionIdentifier { get; }
    public HostAttackMode AttackMode { get; }
    public HostAttackOutcome Outcome { get; }
    public HostObjectResultCode Result { get; }

    /// <summary>hitscan/근접은 0입니다.</summary>
    public uint ProjectileEntityIdentifier { get; }

    public Vector3 Origin { get; }

    /// <summary>확정된 조준/접촉점입니다. 연출용이며 물리에 다시 넣지 않습니다.</summary>
    public Vector3 EndPoint { get; }
    public Vector3 HitNormal { get; }

    /// <summary>맞은 대상입니다. 없으면 0입니다.</summary>
    public uint HitEntityIdentifier { get; }

    public bool HasHit => HitEntityIdentifier != 0;

    /// <summary>내가 쏜 것이면 true입니다. 예측 연출과 겹치는지 판단합니다.</summary>
    public bool IsLocalActor { get; }
}

/// <summary>호스트가 확정한 넉백/기절 한 건입니다.</summary>
public readonly struct ConfirmedMotionEffect
{
    public ConfirmedMotionEffect(
        uint effectIdentifier,
        uint targetEntityIdentifier,
        uint appliedTick,
        Vector3 deltaVelocity,
        uint stunUntilTick,
        uint stateRevision,
        bool isLocalTarget)
    {
        EffectIdentifier = effectIdentifier;
        TargetEntityIdentifier = targetEntityIdentifier;
        AppliedTick = appliedTick;
        DeltaVelocity = deltaVelocity;
        StunUntilTick = stunUntilTick;
        StateRevision = stateRevision;
        IsLocalTarget = isLocalTarget;
    }

    public uint EffectIdentifier { get; }
    public uint TargetEntityIdentifier { get; }
    public uint AppliedTick { get; }

    /// <summary>externalVelocity에 더할 증가분입니다.</summary>
    public Vector3 DeltaVelocity { get; }

    /// <summary>기절 종료 tick입니다. 없으면 0입니다.</summary>
    public uint StunUntilTick { get; }

    public uint StateRevision { get; }
    public bool IsLocalTarget { get; }

    public bool CausesStun => StunUntilTick != 0;
}

/// <summary>호스트가 확정한 상태 효과의 적용 또는 해제입니다.</summary>
public readonly struct ConfirmedStatusEffect
{
    public ConfirmedStatusEffect(
        uint targetEntityIdentifier,
        uint effectInstanceIdentifier,
        ushort definitionIdentifier,
        uint startTick,
        uint endTick,
        bool isActive,
        bool isLocalTarget)
    {
        TargetEntityIdentifier = targetEntityIdentifier;
        EffectInstanceIdentifier = effectInstanceIdentifier;
        DefinitionIdentifier = definitionIdentifier;
        StartTick = startTick;
        EndTick = endTick;
        IsActive = isActive;
        IsLocalTarget = isLocalTarget;
    }

    public uint TargetEntityIdentifier { get; }
    public uint EffectInstanceIdentifier { get; }
    public ushort DefinitionIdentifier { get; }
    public uint StartTick { get; }

    /// <summary>종료 tick입니다. 지속형은 0입니다.</summary>
    public uint EndTick { get; }

    public bool IsActive { get; }
    public bool IsLocalTarget { get; }
}

/// <summary>호스트가 확정한 Entity 등장입니다.</summary>
public readonly struct ConfirmedSpawn
{
    public ConfirmedSpawn(
        uint entityIdentifier,
        HostEntityKind entityKind,
        uint definitionIdentifier,
        Vector3 position,
        Quaternion rotation,
        uint parentEntityIdentifier,
        ushort attachmentIdentifier)
    {
        EntityIdentifier = entityIdentifier;
        EntityKind = entityKind;
        DefinitionIdentifier = definitionIdentifier;
        Position = position;
        Rotation = rotation;
        ParentEntityIdentifier = parentEntityIdentifier;
        AttachmentIdentifier = attachmentIdentifier;
    }

    public uint EntityIdentifier { get; }
    public HostEntityKind EntityKind { get; }
    public uint DefinitionIdentifier { get; }
    public Vector3 Position { get; }
    public Quaternion Rotation { get; }
    public uint ParentEntityIdentifier { get; }
    public ushort AttachmentIdentifier { get; }
}

/// <summary>호스트가 확정한 Entity 소멸입니다.</summary>
public readonly struct ConfirmedDespawn
{
    public ConfirmedDespawn(uint entityIdentifier, ushort reason)
    {
        EntityIdentifier = entityIdentifier;
        Reason = reason;
    }

    public uint EntityIdentifier { get; }
    public ushort Reason { get; }
}

/// <summary>호스트가 확정한 라운드·페이즈 전환입니다.</summary>
/// <remarks>
/// 와이어의 <see cref="PhaseChange"/>를 그대로 넘기지 않고 <see cref="SecondsRemaining"/>를
/// 함께 계산해 싣습니다. 페이즈를 소비하는 쪽은 게임 로직(타이머 UI, 라운드 정산)이고,
/// 거기에 호스트 tick과 <c>SimulationHz</c>를 다시 들려주면 시계 환산 코드가 소비자마다
/// 하나씩 복사됩니다.
/// </remarks>
public readonly struct ConfirmedPhase
{
    public ConfirmedPhase(
        DrawingSessionPhase phase, int roundIndex, uint phaseEndTick,
        uint ruleRevision, float secondsRemaining)
    {
        Phase = phase;
        RoundIndex = roundIndex;
        PhaseEndTick = phaseEndTick;
        RuleRevision = ruleRevision;
        SecondsRemaining = secondsRemaining;
    }

    public DrawingSessionPhase Phase { get; }

    /// <summary>0부터 세는 라운드 번호입니다.</summary>
    public int RoundIndex { get; }

    public uint PhaseEndTick { get; }
    public uint RuleRevision { get; }

    /// <summary>이 페이즈가 끝나기까지 남은 초입니다. 시한이 없거나 이미 지났으면 0입니다.</summary>
    public float SecondsRemaining { get; }

    /// <summary>마지막 페이즈입니다 — 이 뒤로 라운드가 더 오지 않습니다.</summary>
    public bool IsFinal => Phase == DrawingSessionPhase.GameResult;
}

/// <summary>호스트가 확정한 그림 한 점의 평가 결과입니다.</summary>
/// <remarks>
/// 평균을 여기서 계산해 주는 이유는 <see cref="ConfirmedPhase.SecondsRemaining"/>과
/// 같습니다 — 나눗셈과 0 나누기 방어를 소비자마다 복사하지 않기 위해서입니다.
/// 근거인 <see cref="ScoreTotal"/>·<see cref="ReviewerCount"/>도 그대로 함께 넘겨,
/// 화면이 "3명 평가 · 평균 7.3"처럼 보여줄 수 있게 합니다.
/// </remarks>
public readonly struct ConfirmedReview
{
    public ConfirmedReview(
        ulong targetPlayerIdentifier, int roundIndex, int reviewerCount,
        int scoreTotal, uint revision)
    {
        TargetPlayerIdentifier = targetPlayerIdentifier;
        RoundIndex = roundIndex;
        ReviewerCount = reviewerCount;
        ScoreTotal = scoreTotal;
        Revision = revision;
    }

    /// <summary>
    /// 평가 대상 그림을 그린 사람의 PlayerId입니다.
    /// </summary>
    /// <remarks>
    /// 도둑질 때문에 "그린 사람"과 "밤이 끝난 시점의 집 주인"이 다를 수 있는데, 작품의
    /// 정체성은 그린 사람 쪽이 라운드 내내 고정됩니다. 점수를 누가 가져가는지는 소유권
    /// 확정이 따로 정합니다.
    /// </remarks>
    public ulong TargetPlayerIdentifier { get; }

    public int RoundIndex { get; }

    /// <summary>실제로 제출한 사람 수입니다 (팀 결정 d4: 미제출자는 분모에서 빠집니다).</summary>
    public int ReviewerCount { get; }

    public int ScoreTotal { get; }
    public uint Revision { get; }

    /// <summary>아무도 평가하지 않았습니까. 이 경우 평균은 0입니다.</summary>
    public bool HasAnyReviewer => ReviewerCount > 0;

    /// <summary>제출된 점수의 평균입니다 (0~10). 아무도 없으면 0입니다.</summary>
    public float AverageScore =>
        ReviewerCount > 0 ? ScoreTotal / (float)ReviewerCount : 0f;
}

/// <summary>
/// 공격 확정 알림(2708)을 게임 내 전투 사건으로 바꾸는 앱 수명 서비스입니다.
/// </summary>
public interface IWorldEventService : IDisposable
{
    /// <summary>마지막으로 적용한 트랜잭션 순번입니다.</summary>
    uint LastEventSequence { get; }

    HostAuthorityDiagnostics Diagnostics { get; }

    event Action<ConfirmedSpawn> Spawned;
    event Action<ConfirmedDespawn> Despawned;
    event Action<ConfirmedShot> ShotConfirmed;

    /// <summary>
    /// 넉백/기절이 확정됐습니다. 이미 스냅샷에 반영된 것은 발행하지 않습니다.
    /// </summary>
    event Action<ConfirmedMotionEffect> MotionEffectConfirmed;

    event Action<ConfirmedStatusEffect> StatusEffectChanged;

    /// <summary>
    /// 라운드·페이즈가 넘어갔습니다. 같은 페이즈가 다시 와도(재전송·재접속) 발행합니다.
    /// </summary>
    /// <remarks>
    /// 중복을 여기서 걸러내지 않는 이유는 남은 시간이 매번 갱신돼야 하기 때문입니다.
    /// 같은 페이즈를 두 번 정산하면 안 되는 쪽(라운드 정산)은 스스로 판단합니다 —
    /// 여기서 걸러 버리면 재접속한 사람의 타이머가 멈춥니다.
    /// </remarks>
    event Action<ConfirmedPhase> PhaseChanged;

    /// <summary>
    /// 그림 한 점의 평가 집계가 확정됐습니다 (전용 패킷 2301).
    /// </summary>
    /// <remarks>
    /// 누군가 늦게 제출하면 같은 그림의 집계가 다시 옵니다. 그때 <c>Revision</c>이
    /// 오르므로, 반영하는 쪽이 뒤로 가는 값을 재전송으로 보고 버려야 합니다.
    /// </remarks>
    event Action<ConfirmedReview> ReviewConfirmed;
}

/// <summary>신형 공격 확정 알림(2708)을 수신하는 <see cref="IWorldEventService"/> 구현입니다.</summary>
public sealed class WorldEventService : IWorldEventService
{
    private readonly INetworkClient _tcp;
    private readonly IHostAuthoritySession _session;
    private readonly IWorldSnapshotService _snapshots;
    private readonly CompositeSubscription _subscriptions = new();

    private bool _hasEventSequence;
    private bool _hasAttackCommitSequence;
    private uint _lastAttackCommitSequence;
    private bool _disposed;

    public WorldEventService(
        INetworkClient tcp,
        IHostAuthoritySession session,
        IWorldSnapshotService snapshots)
    {
        _tcp = tcp ?? throw new ArgumentNullException(nameof(tcp));
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _snapshots = snapshots ?? throw new ArgumentNullException(nameof(snapshots));

        _subscriptions.Add(_tcp.Messages.Subscribe<AttackResultNotification>(OnAttackResult));
        _subscriptions.Add(
            _tcp.Messages.Subscribe<WorldTransactionNotification>(OnTransaction));
        _subscriptions.Add(
            _tcp.Messages.Subscribe<ReviewConfirmedNotification>(OnReviewConfirmed));
        _session.WorldChanged += OnWorldChanged;
    }

    public uint LastEventSequence { get; private set; }
    public HostAuthorityDiagnostics Diagnostics => _session.Diagnostics;

    public event Action<ConfirmedSpawn> Spawned;
    public event Action<ConfirmedDespawn> Despawned;
    public event Action<ConfirmedShot> ShotConfirmed;
    public event Action<ConfirmedMotionEffect> MotionEffectConfirmed;
    public event Action<ConfirmedStatusEffect> StatusEffectChanged;
    public event Action<ConfirmedPhase> PhaseChanged;
    public event Action<ConfirmedReview> ReviewConfirmed;

    public ValueTask SendHostAttackResultAsync(
        C2HAttackResultRequest request,
        CancellationToken cancellationToken = default) =>
        _tcp.SendAsync(request, cancellationToken);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _subscriptions.Dispose();
        _session.WorldChanged -= OnWorldChanged;
    }

    private void OnAttackResult(AttackResultNotification notification)
    {
        if (_disposed || !_session.Accepts(notification.World)) return;
        if (_hasAttackCommitSequence &&
            !SequenceComparison.IsNewer(
                notification.CommitSequence, _lastAttackCommitSequence))
        {
            return;
        }
        if (_hasAttackCommitSequence &&
            notification.CommitSequence != _lastAttackCommitSequence + 1)
            Diagnostics.TransactionGaps++;

        _lastAttackCommitSequence = notification.CommitSequence;
        _hasAttackCommitSequence = true;
        Diagnostics.TransactionsApplied++;

        // audience 필터 결과가 비어 있어도 순번은 소비해야 다음 gap 판정이 맞습니다.
        if (!notification.Result.HasValue) return;
        HostAttackResultRecord result = notification.Result.Value;
        ShotConfirmed?.Invoke(new ConfirmedShot(
            result, result.ActorEntityIdentifier == _session.SelfEntityIdentifier));
    }

    // 2710은 페이즈처럼 여러 기능이 함께 소비하는 호스트 확정 트랜잭션입니다.
    // 2708 공격 commitSequence와는 번호 공간이 다르므로 순번도 따로 관리합니다.
    private void OnTransaction(WorldTransactionNotification transaction)
    {
        if (_disposed) return;

        if (!_session.Accepts(transaction.World))
        {
            Diagnostics.SnapshotsDroppedWrongEpoch++;
            return;
        }

        // 이미 적용한 트랜잭션은 다시 적용하지 않습니다. TCP라 재전송은 없지만,
        // 재접속 직후 밀린 것을 몰아 받을 수 있고 그때 넉백이 두 배가 되면 안 됩니다.
        if (_hasEventSequence &&
            !SequenceComparison.IsNewer(transaction.EventSequence, LastEventSequence))
            return;

        // 건너뛴 순번은 상태가 어긋났을 수 있다는 신호입니다. 지금은 기록만 하고
        // 계속 진행합니다 — resync 정책이 정해지면 여기가 그 진입점입니다.
        if (_hasEventSequence && transaction.EventSequence != LastEventSequence + 1)
            Diagnostics.TransactionGaps++;

        LastEventSequence = transaction.EventSequence;
        _hasEventSequence = true;
        Diagnostics.TransactionsApplied++;

        // 순서가 중요합니다. Spawn을 먼저 반영해야 그 Entity를 대상으로 하는 Shot과
        // MotionEffect가 아는 Entity 위에서 처리됩니다.
        for (int i = 0; i < transaction.Changes.Count; i++)
            Apply(transaction.Changes[i]);
    }

    private void Apply(WorldChangeRecord change)
    {
        if (change == null) return;

        switch (change.Kind)
        {
            case WorldChangeKind.Spawn:
                ApplySpawn(change);
                break;
            case WorldChangeKind.Despawn:
                ApplyDespawn(change);
                break;
            case WorldChangeKind.Shot:
                ApplyShot(change);
                break;
            case WorldChangeKind.MotionEffect:
                ApplyMotionEffect(change);
                break;
            case WorldChangeKind.StatusEffect:
                ApplyStatusEffect(change);
                break;
            case WorldChangeKind.Phase:
                ApplyPhase(change);
                break;

            // 그 밖의 종류는 다른 담당의 몫입니다. 모른다고 트랜잭션 전체를 버리면
            // 같이 실려 온 발사와 넉백까지 사라집니다.
            default:
                break;
        }
    }

    private void ApplySpawn(WorldChangeRecord change)
    {
        if (!WorldChangePayloads.TryReadSpawn(change, out SpawnChange spawn)) return;

        // Entity 등장의 근거는 TCP입니다. 스냅샷 서비스가 이 시점부터 해당 Entity의
        // UDP 레코드를 받아들입니다.
        _snapshots.RegisterEntity(spawn.EntityIdentifier);

        Spawned?.Invoke(new ConfirmedSpawn(
            spawn.EntityIdentifier,
            spawn.EntityKind,
            spawn.DefinitionIdentifier,
            new Vector3(spawn.PositionX, spawn.PositionY, spawn.PositionZ),
            new Quaternion(spawn.RotationX, spawn.RotationY, spawn.RotationZ, spawn.RotationW),
            spawn.ParentEntityIdentifier,
            spawn.AttachmentIdentifier));
    }

    private void ApplyDespawn(WorldChangeRecord change)
    {
        if (!WorldChangePayloads.TryReadDespawn(change, out DespawnChange despawn)) return;

        _snapshots.UnregisterEntity(despawn.EntityIdentifier);
        Despawned?.Invoke(new ConfirmedDespawn(despawn.EntityIdentifier, despawn.Reason));
    }

    private void ApplyShot(WorldChangeRecord change)
    {
        if (!WorldChangePayloads.TryReadShot(change, out ShotChange shot)) return;

        ShotConfirmed?.Invoke(new ConfirmedShot(
            shot.ActorEntityIdentifier,
            shot.ShotIdentifier,
            shot.InputTick,
            shot.WeaponDefinitionIdentifier,
            shot.AttackMode,
            shot.ProjectileEntityIdentifier,
            new Vector3(shot.OriginX, shot.OriginY, shot.OriginZ),
            new Vector3(shot.EndPointX, shot.EndPointY, shot.EndPointZ),
            shot.HitEntityIdentifier,
            shot.ActorEntityIdentifier == _session.SelfEntityIdentifier));
    }

    /// <summary>
    /// 넉백을 발행합니다. 단, <b>이미 스냅샷에 반영된 것은 거릅니다.</b>
    /// </summary>
    /// <remarks>
    /// 표준안이 명시적으로 경고하는 지점입니다. 스냅샷의 위치와 externalVelocity에는
    /// 호스트가 이미 적용한 넉백이 들어 있습니다. 같은 effect를 트랜잭션으로 한 번 더
    /// 더하면 맞을 때마다 두 배로 날아갑니다.
    ///
    /// 판단 근거는 확정 상태의 <c>lastEffectId</c>입니다. 그 값 이하의 effect는 이미
    /// 그 상태에 녹아 있습니다.
    /// </remarks>
    private void ApplyMotionEffect(WorldChangeRecord change)
    {
        if (!WorldChangePayloads.TryReadMotionEffect(change, out MotionEffectChange motion)) return;

        bool isLocalTarget = motion.TargetEntityIdentifier == _session.SelfEntityIdentifier;

        if (IsAlreadyInConfirmedState(motion, isLocalTarget))
        {
            Diagnostics.MotionEffectsAlreadyApplied++;
            return;
        }

        MotionEffectConfirmed?.Invoke(new ConfirmedMotionEffect(
            motion.EffectIdentifier,
            motion.TargetEntityIdentifier,
            motion.AppliedTick,
            new Vector3(motion.DeltaVelocityX, motion.DeltaVelocityY, motion.DeltaVelocityZ),
            motion.StunUntilTick,
            motion.StateRevision,
            isLocalTarget));
    }

    private bool IsAlreadyInConfirmedState(in MotionEffectChange motion, bool isLocalTarget)
    {
        if (isLocalTarget)
        {
            return _snapshots.TryGetLocalConfirmed(out HostCharacterSnapshot confirmed) &&
                !SequenceComparison.IsNewer(
                    motion.EffectIdentifier, confirmed.State.LastEffectIdentifier);
        }

        if (!_snapshots.TryGetRemote(motion.TargetEntityIdentifier, out HostSnapshotBuffer buffer) ||
            !buffer.HasAny)
            return false;

        return !SequenceComparison.IsNewer(
            motion.EffectIdentifier, buffer.Latest.State.LastEffectIdentifier);
    }

    private void ApplyStatusEffect(WorldChangeRecord change)
    {
        if (!WorldChangePayloads.TryReadStatusEffect(change, out StatusEffectChange status)) return;

        StatusEffectChanged?.Invoke(new ConfirmedStatusEffect(
            status.TargetEntityIdentifier,
            status.EffectInstanceIdentifier,
            status.DefinitionIdentifier,
            status.StartTick,
            status.EndTick,
            status.IsActive,
            status.TargetEntityIdentifier == _session.SelfEntityIdentifier));
    }

    private void ApplyPhase(WorldChangeRecord change)
    {
        if (!WorldChangePayloads.TryReadPhase(change, out PhaseChange phase)) return;

        PhaseChanged?.Invoke(new ConfirmedPhase(
            phase.Phase, phase.RoundIndex, phase.PhaseEndTick, phase.RuleRevision,
            SecondsUntil(phase.PhaseEndTick)));
    }

    /// <summary>
    /// 전용 패킷 <c>ReviewConfirmedNotification</c>(2301)을 사건으로 바꿉니다.
    /// </summary>
    /// <remarks>
    /// 다른 사건들과 달리 <b>7014 트랜잭션이 아니라 자기 패킷으로 옵니다.</b> 팀이
    /// "평가는 2300번대 전용 패킷"으로 정했기 때문이고, 그래서 세대 검사도 트랜잭션의
    /// <c>Accepts</c>를 거치지 않습니다 — 이 패킷에는 월드 세대가 실려 있지 않습니다.
    /// 대신 라운드 번호가 어긋난 확정은 소비자(<c>MatchDirector</c>)가 버립니다.
    /// </remarks>
    private void OnReviewConfirmed(ReviewConfirmedNotification notification)
    {
        if (_disposed || notification == null) return;

        ReviewConfirmed?.Invoke(new ConfirmedReview(
            notification.TargetPlayerIdentifier, notification.RoundIndex,
            notification.ReviewerCount, notification.ScoreTotal, notification.Revision));
    }

    /// <summary>
    /// 절대 호스트 tick을 남은 초로 바꿉니다.
    /// </summary>
    /// <remarks>
    /// tick은 u32이고 60Hz에서 828일마다 한 바퀴 돕니다. 한 판이 그만큼 가지는 않지만
    /// 호스트가 0에서 시작하지 않을 수 있어, 뺄셈은 부호 있는 차이로 봅니다 — 그냥
    /// 크기를 비교하면 경계를 넘는 순간 남은 시간이 49일로 튑니다.
    /// </remarks>
    private float SecondsUntil(uint endTick)
    {
        if (endTick == 0) return 0f;

        int hz = _session.SimulationHz;
        if (hz <= 0) return 0f;

        int remaining = unchecked((int)(endTick - _session.EstimatedHostTick));
        return remaining <= 0 ? 0f : remaining / (float)hz;
    }

    private void OnWorldChanged(HostWorldContext world)
    {
        LastEventSequence = 0;
        _hasEventSequence = false;
        _lastAttackCommitSequence = 0;
        _hasAttackCommitSequence = false;
    }
}
