using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// 이동 상태 송수신을 게임 코드에서 감추는 앱 수명 서비스입니다.
/// </summary>
/// <remarks>
/// <b>이벤트가 없는 것은 의도입니다.</b> 30Hz로 들어오는 값마다 이벤트를 쏘면 초당 수백 번
/// 델리게이트를 타게 되고, 정작 소비자(원격 캐릭터 렌더링)는 어차피 매 프레임 최신 상태를
/// 다시 읽습니다. 지속 상태는 여기 보관하고 소비자가 <c>Update</c>에서 꺼내 쓰는 편이
/// 맞습니다 (<c>HowToUseGameEvent.md</c> §5 "고빈도 데이터").
///
/// 캐릭터의 <b>생성과 제거</b>는 여기서 알리지 않습니다. 그것은 TCP Room 이벤트가 기준이고
/// (명세 §8), 소비자는 <see cref="IRoomService"/>나
/// <see cref="IEntityIdRegistry.Changed"/>를 직접 구독합니다.
/// </remarks>
public interface IPlayerMovementService : IDisposable
{
    /// <summary>내 EntityId를 알 수 있으면 true입니다. 방 밖이면 false입니다.</summary>
    bool HasLocalEntity { get; }

    /// <summary>내 EntityId입니다. <see cref="HasLocalEntity"/>가 false면 0입니다.</summary>
    ushort LocalEntityIdentifier { get; }

    /// <summary>
    /// 지금까지 보낸 상태 수이자 다음에 실릴 <c>clientTick</c>의 기준입니다.
    /// Action이 시작된 시점을 <c>actionStartTick</c>으로 남길 때 씁니다.
    /// </summary>
    uint ClientTick { get; }

    /// <summary>원격 Entity별 snapshot 버퍼입니다. 내 Entity는 들어 있지 않습니다.</summary>
    IReadOnlyList<CharacterSnapshotBuffer> Remotes { get; }

    bool TryGetRemote(ushort entityIdentifier, out CharacterSnapshotBuffer buffer);

    /// <summary>
    /// 서버가 되돌려 준 <b>내</b> 상태입니다. 화면에는 적용하지 않고 보정·진단에만 씁니다.
    /// </summary>
    bool TryGetLocalCorrection(out CharacterSnapshot correction);

    MovementDiagnostics Diagnostics { get; }

    /// <summary>
    /// 로컬 캐릭터의 현재 상태를 서버로 올립니다. 매 프레임 불러도 됩니다 —
    /// 내부에서 고정 주기로 솎아냅니다.
    /// </summary>
    void PublishLocalState(in CharacterState state);
}

/// <summary>
/// 3003 송신과 3004 수신을 담당하는 <see cref="IPlayerMovementService"/> 구현입니다.
/// </summary>
public sealed class PlayerMovementService : IPlayerMovementService
{
    /// <summary>명세 기준 송신 주기입니다.</summary>
    public const float DefaultSendHz = 30f;

    private readonly IUdpNetworkClient _udp;
    private readonly IEntityIdRegistry _entities;
    private readonly IRoomService _room;
    private readonly UserSessionManager _session;
    private readonly Func<float> _clock;
    private readonly float _sendInterval;

    private readonly Dictionary<ushort, CharacterSnapshotBuffer> _remotesByEntity = new();
    private readonly List<CharacterSnapshotBuffer> _remotes = new();
    private readonly CompositeSubscription _subscriptions = new();

    private uint _lastServerTick;
    private bool _hasServerTick;
    private CharacterSnapshot _localCorrection;
    private bool _hasLocalCorrection;

    private uint _clientTick;
    private float _nextSendTime;
    private bool _disposed;

    public PlayerMovementService(
        IUdpNetworkClient udp,
        IEntityIdRegistry entities,
        IRoomService room,
        UserSessionManager session,
        float sendHz = DefaultSendHz,
        Func<float> clock = null)
    {
        if (sendHz <= 0f) throw new ArgumentOutOfRangeException(nameof(sendHz));

        _udp = udp ?? throw new ArgumentNullException(nameof(udp));
        _entities = entities ?? throw new ArgumentNullException(nameof(entities));
        _room = room ?? throw new ArgumentNullException(nameof(room));
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _sendInterval = 1f / sendHz;

        // 테스트가 시간을 통제할 수 있도록 시계를 주입받습니다. Time.unscaledTime을 쓰는
        // 이유는 일시정지나 슬로모션 중에도 네트워크 주기는 그대로여야 하기 때문입니다.
        _clock = clock ?? (() => Time.unscaledTime);

        _subscriptions.Add(_udp.Messages.Subscribe<RoomCharacterSnapshotNotification>(OnSnapshot));
        _entities.Changed += OnEntitiesChanged;
        _room.Exited += OnRoomExited;

        SyncRemotesWithRegistry();
    }

    public bool HasLocalEntity => LocalEntityIdentifier != 0;
    public uint ClientTick => _clientTick;
    public ushort LocalEntityIdentifier { get; private set; }
    public IReadOnlyList<CharacterSnapshotBuffer> Remotes => _remotes;
    public MovementDiagnostics Diagnostics { get; } = new MovementDiagnostics();

    public bool TryGetRemote(ushort entityIdentifier, out CharacterSnapshotBuffer buffer) =>
        _remotesByEntity.TryGetValue(entityIdentifier, out buffer);

    public bool TryGetLocalCorrection(out CharacterSnapshot correction)
    {
        correction = _localCorrection;
        return _hasLocalCorrection;
    }

    public void PublishLocalState(in CharacterState state)
    {
        if (_disposed || !HasLocalEntity) return;

        // 연결 전이나 끊긴 뒤에는 조용히 넘어갑니다. 확인하지 않고 보내면 파이프라인이
        // 30Hz로 예외를 던져 로그가 그것만으로 가득 찹니다.
        if (_udp.State != NetworkConnectionState.Connected) return;

        float now = _clock();
        if (now < _nextSendTime) return;

        // 다음 목표는 "지금 + 주기"가 아니라 "직전 목표 + 주기"입니다. 프레임 경계에
        // 걸려 매번 조금씩 늦어지는 것이 누적되면 실제 송신율이 30Hz 아래로 내려갑니다.
        _nextSendTime += _sendInterval;

        // 씬 로딩처럼 오래 멈췄다 돌아오면 목표 시각이 한참 과거입니다. 그대로 두면
        // 밀린 횟수만큼 매 프레임 몰아 보내게 되므로 현재 기준으로 다시 잡습니다.
        if (_nextSendTime < now) _nextSendTime = now + _sendInterval;

        Send(state);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _subscriptions.Dispose();
        _entities.Changed -= OnEntitiesChanged;
        _room.Exited -= OnRoomExited;
        ClearRemotes();
    }

    // ------------------------------------------------------------------ 송신

    /// <summary>
    /// 변화 임계값으로 솎아내지 않고 <b>항상</b> 고정 주기로 보냅니다.
    /// </summary>
    /// <remarks>
    /// 51 bytes × 30Hz = 초당 1.5KB입니다. 6인 방에서 아낄 이유가 없는 양이고, 멈췄다고
    /// 송신을 끊으면 그 직전 패킷이 유실됐을 때 서버가 "달리는 중"인 마지막 상태를 계속
    /// 들고 있게 됩니다. 계속 보내면 다음 패킷이 알아서 고쳐 줍니다.
    /// </remarks>
    private void Send(in CharacterState state)
    {
        UpdateCharacterStateRequest request = new UpdateCharacterStateRequest(
            LocalEntityIdentifier,
            unchecked(++_clientTick),
            state.Position.x, state.Position.y, state.Position.z,
            NormalizeYaw(state.Yaw),
            state.Velocity.x, state.Velocity.y, state.Velocity.z,
            state.Flags & CharacterStateFlags.Known,
            state.ActionState,
            state.ActionSequence,
            state.ActionStartTick);

        Diagnostics.LocalStatesSent++;

        // SendAsync는 로컬 소켓에 넘기는 것까지만 기다립니다. 그 완료를 호출자의
        // Update가 기다릴 이유가 없으므로 결과만 관찰하고 흘려보냅니다.
        _ = ObserveSendAsync(_udp.SendAsync(request));
    }

    private async Task ObserveSendAsync(ValueTask send)
    {
        try
        {
            await send;
        }
        catch (Exception exception)
        {
            Diagnostics.LocalSendFailures++;

            // 30Hz로 실패하면 로그가 도배되므로 처음 몇 번만 남깁니다.
            if (Diagnostics.LocalSendFailures <= 3)
                LogPrinter.LogWarning($"[PlayerMovement] 상태 전송 실패: {exception.Message}");
        }
    }

    /// <summary>
    /// [0, 360)으로 접습니다. <c>eulerAngles</c>는 이미 이 범위지만, 누적 회전이나
    /// <c>LerpAngle</c> 결과는 음수가 될 수 있어 경계에서 한 번 정리합니다.
    /// </summary>
    private static float NormalizeYaw(float yaw)
    {
        if (float.IsNaN(yaw) || float.IsInfinity(yaw)) return 0f;
        float wrapped = yaw % 360f;
        return wrapped < 0f ? wrapped + 360f : wrapped;
    }

    // ------------------------------------------------------------------ 수신

    private void OnSnapshot(RoomCharacterSnapshotNotification notification)
    {
        if (_disposed) return;

        // 방 밖에서 도착한 snapshot입니다. 이전 방의 늦은 패킷일 수 있습니다.
        if (_room.Current == null) return;

        // 오래되거나 중복된 snapshot은 통째로 버립니다. 레코드별로 판단하지 않는 이유는
        // 서버가 한 tick의 방 상태를 하나로 묶어 보내기 때문입니다 — 일부만 적용하면
        // 서로 다른 시점의 상태가 한 화면에 섞입니다.
        if (_hasServerTick && !SequenceComparison.IsNewer(notification.ServerTick, _lastServerTick))
        {
            Diagnostics.SnapshotsDroppedStale++;
            return;
        }

        _lastServerTick = notification.ServerTick;
        _hasServerTick = true;

        // 코덱은 datagram에 들어가는지만 봅니다. "이 방에 몇 명이어야 하는가"는 방 상태를
        // 아는 여기서 봅니다. 넘쳐도 버리지 않고 아는 Entity만 반영합니다 — 하나 더 왔다고
        // snapshot 전체를 버리면 모두가 멈춥니다.
        if (notification.Characters.Count > _room.Current.MaximumPlayers)
            Diagnostics.OverCapacitySnapshots++;

        float now = _clock();
        Diagnostics.LastSnapshotReceivedAt = now;
        Diagnostics.SnapshotsApplied++;

        for (int i = 0; i < notification.Characters.Count; i++)
        {
            CharacterSnapshotRecord record = notification.Characters[i];

            // 명세 §8: 모르는 EntityId를 UDP만으로 Spawn하지 않습니다.
            if (!_entities.IsKnown(record.EntityIdentifier))
            {
                Diagnostics.UnknownEntityRecords++;
                continue;
            }

            CharacterSnapshot snapshot = new CharacterSnapshot(
                notification.ServerTick, now, ToState(record));

            if (record.EntityIdentifier == LocalEntityIdentifier)
            {
                _localCorrection = snapshot;
                _hasLocalCorrection = true;
                continue;
            }

            if (_remotesByEntity.TryGetValue(record.EntityIdentifier, out CharacterSnapshotBuffer buffer))
                buffer.Push(snapshot);
        }
    }

    private static CharacterState ToState(CharacterSnapshotRecord record) =>
        new CharacterState(
            new Vector3(record.PositionX, record.PositionY, record.PositionZ),
            record.Yaw,
            new Vector3(record.VelocityX, record.VelocityY, record.VelocityZ),
            record.Flags,
            record.ActionState,
            record.ActionSequence,
            record.ActionStartTick);

    // ------------------------------------------------------------------ 명단

    private void OnEntitiesChanged() => SyncRemotesWithRegistry();

    private void OnRoomExited(RoomExitedInfo info)
    {
        ClearRemotes();
        _hasServerTick = false;
        _hasLocalCorrection = false;
        LocalEntityIdentifier = 0;
    }

    /// <summary>
    /// 방 명단에 맞춰 버퍼를 만들고 지웁니다. 여기가 Entity 존재의 유일한 진입점입니다.
    /// </summary>
    private void SyncRemotesWithRegistry()
    {
        if (_disposed) return;

        LocalEntityIdentifier =
            _entities.TryGetEntityIdentifier(_session.PlayerId, out ushort mine) ? mine : (ushort)0;

        // 명단에서 빠진 Entity의 버퍼를 걷어냅니다.
        for (int i = _remotes.Count - 1; i >= 0; i--)
        {
            ushort entityIdentifier = _remotes[i].EntityIdentifier;
            if (_entities.IsKnown(entityIdentifier) && entityIdentifier != LocalEntityIdentifier)
                continue;

            _remotesByEntity.Remove(entityIdentifier);
            _remotes.RemoveAt(i);
        }

        // 새로 들어온 Entity의 버퍼를 만듭니다.
        IReadOnlyList<ushort> current = _entities.EntityIdentifiers;
        for (int i = 0; i < current.Count; i++)
        {
            ushort entityIdentifier = current[i];
            if (entityIdentifier == LocalEntityIdentifier) continue;
            if (_remotesByEntity.ContainsKey(entityIdentifier)) continue;

            _entities.TryGetPlayerIdentifier(entityIdentifier, out ulong playerIdentifier);
            CharacterSnapshotBuffer buffer =
                new CharacterSnapshotBuffer(entityIdentifier, playerIdentifier);
            _remotesByEntity.Add(entityIdentifier, buffer);
            _remotes.Add(buffer);
        }
    }

    private void ClearRemotes()
    {
        _remotesByEntity.Clear();
        _remotes.Clear();
    }
}
