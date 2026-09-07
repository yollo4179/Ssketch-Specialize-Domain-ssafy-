using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

public enum HostAuthorityNetworkRole
{
    Client,
    Host,
}

public sealed class RoutedHostInputBatch
{
    public RoutedHostInputBatch(
        ushort actorEntityIdentifier,
        IReadOnlyList<HostInputCommand> commands)
    {
        ActorEntityIdentifier = actorEntityIdentifier;
        Commands = commands ?? throw new ArgumentNullException(nameof(commands));
    }

    public ushort ActorEntityIdentifier { get; }
    public IReadOnlyList<HostInputCommand> Commands { get; }
}

public sealed class HostAuthorityNetworkDiagnostics
{
    public int InputBatchesReceived { get; internal set; }
    public int InputBatchesIgnoredContext { get; internal set; }
    public int InputBatchesIgnoredActor { get; internal set; }
    public int HostSnapshotsSent { get; internal set; }
    public int HostSnapshotSendFailures { get; internal set; }
    public int SnapshotsReceived { get; internal set; }
    public int SnapshotsIgnoredContext { get; internal set; }
}

/// <summary>
/// 3200~3203 Wire DTO와 게임 로직 사이의 앱 수명 서비스입니다. capability/authority
/// context를 서버에서 받은 뒤 <see cref="Activate"/>해야만 송수신을 게임에 전달합니다.
/// 서버가 아직 구현되지 않은 개발 환경에서는 비활성 상태로 남아 기존 3003/3004 경로를
/// 건드리지 않습니다.
/// </summary>
public sealed class HostAuthorityNetworkService : IDisposable
{
    public const int DefaultSimulationHz = 60;
    public const int DefaultSnapshotHz = 30;

    private readonly IUdpNetworkClient _udp;
    private readonly INetworkClient _tcp;
    private readonly IEntityIdRegistry _entities;
    private readonly IRoomService _room;
    private readonly UserSessionManager _session;
    private readonly CompositeSubscription _subscriptions = new();

    private bool _disposed;
    private bool _active;
    private HostAuthorityWorldContext _context;
    private HostAuthorityNetworkRole _role;

    public HostAuthorityNetworkService(
        INetworkClient tcp,
        IUdpNetworkClient udp,
        IEntityIdRegistry entities,
        IRoomService room,
        UserSessionManager session)
    {
        _tcp = tcp ?? throw new ArgumentNullException(nameof(tcp));
        _udp = udp ?? throw new ArgumentNullException(nameof(udp));
        _entities = entities ?? throw new ArgumentNullException(nameof(entities));
        _room = room ?? throw new ArgumentNullException(nameof(room));
        _session = session ?? throw new ArgumentNullException(nameof(session));

        _subscriptions.Add(
            _udp.Messages.Subscribe<PlayerInputBatchNotification>(OnInputBatch));
        _subscriptions.Add(
            _udp.Messages.Subscribe<WorldSnapshotNotification>(OnWorldSnapshot));
        _subscriptions.Add(
            _tcp.Messages.Subscribe<ObjectSpawnNotification>(OnObjectSpawned));
        _subscriptions.Add(
            _tcp.Messages.Subscribe<ObjectDespawnNotification>(OnObjectDespawned));
        _subscriptions.Add(
            _tcp.Messages.Subscribe<StateEffectAppliedNotification>(OnStateEffectApplied));
        _subscriptions.Add(
            _tcp.Messages.Subscribe<StateEffectRemovedNotification>(OnStateEffectRemoved));
        _subscriptions.Add(
            _tcp.Messages.Subscribe<GameLifecycleNotification>(OnLifecycleChanged));
        _subscriptions.Add(
            _tcp.Messages.Subscribe<GameLifecycleReadyNotification>(OnLifecycleReady));
        _room.Exited += OnRoomExited;
    }

    public bool IsActive => _active;
    public bool IsHost => _active && _role == HostAuthorityNetworkRole.Host;
    public HostAuthorityWorldContext Context => _context;
    public HostAuthorityNetworkDiagnostics Diagnostics { get; } =
        new HostAuthorityNetworkDiagnostics();

    /// <summary>Relay가 소유자를 검증해 host에게 넘긴 입력입니다.</summary>
    public event Action<RoutedHostInputBatch> RoutedInputReceived;

    /// <summary>비호스트 클라이언트가 보간/보정 계층에 넘길 authoritative snapshot입니다.</summary>
    public event Action<WorldSnapshotNotification> SnapshotReceived;
    public event Action<ObjectSpawnNotification> ObjectSpawned;
    public event Action<ObjectDespawnNotification> ObjectDespawned;
    public event Action<StateEffectAppliedNotification> StateEffectApplied;
    public event Action<StateEffectRemovedNotification> StateEffectRemoved;
    public event Action<GameLifecycleNotification> LifecycleChanged;
    public event Action<GameLifecycleReadyNotification> LifecycleReady;

    /// <summary>
    /// capability 응답과 authority context를 모두 검증한 호출부에서 활성화합니다. RoomId와
    /// 로컬 host 역할을 다시 대조해 잘못된 세대가 InGame에 들어오지 못하게 합니다.
    /// </summary>
    public void Activate(
        HostAuthorityWorldContext context,
        HostAuthorityNetworkRole role)
    {
        ThrowIfDisposed();
        RoomSnapshot room = _room.Current;
        if (room == null || room.RoomId != context.RoomIdentifier)
            throw new InvalidOperationException("현재 Room과 host-authority context가 일치하지 않습니다.");

        bool localIsRoomHost = room.HostPlayerId == _session.PlayerId;
        if ((role == HostAuthorityNetworkRole.Host) != localIsRoomHost)
            throw new InvalidOperationException("Room 방장과 요청한 host-authority 역할이 일치하지 않습니다.");

        _context = context;
        _role = role;
        _active = true;
    }

    public void Deactivate()
    {
        _active = false;
        _context = default;
        _role = HostAuthorityNetworkRole.Client;
    }

    /// <summary>비호스트 로컬 actor의 입력을 relay로 보냅니다. Host 자신은 호출하지 않습니다.</summary>
    public ValueTask SendLocalInputBatchAsync(
        ushort actorEntityIdentifier,
        IReadOnlyList<HostInputCommand> commands,
        CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        RequireActive(HostAuthorityNetworkRole.Client);
        if (!_entities.TryGetEntityIdentifier(_session.PlayerId, out ushort local)
            || local != actorEntityIdentifier)
        {
            throw new InvalidOperationException("로컬 Session이 소유하지 않은 actor 입력은 보낼 수 없습니다.");
        }

        return _udp.SendAsync(
            new PlayerInputBatchRequest(
                _context,
                actorEntityIdentifier,
                ToWireCommands(commands)),
            cancellationToken);
    }

    /// <summary>
    /// 물리 후 캡처한 host frame을 MTU 예산에 맞춰 나누어 relay로 보냅니다. 같은 frame의
    /// 모든 part는 snapshotId와 hostTick이 같습니다.
    /// </summary>
    public async ValueTask SendHostSnapshotAsync(
        HostWorldSnapshotFrame frame,
        uint snapshotIdentifier,
        CancellationToken cancellationToken = default)
    {
        if (frame == null) throw new ArgumentNullException(nameof(frame));
        ThrowIfDisposed();
        RequireActive(HostAuthorityNetworkRole.Host);

        int maximum = HostAuthorityMovementProtocol.MaximumCharactersPerPart;
        int partCount = Math.Max(1, (frame.Actors.Count + maximum - 1) / maximum);
        if (partCount > HostAuthorityMovementProtocol.MaximumSnapshotParts)
            throw new ArgumentOutOfRangeException(nameof(frame), "Snapshot part 상한을 넘었습니다.");

        for (int part = 0; part < partCount; part++)
        {
            int start = part * maximum;
            int count = Math.Min(maximum, frame.Actors.Count - start);
            HostCharacterStateRecord[] records = new HostCharacterStateRecord[Math.Max(0, count)];
            for (int i = 0; i < records.Length; i++)
                records[i] = ToWireState(frame.Actors[start + i]);

            await _udp.SendAsync(
                new HostWorldSnapshotRequest(
                    _context,
                    snapshotIdentifier,
                    frame.HostTick,
                    (byte)part,
                    (byte)partCount,
                    records),
                cancellationToken);
            Diagnostics.HostSnapshotsSent++;
        }
    }

    public ValueTask SendObjectSpawnAsync(
        AuthorityObjectSpawnRecord record,
        CancellationToken cancellationToken = default)
    {
        RequireCommonSend(HostAuthorityNetworkRole.Host);
        return _tcp.SendAsync(new HostObjectSpawnRequest(_context, record), cancellationToken);
    }

    public ValueTask SendObjectDespawnAsync(
        AuthorityObjectDespawnRecord record,
        CancellationToken cancellationToken = default)
    {
        RequireCommonSend(HostAuthorityNetworkRole.Host);
        return _tcp.SendAsync(new HostObjectDespawnRequest(_context, record), cancellationToken);
    }

    public ValueTask SendStateEffectApplyAsync(
        AuthorityStateEffectRecord record,
        CancellationToken cancellationToken = default)
    {
        RequireCommonSend(HostAuthorityNetworkRole.Host);
        return _tcp.SendAsync(new HostStateEffectApplyRequest(_context, record), cancellationToken);
    }

    public ValueTask SendStateEffectRemoveAsync(
        AuthorityStateEffectRemovalRecord record,
        CancellationToken cancellationToken = default)
    {
        RequireCommonSend(HostAuthorityNetworkRole.Host);
        return _tcp.SendAsync(new HostStateEffectRemoveRequest(_context, record), cancellationToken);
    }

    public ValueTask SendLifecycleAsync(
        AuthorityGameLifecycleRecord record,
        CancellationToken cancellationToken = default)
    {
        RequireCommonSend(HostAuthorityNetworkRole.Host);
        return _tcp.SendAsync(new HostGameLifecycleRequest(_context, record), cancellationToken);
    }

    public ValueTask SendLifecycleReadyAsync(
        uint lifecycleRevision,
        uint baselineRevision,
        bool isReady,
        CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        if (!_active)
            throw new InvalidOperationException("Host-authority network context가 활성화되지 않았습니다.");
        if (_tcp.State != NetworkConnectionState.Connected)
            throw new NetworkDisconnectedException("TCP client가 연결되지 않았습니다.");
        return _tcp.SendAsync(
            new GameLifecycleReadyRequest(
                _context, lifecycleRevision, baselineRevision, isReady),
            cancellationToken);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Deactivate();
        _subscriptions.Dispose();
        _room.Exited -= OnRoomExited;
    }

    private void OnInputBatch(PlayerInputBatchNotification notification)
    {
        if (!_active || _role != HostAuthorityNetworkRole.Host) return;
        if (notification.Context != _context)
        {
            Diagnostics.InputBatchesIgnoredContext++;
            return;
        }

        if (!_entities.IsKnown(notification.ActorEntityIdentifier))
        {
            Diagnostics.InputBatchesIgnoredActor++;
            return;
        }

        // Host의 로컬 입력은 이미 같은 HostInputBuffer에 직접 들어갑니다. relay loopback을
        // 다시 넣으면 충돌/중복 진단만 오염되므로 명시적으로 무시합니다.
        if (_entities.TryGetEntityIdentifier(_session.PlayerId, out ushort local)
            && local == notification.ActorEntityIdentifier)
        {
            Diagnostics.InputBatchesIgnoredActor++;
            return;
        }

        HostInputCommand[] commands = new HostInputCommand[notification.Commands.Count];
        for (int i = 0; i < commands.Length; i++)
            commands[i] = ToDomainCommand(notification.Commands[i]);

        Diagnostics.InputBatchesReceived++;
        Raise(RoutedInputReceived,
            new RoutedHostInputBatch(notification.ActorEntityIdentifier, commands));
    }

    private void OnWorldSnapshot(WorldSnapshotNotification notification)
    {
        // Host는 자기 snapshot loopback으로 캐릭터를 다시 움직이지 않습니다.
        if (!_active || _role == HostAuthorityNetworkRole.Host) return;
        if (notification.Context != _context)
        {
            Diagnostics.SnapshotsIgnoredContext++;
            return;
        }

        Diagnostics.SnapshotsReceived++;
        Raise(SnapshotReceived, notification);
    }

    private void OnObjectSpawned(ObjectSpawnNotification notification)
    {
        if (AcceptCommon(notification.Context)) Raise(ObjectSpawned, notification);
    }

    private void OnObjectDespawned(ObjectDespawnNotification notification)
    {
        if (AcceptCommon(notification.Context)) Raise(ObjectDespawned, notification);
    }

    private void OnStateEffectApplied(StateEffectAppliedNotification notification)
    {
        if (AcceptCommon(notification.Context)) Raise(StateEffectApplied, notification);
    }

    private void OnStateEffectRemoved(StateEffectRemovedNotification notification)
    {
        if (AcceptCommon(notification.Context)) Raise(StateEffectRemoved, notification);
    }

    private void OnLifecycleChanged(GameLifecycleNotification notification)
    {
        if (AcceptCommon(notification.Context)) Raise(LifecycleChanged, notification);
    }

    private void OnLifecycleReady(GameLifecycleReadyNotification notification)
    {
        if (!_active || _role != HostAuthorityNetworkRole.Host) return;
        if (notification.Context != _context) return;
        if (!_entities.IsKnown(notification.Record.ActorEntityIdentifier)) return;
        Raise(LifecycleReady, notification);
    }

    private void OnRoomExited(RoomExitedInfo info) => Deactivate();

    private static IReadOnlyList<HostInputCommandRecord> ToWireCommands(
        IReadOnlyList<HostInputCommand> commands)
    {
        if (commands == null) throw new ArgumentNullException(nameof(commands));
        if (commands.Count < 1
            || commands.Count > HostAuthorityMovementProtocol.MaximumInputCommandsPerBatch)
            throw new ArgumentOutOfRangeException(nameof(commands));

        HostInputCommandRecord[] records = new HostInputCommandRecord[commands.Count];
        for (int i = 0; i < records.Length; i++)
        {
            HostInputCommand command = commands[i];
            records[i] = new HostInputCommandRecord(
                command.InputTick,
                command.MoveX,
                command.MoveZ,
                command.AimYaw,
                command.AimPitch,
                (ushort)command.HeldButtons,
                (ushort)command.PressedButtons,
                command.ShotIdentifier,
                command.ViewTick);
        }
        return records;
    }

    private static HostInputCommand ToDomainCommand(HostInputCommandRecord command) =>
        new HostInputCommand(
            command.InputTick,
            command.MoveX,
            command.MoveZ,
            command.AimYaw,
            command.AimPitch,
            (HostHeldButtons)command.HeldButtons,
            (HostPressedButtons)command.PressedButtons,
            command.ShotIdentifier,
            command.ViewTick);

    private static HostCharacterStateRecord ToWireState(HostActorSnapshot snapshot)
    {
        if (snapshot.EntityIdentifier == 0 || snapshot.EntityIdentifier > ushort.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(snapshot), "현재 Room EntityId는 ushort여야 합니다.");

        CharacterMotorState state = snapshot.MotorState;
        byte flags = 0;
        if (state.IsGrounded) flags |= HostAuthorityMovementProtocol.GroundedFlag;
        if (state.IsCarrying) flags |= HostAuthorityMovementProtocol.CarryingFlag;
        return new HostCharacterStateRecord(
            (ushort)snapshot.EntityIdentifier,
            snapshot.StateRevision,
            snapshot.LastResolvedInputTick,
            state.Position.x,
            state.Position.y,
            state.Position.z,
            state.VisualYaw,
            state.MotorVelocity.x,
            state.MotorVelocity.y,
            state.MotorVelocity.z,
            state.ExternalVelocity.x,
            state.ExternalVelocity.y,
            state.ExternalVelocity.z,
            flags);
    }

    private void RequireActive(HostAuthorityNetworkRole expectedRole)
    {
        if (!_active)
            throw new InvalidOperationException("Host-authority network context가 활성화되지 않았습니다.");
        if (_role != expectedRole)
            throw new InvalidOperationException($"{expectedRole} 역할에서만 호출할 수 있습니다.");
        if (_udp.State != NetworkConnectionState.Connected)
            throw new NetworkDisconnectedException("UDP client가 연결되지 않았습니다.");
    }

    private void RequireCommonSend(HostAuthorityNetworkRole expectedRole)
    {
        ThrowIfDisposed();
        if (!_active || _role != expectedRole)
            throw new InvalidOperationException($"활성 {expectedRole} 역할에서만 호출할 수 있습니다.");
        if (_tcp.State != NetworkConnectionState.Connected)
            throw new NetworkDisconnectedException("TCP client가 연결되지 않았습니다.");
    }

    private bool AcceptCommon(HostAuthorityWorldContext context) =>
        _active && context == _context;

    private void ThrowIfDisposed()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(HostAuthorityNetworkService));
    }

    private static void Raise<T>(Action<T> handlers, T value)
    {
        if (handlers == null) return;
        foreach (Action<T> handler in handlers.GetInvocationList())
        {
            try { handler(value); }
            catch (Exception exception) { Debug.LogException(exception); }
        }
    }
}
