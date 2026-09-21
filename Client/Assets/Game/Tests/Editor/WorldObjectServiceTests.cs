using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

/// <summary>
/// 공용 오브젝트 기능 서비스 테스트입니다 (<c>GameEventWithNetwork.md</c> §12).
///
/// 검증하는 것은 wire 바이트가 아니라 <b>행동 의미</b>입니다 — 무엇을 받아들이고 무엇을
/// 버리는가, 성공 응답이 상태를 바꾸는가, 방을 나가면 어떻게 되는가.
/// 바이트는 <see cref="WorldObjectProtocolTests"/>가 고정합니다.
/// </summary>
public sealed class WorldObjectServiceTests
{
    private FakeNetworkClient _network;
    private FakeRoomService _room;
    private RoomEntityIdRegistry _entities;
    private WorldObjectService _service;
    private List<WorldObjectChange> _changes;
    private int _resyncCount;

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(1);

    [SetUp]
    public void SetUp()
    {
        _network = new FakeNetworkClient();
        _room = new FakeRoomService();
        _entities = new RoomEntityIdRegistry(_room);

        UserSessionManager session = new UserSessionManager();
        session.SetLoggedIn(20UL, "나나");

        _service = new WorldObjectService(_network, _entities, _room, session);
        _changes = new List<WorldObjectChange>();
        _resyncCount = 0;
        _service.Changed += _changes.Add;
        _service.Resynchronized += () => _resyncCount++;

        _network.Responder = request =>
        {
            WorldObjectCommandRequest command = (WorldObjectCommandRequest)request;
            return new WorldObjectCommandResponse(
                PacketResultCode.Success, command.EntityIdentifier, command.Command);
        };
    }

    [TearDown]
    public void TearDown()
    {
        _service?.Dispose();
        _entities?.Dispose();
    }

    private static WorldObjectRecord Painting(
        ushort entityIdentifier, ushort owner = 0, ushort holder = 0,
        byte slot = WorldObjectProtocol.NoLocationSlot,
        WorldObjectFlags flags = WorldObjectFlags.None) =>
        new WorldObjectRecord(entityIdentifier, WorldObjectKind.Painting,
            owner, holder, slot, flags);

    private static RoomSnapshot Room(params ulong[] playerIdentifiers)
    {
        List<RoomPlayer> players = new List<RoomPlayer>();
        foreach (ulong id in playerIdentifiers)
            players.Add(new RoomPlayer(id, (ushort)id, $"P{id}", false, 0u));
        return new RoomSnapshot(1UL, playerIdentifiers[0], 4,
            RoomState.Waiting, 1, false, "테스트 방", players);
    }

    private void EnterRoom() => _room.SetRoom(Room(10UL, 20UL, 30UL, 40UL));

    // ------------------------------------------------------------------ 수신

    /// <summary>
    /// 방에 들어가기 전에 온 알림도 받아 둔다.
    /// </summary>
    /// <remarks>
    /// 처음엔 "방 밖이면 무시"였는데, <c>RoomJoinResponse</c> 처리가 Task 연속으로 밀려
    /// <c>RoomService.Current</c>가 늦게 채워진다. 그래서 같은 Pump 묶음으로 들어온 첫
    /// snapshot이 통째로 버려졌고, 그 방의 오브젝트는 영영 나타나지 않았다 —
    /// 2인 관통 테스트에서 두 번째 클라이언트만 0개로 나와 발견했다.
    ///
    /// 방을 벗어난 뒤의 정리는 <c>OnRoomExited</c>가 맡는다(아래 테스트).
    /// 입장한 적 없는 상태에서 남은 값은 다음 3203이 통째로 갈아끼우므로
    /// 스스로 회복된다.
    /// </remarks>
    [Test]
    public void 방_입장_전에_온_알림도_받아_둔다()
    {
        _network.Receive(new WorldObjectSnapshotNotification(new[] { Painting(1001) }));

        Assert.AreEqual(1, _service.Objects.Count);
    }

    /// <summary>
    /// 같은 알림이 두 번 와도 상태가 두 번 바뀌지 않는다
    /// (<c>HowToUseGameEvent.md</c> §5 멱등성).
    /// </summary>
    [Test]
    public void 같은_알림이_두_번_와도_결과가_같다()
    {
        EnterRoom();
        WorldObjectRecord record = Painting(1001, owner: 10, holder: 20);

        _network.Receive(new WorldObjectChangedNotification(record));
        _network.Receive(new WorldObjectChangedNotification(record));

        Assert.AreEqual(1, _service.Objects.Count, "오브젝트가 둘로 늘어났다.");
        Assert.IsTrue(_service.TryGet(1001, out WorldObjectState state));
        Assert.AreEqual(20, state.HolderEntityIdentifier);

        // 알림 자체는 두 번 올라간다. 멱등성이 요구하는 것은 "상태가 두 번
        // 바뀌지 않을 것"이고, 두 번째 변경은 Previous와 Current가 같아 소비자가
        // 볼 때 달라진 게 없다. 실제 소비자 둘도 그렇게 동작한다 —
        // PaintingNetworkBridge는 같은 자리에 다시 놓고,
        // NetworkedCarryArbiter는 이미 손에 있으면 다시 붙이지 않는다.
        Assert.AreEqual(2, _changes.Count);
        Assert.AreEqual(_changes[1].Previous.HolderEntityIdentifier,
            _changes[1].Current.HolderEntityIdentifier,
            "두 번째 변경은 아무것도 달라지지 않아야 한다.");
    }

    [Test]
    public void 전체_목록으로_상태를_맞춘다()
    {
        EnterRoom();

        _network.Receive(new WorldObjectSnapshotNotification(new[]
        {
            Painting(1001, owner: 10, slot: 0),
            Painting(1002, owner: 20, slot: 1)
        }));

        Assert.AreEqual(2, _service.Objects.Count);
        Assert.AreEqual(1, _resyncCount);
        Assert.IsTrue(_service.TryGet(1002, out WorldObjectState mine));
        Assert.AreEqual(20, mine.OwnerEntityIdentifier);
    }

    [Test]
    public void 내가_들고_있는_오브젝트를_찾을_수_있다()
    {
        EnterRoom();

        _network.Receive(new WorldObjectChangedNotification(
            Painting(1002, owner: 20, holder: 20)));

        Assert.AreEqual(20, _service.LocalEntityIdentifier);
        Assert.IsNotNull(_service.HeldByLocalPlayer);
        Assert.AreEqual(1002, _service.HeldByLocalPlayer.EntityIdentifier);
    }

    /// <summary>
    /// 도둑질은 주인은 그대로인데 소지자만 바뀌고 도난 표시가 붙는 경우다. 변화를 타입으로
    /// 미리 나눠 두지 않고 이전·현재를 함께 주는 이유가 이런 조합 때문이다.
    /// </summary>
    [Test]
    public void 도난은_주인은_그대로_소지자만_바뀐_것으로_보고된다()
    {
        EnterRoom();
        _network.Receive(new WorldObjectChangedNotification(Painting(1001, owner: 10, slot: 0)));
        _changes.Clear();

        _network.Receive(new WorldObjectChangedNotification(
            Painting(1001, owner: 10, holder: 20, flags: WorldObjectFlags.Stolen)));

        Assert.AreEqual(1, _changes.Count);
        Assert.IsTrue(_changes[0].BecameStolen);
        Assert.IsTrue(_changes[0].HolderChanged);
        Assert.IsFalse(_changes[0].OwnerChanged);
    }

    [Test]
    public void 처음_보는_오브젝트는_새것으로_보고된다()
    {
        EnterRoom();

        _network.Receive(new WorldObjectChangedNotification(Painting(1004, owner: 40)));

        Assert.AreEqual(1, _changes.Count);
        Assert.IsTrue(_changes[0].IsNew);
        Assert.IsNull(_changes[0].Previous);
        Assert.AreEqual(1, _service.Objects.Count);
    }

    /// <summary>
    /// 코덱은 바이트만 본다. "이 번호가 오브젝트 구간인가"는 EntityId 체계를 아는
    /// 서비스가 본다 — 받아들이면 캐릭터와 오브젝트가 같은 키로 섞인다.
    /// </summary>
    [Test]
    public void 캐릭터_구간_EntityId는_받지_않는다()
    {
        EnterRoom();

        _network.Receive(new WorldObjectChangedNotification(
            new WorldObjectRecord(5, WorldObjectKind.Painting, 0, 0,
                WorldObjectProtocol.NoLocationSlot, WorldObjectFlags.None)));

        Assert.AreEqual(0, _changes.Count);
        Assert.IsFalse(_service.TryGet(5, out _));
    }

    // ------------------------------------------------------------------ 명령

    [Test]
    public void 집기_요청이_실제로_나간다()
    {
        EnterRoom();

        WorldObjectCommandResult result =
            _service.PickUpAsync(1003, Timeout).GetAwaiter().GetResult();

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(1, _network.Sent.Count);
        WorldObjectCommandRequest sent = (WorldObjectCommandRequest)_network.Sent[0];
        Assert.AreEqual(WorldObjectCommand.PickUp, sent.Command);
        Assert.AreEqual(1003, sent.EntityIdentifier);
        Assert.AreEqual(WorldObjectProtocol.NoLocationSlot, sent.LocationSlot);
    }

    /// <summary>정책 A — 상태는 확정 알림에서만 바뀐다.</summary>
    [Test]
    public void 성공_응답만으로는_상태를_바꾸지_않는다()
    {
        EnterRoom();
        _network.Receive(new WorldObjectChangedNotification(Painting(1003, owner: 30, slot: 2)));

        _service.PickUpAsync(1003, Timeout).GetAwaiter().GetResult();

        Assert.IsTrue(_service.TryGet(1003, out WorldObjectState state));
        Assert.AreEqual(0, state.HolderEntityIdentifier, "응답만으로 소지자가 바뀌었다.");
    }

    [Test]
    public void 걸기는_자리를_함께_보낸다()
    {
        EnterRoom();

        _service.PlaceAsync(1003, 2, Timeout).GetAwaiter().GetResult();

        WorldObjectCommandRequest sent = (WorldObjectCommandRequest)_network.Sent[0];
        Assert.AreEqual(WorldObjectCommand.Place, sent.Command);
        Assert.AreEqual(2, sent.LocationSlot);
    }

    [Test]
    public void 서버_거절_사유가_그대로_온다()
    {
        EnterRoom();
        _network.Responder = _ => new WorldObjectCommandResponse(
            PacketResultCode.InvalidState, 1003, WorldObjectCommand.PickUp);

        WorldObjectCommandResult result =
            _service.PickUpAsync(1003, Timeout).GetAwaiter().GetResult();

        Assert.IsFalse(result.IsSuccess);
        Assert.AreEqual(PacketResultCode.InvalidState, result.Result);
    }

    [Test]
    public void 방_밖에서는_명령이_거절된다()
    {
        WorldObjectCommandResult result =
            _service.PickUpAsync(1001, Timeout).GetAwaiter().GetResult();

        Assert.AreEqual(PacketResultCode.NotInRoom, result.Result);
        Assert.AreEqual(0, _network.Sent.Count, "요청이 나가면 안 된다.");
    }

    [Test]
    public void 잘못된_대상에는_명령할_수_없다()
    {
        EnterRoom();

        Assert.Throws<ArgumentOutOfRangeException>(
            () => _service.PickUpAsync(5, Timeout).GetAwaiter().GetResult(),
            "캐릭터 구간 번호");
        Assert.Throws<ArgumentOutOfRangeException>(
            () => _service.PlaceAsync(1003, WorldObjectProtocol.NoLocationSlot, Timeout)
                .GetAwaiter().GetResult(),
            "걸 자리가 없다");
    }

    // ------------------------------------------------------------------ 수명

    [Test]
    public void 방을_나가면_비워진다()
    {
        EnterRoom();
        _network.Receive(new WorldObjectChangedNotification(Painting(1001, owner: 10)));
        _resyncCount = 0;

        _room.Exit();

        Assert.AreEqual(0, _service.Objects.Count);
        Assert.AreEqual(1, _resyncCount);
    }

    [Test]
    public void Dispose_후에는_네트워크에_반응하지_않는다()
    {
        EnterRoom();

        _service.Dispose();
        _network.Receive(new WorldObjectChangedNotification(Painting(1001, owner: 10)));

        Assert.AreEqual(0, _changes.Count);
        Assert.AreEqual(0, _service.Objects.Count);
    }
}

/// <summary>
/// 테스트용 TCP 클라이언트입니다. 보낸 것을 모아 두고, 요청에 대한 응답을
/// <see cref="Responder"/>로 지정하며, 서버 push를 흘려 넣을 수 있습니다.
/// </summary>
internal sealed class FakeNetworkClient : INetworkClient
{
    private readonly MessageDispatcher _dispatcher = new MessageDispatcher();

    public NetworkConnectionState State { get; set; } = NetworkConnectionState.Connected;
    public IMessageDispatcher Messages => _dispatcher;
    public List<INetworkMessage> Sent { get; } = new List<INetworkMessage>();

    /// <summary>다음 <see cref="RequestAsync{TRequest,TResponse}"/>가 돌려줄 응답입니다.</summary>
    public Func<INetworkMessage, INetworkMessage> Responder { get; set; }

    public event Action<NetworkConnectionState> StateChanged;
    public event Action<NetworkError> Faulted;

    /// <summary>
    /// <c>IMessagePublisher</c>는 internal이고 명시적으로 구현되어 있어
    /// <see cref="MessageDispatcherTests"/>와 같은 방식으로 리플렉션을 씁니다.
    /// </summary>
    public void Receive(INetworkMessage message)
    {
        MethodInfo publish = typeof(MessageDispatcher).GetMethod(
            "IMessagePublisher.Publish", BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.IsNotNull(publish, "IMessagePublisher.Publish를 찾지 못했다.");

        try { publish.Invoke(_dispatcher, new object[] { message }); }
        catch (TargetInvocationException exception) { throw exception.InnerException ?? exception; }
    }

    public Task ConnectAsync(NetworkEndpoint endpoint, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
    public Task DisconnectAsync(DisconnectReason reason = DisconnectReason.UserRequested) =>
        Task.CompletedTask;

    public ValueTask SendAsync<TMessage>(TMessage message, CancellationToken cancellationToken = default)
        where TMessage : class, INetworkMessage
    {
        Sent.Add(message);
        return default;
    }

    public Task<TResponse> RequestAsync<TRequest, TResponse>(
        TRequest request, TimeSpan timeout, CancellationToken cancellationToken = default)
        where TRequest : class, INetworkMessage where TResponse : class, INetworkMessage
    {
        Sent.Add(request);
        if (Responder == null)
            throw new InvalidOperationException("Responder를 지정하지 않았습니다.");
        return Task.FromResult((TResponse)Responder(request));
    }

    public void Pump(int maxMessagesPerFrame = 200) { }
    public ValueTask DisposeAsync() => default;

    public void RaiseStateChanged(NetworkConnectionState state)
    {
        State = state;
        StateChanged?.Invoke(state);
    }

    public void RaiseFaulted(NetworkError error) => Faulted?.Invoke(error);
}
