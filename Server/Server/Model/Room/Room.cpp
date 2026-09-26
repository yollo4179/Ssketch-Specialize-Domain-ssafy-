#include "pch.h"

#include "Utils/TimeUtils.h"
#include "Threading/Scheduler/Scheduler.h"

#include "Model/Room/Room.h"

#include <algorithm>

std::shared_ptr<Room> Room::CreateRoom(
	RoomId roomId,
	uint32 roomCode,
	const std::wstring& roomTitle,
	uint32 maxPlayerCount,
	uint8 totalRounds,
	bool isPrivate,
	const std::wstring& password,
	PlayerId hostPlayerId,
	Scheduler& scheduler
)
{
	if (roomId == InvalidRoomId || hostPlayerId == InvalidPlayerId)
		return nullptr;

	if (IsValidRoomCode(roomCode) == false)
		return nullptr;

	if (maxPlayerCount < MinRoomPlayerCount || maxPlayerCount > MaxRoomPlayerCount)
		return nullptr;

	if (ValidateRoomTitle(roomTitle) != SettingResult::Success)
		return nullptr;

	if (isPrivate)
	{
		if (ValidatePassword(password) != SettingResult::Success)
			return nullptr;
	}
	else if (password.empty() == false)
	{
		return nullptr;
	}

	auto room= std::shared_ptr<Room>(new Room(
		roomId,
		roomCode,
		roomTitle,
		maxPlayerCount,
		totalRounds,
		isPrivate,
		password,
		hostPlayerId,
		scheduler)
	);

	if (room->GetEntityId(hostPlayerId) == InvalidEntityId)
		return nullptr;

	room->m_gameLoopService.BindRoom(*room);
	return room;

}

/*--------------------------------
				Phase
------------------------------*/
GamePhase Room::GetGamePhase() const
{
    const auto state = GetGameLoopState();
    if (state.Status != GameLoopStatus::Running)
        return GamePhase::PhaseEnd;
    switch (state.Phase)
    {
    case GameLoopPhase::Daytime: return GamePhase::Phase1;
    case GameLoopPhase::Night: return GamePhase::Phase2;
    case GameLoopPhase::Dawn: return GamePhase::Phase3;
    case GameLoopPhase::EvaluationResult: return GamePhase::Phase4;
    }
    return GamePhase::PhaseEnd;
}

bool Room::CanDraw(PlayerId drawerPlayerId, PlayerId targetPlayerId) const
{
    if (GetState() != RoomState::Playing || !Contains(drawerPlayerId) || !Contains(targetPlayerId))
        return false;
    const auto state = GetGameLoopState();
    if (state.Status != GameLoopStatus::Running)
        return false;
    return state.Phase == GameLoopPhase::Night ||
        (state.Phase == GameLoopPhase::Daytime && drawerPlayerId == targetPlayerId);
}

bool Room::CanUndo(PlayerId playerId, PlayerId targetPlayerId) const
{
    return CanDraw(playerId, targetPlayerId);
}

bool Room::CanClear(PlayerId playerId, PlayerId targetPlayerId) const
{
    return playerId == targetPlayerId && CanDraw(playerId, targetPlayerId);
}

Room::Room(
	RoomId roomId,
	uint32 roomCode,
	const std::wstring& roomTitle,
	uint32 maxPlayerCount,
	uint8 totalRounds,
	bool isPrivate,
	const std::wstring& password,
	PlayerId hostPlayerId,
	Scheduler& scheduler)
	: m_roomId(roomId),
	  m_roomCode(roomCode),
	  m_roomTitle(roomTitle),
	  m_maxPlayerCount(maxPlayerCount),
	  m_totalRounds(totalRounds),
	  m_isPrivate(isPrivate),
	  m_password(password),
	  m_hostPlayerId(hostPlayerId),
	  m_playerIds{ hostPlayerId },
	  m_readyStates{ { hostPlayerId, false } },
	  m_gameLoopService(scheduler, totalRounds),
	  m_scheduler(scheduler)
{
	const EntityId hostEntityId = AllocateEntityIdLocked();
	if (hostEntityId != InvalidEntityId)
	{
		m_entityIdsByPlayer.emplace(hostPlayerId, hostEntityId);
		m_playerIdsByEntity.emplace(hostEntityId, hostPlayerId);
		CharacterState state{};
		state.EntityIdentifier = hostEntityId;
		m_characterStates.emplace(hostEntityId, state);
	}
}

Room::~Room()
{
	m_gameLoopService.Stop(GameLoopEndReason::Aborted, false);
	_jobQueue.Shutdown();
}

void Room::StartGameLoop(uint32 startServerTick)
{
    static_cast<void>(startServerTick);
    StartGameLoop();
}

void Room::StartGameLoop(std::shared_ptr<IGameLoopEventSink> events)
{
    if (m_gameLoopService.IsRunning())
        return;
    m_evaluationService.StartGame(GetPlayerIds());
    m_gameLoopService.SetEventSink(std::move(events));
    m_gameLoopService.Start();
}

void Room::StopGameLoop()
{
	m_gameLoopService.Stop();
}

void Room::ResetMatchState()
{
	{
		LockGuard lock(m_lock);
		m_paintingObjects.clear();

		for (auto& [playerId, isReady] : m_readyStates)
		{
			static_cast<void>(playerId);
			isReady = false;
		}

		for (auto& [entityId, state] : m_characterStates)
		{
			CharacterState resetState{};
			resetState.EntityIdentifier = entityId;

			state = resetState;
		}

	}
	m_drawingState.ClearAll();
}

void Room::FinalizeMatchState(GameLoopEndReason reason)
{
    // Authority has already been fenced. Do not hold m_lock while notifying clients.
    m_gameLoopService.Stop(reason);
    ResetMatchState();
    if (reason != GameLoopEndReason::Completed)
        m_evaluationService.Reset();
    SetState(RoomState::Waiting);
}

bool Room::CompleteMatch(HostAuthorityEndedInfo& endedInfo)
{
    return EndHostAuthority(GetHostPlayerId(), endedInfo, GameLoopEndReason::Completed);
}

bool Room::SetGameLoopTotalRound(uint32 totalRound)
{
	return m_gameLoopService.SetTotalRound(totalRound);
}

bool Room::IsGameLoopRunning() const
{
	return m_gameLoopService.IsRunning();
}

GameLoopState Room::GetGameLoopState() const
{
	return m_gameLoopService.GetState();
}

std::vector<NightItemGrant> Room::GetNightItemGrants() const
{
	return m_gameLoopService.GetNightItemGrants();
}



bool Room::AcceptGameLoopTransitionReady(
	PlayerId playerId,
	uint32 gameLoopId,
	uint32 transitionId,
	uint32 revision,
	bool isReady)
{
	return m_gameLoopService.AcceptTransitionReady(
		playerId, gameLoopId, transitionId, revision, isReady);
}

RoomId Room::GetRoomId() const
{
	return m_roomId;
}

// 생성 시에만 정해지고 이후 바뀌지 않으므로 m_roomId 와 같이 락을 잡지 않습니다.
uint32 Room::GetRoomCode() const
{
	return m_roomCode;
}

std::wstring Room::GetRoomTitle() const
{
	LockGuard lock(m_lock);
	return m_roomTitle;
}

uint32 Room::GetMaxPlayerCount() const
{
	return m_maxPlayerCount;
}

uint32 Room::GetPlayerCount() const
{
	LockGuard lock(m_lock);
	return static_cast<uint32>(m_playerIds.size());
}

RoomState Room::GetState() const
{
	LockGuard lock(m_lock);
	return m_state;
}

uint8 Room::GetTotalRounds() const
{
	return m_totalRounds;
}

PlayerId Room::GetHostPlayerId() const
{
	LockGuard lock(m_lock);
	return m_hostPlayerId;
}

std::vector<PlayerId> Room::GetPlayerIds() const
{
	LockGuard lock(m_lock);
	return m_playerIds;
}

std::vector<RoomChatLog> Room::GetChatLogs() const
{
	LockGuard lock(m_lock);
	return { m_chatLogs.begin(), m_chatLogs.end() };
}

EntityId Room::GetEntityId(PlayerId playerId) const
{
	LockGuard lock(m_lock);
	const auto entity = m_entityIdsByPlayer.find(playerId);
	return entity == m_entityIdsByPlayer.end()
		? InvalidEntityId
		: entity->second;
}

PlayerId Room::GetPlayerId(EntityId entityId) const
{
	LockGuard lock(m_lock);
	const auto player = m_playerIdsByEntity.find(entityId);
	return player == m_playerIdsByEntity.end()
		? InvalidPlayerId
		: player->second;
}

std::vector<CharacterState> Room::GetCharacterStates() const
{
	LockGuard lock(m_lock);
	std::vector<CharacterState> states;
	states.reserve(m_characterStates.size());
	for (const auto& [entityId, state] : m_characterStates)
	{
		static_cast<void>(entityId);
		states.push_back(state);
	}
	std::sort(
		states.begin(),
		states.end(),
		[](const CharacterState& left, const CharacterState& right)
		{
			return left.EntityIdentifier < right.EntityIdentifier;
		});
	return states;
}

bool Room::IsPrivate() const
{
	return m_isPrivate;
}

bool Room::IsAiEvaluatorEnabled() const
{
	return m_aiEvaluatorEnabled.load();
}

void Room::SetAiEvaluatorEnabled(bool enabled)
{
	m_aiEvaluatorEnabled.store(enabled);
}

bool Room::IsEmpty() const
{
	LockGuard lock(m_lock);
	return m_playerIds.empty();
}

bool Room::Contains(PlayerId playerId) const
{
	LockGuard lock(m_lock);
	return std::find(m_playerIds.begin(), m_playerIds.end(), playerId) != m_playerIds.end();
}

bool Room::IsReady(PlayerId playerId) const
{
	LockGuard lock(m_lock);
	const auto readyState = m_readyStates.find(playerId);
	return readyState != m_readyStates.end() && readyState->second;
}

bool Room::SetReady(
	PlayerId playerId,
	bool isReady
)
{
	LockGuard lock(m_lock);

	if (playerId == m_hostPlayerId)
		return false;

	const auto readyState = m_readyStates.find(playerId);

	if (readyState == m_readyStates.end())
		return false;
	
	if (m_state != RoomState::Waiting)
		return false;

	readyState->second = isReady;
	return true;
}

bool Room::AreAllGuestsReady() const
{
	LockGuard lock(m_lock);
	for (const PlayerId playerId : m_playerIds)
	{
		if (playerId == m_hostPlayerId)
			continue;

		const auto readyState = m_readyStates.find(playerId);
		if (readyState == m_readyStates.end() || readyState->second == false)
			return false;
	}

	return true;
}

bool Room::AppendChatLog(
	PlayerId senderPlayerId,
	const std::wstring& content)
{
	if (senderPlayerId == InvalidPlayerId || content.empty())
		return false;

	LockGuard lock(m_lock);
	if (std::find(
		m_playerIds.begin(),
		m_playerIds.end(),
		senderPlayerId) == m_playerIds.end())
	{
		return false;
	}

	m_chatLogs.push_back({ senderPlayerId, content });
	if (m_chatLogs.size() > MaxChatLogEntries)
		m_chatLogs.pop_front();

	return true;
}

bool Room::UpdateCharacterState(
	PlayerId playerId,
	EntityId entityId,
	const CharacterState& state)
{
	if (playerId == InvalidPlayerId || entityId == InvalidEntityId ||
		state.EntityIdentifier != entityId)
	{
		return false;
	}

	LockGuard lock(m_lock);
	const auto entity = m_entityIdsByPlayer.find(playerId);
	if (entity == m_entityIdsByPlayer.end() || entity->second != entityId)
		return false;

	m_characterStates[entityId] = state;
	return true;
}

void Room::SetState(RoomState state)
{
	LockGuard lock(m_lock);
	m_state = state;
}

Room::SettingResult Room::ValidateRoomTitle(const std::wstring& roomTitle)
{
	if (roomTitle.empty())
		return SettingResult::EmptyRoomTitle;

	if (roomTitle.size() > MaxRoomTitleLength)
		return SettingResult::RoomTitleTooLong;

	for (const wchar_t character : roomTitle)
	{
		const bool isUppercaseEnglish = character >= L'A' && character <= L'Z';
		const bool isLowercaseEnglish = character >= L'a' && character <= L'z';
		const bool isNumber = character >= L'0' && character <= L'9';
		const bool isHangulSyllable = character >= L'\uAC00' && character <= L'\uD7A3';
		const bool isHangulJamo =
			(character >= L'\u1100' && character <= L'\u11FF') ||
			(character >= L'\u3130' && character <= L'\u318F');
		const bool isSpace = character == L' ';

		if (isUppercaseEnglish == false &&
			isLowercaseEnglish == false &&
			isNumber == false &&
			isHangulSyllable == false &&
			isHangulJamo == false &&
			isSpace == false)
		{
			return SettingResult::InvalidRoomTitleCharacter;
		}
	}

	return SettingResult::Success;
}

Room::SettingResult Room::ValidatePassword(const std::wstring& password)
{
	if (password.empty())
		return SettingResult::PasswordRequired;

	if (password.size() > MaxPasswordLength)
		return SettingResult::PasswordTooLong;

	for (const wchar_t character : password)
	{
		const bool isUppercaseEnglish = character >= L'A' && character <= L'Z';
		const bool isLowercaseEnglish = character >= L'a' && character <= L'z';
		const bool isNumber = character >= L'0' && character <= L'9';

		if (isUppercaseEnglish == false &&
			isLowercaseEnglish == false &&
			isNumber == false)
			return SettingResult::InvalidPasswordCharacter;
	}

	return SettingResult::Success;
}

Room::SettingResult Room::ChangeRoomTitle(const std::wstring& roomTitle)
{
	const SettingResult validationResult = ValidateRoomTitle(roomTitle);
	if (validationResult != SettingResult::Success)
		return validationResult;

	LockGuard lock(m_lock);
	m_roomTitle = roomTitle;

	return SettingResult::Success;
}

Room::SettingResult Room::ChangePassword(const std::wstring& password)
{
	const SettingResult validationResult = ValidatePassword(password);
	if (validationResult != SettingResult::Success)
		return validationResult;

	LockGuard lock(m_lock);
	if (m_isPrivate == false)
		return SettingResult::PublicRoomPasswordNotAllowed;

	m_password = password;

	return SettingResult::Success;
}

bool Room::AppendDrawChunk(
	PlayerId drawerPlayerId,
	PlayerId targetPlayerId,
	uint64 strokeIdentifier,
	uint32 chunkSequence,
	bool isBegin,
	bool isEnd,
	uint32 color,
	uint16 brushSize,
	const std::vector<DrawingPoint>& points
)
{
	if (!CanDraw(drawerPlayerId, targetPlayerId))
		return false;
	return m_drawingState.AppendChunk(
		drawerPlayerId,
		targetPlayerId,
		strokeIdentifier,
		chunkSequence,
		isBegin,
		isEnd,
		color,
		brushSize,
		points
	);
}

bool Room::UndoLastDrawStroke(PlayerId drawerPlayerId, PlayerId targetPlayerId, uint64& removedStrokeIdentifier)
{
	if (!CanUndo(drawerPlayerId, targetPlayerId))
		return false;
	return m_drawingState.UndoLastStroke(
		drawerPlayerId,
		targetPlayerId,
		removedStrokeIdentifier
	);
}

bool Room::ClearDrawingBoard(PlayerId targetPlayerId)
{
	return m_drawingState.ClearBoard(targetPlayerId);
}

bool Room::ChangeArtworkOwner(
	ArtworkId artworkId,
	PlayerId newOwnerPlayerId
)
{
	if (Contains(newOwnerPlayerId) == false)
		return false;
	
	return m_drawingState.ChangeArtworkOwner(artworkId, newOwnerPlayerId);
}

void Room::ClearAllDrawingBoards()
{
	m_drawingState.ClearAll();
	m_paintingObjects.clear();
}

void Room::BeginPaintingNight()
{
	m_drawingState.BeginNight(GetPlayerIds());
	PublishArtworkOwnership();
}

void Room::EndPaintingNight()
{
	m_drawingState.ClearAllCarryState();
	PublishArtworkOwnership();
}

std::vector<ArtworkOwnershipState> Room::GetArtworkOwnershipStates() const
{
	return m_drawingState.GetOwnershipStates();
}

void Room::PublishArtworkOwnership() { m_gameLoopService.PublishArtworkOwnership(); }

bool Room::AcceptArtworkHouseEntry(PlayerId host, const HostAuthorityWorldContext& context,
	uint32 gameLoopId, uint8 round, EntityId objectId, PlayerId houseOwner, uint32 sequence)
{
	const auto state = GetGameLoopState();
	if (sequence == 0 || state.GameLoopId != gameLoopId || state.CurrentRound != round ||
		state.Status != GameLoopStatus::Running || state.Phase != GameLoopPhase::Night ||
		(houseOwner != InvalidPlayerId && !Contains(houseOwner)) || !ValidateHostAuthoritySource({.Context = context,
			.PlayerIdentifier = host, .Requirement = HostAuthoritySourceRequirement::CurrentHost}))
		return false;
	const auto binding = m_paintingObjects.find(objectId);
	if (binding == m_paintingObjects.end() || binding->second.GameLoopId != gameLoopId ||
		binding->second.Round != round || sequence <= binding->second.HouseSequence)
		return false;
	const bool applied = houseOwner == InvalidPlayerId
		? m_drawingState.ExitArtworkHouse(binding->second.Artwork)
		: m_drawingState.EnterArtworkHouse(binding->second.Artwork, houseOwner);
	if (!applied)
		return false;
	binding->second.HouseSequence = sequence;
	PublishArtworkOwnership();
	return true;
}



void Room::StartEvaluationRound(
	uint32 gameLoopId,
	uint8 round
)
{
	const std::vector<ArtworkSnapshot> artworks =
		m_drawingState.CreateArtworkSnapshots(GetPlayerIds());

	m_evaluationService.StartRound(
		gameLoopId,
		round,
		artworks
	);
}

bool Room::SubmitEvaluation(
	PlayerId evaluatorPlayerId,
	uint32 gameLoopId,
	uint8 round,
	const std::vector<EvaluationEntry>& evaluations
)
{
    const auto state = GetGameLoopState();
    if (!Contains(evaluatorPlayerId) || GetState() != RoomState::Playing ||
        state.Status != GameLoopStatus::Running || state.Phase != GameLoopPhase::Dawn ||
        state.GameLoopId != gameLoopId || state.CurrentRound != round)
        return false;

	return m_evaluationService.Submit(
		evaluatorPlayerId,
		gameLoopId,
		round,
		evaluations
	);
}

bool Room::SubmitAiEvaluation(
	PlayerId hostPlayerId,
	uint32 gameLoopId,
	uint8 round,
	const std::vector<AiEvaluationEntry>& entries
)
{
    // AI 를 끈 방에 점수를 밀어 넣지 못하게 합니다. 호스트 클라이언트를 고쳐도
    // 방을 만들 때 정한 이 값은 바꿀 수 없습니다.
    if (IsAiEvaluatorEnabled() == false)
        return false;

    const auto state = GetGameLoopState();
    if (hostPlayerId != GetHostPlayerId() || GetState() != RoomState::Playing ||
        state.Status != GameLoopStatus::Running || state.Phase != GameLoopPhase::Dawn ||
        state.GameLoopId != gameLoopId || state.CurrentRound != round)
        return false;

	return m_evaluationService.SubmitAiScores(
		gameLoopId,
		round,
		entries
	);
}

RoundEvaluationResult Room::FinalizeEvaluationRound()
{
	return m_evaluationService.FinalizeRound();
}

std::vector<PlayerEvaluationScore> Room::GetPlayerEvaluationScores() const
{
	return m_evaluationService.GetPlayerScores();
}

MatchRankingResult Room::SealMatchRanking() { return m_evaluationService.SealMatchRanking(); }
MatchRankingResult Room::GetMatchRanking() const { return m_evaluationService.GetMatchRanking(); }
bool Room::BeginDeathmatch(uint32 gameLoopId) { return m_evaluationService.BeginDeathmatch(gameLoopId); }

bool Room::SubmitDeathmatchResult(PlayerId hostPlayerId, uint32 gameLoopId,
	const std::vector<PlayerId>& orderedPlayers)
{
	const auto state = GetGameLoopState();
	if (!IsHostAuthorityActive() || hostPlayerId != GetHostPlayerId() ||
		GetState() != RoomState::Playing || state.GameLoopId != gameLoopId ||
		state.Status != GameLoopStatus::Running || state.Phase != GameLoopPhase::Deathmatch)
		return false;
	if (!m_evaluationService.CompleteDeathmatch(gameLoopId, orderedPlayers))
		return false;
	m_gameLoopService.FinishDeathmatch();
	return true;
}

std::optional<BestArtworkRecord> Room::GetBestArtwork() const
{
	return m_evaluationService.GetBestArtwork();
}

bool Room::PushJob(JobQueue::Job job)
{
    // Keep the queue owner alive until Execute() has returned, including the last job.
    const auto keepAlive = shared_from_this();
    const bool accepted = _jobQueue.Push(std::move(job));
    if (!accepted)
        LogManager::Warn("room_job_rejected", "room_id=" + std::to_string(m_roomId) +
            " pending=" + std::to_string(_jobQueue.GetPendingCount()));
    return accepted;
}

bool Room::PushControlJob(JobQueue::Job job)
{
    const auto keepAlive = shared_from_this();
    const bool accepted = _jobQueue.PushControl(std::move(job));
    if (!accepted)
        LogManager::Error("room_control_job_rejected", "room_id=" + std::to_string(m_roomId));
    return accepted;
}

Room::JoinResult Room::CanEnter(PlayerId playerId, const std::wstring& password) const
{
	LockGuard lock(m_lock);
	return CanEnterLocked(playerId, password);
}

Room::JoinResult Room::Enter(PlayerId playerId, const std::wstring& password)
{
	LockGuard lock(m_lock);

	const JoinResult validationResult = CanEnterLocked(playerId, password);
	if (validationResult != JoinResult::Success)
		return validationResult;

	const EntityId entityId = AllocateEntityIdLocked();
	if (entityId == InvalidEntityId)
		return JoinResult::RoomClosing;

	m_playerIds.push_back(playerId);
	m_readyStates.emplace(playerId, false);
	m_entityIdsByPlayer.emplace(playerId, entityId);
	m_playerIdsByEntity.emplace(entityId, playerId);
	CharacterState state{};
	state.EntityIdentifier = entityId;
	m_characterStates.emplace(entityId, state);
	return JoinResult::Success;
}

Room::LeaveResult Room::Leave(PlayerId playerId)
{
	if (playerId == InvalidPlayerId)
		return LeaveResult::InvalidPlayer;

	ArtworkId carried = InvalidArtworkId;
	{
	LockGuard lock(m_lock);
	const auto player = std::find(m_playerIds.begin(), m_playerIds.end(), playerId);
	if (player == m_playerIds.end())
		return LeaveResult::NotInRoom;

	carried = m_drawingState.GetCarriedArtwork(playerId);
	if (carried != InvalidArtworkId)
		m_drawingState.DropArtwork(playerId, carried);
	m_playerIds.erase(player);
	m_readyStates.erase(playerId);
	const auto entity = m_entityIdsByPlayer.find(playerId);
	if (entity != m_entityIdsByPlayer.end())
	{
		m_playerIdsByEntity.erase(entity->second);
		m_characterStates.erase(entity->second);
		m_entityIdsByPlayer.erase(entity);
	}

	if (m_hostPlayerId == playerId)
		m_hostPlayerId = m_playerIds.empty() ? InvalidPlayerId : m_playerIds.front();
	}
	if (carried != InvalidArtworkId) PublishArtworkOwnership();

	return LeaveResult::Success;
}

Room::JoinResult Room::CanEnterLocked(PlayerId playerId, const std::wstring& password) const
{
	if (m_isClosing || m_state != RoomState::Waiting ||
		m_hostAuthorityService.BlocksNewPlayerLocked())
		return JoinResult::RoomClosing;

	if (playerId == InvalidPlayerId)
		return JoinResult::InvalidPlayer;

	if (std::find(m_playerIds.begin(), m_playerIds.end(), playerId) != m_playerIds.end())
		return JoinResult::AlreadyJoined;

	if (m_playerIds.size() >= m_maxPlayerCount)
		return JoinResult::RoomFull;

	if (m_isPrivate && m_password != password)
		return JoinResult::PasswordMismatch;

	return JoinResult::Success;
}


HostAuthorityRoomAccess Room::GetHostAuthorityRoomAccessLocked() const
{
	return {
		.RoomIdentifier = m_roomId,
		.HostPlayerId = m_hostPlayerId,
		.IsClosing = m_isClosing,
		.State = const_cast<RoomState&>(m_state),
		.PlayerIds = m_playerIds,
		.ReadyStates = m_readyStates,
		.EntityIdsByPlayer = m_entityIdsByPlayer,
		.PlayerIdsByEntity = m_playerIdsByEntity
	};
}

EntityId Room::AllocateEntityIdLocked()
{
	constexpr uint16 CharacterBegin =
		static_cast<uint16>(EntityId::TestCahracter);
	constexpr uint16 CharacterEnd =
		static_cast<uint16>(EntityId::CharacterEnd);
	constexpr uint32 MaximumAttempts = CharacterEnd - CharacterBegin + 1;
	for (uint32 attempt = 0; attempt < MaximumAttempts; ++attempt)
	{
		const EntityId candidate = m_nextEntityId;
		const uint16 candidateValue = static_cast<uint16>(candidate);
		m_nextEntityId = static_cast<EntityId>(
			candidateValue == CharacterEnd
				? CharacterBegin
				: candidateValue + 1);
		if (m_playerIdsByEntity.contains(candidate) == false)
			return candidate;
	}
	return InvalidEntityId;
}

bool Room::TryCloseIfEmpty()
{
	LockGuard lock(m_lock);
	if (m_playerIds.empty() == false)
		return false;

	m_isClosing = true;
	return true;
}

