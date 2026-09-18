using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

public interface IRoomService : IDisposable
{
    RoomSnapshot Current { get; }
    event Action<RoomSnapshot, RoomChange> Changed;
    event Action<GameStartInfo> GameStarted;
    event Action<RoomExitedInfo> Exited;
    Task<RoomCommandResult> JoinAsync(ulong roomId, string password, TimeSpan timeout, CancellationToken cancellationToken = default);
    Task<RoomCommandResult> LeaveAsync(TimeSpan timeout, CancellationToken cancellationToken = default);
    Task<RoomCommandResult> SetReadyAsync(bool ready, TimeSpan timeout, CancellationToken cancellationToken = default);
    Task<RoomCommandResult> ChangeSkinAsync(uint skinId, TimeSpan timeout, CancellationToken cancellationToken = default);
    Task<RoomCommandResult> KickAsync(ulong playerId, TimeSpan timeout, CancellationToken cancellationToken = default);
    Task<RoomFindResult> FindRoomByCodeAsync(uint roomCode, TimeSpan timeout, CancellationToken cancellationToken = default);
    Task<RoomCommandResult> StartAsync(TimeSpan timeout, CancellationToken cancellationToken = default);
}

/// <summary>방 명령과 서버 권위 Push를 하나의 도메인 계약으로 제공하는 앱 수명 서비스입니다.</summary>
public sealed class RoomService : IRoomService
{
    private readonly INetworkClient _network;
    private readonly UserSessionManager _session;
    private readonly ILobbyService _lobby;
    private readonly CompositeSubscription _subscriptions = new CompositeSubscription();
    private readonly SemaphoreSlim _commands = new SemaphoreSlim(1, 1);
    private readonly Dictionary<ulong, bool> _pendingReadyStates = new Dictionary<ulong, bool>();
    private bool _disposed;

    public RoomService(INetworkClient network, UserSessionManager session,
        ILobbyService lobby = null)
    {
        _network = network ?? throw new ArgumentNullException(nameof(network));
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _subscriptions.Add(network.Messages.Subscribe<RoomJoinNotification>(OnPlayerJoined));
        _subscriptions.Add(network.Messages.Subscribe<RoomLeaveNotification>(OnPlayerLeft));
        _subscriptions.Add(network.Messages.Subscribe<RoomDeletedNotification>(OnRoomDeleted));
        _subscriptions.Add(network.Messages.Subscribe<GameReadyNotification>(OnReadyChanged));
        _subscriptions.Add(network.Messages.Subscribe<PlayerKickNotification>(OnPlayerKicked));
        _subscriptions.Add(network.Messages.Subscribe<GameStartNotification>(OnGameStarted));
        _subscriptions.Add(network.Messages.Subscribe<GameLoopEndNotification>(OnGameLoopEnded));
        _subscriptions.Add(network.Messages.Subscribe<HostChangedNotification>(OnHostChanged));
        _subscriptions.Add(network.Messages.Subscribe<PlayerSkinChangeNotification>(OnSkinChanged));
        network.StateChanged += OnNetworkStateChanged;
        if (lobby != null)
            lobby.RoomCreated += OnRoomCreated;
        _lobby = lobby;
    }

    public RoomSnapshot Current { get; private set; }
    public event Action<RoomSnapshot, RoomChange> Changed;
    public event Action<GameStartInfo> GameStarted;
    public event Action<RoomExitedInfo> Exited;

    public async Task<RoomCommandResult> JoinAsync(ulong roomId, string password, TimeSpan timeout, CancellationToken cancellationToken = default)
        => await JoinAsync(roomId, password, RoomCodes.Invalid, timeout, cancellationToken);

    /// <summary>목록 또는 코드 검색에서 확인한 6자리 코드를 함께 보관하며 입장합니다.</summary>
    public async Task<RoomCommandResult> JoinAsync(ulong roomId, string password, uint roomCode,
        TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        if (roomId == 0) throw new ArgumentOutOfRangeException(nameof(roomId));
        return await Serialized(async () =>
        {
            RoomJoinResponse response = await _network.RequestAsync<RoomJoinRequest, RoomJoinResponse>(
                new RoomJoinRequest(roomId, password ?? string.Empty), timeout, cancellationToken);
            if (response.Result == PacketResultCode.Success)
            {
                _pendingReadyStates.Clear();
                Current = Map(response, roomCode);
                Raise(Changed, Current, new RoomJoined());
            }
            return new RoomCommandResult(response.Result);
        }, cancellationToken);
    }

    public Task<RoomCommandResult> LeaveAsync(TimeSpan timeout, CancellationToken token = default) =>
        Request<RoomLeaveRequest, RoomLeaveResponse>(new RoomLeaveRequest(), timeout, token, r => r.Result,
            r => Exit(LeaveReasonCode.SelfLeave));
    public Task<RoomCommandResult> SetReadyAsync(bool ready, TimeSpan timeout, CancellationToken token = default) =>
        Request<GameReadyRequest, GameReadyResponse>(new GameReadyRequest(ready), timeout, token, r => r.Result,
            r => UpdatePlayer(_session.PlayerId,
                p => new RoomPlayer(
                    p.Id, p.EntityIdentifier, p.Nickname, r.IsReady, p.SkinId),
                new ReadyChanged(_session.PlayerId, r.IsReady)));
    public Task<RoomCommandResult> ChangeSkinAsync(uint skinId, TimeSpan timeout, CancellationToken token = default) =>
        Request<PlayerSkinChangeRequest, PlayerSkinChangeResponse>(new PlayerSkinChangeRequest(skinId), timeout, token, r => r.Result,
            r => UpdatePlayer(_session.PlayerId,
                p => new RoomPlayer(
                    p.Id, p.EntityIdentifier, p.Nickname, p.IsReady, r.SkinIdentifier),
                new SkinChanged(_session.PlayerId, r.SkinIdentifier)));
    /// <summary>
    /// 코드로 방을 찾습니다. 목록을 거르는 것과 달리 서버가 살아 있는 방 전체에서
    /// 찾으므로, 목록에 없는 방도 찾힙니다. 찾기만 하고 들어가지는 않습니다.
    /// </summary>
    public async Task<RoomFindResult> FindRoomByCodeAsync(
        uint roomCode, TimeSpan timeout, CancellationToken token = default)
    {
        ThrowIfDisposed();
        await _commands.WaitAsync(token);
        try
        {
            ThrowIfDisposed();
            RoomFindByCodeResponse response =
                await _network.RequestAsync<RoomFindByCodeRequest, RoomFindByCodeResponse>(
                    new RoomFindByCodeRequest(roomCode), timeout, token);
            return new RoomFindResult(response.Result, response.RoomIdentifier);
        }
        finally { _commands.Release(); }
    }

    public Task<RoomCommandResult> KickAsync(ulong playerId, TimeSpan timeout, CancellationToken token = default) =>
        Request<PlayerKickRequest, PlayerKickResponse>(new PlayerKickRequest(playerId), timeout, token, r => r.Result);
    public Task<RoomCommandResult> StartAsync(TimeSpan timeout, CancellationToken token = default) =>
        Request<GameStartRequest, GameStartResponse>(new GameStartRequest(), timeout, token, r => r.Result);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _network.StateChanged -= OnNetworkStateChanged;
        if (_lobby != null)
            _lobby.RoomCreated -= OnRoomCreated;
        _subscriptions.Dispose();
        _commands.Dispose();
        _pendingReadyStates.Clear();
        Current = null;
    }

    private async Task<RoomCommandResult> Request<TRequest, TResponse>(TRequest request, TimeSpan timeout,
        CancellationToken token, Func<TResponse, PacketResultCode> result,
        Action<TResponse> onSuccess = null)
        where TRequest : class, INetworkMessage where TResponse : class, INetworkMessage =>
        await Serialized(async () =>
        {
            TResponse response = await _network.RequestAsync<TRequest, TResponse>(request, timeout, token);
            PacketResultCode code = result(response);
            if (code == PacketResultCode.Success)
                onSuccess?.Invoke(response);
            return new RoomCommandResult(code);
        }, token);

    private async Task<RoomCommandResult> Serialized(Func<Task<RoomCommandResult>> action, CancellationToken token)
    {
        ThrowIfDisposed();
        await _commands.WaitAsync(token);
        try { ThrowIfDisposed(); return await action(); }
        finally { _commands.Release(); }
    }

    private void OnPlayerJoined(RoomJoinNotification m)
    {
        if (Current == null || m.PlayerIdentifier == 0 || m.EntityIdentifier == 0 ||
            Find(m.PlayerIdentifier) != null)
            return;
        bool isReady = m.IsReady;
        if (_pendingReadyStates.TryGetValue(m.PlayerIdentifier, out bool pendingReady))
        {
            isReady = pendingReady;
            _pendingReadyStates.Remove(m.PlayerIdentifier);
        }

        List<RoomPlayer> players = CopyPlayers();
        players.Add(new RoomPlayer(
            m.PlayerIdentifier, m.EntityIdentifier, m.Nickname, isReady, m.SkinIdentifier));
        Replace(players: players); Raise(Changed, Current, new PlayerJoined(m.PlayerIdentifier));
    }
    private void OnRoomCreated(CreatedRoomInfo info)
    {
        if (info == null || info.RoomId == 0 || info.HostPlayerId == 0 ||
            info.HostEntityIdentifier == 0)
            return;
        _pendingReadyStates.Clear();
        List<RoomPlayer> players = new List<RoomPlayer>
        {
            new RoomPlayer(
                info.HostPlayerId, info.HostEntityIdentifier, info.HostNickname, false, 0)
        };
        Current = new RoomSnapshot(info.RoomId, info.HostPlayerId,
            info.MaximumPlayers, RoomState.Waiting, info.MaxDay,
            info.IsPrivate, info.Title, players.AsReadOnly(), info.RoomCode);
        Raise(Changed, Current, new RoomCreated());
    }
    private void OnPlayerLeft(RoomLeaveNotification m) { if (Current == null) return; if (_session.IsMe(m.PlayerIdentifier)) { Exit(m.ReasonCode); return; } Remove(m.PlayerIdentifier, m.ReasonCode); }
    private void OnRoomDeleted(RoomDeletedNotification m) { if (Current != null && Current.RoomId == m.RoomIdentifier) Exit(m.ReasonCode); }
    private void OnReadyChanged(GameReadyNotification m)
    {
        if (Current == null || m.PlayerIdentifier == 0) return;

        // 참가와 준비 요청은 서로 다른 클라이언트에서 시작되므로 해당 TCP 전송이 매우
        // 가까우면 준비 알림이 참가 알림보다 먼저 Pump될 수 있습니다. 아직 명단에 없는
        // 플레이어의 값을 버리지 않고 참가 알림에 합쳐 상대 화면도 확정 상태로 만듭니다.
        if (Find(m.PlayerIdentifier) == null)
        {
            _pendingReadyStates[m.PlayerIdentifier] = m.IsReady;
            return;
        }

        _pendingReadyStates.Remove(m.PlayerIdentifier);
        UpdatePlayer(m.PlayerIdentifier,
            p => new RoomPlayer(
                p.Id, p.EntityIdentifier, p.Nickname, m.IsReady, p.SkinId),
            new ReadyChanged(m.PlayerIdentifier, m.IsReady));
    }
    private void OnSkinChanged(PlayerSkinChangeNotification m) { UpdatePlayer(m.PlayerIdentifier, p => new RoomPlayer(p.Id, p.EntityIdentifier, p.Nickname, p.IsReady, m.SkinIdentifier), new SkinChanged(m.PlayerIdentifier, m.SkinIdentifier)); }
    private void OnHostChanged(HostChangedNotification m) { if (Current == null || Find(m.NewHostPlayerIdentifier) == null) return; Replace(hostId: m.NewHostPlayerIdentifier); Raise(Changed, Current, new HostChanged(m.NewHostPlayerIdentifier)); }
    private void OnPlayerKicked(PlayerKickNotification m)
    {
        if (Current == null) return;
        if (_session.IsMe(m.TargetPlayerIdentifier)) { Exit(m.ReasonCode); return; }

        Remove(m.TargetPlayerIdentifier, m.ReasonCode);
        if (Current == null || Current.HostPlayerId == m.HostPlayerIdentifier ||
            Find(m.HostPlayerIdentifier) == null) return;

        Replace(hostId: m.HostPlayerIdentifier);
        Raise(Changed, Current, new HostChanged(m.HostPlayerIdentifier));
    }
    private void OnGameStarted(GameStartNotification m)
    {
        if (Current == null) return;
        if (Current.State != RoomState.Loading)
        {
            RoomState previous = Current.State;
            Replace(state: RoomState.Loading);
            Raise(Changed, Current, new RoomStateChanged(previous, RoomState.Loading));
        }
        Raise(GameStarted, new GameStartInfo(m.StartServerTick, m.RandomSeed, m.SceneIdentifier));
    }
    /// <summary>
    /// 한 판이 끝나면 방은 다시 대기 상태입니다.
    /// </summary>
    /// <remarks>
    /// <see cref="OnGameStarted"/>가 <see cref="RoomState.Waiting"/>을
    /// <see cref="RoomState.Loading"/>으로 바꾸는데 되돌리는 자리가 없어서, 대기방으로
    /// 돌아와도 상태가 Loading 으로 남고 "게임 시작" 버튼이 계속 비활성화됐습니다
    /// (UI_WaitingRoom 이 State == Waiting 일 때만 버튼을 켭니다).
    ///
    /// 바꾸는 쪽과 되돌리는 쪽을 <b>같은 서비스에 나란히</b> 둡니다 — 떨어뜨려 놓으면
    /// 한쪽만 고쳐질 자리가 됩니다.
    /// </remarks>
    private void OnGameLoopEnded(GameLoopEndNotification m)
    {
        if (Current == null || Current.State == RoomState.Waiting) return;

        RoomState previous = Current.State;
        var players = new List<RoomPlayer>(Current.Players.Count);
        foreach (RoomPlayer player in Current.Players)
            players.Add(new RoomPlayer(player.Id, player.EntityIdentifier,
                player.Nickname, false, player.SkinId));
        _pendingReadyStates.Clear();
        Replace(players: players, state: RoomState.Waiting);
        Raise(Changed, Current, new RoomStateChanged(previous, RoomState.Waiting));
    }

    private void OnNetworkStateChanged(NetworkConnectionState state) { if (Current != null && (state == NetworkConnectionState.Disconnected || state == NetworkConnectionState.Faulted)) Exit(LeaveReasonCode.Disconnected); }

    private void Remove(ulong id, LeaveReasonCode reason) { _pendingReadyStates.Remove(id); if (Find(id) == null) return; List<RoomPlayer> players = CopyPlayers(); players.RemoveAll(p => p.Id == id); Replace(players: players); Raise(Changed, Current, new PlayerLeft(id, reason)); }
    private void UpdatePlayer(ulong id, Func<RoomPlayer, RoomPlayer> update, RoomChange change) { RoomPlayer old = Find(id); if (old == null) return; List<RoomPlayer> players = CopyPlayers(); int index = players.FindIndex(p => p.Id == id); players[index] = update(old); Replace(players: players); Raise(Changed, Current, change); }
    private RoomPlayer Find(ulong id) { if (Current == null) return null; for (int i = 0; i < Current.Players.Count; i++) if (Current.Players[i].Id == id) return Current.Players[i]; return null; }
    private List<RoomPlayer> CopyPlayers() => new List<RoomPlayer>(Current.Players);
    private void Replace(List<RoomPlayer> players = null, ulong? hostId = null,
        RoomState? state = null) { RoomSnapshot c = Current; Current = new RoomSnapshot(c.RoomId, hostId ?? c.HostPlayerId, c.MaximumPlayers, state ?? c.State, c.MaxDay, c.IsPrivate, c.Title, (players ?? CopyPlayers()).AsReadOnly(), c.RoomCode); }
    /// <summary>
    /// 방을 잃습니다. 서버가 "너는 나갔다"고 했거나, 방이 없어졌거나, 연결이 끊겼을 때입니다.
    /// </summary>
    /// <remarks>
    /// <b>반드시 남깁니다.</b> 예전에는 아무 기록 없이 <c>Current</c> 만 지웠습니다.
    /// 그러면 방이 사라진 뒤 대기방이 "대기방 정보 없음"만 띄우는데, 셋 중 어느
    /// 이유였는지 알 길이 없어 매번 처음부터 뒤져야 했습니다. 이유 코드만 있으면
    /// 퇴장·강퇴·연결 끊김·방 삭제가 바로 갈립니다.
    /// </remarks>
    private void Exit(LeaveReasonCode reason)
    {
        if (Current == null) return;

        LogPrinter.LogWarning($"[Room] 방을 벗어났습니다 — roomId={Current.RoomId} reason={reason}");
        _pendingReadyStates.Clear();
        Current = null;
        Raise(Exited, new RoomExitedInfo(reason));
    }
    private static RoomSnapshot Map(RoomJoinResponse r, uint roomCode) { List<RoomPlayer> players = new List<RoomPlayer>(); if (r.Players != null) foreach (PlayerSummary p in r.Players) players.Add(new RoomPlayer(p.PlayerIdentifier, p.EntityIdentifier, p.Nickname, p.IsReady, p.SkinIdentifier)); return new RoomSnapshot(r.RoomIdentifier, r.HostPlayerIdentifier, r.MaximumPlayers, r.State, r.MaxDay, r.IsPrivateRoom, r.RoomTitle, players.AsReadOnly(), roomCode); }
    private void ThrowIfDisposed() { if (_disposed) throw new ObjectDisposedException(nameof(RoomService)); }
    private static void Raise<T>(Action<T> handlers, T value) { if (handlers == null) return; foreach (Action<T> handler in handlers.GetInvocationList()) try { handler(value); } catch (Exception e) { LogPrinter.LogException(e); } }
    private static void Raise<T1, T2>(Action<T1, T2> handlers, T1 a, T2 b) { if (handlers == null) return; foreach (Action<T1, T2> handler in handlers.GetInvocationList()) try { handler(a, b); } catch (Exception e) { LogPrinter.LogException(e); } }
}
