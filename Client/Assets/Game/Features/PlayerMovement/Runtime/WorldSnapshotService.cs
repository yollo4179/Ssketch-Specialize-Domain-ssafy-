using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 2003 스냅샷을 받아 원격 캐릭터 버퍼와 내 확정 상태로 정리하는 앱 수명 서비스입니다.
/// </summary>
/// <remarks>
/// <b>이벤트가 거의 없는 것은 의도입니다.</b> 30Hz로 들어오는 값마다 이벤트를 쏘면 초당
/// 수백 번 델리게이트를 타고, 소비자(원격 캐릭터 렌더링)는 어차피 매 프레임 최신 상태를
/// 다시 읽습니다 (<c>HowToUseGameEvent.md</c> §5 "고빈도 데이터"). 지속 상태는 여기
/// 보관하고 소비자가 <c>LateUpdate</c>에서 꺼내 씁니다.
///
/// 대신 <see cref="LocalStateConfirmed"/> 하나만 둡니다. 재조정은 "새 확정 상태가 왔을
/// 때"라는 순간에 정확히 한 번 일어나야 하고, 매 프레임 폴링하면 같은 상태로 두 번
/// 재조정하거나 한 번을 놓치기 때문입니다.
/// </remarks>
public interface IWorldSnapshotService : IDisposable
{
    /// <summary>원격 Entity별 확정 상태 버퍼입니다. 내 Entity는 들어 있지 않습니다.</summary>
    IReadOnlyList<HostSnapshotBuffer> Remotes { get; }

    bool TryGetRemote(uint entityIdentifier, out HostSnapshotBuffer buffer);

    /// <summary>내 캐릭터의 마지막 확정 상태입니다. 재조정의 기준점입니다.</summary>
    bool TryGetLocalConfirmed(out HostCharacterSnapshot confirmed);

    /// <summary>동적 물체/투사체의 마지막 확정 상태입니다.</summary>
    bool TryGetBody(uint entityIdentifier, out HostBodyStateRecord body);

    /// <summary>확정 상태가 있는 동적 물체 전부입니다.</summary>
    IReadOnlyCollection<uint> BodyEntityIdentifiers { get; }

    /// <summary>이 상태가 전제로 삼는 마지막 트랜잭션 순번입니다.</summary>
    uint EventWatermark { get; }

    HostAuthorityDiagnostics Diagnostics { get; }

    /// <summary>
    /// 내 캐릭터의 새 확정 상태가 도착했습니다. 로컬 재조정이 여기서 일어납니다.
    /// </summary>
    event Action<HostCharacterSnapshot> LocalStateConfirmed;

    /// <summary>
    /// Entity가 월드에 등장했음을 알립니다. TCP Spawn이 근거이며 UDP가 아닙니다.
    /// </summary>
    void RegisterEntity(uint entityIdentifier);

    /// <summary>Entity가 월드에서 사라졌습니다.</summary>
    void UnregisterEntity(uint entityIdentifier);

    /// <summary>알고 있는 Entity인지 확인합니다.</summary>
    bool IsKnown(uint entityIdentifier);
}

/// <summary>2003 수신을 담당하는 <see cref="IWorldSnapshotService"/> 구현입니다.</summary>
public sealed class WorldSnapshotService : IWorldSnapshotService
{
    private readonly IUdpNetworkClient _udp;
    private readonly IHostAuthoritySession _session;
    private readonly IPlayerInputStream _input;
    private readonly Func<float> _clock;
    private readonly CompositeSubscription _subscriptions = new();

    private readonly Dictionary<uint, HostSnapshotBuffer> _remotesByEntity = new();
    private readonly List<HostSnapshotBuffer> _remotes = new();
    private readonly HashSet<uint> _knownEntities = new();
    private readonly Dictionary<uint, HostBodyStateRecord> _bodies = new();
    private readonly Dictionary<uint, uint> _bodyHostTicks = new();

    private HostCharacterSnapshot _localConfirmed;
    private bool _hasLocalConfirmed;
    private uint _localHostTick;

    private bool _disposed;

    public WorldSnapshotService(
        IUdpNetworkClient udp,
        IHostAuthoritySession session,
        IPlayerInputStream input = null,
        Func<float> clock = null)
    {
        _udp = udp ?? throw new ArgumentNullException(nameof(udp));
        _session = session ?? throw new ArgumentNullException(nameof(session));

        // 입력 스트림은 없어도 동작합니다 — 확정 tick을 알려 줄 상대가 없을 뿐입니다.
        // 관전 모드처럼 입력을 보내지 않는 구성에서 필요합니다.
        _input = input;
        _clock = clock ?? (() => Time.unscaledTime);

        _subscriptions.Add(_udp.Messages.Subscribe<WorldSnapshotNotification>(OnSnapshot));
        _session.WorldChanged += OnWorldChanged;
    }

    public IReadOnlyList<HostSnapshotBuffer> Remotes => _remotes;
    public IReadOnlyCollection<uint> BodyEntityIdentifiers => _bodies.Keys;
    public uint EventWatermark { get; private set; }
    public HostAuthorityDiagnostics Diagnostics => _session.Diagnostics;

    public event Action<HostCharacterSnapshot> LocalStateConfirmed;

    public bool TryGetRemote(uint entityIdentifier, out HostSnapshotBuffer buffer) =>
        _remotesByEntity.TryGetValue(entityIdentifier, out buffer);

    public bool TryGetLocalConfirmed(out HostCharacterSnapshot confirmed)
    {
        confirmed = _localConfirmed;
        return _hasLocalConfirmed;
    }

    public bool TryGetBody(uint entityIdentifier, out HostBodyStateRecord body) =>
        _bodies.TryGetValue(entityIdentifier, out body);

    public bool IsKnown(uint entityIdentifier) => _knownEntities.Contains(entityIdentifier);

    public void RegisterEntity(uint entityIdentifier)
    {
        if (_disposed || entityIdentifier == 0) return;
        if (!_knownEntities.Add(entityIdentifier)) return;

        // 내 Entity는 버퍼를 만들지 않습니다. 내 상태는 보간해서 그리는 것이 아니라
        // 예측과 비교해 재조정하는 것이라 성격이 다릅니다.
        if (entityIdentifier == _session.SelfEntityIdentifier) return;

        HostSnapshotBuffer buffer = new HostSnapshotBuffer(entityIdentifier);
        _remotesByEntity.Add(entityIdentifier, buffer);
        _remotes.Add(buffer);
    }

    public void UnregisterEntity(uint entityIdentifier)
    {
        if (_disposed) return;

        _knownEntities.Remove(entityIdentifier);
        _bodies.Remove(entityIdentifier);
        _bodyHostTicks.Remove(entityIdentifier);

        if (!_remotesByEntity.TryGetValue(entityIdentifier, out HostSnapshotBuffer buffer)) return;

        _remotesByEntity.Remove(entityIdentifier);
        _remotes.Remove(buffer);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _subscriptions.Dispose();
        _session.WorldChanged -= OnWorldChanged;
        ClearAll();
    }

    // ------------------------------------------------------------------ 수신

    private void OnSnapshot(WorldSnapshotNotification notification)
    {
        if (_disposed) return;

        // 이전 매치의 늦은 datagram일 수 있습니다. 상태를 바꾸기 전에 세대를 봅니다.
        if (!_session.Accepts(notification.World))
        {
            Diagnostics.SnapshotsDroppedWrongEpoch++;
            return;
        }

        float now = _clock();
        Diagnostics.LastSnapshotReceivedAt = now;
        Diagnostics.SnapshotPartsApplied++;

        // watermark는 뒤로 가지 않습니다. 부분 스냅샷이 순서를 바꿔 도착할 수 있습니다.
        if (SequenceComparison.IsNewer(notification.EventWatermark, EventWatermark))
            EventWatermark = notification.EventWatermark;

        for (int i = 0; i < notification.Characters.Count; i++)
            ApplyCharacter(notification.Characters[i], notification.HostTick, now);

        for (int i = 0; i < notification.Bodies.Count; i++)
            ApplyBody(notification.Bodies[i], notification.HostTick);
    }

    /// <summary>
    /// 레코드 하나를 반영합니다.
    /// </summary>
    /// <remarks>
    /// 최신성은 <b>Entity별로</b> 판단합니다. 스냅샷이 부분으로 쪼개져 오므로 패킷 하나를
    /// 통째로 판단하면, 이번 부분에만 들어 있던 Entity가 영영 갱신되지 않습니다. 이것이
    /// 기존 3004 경로(방 전체를 한 덩어리로 판단)와 결정적으로 다른 점입니다.
    /// </remarks>
    private void ApplyCharacter(HostCharacterStateRecord record, uint hostTick, float now)
    {
        // 표준안: 모르는 EntityId를 UDP만으로 Spawn하지 않습니다. 등장은 TCP
        // 트랜잭션의 Spawn이 근거이며, 그것이 오기 전의 UDP는 무시합니다.
        if (!_knownEntities.Contains(record.EntityIdentifier))
        {
            Diagnostics.UnknownEntityRecords++;
            return;
        }

        HostCharacterSnapshot snapshot = new HostCharacterSnapshot(
            hostTick, now, HostCharacterState.FromRecord(record));

        if (record.EntityIdentifier == _session.SelfEntityIdentifier)
        {
            ApplyLocal(snapshot);
            return;
        }

        if (!_remotesByEntity.TryGetValue(record.EntityIdentifier, out HostSnapshotBuffer buffer))
            return;

        if (!buffer.TryPush(snapshot)) Diagnostics.RecordsDroppedStale++;
    }

    private void ApplyLocal(in HostCharacterSnapshot snapshot)
    {
        if (_hasLocalConfirmed && !SequenceComparison.IsNewer(snapshot.HostTick, _localHostTick))
        {
            Diagnostics.RecordsDroppedStale++;
            return;
        }

        _localConfirmed = snapshot;
        _localHostTick = snapshot.HostTick;
        _hasLocalConfirmed = true;

        // 입력 history를 지우는 유일한 근거입니다. 표준안이 "송신 직후가 아니라 확정
        // tick 이후에 지운다"고 정한 지점이며, 이 값은 수신 ACK가 아니라 "그 tick까지는
        // 호스트가 결론을 냈다"는 뜻입니다.
        _input?.MarkResolved(snapshot.State.LastResolvedInputTick);

        LocalStateConfirmed?.Invoke(snapshot);
    }

    private void ApplyBody(HostBodyStateRecord record, uint hostTick)
    {
        // 투사체는 호스트가 Spawn을 확정하기 전에도 스냅샷에 나타날 수 있습니다.
        // 캐릭터와 달리 등장 자체를 UDP로 받아도 되는 이유는, 물체의 등장은
        // 소유권이나 게임 규칙을 바꾸지 않고 화면에만 영향을 주기 때문입니다.
        if (_bodyHostTicks.TryGetValue(record.EntityIdentifier, out uint lastTick) &&
            !SequenceComparison.IsNewer(hostTick, lastTick))
        {
            Diagnostics.RecordsDroppedStale++;
            return;
        }

        _bodies[record.EntityIdentifier] = record;
        _bodyHostTicks[record.EntityIdentifier] = hostTick;
    }

    private void OnWorldChanged(HostWorldContext world) => ClearAll();

    private void ClearAll()
    {
        _remotesByEntity.Clear();
        _remotes.Clear();
        _knownEntities.Clear();
        _bodies.Clear();
        _bodyHostTicks.Clear();
        _hasLocalConfirmed = false;
        _localHostTick = 0;
        EventWatermark = 0;
    }
}
