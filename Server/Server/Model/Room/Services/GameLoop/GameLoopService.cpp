#include "pch.h"

#include "Model/Room/Services/GameLoop/GameLoopService.h"



#include "Model/Room/Room.h"
#include <algorithm>

GameLoopService::GameLoopService(Scheduler& scheduler, uint8 totalRounds)
	: _scheduler(scheduler), _totalRounds(ResolveTotalRounds(totalRounds))
{
	_state.TotalRounds = _totalRounds;
}

GameLoopService::~GameLoopService()
{
	Stop(GameLoopEndReason::Aborted, false);
}

void GameLoopService::BindRoom(Room& room)
{
    std::lock_guard<std::mutex> lock(_mutex);
    _room = room.weak_from_this();
}

bool GameLoopService::Start()
{
	const uint32 nowMs = _scheduler.NowMilliseconds();
	{
		std::lock_guard<std::mutex> lock(_mutex);
		if (_running || _room.expired())
			return false;

		_running = true;

		_state = {};
		_nightItemGrants.clear();
		_lastItemGrantRound = 0;
		_state.GameLoopId = _nextGameLoopId++;

		if (_state.GameLoopId == 0)
			_state.GameLoopId = _nextGameLoopId++;

		_state.Revision = 1;
		_state.Status = GameLoopStatus::Running;
		_state.CurrentRound = 1;
		_state.TotalRounds = _totalRounds;

		_transitionId = 0;
		_nextPhase = GameLoopPhase::Daytime;
		_phaseEndReason = GameLoopPhaseEndReason::TimerExpired;
		_transitionReadyPlayers.clear();

		_scheduledTaskId = Scheduler::InvalidTaskId;
		_transitionTaskId = Scheduler::InvalidTaskId;
		_state.Phase = GameLoopPhase::Daytime;
		_state.PhaseStartServerTimeMs = nowMs;
		_state.PhaseEndServerTimeMs = nowMs + GetDurationMilliseconds(GameLoopPhase::Daytime);
		++_state.Revision;
	}
	const GameLoopState state = GetState();
	NotifyGameLoopStart(state);
	NotifyRoundStart(state);
	HandlePhaseStarted(state);
	SchedulePhaseEnd();
	return true;
}

void GameLoopService::Start(uint32 legacyStartServerTick)
{
	static_cast<void>(legacyStartServerTick);
	Start();
}

void GameLoopService::SetEventSink(std::shared_ptr<IGameLoopEventSink> sink)
{
    std::lock_guard<std::mutex> lock(_mutex);
    _eventSink = std::move(sink);
}

void GameLoopService::Stop(
	GameLoopEndReason reason, bool notifyClients
)
{
	Scheduler::TaskId phaseTaskId = Scheduler::InvalidTaskId;
	
	Scheduler::TaskId transitionTaskId = Scheduler::InvalidTaskId;


	GameLoopState state;
	bool notify = false;

	{
		std::lock_guard<std::mutex> lock(_mutex);

		if (_running)
		{
			_running = false;

			_state.Status = GameLoopStatus::Finished;
			_state.PhaseEndServerTimeMs = _scheduler.NowMilliseconds();
			++_state.Revision;

			state = _state;
			notify = true;
		}
		phaseTaskId = _scheduledTaskId;
		_scheduledTaskId = Scheduler::InvalidTaskId;

		transitionTaskId = _transitionTaskId;
		_transitionTaskId = Scheduler::InvalidTaskId;

		_transitionId = 0;
		_transitionReadyPlayers.clear();
		_nightItemGrants.clear();
		_lastItemGrantRound = 0;
	}
	if (phaseTaskId != Scheduler::InvalidTaskId)
		_scheduler.Cancel(phaseTaskId);

	if (transitionTaskId != Scheduler::InvalidTaskId)
		_scheduler.Cancel(transitionTaskId);

	if (notify && notifyClients)
		NotifyGameLoopEnd(state, reason);
}

bool GameLoopService::SetTotalRounds(uint8 totalRounds)
{
	if (totalRounds != 1 && totalRounds != 3 && totalRounds != 5)
		return false;
	std::lock_guard<std::mutex> lock(_mutex);
	if (_running)
		return false;
	_totalRounds = totalRounds;
	_state.TotalRounds = totalRounds;
	return true;
}

bool GameLoopService::IsRunning() const
{
	std::lock_guard<std::mutex> lock(_mutex);
	return _running;
}

GameLoopState GameLoopService::GetState() const
{
	std::lock_guard<std::mutex> lock(_mutex);
	return _state;
}

std::vector<NightItemGrant> GameLoopService::GetNightItemGrants() const
{
	std::lock_guard<std::mutex> lock(_mutex);
	return _nightItemGrants;
}

bool GameLoopService::CompleteTransition(
	uint32 transitionId
)
{
	uint32 nowMs = _scheduler.NowMilliseconds();

	Scheduler::TaskId transitionTaskId = Scheduler::InvalidTaskId;

	{
		std::lock_guard<std::mutex> lock(_mutex);
	
		if (!_running ||
			_state.Status != GameLoopStatus::Transition ||
			_transitionId != transitionId)
		{
			return false;
		}

		_transitionId = 0;

		transitionTaskId = _transitionTaskId;
		_transitionTaskId = Scheduler::InvalidTaskId;
	}

	if (transitionTaskId != Scheduler::InvalidTaskId)
		_scheduler.Cancel(transitionTaskId);

	AdvancePhase(nowMs);

	return true;
}

bool GameLoopService::AcceptTransitionReady(
	PlayerId playerId,
	uint32 gameLoopId,
	uint32 transitionId,
	uint32 revision,
	bool isReady
)
{
	std::weak_ptr<Room> weakRoom;

	{
		std::lock_guard<std::mutex> lock(_mutex);

		weakRoom = _room;
	}

	const auto room = weakRoom.lock();

	if (room == nullptr)
		return false;

	if (room->Contains(playerId) == false)
		return false;

	const auto playerIds = room->GetPlayerIds();

	GameLoopState state;
	bool shouldComplete = false;

	{
		std::lock_guard<std::mutex> lock(_mutex);

		if (!_running ||
			_state.Status != GameLoopStatus::Transition ||
			_state.GameLoopId != gameLoopId ||
			_state.Revision != revision ||
			_transitionId != transitionId ||
			playerId == InvalidPlayerId)
			return false;
		
		if (isReady)
			_transitionReadyPlayers.insert(playerId);
		else
			_transitionReadyPlayers.erase(playerId);

		state = _state;

		std::erase_if(_transitionReadyPlayers, [&playerIds](PlayerId id) {
            return std::find(playerIds.begin(), playerIds.end(), id) == playerIds.end();
        });
        shouldComplete = isReady && !playerIds.empty() &&
            std::all_of(playerIds.begin(), playerIds.end(), [this](PlayerId id) {
                return _transitionReadyPlayers.contains(id);
            });
	}
	
	NotifyTransitionReady(state, transitionId, playerId);
	

	if (shouldComplete)
	{
		return CompleteTransition(transitionId);
	}
	
	return true;
}

uint8 GameLoopService::ResolveTotalRounds(uint8 totalRounds)
{
	return totalRounds == 1 || totalRounds == 5 ? totalRounds : 3;
}

uint32 GameLoopService::GetDurationMilliseconds(GameLoopPhase phase)
{
	switch (phase)
	{
	case GameLoopPhase::Daytime: return DaytimeDurationSeconds * 1000u;
	case GameLoopPhase::Night: return NightDurationSeconds * 1000u;
	case GameLoopPhase::Dawn: return DawnDurationSeconds * 1000u;
	case GameLoopPhase::EvaluationResult: return EvaluationResultDurationSeconds * 1000u;
	}
	return 0;
}

bool GameLoopService::HasTimeReached(
	uint32 nowMs,
	uint32 targetMs
)
{
	return static_cast<int32>(nowMs - targetMs) >= 0;
}

void GameLoopService::ScheduleTransitionTimeout(
	uint32 transitionId
)
{
	uint32 gameLoopId = 0;
	std::weak_ptr<Room> weakRoom;

	{
		std::lock_guard<std::mutex> lock(_mutex);

		if (!_running ||
			_state.Status != GameLoopStatus::Transition ||
			_transitionId != transitionId)
		{
			return;
		}

		gameLoopId = _state.GameLoopId;
		weakRoom = _room;
	}

	const uint32 delayMs = TransitionTimeoutSeconds * 1'000u;

	const Scheduler::TaskId taskId = _scheduler.ScheduleAfter(
		std::chrono::milliseconds(delayMs),
        [weakRoom, gameLoopId, transitionId]()
        {
            if (const auto room = weakRoom.lock())
                (void)room->PushControlJob([room, gameLoopId, transitionId]() {
                    room->m_gameLoopService.ProcessTransitionTimeout(gameLoopId, transitionId);
                });
        }
	);
	bool shouldCancel = false;

	{
		std::lock_guard<std::mutex > lock(_mutex);

		if (_running &&
			_state.GameLoopId == gameLoopId &&
			_state.Status == GameLoopStatus::Transition &&
			_transitionId == transitionId)
		{
			_transitionTaskId = taskId;
		}
		else
		{
			shouldCancel = true;
		}
	}

	if (shouldCancel)
		_scheduler.Cancel(taskId);

}

void GameLoopService::ProcessTransitionTimeout(
	uint32 gameLoopId,
	uint32 transitionId
)
{

	{
		std::lock_guard<std::mutex> lock(_mutex);

		if (!_running ||
			_state.GameLoopId != gameLoopId ||
			_state.Status != GameLoopStatus::Transition ||
			_transitionId != transitionId)
		{
			return;
		}
		_transitionTaskId = Scheduler::InvalidTaskId;
	}
	CompleteTransition(transitionId);
}

void GameLoopService::StartRound(uint8 round, uint32 nowMs)
{
	GameLoopState state;
	{
		std::lock_guard<std::mutex> lock(_mutex);
		if (!_running)
			return;
		_state.CurrentRound = round;
		_state.Phase = GameLoopPhase::Daytime;
		_state.PhaseStartServerTimeMs = nowMs;
		_state.PhaseEndServerTimeMs = nowMs + GetDurationMilliseconds(GameLoopPhase::Daytime);
		_state.Status = GameLoopStatus::Running;
		++_state.Revision;
		state = _state;
	}
	NotifyRoundStart(state);
	StartPhase(GameLoopPhase::Daytime, nowMs);
	SchedulePhaseEnd();
}

void GameLoopService::EndRound(uint32 nowMs)
{
    static_cast<void>(nowMs);
    {
        std::lock_guard<std::mutex> lock(_mutex);
        _nightItemGrants.clear();
    }
    NotifyRoundEnd(GetState());
    if (const auto room = _room.lock())
        room->ClearAllDrawingBoards();
}

void GameLoopService::StartPhase(GameLoopPhase phase, uint32 nowMs)
{
	GameLoopState state;
	{
		std::lock_guard<std::mutex> lock(_mutex);
		if (!_running)
			return;
		_state.Phase = phase;
		_state.Status = GameLoopStatus::Running;
		_state.PhaseStartServerTimeMs = nowMs;
		_state.PhaseEndServerTimeMs = nowMs + GetDurationMilliseconds(phase);
		++_state.Revision;
		state = _state;
	}
	HandlePhaseStarted(state);
}

void GameLoopService::HandlePhaseStarted(const GameLoopState& state)
{
    const auto room = _room.lock();
    if (!room)
        return;
    // Already in the room queue: state, side effects, and notification form one operation.
    switch (state.Phase)
    {
    case GameLoopPhase::Daytime:
        break;
    case GameLoopPhase::Night:
        room->BeginPaintingNight();
        break;
    case GameLoopPhase::Dawn:
        room->StartEvaluationRound(state.GameLoopId, state.CurrentRound);
        break;
    case GameLoopPhase::EvaluationResult:
    {
        const auto result = room->FinalizeEvaluationRound();
        Publish(EvaluationRoundFinalized{result});
        if (state.CurrentRound == state.TotalRounds)
            Publish(MatchRankingPublished{room->SealMatchRanking()});
        break;
    }
    case GameLoopPhase::Deathmatch:
        if (!room->BeginDeathmatch(state.GameLoopId))
        {
            HostAuthorityEndedInfo ended{};
            room->EndHostAuthority(room->GetHostPlayerId(), ended, GameLoopEndReason::ServerError);
            return;
        }
        Publish(MatchRankingPublished{room->GetMatchRanking()});
        break;
    }
    NotifyPhaseStart(state);
    if (state.Phase == GameLoopPhase::Night)
        GrantNightItems(state, room->GetPlayerIds());
}

void GameLoopService::GrantNightItems(const GameLoopState& state,
    const std::vector<PlayerId>& players)
{
    NightItemsGranted event;
    {
        std::lock_guard<std::mutex> lock(_mutex);
        if (!_running || _state.GameLoopId != state.GameLoopId ||
            _state.Revision != state.Revision || _state.Status != GameLoopStatus::Running ||
            _state.Phase != GameLoopPhase::Night || _lastItemGrantRound == state.CurrentRound)
            return;

        std::uniform_int_distribution<uint32> choose(MinimumNightItemDefinitionId, MaximumNightItemDefinitionId);
        _nightItemGrants.clear();
        for (const PlayerId player : players)
            _nightItemGrants.push_back({state.GameLoopId, state.CurrentRound, player, choose(_itemRandom)});
        _lastItemGrantRound = state.CurrentRound;
        event.Grants = _nightItemGrants;
    }
    Publish(event);
}

void GameLoopService::EndPhase(uint32 nowMs, GameLoopPhaseEndReason reason)
{
	BeginTransition(nowMs, reason);
}

void GameLoopService::BeginTransition(
	uint32 nowMs,
	GameLoopPhaseEndReason reason
)
{
	GameLoopState state;
	GameLoopPhase nextPhase;
	uint32 transitionId = 0;
	const auto room = _room.lock();
	const bool needsDeathmatch = room &&
		room->GetMatchRanking().Status == MatchRankingStatus::AwaitingDeathmatch;

	{
		std::lock_guard<std::mutex> lock(_mutex);

		if (!_running || _state.Status != GameLoopStatus::Running)
			return;
		
		switch (_state.Phase)
		{
		case GameLoopPhase::Daytime:
			nextPhase = GameLoopPhase::Night;
			break;
		case GameLoopPhase::Night:
			nextPhase = GameLoopPhase::Dawn;
			break;
		case GameLoopPhase::Dawn: 
			nextPhase = GameLoopPhase::EvaluationResult;
			break;
		case GameLoopPhase::EvaluationResult :
			nextPhase = needsDeathmatch ? GameLoopPhase::Deathmatch : GameLoopPhase::Daytime;
			break;
		default:
			return;
		}

		_state.Status = GameLoopStatus::Transition;
		_state.PhaseEndServerTimeMs = nowMs;
		++_state.Revision;

		_transitionId = _nextTransitionId++;
		
		if (_transitionId == 0)
			_transitionId = _nextTransitionId++;
		
		transitionId = _transitionId;

		_nextPhase = nextPhase;
		_phaseEndReason = reason;
		
		_transitionReadyPlayers.clear();
		
		state = _state;
	}
	NotifyPhaseEnd(state, reason);
	if (state.Phase == GameLoopPhase::Night && room)
		room->EndPaintingNight();
	NotifyTransition(state, nextPhase);
	ScheduleTransitionTimeout(transitionId);
}

void GameLoopService::AdvancePhase(uint32 nowMs)
{
    const auto state = GetState();
    if (state.Phase == GameLoopPhase::EvaluationResult)
    {
        EndRound(nowMs);
        if (state.CurrentRound >= state.TotalRounds)
        {
            const auto room = _room.lock();
            if (room && room->GetMatchRanking().Status == MatchRankingStatus::AwaitingDeathmatch)
            {
                StartPhase(GameLoopPhase::Deathmatch, nowMs);
                return; // No phase timer: host submits the full deathmatch finishing order.
            }
            HostAuthorityEndedInfo endedInfo{};
            if (!room || !room->CompleteMatch(endedInfo))
            {
                Stop(GameLoopEndReason::ServerError);
                return;
            }
            Publish(MatchCompleted{endedInfo});
            return;
        }
        StartRound(static_cast<uint8>(state.CurrentRound + 1), nowMs);
        return;
    }
    StartPhase(_nextPhase, nowMs);
    SchedulePhaseEnd();
}

void GameLoopService::SchedulePhaseEnd()
{
	uint32 delayMs;
	uint32 gameLoopId;
	uint32 revision;
	std::weak_ptr<Room> weakRoom;

	{
		std::lock_guard<std::mutex> lock(_mutex);

		if (!_running ||
			_state.Status != GameLoopStatus::Running || _state.Phase == GameLoopPhase::Deathmatch)
		{
			return;
		}

		const uint32 nowMs = _scheduler.NowMilliseconds();

		delayMs = HasTimeReached(nowMs, _state.PhaseEndServerTimeMs)
			? 0u 
			: _state.PhaseEndServerTimeMs - nowMs;

		gameLoopId = _state.GameLoopId;
		weakRoom = _room;
		revision = _state.Revision;
	}

	const Scheduler::TaskId taskId = _scheduler.ScheduleAfter(
		std::chrono::milliseconds(delayMs),
        [weakRoom, gameLoopId, revision]()
        {
            if (const auto room = weakRoom.lock())
                (void)room->PushControlJob([room, gameLoopId, revision]() {
                    room->m_gameLoopService.ProcessPhaseEnd(gameLoopId, revision);
                });
        }
	);

	bool shouldCancel = false;

	{
		std::lock_guard<std::mutex> lock(_mutex);

		if (_running &&
			_state.GameLoopId == gameLoopId &&
			_state.Revision == revision &&
			_state.Status == GameLoopStatus::Running)
		{
			_scheduledTaskId = taskId;

		}
		else
			shouldCancel = true;
	}

	if (shouldCancel &&
		taskId != Scheduler::InvalidTaskId)
	{
		_scheduler.Cancel(taskId);
	}
}

void GameLoopService::ProcessPhaseEnd(uint32 gameLoopId, uint32 revision)
{
	const uint32 nowMs = _scheduler.NowMilliseconds();
	{
		std::lock_guard<std::mutex> lock(_mutex);
		if (!_running || _state.GameLoopId != gameLoopId || _state.Revision != revision ||
			_state.Status != GameLoopStatus::Running ||
			!HasTimeReached(nowMs, _state.PhaseEndServerTimeMs))
			return;
		_scheduledTaskId = Scheduler::InvalidTaskId;
	}
	EndPhase(nowMs, GameLoopPhaseEndReason::TimerExpired);
}

void GameLoopService::PublishArtworkOwnership()
{
    const auto room = _room.lock();
    const auto state = GetState();
    if (room && state.Status != GameLoopStatus::Idle && state.Status != GameLoopStatus::Finished)
        Publish(ArtworkOwnershipPublished{state.GameLoopId, state.CurrentRound,
            room->GetArtworkOwnershipStates()});
}

void GameLoopService::FinishDeathmatch()
{
    const auto room = _room.lock();
    const auto state = GetState();
    if (!room || state.Phase != GameLoopPhase::Deathmatch ||
        state.Status != GameLoopStatus::Running ||
        room->GetMatchRanking().Status != MatchRankingStatus::Final)
        return;
    Publish(MatchRankingPublished{room->GetMatchRanking()});
    HostAuthorityEndedInfo ended{};
    if (room->CompleteMatch(ended))
        Publish(MatchCompleted{ended});
}

void GameLoopService::Publish(const GameLoopEvent& event)
{
    std::shared_ptr<IGameLoopEventSink> sink;
    {
        std::lock_guard<std::mutex> lock(_mutex);
        sink = _eventSink;
    }
    // Preserve room-queue ordering; never invoke external code under the state mutex.
    if (sink)
        sink->Publish(event);
}

void GameLoopService::NotifyGameLoopStart(const GameLoopState& state)
{
    Publish(GameLoopStarted{state});
}

void GameLoopService::NotifyRoundStart(const GameLoopState& state)
{
    Publish(GameRoundStarted{state});
}

void GameLoopService::NotifyRoundEnd(const GameLoopState& state)
{
    Publish(GameRoundEnded{state});
}

void GameLoopService::NotifyPhaseStart(const GameLoopState& state)
{
    Publish(GamePhaseStarted{state});
}

void GameLoopService::NotifyPhaseEnd(const GameLoopState& state, GameLoopPhaseEndReason reason)
{
    Publish(GamePhaseEnded{state, reason});
}

void GameLoopService::NotifyTransition(const GameLoopState& state, GameLoopPhase nextPhase)
{
    Publish(GamePhaseTransitionStarted{state, _transitionId, nextPhase, GameLoopTransitionStep::WaitingClients});
}

void GameLoopService::NotifyTransitionReady(const GameLoopState& state, uint32 transitionId, PlayerId playerId)
{
    Publish(GamePhaseTransitionReady{state, transitionId, playerId,
        static_cast<uint8>(_transitionReadyPlayers.size())});
}

void GameLoopService::NotifyGameLoopEnd(const GameLoopState& state, GameLoopEndReason reason)
{
    Publish(GameLoopEnded{state, reason});
}
