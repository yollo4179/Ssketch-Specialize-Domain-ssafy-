using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// 공용 오브젝트의 상태와 명령을 게임 코드에 도메인 용어로 제공하는 앱 수명 서비스입니다.
/// </summary>
/// <remarks>
/// <b>정책 A</b>입니다(<c>GameEventWithNetwork.md</c> §5.1). 명령의 성공 응답으로는 상태를
/// 바꾸지 않고, 방 전체가 함께 받는 확정 알림에서만 바꿉니다. 요청자와 관찰자가 같은
/// 경로를 타야 내 화면과 남의 화면이 어긋나지 않습니다.
///
/// 오브젝트의 <b>존재</b>도 서버가 정합니다. 전체 목록(2407)과 변경 알림(2406)만이
/// 상태를 만들고 지웁니다 — 클라이언트가 그림을 만들었다고 목록에 끼워 넣지 않습니다.
/// </remarks>
public interface IWorldObjectService : IDisposable
{
    /// <summary>지금 방에 있는 오브젝트 전부입니다.</summary>
    IReadOnlyList<WorldObjectState> Objects { get; }

    bool TryGet(ushort entityIdentifier, out WorldObjectState state);

    /// <summary>내 캐릭터의 EntityId입니다. 방 밖이면 0입니다.</summary>
    ushort LocalEntityIdentifier { get; }

    /// <summary>내가 지금 들고 있는 오브젝트입니다. 없으면 null입니다.</summary>
    WorldObjectState HeldByLocalPlayer { get; }

    /// <summary>서버가 확정한 변화 한 건입니다.</summary>
    event Action<WorldObjectChange> Changed;

    /// <summary>전체 목록을 다시 받아 상태를 통째로 맞췄을 때 발행됩니다.</summary>
    event Action Resynchronized;

    Task<WorldObjectCommandResult> PickUpAsync(
        ushort entityIdentifier, TimeSpan timeout, CancellationToken cancellationToken = default);

    Task<WorldObjectCommandResult> DropAsync(
        ushort entityIdentifier, TimeSpan timeout, CancellationToken cancellationToken = default);

    Task<WorldObjectCommandResult> PlaceAsync(
        ushort entityIdentifier, byte locationSlot,
        TimeSpan timeout, CancellationToken cancellationToken = default);
}

public sealed class WorldObjectService : IWorldObjectService
{
    private readonly INetworkClient _network;
    private readonly IEntityIdRegistry _entities;
    private readonly IRoomService _room;
    private readonly UserSessionManager _session;
    private readonly IHostAuthoritySession _hostSession;
    private readonly IHostAuthorityObjectService _hostObjects;
    private readonly CompositeSubscription _subscriptions = new();
    private readonly SemaphoreSlim _commands = new SemaphoreSlim(1, 1);

    private readonly Dictionary<ushort, WorldObjectState> _objectsByEntity = new();
    private readonly Dictionary<ushort, ushort> _ownersByEntity = new();
    private readonly Dictionary<ushort, uint> _revisionsByEntity = new();
    private readonly List<WorldObjectState> _objects = new();

    private bool _disposed;

    public WorldObjectService(
        INetworkClient network,
        IEntityIdRegistry entities,
        IRoomService room,
        UserSessionManager session)
        : this(network, entities, room, session, null)
    {
    }

    public WorldObjectService(
        INetworkClient network,
        IEntityIdRegistry entities,
        IRoomService room,
        UserSessionManager session,
        IHostAuthoritySession hostSession,
        IHostAuthorityObjectService hostObjects = null)
    {
        _network = network ?? throw new ArgumentNullException(nameof(network));
        _entities = entities ?? throw new ArgumentNullException(nameof(entities));
        _room = room ?? throw new ArgumentNullException(nameof(room));
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _hostSession = hostSession;
        _hostObjects = hostObjects;

        if (_hostSession == null)
        {
            // 호스트 권위 세션을 주지 않는 기존 에디터 테스트만 구형 DTO를 사용합니다.
            _subscriptions.Add(_network.Messages.Subscribe<WorldObjectSnapshotNotification>(OnSnapshot));
            _subscriptions.Add(_network.Messages.Subscribe<WorldObjectChangedNotification>(OnChanged));
        }
        else
        {
            _subscriptions.Add(_network.Messages.Subscribe<ObjectSpawnNotification>(OnObjectSpawn));
            _subscriptions.Add(_network.Messages.Subscribe<ObjectStateCommitNotification>(OnStateCommit));
        }
        _room.Exited += OnRoomExited;
    }

    public IReadOnlyList<WorldObjectState> Objects => _objects;
    public event Action<WorldObjectChange> Changed;
    public event Action Resynchronized;

    public ushort LocalEntityIdentifier =>
        _entities.TryGetEntityIdentifier(_session.PlayerId, out ushort entityIdentifier)
            ? entityIdentifier : (ushort)0;

    public WorldObjectState HeldByLocalPlayer
    {
        get
        {
            ushort local = LocalEntityIdentifier;
            if (local == 0) return null;

            for (int i = 0; i < _objects.Count; i++)
                if (_objects[i].HolderEntityIdentifier == local) return _objects[i];
            return null;
        }
    }

    public bool TryGet(ushort entityIdentifier, out WorldObjectState state) =>
        _objectsByEntity.TryGetValue(entityIdentifier, out state);

    public Task<WorldObjectCommandResult> PickUpAsync(
        ushort entityIdentifier, TimeSpan timeout, CancellationToken cancellationToken = default) =>
        SendCommandAsync(entityIdentifier, HostObjectAction.PickupDroppedPainting,
            WorldObjectProtocol.NoLocationSlot, timeout, cancellationToken);

    public Task<WorldObjectCommandResult> DropAsync(
        ushort entityIdentifier, TimeSpan timeout, CancellationToken cancellationToken = default) =>
        SendCommandAsync(entityIdentifier, HostObjectAction.DropPainting,
            WorldObjectProtocol.NoLocationSlot, timeout, cancellationToken);

    public Task<WorldObjectCommandResult> PlaceAsync(
        ushort entityIdentifier, byte locationSlot,
        TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        if (locationSlot == WorldObjectProtocol.NoLocationSlot)
            throw new ArgumentOutOfRangeException(nameof(locationSlot),
                "Place에는 놓을 자리가 필요합니다. 내려놓기는 DropAsync를 쓰십시오.");

        return SendCommandAsync(entityIdentifier, HostObjectAction.PlacePainting,
            locationSlot, timeout, cancellationToken);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _subscriptions.Dispose();
        _room.Exited -= OnRoomExited;
        _commands.Dispose();
        Clear();
    }

    // ------------------------------------------------------------------ 명령

    private async Task<WorldObjectCommandResult> SendCommandAsync(
        ushort entityIdentifier,
        HostObjectAction command,
        byte locationSlot,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(WorldObjectService));
        if (_room.Current == null)
            return new WorldObjectCommandResult(PacketResultCode.NotInRoom);
        if (!EntityIdRange.IsWorldObject(entityIdentifier))
            throw new ArgumentOutOfRangeException(nameof(entityIdentifier),
                $"{entityIdentifier}는 월드 오브젝트 구간(1000~4999)이 아닙니다.");

        // 연타로 명령이 겹치지 않게 합니다. RoomService의 명령 직렬화와 같은 이유입니다.
        await _commands.WaitAsync(cancellationToken);
        try
        {
            if (_hostSession == null)
            {
                WorldObjectCommand legacyCommand = command == HostObjectAction.PickupDroppedPainting
                    ? WorldObjectCommand.PickUp
                    : command == HostObjectAction.DropPainting ? WorldObjectCommand.Drop : WorldObjectCommand.Place;
                WorldObjectCommandResponse legacyResponse =
                    await _network.RequestAsync<WorldObjectCommandRequest, WorldObjectCommandResponse>(
                        new WorldObjectCommandRequest(entityIdentifier, legacyCommand, locationSlot),
                        timeout, cancellationToken);
                return new WorldObjectCommandResult(legacyResponse.Result);
            }
            if (!_hostSession.HasWorld)
                return new WorldObjectCommandResult(PacketResultCode.InvalidState);

            ulong requestIdentifier = unchecked((ulong)DateTime.UtcNow.Ticks);
            _revisionsByEntity.TryGetValue(entityIdentifier, out uint expectedObjectRevision);
            ObjectInteractionRequest request = new ObjectInteractionRequest(
                _hostSession.World,
                requestIdentifier,
                _hostSession.EstimatedHostTick,
                command,
                entityIdentifier,
                expectedObjectRevision,
                0,
                0,
                locationSlot == WorldObjectProtocol.NoLocationSlot ? 0u : locationSlot,
                requestIdentifier);
            ObjectInteractionResponse response = _hostObjects != null
                ? await _hostObjects.RequestAsync(request, timeout, cancellationToken)
                : await _network.RequestAsync<ObjectInteractionRequest, ObjectInteractionResponse>(
                    request, timeout, cancellationToken);

            // 성공해도 여기서 상태를 바꾸지 않습니다 — 확정 알림이 바꿉니다.
            return new WorldObjectCommandResult(
                response.Result.Result == HostObjectResultCode.Success
                    ? PacketResultCode.Success : PacketResultCode.InvalidState);
        }
        finally
        {
            _commands.Release();
        }
    }

    // ------------------------------------------------------------------ 수신

    /// <summary>전체 목록으로 상태를 통째로 맞춥니다. 방에 들어오거나 씬에 진입할 때 옵니다.</summary>
    /// <remarks>
    /// <b>방에 들어와 있는지를 보지 않습니다.</b> 서버는 방 입장 응답 직후에 목록을 보내는데,
    /// <see cref="IRoomService.Current"/>는 그 응답을 기다리던 <c>Task</c>의 continuation에서
    /// 채워집니다. 둘의 순서가 보장되지 않아 "아직 방을 모르는 찰나"에 목록이 도착할 수
    /// 있고, 그때 버리면 <b>오브젝트가 영영 나타나지 않습니다.</b>
    ///
    /// 방을 벗어난 뒤의 잔여 알림은 <see cref="OnRoomExited"/>가 비우는 것으로 처리합니다.
    /// 한 연결에서 이전 방의 메시지가 다음 방의 입장 응답보다 늦게 오는 일은 TCP 순서상
    /// 일어나지 않습니다.
    /// </remarks>
    private void OnSnapshot(WorldObjectSnapshotNotification notification)
    {
        if (_disposed) return;

        Clear();

        for (int i = 0; i < notification.Objects.Count; i++)
        {
            WorldObjectRecord record = notification.Objects[i];
            if (!IsAcceptable(record)) continue;
            Store(WorldObjectState.FromRecord(record));
        }

        RaiseResynchronized();
    }

    /// <summary>한 건 변경입니다. 방 확인을 하지 않는 이유는 <see cref="OnSnapshot"/>과 같습니다.</summary>
    private void OnChanged(WorldObjectChangedNotification notification)
    {
        if (_disposed) return;

        WorldObjectRecord record = notification.Record;
        if (!IsAcceptable(record)) return;

        _objectsByEntity.TryGetValue(record.EntityIdentifier, out WorldObjectState previous);
        WorldObjectState current = WorldObjectState.FromRecord(record);

        Store(current);
        RaiseChanged(new WorldObjectChange(previous, current));
    }

    /// <summary>
    /// 코덱이 보지 않는 <b>도메인</b> 검증입니다.
    /// </summary>
    /// <remarks>
    /// 코덱은 바이트가 규격에 맞는지만 봅니다. "이 EntityId가 오브젝트 구간인가"는
    /// EntityId 체계를 아는 여기서 봅니다 — 캐릭터 번호로 온 오브젝트를 받아들이면
    /// 캐릭터와 오브젝트가 같은 키로 섞입니다.
    /// </remarks>
    private void OnStateCommit(ObjectStateCommitNotification notification)
    {
        if (_disposed || _hostSession == null || notification == null ||
            !_hostSession.Accepts(notification.Commit.World)) return;

        for (int i = 0; i < notification.Commit.Changes.Count; i++)
        {
            HostObjectChangeRecord change = notification.Commit.Changes[i];
            if (change.Kind != HostObjectChangeKind.ObjectState) continue;

            HostObjectStateRecord state = HostAuthorityObjectCodec.ReadObjectState(change);
            if (state.ObjectEntityIdentifier > ushort.MaxValue ||
                state.HolderEntityIdentifier > ushort.MaxValue) continue;

            ushort objectEntityIdentifier = (ushort)state.ObjectEntityIdentifier;
            _revisionsByEntity[objectEntityIdentifier] = state.ObjectRevision;
            _ownersByEntity.TryGetValue(objectEntityIdentifier, out ushort ownerEntityIdentifier);

            WorldObjectRecord record = new WorldObjectRecord(
                objectEntityIdentifier,
                state.PaintingIdentifier != 0 ? WorldObjectKind.Painting : WorldObjectKind.None,
                ownerEntityIdentifier, (ushort)state.HolderEntityIdentifier,
                state.Mode == HostObjectMode.Placed && state.CanvasIdentifier <= byte.MaxValue
                    ? (byte)state.CanvasIdentifier : WorldObjectProtocol.NoLocationSlot,
                WorldObjectFlags.None);
            if (!IsAcceptable(record)) continue;

            _objectsByEntity.TryGetValue(record.EntityIdentifier, out WorldObjectState previous);
            WorldObjectState current = WorldObjectState.FromRecord(record);
            Store(current);
            RaiseChanged(new WorldObjectChange(previous, current));
        }
    }

    /// <summary>
    /// 2401은 이후 2404의 기대 revision과 그림 소유자를 복원하는 기준입니다.
    /// ObjectState는 2409에서만 생성하고, 여기서는 spawn 메타데이터만 보관합니다.
    /// </summary>
    private void OnObjectSpawn(ObjectSpawnNotification notification)
    {
        if (_disposed || _hostSession == null || notification == null ||
            !_hostSession.Accepts(notification.Spawn.World) ||
            notification.Spawn.EntityIdentifier > ushort.MaxValue ||
            notification.Spawn.OwnerEntityIdentifier > ushort.MaxValue)
        {
            return;
        }

        ushort entityIdentifier = (ushort)notification.Spawn.EntityIdentifier;
        if (!EntityIdRange.IsWorldObject(entityIdentifier)) return;

        _revisionsByEntity[entityIdentifier] = notification.Spawn.SpawnRevision;
        _ownersByEntity[entityIdentifier] =
            (ushort)notification.Spawn.OwnerEntityIdentifier;
    }

    private static bool IsAcceptable(WorldObjectRecord record)
    {
        if (EntityIdRange.IsWorldObject(record.EntityIdentifier)) return true;

        LogPrinter.LogWarning(
            $"[WorldObject] EntityId {record.EntityIdentifier}는 오브젝트 구간이 아니라 무시합니다.");
        return false;
    }

    private void Store(WorldObjectState state)
    {
        if (_objectsByEntity.TryGetValue(state.EntityIdentifier, out WorldObjectState existing))
        {
            _objects[_objects.IndexOf(existing)] = state;
            _objectsByEntity[state.EntityIdentifier] = state;
            return;
        }

        _objectsByEntity.Add(state.EntityIdentifier, state);
        _objects.Add(state);
    }

    private void OnRoomExited(RoomExitedInfo info)
    {
        Clear();
        RaiseResynchronized();
    }

    private void Clear()
    {
        _objectsByEntity.Clear();
        _ownersByEntity.Clear();
        _revisionsByEntity.Clear();
        _objects.Clear();
    }

    // ------------------------------------------------------------------ 발행

    private void RaiseChanged(WorldObjectChange change)
    {
        Action<WorldObjectChange> handlers = Changed;
        if (handlers == null) return;

        // 구독자 하나의 예외가 다른 구독자를 막지 않게 합니다.
        foreach (Action<WorldObjectChange> handler in handlers.GetInvocationList())
        {
            try { handler(change); }
            catch (Exception exception) { LogPrinter.LogException(exception); }
        }
    }

    private void RaiseResynchronized()
    {
        Action handlers = Resynchronized;
        if (handlers == null) return;

        foreach (Action handler in handlers.GetInvocationList())
        {
            try { handler(); }
            catch (Exception exception) { LogPrinter.LogException(exception); }
        }
    }
}
