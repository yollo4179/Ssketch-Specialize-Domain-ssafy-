using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

/// <summary>현재 서버 중계형 Drawing(2100~2105) 계약의 Unity 비의존 회귀 검사입니다.</summary>
internal static class DrawingChecks
{
    private static int _checks;
    private static readonly HostWorldContext World = new HostWorldContext(7, 2, 3);

    public static async Task Run()
    {
        MessageRegistry registry = MessageRegistry.CreateDefault();
        DrawWirePoint[] points =
        {
            DrawWirePoint.FromUv(0.25f, 0.5f),
            DrawWirePoint.FromUv(0.75f, 1f),
        };

        var stroke = new DrawStrokeChunkRequest(
            11, 22, 0, DrawStrokeFlags.Begin | DrawStrokeFlags.End,
            0x11223344, 1234, points);
        RoundTrip(registry, PacketId.DrawStrokeChunkRequest, stroke, 40);
        RoundTrip(registry, PacketId.DrawStrokeChunkNotification,
            new DrawStrokeChunkNotification(
                9, 11, 22, 0, DrawStrokeFlags.Begin | DrawStrokeFlags.End,
                0x11223344, 1234, points), 48);
        RoundTrip(registry, PacketId.DrawClearRequest, new DrawClearRequest(11), 12);
        RoundTrip(registry, PacketId.DrawClearNotification,
            new DrawClearNotification(9, 11), 20);
        RoundTrip(registry, PacketId.DrawUndoRequest, new DrawUndoRequest(11), 12);
        RoundTrip(registry, PacketId.DrawUndoNotification,
            new DrawUndoNotification(9, 11, 22), 28);
        RoundTrip(registry, PacketId.GamePhaseUpdateNotification,
            new GamePhaseUpdateNotification(ServerGamePhase.Night, 3, 123456), 17);

        Check(registry.IsAllowed(PacketId.DrawStrokeChunkRequest, NetworkMessageTransport.Tcp),
            "draw request is TCP");
        Check(!registry.IsAllowed(PacketId.DrawStrokeChunkRequest, NetworkMessageTransport.Udp),
            "draw request is not UDP");
        Throws(() => registry.Serialize(new DrawStrokeChunkRequest(
            11, 22, 0, DrawStrokeFlags.Begin, 1, 1,
            Enumerable.Repeat(points[0], 65).ToArray())), "65 point chunk");

        await CheckServerCompatibleState(points);
        Console.WriteLine($"  ok   Drawing: {_checks} assertions (wire, sender exclusion, phase)");
    }

    private static async Task CheckServerCompatibleState(DrawWirePoint[] points)
    {
        var network = new FakeNetwork();
        var service = new DrawingService(network, localPlayerId: () => 9);
        try
        {
            await service.NegotiateAsync(TimeSpan.FromSeconds(1));
            network.Publish(new AuthorityContextNotification(
                World, 10, 1, 60, 30, 30, 1024, 0, 4));
            service.PrepareScene(0, allowDevelopmentContentHash: true);
            network.Publish(new SimulationStartedNotification(World, 1, 0));

            Check(!service.CanEdit, "2600 alone does not open drawing");
            service.ApplyServerPhase(DrawingSessionPhase.Drawing);
            Check(service.CanEdit, "2800 day opens drawing");

            DrawingError sent = await service.SendStrokeChunkAsync(
                11, 22, 0, DrawStrokeFlags.Begin | DrawStrokeFlags.End,
                0x11223344, 1234, points);
            Check(sent == DrawingError.None && service.GetCanvas(11) == null,
                "drawing service does not invent a sender echo");

            service.RecordLocalStroke(
                11, 22, 0x11223344, 1234,
                points.Select(point => new CanvasPoint(point.U, point.V)).ToArray());
            Check(service.GetCanvas(11)?.Strokes.Count == 1,
                "sender-excluded stroke is recorded locally by the binding");

            network.Publish(new DrawStrokeChunkNotification(
                8, 11, 23, 0, DrawStrokeFlags.Begin | DrawStrokeFlags.End,
                0x11223344, 1234, points));
            Check(service.GetCanvas(11)?.Strokes.Count == 2 &&
                service.GetCanvas(11).Strokes[1].Ended,
                "another player's 2101 notification updates the ledger");

            service.ApplyServerPhase(DrawingSessionPhase.Evaluation);
            Check(!service.CanEdit, "2800 morning closes drawing");
        }
        finally
        {
            service.Dispose();
            await network.DisposeAsync();
        }
    }

    private static void RoundTrip(
        MessageRegistry registry, PacketId id, INetworkMessage message, int expectedFrameSize)
    {
        byte[] payload = registry.Serialize(message);
        byte[] frame = new PacketEncoder().Encode(new PacketEnvelope(id, payload, 0));
        Check(frame.Length == expectedFrameSize, id + " frame size");
        INetworkMessage decoded = registry.Deserialize(id, payload);
        Check(registry.Serialize(decoded).SequenceEqual(payload), id + " roundtrip");
    }

    private static void Check(bool condition, string name)
    {
        _checks++;
        if (!condition) throw new Exception("Drawing check failed: " + name);
    }

    private static void Throws(Action action, string name)
    {
        try { action(); }
        catch (ProtocolViolationException) { _checks++; return; }
        throw new Exception("Expected protocol rejection: " + name);
    }

    private sealed class FakeNetwork : INetworkClient
    {
        private readonly FakeDispatcher _messages = new FakeDispatcher();
        public NetworkConnectionState State => NetworkConnectionState.Connected;
        public IMessageDispatcher Messages => _messages;
        public event Action<NetworkConnectionState> StateChanged { add { } remove { } }
        public event Action<NetworkError> Faulted { add { } remove { } }

        public Task ConnectAsync(
            NetworkEndpoint endpoint, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task DisconnectAsync(
            DisconnectReason reason = DisconnectReason.UserRequested) => Task.CompletedTask;

        public ValueTask SendAsync<T>(T message, CancellationToken cancellationToken = default)
            where T : class, INetworkMessage => ValueTask.CompletedTask;

        public Task<TResponse> RequestAsync<TRequest, TResponse>(
            TRequest request, TimeSpan timeout, CancellationToken cancellationToken = default)
            where TRequest : class, INetworkMessage
            where TResponse : class, INetworkMessage
        {
            object response = new ProtocolCapabilityResponse
            {
                Result = DrawingError.None,
                Version = HostDrawingProtocol.Version,
                Schema = HostDrawingProtocol.Schema,
                Hash = HostDrawingProtocol.SchemaHash,
            };
            return Task.FromResult((TResponse)response);
        }

        public void Pump(int maxMessagesPerFrame = 200) { }
        public void Publish(INetworkMessage message) => _messages.Publish(message);
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class FakeDispatcher : IMessageDispatcher
    {
        private readonly Dictionary<Type, List<Delegate>> _handlers = new Dictionary<Type, List<Delegate>>();

        public IDisposable Subscribe<T>(Action<T> handler) where T : class, INetworkMessage =>
            Subscribe(this, handler);

        public IDisposable Subscribe<T>(object owner, Action<T> handler)
            where T : class, INetworkMessage
        {
            if (!_handlers.TryGetValue(typeof(T), out List<Delegate> handlers))
            {
                handlers = new List<Delegate>();
                _handlers.Add(typeof(T), handlers);
            }
            handlers.Add(handler);
            return new Subscription(() => handlers.Remove(handler));
        }

        public void Publish(INetworkMessage message)
        {
            if (!_handlers.TryGetValue(message.GetType(), out List<Delegate> handlers)) return;
            foreach (Delegate handler in handlers.ToArray()) handler.DynamicInvoke(message);
        }

        private sealed class Subscription : IDisposable
        {
            private readonly Action _dispose;
            public Subscription(Action dispose) { _dispose = dispose; }
            public void Dispose() => _dispose();
        }
    }
}
