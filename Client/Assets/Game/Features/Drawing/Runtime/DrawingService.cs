using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// 확정된 붓질 하나입니다. 색과 굵기는 <b>와이어 그대로</b> 들고 있습니다 — 팔레트 인덱스로
/// 되돌리는 일은 화면을 그리는 쪽(<see cref="NetworkCanvasBinding"/>)이 합니다.
/// </summary>
public sealed class DrawingStrokeSnapshot
{
    internal DrawingStrokeSnapshot(ulong id, ulong drawer, uint color, ushort brushSize)
    { Id = id; Drawer = drawer; Color = color; BrushSize = brushSize; }

    public ulong Id { get; }

    /// <summary>붓질을 한 사람의 PlayerId 입니다.</summary>
    public ulong Drawer { get; }

    /// <summary>RGBA8888 (0xRRGGBBAA) 입니다.</summary>
    public uint Color { get; }

    /// <summary>UV 굵기를 65535 눈금으로 정규화한 값입니다.</summary>
    public ushort BrushSize { get; }

    public bool Ended { get; internal set; }
    public bool Undone { get; internal set; }

    /// <summary>다음에 받아야 할 조각 번호입니다. 건너뛴 조각을 알아채는 근거입니다.</summary>
    internal uint NextChunk;

    internal readonly List<CanvasPoint> Samples = new List<CanvasPoint>();
    public IReadOnlyList<CanvasPoint> Points => Samples.AsReadOnly();
}

/// <summary>그림 한 점입니다. 주인의 PlayerId 로 식별합니다.</summary>
public sealed class DrawingCanvasSnapshot
{
    internal DrawingCanvasSnapshot(ulong ownerPlayerId) { OwnerPlayerId = ownerPlayerId; }

    /// <summary>그림 주인의 PlayerId 입니다. 서버 <c>TargetPlayerIdentifier</c> 와 같습니다.</summary>
    public ulong OwnerPlayerId { get; }

    internal readonly List<DrawingStrokeSnapshot> Ledger = new List<DrawingStrokeSnapshot>();
    public IReadOnlyList<DrawingStrokeSnapshot> Strokes => Ledger.AsReadOnly();
}

/// <summary>
/// 그리기의 클라이언트 쪽 경계입니다. 보내고, 서버가 중계한 것을 장부에 쌓습니다.
/// </summary>
/// <remarks>
/// <para>
/// <b>서버가 권위입니다.</b> 예전에는 이 클래스가 리스(lease)를 받아 리비전을 맞추고
/// Unity 호스트의 커밋을 기다렸는데, 서버가 2100~2105 를 C2S 중계로 구현하면서 그 층이
/// 통째로 사라졌습니다. 허가는 서버의 <c>Room::CanDraw(그린사람, 대상)</c> 가 내리고,
/// 순서는 서버가 중계한 순서가 진실입니다.
/// </para>
/// <para>
/// <b>응답을 기다리지 않습니다.</b> 서버에 응답 패킷이 없습니다. 그래서 요청과 응답을
/// 짝지을 일이 없고, 내 붓질은 로컬 미리보기가 그대로 확정본이 됩니다 — 서버가 중계에서
/// 그린 사람을 빼기 때문에 내 것은 돌아오지 않습니다.
/// </para>
/// <para>
/// <b>사보타주는 캔버스 주인으로 갈립니다.</b> 리스에 모드를 실어 보내던 것을 대신해
/// "내 그림인가 남의 그림인가"로 판정합니다. 서버의 <c>CanDraw</c> 도 같은 두 값을 봅니다.
/// </para>
/// </remarks>
public sealed class DrawingService : IDisposable
{
    private readonly INetworkClient _network;
    private readonly List<IDisposable> _subscriptions = new List<IDisposable>();
    private readonly Dictionary<ulong, DrawingCanvasSnapshot> _canvases = new Dictionary<ulong, DrawingCanvasSnapshot>();
    private bool _disposed, _negotiated;
    private Task<DrawingError> _negotiationTask;
    private uint _eventSequence;
    private ulong _expectedContentHash, _contentHash;
    private ulong _nextStroke;
    private bool _scenePrepared, _readySent, _allowDevelopmentContentHash;
    private bool _hasAuthoritativeServerPhase;
    private readonly Action<Exception> _log;
    private readonly Func<ulong> _roomId;
    private readonly Func<ulong> _localPlayerId;

    public DrawingService(INetworkClient network, Action<Exception> log = null,
        Func<ulong> roomId = null, Func<ulong> localPlayerId = null)
    {
        _network = network ?? throw new ArgumentNullException(nameof(network)); _log = log;
        _roomId = roomId;
        _localPlayerId = localPlayerId;
        _subscriptions.Add(network.Messages.Subscribe<DrawStrokeChunkNotification>(OnStrokeChunk));
        _subscriptions.Add(network.Messages.Subscribe<DrawClearNotification>(OnClear));
        _subscriptions.Add(network.Messages.Subscribe<DrawUndoNotification>(OnUndo));
        _subscriptions.Add(network.Messages.Subscribe<WorldTransactionNotification>(OnTransaction));
        _subscriptions.Add(network.Messages.Subscribe<AuthorityContextNotification>(OnAuthority));
        _subscriptions.Add(network.Messages.Subscribe<SimulationEndedNotification>(m => { if (m.World.Equals(World)) Reset(); }));
        _subscriptions.Add(network.Messages.Subscribe<SimulationStartedNotification>(m => {
            if (!m.World.Equals(World)) return; HostTick = m.StartHostTick; SimulationRunning = true;
            // 2600은 시뮬레이션 시작만 뜻합니다. 편집 가능 페이즈는 2800이 정합니다.
            Raise(StateChanged); }));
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

    /// <summary>내 PlayerId 입니다. 사보타주 판정과 되돌리기 권한의 기준입니다.</summary>
    public ulong LocalPlayerId => _localPlayerId?.Invoke() ?? 0;

    public bool CanEdit => IsReady && SimulationRunning && (Phase == DrawingSessionPhase.Drawing || Phase == DrawingSessionPhase.Chaos);
    public bool IsReady => !_disposed && _negotiated && SelfEntityId != 0 &&
        (!_scenePrepared || _contentHash == _expectedContentHash ||
            (_allowDevelopmentContentHash && _contentHash == 0)) &&
        _network.State == NetworkConnectionState.Connected;

    public event Action<ulong> CanvasChanged;
    public event Action StateChanged;

    public DrawingCanvasSnapshot GetCanvas(ulong ownerPlayerId) =>
        _canvases.TryGetValue(ownerPlayerId, out var value) ? value : null;

    /// <summary>남의 그림에 그리는 중이면 사보타주입니다.</summary>
    public CanvasEditMode ModeFor(ulong ownerPlayerId) =>
        ownerPlayerId != 0 && ownerPlayerId == LocalPlayerId ? CanvasEditMode.Original : CanvasEditMode.Sabotage;

    public void AdvanceHostClock(uint tick) { if (tick > HostTick) HostTick = tick; }

    /// <summary>
    /// 서버 2800의 페이즈를 그리기 권한의 단일 기준으로 적용합니다.
    /// 2600/2710의 추정 상태 대신 서버가 직접 통지한 Day/Night/Morning을 사용합니다.
    /// </summary>
    public void ApplyServerPhase(DrawingSessionPhase phase)
    {
        if (_disposed || (phase != DrawingSessionPhase.Drawing &&
            phase != DrawingSessionPhase.Chaos &&
            phase != DrawingSessionPhase.Evaluation &&
            phase != DrawingSessionPhase.EvaluationResult)) return;

        _hasAuthoritativeServerPhase = true;
        Phase = phase;
        Raise(StateChanged);
    }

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

    /// <summary>씬 조립이 아는 그림 주인을 미리 등록합니다.</summary>
    public void RegisterCanvas(ulong ownerPlayerId)
    {
        if (_disposed || ownerPlayerId == 0) throw new ArgumentOutOfRangeException(nameof(ownerPlayerId));
        if (!_canvases.ContainsKey(ownerPlayerId)) _canvases.Add(ownerPlayerId, new DrawingCanvasSnapshot(ownerPlayerId));
    }

    private int _preparedRoundNumber;

    /// <summary>
    /// 새 라운드의 빈 캔버스를 위해 현재 네트워크 스트로크 사본을 한 번 비웁니다.
    /// 보관 그림은 바인딩이 비활성이고 자체 PaintingSurface 텍스처를 유지하므로 영향받지 않습니다.
    /// </summary>
    public void BeginRound(int roundNumber)
    {
        if (_disposed || roundNumber < 1 || _preparedRoundNumber == roundNumber) return;
        _preparedRoundNumber = roundNumber;

        var owners = new List<ulong>(_canvases.Keys);
        foreach (DrawingCanvasSnapshot canvas in _canvases.Values)
            canvas.Ledger.Clear();
        foreach (ulong owner in owners) Raise(CanvasChanged, owner);
    }

    /// <summary>새 붓질 번호를 발급합니다. 서버는 0을 거부합니다.</summary>
    public ulong NextStrokeId() { if (++_nextStroke == 0) ++_nextStroke; return _nextStroke; }

    // ------------------------------------------------------------------ 송신

    /// <summary>
    /// 붓질 한 조각을 보냅니다. 점이 64개를 넘으면 부르는 쪽이 나눠서 부릅니다.
    /// </summary>
    /// <remarks>
    /// 보낸 것을 내 장부에 쌓지 <b>않습니다</b>. 내 화면은 미리보기가 담당하고, 남의
    /// 화면은 서버 중계가 담당합니다. 양쪽에 쌓으면 내 붓질만 두 번 그려집니다.
    /// </remarks>
    public async Task<DrawingError> SendStrokeChunkAsync(
        ulong ownerPlayerId, ulong strokeId, uint chunkSequence, DrawStrokeFlags flags,
        uint color, ushort brushSize, IReadOnlyList<DrawWirePoint> points,
        CancellationToken token = default)
    {
        if (!CanEdit) return DrawingError.NotAvailable;
        try
        {
            await _network.SendAsync(new DrawStrokeChunkRequest(
                ownerPlayerId, strokeId, chunkSequence, flags, color, brushSize, points), token);
            return DrawingError.None;
        }
        catch (OperationCanceledException) { return DrawingError.Cancelled; }
        catch (ProtocolViolationException ex) { _log?.Invoke(ex); return DrawingError.InvalidPacket; }
        catch (Exception ex) { _log?.Invoke(ex); return DrawingError.Disconnected; }
    }

    /// <summary>
    /// 내가 끝낸 붓질을 장부에 넣습니다. 서버가 중계에서 그린 사람을 빼기 때문에
    /// (<c>DrawHandler.cpp</c>) 이것을 하지 않으면 <b>내 붓질만 화면에서 사라집니다</b> —
    /// 미리보기가 걷히는 순간 장부에도 없는 상태가 됩니다.
    /// </summary>
    public void RecordLocalStroke(
        ulong ownerPlayerId, ulong strokeId, uint color, ushort brushSize, IReadOnlyList<CanvasPoint> points)
    {
        if (_disposed || ownerPlayerId == 0 || strokeId == 0 || points == null || points.Count == 0) return;
        DrawingCanvasSnapshot canvas = GetCanvas(ownerPlayerId);
        if (canvas == null)
        {
            canvas = new DrawingCanvasSnapshot(ownerPlayerId);
            _canvases.Add(ownerPlayerId, canvas);
        }

        ulong drawer = LocalPlayerId;
        if (canvas.Ledger.Any(s => s.Id == strokeId && s.Drawer == drawer)) return;

        var stroke = new DrawingStrokeSnapshot(strokeId, drawer, color, brushSize) { Ended = true };
        stroke.Samples.AddRange(points);
        canvas.Ledger.Add(stroke);
        Raise(CanvasChanged, ownerPlayerId);
    }

    /// <summary>
    /// 그림을 통째로 지웁니다. 서버가 지운 사람을 중계에서 빼므로 로컬 장부도 함께 비웁니다.
    /// </summary>
    public async Task<DrawingError> SendClearAsync(ulong ownerPlayerId, CancellationToken token = default)
    {
        DrawingError result = await SendSimpleAsync(new DrawClearRequest(ownerPlayerId), token);
        if (result != DrawingError.None) return result;
        DrawingCanvasSnapshot canvas = GetCanvas(ownerPlayerId);
        if (canvas != null) { canvas.Ledger.Clear(); Raise(CanvasChanged, ownerPlayerId); }
        return DrawingError.None;
    }

    /// <summary>
    /// 마지막 붓질을 되돌립니다. 어느 것인지는 서버가 고릅니다.
    /// </summary>
    /// <remarks>
    /// 붓질·지우기와 달리 <b>로컬에 미리 반영하지 않습니다.</b> 2105는 요청한 사람에게도
    /// 돌아오므로(`DrawHandler.cpp` 의 undo 중계에는 제외 분기가 없습니다) 여기서 먼저
    /// 지우면 서버 알림이 도착할 때 두 번 지우게 됩니다.
    /// </remarks>
    public Task<DrawingError> SendUndoAsync(ulong ownerPlayerId, CancellationToken token = default) =>
        SendSimpleAsync(new DrawUndoRequest(ownerPlayerId), token);

    private async Task<DrawingError> SendSimpleAsync(INetworkMessage message, CancellationToken token)
    {
        if (!CanEdit) return DrawingError.NotAvailable;
        try { await _network.SendAsync(message, token); return DrawingError.None; }
        catch (OperationCanceledException) { return DrawingError.Cancelled; }
        catch (ProtocolViolationException ex) { _log?.Invoke(ex); return DrawingError.InvalidPacket; }
        catch (Exception ex) { _log?.Invoke(ex); return DrawingError.Disconnected; }
    }

    // ------------------------------------------------------------------ 수신

    /// <remarks>
    /// 조각 번호가 건너뛰면 <b>그 붓질만 버리고</b> 캔버스 전체를 버리지 않습니다. 서버가
    /// 이미 순서를 검증해 버린 뒤라(`Room::AppendDrawChunk`) 여기 도달한 구멍은 이 붓질에
    /// 국한되고, 다른 사람 붓질까지 지우면 멀쩡한 그림이 사라집니다.
    /// </remarks>
    private void OnStrokeChunk(DrawStrokeChunkNotification m)
    {
        if (_disposed) return;
        DrawingCanvasSnapshot canvas = GetCanvas(m.TargetPlayerIdentifier);
        if (canvas == null)
        {
            canvas = new DrawingCanvasSnapshot(m.TargetPlayerIdentifier);
            _canvases.Add(m.TargetPlayerIdentifier, canvas);
        }

        DrawingStrokeSnapshot stroke = canvas.Ledger.FirstOrDefault(s => s.Id == m.StrokeIdentifier && s.Drawer == m.DrawerPlayerIdentifier);
        bool isBegin = (m.Flags & DrawStrokeFlags.Begin) != 0;

        if (isBegin)
        {
            if (stroke != null) return;                       // 재전송으로 보고 버립니다.
            if (canvas.Ledger.Count >= 4096) return;
            stroke = new DrawingStrokeSnapshot(m.StrokeIdentifier, m.DrawerPlayerIdentifier, m.Color, m.BrushSize);
            canvas.Ledger.Add(stroke);
        }
        else if (stroke == null || stroke.Ended || stroke.Undone)
        {
            return;
        }

        if (m.ChunkSequence != stroke.NextChunk) return;       // 구멍 난 붓질입니다.
        stroke.NextChunk = m.ChunkSequence + 1;

        for (int index = 0; index < m.Points.Count; index++)
            stroke.Samples.Add(new CanvasPoint(m.Points[index].U, m.Points[index].V));

        if ((m.Flags & DrawStrokeFlags.End) != 0) stroke.Ended = true;
        Raise(CanvasChanged, m.TargetPlayerIdentifier);
    }

    private void OnClear(DrawClearNotification m)
    {
        if (_disposed) return;
        DrawingCanvasSnapshot canvas = GetCanvas(m.TargetPlayerIdentifier);
        if (canvas == null) return;
        canvas.Ledger.Clear();
        Raise(CanvasChanged, m.TargetPlayerIdentifier);
    }

    private void OnUndo(DrawUndoNotification m)
    {
        if (_disposed) return;
        DrawingCanvasSnapshot canvas = GetCanvas(m.TargetPlayerIdentifier);
        DrawingStrokeSnapshot stroke = canvas?.Ledger.FirstOrDefault(s => s.Id == m.StrokeIdentifier && s.Drawer == m.UndoPlayerIdentifier);
        if (stroke == null || stroke.Undone) return;
        stroke.Undone = true;
        Raise(CanvasChanged, m.TargetPlayerIdentifier);
    }

    /// <remarks>
    /// 이제 여기서 보는 것은 페이즈(변경 10)뿐입니다. 편집 리스(변경 9)는 서버 권위로
    /// 옮겨가며 사라졌습니다.
    /// </remarks>
    private void OnTransaction(WorldTransactionNotification m)
    {
        if (_disposed || !m.World.Equals(World) || m.EventSequence <= _eventSequence) return;
        if (m.EventSequence != _eventSequence + 1) return;
        var phase = Phase;
        foreach (var change in m.Changes)
        {
            if ((ushort)change.Kind != 10) continue;
            var phaseReader = new PacketReader(change.Payload);
            DrawingSessionPhase transactionPhase = (DrawingSessionPhase)phaseReader.ReadUInt8(); phaseReader.ReadUInt8();
            phaseReader.ReadUInt32(); phaseReader.ReadUInt32(); phaseReader.EnsureFullyConsumed("PhaseChange");
            if ((byte)transactionPhase > 5) throw new ProtocolViolationException("Unknown phase.");
            if (!_hasAuthoritativeServerPhase) phase = transactionPhase;
        }
        _eventSequence = m.EventSequence; HostTick = m.HostTick;
        Phase = phase;
        Raise(StateChanged);
    }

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
        _canvases.Clear(); _eventSequence = 0;
        World = default; SelfEntityId = HostPlayerId = HostTick = 0;
        SimulationRunning = false; _hasAuthoritativeServerPhase = false;
        Phase = DrawingSessionPhase.Waiting; _readySent = false;
    }

    private void Raise(Action callback)
    { if (callback != null) foreach (Action handler in callback.GetInvocationList()) try { handler(); } catch (Exception e) { _log?.Invoke(e); } }
    private void Raise(Action<ulong> callback, ulong id)
    { if (callback != null) foreach (Action<ulong> handler in callback.GetInvocationList()) try { handler(id); } catch (Exception e) { _log?.Invoke(e); } }

    public void Dispose()
    {
        if (_disposed) return; _disposed = true; Reset(); _network.StateChanged -= OnConnection;
        foreach (var subscription in _subscriptions) subscription.Dispose();
        _subscriptions.Clear();
    }
}
