using System;

public enum ServerGameLoopPhase : byte
{
    Daytime = 0,
    Night = 1,
    Dawn = 2,
    EvaluationResult = 3,

    /// <summary>
    /// 최상위 동점을 결투로 가리는 페이즈입니다.
    /// </summary>
    /// <remarks>
    /// <b>이 페이즈에는 타이머가 없습니다.</b> 서버는 호스트가 2303으로 순서를 제출할
    /// 때까지 무기한 기다립니다(<c>GameLoopService::StartPhase(Deathmatch)</c> 뒤에
    /// <c>SchedulePhaseEnd</c>가 없습니다). 클라이언트가 결투를 끝내고 제출하지 않으면
    /// 판이 그 자리에서 멈춥니다 — 실제로 그렇게 멈춰 있었습니다.
    /// </remarks>
    Deathmatch = 4
}

public enum GameLoopPhaseEndReason : byte
{
    TimerExpired = 0,
    AllPlayersReady = 1,
    DebugSkip = 2,
    MatchAborted = 3
}

public enum GameLoopEndReason : byte
{
    Completed = 0,
    HostLeft = 1,
    HostStalled = 2,
    ServerError = 3,
    Aborted = 4
}

public enum GameLoopTransitionStep : byte
{
    None = 0,
    ClosingInput = 1,
    FlushingDrawing = 2,
    SealingCanvas = 3,
    MovingHome = 4,
    WaitingClients = 5,
    Completed = 6
}

public sealed class GameLoopStartNotification : INetworkMessage
{
    public GameLoopStartNotification(uint gameLoopId, uint revision, byte totalRounds,
        byte currentRound, ServerGameLoopPhase phase, uint phaseStartServerTimeMs,
        uint phaseEndServerTimeMs)
    {
        GameLoopId = gameLoopId; Revision = revision; TotalRounds = totalRounds;
        CurrentRound = currentRound; Phase = phase;
        PhaseStartServerTimeMs = phaseStartServerTimeMs;
        PhaseEndServerTimeMs = phaseEndServerTimeMs;
    }
    public uint GameLoopId { get; }
    public uint Revision { get; }
    public byte TotalRounds { get; }
    public byte CurrentRound { get; }
    public ServerGameLoopPhase Phase { get; }
    public uint PhaseStartServerTimeMs { get; }
    public uint PhaseEndServerTimeMs { get; }
}

public sealed class GameLoopEndNotification : INetworkMessage
{
    public GameLoopEndNotification(uint gameLoopId, uint revision, GameLoopEndReason reason,
        byte completedRounds, uint endServerTimeMs)
    { GameLoopId = gameLoopId; Revision = revision; Reason = reason; CompletedRounds = completedRounds; EndServerTimeMs = endServerTimeMs; }
    public uint GameLoopId { get; }
    public uint Revision { get; }
    public GameLoopEndReason Reason { get; }
    public byte CompletedRounds { get; }
    public uint EndServerTimeMs { get; }
}

public sealed class GameRoundStartNotification : INetworkMessage
{
    public GameRoundStartNotification(uint gameLoopId, uint revision, byte currentRound, byte totalRounds, uint roundStartServerTimeMs)
    { GameLoopId = gameLoopId; Revision = revision; CurrentRound = currentRound; TotalRounds = totalRounds; RoundStartServerTimeMs = roundStartServerTimeMs; }
    public uint GameLoopId { get; }
    public uint Revision { get; }
    public byte CurrentRound { get; }
    public byte TotalRounds { get; }
    public uint RoundStartServerTimeMs { get; }
}

public sealed class GameRoundEndNotification : INetworkMessage
{
    public GameRoundEndNotification(uint gameLoopId, uint revision, byte endedRound, byte totalRounds, uint roundEndServerTimeMs)
    { GameLoopId = gameLoopId; Revision = revision; EndedRound = endedRound; TotalRounds = totalRounds; RoundEndServerTimeMs = roundEndServerTimeMs; }
    public uint GameLoopId { get; }
    public uint Revision { get; }
    public byte EndedRound { get; }
    public byte TotalRounds { get; }
    public uint RoundEndServerTimeMs { get; }
}

public sealed class GamePhaseStartNotification : INetworkMessage
{
    public GamePhaseStartNotification(uint gameLoopId, uint revision, byte currentRound, ServerGameLoopPhase phase, uint phaseStartServerTimeMs, uint phaseEndServerTimeMs)
    { GameLoopId = gameLoopId; Revision = revision; CurrentRound = currentRound; Phase = phase; PhaseStartServerTimeMs = phaseStartServerTimeMs; PhaseEndServerTimeMs = phaseEndServerTimeMs; }
    public uint GameLoopId { get; }
    public uint Revision { get; }
    public byte CurrentRound { get; }
    public ServerGameLoopPhase Phase { get; }
    public uint PhaseStartServerTimeMs { get; }
    public uint PhaseEndServerTimeMs { get; }
}

public sealed class GamePhaseEndNotification : INetworkMessage
{
    public GamePhaseEndNotification(uint gameLoopId, uint revision, byte currentRound, ServerGameLoopPhase phase, GameLoopPhaseEndReason reason, uint phaseEndServerTimeMs)
    { GameLoopId = gameLoopId; Revision = revision; CurrentRound = currentRound; Phase = phase; Reason = reason; PhaseEndServerTimeMs = phaseEndServerTimeMs; }
    public uint GameLoopId { get; }
    public uint Revision { get; }
    public byte CurrentRound { get; }
    public ServerGameLoopPhase Phase { get; }
    public GameLoopPhaseEndReason Reason { get; }
    public uint PhaseEndServerTimeMs { get; }
}

public sealed class GamePhaseTransitionNotification : INetworkMessage
{
    public GamePhaseTransitionNotification(uint gameLoopId, uint revision, byte currentRound, ServerGameLoopPhase endingPhase, ServerGameLoopPhase nextPhase, GameLoopTransitionStep step, uint transitionId)
    { GameLoopId = gameLoopId; Revision = revision; CurrentRound = currentRound; EndingPhase = endingPhase; NextPhase = nextPhase; Step = step; TransitionId = transitionId; }
    public uint GameLoopId { get; }
    public uint Revision { get; }
    public byte CurrentRound { get; }
    public ServerGameLoopPhase EndingPhase { get; }
    public ServerGameLoopPhase NextPhase { get; }
    public GameLoopTransitionStep Step { get; }
    public uint TransitionId { get; }
}

public sealed class GamePhaseTransitionReadyRequest : INetworkMessage
{
    public GamePhaseTransitionReadyRequest(uint gameLoopId, uint transitionId, uint revision, bool isReady)
    { GameLoopId = gameLoopId; TransitionId = transitionId; Revision = revision; IsReady = isReady; }
    public uint GameLoopId { get; }
    public uint TransitionId { get; }
    public uint Revision { get; }
    public bool IsReady { get; }
}

public sealed class GamePhaseTransitionReadyNotification : INetworkMessage
{
    public GamePhaseTransitionReadyNotification(uint gameLoopId, uint revision, uint transitionId, ulong playerIdentifier, byte readyPlayerCount)
    { GameLoopId = gameLoopId; Revision = revision; TransitionId = transitionId; PlayerIdentifier = playerIdentifier; ReadyPlayerCount = readyPlayerCount; }
    public uint GameLoopId { get; }
    public uint Revision { get; }
    public uint TransitionId { get; }
    public ulong PlayerIdentifier { get; }
    public byte ReadyPlayerCount { get; }
}
