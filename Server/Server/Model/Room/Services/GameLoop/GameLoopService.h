#pragma once

#include "Types.h"
#include "Threading/Scheduler/Scheduler.h"
#include "Model/Room/Types/RoomTypes.h"

#include <mutex>
#include <unordered_set>

class Room;
class SessionManager;

enum class GameLoopPhase : uint8 
{ 
	Daytime =			0,
	Night =				1,
	Dawn =				2,
	EvaluationResult =	3
};

enum class GameLoopStatus : uint8
{
	Idle =			0,
	Running =		1,
	Transition =	2,
	Finished =		3 
};

enum class GameLoopPhaseEndReason : uint8
{ 
	TimerExpired =		0,
	AllPlayersReady =	1,
	DebugSkip =			2,
	MatchAborted =		3 
};

enum class GameLoopEndReason : uint8 
{ 
	Completed =		0,
	HostLeft =		1,
	HostStalled =	2,
	ServerError =	3, 
	Aborted =		4 
};

enum class GameLoopTransitionStep : uint8 
{
	None =				0, 
	ClosingInput =		1, 
	FlushingDrawing =	2,
	SealingCanvas =		3,
	MovingHome =		4, 
	WaitingClients =	5,
	Completed =			6 
};

struct GameLoopState
{
	uint32 GameLoopId = 0;
	uint32 Revision = 0;
	GameLoopPhase Phase = GameLoopPhase::Daytime;
	GameLoopStatus Status = GameLoopStatus::Idle;
	uint8 CurrentRound = 1;
	uint8 TotalRounds = 3;
	uint32 PhaseStartServerTimeMs = 0;
	uint32 PhaseEndServerTimeMs = 0;
};

class GameLoopService final
{
public:
	static constexpr uint32 DaytimeDurationSeconds = 10;
	static constexpr uint32 NightDurationSeconds = 10;
	static constexpr uint32 DawnDurationSeconds = 20;
	static constexpr uint32 EvaluationResultDurationSeconds = 10;
	inline static constexpr uint32 TransitionTimeoutSeconds = 5;

	GameLoopService(Scheduler& scheduler, uint8 totalRounds);
	~GameLoopService();
	GameLoopService(const GameLoopService&) = delete;
	GameLoopService& operator=(const GameLoopService&) = delete;

	bool Start();
	void Start(uint32 legacyStartServerTick);
	void SetBroadcastContext(Room& room, SessionManager& sessionManager);
	void Stop(GameLoopEndReason reason = GameLoopEndReason::Aborted);
	bool SetTotalRounds(uint8 totalRounds);
	bool SetTotalRound(uint32 totalRound) { return SetTotalRounds(static_cast<uint8>(totalRound)); }
	bool IsRunning() const;
	GameLoopState GetState() const;

	bool CompleteTransition(uint32 transitionId);
	bool AcceptTransitionReady(PlayerId playerId, uint32 gameLoopId, uint32 transitionId, uint32 revision, bool isReady);

private:
	static uint8 ResolveTotalRounds(uint8 totalRounds);
	static uint32 GetDurationMilliseconds(GameLoopPhase phase);
	static bool HasTimeReached(uint32 nowMs, uint32 targetMs);

private:
	void ScheduleTransitionTimeout(uint32 transitionId);

	void ProcessTransitionTimeout(
		uint32 gameLoopId,
		uint32 transitionId
	);


private:
	void StartRound(uint8 round, uint32 nowMs);
	void EndRound(uint32 nowMs);
	void StartPhase(GameLoopPhase phase, uint32 nowMs);
	void HandlePhaseStarted(const GameLoopState& state);
	void EndPhase(uint32 nowMs, GameLoopPhaseEndReason reason);
	void BeginTransition(uint32 nowMs, GameLoopPhaseEndReason reason);
	void AdvancePhase(uint32 nowMs);
	void SchedulePhaseEnd();
	void ProcessPhaseEnd(uint32 gameLoopId, uint32 revision);

	void NotifyGameLoopStart(const GameLoopState& state);
	void NotifyGameLoopEnd(const GameLoopState& state, GameLoopEndReason reason);
	void NotifyRoundStart(const GameLoopState& state);
	void NotifyRoundEnd(const GameLoopState& state);
	void NotifyPhaseStart(const GameLoopState& state);
	void NotifyPhaseEnd(const GameLoopState& state, GameLoopPhaseEndReason reason);
	void NotifyTransition(const GameLoopState& state, GameLoopPhase nextPhase);
	void NotifyTransitionReady(const GameLoopState& state, uint32 transitionId, PlayerId playerId);

	Scheduler& _scheduler;
	uint8 _totalRounds = 3;
	mutable std::mutex _mutex;
	GameLoopState _state{};
	bool _running = false;
	uint32 _nextGameLoopId = 1;
	uint32 _transitionId = 0;
	uint32 _nextTransitionId = 1;

	GameLoopPhase _nextPhase = GameLoopPhase::Daytime;
	GameLoopPhaseEndReason _phaseEndReason = GameLoopPhaseEndReason::TimerExpired;
	
	std::unordered_set<PlayerId> _transitionReadyPlayers;
	Scheduler::TaskId _scheduledTaskId = Scheduler::InvalidTaskId;
	Scheduler::TaskId _transitionTaskId = Scheduler::InvalidTaskId;
	Room* _room = nullptr;
	SessionManager* _sessionManager = nullptr;
};
