using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 낮 페이즈 붓질을 방 인원과 주고받습니다 (2100 송신 / 2101 수신).
///
/// <b>로컬 그리기는 그대로 둡니다.</b> 내 붓질은 예전처럼 즉시 내 화면에 그려지고, 그와
/// 별개로 같은 내용을 서버에 올립니다. 서버가 방 전체에 2101로 중계하면 다른 사람 화면에
/// 재생됩니다. 내 echo는 <see cref="DrawStrokeChunkNotification.DrawerPlayerIdentifier"/>가
/// 내 PlayerId인 것으로 걸러 냅니다 — 다시 그리면 같은 선이 두 번 쌓입니다.
///
/// <b>서버 계약이 담지 못하는 것이 있습니다.</b> 2101에는 브러시 종류와 지우개 여부를 실을
/// 자리가 없습니다(<c>DrawPacket.h</c>). 그래서 원격 재생은 기본 브러시로, 지우개는
/// 일반 붓질로 그려집니다. 색·굵기·좌표는 그대로 갑니다. 이 손실을 없애려면 서버
/// 구조체를 넓혀야 하며 그건 Role A 영역입니다.
///
/// 싱글 프로토타입 관례를 따라 static입니다(<c>PhaseController</c>·<c>PaintingActors</c>와
/// 같은 이유). 화면당 방은 하나입니다.
/// </summary>
public static class DrawStrokeSync
{
    /// <summary>한 조각에 담는 점 수입니다. 서버 상한과 같습니다.</summary>
    private const int PointsPerChunk = DrawStrokeChunkRequest.MaximumPointCount;

    private static INetworkClient _network;
    private static Func<ulong> _selfPlayerId;
    private static DrawingConfig _config;
    private static IDisposable _subscription;

    // ---- 송신 중인 내 붓질 ----
    private static ulong _sendStrokeId;
    private static uint _sendChunkSequence;
    private static ulong _sendTarget;
    private static uint _sendColor;
    private static ushort _sendBrushSize;
    private static bool _sendBegunSent;
    private static readonly List<DrawPoint> _sendBuffer = new List<DrawPoint>(PointsPerChunk);
    private static ulong _nextStrokeId = 1;

    /// <summary>마지막으로 실어 보낸 점입니다. End 조각이 비지 않게 하는 데 씁니다.</summary>
    private static DrawPoint _lastSentPoint;
    private static bool _hasLastSentPoint;

    // ---- 수신 중인 남의 붓질 ----
    private static readonly Dictionary<ulong, RemoteStroke> _remote = new Dictionary<ulong, RemoteStroke>();
    private static readonly List<ulong> _expired = new List<ulong>();

    /// <summary>End를 못 받은 붓질을 그냥 그려 버리기까지 기다리는 시간입니다.</summary>
    private const float RemoteStrokeTimeoutSeconds = 1.5f;

    // 연결이 실제로 오가는지 판별하는 최소 진단입니다. 세션당 한 번씩만 찍습니다.
    private static bool _loggedFirstSend;
    private static bool _loggedFirstReceive;

    /// <summary>네트워크가 붙어 있고 내 PlayerId를 아는 상태입니다.</summary>
    public static bool IsActive =>
        _network != null && _selfPlayerId != null && _selfPlayerId() != 0;

    /// <summary>방에 들어가 인게임을 조립할 때 한 번 부릅니다.</summary>
    public static void Configure(INetworkClient network, Func<ulong> selfPlayerId, DrawingConfig config)
    {
        Reset();

        _network = network;
        _selfPlayerId = selfPlayerId;
        _config = config;

        if (_network != null)
        {
            CompositeSubscription subscriptions = new CompositeSubscription();
            subscriptions.Add(_network.Messages.Subscribe<DrawStrokeChunkNotification>(OnChunk));
            subscriptions.Add(_network.Messages.Subscribe<DrawClearNotification>(OnClear));
            subscriptions.Add(_network.Messages.Subscribe<DrawUndoNotification>(OnUndo));
            _subscription = subscriptions;
        }
    }

    /// <summary>씬을 벗어나거나 매치가 끝날 때 비웁니다.</summary>
    public static void Reset()
    {
        _subscription?.Dispose();
        _subscription = null;
        _network = null;
        _selfPlayerId = null;
        _config = null;
        _sendBuffer.Clear();
        _remote.Clear();
        _sendStrokeId = 0;
        _sendBegunSent = false;
        _hasLastSentPoint = false;
        _loggedFirstSend = false;
        _loggedFirstReceive = false;
    }

    /// <summary>
    /// 프레임마다 부릅니다. <b>End 조각을 못 받은 남의 붓질</b>을 시간이 지나면 그대로
    /// 재생합니다.
    ///
    /// 서버는 조각 하나를 거절해도 세션을 끊지 않고 조용히 버립니다
    /// (<c>DrawHandler::HandleDrawStrokeChunk</c>가 false를 돌려주면
    /// <c>ClientSession::OnRecvPacket</c>이 경고만 남깁니다). 그래서 End만 유실되면
    /// 붓질 전체가 영영 화면에 나타나지 않습니다. 그 한 조각 때문에 그림을 통째로
    /// 잃지 않도록 여기서 마무리합니다.
    /// </summary>
    public static void Tick(float deltaTime)
    {
        if (_remote.Count == 0) return;

        _expired.Clear();
        foreach (KeyValuePair<ulong, RemoteStroke> pair in _remote)
        {
            pair.Value.Age += deltaTime;
            if (pair.Value.Age >= RemoteStrokeTimeoutSeconds) _expired.Add(pair.Key);
        }

        for (int i = 0; i < _expired.Count; i++)
        {
            RemoteStroke stroke = _remote[_expired[i]];
            _remote.Remove(_expired[i]);
            Replay(stroke);
        }
    }

    // ------------------------------------------------------------------ 송신

    /// <summary>로컬 붓질이 시작됐습니다. <paramref name="canvasOwnerLabel"/>은 캔버스 주인입니다.</summary>
    public static void NotifyBeginStroke(
        string canvasOwnerLabel, int colorIndex, float widthUv, Vector2 uv)
    {
        if (!IsActive) return;

        ulong target = ResolvePlayerId(canvasOwnerLabel);
        if (target == 0)
        {
            // 주인 없는 캔버스(빈 이젤)는 올릴 곳이 없습니다. 로컬 그리기만 남깁니다.
            // 네트워크 방에서 이 경고가 뜨면 라벨→PlayerId 대응이 끊긴 것입니다.
            Debug.LogWarning(
                $"[Draw] 캔버스 주인의 PlayerId를 못 찾아 붓질을 올리지 않습니다. " +
                $"label='{canvasOwnerLabel}'");
            _sendStrokeId = 0;
            return;
        }

        _sendStrokeId = _nextStrokeId++;
        if (_nextStrokeId == 0) _nextStrokeId = 1;

        _sendTarget = target;
        _sendChunkSequence = 0;
        _sendBegunSent = false;
        _sendColor = ToRgba(colorIndex);
        _sendBrushSize = ToBrushSize(widthUv);
        _sendBuffer.Clear();
        _hasLastSentPoint = false;
        _sendBuffer.Add(DrawPoint.FromUv(uv.x, uv.y));
    }

    public static void NotifyAppendPoint(Vector2 uv)
    {
        if (!IsActive || _sendStrokeId == 0) return;

        _sendBuffer.Add(DrawPoint.FromUv(uv.x, uv.y));

        // 상한을 채우면 중간 조각으로 먼저 내보냅니다. 붓질이 끝날 때까지 모으면
        // 긴 선 하나가 상한을 넘어 통째로 버려집니다.
        if (_sendBuffer.Count >= PointsPerChunk) Flush(isEnd: false);
    }

    public static void NotifyEndStroke()
    {
        if (!IsActive || _sendStrokeId == 0) return;

        Flush(isEnd: true);
        _sendStrokeId = 0;
    }

    private static void Flush(bool isEnd)
    {
        if (_sendBuffer.Count == 0)
        {
            if (!isEnd) return;

            // 점이 없는 조각은 서버가 통째로 거절합니다 —
            // <c>DrawHandler::HandleDrawStrokeChunk</c>의 <c>PointCount == 0</c>과
            // <c>DrawingBoard::AppendChunk</c>의 <c>points.empty()</c>. 그러면 End가
            // 중계되지 않아 받는 쪽이 붓질을 영영 마무리하지 못합니다. 마지막 점을 한 번
            // 더 실어 보냅니다 — 같은 자리라 그림은 달라지지 않고 End만 전달됩니다.
            // (직전 조각이 상한 64점을 정확히 채웠을 때 이 경로로 들어옵니다.)
            if (!_hasLastSentPoint) return;
            _sendBuffer.Add(_lastSentPoint);
        }

        _lastSentPoint = _sendBuffer[_sendBuffer.Count - 1];
        _hasLastSentPoint = true;

        DrawStrokeFlags flags = DrawStrokeFlags.None;
        if (!_sendBegunSent) flags |= DrawStrokeFlags.Begin;
        if (isEnd) flags |= DrawStrokeFlags.End;

        DrawStrokeChunkRequest request = new DrawStrokeChunkRequest(
            _sendTarget, _sendStrokeId, _sendChunkSequence, flags,
            _sendColor, _sendBrushSize, _sendBuffer.ToArray());

        _sendBegunSent = true;
        _sendChunkSequence++;
        _sendBuffer.Clear();

        // 연결이 실제로 성립했는지는 로그 한 줄이면 판별됩니다. 붓질마다 찍으면 로그가
        // 넘치므로 세션당 처음 한 번만 남깁니다.
        if (!_loggedFirstSend)
        {
            _loggedFirstSend = true;
            Debug.Log(
                $"[Draw] 첫 붓질 조각 송신: target={_sendTarget} stroke={_sendStrokeId} " +
                $"brush={_sendBrushSize} points={request.Points.Count} flags={flags}");
        }

        // 송신 완료를 그리기가 기다릴 이유가 없습니다. 실패는 로그로만 남깁니다 —
        // 붓질이 한 조각 유실돼도 로컬 그림은 이미 그려져 있습니다.
        _ = ObserveSend(request);
    }

    private static async System.Threading.Tasks.ValueTask ObserveSend(DrawStrokeChunkRequest request)
    {
        try
        {
            await _network.SendAsync(request);
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"[Draw] 붓질 조각 송신 실패: {exception.Message}");
        }
    }

    // ------------------------------------------------------------------ 수신

    private static void OnChunk(DrawStrokeChunkNotification message)
    {
        if (message == null || _selfPlayerId == null) return;

        // 값이 이상한 조각은 조용히 버립니다. 코덱이 던지지 않는 이유는
        // DrawStrokeMessages.cs의 Decode 주석을 보세요 — 던지면 세션이 끊깁니다.
        if (message.DrawerPlayerIdentifier == 0 || message.TargetPlayerIdentifier == 0) return;

        // 내 붓질의 echo는 버립니다 — 이미 로컬에 그려져 있습니다.
        // (지금 서버는 작성자를 중계 대상에서 빼지만, 그 정책이 바뀌어도 안전하도록 둡니다.)
        if (message.DrawerPlayerIdentifier == _selfPlayerId()) return;

        if (!_loggedFirstReceive)
        {
            _loggedFirstReceive = true;
            Debug.Log(
                $"[Draw] 첫 붓질 조각 수신: drawer={message.DrawerPlayerIdentifier} " +
                $"target={message.TargetPlayerIdentifier} stroke={message.StrokeIdentifier} " +
                $"points={message.Points.Count} flags={message.Flags}");
        }

        ulong key = message.DrawerPlayerIdentifier ^ (message.StrokeIdentifier << 1);
        if (!_remote.TryGetValue(key, out RemoteStroke stroke))
        {
            // Begin을 못 받고 중간부터 들어온 붓질은 시작점을 모릅니다. 그래도 이어
            // 그리는 편이 아무것도 안 그리는 것보다 낫습니다.
            stroke = new RemoteStroke(message);
            _remote[key] = stroke;
        }

        stroke.Append(message);

        if ((message.Flags & DrawStrokeFlags.End) == 0) return;

        _remote.Remove(key);
        Replay(stroke);
    }

    /// <summary>
    /// 누군가 캔버스를 비웠습니다(2103). 그 캔버스만 지웁니다.
    ///
    /// 받는 중이던 그 캔버스의 붓질도 함께 버립니다 — 지운 뒤에 뒤늦게 도착한 조각으로
    /// 붓질을 마무리하면, 방금 비운 캔버스에 다시 선이 그어집니다.
    /// </summary>
    private static void OnClear(DrawClearNotification message)
    {
        if (message == null || message.TargetPlayerIdentifier == 0) return;

        _expired.Clear();
        foreach (KeyValuePair<ulong, RemoteStroke> pair in _remote)
        {
            if (pair.Value.TargetPlayerIdentifier == message.TargetPlayerIdentifier)
                _expired.Add(pair.Key);
        }
        for (int i = 0; i < _expired.Count; i++) _remote.Remove(_expired[i]);

        CanvasPainter painter = FindPainterFor(message.TargetPlayerIdentifier);
        if (painter == null) return;

        painter.ClearRemote();
    }

    /// <summary>
    /// 누군가 붓질 하나를 물렀습니다(2105). 그 사람이 그린 마지막 붓질을 지웁니다.
    ///
    /// <b>요청자에게도 옵니다.</b> 그래서 여기가 무르기가 실제로 적용되는 <b>유일한</b>
    /// 자리입니다 — 보낸 쪽이 로컬에서 먼저 지워 두면 이 통보로 한 번 더 지워져
    /// 붓질 두 개가 사라집니다.
    ///
    /// <see cref="DrawUndoNotification.StrokeIdentifier"/>를 직접 쓰지 않고 작성자 라벨로
    /// 지웁니다. <see cref="PaintingSurface"/>는 붓질을 서버 번호가 아니라 작성자별
    /// 순서로 들고 있고, 서버도 같은 규칙(그 사람의 마지막 붓질)으로 지우기 때문에
    /// 결과가 같습니다.
    /// </summary>
    private static void OnUndo(DrawUndoNotification message)
    {
        if (message == null) return;
        if (message.UndoPlayerIdentifier == 0 || message.TargetPlayerIdentifier == 0) return;

        CanvasPainter painter = FindPainterFor(message.TargetPlayerIdentifier);
        if (painter == null) return;

        string artist = ResolveLabel(message.UndoPlayerIdentifier);
        if (string.IsNullOrEmpty(artist)) return;

        painter.UndoRemoteStroke(artist);
    }

    /// <summary>
    /// 이 캔버스에 그린 내 마지막 붓질을 물러 달라고 서버에 알립니다(2104).
    ///
    /// <b>로컬에서 먼저 지우면 안 됩니다.</b> 서버는 무르기를 요청자에게도 중계하므로
    /// (<see cref="DrawUndoNotification"/>), 적용은 그 통보 한 곳에서만 합니다.
    /// 서버가 거절하면(내 붓질이 없거나 페이즈가 아니면) 아무 일도 일어나지 않습니다.
    /// </summary>
    /// <returns>요청을 보냈으면 true입니다. false면 부른 쪽이 로컬 무르기를 해야 합니다.</returns>
    public static bool RequestUndo(string canvasOwnerLabel)
    {
        if (!IsActive) return false;

        ulong target = ResolvePlayerId(canvasOwnerLabel);
        if (target == 0) return false;

        _ = ObserveUndoSend(new DrawUndoRequest(target));
        return true;
    }

    private static async System.Threading.Tasks.ValueTask ObserveUndoSend(DrawUndoRequest request)
    {
        try
        {
            await _network.SendAsync(request);
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"[Draw] 무르기 송신 실패: {exception.Message}");
        }
    }

    /// <summary>
    /// 이 캔버스를 비워 달라고 서버에 알립니다(2102). 서버가 방 인원에게 2103으로
    /// 중계하며, <b>보낸 사람은 중계 대상에서 빠집니다</b> — 로컬은 직접 비워야 합니다.
    ///
    /// 지금 이 게임에는 "캔버스 전체 지우기" 조작이 없습니다(있는 것은 작성자별 Undo뿐).
    /// 라운드 초기화처럼 그 조작이 생기는 자리를 위해 계약의 나머지 절반을 열어 둡니다.
    /// </summary>
    public static void RequestClear(string canvasOwnerLabel)
    {
        if (!IsActive) return;

        ulong target = ResolvePlayerId(canvasOwnerLabel);
        if (target == 0) return;

        _ = ObserveClearSend(new DrawClearRequest(target));
    }

    private static async System.Threading.Tasks.ValueTask ObserveClearSend(DrawClearRequest request)
    {
        try
        {
            await _network.SendAsync(request);
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"[Draw] 캔버스 비우기 송신 실패: {exception.Message}");
        }
    }

    /// <summary>
    /// 붓질이 끝났을 때 <b>한 번에</b> 재생합니다.
    ///
    /// 조각마다 그리지 않는 이유: <see cref="PaintingSurface"/>는 활성 붓질을 하나만
    /// 들고 있고 <c>BeginStroke</c>가 이전 것을 끝냅니다. 조각이 올 때마다 그리면 내가
    /// 그리는 중인 붓질이 중간에 끊깁니다.
    /// </summary>
    private static void Replay(RemoteStroke stroke)
    {
        if (stroke.Points.Count == 0) return;

        CanvasPainter painter = FindPainterFor(stroke.TargetPlayerIdentifier);
        if (painter == null)
        {
            Debug.LogWarning(
                $"[Draw] 붓질을 받을 캔버스를 못 찾았습니다. " +
                $"target={stroke.TargetPlayerIdentifier} " +
                $"label='{ResolveLabel(stroke.TargetPlayerIdentifier)}'");
            return;
        }

        string artist = ResolveLabel(stroke.DrawerPlayerIdentifier);
        bool isSabotage = stroke.DrawerPlayerIdentifier != stroke.TargetPlayerIdentifier;

        painter.ReplayRemoteStroke(
            artist,
            ToColorIndex(stroke.Color),
            ToWidthUv(stroke.BrushSize),
            isSabotage,
            stroke.Points);
    }

    private static CanvasPainter FindPainterFor(ulong targetPlayerIdentifier)
    {
        string label = ResolveLabel(targetPlayerIdentifier);
        if (string.IsNullOrEmpty(label)) return null;

        PaintingEasel[] easels =
            UnityEngine.Object.FindObjectsByType<PaintingEasel>(FindObjectsSortMode.None);
        for (int i = 0; i < easels.Length; i++)
        {
            if (!string.Equals(easels[i].OwnerLabel, label, StringComparison.Ordinal)) continue;
            return easels[i].GetComponent<CanvasPainter>();
        }

        return null;
    }

    // ------------------------------------------------------------------ 변환

    private static ulong ResolvePlayerId(string ownerLabel)
    {
        if (string.IsNullOrEmpty(ownerLabel)) return 0;

        IReadOnlyList<MatchParticipant> participants =
            PhaseController.Instance?.Match?.Participants;
        if (participants == null) return 0;

        for (int i = 0; i < participants.Count; i++)
        {
            if (participants[i].Label == ownerLabel) return participants[i].PlayerIdentifier;
        }

        return 0;
    }

    private static string ResolveLabel(ulong playerIdentifier)
    {
        if (playerIdentifier == 0) return string.Empty;

        IReadOnlyList<MatchParticipant> participants =
            PhaseController.Instance?.Match?.Participants;
        if (participants == null) return string.Empty;

        for (int i = 0; i < participants.Count; i++)
        {
            if (participants[i].PlayerIdentifier == playerIdentifier) return participants[i].Label;
        }

        return string.Empty;
    }

    private static uint ToRgba(int colorIndex)
    {
        Color color = _config != null ? _config.GetPaletteColor(colorIndex) : Color.black;
        return ((uint)Mathf.RoundToInt(Mathf.Clamp01(color.r) * 255f) << 24)
             | ((uint)Mathf.RoundToInt(Mathf.Clamp01(color.g) * 255f) << 16)
             | ((uint)Mathf.RoundToInt(Mathf.Clamp01(color.b) * 255f) << 8)
             | 0xFFu;
    }

    /// <summary>RGBA를 팔레트 번호로 되돌립니다. 같은 설정을 쓰므로 보통 정확히 맞고,
    /// 못 찾으면 가장 가까운 색을 씁니다.</summary>
    private static int ToColorIndex(uint rgba)
    {
        if (_config == null || _config.PaletteCount == 0) return 0;

        float r = ((rgba >> 24) & 0xFF) / 255f;
        float g = ((rgba >> 16) & 0xFF) / 255f;
        float b = ((rgba >> 8) & 0xFF) / 255f;

        int best = 0;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < _config.PaletteCount; i++)
        {
            Color candidate = _config.GetPaletteColor(i);
            float distance =
                (candidate.r - r) * (candidate.r - r) +
                (candidate.g - g) * (candidate.g - g) +
                (candidate.b - b) * (candidate.b - b);
            if (distance >= bestDistance) continue;

            bestDistance = distance;
            best = i;
        }

        return best;
    }

    /// <summary>
    /// 굵기를 와이어 값으로 바꿉니다. <b>하한이 1입니다</b> — 서버는 <c>BrushSize == 0</c>인
    /// 조각을 거절하고(<c>DrawHandler</c>·<c>DrawingBoard</c> 양쪽), 거절된 조각은 중계되지
    /// 않아 그 붓질이 남의 화면에 아예 나타나지 않습니다.
    /// </summary>
    private static ushort ToBrushSize(float widthUv) =>
        (ushort)Mathf.Clamp(Mathf.RoundToInt(widthUv * DrawPoint.NormalizedMaximum),
            1, ushort.MaxValue);

    private static float ToWidthUv(ushort brushSize) => brushSize / DrawPoint.NormalizedMaximum;

    /// <summary>수신 중인 남의 붓질 한 건입니다. End가 올 때까지 점을 모읍니다.</summary>
    private sealed class RemoteStroke
    {
        private readonly List<Vector2> _points = new List<Vector2>();

        public RemoteStroke(DrawStrokeChunkNotification first)
        {
            DrawerPlayerIdentifier = first.DrawerPlayerIdentifier;
            TargetPlayerIdentifier = first.TargetPlayerIdentifier;
            Color = first.Color;
            BrushSize = first.BrushSize;
        }

        public ulong DrawerPlayerIdentifier { get; }
        public ulong TargetPlayerIdentifier { get; }
        public uint Color { get; }
        public ushort BrushSize { get; }
        public IReadOnlyList<Vector2> Points => _points;

        /// <summary>마지막 조각이 온 뒤 흐른 시간입니다. <see cref="Tick"/>가 씁니다.</summary>
        public float Age { get; set; }

        public void Append(DrawStrokeChunkNotification message)
        {
            Age = 0f;
            for (int i = 0; i < message.Points.Count; i++)
            {
                _points.Add(new Vector2(message.Points[i].U, message.Points[i].V));
            }
        }
    }
}
