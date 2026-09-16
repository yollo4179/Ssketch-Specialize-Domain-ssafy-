#include "pch.h"

#include "Model/Room/Services/GameLoop/GameLoopService.h"

#include "Handler/GameLoop/GameLoopHandler.h"
#include "Handler/Evaluation/EvaluationHandler.h"
#include "Handler/HostAuthority/HostAuthorityHandler.h"

#include "Session/ClientSession.h"
#include "Session/SessionManager.h"

#include "Model/Room/Room.h"

GameLoopService::GameLoopService(Scheduler& scheduler, uint8 totalRounds)
	: _scheduler(scheduler), _totalRounds(ResolveTotalRounds(totalRounds))
{
	_state.TotalRounds = _totalRounds;
}

GameLoopService::~GameLoopService()
{
	Stop();
}

bool GameLoopService::Start()
{
	const uint32 nowMs = _scheduler.NowMilliseconds();
	{
		std::lock_guard<std::mutex> lock(_mutex);
		if (_running)
			return false;

		_running = true;

		_state = {};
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
	}

	{
		std::lock_guard<std::mutex> lock(_mutex);
		_state.Phase = GameLoopPhase::Daytime;
		_state.PhaseStartServerTimeMs = nowMs;
		_state.PhaseEndServerTimeMs = nowMs + GetDurationMilliseconds(GameLoopPhase::Daytime);
		++_state.Revision;
	}
	const GameLoopState state = GetState();
	NotifyGameLoopStart(state);
	NotifyRoundStart(state);
	HandlePhaseStarted(state);
	//NotifyPhaseStart(state);
	SchedulePhaseEnd();
	return true;
}

void GameLoopService::Start(uint32 legacyStartServerTick)
{
	static_cast<void>(legacyStartServerTick);
	Start();
}

void GameLoopService::SetBroadcastContext(Room& room, SessionManager& sessionManager)
{
	std::lock_guard<std::mutex> lock(_mutex);
	_room = &room;
	_sessionManager = &sessionManager;
}

void GameLoopService::Stop(
	GameLoopEndReason reason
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
	}
	if (phaseTaskId != Scheduler::InvalidTaskId)
		_scheduler.Cancel(phaseTaskId);

	if (transitionTaskId != Scheduler::InvalidTaskId)
		_scheduler.Cancel(transitionTaskId);

	if (notify)
		NotifyGameLoopEnd(state, reason);
}

bool GameLoopService::SetTotalRounds(uint8 totalRounds)
{
	if (totalRounds != 3 && totalRounds != 5)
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

		if (_room != nullptr)
		{
			weakRoom = _room->shared_from_this();
		}
	}

	const auto room = weakRoom.lock();

	if (room == nullptr)
		return false;

	if (room->Contains(playerId) == false)
		return false;

	const uint32 playerCount = room->GetPlayerCount();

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

		shouldComplete = isReady && playerCount > 0 && _transitionReadyPlayers.size() >= playerCount;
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
	return totalRounds == 5 ? 5 : 3;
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

	{
		std::lock_guard<std::mutex> lock(_mutex);

		if (!_running ||
			_state.Status != GameLoopStatus::Transition ||
			_transitionId != transitionId)
		{
			return;
		}

		gameLoopId = _state.GameLoopId;
	}

	const uint32 delayMs = TransitionTimeoutSeconds * 1'000u;

	const Scheduler::TaskId taskId = _scheduler.ScheduleAfter(
		std::chrono::milliseconds(delayMs),
		[
			this,
			gameLoopId,
			transitionId
		]()
		{
			ProcessTransitionTimeout(gameLoopId, transitionId);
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
	NotifyRoundEnd(GetState());
	
	std::weak_ptr<Room> weakRoom;
	{
		std::lock_guard<std::mutex> lock(_mutex);

		if (_room == nullptr)
			return;

		weakRoom = _room->shared_from_this();
	}

	const auto room = weakRoom.lock();

	if (room == nullptr)
		return;

	room->PushJob(
		[
			weakRoom
		]()
		{
			const auto room = weakRoom.lock();

			if (room == nullptr)
				return;

			room->ClearAllDrawingBoards();
		}
	);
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
	Room* room = nullptr;
	SessionManager* sessionManager = nullptr;

	{
		std::lock_guard<std::mutex> lock(_mutex);

		room = _room;
		sessionManager = _sessionManager;
	}

	if (room == nullptr)
		return;

	const std::weak_ptr<Room> weakRoom = room->shared_from_this();

	room->PushJob(
		[
			this,
			weakRoom,
			sessionManager,
			state
		]()
		{
			const auto room = weakRoom.lock();

			if (room == nullptr)
				return;

			const GameLoopState currentState = GetState();

			if (currentState.GameLoopId != state.GameLoopId)
				return;

			if (currentState.Revision != state.Revision)
				return;

			if (currentState.Phase != state.Phase)
				return;

			if (currentState.Status != GameLoopStatus::Running)
				return;

			room->SyncLegacyGamePhase(state.Phase);

			switch (state.Phase)
			{
			case GameLoopPhase::Daytime:
				break;
			case GameLoopPhase::Night:
				break;

			case GameLoopPhase::Dawn:
				room->StartEvaluationRound(
					state.GameLoopId,
					state.CurrentRound
				);
				break;
			case GameLoopPhase::EvaluationResult:
			{
				const RoundEvaluationResult result = room->FinalizeEvaluationRound();

				if (sessionManager != nullptr)
				{
					EvaluationHandler::BroadcastEvaluationResult(
						*sessionManager,
						*room,
						result
					);
				}
				break;
			}
			default:
				return;

			}
			NotifyPhaseStart(state);
		}
	);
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
			nextPhase = GameLoopPhase::Daytime;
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
	NotifyTransition(state, nextPhase);
	ScheduleTransitionTimeout(transitionId);
}

void GameLoopService::AdvancePhase(
	uint32 nowMs
)
{
	GameLoopState state = GetState();

	if (state.Phase == GameLoopPhase::EvaluationResult)
	{
		EndRound(nowMs);

		if (state.CurrentRound >= state.TotalRounds)
		{
			Stop(GameLoopEndReason::Completed);

			std::weak_ptr<Room> weakRoom;

			SessionManager* sessionManager = nullptr;

			{
				std::lock_guard<std::mutex> lock(_mutex);

				if (_room != nullptr)
					weakRoom = _room->shared_from_this();

				sessionManager = _sessionManager;
			}

			const auto room = weakRoom.lock();

			if (room != nullptr)
			{
				room->PushJob(
					[
						weakRoom,
						sessionManager
					]()
					{
						const auto room = weakRoom.lock();

						if (room == nullptr)
							return;
						HostAuthorityEndedInfo endedInfo{};


						if (room->CompleteMatch(endedInfo) == false)
							return;

						if (sessionManager == nullptr)
							return;

						const PlayerId hostPlayerId = room->GetHostPlayerId();

						const auto hostSession = sessionManager->FindByPlayerId(hostPlayerId);

						if (hostSession == nullptr ||
							hostSession->IsConnected() == false)
						{
							return;
						}
						
						HostAuthorityHandler::HandleMatchCompleted(
							*hostSession,
							room,
							endedInfo
						);
					}
				);
			}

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

	{
		std::lock_guard<std::mutex> lock(_mutex);

		if (!_running ||
			_state.Status != GameLoopStatus::Running)
		{
			return;
		}

		const uint32 nowMs = _scheduler.NowMilliseconds();

		delayMs = HasTimeReached(nowMs, _state.PhaseEndServerTimeMs)
			? 0u 
			: _state.PhaseEndServerTimeMs - nowMs;

		gameLoopId = _state.GameLoopId;
		revision = _state.Revision;
	}

	const Scheduler::TaskId taskId = _scheduler.ScheduleAfter(
		std::chrono::milliseconds(delayMs),
		[
			this,
			gameLoopId,
			revision
		]() { 
			ProcessPhaseEnd(gameLoopId, revision); 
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

#define GAMELOOP_NOTIFY(method, ...) \
	std::lock_guard<std::mutex> lock(_mutex); \
	if (_room != nullptr && _sessionManager != nullptr) \
		GameLoopHandler::method(*_sessionManager, *_room, __VA_ARGS__)

void GameLoopService::NotifyGameLoopStart(const GameLoopState& state) { GAMELOOP_NOTIFY(BroadcastGameLoopStart, state); }
void GameLoopService::NotifyRoundStart(const GameLoopState& state) { GAMELOOP_NOTIFY(BroadcastGameRoundStart, state); }
void GameLoopService::NotifyRoundEnd(const GameLoopState& state) { GAMELOOP_NOTIFY(BroadcastGameRoundEnd, state); }
void GameLoopService::NotifyPhaseStart(const GameLoopState& state)
{

	GAMELOOP_NOTIFY(
		BroadcastGamePhaseStart,
		state
	);
}
void GameLoopService::NotifyPhaseEnd(const GameLoopState& state, GameLoopPhaseEndReason reason) { GAMELOOP_NOTIFY(BroadcastGamePhaseEnd, state, reason); }
void GameLoopService::NotifyTransition(const GameLoopState& state, GameLoopPhase nextPhase) { GAMELOOP_NOTIFY(BroadcastGamePhaseTransition, state, _transitionId, nextPhase, GameLoopTransitionStep::WaitingClients); }
void GameLoopService::NotifyTransitionReady(const GameLoopState& state, uint32 transitionId, PlayerId playerId) { GAMELOOP_NOTIFY(BroadcastGamePhaseTransitionReady, state, transitionId, playerId, static_cast<uint8>(_transitionReadyPlayers.size())); }
void GameLoopService::NotifyGameLoopEnd(const GameLoopState& state, GameLoopEndReason reason) { GAMELOOP_NOTIFY(BroadcastGameLoopEnd, state, reason); }

#undef GAMELOOP_NOTIFY
