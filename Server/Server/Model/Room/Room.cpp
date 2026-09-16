#include "pch.h"

#include "Utils/TimeUtils.h"
#include "Threading/Scheduler/Scheduler.h"

#include "Model/Room/Room.h"
#include "Session/SessionManager.h"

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

	return room;

}

/*--------------------------------
				Phase
------------------------------*/
GamePhase Room::GetGamePhase() const
{
	return m_gamePhase;
}

void Room::StartPhase(
	GamePhase phase,
	std::chrono::milliseconds duration
)
{
	if (SetGamePhase(phase)==false)
		return;

	++m_phaseSequence;

	m_phaseEndServerTimeMs =
		TimeUtils::GetUnixTimeMs() + static_cast<uint64> (duration.count());

	const GamePhase expectedPhase = m_gamePhase;
	const uint32 expectedSequence= m_phaseSequence;

	const std::weak_ptr<Room> weakRoom = shared_from_this();

	m_scheduler.ScheduleAfter(
		duration,
		[
			weakRoom,
			expectedPhase,
			expectedSequence
		]()
		{
			const auto room = weakRoom.lock();

			if (room == nullptr)
				return;

			room->PushJob(
				[
					room,
					expectedPhase,
					expectedSequence
				]()
				{
					room->NextPhase(
						expectedPhase,
						expectedSequence
					);
				}
			);
		}
	);
}

void Room::NextPhase(
	GamePhase expectedPhase,
	uint32 expectedSequence
)
{
	if (m_gamePhase != expectedPhase)
		return;
	if (m_phaseSequence != expectedSequence)
		return;

	switch (m_gamePhase)
	{
	case GamePhase::Phase1 :
		StartPhase(
			GamePhase::Phase2,
			std::chrono::seconds(3)//TODO
		);
		break;
	case GamePhase::Phase2:
		StartPhase(
			GamePhase::Phase3,
			std::chrono::seconds(3)//TODO
		);
		break;
	case GamePhase::Phase3:
		//TODO: 게임종료or phase1로 가기
		break;
	default:
		break;
	}
}

bool Room::SetGamePhase(GamePhase gamePhase)
{
	switch (gamePhase)
	{
	case GamePhase::Phase1:
	case GamePhase::Phase2:
	case GamePhase::Phase3:
		break;
	default:
		return false;
	}

	m_gamePhase = gamePhase;
	return true;
}


/*------------------------------
			Draw
----------------------------*/
bool Room::CanDraw(
	PlayerId drawerPlayerId,
	PlayerId targetPlayerId
) const
{
	if (drawerPlayerId == InvalidPlayerId || targetPlayerId == InvalidPlayerId)
		return false;

	switch (m_gamePhase)
	{
	case GamePhase::Phase1:
		return drawerPlayerId == targetPlayerId;

	case GamePhase::Phase2:
		return true;

	case GamePhase::Phase3:
		return false;
		
	default:
		return false;

	}
}

bool Room::CanUndo(
	PlayerId undoPlayerId,
	PlayerId targetPlayerId
) const
{
	if (undoPlayerId == InvalidPlayerId || targetPlayerId == InvalidPlayerId)
		return false;

	switch (m_gamePhase)
	{
	case GamePhase::Phase1:
		return undoPlayerId == targetPlayerId;

	case GamePhase::Phase2:
		return true;

	case GamePhase::Phase3:
		return false;

	default:
		return false;

	}
}

bool Room::CanClear(
	PlayerId clearPlayerId,
	PlayerId targetPlayerId
) const
{
	if (clearPlayerId == InvalidPlayerId || targetPlayerId == InvalidPlayerId)
		return false;

	switch (m_gamePhase)
	{
	case GamePhase::Phase1:
		return clearPlayerId == targetPlayerId;

	case GamePhase::Phase2:
		return clearPlayerId == targetPlayerId;

	case GamePhase::Phase3:
		return false;

	default:
		return false;

	}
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
	m_gameLoopService.Stop();
	_jobQueue.Shutdown();
}

void Room::StartGameLoop(uint32 startServerTick)
{
	m_evaluationService.StartGame(GetPlayerIds());
	m_gameLoopService.Start(startServerTick);
}

void Room::StartGameLoop(
	SessionManager& sessionManager,
	uint32 startServerTick
)
{
	static_cast<void>(startServerTick);
	StartGameLoop(sessionManager);
}

void Room::StartGameLoop(SessionManager& sessionManager)
{
	m_evaluationService.StartGame(GetPlayerIds());

	m_gameLoopService.SetBroadcastContext(*this, sessionManager);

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

		m_gamePhase = GamePhase::Phase1;

		++m_phaseSequence;
		m_phaseEndServerTimeMs = 0;
	}
	m_drawingState.ClearAll();
}

bool Room::CompleteMatch(
	HostAuthorityEndedInfo& endedInfo
)
{
	endedInfo = {};

	const PlayerId hostPlayerId = GetHostPlayerId();

	if (hostPlayerId == InvalidPlayerId)
		return false;

	if (EndHostAuthority(hostPlayerId, endedInfo) == false)
		return false;

	ResetMatchState();

	SetState(RoomState::Waiting);

	return true;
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

void Room::SyncLegacyGamePhase(GameLoopPhase phase)
{
	switch (phase)
	{
	case GameLoopPhase::Daytime:
		SetGamePhase(GamePhase::Phase1);
		break;
	case GameLoopPhase::Night:
		SetGamePhase(GamePhase::Phase2);
		break;
	case GameLoopPhase::Dawn:
	case GameLoopPhase::EvaluationResult:
		SetGamePhase(GamePhase::Phase3);
		break;
	}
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
}



void Room::StartEvaluationRound(
	uint32 gameLoopId,
	uint8 round
)
{
	const std::vector<ArtworkSnapshot> artworks = m_drawingState.CreateArtworkSnapshots();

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
	//TODO 재참가 정책 확정후
	/*if (Contains(evaluatorPlayerId) == false)
		return false;*/

	return m_evaluationService.Submit(
		evaluatorPlayerId,
		gameLoopId,
		round,
		evaluations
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

std::optional<BestArtworkRecord> Room::GetBestArtwork() const
{
	return m_evaluationService.GetBestArtwork();
}

bool Room::PushJob(JobQueue::Job job)
{
	return _jobQueue.Push(std::move(job));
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

	LockGuard lock(m_lock);
	const auto player = std::find(m_playerIds.begin(), m_playerIds.end(), playerId);
	if (player == m_playerIds.end())
		return LeaveResult::NotInRoom;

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

