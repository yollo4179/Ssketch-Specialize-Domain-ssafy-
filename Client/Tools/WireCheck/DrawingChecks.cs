using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

internal static class DrawingChecks
{
    private static int _checks;
    private static readonly HostWorldContext World = new HostWorldContext(7, 2, 3);
    public static async Task Run()
    {
        var registry = MessageRegistry.CreateDefault();
        var op = Begin();
        var begin = new CanvasCommandRequest { World = World, RequestId = 9, LeaseId = 11, CanvasId = 1, Operation = op };
        var body = registry.Serialize(begin);
        var frame = new PacketEncoder().Encode(new PacketEnvelope(PacketId.CanvasCommandRequest, body, 0x12345678));
        Check(frame.Length == 72 && frame[0] == 72 && frame[2] == 0x34 && frame[3] == 0x08 && frame[4] == 0x78 && frame[7] == 0x12,
            "v3 begin golden header and 48+24 layout");
        Check(BitConverter.ToUInt32(frame, 8) == 7 && BitConverter.ToUInt64(frame, 20) == 9 &&
            BitConverter.ToUInt32(frame, 48) == 1 && BitConverter.ToSingle(frame, 54) == 0.03f,
            "v3 begin golden field offsets");
        var decoder = new PacketDecoder();
        foreach (byte b in frame.Take(frame.Length - 1)) { decoder.Append(new[] { b }); Check(!decoder.TryRead(out _), "fragment waits"); }
        decoder.Append(frame.AsSpan(frame.Length - 1));
        Check(decoder.TryRead(out var packet) && packet.Sequence == 0x12345678, "split v3 frame preserves sequence");
        Check(((CanvasCommandRequest)registry.Deserialize(packet.PacketId, packet.Payload)).Operation.Points[0].U == 0.5f, "begin roundtrip");
        var legacy = new PacketEncoder().Encode(new PacketEnvelope(PacketId.HeartbeatRequest, Array.Empty<byte>(), 0));
        decoder.Append(legacy.Concat(frame).ToArray());
        Check(decoder.TryRead(out var a) && a.PacketId == PacketId.HeartbeatRequest && decoder.TryRead(out var b2) && b2.Sequence == 0x12345678,
            "mixed legacy and v3 TCP framing");
        Check(!registry.IsAllowed(PacketId.CanvasCommandRequest, NetworkMessageTransport.Udp), "canvas TCP only");
        var layoutCases = new (INetworkMessage Message, int Size)[] {
            (new CanvasCommandNotification { Operation = op }, 76),
            (new HostCanvasCommitRequest { Operation = op }, 76),
            (new CanvasCommitNotification { Operation = op }, 76),
            (new CanvasCommandResponse(), 42), (new HostCanvasResultRequest(), 42),
            (new WorldCommandRequest { Payload = new byte[5] }, 41),
            (new WorldCommandNotification { Payload = new byte[5] }, 53),
            (new HostWorldTransactionRequest(), 42),
            (new WorldTransactionNotification(World, 1, 1, 2, 1, Array.Empty<WorldChangeRecord>()), 42),
            (new WorldCommandResponse(), 38), (new HostCommandResultRequest(), 38),
            (new ProtocolCapabilityRequest(), 20), (new ProtocolCapabilityResponse(), 22),
            (Authority(2), 47), (new SimulationReadyRequest(World, 0), 28),
            (new SimulationStartedNotification(World, 1, 0), 28),
            (new SimulationEndedNotification(World, SimulationEndReason.NormalEnd), 22),
            (new HostGameLifecycleRequest(World, new AuthorityGameLifecycleRecord(1, AuthorityGamePhase.Loading, 1, 0)), 29),
            (new GameLifecycleNotification(World, new AuthorityGameLifecycleRecord(2, AuthorityGamePhase.Playing, 2, 7)), 29),
            (new GameLifecycleReadyRequest(World, 2, 3, true), 25),
            (new GameLifecycleReadyNotification(World, 2, 2, 3, true), 27) };
        foreach (var item in layoutCases)
        {
            var id = registry.GetId(item.Message.GetType()); var encoded = registry.Serialize(item.Message);
            Check(new PacketEncoder().Encode(new PacketEnvelope(id, encoded, 1)).Length == item.Size, item.Message.GetType().Name + " manifest size");
            Check(registry.Serialize(registry.Deserialize(id, encoded)).SequenceEqual(encoded), item.Message.GetType().Name + " roundtrip");
        }
        Throws(() => DrawingWire.EncodeOperation(new CanvasOperationData { Kind = CanvasOperation.Begin, StrokeId = 1, Width = float.NaN, Points = op.Points }), "NaN width");
        Throws(() => DrawingWire.EncodeOperation(new CanvasOperationData { Kind = CanvasOperation.Points, StrokeId = 1, PointIndex = 1, Points = new CanvasPoint[65] }), "65 point batch");
        Throws(() => registry.Deserialize(PacketId.CanvasCommandRequest, body.Concat(new byte[] { 0 }).ToArray()), "trailing payload");
        Throws(() => registry.Deserialize(PacketId.CanvasCommandRequest, body.Take(body.Length - 1).ToArray()), "truncated payload");
        Throws(() => DrawingWire.EncodeOperation(new CanvasOperationData { Kind = CanvasOperation.Points, StrokeId = 1, PointIndex = 1, Points = new[] { new CanvasPoint(float.PositiveInfinity, 0) } }), "invalid UV");
        var ids = Enum.GetValues(typeof(PacketId)).Cast<PacketId>().Select(v => (ushort)v).ToArray();
        Check(ids.Distinct().Count() == ids.Length && (ushort)PacketId.CharacterInteractionRequest == 2700 &&
            (ushort)PacketId.HostObjectSpawnRequest == 2400 && (ushort)PacketId.HostStateEffectApplyRequest == 2703 &&
            (ushort)PacketId.WorldTransactionNotification == 2710 && (ushort)PacketId.GameLifecycleNotification == 2603 &&
            (ushort)PacketId.ProtocolCapabilityRequest == 2500 &&
            (ushort)PacketId.SimulationEndedNotification == 2601, "unique IDs and authority control mapping");

        using (var relay = new Relay())
        {
            await relay.Start();
            var edit = await relay.ClientDrawing.BeginEditingAsync(1, CanvasEditMode.Original, TimeSpan.FromSeconds(1));
            Check(edit == DrawingError.None && relay.ClientDrawing.GetLease(1) != null, "client → relay → host edit lease transaction");
            Check(await relay.ClientDrawing.ApplyAsync(1, Begin(), TimeSpan.FromSeconds(1)) == DrawingError.None, "begin commit completes request");
            Check(relay.HostDrawing.GetCanvas(1).Revision == 1 && relay.ClientDrawing.GetCanvas(1).Revision == 1, "both peers apply one revision");
            var duplicate = relay.LastRouted;
            relay.Host.Publish(duplicate);
            Check(relay.ClientDrawing.GetCanvas(1).Strokes.Count == 1 && relay.HostDrawing.GetCanvas(1).Revision == 1, "duplicate request/echo is idempotent");
            Check(await relay.ClientDrawing.ApplyAsync(1, new CanvasOperationData { Kind = CanvasOperation.Points, StrokeId = 1,
                PointIndex = 1, Points = new[] { new CanvasPoint(0.6f, 0.7f) } }, TimeSpan.FromSeconds(1)) == DrawingError.None, "point batch commit");
            Check(await relay.ClientDrawing.ApplyAsync(1, new CanvasOperationData { Kind = CanvasOperation.End, StrokeId = 1,
                FinalPointCount = 2 }, TimeSpan.FromSeconds(1)) == DrawingError.None, "end validates final count");
            Check(await relay.ClientDrawing.ApplyAsync(1, new CanvasOperationData { Kind = CanvasOperation.Undo, StrokeId = 1 }, TimeSpan.FromSeconds(1)) == DrawingError.None,
                "own undo");
            Check(relay.HostDrawing.GetCanvas(1).Strokes[0].Undone && relay.ClientDrawing.GetCanvas(1).Strokes[0].Undone, "undo replicated");
            var old = relay.ClientDrawing.GetCanvas(1).Revision;
            relay.Client.Publish(new CanvasCommitNotification { World = new HostWorldContext(7, 1, 3), CanvasId = 1, Revision = 99, Operation = Begin() });
            Check(relay.ClientDrawing.GetCanvas(1).Revision == old, "wrong epoch ignored");
            relay.Client.Publish(new CanvasCommitNotification { World = World, CanvasId = 1, Revision = old + 2, Operation = Begin() });
            Check(relay.ClientDrawing.GetCanvas(1).NeedsResync, "revision gap blocks editing");
            relay.ClientDrawing.Dispose();
            relay.Client.Publish(Authority(2));
            Check(!relay.ClientDrawing.IsReady, "dispose unsubscribes");
        }
        var ledger = new DrawingCanvasSnapshot(1);
        Check(DrawingService.ApplyOperation(ledger, 2, CanvasEditMode.Sabotage, Begin()) == DrawingError.None, "sabotage brush allowed");
        Check(DrawingService.ApplyOperation(ledger, 2, CanvasEditMode.Sabotage, new CanvasOperationData { Kind = CanvasOperation.End, StrokeId = 1, FinalPointCount = 1 }) == DrawingError.None, "sabotage end");
        Check(DrawingService.ApplyOperation(ledger, 2, CanvasEditMode.Sabotage, new CanvasOperationData { Kind = CanvasOperation.Undo, StrokeId = 1 }) == DrawingError.NotOwner, "sabotage undo denied");
        Check(DrawingService.ApplyOperation(ledger, 9, CanvasEditMode.Original, new CanvasOperationData { Kind = CanvasOperation.Undo, StrokeId = 1 }) == DrawingError.NotOwner, "other author undo denied");
        using (var relay = new Relay())
        {
            await relay.Start(); await relay.ClientDrawing.BeginEditingAsync(1, CanvasEditMode.Original, TimeSpan.FromSeconds(1));
            relay.DropCanvas = true;
            var request = relay.ClientDrawing.ApplyAsync(1, Begin(), TimeSpan.FromMilliseconds(40));
            relay.Client.Publish(new CanvasCommandResponse { World = World, EditorId = 2, CanvasId = 1, RequestId = relay.LastRequest.RequestId, Result = DrawingError.None });
            Check(!request.IsCompleted && relay.ClientDrawing.GetCanvas(1).Revision == 0, "success response does not replace commit");
            Check(await request == DrawingError.Timeout && relay.ClientDrawing.GetCanvas(1).NeedsResync, "timeout leaves confirmed ledger unchanged");
        }
        using (var relay = new Relay())
        {
            await relay.Start(); relay.ClientDrawing.PrepareScene(123);
            Check(!relay.ClientDrawing.IsReady, "content mismatch blocks scene ready/editing");
        }
        using (var relay = new Relay())
        {
            await relay.Start(); await relay.ClientDrawing.BeginEditingAsync(1, CanvasEditMode.Original, TimeSpan.FromSeconds(1));
            var lease = relay.ClientDrawing.GetLease(1);
            Check(await relay.ClientDrawing.EndEditingAsync(lease.Id, TimeSpan.FromSeconds(1)) == DrawingError.None && relay.ClientDrawing.GetLease(1) == null,
                "lease release waits for transaction");
            relay.Client.Publish(new SimulationEndedNotification(World, SimulationEndReason.HostLeft));
            Check(!relay.ClientDrawing.CanEdit && relay.ClientDrawing.GetCanvas(1) == null, "host termination clears world");
        }
        Console.WriteLine($"  ok   Drawing: {_checks} assertions (wire, fake relay, host authority, lifecycle)");
    }
    private static CanvasOperationData Begin() => new CanvasOperationData { Kind = CanvasOperation.Begin, StrokeId = 1, Width = 0.03f, Palette = 1, SpraySeed = 42, Points = new[] { new CanvasPoint(0.5f, 0.25f) } };
    private static AuthorityContextNotification Authority(uint selfEntityId) =>
        new AuthorityContextNotification(World, 10, selfEntityId, 60, 30, 30, 1024, 0, 4);
    private static void Check(bool condition, string name) { _checks++; if (!condition) throw new Exception("Drawing check failed: " + name); }
    private static void Throws(Action action, string name)
    { try { action(); } catch (ProtocolViolationException) { _checks++; return; } throw new Exception("Expected protocol rejection: " + name); }

    private sealed class Relay : IDisposable
    {
        public readonly FakeNetwork Host = new FakeNetwork(), Client = new FakeNetwork();
        public readonly DrawingService HostDrawing, ClientDrawing;
        private readonly HostCanvasAuthority _authority;
        public CanvasCommandNotification LastRouted;
        public CanvasCommandRequest LastRequest;
        public bool DropCanvas;
        public Relay()
        {
            HostDrawing = new DrawingService(Host); ClientDrawing = new DrawingService(Client);
            _authority = new HostCanvasAuthority(Host, HostDrawing, () => 10) { CanBeginEdit = (a, p, m) => a == 2 && p == 1, ResolveCanvas = p => p };
            Client.Sent = message => {
                if (message is WorldCommandRequest w) Host.Publish(new WorldCommandNotification { World = w.World, RequestId = w.RequestId, ActorId = 2, Kind = w.Kind, Payload = w.Payload });
                if (message is CanvasCommandRequest c) { LastRequest = c; if (DropCanvas) return;
                    LastRouted = new CanvasCommandNotification { World = c.World, RequestId = c.RequestId, LeaseId = c.LeaseId, CanvasId = c.CanvasId,
                        Revision = c.Revision, EditorId = 2, Operation = c.Operation }; Host.Publish(LastRouted); }
            };
            Host.Sent = message => {
                if (message is HostWorldTransactionRequest w) Broadcast(new WorldTransactionNotification(
                    w.World, w.EventSequence, w.HostTick, w.ActorId, w.RequestId,
                    w.Changes.Select(c => new WorldChangeRecord(
                        (WorldChangeKind)c.Kind, c.Audience, c.Payload)).ToArray()));
                if (message is HostCanvasCommitRequest c) Broadcast(new CanvasCommitNotification { World = c.World, RequestId = c.RequestId,
                    LeaseId = c.LeaseId, CanvasId = c.CanvasId, Revision = c.Revision, EditorId = c.EditorId, Operation = c.Operation });
                if (message is HostCanvasResultRequest r) Client.Publish(new CanvasCommandResponse { World = r.World, RequestId = r.RequestId,
                    CanvasId = r.CanvasId, Revision = r.Revision, EditorId = r.EditorId, Result = r.Result });
                if (message is HostCommandResultRequest r2) Client.Publish(new WorldCommandResponse { World = r2.World, ActorId = r2.ActorId, RequestId = r2.RequestId, Result = r2.Result });
            };
        }
        public async Task Start()
        {
            await HostDrawing.NegotiateAsync(TimeSpan.FromSeconds(1)); await ClientDrawing.NegotiateAsync(TimeSpan.FromSeconds(1));
            Host.Publish(Authority(1));
            Client.Publish(Authority(2));
            HostDrawing.RegisterCanvas(1); ClientDrawing.RegisterCanvas(1);
            Broadcast(new SimulationStartedNotification(World, 1, 0));
        }
        private void Broadcast(INetworkMessage message) { Host.Publish(message); Client.Publish(message); }
        public void Dispose() { _authority.Dispose(); HostDrawing.Dispose(); ClientDrawing.Dispose(); }
    }
    private sealed class FakeNetwork : INetworkClient, IMessageDispatcher
    {
        private readonly Dictionary<Type, List<Action<INetworkMessage>>> _handlers = new Dictionary<Type, List<Action<INetworkMessage>>>();
        public Action<INetworkMessage> Sent;
        public NetworkConnectionState State => NetworkConnectionState.Connected;
        public IMessageDispatcher Messages => this;
        public event Action<NetworkConnectionState> StateChanged { add { } remove { } }
        public event Action<NetworkError> Faulted { add { } remove { } }
        public Task ConnectAsync(NetworkEndpoint endpoint, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task DisconnectAsync(DisconnectReason reason = DisconnectReason.UserRequested) => Task.CompletedTask;
        public ValueTask DisposeAsync() => default;
        public void Pump(int maxMessagesPerFrame = 200) { }
        public ValueTask SendAsync<T>(T message, CancellationToken cancellationToken = default) where T : class, INetworkMessage
        { cancellationToken.ThrowIfCancellationRequested(); Sent?.Invoke(message); return default; }
        public Task<R> RequestAsync<T, R>(T request, TimeSpan timeout, CancellationToken cancellationToken = default) where T : class, INetworkMessage where R : class, INetworkMessage
            => Task.FromResult((R)(INetworkMessage)new ProtocolCapabilityResponse { Result = DrawingError.None, Version = HostDrawingProtocol.Version, Schema = HostDrawingProtocol.Schema, Hash = HostDrawingProtocol.SchemaHash });
        public IDisposable Subscribe<T>(Action<T> handler) where T : class, INetworkMessage => Subscribe(null, handler);
        public IDisposable Subscribe<T>(object owner, Action<T> handler) where T : class, INetworkMessage
        {
            if (!_handlers.TryGetValue(typeof(T), out var list)) _handlers.Add(typeof(T), list = new List<Action<INetworkMessage>>());
            Action<INetworkMessage> action = m => handler((T)m); list.Add(action); return new Subscription(() => list.Remove(action));
        }
        public void Publish(INetworkMessage message)
        { if (_handlers.TryGetValue(message.GetType(), out var list)) foreach (var handler in list.ToArray()) handler(message); }
        private sealed class Subscription : IDisposable { private readonly Action _dispose; public Subscription(Action dispose) { _dispose = dispose; } public void Dispose() => _dispose(); }
    }
}
