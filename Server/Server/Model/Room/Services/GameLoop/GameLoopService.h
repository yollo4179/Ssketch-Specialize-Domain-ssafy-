#pragma once

#include "Types.h"
#include "Threading/Scheduler/Scheduler.h"
#include "Model/Room/Services/GameLoop/GameLoopEvents.h"

#include <mutex>
#include <memory>
#include <unordered_set>
#include <random>

class Room;

class GameLoopService final
{
public:
	// =========================================================================
	// PHASE LENGTHS -- CHANGE HOW LONG DAY / NIGHT / MORNING LAST RIGHT HERE.
	// This is the authority for every match played through a room, which means
	// every normal multiplayer game.
	//
	// The Unity client does NOT decide these. It is told the remaining seconds in
	// GameLoopPhaseStarted (packet 2904) and only counts down what it was given,
	// so editing PhaseConfig.asset on the client changes nothing in a networked
	// match. Two other places hold phase lengths for the non-server paths -- see
	// Client/Docs/Project/Dev/PHASE_TIMING.md for the map of all three.
	//
	// Client-side phase names differ from the names used here:
	//   Daytime          -> GamePhase.Day     (lunch, drawing)
	//   Night            -> GamePhase.Night   (evening, mayhem)
	//   Dawn             -> GamePhase.Morning (peer review)
	//   EvaluationResult -> GamePhase.Morning too (score readout, same sky)
	//
	// The values below are SHORT TEST VALUES, not the design budget. The design
	// doc asks for a 2 : 3 : 1 ratio over a 60s unit, i.e. 120 / 180 / 60 seconds.
	// Restore that before a playable build; keep them short only while iterating.
	//
	// These are compile-time constants: REBUILD THE SERVER after editing. A
	// client-only rebuild silently keeps the old lengths.
	// =========================================================================
	static constexpr uint32 DaytimeDurationSeconds = 30;          // Day / drawing
	static constexpr uint32 NightDurationSeconds = 90;            // Night / mayhem
	static constexpr uint32 DawnDurationSeconds = 30;             // Morning / review
	static constexpr uint32 EvaluationResultDurationSeconds = 30; // Morning / score readout

	// Not a phase length: how long the server waits for every client to report
	// ready at a phase boundary before moving on without them.
	inline static constexpr uint32 TransitionTimeoutSeconds = 5;

	GameLoopService(Scheduler& scheduler, uint8 totalRounds);
	~GameLoopService();
	GameLoopService(const GameLoopService&) = delete;
	GameLoopService& operator=(const GameLoopService&) = delete;

	// Mutations run on the owning Room queue; mutex protects read snapshots.
	void BindRoom(Room& room);
	bool Start();
	void Start(uint32 legacyStartServerTick);
	void SetEventSink(std::shared_ptr<IGameLoopEventSink> sink);
	void Stop(GameLoopEndReason reason = GameLoopEndReason::Aborted, bool notifyClients = true);
	bool SetTotalRounds(uint8 totalRounds);
	bool SetTotalRound(uint32 totalRound) { return (totalRound == 1 || totalRound == 3 || totalRound == 5) && SetTotalRounds(static_cast<uint8>(totalRound)); }
	bool IsRunning() const;
	GameLoopState GetState() const;
	std::vector<NightItemGrant> GetNightItemGrants() const;
	void FinishDeathmatch();
	void PublishArtworkOwnership();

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
	void GrantNightItems(const GameLoopState& state, const std::vector<PlayerId>& players);
	void EndPhase(uint32 nowMs, GameLoopPhaseEndReason reason);
	void BeginTransition(uint32 nowMs, GameLoopPhaseEndReason reason);
	void AdvancePhase(uint32 nowMs);
	void SchedulePhaseEnd();
	void ProcessPhaseEnd(uint32 gameLoopId, uint32 revision);

	void Publish(const GameLoopEvent& event);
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
	std::vector<NightItemGrant> _nightItemGrants;
	uint8 _lastItemGrantRound = 0;
	std::mt19937 _itemRandom{std::random_device{}()};
	bool _running = false;
	uint32 _nextGameLoopId = 1;
	uint32 _transitionId = 0;
	uint32 _nextTransitionId = 1;

	GameLoopPhase _nextPhase = GameLoopPhase::Daytime;
	GameLoopPhaseEndReason _phaseEndReason = GameLoopPhaseEndReason::TimerExpired;
	
	std::unordered_set<PlayerId> _transitionReadyPlayers;
	Scheduler::TaskId _scheduledTaskId = Scheduler::InvalidTaskId;
	Scheduler::TaskId _transitionTaskId = Scheduler::InvalidTaskId;
	std::weak_ptr<Room> _room;
	std::shared_ptr<IGameLoopEventSink> _eventSink;
};
