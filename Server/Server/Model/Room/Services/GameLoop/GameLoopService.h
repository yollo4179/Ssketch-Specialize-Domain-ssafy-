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
	static constexpr uint32 DaytimeDurationSeconds = 10;
	static constexpr uint32 NightDurationSeconds = 10;
	static constexpr uint32 DawnDurationSeconds = 20;
	static constexpr uint32 EvaluationResultDurationSeconds = 10;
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
	bool SetTotalRound(uint32 totalRound) { return (totalRound == 3 || totalRound == 5) && SetTotalRounds(static_cast<uint8>(totalRound)); }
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
