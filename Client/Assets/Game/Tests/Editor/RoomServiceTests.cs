using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

public sealed class RoomServiceTests
{
    private FakeNetworkClient _network;
    private UserSessionManager _session;
    private RoomService _service;

    [SetUp]
    public void SetUp()
    {
        _network = new FakeNetworkClient();
        _session = new UserSessionManager();
        _session.SetLoggedIn(10UL, "Host");
        _service = new RoomService(_network, _session);
        JoinRoom();
    }

    [TearDown]
    public void TearDown() => _service.Dispose();

    [Test]
    public void GameStartNotification_UpdatesStateBeforeGameStarted()
    {
        var order = new List<string>();
        RoomStateChanged stateChange = null;
        _service.Changed += (_, change) =>
        {
            if (change is RoomStateChanged changed)
            {
                stateChange = changed;
                order.Add("state");
            }
        };
        _service.GameStarted += _ => order.Add("started");

        _network.Publish(new GameStartNotification(100u, 200u, 3));

        Assert.AreEqual(RoomState.Loading, _service.Current.State);
        Assert.IsNotNull(stateChange);
        Assert.AreEqual(RoomState.Waiting, stateChange.PreviousState);
        Assert.AreEqual(RoomState.Loading, stateChange.State);
        CollectionAssert.AreEqual(new[] { "state", "started" }, order);
    }

    [Test]
    public async Task CompletedMatch_ReturnsSameRoomToWaiting_AndAcceptsNextStart()
    {
        _network.Publish(new GameReadyNotification(20UL, true));
        _network.Publish(new GameStartNotification(100u, 200u, 3));
        int waitingChanges = 0;
        _service.Changed += (_, change) =>
        {
            if (change is RoomStateChanged state && state.State == RoomState.Waiting)
                waitingChanges++;
        };
        var ended = new GameLoopEndNotification(10, 8, GameLoopEndReason.Completed, 3, 31000);
        _network.Publish(ended);
        _network.Publish(ended);

        Assert.AreEqual(RoomState.Waiting, _service.Current.State);
        Assert.AreEqual(99UL, _service.Current.RoomId);
        Assert.AreEqual(2, _service.Current.PlayerCount);
        Assert.AreEqual(1, waitingChanges);
        Assert.IsFalse(_service.Current.AreAllGuestsReady);

        _network.Publish(new GameReadyNotification(20UL, true));
        _network.Publish(ended);
        Assert.IsTrue(_service.Current.AreAllGuestsReady, "A duplicate end must not undo new readiness.");

        _network.Response = new GameStartResponse(PacketResultCode.Success);
        Assert.IsTrue((await _service.StartAsync(TimeSpan.FromSeconds(1))).IsSuccess);
        _network.Publish(new GameStartNotification(400u, 500u, 3));
        Assert.AreEqual(RoomState.Loading, _service.Current.State);
    }

    [Test]
    public void RepeatedExitNotifications_RaiseExitedOnlyOnce()
    {
        int exited = 0;
        _service.Exited += _ => exited++;

        _network.Publish(new RoomDeletedNotification(99UL, LeaveReasonCode.RoomClosed));
        _network.Publish(new RoomDeletedNotification(99UL, LeaveReasonCode.RoomClosed));

        Assert.IsNull(_service.Current);
        Assert.AreEqual(1, exited);
    }

    [Test]
    public void KickNotification_DoesNotRaiseHostChangedWhenHostIsUnchanged()
    {
        int playerLeft = 0;
        int hostChanged = 0;
        _service.Changed += (_, change) =>
        {
            if (change is PlayerLeft) playerLeft++;
            if (change is HostChanged) hostChanged++;
        };

        _network.Publish(new PlayerKickNotification(
            20UL, 10UL, LeaveReasonCode.Kicked));

        Assert.AreEqual(1, playerLeft);
        Assert.AreEqual(0, hostChanged);
        Assert.AreEqual(1, _service.Current.PlayerCount);
        Assert.AreEqual(10UL, _service.Current.HostPlayerId);
    }

    [Test]
    public void SnapshotDerivedValues_ReflectPlayersAndGuestReadiness()
    {
        Assert.AreEqual(3, _service.Current.MaxDay);
        Assert.AreEqual(123456u, _service.Current.RoomCode);
        Assert.AreEqual(2, _service.Current.PlayerCount);
        Assert.IsTrue(_service.Current.IsFull);
        Assert.IsFalse(_service.Current.AreAllGuestsReady);

        _network.Publish(new GameReadyNotification(20UL, true));

        Assert.IsTrue(_service.Current.AreAllGuestsReady);
    }

    [Test]
    public void ReadyNotification_UpdatesPlayerAndRaisesChanged()
    {
        ReadyChanged observed = null;
        RoomSnapshot rendered = null;
        _service.Changed += (room, change) =>
        {
            if (change is ReadyChanged readyChanged)
            {
                observed = readyChanged;
                rendered = room;
            }
        };

        _network.Publish(new GameReadyNotification(20UL, true));

        Assert.IsNotNull(observed);
        Assert.AreEqual(20UL, observed.PlayerId);
        Assert.IsTrue(observed.IsReady);
        Assert.IsNotNull(rendered);
        Assert.IsTrue(rendered.AreAllGuestsReady);
    }

    [Test]
    public void ReadyNotificationBeforeJoin_IsAppliedWhenPlayerJoins()
    {
        _network.Publish(new GameReadyNotification(30UL, true));
        _network.Publish(new RoomJoinNotification(
            30UL, 3, false, 3u, "Late Guest"));

        RoomPlayer joined = null;
        for (int i = 0; i < _service.Current.Players.Count; i++)
        {
            if (_service.Current.Players[i].Id == 30UL)
            {
                joined = _service.Current.Players[i];
                break;
            }
        }

        Assert.IsNotNull(joined);
        Assert.IsTrue(joined.IsReady);
    }

    private void JoinRoom()
    {
        _network.Response = new RoomJoinResponse(
            PacketResultCode.Success,
            99UL,
            10UL,
            2,
            2,
            RoomState.Waiting,
            3,
            false,
            "Test Room",
            new[]
            {
                new PlayerSummary(10UL, 1, false, 1u, "Host"),
                new PlayerSummary(20UL, 2, false, 2u, "Guest")
            });

        RoomCommandResult result = _service.JoinAsync(
            99UL, string.Empty, 123456u, TimeSpan.FromSeconds(1)).GetAwaiter().GetResult();
        Assert.IsTrue(result.IsSuccess);
    }

    private sealed class FakeNetworkClient : INetworkClient
    {
        private readonly FakeMessageDispatcher _messages = new FakeMessageDispatcher();
        public object Response { get; set; }
        public NetworkConnectionState State => NetworkConnectionState.Connected;
        public IMessageDispatcher Messages => _messages;
        public event Action<NetworkConnectionState> StateChanged;
        public event Action<NetworkError> Faulted;

        public Task ConnectAsync(NetworkEndpoint endpoint,
            CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task DisconnectAsync(DisconnectReason reason = DisconnectReason.UserRequested) =>
            Task.CompletedTask;
        public ValueTask SendAsync<TMessage>(TMessage message,
            CancellationToken cancellationToken = default)
            where TMessage : class, INetworkMessage => default;
        public Task<TResponse> RequestAsync<TRequest, TResponse>(TRequest request,
            TimeSpan timeout, CancellationToken cancellationToken = default)
            where TRequest : class, INetworkMessage
            where TResponse : class, INetworkMessage =>
            Task.FromResult((TResponse)Response);
        public void Pump(int maxMessagesPerFrame = 200) { }
        public ValueTask DisposeAsync() => default;
        public void Publish<TMessage>(TMessage message)
            where TMessage : class, INetworkMessage => _messages.Publish(message);
    }

    private sealed class FakeMessageDispatcher : IMessageDispatcher
    {
        private readonly Dictionary<Type, List<Delegate>> _handlers = new();

        public IDisposable Subscribe<TMessage>(Action<TMessage> handler)
            where TMessage : class, INetworkMessage => Subscribe(null, handler);

        public IDisposable Subscribe<TMessage>(object owner, Action<TMessage> handler)
            where TMessage : class, INetworkMessage
        {
            Type type = typeof(TMessage);
            if (!_handlers.TryGetValue(type, out List<Delegate> handlers))
            {
                handlers = new List<Delegate>();
                _handlers.Add(type, handlers);
            }
            handlers.Add(handler);
            return new TestSubscription(() => handlers.Remove(handler));
        }

        public void Publish<TMessage>(TMessage message)
            where TMessage : class, INetworkMessage
        {
            if (!_handlers.TryGetValue(typeof(TMessage), out List<Delegate> handlers)) return;
            Delegate[] snapshot = handlers.ToArray();
            for (int i = 0; i < snapshot.Length; i++)
                ((Action<TMessage>)snapshot[i])(message);
        }
    }

    private sealed class TestSubscription : IDisposable
    {
        private Action _dispose;
        public TestSubscription(Action dispose) => _dispose = dispose;
        public void Dispose() => Interlocked.Exchange(ref _dispose, null)?.Invoke();
    }
}
