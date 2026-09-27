using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

public enum GameLoopClientStatus
{
    Idle,
    Running,
    Transition,
    Finished,
}

public enum GameLoopChangeKind
{
    LoopStarted,
    LoopEnded,
    RoundStarted,
    RoundEnded,
    PhaseStarted,
    PhaseEnded,
    TransitionChanged,
    TransitionReadyChanged,
    Reset,
    FinalScoresChanged,
}

/// <summary>서버 GameLoop의 현재 상태를 씬과 무관하게 보존한 읽기 전용 값입니다.</summary>
public sealed class GameLoopSnapshot
{
    internal GameLoopSnapshot(
        uint gameLoopId, uint revision, GameLoopClientStatus status,
        byte currentRound, byte totalRounds, ServerGameLoopPhase phase,
        bool hasStartedPhase, uint phaseStartServerTimeMs, uint phaseEndServerTimeMs,
        uint transitionId, ServerGameLoopPhase nextPhase,
        GameLoopTransitionStep transitionStep, byte readyPlayerCount,
        float displaySecondsRemaining, GameLoopEndReason? endReason)
    {
        GameLoopId = gameLoopId;
        Revision = revision;
        Status = status;
        CurrentRound = currentRound;
        TotalRounds = totalRounds;
        Phase = phase;
        HasStartedPhase = hasStartedPhase;
        PhaseStartServerTimeMs = phaseStartServerTimeMs;
        PhaseEndServerTimeMs = phaseEndServerTimeMs;
        TransitionId = transitionId;
        NextPhase = nextPhase;
        TransitionStep = transitionStep;
        ReadyPlayerCount = readyPlayerCount;
        DisplaySecondsRemaining = displaySecondsRemaining;
        EndReason = endReason;
    }

    public uint GameLoopId { get; }
    public uint Revision { get; }
    public GameLoopClientStatus Status { get; }
    public byte CurrentRound { get; }
    public byte TotalRounds { get; }
    public ServerGameLoopPhase Phase { get; }
    /// <summary>2904를 실제로 관측했는지입니다. 2900만 받은 상태를 PhaseStart로 오인하지 않습니다.</summary>
    public bool HasStartedPhase { get; }
    public uint PhaseStartServerTimeMs { get; }
    public uint PhaseEndServerTimeMs { get; }
    public uint TransitionId { get; }
    public ServerGameLoopPhase NextPhase { get; }
    public GameLoopTransitionStep TransitionStep { get; }
    public byte ReadyPlayerCount { get; }
    public float DisplaySecondsRemaining { get; }
    public GameLoopEndReason? EndReason { get; }
}

public sealed class GameLoopChange
{
    public GameLoopChange(GameLoopChangeKind kind, GameLoopSnapshot snapshot)
    {
        Kind = kind;
        Snapshot = snapshot ?? throw new ArgumentNullException(nameof(snapshot));
    }

    public GameLoopChangeKind Kind { get; }
    public GameLoopSnapshot Snapshot { get; }
}

public interface IGameLoopClientService : IDisposable
{
    bool HasState { get; }
    GameLoopSnapshot Current { get; }
    ServerFinalScoreSnapshot FinalScores { get; }

    /// <summary>
    /// 서버가 고정한 데스매치 참가자입니다. 동점이 아니면 비어 있습니다.
    /// </summary>
    /// <remarks>
    /// <see cref="FinalScores"/>와 달리 <b>확정 전(Status=1·2)에도 채워집니다.</b>
    /// 결투장을 열려면 누가 싸우는지를 확정보다 먼저 알아야 하기 때문입니다.
    /// </remarks>
    IReadOnlyList<ulong> DeathmatchPlayers { get; }

    /// <summary>결투가 끝난 순서를 서버에 제출합니다(2303). 현재 호스트만 부릅니다.</summary>
    ValueTask SubmitDeathmatchResultAsync(
        IReadOnlyList<ulong> orderedPlayers, CancellationToken cancellationToken = default);

    event Action<GameLoopChange> Changed;
    ValueTask MarkTransitionReadyAsync(
        uint transitionId, CancellationToken cancellationToken = default);
    void Reset();
}

/// <summary>
/// 2900~2908을 앱 수명 동안 소비합니다. Unity 씬 오브젝트를 만지지 않고 서버 상태와
/// 중복 키만 보존하므로, 인게임 씬보다 패킷이 먼저 도착해도 상태를 잃지 않습니다.
/// </summary>
public sealed class GameLoopClientService : IGameLoopClientService
{
    private const int ReadyAttemptCount = 3;
    private static readonly TimeSpan ReadyRetryDelay = TimeSpan.FromSeconds(1);

    private readonly INetworkClient _network;
    private readonly IRoomService _room;
    private readonly UserSessionManager _session;
    private readonly Func<double> _monotonicSeconds;
    private readonly Action<string> _warning;
    private readonly CompositeSubscription _subscriptions = new CompositeSubscription();
    private readonly HashSet<string> _applied = new HashSet<string>(StringComparer.Ordinal);

    private bool _disposed;
    private uint _gameLoopId;
    private uint _revision;
    private bool _hasRevision;
    private GameLoopClientStatus _status;
    private byte _currentRound;
    private byte _totalRounds;
    private ServerGameLoopPhase _phase;
    private bool _hasStartedPhase;
    private uint _phaseStartServerTimeMs;
    private uint _phaseEndServerTimeMs;
    private double _localDeadline;
    private uint _transitionId;
    private ServerGameLoopPhase _nextPhase;
    private GameLoopTransitionStep _transitionStep;
    private byte _readyPlayerCount;
    private GameLoopEndReason? _endReason;
    private bool _localReadyAcknowledged;
    private CancellationTokenSource _readyRetryCts;
    private Task _readyTask;
    private uint _readyTaskTransitionId;

    public GameLoopClientService(
        INetworkClient network,
        IRoomService room,
        UserSessionManager session,
        Func<double> monotonicSeconds = null,
        Action<string> warning = null)
    {
        _network = network ?? throw new ArgumentNullException(nameof(network));
        _room = room ?? throw new ArgumentNullException(nameof(room));
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _monotonicSeconds = monotonicSeconds ??
            (() => UnityEngine.Time.realtimeSinceStartupAsDouble);
        _warning = warning ?? LogPrinter.LogWarning;

        _subscriptions.Add(network.Messages.Subscribe<GameLoopStartNotification>(OnLoopStarted));
        _subscriptions.Add(network.Messages.Subscribe<GameLoopEndNotification>(OnLoopEnded));
        _subscriptions.Add(network.Messages.Subscribe<GameRoundStartNotification>(OnRoundStarted));
        _subscriptions.Add(network.Messages.Subscribe<GameRoundEndNotification>(OnRoundEnded));
        _subscriptions.Add(network.Messages.Subscribe<GamePhaseStartNotification>(OnPhaseStarted));
        _subscriptions.Add(network.Messages.Subscribe<GamePhaseEndNotification>(OnPhaseEnded));
        _subscriptions.Add(network.Messages.Subscribe<GamePhaseTransitionNotification>(OnTransition));
        _subscriptions.Add(network.Messages.Subscribe<GamePhaseTransitionReadyNotification>(OnReadyChanged));
        _subscriptions.Add(network.Messages.Subscribe<MatchRankingNotification>(OnMatchRanking));
        network.StateChanged += OnNetworkStateChanged;
        room.Exited += OnRoomExited;
        room.GameStarted += OnRoomGameStarted;
    }

    public ServerFinalScoreSnapshot FinalScores { get; private set; }

    public IReadOnlyList<ulong> DeathmatchPlayers { get; private set; } = Array.Empty<ulong>();

    private void OnMatchRanking(MatchRankingNotification message)
    {
        if (_disposed || !HasState || message.GameLoopId != _gameLoopId) return;

        // 명단은 Status 와 무관하게 보관합니다. 결투장을 열려면 누가 싸우는지를
        // 확정(Status=3)보다 먼저 알아야 합니다.
        if (message.DeathmatchPlayers.Count > 0)
            DeathmatchPlayers = new List<ulong>(message.DeathmatchPlayers).AsReadOnly();

        // 성적표는 Final(3)만 받습니다. 1은 "동점이라 아직 못 정했다", 2는 "데스매치
        // 진행 중"이라 우승자를 표시해서는 안 되는 상태입니다.
        if (message.Status != MatchRankingStatus.Final || FinalScores != null) return;
        FinalScores = new ServerFinalScoreSnapshot(
            message.GameLoopId, message.Entries, message.DeathmatchPlayers);
        Raise(GameLoopChangeKind.FinalScoresChanged);
    }

    /// <summary>
    /// 결투 결과를 제출합니다. 서버는 이것을 받아야만 판을 닫습니다.
    /// </summary>
    /// <remarks>
    /// <b>재시도하지 않습니다.</b> 서버가 거절하는 경우는 명단 불일치·조기 제출·이전
    /// 판처럼 다시 보내도 같은 결과인 것들입니다. 같은 순서를 두 번 보내면 두 번째는
    /// "종료 후 재제출"로 거절되고 로그만 늘어납니다.
    /// </remarks>
    public async ValueTask SubmitDeathmatchResultAsync(
        IReadOnlyList<ulong> orderedPlayers, CancellationToken cancellationToken = default)
    {
        if (_disposed || !HasState) return;
        if (orderedPlayers == null || orderedPlayers.Count < 2)
        {
            _warning("[GameLoop] 결투 결과에 참가자가 부족합니다. 제출하지 않습니다.");
            return;
        }

        try
        {
            await _network.SendAsync(
                new DeathmatchResultRequest(_gameLoopId, orderedPlayers), cancellationToken);
        }
        catch (Exception exception)
        {
            // 여기서 실패하면 서버는 계속 기다립니다 — 판이 멈춘 채로 남습니다.
            _warning("[GameLoop] 결투 결과 제출에 실패했습니다: " + exception.Message);
        }
    }

    public bool HasState => _gameLoopId != 0 && _status != GameLoopClientStatus.Idle;

    public GameLoopSnapshot Current
    {
        get
        {
            float remaining = 0f;
            if (_status == GameLoopClientStatus.Running && _hasStartedPhase)
                remaining = (float)Math.Max(0d, _localDeadline - _monotonicSeconds());

            return new GameLoopSnapshot(
                _gameLoopId, _revision, _status, _currentRound, _totalRounds,
                _phase, _hasStartedPhase, _phaseStartServerTimeMs,
                _phaseEndServerTimeMs, _transitionId, _nextPhase,
                _transitionStep, _readyPlayerCount, remaining, _endReason);
        }
    }

    public event Action<GameLoopChange> Changed;

    public ValueTask MarkTransitionReadyAsync(
        uint transitionId, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        if (!HasState || _status != GameLoopClientStatus.Transition ||
            transitionId == 0 || transitionId != _transitionId)
            throw new InvalidOperationException("현재 활성 Transition과 일치하지 않습니다.");

        if (_localReadyAcknowledged)
            return default;
        if (_readyTask != null && !_readyTask.IsCompleted &&
            _readyTaskTransitionId == transitionId)
            return new ValueTask(_readyTask);

        CancelReadyRetry();
        _readyRetryCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _readyTaskTransitionId = transitionId;
        _readyTask = SendReadyWithRetryAsync(
            _gameLoopId, transitionId, _revision, _readyRetryCts.Token);
        return new ValueTask(_readyTask);
    }

    public void Reset()
    {
        if (_disposed) return;
        bool hadState = HasState;
        ResetState();
        if (hadState) Raise(GameLoopChangeKind.Reset);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _network.StateChanged -= OnNetworkStateChanged;
        _room.Exited -= OnRoomExited;
        _room.GameStarted -= OnRoomGameStarted;
        _subscriptions.Dispose();
        CancelReadyRetry();
        _applied.Clear();
    }

    private void OnLoopStarted(GameLoopStartNotification message)
    {
        if (message == null || message.GameLoopId == 0 || !ValidRounds(
                message.CurrentRound, message.TotalRounds))
        {
            Warn("잘못된 GameLoopStart를 무시합니다.");
            return;
        }

        string key = $"{message.GameLoopId}:2900";
        if (_gameLoopId == message.GameLoopId && _applied.Contains(key)) return;

        ResetState();
        _gameLoopId = message.GameLoopId;
        _revision = message.Revision;
        _hasRevision = true;
        _status = GameLoopClientStatus.Running;
        _currentRound = message.CurrentRound;
        _totalRounds = message.TotalRounds;
        _phase = message.Phase;
        _phaseStartServerTimeMs = message.PhaseStartServerTimeMs;
        _phaseEndServerTimeMs = message.PhaseEndServerTimeMs;
        _applied.Add(key);
        Raise(GameLoopChangeKind.LoopStarted);
    }

    private void OnRoundStarted(GameRoundStartNotification message)
    {
        if (!Accept(message?.GameLoopId ?? 0, message?.Revision ?? 0) ||
            !ValidRounds(message.CurrentRound, message.TotalRounds)) return;
        string key = $"{message.GameLoopId}:{message.Revision}:2902:{message.CurrentRound}";
        if (!_applied.Add(key)) return;
        AdvanceRevision(message.Revision);
        _currentRound = message.CurrentRound;
        _totalRounds = message.TotalRounds;
        Raise(GameLoopChangeKind.RoundStarted);
    }

    private void OnPhaseStarted(GamePhaseStartNotification message)
    {
        if (!Accept(message?.GameLoopId ?? 0, message?.Revision ?? 0) ||
            !ValidRound(message.CurrentRound)) return;
        string key = $"{message.GameLoopId}:{message.Revision}:2904:{message.CurrentRound}:{(byte)message.Phase}";
        if (!_applied.Add(key)) return;
		LogPrinter.Log(LogTag.GameLoop, $"[GameLoop][2904] PhaseStart loop={message.GameLoopId} revision={message.Revision} phase={message.Phase} round={message.CurrentRound} startMs={message.PhaseStartServerTimeMs} endMs={message.PhaseEndServerTimeMs}");

        AdvanceRevision(message.Revision);
        CancelReadyRetry();
        _status = GameLoopClientStatus.Running;
        _currentRound = message.CurrentRound;
        _phase = message.Phase;
        _hasStartedPhase = true;
        _phaseStartServerTimeMs = message.PhaseStartServerTimeMs;
        _phaseEndServerTimeMs = message.PhaseEndServerTimeMs;
        uint durationMs = unchecked(message.PhaseEndServerTimeMs - message.PhaseStartServerTimeMs);
        if (durationMs > int.MaxValue)
        {
            Warn("GameLoop Phase 길이가 허용 범위를 넘었습니다.");
            durationMs = 0;
        }
        _localDeadline = _monotonicSeconds() + durationMs / 1000d;
        ClearTransition();
        Raise(GameLoopChangeKind.PhaseStarted);
    }

    private void OnPhaseEnded(GamePhaseEndNotification message)
    {
        if (!Accept(message?.GameLoopId ?? 0, message?.Revision ?? 0) ||
            !ValidRound(message.CurrentRound)) return;
        if (_hasStartedPhase && (message.CurrentRound != _currentRound || message.Phase != _phase))
        {
            Warn("현재 Phase와 일치하지 않는 GamePhaseEnd를 무시합니다.");
            return;
        }
        string key = $"{message.GameLoopId}:{message.Revision}:2905:{message.CurrentRound}:{(byte)message.Phase}";
        if (!_applied.Add(key)) return;
		LogPrinter.Log(LogTag.GameLoop, $"[GameLoop][2905] PhaseEnd loop={message.GameLoopId} revision={message.Revision} phase={message.Phase} round={message.CurrentRound} endMs={message.PhaseEndServerTimeMs} reason={message.Reason}");
        AdvanceRevision(message.Revision);
        _status = GameLoopClientStatus.Transition;
        _localDeadline = _monotonicSeconds();
        Raise(GameLoopChangeKind.PhaseEnded);
    }

    private void OnTransition(GamePhaseTransitionNotification message)
    {
        if (!Accept(message?.GameLoopId ?? 0, message?.Revision ?? 0) ||
            message.TransitionId == 0 || !ValidRound(message.CurrentRound) ||
            !IsAllowedTransition(message.EndingPhase, message.NextPhase))
        {
            Warn("잘못된 GamePhaseTransition을 무시합니다.");
            return;
        }
        string key = $"{message.GameLoopId}:{message.Revision}:2906:{message.TransitionId}:{(byte)message.Step}";
        if (!_applied.Add(key)) return;
		LogPrinter.Log(LogTag.GameLoop, $"[GameLoop][2906] Transition loop={message.GameLoopId} revision={message.Revision} ending={message.EndingPhase} next={message.NextPhase} transition={message.TransitionId} step={message.Step}");
        AdvanceRevision(message.Revision);
        bool isNewTransition = _transitionId != message.TransitionId;
        if (isNewTransition) CancelReadyRetry();
        _status = GameLoopClientStatus.Transition;
        _currentRound = message.CurrentRound;
        _phase = message.EndingPhase;
        _transitionId = message.TransitionId;
        _nextPhase = message.NextPhase;
        _transitionStep = message.Step;
        if (isNewTransition)
        {
            _readyPlayerCount = 0;
            _localReadyAcknowledged = false;
        }
        Raise(GameLoopChangeKind.TransitionChanged);
    }

    private void OnReadyChanged(GamePhaseTransitionReadyNotification message)
    {
        if (!Accept(message?.GameLoopId ?? 0, message?.Revision ?? 0) ||
            message.TransitionId == 0 || message.TransitionId != _transitionId) return;
        AdvanceRevision(message.Revision);
		LogPrinter.Log(LogTag.GameLoop, $"[GameLoop][2908] TransitionReady loop={message.GameLoopId} revision={message.Revision} transition={message.TransitionId} player={message.PlayerIdentifier} ready={message.ReadyPlayerCount}");
        _readyPlayerCount = message.ReadyPlayerCount;
        int players = _room.Current?.Players?.Count ?? 0;
        if (players > 0 && _readyPlayerCount > players)
            Warn($"Transition ready 수({_readyPlayerCount})가 방 인원({players})보다 큽니다.");
        if (_session.IsMe(message.PlayerIdentifier))
        {
            _localReadyAcknowledged = true;
            CancelReadyRetry();
        }
        Raise(GameLoopChangeKind.TransitionReadyChanged);
    }

    private void OnRoundEnded(GameRoundEndNotification message)
    {
        if (!Accept(message?.GameLoopId ?? 0, message?.Revision ?? 0) ||
            !ValidRounds(message.EndedRound, message.TotalRounds)) return;
        string key = $"{message.GameLoopId}:{message.Revision}:2903:{message.EndedRound}";
        if (!_applied.Add(key)) return;
        AdvanceRevision(message.Revision);
        _currentRound = message.EndedRound;
        _totalRounds = message.TotalRounds;
        Raise(GameLoopChangeKind.RoundEnded);
    }

    private void OnLoopEnded(GameLoopEndNotification message)
    {
        if (!Accept(message?.GameLoopId ?? 0, message?.Revision ?? 0)) return;
        string key = $"{message.GameLoopId}:{message.Revision}:2901";
        if (!_applied.Add(key)) return;
        LogPrinter.Log(LogTag.GameLoop, $"[GameLoop][2901] LoopEnd loop={message.GameLoopId} revision={message.Revision} round={message.CompletedRounds} reason={message.Reason}");
        AdvanceRevision(message.Revision);
        CancelReadyRetry();
        _status = GameLoopClientStatus.Finished;
        _endReason = message.Reason;
        _currentRound = message.CompletedRounds;
        _localDeadline = _monotonicSeconds();
        Raise(GameLoopChangeKind.LoopEnded);
    }

    private async Task SendReadyWithRetryAsync(
        uint gameLoopId, uint transitionId, uint revision, CancellationToken token)
    {
        Exception lastError = null;
        for (int attempt = 1; attempt <= ReadyAttemptCount; attempt++)
        {
            token.ThrowIfCancellationRequested();
            if (_gameLoopId != gameLoopId || _transitionId != transitionId ||
                _status != GameLoopClientStatus.Transition || _localReadyAcknowledged)
                return;
            try
            {
                await _network.SendAsync(new GamePhaseTransitionReadyRequest(
                    gameLoopId, transitionId, revision, true), token);
                lastError = null;
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                lastError = exception;
            }

            if (attempt < ReadyAttemptCount)
            {
                try { await Task.Delay(ReadyRetryDelay, token); }
                catch (OperationCanceledException) { return; }
            }
        }

        if (!_localReadyAcknowledged)
            Warn(lastError == null
                ? $"Transition {transitionId} Ready ACK를 받지 못했습니다."
                : $"Transition {transitionId} Ready 전송에 실패했습니다: {lastError.Message}");
    }

    private bool Accept(uint gameLoopId, uint revision)
    {
        if (_gameLoopId == 0 || gameLoopId == 0 || gameLoopId != _gameLoopId)
        {
            Warn($"활성 GameLoop({_gameLoopId})와 다른 이벤트({gameLoopId})를 무시합니다.");
            return false;
        }
        if (_hasRevision && IsOlder(revision, _revision))
        {
            Warn($"오래된 GameLoop revision {revision}을 무시합니다(현재 {_revision}).");
            return false;
        }
        return true;
    }

    private bool ValidRound(byte round) =>
        _totalRounds > 0 && round >= 1 && round <= _totalRounds;

    private static bool ValidRounds(byte round, byte total) =>
        (total == 1 || total == 3 || total == 5) && round >= 1 && round <= total;

    private static bool IsAllowedTransition(
        ServerGameLoopPhase from, ServerGameLoopPhase to) =>
        (from == ServerGameLoopPhase.Daytime && to == ServerGameLoopPhase.Night) ||
        (from == ServerGameLoopPhase.Night && to == ServerGameLoopPhase.Dawn) ||
        (from == ServerGameLoopPhase.Dawn && to == ServerGameLoopPhase.EvaluationResult) ||
        (from == ServerGameLoopPhase.EvaluationResult &&
         (to == ServerGameLoopPhase.Daytime || to == ServerGameLoopPhase.Deathmatch));

    internal static bool IsNewer(uint incoming, uint current) =>
        unchecked((int)(incoming - current)) > 0;

    internal static bool IsOlder(uint incoming, uint current) =>
        unchecked((int)(incoming - current)) < 0;

    private void AdvanceRevision(uint revision)
    {
        if (!_hasRevision || IsNewer(revision, _revision)) _revision = revision;
        _hasRevision = true;
    }

    private void ClearTransition()
    {
        _transitionId = 0;
        _nextPhase = default;
        _transitionStep = GameLoopTransitionStep.None;
        _readyPlayerCount = 0;
        _localReadyAcknowledged = false;
    }

    private void ResetState()
    {
        CancelReadyRetry();
        FinalScores = null;
        _gameLoopId = 0;
        _revision = 0;
        _hasRevision = false;
        _status = GameLoopClientStatus.Idle;
        _currentRound = 0;
        _totalRounds = 0;
        _phase = default;
        _hasStartedPhase = false;
        _phaseStartServerTimeMs = 0;
        _phaseEndServerTimeMs = 0;
        _localDeadline = 0;
        _endReason = null;
        ClearTransition();
        _applied.Clear();
    }

    private void CancelReadyRetry()
    {
        if (_readyRetryCts == null) return;
        _readyRetryCts.Cancel();
        _readyRetryCts.Dispose();
        _readyRetryCts = null;
        _readyTask = null;
        _readyTaskTransitionId = 0;
    }

    private void OnNetworkStateChanged(NetworkConnectionState state)
    {
        if (state == NetworkConnectionState.Disconnected ||
            state == NetworkConnectionState.Faulted) Reset();
    }

    private void OnRoomExited(RoomExitedInfo _) => Reset();
    /// <summary>
    /// 새 경기가 시작되면 이전 경기의 상태를 버립니다.
    /// </summary>
    /// <remarks>
    /// 이것이 없으면 두 번째 InGameScene 이 새 GameLoopStart 보다 먼저 <b>이전 경기의
    /// Finished 스냅샷을 재생해</b> 곧장 엔딩으로 되돌아갑니다. 그 뒤로는 호스트
    /// 시뮬레이션이 없어 서버가 두 번째 경기를 HostStalled 로 끝냅니다.
    ///
    /// 대기실의 씬 전환 구독자보다 앱 서비스가 먼저 구독하므로, 새 씬이 올라오기 전에
    /// 정리가 끝납니다.
    /// </remarks>
    private void OnRoomGameStarted(GameStartInfo _) => Reset();

    private void Warn(string message) => _warning?.Invoke("[GameLoop] " + message);

    private void Raise(GameLoopChangeKind kind)
    {
        Action<GameLoopChange> handlers = Changed;
        if (handlers == null) return;
        GameLoopChange change = new GameLoopChange(kind, Current);
        foreach (Action<GameLoopChange> handler in handlers.GetInvocationList())
        {
            try { handler(change); }
            catch (Exception exception) { LogPrinter.LogException(exception); }
        }
    }

    private void ThrowIfDisposed()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(GameLoopClientService));
    }
}
