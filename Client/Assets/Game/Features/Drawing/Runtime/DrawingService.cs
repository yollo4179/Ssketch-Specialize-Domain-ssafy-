using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

public sealed class DrawingStrokeSnapshot
{
    internal DrawingStrokeSnapshot(uint id, uint author, CanvasEditMode mode, CanvasOperationData begin)
    { Id = id; Author = author; Mode = mode; Brush = begin.Brush; Palette = begin.Palette;
      Width = begin.Width; SpraySeed = begin.SpraySeed; Samples.AddRange(begin.Points); }
    public uint Id { get; }
    public uint Author { get; }
    public CanvasEditMode Mode { get; }
    public byte Brush { get; }
    public byte Palette { get; }
    public float Width { get; }
    public uint SpraySeed { get; }
    public bool Ended { get; internal set; }
    public bool Undone { get; internal set; }
    internal readonly List<CanvasPoint> Samples = new List<CanvasPoint>();
    public IReadOnlyList<CanvasPoint> Points => Samples.AsReadOnly();
}

public sealed class DrawingCanvasSnapshot
{
    internal DrawingCanvasSnapshot(uint id) { Id = id; }
    public uint Id { get; }
    public uint Revision { get; internal set; }
    public bool NeedsResync { get; internal set; }
    internal readonly List<DrawingStrokeSnapshot> Ledger = new List<DrawingStrokeSnapshot>();
    public IReadOnlyList<DrawingStrokeSnapshot> Strokes => Ledger.AsReadOnly();
}

public sealed class DrawingLease
{
    public ulong Id { get; internal set; }
    public uint EditorId { get; internal set; }
    public uint CanvasId { get; internal set; }
    public uint ExpiresAtTick { get; internal set; }
    public CanvasEditMode Mode { get; internal set; }
    public bool Active { get; internal set; }
}

/// <summary>Main-thread feature boundary. Request IDs correlate results; only commits mutate vectors.</summary>
public sealed class DrawingService : IDisposable
{
    private readonly INetworkClient _network;
    private readonly List<IDisposable> _subscriptions = new List<IDisposable>();
    private readonly Dictionary<uint, DrawingCanvasSnapshot> _canvases = new Dictionary<uint, DrawingCanvasSnapshot>();
    private readonly Dictionary<ulong, DrawingLease> _leases = new Dictionary<ulong, DrawingLease>();
    private readonly Dictionary<ulong, Pending> _pending = new Dictionary<ulong, Pending>();
    private ulong _nextRequest;
    private bool _disposed, _negotiated;
    private Task<DrawingError> _negotiationTask;
    private uint _eventSequence;
    private ulong _expectedContentHash, _contentHash;
    private bool _scenePrepared, _readySent, _allowDevelopmentContentHash;
    private readonly Action<Exception> _log;
    private readonly Func<ulong> _roomId;
    public DrawingService(INetworkClient network, Action<Exception> log = null, Func<ulong> roomId = null)
    {
        _network = network ?? throw new ArgumentNullException(nameof(network)); _log = log;
        _roomId = roomId;
        _subscriptions.Add(network.Messages.Subscribe<CanvasCommitNotification>(OnCommit));
        _subscriptions.Add(network.Messages.Subscribe<CanvasCommandResponse>(OnResult));
        _subscriptions.Add(network.Messages.Subscribe<WorldTransactionNotification>(OnTransaction));
        _subscriptions.Add(network.Messages.Subscribe<WorldCommandResponse>(OnWorldResult));
        _subscriptions.Add(network.Messages.Subscribe<AuthorityContextNotification>(OnAuthority));
        _subscriptions.Add(network.Messages.Subscribe<SimulationEndedNotification>(m => { if (m.World.Equals(World)) Reset(); }));
        _subscriptions.Add(network.Messages.Subscribe<SimulationStartedNotification>(m => {
            if (!m.World.Equals(World)) return; HostTick = m.StartHostTick; SimulationRunning = true;
            Phase = DrawingSessionPhase.Drawing; Raise(StateChanged); }));
        network.StateChanged += OnConnection;
        if (network.State == NetworkConnectionState.Connected)
            _ = NegotiateAsync(TimeSpan.FromSeconds(5));
    }
    public HostWorldContext World { get; private set; }
    public uint SelfEntityId { get; private set; }
    public uint HostPlayerId { get; private set; }
    public uint HostTick { get; private set; }
    public uint EventSequence => _eventSequence;
    public ushort SimulationHz { get; private set; }
    public bool SimulationRunning { get; private set; }
    public DrawingSessionPhase Phase { get; private set; }
    public bool CanEdit => IsReady && SimulationRunning && (Phase == DrawingSessionPhase.Drawing || Phase == DrawingSessionPhase.Chaos);
    public bool IsReady => !_disposed && _negotiated && SelfEntityId != 0 &&
        (!_scenePrepared || _contentHash == _expectedContentHash ||
            (_allowDevelopmentContentHash && _contentHash == 0)) &&
        _network.State == NetworkConnectionState.Connected;
    public event Action<uint> CanvasChanged;
    public event Action StateChanged;
    public event Action<uint> ResyncRequired;
    public DrawingCanvasSnapshot GetCanvas(uint id) => _canvases.TryGetValue(id, out var value) ? value : null;
    public DrawingLease GetLease(uint canvas) => _leases.Values.FirstOrDefault(l => l.Active && l.CanvasId == canvas && l.EditorId == SelfEntityId);
    internal DrawingLease FindLease(ulong id) => _leases.TryGetValue(id, out var lease) ? lease : null;
    public void AdvanceHostClock(uint tick) { if (tick > HostTick) HostTick = tick; }

    public Task<DrawingError> NegotiateAsync(TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        if (_disposed) return Task.FromResult(DrawingError.Disconnected);
        if (_negotiated) return Task.FromResult(DrawingError.None);

        // 9101은 GameStart보다 먼저 끝나야 서버가 이 참가자를 v3 지원자로 인정할 수
        // 있습니다. 연결 이벤트와 InGame 진입이 동시에 협상을 요청해도 같은 TCP
        // request를 공유해, 동일 응답 타입의 상관관계가 둘로 갈라지지 않게 합니다.
        if (_negotiationTask == null)
            _negotiationTask = NegotiateCoreAsync(timeout, cancellationToken);
        return _negotiationTask;
    }

    private async Task<DrawingError> NegotiateCoreAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        try
        {
            var response = await _network.RequestAsync<ProtocolCapabilityRequest, ProtocolCapabilityResponse>(
                new ProtocolCapabilityRequest(), timeout, cancellationToken);
            if (_disposed || _network.State != NetworkConnectionState.Connected)
                return DrawingError.Disconnected;
            _negotiated = response.Result == DrawingError.None && response.Version == HostDrawingProtocol.Version &&
                response.Schema == HostDrawingProtocol.Schema && response.Hash == HostDrawingProtocol.SchemaHash;
            TrySendReady(); Raise(StateChanged); return _negotiated ? DrawingError.None : DrawingError.VersionMismatch;
        }
        catch (OperationCanceledException) { return DrawingError.Cancelled; }
        catch (Exception ex) { _log?.Invoke(ex); return DrawingError.NotAvailable; }
        finally { _negotiationTask = null; }
    }
    private void OnAuthority(AuthorityContextNotification m)
    {
        if (_roomId != null && _roomId() != m.World.RoomIdentifier) return;
        if (World.RoomIdentifier == m.World.RoomIdentifier && (m.World.WorldEpoch < World.WorldEpoch ||
            (m.World.WorldEpoch == World.WorldEpoch && m.World.AuthorityEpoch < World.AuthorityEpoch))) return;
        if (_disposed || m.World.RoomIdentifier == 0 || m.World.WorldEpoch == 0 || m.World.AuthorityEpoch == 0 ||
            m.SelfEntityIdentifier == 0 || m.HostPlayerIdentifier == 0 || m.SimulationHz == 0 ||
            m.MaximumPlayers < 1 || m.MaximumPlayers > 4) return;
        if (m.World.Equals(World) && SelfEntityId == m.SelfEntityIdentifier) return;
        ClearWorld(); World = m.World; SelfEntityId = m.SelfEntityIdentifier; HostPlayerId = m.HostPlayerIdentifier;
        SimulationHz = m.SimulationHz;
        _contentHash = m.ContentHash;
        TrySendReady();
        Raise(StateChanged);
    }
    public void PrepareScene(ulong contentHash, bool allowDevelopmentContentHash = false)
    {
        // contentHash 0은 manifest가 아직 고정되지 않은 개발 서버에서만 쓰는 sentinel입니다.
        // 호출자가 명시적으로 허용하지 않으면 0도 일반 mismatch와 똑같이 차단합니다.
        _scenePrepared = true;
        _expectedContentHash = contentHash;
        _allowDevelopmentContentHash = allowDevelopmentContentHash;
        TrySendReady();
        Raise(StateChanged);
    }
    private void TrySendReady()
    {
        if (!IsReady || !_scenePrepared || _readySent) return;
        _readySent = true; _ = SendReadyAsync();
    }
    private async Task SendReadyAsync()
    {
        // 서버가 9103에서 광고한 값을 그대로 반향합니다. 개발 sentinel(0)인데 로컬 계산값을
        // 보내면 서버의 ready barrier가 영원히 열리지 않습니다. 이 경로는 위의 명시적
        // allowDevelopmentContentHash가 켜진 경우에만 도달할 수 있습니다.
        try { await _network.SendAsync(new SimulationReadyRequest(World, _contentHash)); }
        catch (Exception ex) { _log?.Invoke(ex); Reset(); }
    }
    // Used by scene composition for known static canvas IDs; UDP never creates canvases.
    public void RegisterCanvas(uint id)
    {
        if (_disposed || id == 0) throw new ArgumentOutOfRangeException(nameof(id));
        if (!_canvases.ContainsKey(id)) _canvases.Add(id, new DrawingCanvasSnapshot(id));
    }
    public Task<DrawingError> BeginEditingAsync(uint paintingId, CanvasEditMode mode, TimeSpan timeout, CancellationToken token = default)
    {
        if (!CanEdit) return Task.FromResult(DrawingError.NotAvailable);
        var w = new PacketWriter(); w.WriteUInt32(paintingId); w.WriteUInt8((byte)mode);
        return SendWorldAsync(10, w.ToArray(), timeout, token);
    }
    public Task<DrawingError> EndEditingAsync(ulong leaseId, TimeSpan timeout, CancellationToken token = default)
    {
        var w = new PacketWriter(); w.WriteUInt64(leaseId);
        return SendWorldAsync(11, w.ToArray(), timeout, token);
    }
    private async Task<DrawingError> SendWorldAsync(ushort kind, byte[] payload, TimeSpan timeout, CancellationToken token)
    {
        if (!IsReady) return DrawingError.NotAvailable;
        ulong id = NextRequest(); var pending = new Pending(); _pending.Add(id, pending);
        try
        {
            await _network.SendAsync(new WorldCommandRequest { World = World, RequestId = id, InputTick = HostTick, Kind = kind, Payload = payload }, token);
            return await WaitAsync(pending, timeout, token);
        }
        catch (OperationCanceledException) { return DrawingError.Cancelled; }
        catch (Exception ex) { _log?.Invoke(ex); return DrawingError.Disconnected; }
        finally { _pending.Remove(id); }
    }
    public Task<DrawingError> BeginStrokeAsync(uint canvasId, uint strokeId, byte brush, byte palette, float width,
        uint spraySeed, CanvasPoint firstPoint, TimeSpan timeout, CancellationToken token = default) =>
        ApplyAsync(canvasId, new CanvasOperationData { Kind = CanvasOperation.Begin, StrokeId = strokeId, Brush = brush,
            Palette = palette, Width = width, SpraySeed = spraySeed, Points = new[] { firstPoint } }, timeout, token);
    public Task<DrawingError> AppendStrokePointsAsync(uint canvasId, uint strokeId, uint firstIndex, IReadOnlyList<CanvasPoint> points,
        TimeSpan timeout, CancellationToken token = default) =>
        ApplyAsync(canvasId, new CanvasOperationData { Kind = CanvasOperation.Points, StrokeId = strokeId,
            PointIndex = firstIndex, Points = points.ToArray() }, timeout, token);
    public Task<DrawingError> EndStrokeAsync(uint canvasId, uint strokeId, uint pointCount, TimeSpan timeout, CancellationToken token = default) =>
        ApplyAsync(canvasId, new CanvasOperationData { Kind = CanvasOperation.End, StrokeId = strokeId, FinalPointCount = pointCount }, timeout, token);
    public Task<DrawingError> UndoStrokeAsync(uint canvasId, uint strokeId, TimeSpan timeout, CancellationToken token = default) =>
        ApplyAsync(canvasId, new CanvasOperationData { Kind = CanvasOperation.Undo, StrokeId = strokeId }, timeout, token);
    internal async Task<DrawingError> ApplyAsync(uint canvasId, CanvasOperationData operation, TimeSpan timeout, CancellationToken token = default)
    {
        if (!CanEdit) return DrawingError.NotAvailable;
        var canvas = GetCanvas(canvasId); var lease = GetLease(canvasId);
        if (canvas == null || canvas.NeedsResync) return DrawingError.ResyncRequired;
        if (lease == null || (lease.ExpiresAtTick != 0 && HostTick >= lease.ExpiresAtTick)) return DrawingError.Expired;
        if (_pending.Values.Any(p => p.Canvas == canvasId)) return DrawingError.Pending;
        if (lease.Mode == CanvasEditMode.Sabotage && (operation.Kind == CanvasOperation.Undo || operation.Brush == 3)) return DrawingError.DeniedByState;
        DrawingWire.EncodeOperation(operation);
        ulong id = NextRequest(); var pending = new Pending { Canvas = canvasId }; _pending.Add(id, pending);
        DrawingError result;
        try
        {
            await _network.SendAsync(new CanvasCommandRequest { World = World, RequestId = id, LeaseId = lease.Id,
                CanvasId = canvasId, Revision = canvas.Revision, Operation = operation.Copy() }, token);
            result = await WaitAsync(pending, timeout, token);
        }
        catch (OperationCanceledException) { result = DrawingError.Cancelled; }
        catch (Exception ex) { _log?.Invoke(ex); result = DrawingError.Disconnected; }
        finally { _pending.Remove(id); }
        // An uncertain send cannot safely advance a predicted revision or invent a rollback.
        if (result != DrawingError.None) MarkResync(canvasId);
        return result;
    }
    private static async Task<DrawingError> WaitAsync(Pending pending, TimeSpan timeout, CancellationToken token)
    {
        if (timeout <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(timeout));
        using (var deadline = CancellationTokenSource.CreateLinkedTokenSource(token))
        {
            var delay = Task.Delay(timeout, deadline.Token);
            var completed = await Task.WhenAny(pending.Completion.Task, delay);
            if (completed == pending.Completion.Task) { deadline.Cancel(); return await pending.Completion.Task; }
            return token.IsCancellationRequested ? DrawingError.Cancelled : DrawingError.Timeout;
        }
    }
    private void OnResult(CanvasCommandResponse m)
    {
        if (!m.World.Equals(World) || m.EditorId != SelfEntityId || !_pending.TryGetValue(m.RequestId, out var p) || p.Canvas != m.CanvasId) return;
        if (m.Result != DrawingError.None) p.Completion.TrySetResult(m.Result);
        // Success receipt alone never completes a draw; the matching commit must arrive.
    }
    private void OnWorldResult(WorldCommandResponse m)
    {
        if (!m.World.Equals(World) || m.ActorId != SelfEntityId || !_pending.TryGetValue(m.RequestId, out var p) || p.Canvas != 0) return;
        if (m.Result != DrawingError.None) p.Completion.TrySetResult(m.Result);
        // Only the transaction with this requestId can complete a successful world command.
    }
    private void OnCommit(CanvasCommitNotification m)
    {
        if (_disposed || !m.World.Equals(World)) return;
        var canvas = GetCanvas(m.CanvasId);
        if (canvas == null) { MarkResync(m.CanvasId); return; }
        if (m.Revision <= canvas.Revision) return;
        if (canvas.NeedsResync || m.Revision != canvas.Revision + 1 ||
            !_leases.TryGetValue(m.LeaseId, out var lease) || lease.CanvasId != m.CanvasId || lease.EditorId != m.EditorId)
        { MarkResync(m.CanvasId); return; }
        DrawingError error = ApplyOperation(canvas, m.EditorId, lease.Mode, m.Operation);
        if (error != DrawingError.None) { MarkResync(m.CanvasId); return; }
        canvas.Revision = m.Revision;
        if (m.EditorId == SelfEntityId && _pending.TryGetValue(m.RequestId, out var p) && p.Canvas == m.CanvasId)
            p.Completion.TrySetResult(DrawingError.None);
        Raise(CanvasChanged, m.CanvasId);
    }
    internal static DrawingError ApplyOperation(DrawingCanvasSnapshot canvas, uint author, CanvasEditMode mode, CanvasOperationData op)
    {
        var stroke = canvas.Ledger.FirstOrDefault(s => s.Id == op.StrokeId);
        switch (op.Kind)
        {
            case CanvasOperation.Begin:
                if (stroke != null || canvas.Ledger.Count >= 4096 || canvas.Ledger.Any(s => !s.Ended && !s.Undone) ||
                    (mode == CanvasEditMode.Sabotage && op.Brush == 3)) return DrawingError.DeniedByState;
                canvas.Ledger.Add(new DrawingStrokeSnapshot(op.StrokeId, author, mode, op)); return DrawingError.None;
            case CanvasOperation.Points:
                if (stroke == null || stroke.Author != author || stroke.Ended || stroke.Undone || op.PointIndex != stroke.Samples.Count ||
                    stroke.Samples.Count + op.Points.Length > 65536) return DrawingError.RevisionMismatch;
                stroke.Samples.AddRange(op.Points); return DrawingError.None;
            case CanvasOperation.End:
                if (stroke == null || stroke.Author != author || stroke.Ended || stroke.Undone || op.FinalPointCount != stroke.Samples.Count) return DrawingError.RevisionMismatch;
                stroke.Ended = true; return DrawingError.None;
            case CanvasOperation.Undo:
                if (stroke == null || stroke.Author != author || !stroke.Ended || stroke.Undone || stroke.Mode == CanvasEditMode.Sabotage || mode == CanvasEditMode.Sabotage)
                    return DrawingError.NotOwner;
                stroke.Undone = true; return DrawingError.None;
            default: return DrawingError.Unsupported;
        }
    }
    private void OnTransaction(WorldTransactionNotification m)
    {
        if (_disposed || !m.World.Equals(World) || m.EventSequence <= _eventSequence) return;
        if (m.EventSequence != _eventSequence + 1) { foreach (uint id in _canvases.Keys.ToArray()) MarkResync(id); return; }
        var staged = new List<DrawingLease>();
        var phase = Phase;
        // Validate every relevant change before applying any. Other world features own other kinds.
        foreach (var change in m.Changes)
        {
            if ((ushort)change.Kind == 10)
            {
                var phaseReader = new PacketReader(change.Payload);
                phase = (DrawingSessionPhase)phaseReader.ReadUInt8(); phaseReader.ReadUInt8();
                phaseReader.ReadUInt32(); phaseReader.ReadUInt32(); phaseReader.EnsureFullyConsumed("PhaseChange");
                if ((byte)phase > 5) throw new ProtocolViolationException("Unknown phase.");
            }
            if ((ushort)change.Kind != 9) continue;
            var r = new PacketReader(change.Payload);
            var lease = new DrawingLease { Id = r.ReadUInt64(), EditorId = r.ReadUInt32(), CanvasId = r.ReadUInt32() };
            uint revision = r.ReadUInt32(); lease.ExpiresAtTick = r.ReadUInt32();
            lease.Mode = (CanvasEditMode)r.ReadUInt8(); lease.Active = r.ReadBoolean(); r.EnsureFullyConsumed("EditLease");
            if (lease.Id == 0 || lease.CanvasId == 0 || lease.EditorId == 0 || (byte)lease.Mode > 2 ||
                (GetCanvas(lease.CanvasId) != null && GetCanvas(lease.CanvasId).Revision != revision))
            { MarkResync(lease.CanvasId); return; }
            staged.Add(lease);
        }
        foreach (var lease in staged)
        {
            RegisterCanvas(lease.CanvasId); _leases[lease.Id] = lease;
        }
        _eventSequence = m.EventSequence; HostTick = m.HostTick;
        Phase = phase;
        if (m.ActorEntityIdentifier == SelfEntityId
            && _pending.TryGetValue(m.RequestIdentifier, out var pending) && pending.Canvas == 0)
            pending.Completion.TrySetResult(DrawingError.None);
        Raise(StateChanged);
    }
    private void MarkResync(uint canvas)
    {
        if (_canvases.TryGetValue(canvas, out var value)) value.NeedsResync = true;
        Raise(ResyncRequired, canvas);
    }
    private ulong NextRequest() { if (++_nextRequest == 0) ++_nextRequest; return _nextRequest; }
    private void OnConnection(NetworkConnectionState state)
    {
        if (state == NetworkConnectionState.Connected)
        {
            // 호스트 권위 협상은 방/씬 기능이 아니라 연결 capability입니다. 대기실에서
            // GameStart를 누르기 전에 서버가 모든 참가자의 v3 지원 여부를 알게 합니다.
            _ = NegotiateAsync(TimeSpan.FromSeconds(5));
            return;
        }
        Reset();
    }
    public void Reset()
    {
        ClearWorld();
        _negotiated = false;
        _scenePrepared = false;
        _allowDevelopmentContentHash = false;
        Raise(StateChanged);
    }
    private void ClearWorld()
    {
        foreach (var p in _pending.Values) p.Completion.TrySetResult(DrawingError.Disconnected);
        _pending.Clear(); _canvases.Clear(); _leases.Clear(); _eventSequence = 0;
        World = default; SelfEntityId = HostPlayerId = HostTick = 0;
        SimulationRunning = false;
        Phase = DrawingSessionPhase.Waiting; _readySent = false;
    }
    private void Raise(Action callback)
    { if (callback != null) foreach (Action handler in callback.GetInvocationList()) try { handler(); } catch (Exception e) { _log?.Invoke(e); } }
    private void Raise(Action<uint> callback, uint id)
    { if (callback != null) foreach (Action<uint> handler in callback.GetInvocationList()) try { handler(id); } catch (Exception e) { _log?.Invoke(e); } }
    public void Dispose()
    {
        if (_disposed) return; _disposed = true; Reset(); _network.StateChanged -= OnConnection;
        foreach (var subscription in _subscriptions) subscription.Dispose();
        _subscriptions.Clear();
    }
    private sealed class Pending
    {
        public uint Canvas;
        public readonly TaskCompletionSource<DrawingError> Completion = new TaskCompletionSource<DrawingError>(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
