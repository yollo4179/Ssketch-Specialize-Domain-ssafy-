using System;
using System.Collections.Generic;
using System.Threading.Tasks;

/// <summary>
/// Host-side canvas validator and drawing lease transactions. Scene rules authorize lease acquisition.
/// When the full HostWorldRunner is introduced, its common transaction sequencer must own lease commits too.
/// </summary>
public sealed class HostCanvasAuthority : IDisposable
{
    private readonly INetworkClient _network;
    private readonly DrawingService _drawing;
    private readonly Func<ulong> _localPlayer;
    private readonly Action<Exception> _log;
    private readonly IDisposable _subscription;
    private readonly IDisposable _worldSubscription;
    private readonly Dictionary<(uint, ulong), INetworkMessage> _worldResults = new Dictionary<(uint, ulong), INetworkMessage>();
    private readonly Dictionary<ulong, DrawingLease> _hostLeases = new Dictionary<ulong, DrawingLease>();
    private ulong _nextLease;
    private uint _nextEvent;
    public Func<uint, uint, CanvasEditMode, bool> CanBeginEdit { get; set; }
    public Func<uint, uint> ResolveCanvas { get; set; }
    public uint LeaseDurationTicks { get; set; } = 3600;
    private readonly Dictionary<uint, DrawingCanvasSnapshot> _ledgers = new Dictionary<uint, DrawingCanvasSnapshot>();
    private readonly Dictionary<(uint, ulong), HostCanvasCommitRequest> _commits = new Dictionary<(uint, ulong), HostCanvasCommitRequest>();
    private readonly Dictionary<(uint, ulong), HostCanvasResultRequest> _results = new Dictionary<(uint, ulong), HostCanvasResultRequest>();
    private HostWorldContext _world;
    private bool _disposed;
    // The scene supplies its agreed brush definition limits; this is not a physics authority substitute.
    public byte PaletteCount { get; set; } = 8;
    public float MinimumWidth { get; set; } = 0.001f;
    public float MaximumWidth { get; set; } = 1f;
    public HostCanvasAuthority(INetworkClient network, DrawingService drawing, Func<ulong> localPlayer, Action<Exception> log = null)
    {
        _network = network; _drawing = drawing; _localPlayer = localPlayer; _log = log;
        _subscription = network.Messages.Subscribe<CanvasCommandNotification>(OnCommand);
        _worldSubscription = network.Messages.Subscribe<WorldCommandNotification>(OnWorldCommand);
        drawing.StateChanged += OnState;
    }
    private void OnState()
    {
        if (_world.Equals(_drawing.World)) return;
        _world = _drawing.World; _ledgers.Clear(); _commits.Clear(); _results.Clear();
        _worldResults.Clear(); _hostLeases.Clear(); _nextLease = 0; _nextEvent = 0;
    }
    private void OnWorldCommand(WorldCommandNotification m)
    {
        if (_disposed || !_drawing.IsReady || _localPlayer() != _drawing.HostPlayerId || !m.World.Equals(_drawing.World) || (m.Kind != 10 && m.Kind != 11)) return;
        var key = (m.ActorId, m.RequestId);
        if (_worldResults.TryGetValue(key, out var cached)) { _ = SendWorldResultAsync(cached); return; }
        DrawingError error = DrawingError.None; DrawingLease lease = null;
        if (m.ActorId == 0 || m.RequestId == 0) error = DrawingError.InvalidPacket;
        else if (_worldResults.Count >= 4096) error = DrawingError.RateLimited;
        else if (m.Kind == 10)
        {
            var r = new PacketReader(m.Payload); uint painting = r.ReadUInt32(); var mode = (CanvasEditMode)r.ReadUInt8(); r.EnsureFullyConsumed("BeginCanvasEdit");
            uint canvas = ResolveCanvas?.Invoke(painting) ?? 0;
            if (!_drawing.CanEdit || (byte)mode > 2 || canvas == 0 || CanBeginEdit == null || !CanBeginEdit(m.ActorId, painting, mode)) error = DrawingError.DeniedByState;
            else
            {
                foreach (var active in _hostLeases.Values)
                    if (active.Active && active.ExpiresAtTick > _drawing.HostTick && active.CanvasId == canvas) { error = DrawingError.NotAvailable; break; }
                if (error == DrawingError.None)
                {
                    lease = new DrawingLease { Id = ++_nextLease, CanvasId = canvas, EditorId = m.ActorId, Mode = mode, Active = true,
                        ExpiresAtTick = checked(_drawing.HostTick + LeaseDurationTicks) };
                    _hostLeases.Add(lease.Id, lease);
                }
            }
        }
        else
        {
            var r = new PacketReader(m.Payload); ulong id = r.ReadUInt64(); r.EnsureFullyConsumed("EndCanvasEdit");
            if (!_hostLeases.TryGetValue(id, out lease) || lease.EditorId != m.ActorId) error = DrawingError.NotOwner;
            else lease.Active = false;
        }
        INetworkMessage response;
        if (error != DrawingError.None)
            response = new HostCommandResultRequest { World = m.World, ActorId = m.ActorId, RequestId = m.RequestId, Result = error };
        else
        {
            var w = new PacketWriter(); w.WriteUInt64(lease.Id); w.WriteUInt32(lease.EditorId); w.WriteUInt32(lease.CanvasId);
            w.WriteUInt32(_drawing.GetCanvas(lease.CanvasId)?.Revision ?? 0); w.WriteUInt32(lease.ExpiresAtTick);
            w.WriteUInt8((byte)lease.Mode); w.WriteBoolean(lease.Active);
            _nextEvent = checked(Math.Max(_nextEvent, _drawing.EventSequence) + 1);
            response = new HostWorldTransactionRequest { World = m.World, ActorId = m.ActorId, RequestId = m.RequestId,
                EventSequence = _nextEvent, HostTick = _drawing.HostTick,
                Changes = new[] { new DrawingWorldChange { Kind = 9, Payload = w.ToArray() } } };
        }
        if (_worldResults.Count < 4096) _worldResults.Add(key, response);
        _ = SendWorldResultAsync(response);
    }
    private Task SendWorldResultAsync(INetworkMessage message) => message is HostWorldTransactionRequest commit
        ? SendAsync(commit) : SendAsync((HostCommandResultRequest)message);
    private void OnCommand(CanvasCommandNotification m)
    {
        if (_disposed || !_drawing.IsReady || _localPlayer() != _drawing.HostPlayerId || !m.World.Equals(_drawing.World)) return;
        var key = (m.EditorId, m.RequestId);
        if (m.EditorId == 0 || m.RequestId == 0) { Reject(m, DrawingError.InvalidPacket, false); return; }
        if (_commits.TryGetValue(key, out var cachedCommit)) { _ = SendAsync(cachedCommit); return; }
        if (_results.TryGetValue(key, out var cachedResult)) { _ = SendAsync(cachedResult); return; }
        if (!_drawing.CanEdit) { Reject(m, DrawingError.DeniedByState); return; }
        // Cache is bounded by refusing new commands; forgetting old IDs would allow duplicate execution.
        if (_commits.Count + _results.Count >= 16384) { Reject(m, DrawingError.RateLimited, false); return; }
        var lease = _drawing.FindLease(m.LeaseId);
        if (lease == null || !lease.Active || lease.EditorId != m.EditorId || lease.CanvasId != m.CanvasId)
        { Reject(m, DrawingError.NotOwner); return; }
        if (lease.ExpiresAtTick != 0 && _drawing.HostTick >= lease.ExpiresAtTick) { Reject(m, DrawingError.Expired); return; }
        if (!_ledgers.TryGetValue(m.CanvasId, out var ledger))
        {
            var source = _drawing.GetCanvas(m.CanvasId);
            if (source == null || source.NeedsResync) { Reject(m, DrawingError.ResyncRequired); return; }
            ledger = Clone(source); _ledgers.Add(m.CanvasId, ledger);
        }
        if (ledger.Revision != m.Revision || m.Revision == uint.MaxValue) { Reject(m, DrawingError.RevisionMismatch); return; }
        if (m.Operation.Kind == CanvasOperation.Begin &&
            (m.Operation.Palette >= PaletteCount || m.Operation.Width < MinimumWidth || m.Operation.Width > MaximumWidth))
        { Reject(m, DrawingError.InvalidPacket); return; }
        DrawingError error = DrawingService.ApplyOperation(ledger, m.EditorId, lease.Mode, m.Operation);
        if (error != DrawingError.None) { Reject(m, error); return; }
        ledger.Revision++;
        var commit = new HostCanvasCommitRequest { World = m.World, RequestId = m.RequestId, LeaseId = m.LeaseId,
            EditorId = m.EditorId, CanvasId = m.CanvasId, Revision = ledger.Revision, Operation = m.Operation.Copy() };
        _commits.Add(key, commit); _ = SendAsync(commit);
    }
    private void Reject(CanvasCommandNotification m, DrawingError error, bool cache = true)
    {
        var result = new HostCanvasResultRequest { World = m.World, EditorId = m.EditorId, RequestId = m.RequestId,
            CanvasId = m.CanvasId, Revision = _ledgers.TryGetValue(m.CanvasId, out var ledger) ? ledger.Revision : 0, Result = error };
        if (cache) _results[(m.EditorId, m.RequestId)] = result;
        _ = SendAsync(result);
    }
    private async Task SendAsync<T>(T message) where T : class, INetworkMessage
    {
        try { await _network.SendAsync(message); }
        catch (Exception ex) { _log?.Invoke(ex); _drawing.Reset(); }
    }
    private static DrawingCanvasSnapshot Clone(DrawingCanvasSnapshot source)
    {
        var copy = new DrawingCanvasSnapshot(source.Id) { Revision = source.Revision };
        foreach (var stroke in source.Strokes)
        {
            var s = new DrawingStrokeSnapshot(stroke.Id, stroke.Author, stroke.Mode, new CanvasOperationData {
                Brush = stroke.Brush, Palette = stroke.Palette, Width = stroke.Width, SpraySeed = stroke.SpraySeed,
                Points = new List<CanvasPoint>(stroke.Points).ToArray() }) { Ended = stroke.Ended, Undone = stroke.Undone };
            copy.Ledger.Add(s);
        }
        return copy;
    }
    public void Dispose()
    { if (_disposed) return; _disposed = true; _subscription.Dispose(); _worldSubscription.Dispose(); _drawing.StateChanged -= OnState;
        _commits.Clear(); _results.Clear(); _ledgers.Clear(); _hostLeases.Clear(); _worldResults.Clear(); }
}
