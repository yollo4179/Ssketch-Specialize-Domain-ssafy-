using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

public sealed class GameLoopClientServiceTests
{
    private FakeNetworkClient _network;
    private RoomService _room;
    private UserSessionManager _session;
    private GameLoopClientService _service;
    private double _now;

    [SetUp]
    public void SetUp()
    {
        _network = new FakeNetworkClient();
        _room = new RoomService(_network, new UserSessionManager());
        _session = new UserSessionManager();
        _session.SetLoggedIn(42UL, "Tester");
        _service = new GameLoopClientService(
            _network, _room, _session, () => _now, _ => { });
    }

    [TearDown]
    public void TearDown()
    {
        _service.Dispose();
        _room.Dispose();
    }

    [Test]
    public void FinalRanking_IsRetainedAfterLoopEndAndClearedOnReset()
    {
        _network.Publish(new GameLoopStartNotification(
            10, 7, 3, 1, ServerGameLoopPhase.Daytime, 1000, 31000));
        var entries = new[] { new ServerFinalScoreEntry(42UL, 8.25f, 1) };
        _network.Publish(new MatchRankingNotification(9, MatchRankingStatus.Final, entries, Array.Empty<ulong>()));
        Assert.IsNull(_service.FinalScores);
        _network.Publish(new GameLoopEndNotification(10, 8, GameLoopEndReason.Completed, 3, 31000));
        _network.Publish(new MatchRankingNotification(10, MatchRankingStatus.Final, entries, Array.Empty<ulong>()));
        Assert.AreEqual(8.25f, _service.FinalScores.Scores[0].TotalScore);
        _service.Reset();
        Assert.IsNull(_service.FinalScores);
    }

    [Test]
    public void SameRevisionBundle_AppliesEveryDistinctEvent()
    {
        var kinds = new List<GameLoopChangeKind>();
        _service.Changed += change => kinds.Add(change.Kind);

        _network.Publish(new GameLoopStartNotification(
            10, 7, 3, 1, ServerGameLoopPhase.Daytime, 1000, 31000));
        _network.Publish(new GameRoundStartNotification(10, 7, 1, 3, 1000));
        _network.Publish(new GamePhaseStartNotification(
            10, 7, 1, ServerGameLoopPhase.Daytime, 1000, 31000));
        _network.Publish(new GamePhaseEndNotification(
            10, 8, 1, ServerGameLoopPhase.Daytime,
            GameLoopPhaseEndReason.TimerExpired, 31000));
        _network.Publish(new GamePhaseTransitionNotification(
            10, 8, 1, ServerGameLoopPhase.Daytime, ServerGameLoopPhase.Night,
            GameLoopTransitionStep.WaitingClients, 99));
        _network.Publish(new GamePhaseTransitionReadyNotification(10, 8, 99, 11, 1));
        _network.Publish(new GamePhaseTransitionReadyNotification(10, 8, 99, 12, 2));

        CollectionAssert.AreEqual(new[]
        {
            GameLoopChangeKind.LoopStarted,
            GameLoopChangeKind.RoundStarted,
            GameLoopChangeKind.PhaseStarted,
            GameLoopChangeKind.PhaseEnded,
            GameLoopChangeKind.TransitionChanged,
            GameLoopChangeKind.TransitionReadyChanged,
            GameLoopChangeKind.TransitionReadyChanged,
        }, kinds);
        Assert.AreEqual(GameLoopClientStatus.Transition, _service.Current.Status);
        Assert.AreEqual(2, _service.Current.ReadyPlayerCount);
    }

    [Test]
    public void DuplicateTransition_IsAppliedOnce_AndOlderRevisionIsIgnored()
    {
        StartDaytime();
        int transitions = 0;
        _service.Changed += change =>
        {
            if (change.Kind == GameLoopChangeKind.TransitionChanged) transitions++;
        };
        var transition = new GamePhaseTransitionNotification(
            10, 8, 1, ServerGameLoopPhase.Daytime, ServerGameLoopPhase.Night,
            GameLoopTransitionStep.WaitingClients, 99);

        _network.Publish(transition);
        _network.Publish(transition);
        _network.Publish(new GamePhaseStartNotification(
            10, 6, 1, ServerGameLoopPhase.Night, 31000, 211000));

        Assert.AreEqual(1, transitions);
        Assert.AreEqual(GameLoopClientStatus.Transition, _service.Current.Status);
        Assert.AreEqual(ServerGameLoopPhase.Daytime, _service.Current.Phase);
    }

    [Test]
    public void DisplayCountdown_UsesLocalMonotonicDuration_AndDoesNotAdvancePhase()
    {
        _now = 5;
        StartDaytime();
        Assert.AreEqual(30f, _service.Current.DisplaySecondsRemaining, 0.001f);

        _now = 40;

        Assert.AreEqual(0f, _service.Current.DisplaySecondsRemaining);
        Assert.AreEqual(GameLoopClientStatus.Running, _service.Current.Status);
        Assert.AreEqual(ServerGameLoopPhase.Daytime, _service.Current.Phase);
    }

    [Test]
    public async Task Ready_IsSentAfterTransition_AndAckStopsRetry()
    {
        StartDaytime();
        _network.Publish(new GamePhaseTransitionNotification(
            10, 8, 1, ServerGameLoopPhase.Daytime, ServerGameLoopPhase.Night,
            GameLoopTransitionStep.WaitingClients, 99));

        Task ready = _service.MarkTransitionReadyAsync(99).AsTask();
        Assert.AreEqual(1, _network.Sent.Count);
        var request = (GamePhaseTransitionReadyRequest)_network.Sent[0];
        Assert.AreEqual(10u, request.GameLoopId);
        Assert.AreEqual(99u, request.TransitionId);
        Assert.IsTrue(request.IsReady);

        _network.Publish(new GamePhaseTransitionReadyNotification(10, 8, 99, 42, 1));
        await ready;
        Assert.AreEqual(1, _network.Sent.Count);
    }

    [Test]
    public void FinalTie_AllowsEvaluationResultToDeathmatchTransition()
    {
        _network.Publish(new GameLoopStartNotification(
            10, 20, 3, 3, ServerGameLoopPhase.EvaluationResult, 1000, 6000));
        _network.Publish(new GamePhaseStartNotification(
            10, 20, 3, ServerGameLoopPhase.EvaluationResult, 1000, 6000));
        _network.Publish(new GamePhaseEndNotification(
            10, 21, 3, ServerGameLoopPhase.EvaluationResult,
            GameLoopPhaseEndReason.TimerExpired, 6000));
        _network.Publish(new GamePhaseTransitionNotification(
            10, 21, 3, ServerGameLoopPhase.EvaluationResult,
            ServerGameLoopPhase.Deathmatch,
            GameLoopTransitionStep.WaitingClients, 99));

        Assert.AreEqual(GameLoopClientStatus.Transition, _service.Current.Status);
        Assert.AreEqual(ServerGameLoopPhase.EvaluationResult, _service.Current.Phase);
        Assert.AreEqual(ServerGameLoopPhase.Deathmatch, _service.Current.NextPhase);
        Assert.AreEqual(99u, _service.Current.TransitionId);
    }

    [Test]
    public async Task RematchStart_ClearsFinishedSnapshotBeforeSceneSubscriberRuns()
    {
        _network.Response = new RoomJoinResponse(PacketResultCode.Success,
            99UL, 42UL, 1, 4, RoomState.Waiting, 3, false, "Rematch",
            new[] { new PlayerSummary(42UL, 1, false, 0u, "Tester") });
        await _room.JoinAsync(99UL, string.Empty, TimeSpan.FromSeconds(1));
        StartDaytime();
        _network.Publish(new GameLoopEndNotification(10, 8, GameLoopEndReason.Completed, 3, 31000));
        _network.Publish(new MatchRankingNotification(10, MatchRankingStatus.Final,
            new[] { new ServerFinalScoreEntry(42UL, 9f, 1) }, Array.Empty<ulong>()));
        Assert.AreEqual(GameLoopClientStatus.Finished, _service.Current.Status);

        bool sceneRequested = false;
        _room.GameStarted += _ =>
        {
            sceneRequested = true;
            Assert.AreEqual(GameLoopClientStatus.Idle, _service.Current.Status);
            Assert.IsNull(_service.FinalScores);
        };
        _network.Publish(new GameStartNotification(400u, 500u, 3));
        Assert.IsTrue(sceneRequested);
        Assert.AreEqual(GameLoopClientStatus.Idle, _service.Current.Status);
        _network.Publish(new GameLoopStartNotification(
            11, 1, 3, 1, ServerGameLoopPhase.Daytime, 40000, 50000));
        Assert.AreEqual(11u, _service.Current.GameLoopId);
        Assert.AreEqual(GameLoopClientStatus.Running, _service.Current.Status);
    }

    [Test]
    public void NewLoop_ReplacesPreviousGeneration()
    {
        StartDaytime();
        _network.Publish(new GameLoopStartNotification(
            20, 1, 5, 1, ServerGameLoopPhase.Daytime, 50, 10050));

        Assert.AreEqual(20u, _service.Current.GameLoopId);
        Assert.AreEqual(5, _service.Current.TotalRounds);
        Assert.IsFalse(_service.Current.HasStartedPhase,
            "새 세대의 2904가 오기 전에는 이전 PhaseStart를 재생하면 안 됩니다.");
    }

    [Test]
    public void OneRoundLoopStart_IsAccepted()
    {
        _network.Publish(new GameLoopStartNotification(
            10, 7, 1, 1, ServerGameLoopPhase.Daytime, 1000, 31000));

        Assert.AreEqual(10u, _service.Current.GameLoopId);
        Assert.AreEqual(1, _service.Current.CurrentRound);
        Assert.AreEqual(1, _service.Current.TotalRounds);
        Assert.AreEqual(GameLoopClientStatus.Running, _service.Current.Status);
    }

    [Test]
    public void NightItems_RetainEveryPlayerAndSuppressDuplicateOrConflictingGrants()
    {
        using var items = new NightItemGrantService(_network, _service, _session);
        int granted = 0;
        items.Granted += _ => granted++;
        StartDaytime();
        _network.Publish(new NightItemGrantedNotification(10, 1, 42, 1));
        Assert.IsNull(items.LocalGrant);
        _network.Publish(new GamePhaseStartNotification(10, 8, 1, ServerGameLoopPhase.Night, 31000, 211000));
        _network.Publish(new NightItemGrantedNotification(9, 1, 42, 1));
        _network.Publish(new NightItemGrantedNotification(10, 2, 42, 1));
        _network.Publish(new NightItemGrantedNotification(10, 1, 42, 12));
        _network.Publish(new NightItemGrantedNotification(10, 1, 42, 3));
        _network.Publish(new NightItemGrantedNotification(10, 1, 42, 3));
        _network.Publish(new NightItemGrantedNotification(10, 1, 42, 4));
        _network.Publish(new NightItemGrantedNotification(10, 1, 43, 11));
        Assert.AreEqual(2, granted);
        Assert.AreEqual(3u, items.LocalGrant.ItemDefinitionId);
        Assert.IsTrue(items.TryGetGrant(43, out var remote));
        Assert.AreEqual(11u, remote.ItemDefinitionId);
        _network.Publish(new GamePhaseStartNotification(10, 9, 1, ServerGameLoopPhase.Dawn, 211000, 241000));
        Assert.AreEqual(2, items.Grants.Count);
        _network.Publish(new GameRoundStartNotification(10, 10, 2, 3, 241000));
        Assert.IsEmpty(items.Grants);
        _network.Publish(new GamePhaseStartNotification(10, 11, 2, ServerGameLoopPhase.Night, 271000, 451000));
        _network.Publish(new NightItemGrantedNotification(10, 1, 42, 1));
        Assert.IsEmpty(items.Grants);
        _network.Publish(new NightItemGrantedNotification(10, 2, 42, 5));
        Assert.AreEqual(5u, items.LocalGrant.ItemDefinitionId);
        _service.Reset();
        Assert.IsEmpty(items.Grants);
    }

    [Test]
    public void NightItems_ClearOnLoopEndAndDisposeUnsubscribes()
    {
        var items = new NightItemGrantService(_network, _service, _session);
        StartDaytime();
        _network.Publish(new GamePhaseStartNotification(10, 8, 1, ServerGameLoopPhase.Night, 31000, 211000));
        _network.Publish(new NightItemGrantedNotification(10, 1, 42, 3));
        int cleared = 0;
        items.Cleared += () => cleared++;
        _network.Publish(new GameLoopEndNotification(10, 9, GameLoopEndReason.Completed, 1, 211000));
        Assert.IsEmpty(items.Grants);
        Assert.AreEqual(1, cleared);
        items.Dispose();
        items.Dispose();
        _network.Publish(new GameLoopStartNotification(20, 1, 3, 1, ServerGameLoopPhase.Night, 1, 2));
        _network.Publish(new GamePhaseStartNotification(20, 1, 1, ServerGameLoopPhase.Night, 1, 2));
        _network.Publish(new NightItemGrantedNotification(20, 1, 42, 3));
        Assert.IsEmpty(items.Grants);
    }

    [Test]
    public void NightItems_ClearOnNewLoopAndConnectionLoss()
    {
        using var items = new NightItemGrantService(_network, _service, _session);
        StartDaytime();
        _network.Publish(new GamePhaseStartNotification(10, 8, 1, ServerGameLoopPhase.Night, 31000, 211000));
        _network.Publish(new NightItemGrantedNotification(10, 1, 42, 3));
        _network.Publish(new GameLoopStartNotification(20, 1, 3, 1, ServerGameLoopPhase.Night, 1, 2));
        Assert.IsEmpty(items.Grants);
        _network.Publish(new GamePhaseStartNotification(20, 1, 1, ServerGameLoopPhase.Night, 1, 2));
        _network.Publish(new NightItemGrantedNotification(10, 1, 42, 3));
        Assert.IsEmpty(items.Grants);
        _network.Publish(new NightItemGrantedNotification(20, 1, 42, 5));
        _network.ChangeState(NetworkConnectionState.Disconnected);
        Assert.IsEmpty(items.Grants);
        _network.Publish(new GameLoopStartNotification(30, 1, 3, 1, ServerGameLoopPhase.Night, 1, 2));
        _network.Publish(new GamePhaseStartNotification(30, 1, 1, ServerGameLoopPhase.Night, 1, 2));
        _network.Publish(new NightItemGrantedNotification(30, 1, 42, 5));
        _network.ChangeState(NetworkConnectionState.Faulted);
        Assert.IsEmpty(items.Grants);
    }

    private void StartDaytime()
    {
        _network.Publish(new GameLoopStartNotification(
            10, 7, 3, 1, ServerGameLoopPhase.Daytime, 1000, 31000));
        _network.Publish(new GamePhaseStartNotification(
            10, 7, 1, ServerGameLoopPhase.Daytime, 1000, 31000));
    }

    private sealed class FakeNetworkClient : INetworkClient
    {
        private readonly FakeMessageDispatcher _messages = new FakeMessageDispatcher();
        public readonly List<INetworkMessage> Sent = new List<INetworkMessage>();
        public object Response;
        public NetworkConnectionState State => NetworkConnectionState.Connected;
        public IMessageDispatcher Messages => _messages;
        public event Action<NetworkConnectionState> StateChanged;
        public void ChangeState(NetworkConnectionState state) => StateChanged?.Invoke(state);
        public event Action<NetworkError> Faulted;
        public Task ConnectAsync(NetworkEndpoint endpoint, CancellationToken token = default) =>
            Task.CompletedTask;
        public Task DisconnectAsync(DisconnectReason reason = DisconnectReason.UserRequested) =>
            Task.CompletedTask;
        public ValueTask SendAsync<TMessage>(TMessage message, CancellationToken token = default)
            where TMessage : class, INetworkMessage
        {
            Sent.Add(message);
            return default;
        }
        public Task<TResponse> RequestAsync<TRequest, TResponse>(
            TRequest request, TimeSpan timeout, CancellationToken token = default)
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
        private readonly Dictionary<Type, List<Delegate>> _handlers =
            new Dictionary<Type, List<Delegate>>();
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
            return new Subscription(() => handlers.Remove(handler));
        }
        public void Publish<TMessage>(TMessage message)
            where TMessage : class, INetworkMessage
        {
            if (!_handlers.TryGetValue(typeof(TMessage), out List<Delegate> handlers)) return;
            foreach (Delegate handler in handlers.ToArray())
                ((Action<TMessage>)handler)(message);
        }
    }

    private sealed class Subscription : IDisposable
    {
        private Action _dispose;
        public Subscription(Action dispose) => _dispose = dispose;
        public void Dispose() => Interlocked.Exchange(ref _dispose, null)?.Invoke();
    }
}
