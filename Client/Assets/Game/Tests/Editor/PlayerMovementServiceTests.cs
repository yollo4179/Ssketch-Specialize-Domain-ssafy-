using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// 이동 동기화 기능 서비스 테스트입니다 (<c>GameEventWithNetwork.md</c> §12).
///
/// 검증하는 것은 wire 바이트가 아니라 <b>행동 의미</b>입니다 — 언제 보내는가, 무엇을
/// 버리는가, 방 명단이 바뀌면 어떻게 되는가. 바이트는
/// <see cref="PlayerMovementProtocolTests"/>가 고정합니다.
/// </summary>
public sealed class PlayerMovementServiceTests
{
    private float _now;
    private FakeUdpNetworkClient _udp;
    private FakeRoomService _room;
    private RoomEntityIdRegistry _entities;
    private UserSessionManager _session;
    private PlayerMovementService _service;

    [SetUp]
    public void SetUp()
    {
        _now = 100f;
        _udp = new FakeUdpNetworkClient();
        _room = new FakeRoomService();
        _entities = new RoomEntityIdRegistry(_room);
        _session = new UserSessionManager();
        _session.SetLoggedIn(1UL, "나나");
        _service = new PlayerMovementService(_udp, _entities, _room, _session, 30f, () => _now);
    }

    [TearDown]
    public void TearDown()
    {
        _service?.Dispose();
        _entities?.Dispose();
    }

    // ------------------------------------------------------------------ 송신

    [Test]
    public void 방에_들어가기_전에는_보내지_않는다()
    {
        _service.PublishLocalState(State());

        Assert.IsFalse(_service.HasLocalEntity);
        Assert.AreEqual(0, _udp.Sent.Count);
    }

    [Test]
    public void 방에_들어가면_내_EntityId를_안다()
    {
        _room.SetRoom(Room(1UL, 2UL, 3UL));

        Assert.IsTrue(_service.HasLocalEntity);
        Assert.AreEqual(1, _service.LocalEntityIdentifier);
    }

    [Test]
    public void 고정_주기로만_보낸다()
    {
        _room.SetRoom(Room(1UL, 2UL));

        _service.PublishLocalState(State());
        _service.PublishLocalState(State());
        Assert.AreEqual(1, _udp.Sent.Count, "같은 시각에 두 번 보냈다.");

        _now += 0.01f;
        _service.PublishLocalState(State());
        Assert.AreEqual(1, _udp.Sent.Count, "주기 전에 보냈다.");

        _now += 0.03f;
        _service.PublishLocalState(State());
        Assert.AreEqual(2, _udp.Sent.Count, "주기가 지났는데 보내지 않았다.");
    }

    /// <summary>
    /// 씬 로딩처럼 오래 멈췄다 돌아왔을 때 밀린 횟수만큼 몰아 보내면 안 됩니다.
    /// </summary>
    [Test]
    public void 오래_멈췄다_돌아와도_몰아_보내지_않는다()
    {
        _room.SetRoom(Room(1UL, 2UL));
        _service.PublishLocalState(State());

        _now += 10f;
        _service.PublishLocalState(State());
        _service.PublishLocalState(State());
        _service.PublishLocalState(State());

        Assert.AreEqual(2, _udp.Sent.Count);
    }

    [Test]
    public void 연결이_없으면_보내지_않는다()
    {
        _room.SetRoom(Room(1UL, 2UL));
        _udp.State = NetworkConnectionState.Disconnected;

        _service.PublishLocalState(State());

        Assert.AreEqual(0, _udp.Sent.Count);
    }

    [TestCase(-90f, 270f)]
    [TestCase(450f, 90f)]
    [TestCase(0f, 0f)]
    [TestCase(359.5f, 359.5f)]
    public void yaw는_0에서_360_사이로_접힌다(float sent, float expected)
    {
        _room.SetRoom(Room(1UL, 2UL));

        _service.PublishLocalState(State(yaw: sent));

        Assert.AreEqual(expected, LastSent().Yaw, 0.001f);
    }

    [Test]
    public void 계약에_없는_flag는_보내지_않는다()
    {
        _room.SetRoom(Room(1UL, 2UL));

        _service.PublishLocalState(new CharacterState(
            Vector3.zero, 0f, Vector3.zero,
            (CharacterStateFlags)0xFFFF, CharacterActionState.None, 0, 0u));

        Assert.AreEqual(CharacterStateFlags.Known, LastSent().Flags);
    }

    [Test]
    public void clientTick은_보낼_때마다_증가한다()
    {
        _room.SetRoom(Room(1UL, 2UL));

        _service.PublishLocalState(State());
        _now += 1f;
        _service.PublishLocalState(State());

        Assert.AreEqual(1u, ((UpdateCharacterStateRequest)_udp.Sent[0]).ClientTick);
        Assert.AreEqual(2u, ((UpdateCharacterStateRequest)_udp.Sent[1]).ClientTick);
    }

    // ------------------------------------------------------------------ 수신

    [Test]
    public void snapshot이_원격_버퍼에_반영된다()
    {
        _room.SetRoom(Room(1UL, 2UL, 3UL));

        _udp.Receive(Snapshot(10u, Record(2, 222f), Record(3, 333f)));

        Assert.IsTrue(_service.TryGetRemote(2, out CharacterSnapshotBuffer remote));
        Assert.AreEqual(222f, remote.Latest.State.Position.x, 0.001f);
        Assert.AreEqual(1, _service.Diagnostics.SnapshotsApplied);
    }

    /// <summary>
    /// 서버가 요청자를 포함해 보내도 내 캐릭터를 서버 값으로 덮지 않습니다(Q4).
    /// 로컬 예측이 권위이고, 서버 값은 보정·진단용으로만 남깁니다.
    /// </summary>
    [Test]
    public void 내_상태는_원격이_아니라_보정용으로_보관한다()
    {
        _room.SetRoom(Room(1UL, 2UL));

        _udp.Receive(Snapshot(10u, Record(1, 111f), Record(2, 222f)));

        Assert.IsFalse(_service.TryGetRemote(1, out _), "내 Entity가 원격 목록에 들어갔다.");
        Assert.IsTrue(_service.TryGetLocalCorrection(out CharacterSnapshot correction));
        Assert.AreEqual(111f, correction.State.Position.x, 0.001f);
    }

    [Test]
    public void 오래되거나_중복된_snapshot은_버린다()
    {
        _room.SetRoom(Room(1UL, 2UL));
        _udp.Receive(Snapshot(10u, Record(2, 222f)));

        _udp.Receive(Snapshot(9u, Record(2, 999f)));
        _udp.Receive(Snapshot(10u, Record(2, 888f)));

        _service.TryGetRemote(2, out CharacterSnapshotBuffer remote);
        Assert.AreEqual(222f, remote.Latest.State.Position.x, 0.001f);
        Assert.AreEqual(2, _service.Diagnostics.SnapshotsDroppedStale);
    }

    [Test]
    public void 새로운_serverTick은_반영한다()
    {
        _room.SetRoom(Room(1UL, 2UL));
        _udp.Receive(Snapshot(10u, Record(2, 222f)));

        _udp.Receive(Snapshot(11u, Record(2, 777f)));

        _service.TryGetRemote(2, out CharacterSnapshotBuffer remote);
        Assert.AreEqual(777f, remote.Latest.State.Position.x, 0.001f);
    }

    /// <summary>명세 §8: 모르는 EntityId를 UDP만으로 Spawn하지 않는다.</summary>
    [Test]
    public void 모르는_EntityId는_건너뛴다()
    {
        _room.SetRoom(Room(1UL, 2UL));

        _udp.Receive(Snapshot(10u, Record(99, 1f)));

        Assert.IsFalse(_service.TryGetRemote(99, out _));
        Assert.AreEqual(1, _service.Diagnostics.UnknownEntityRecords);
    }

    [Test]
    public void 방_밖에서_도착한_snapshot은_무시한다()
    {
        _udp.Receive(Snapshot(10u, Record(2, 1f)));

        Assert.AreEqual(0, _service.Diagnostics.SnapshotsApplied);
    }

    // ------------------------------------------------------------------ 명단

    [Test]
    public void 원격_목록은_나를_뺀_참가자다()
    {
        _room.SetRoom(Room(1UL, 2UL, 3UL));

        Assert.AreEqual(2, _service.Remotes.Count);
        Assert.IsTrue(_service.TryGetRemote(2, out _));
        Assert.IsTrue(_service.TryGetRemote(3, out _));
    }

    [Test]
    public void 입장과_퇴장이_원격_목록에_반영된다()
    {
        _room.SetRoom(Room(1UL, 2UL, 3UL));

        _room.SetRoom(Room(1UL, 2UL, 4UL));

        Assert.IsFalse(_service.TryGetRemote(3, out _), "나간 사람이 남았다.");
        Assert.IsTrue(_service.TryGetRemote(4, out _), "새로 온 사람이 없다.");
        Assert.AreEqual(2, _service.Remotes.Count);
    }

    [Test]
    public void 방을_나가면_상태가_비워진다()
    {
        _room.SetRoom(Room(1UL, 2UL));
        _udp.Receive(Snapshot(10u, Record(2, 1f)));

        _room.Exit();

        Assert.AreEqual(0, _service.Remotes.Count);
        Assert.IsFalse(_service.HasLocalEntity);
    }

    [Test]
    public void Dispose_후에는_네트워크에_반응하지_않는다()
    {
        _room.SetRoom(Room(1UL, 2UL));
        int applied = _service.Diagnostics.SnapshotsApplied;

        _service.Dispose();
        _udp.Receive(Snapshot(50u, Record(2, 1f)));

        Assert.AreEqual(applied, _service.Diagnostics.SnapshotsApplied);
    }

    // ------------------------------------------------------------------ 도구

    private UpdateCharacterStateRequest LastSent() =>
        (UpdateCharacterStateRequest)_udp.Sent[_udp.Sent.Count - 1];

    private static CharacterState State(float yaw = 0f) =>
        new CharacterState(Vector3.zero, yaw, Vector3.zero,
            CharacterStateFlags.Grounded, CharacterActionState.None, 0, 0u);

    private static CharacterSnapshotRecord Record(ushort entityIdentifier, float x) =>
        new CharacterSnapshotRecord(entityIdentifier, x, 0f, 0f, 0f, 0f, 0f, 0f,
            CharacterStateFlags.Grounded, CharacterActionState.None, 0, 0u);

    private static RoomCharacterSnapshotNotification Snapshot(
        uint serverTick, params CharacterSnapshotRecord[] records) =>
        new RoomCharacterSnapshotNotification(serverTick, records);

    /// <summary>
    /// 테스트용 방 상태입니다. EntityId는 <b>PlayerId를 따라갑니다.</b>
    /// </summary>
    /// <remarks>
    /// 예전에는 자리 순서대로 <c>CharacterBegin</c>부터 매겼는데, 그러면 한 명이 나가고
    /// 다른 사람이 들어왔을 때 새 사람이 <b>나간 사람의 EntityId를 물려받습니다</b>.
    /// 실제 서버는 참가자마다 고유한 Room-local EntityId를 발급하므로(명세 §3.3) 그
    /// 재사용은 wire 계약이 아니라 헬퍼의 사고였고, "나간 사람이 사라지는가"를 보는
    /// 테스트가 자기 자신과 모순되게 만들었습니다.
    ///
    /// PlayerId를 그대로 쓰므로 1~999(캐릭터 구간) 안의 값만 넘겨야 합니다.
    /// </remarks>
    private static RoomSnapshot Room(params ulong[] playerIdentifiers)
    {
        List<RoomPlayer> players = new List<RoomPlayer>();
        foreach (ulong id in playerIdentifiers)
        {
            ushort entityIdentifier = (ushort)id;
            Assert.IsTrue(EntityIdRange.IsCharacter(entityIdentifier),
                $"테스트가 캐릭터 구간 밖의 PlayerId {id}를 썼다.");
            players.Add(new RoomPlayer(id, entityIdentifier, $"P{id}", false, 0u));
        }
        return new RoomSnapshot(1UL, playerIdentifiers[0], 4,
            RoomState.Waiting, 1, false, "테스트 방", players);
    }
}

/// <summary>
/// 테스트용 방 서비스입니다. 명령은 쓰지 않으므로 구현하지 않습니다.
/// </summary>
internal sealed class FakeRoomService : IRoomService
{
    public RoomSnapshot Current { get; private set; }
    public Task<RoomFindResult> FindRoomByCodeAsync(uint roomCode, TimeSpan timeout,
        CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public event Action<RoomSnapshot, RoomChange> Changed;
    public event Action<GameStartInfo> GameStarted;
    public event Action<RoomExitedInfo> Exited;

    public void SetRoom(RoomSnapshot snapshot, RoomChange change = null)
    {
        Current = snapshot;
        Changed?.Invoke(snapshot, change ?? new RoomJoined());
    }

    public void Exit()
    {
        Current = null;
        Exited?.Invoke(new RoomExitedInfo(LeaveReasonCode.SelfLeave));
    }

    public void RaiseGameStarted(GameStartInfo info) => GameStarted?.Invoke(info);

    public void Dispose() { }

    public Task<RoomCommandResult> JoinAsync(ulong roomId, string password, TimeSpan timeout, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task<RoomCommandResult> LeaveAsync(TimeSpan timeout, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task<RoomCommandResult> SetReadyAsync(bool ready, TimeSpan timeout, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task<RoomCommandResult> ChangeSkinAsync(uint skinId, TimeSpan timeout, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task<RoomCommandResult> KickAsync(ulong playerId, TimeSpan timeout, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task<RoomCommandResult> StartAsync(TimeSpan timeout, CancellationToken cancellationToken = default) => throw new NotSupportedException();
}

/// <summary>
/// 테스트용 UDP 클라이언트입니다. 보낸 메시지를 모아 두고, 서버가 보낸 것처럼
/// 메시지를 흘려 넣을 수 있습니다.
/// </summary>
internal sealed class FakeUdpNetworkClient : IUdpNetworkClient
{
    private readonly MessageDispatcher _dispatcher = new MessageDispatcher();
    private readonly Queue<PlayerInputBatchNotification> _playerInputBatches = new();

    public NetworkConnectionState State { get; set; } = NetworkConnectionState.Connected;
    public IMessageDispatcher Messages => _dispatcher;
    public List<INetworkMessage> Sent { get; } = new List<INetworkMessage>();
    /// <summary>SendAsync 호출 경계의 동기 실패를 재현할 예외를 나타내는 상태입니다.</summary>
    public Exception SendException { get; set; }

    public event Action<NetworkConnectionState> StateChanged;
    public event Action<NetworkError> Faulted;

    /// <summary>
    /// <c>IMessagePublisher</c>는 internal이고 명시적으로 구현되어 있어
    /// <see cref="MessageDispatcherTests"/>와 같은 방식으로 리플렉션을 씁니다 —
    /// 테스트를 위해 프로덕션 가시성을 넓히지 않습니다.
    /// </summary>
    public void Receive(INetworkMessage message)
    {
        MethodInfo publish = typeof(MessageDispatcher).GetMethod(
            "IMessagePublisher.Publish", BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.IsNotNull(publish, "IMessagePublisher.Publish를 찾지 못했다.");

        try { publish.Invoke(_dispatcher, new object[] { message }); }
        catch (TargetInvocationException exception) { throw exception.InnerException ?? exception; }
    }

    /// <summary>실제 UDP 수신 스레드처럼 2001을 pre-tick 전용 큐에 넣는 과정입니다.</summary>
    public void EnqueuePlayerInputBatch(PlayerInputBatchNotification batch) =>
        _playerInputBatches.Enqueue(batch);

    public void RaiseStateChanged(NetworkConnectionState state)
    {
        State = state;
        StateChanged?.Invoke(state);
    }

    public void RaiseFaulted(NetworkError error) => Faulted?.Invoke(error);

    public Task ConnectAsync(NetworkEndpoint endpoint, CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task DisconnectAsync(DisconnectReason reason = DisconnectReason.UserRequested) => Task.CompletedTask;

    public ValueTask SendAsync<TMessage>(TMessage message, CancellationToken cancellationToken = default)
        where TMessage : class, INetworkMessage
    {
        if (SendException != null) throw SendException;
        if (State != NetworkConnectionState.Connected)
            throw new NetworkDisconnectedException("UDP transport is not active.");
        Sent.Add(message);
        return default;
    }

    public PlayerInputBatchPumpResult PumpPlayerInputBatches(int maxBatchesPerTick = 64)
    {
        if (maxBatchesPerTick < 1)
            throw new ArgumentOutOfRangeException(nameof(maxBatchesPerTick));

        int processed = 0;
        while (processed < maxBatchesPerTick && _playerInputBatches.Count > 0)
        {
            Receive(_playerInputBatches.Dequeue());
            processed++;
        }

        return new PlayerInputBatchPumpResult(
            processed,
            _playerInputBatches.Count,
            0d,
            0d,
            0d,
            processed >= maxBatchesPerTick && _playerInputBatches.Count > 0);
    }

    public void Pump(int maxMessagesPerFrame = 200) =>
        PumpPlayerInputBatches(maxMessagesPerFrame);
    public ValueTask DisposeAsync() => default;
}
