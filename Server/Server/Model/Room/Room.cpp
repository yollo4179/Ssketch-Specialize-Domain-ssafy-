#include "pch.h"

#include "Model/Room/Room.h"

#include <algorithm>

std::shared_ptr<Room> Room::CreateRoom(
	RoomId roomId,
	const std::wstring& roomTitle,
	uint32 maxPlayerCount,
	uint8 gameModeIdentifier,
	bool isPrivate,
	const std::wstring& password,
	PlayerId hostPlayerId)
{
	if (roomId == InvalidRoomId || hostPlayerId == InvalidPlayerId)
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
		roomTitle,
		maxPlayerCount,
		gameModeIdentifier,
		isPrivate,
		password,
		hostPlayerId)
	);

	if (room->GetEntityId(hostPlayerId) == InvalidEntityId)
		return nullptr;

	return room;

}

Room::Room(
	RoomId roomId,
	const std::wstring& roomTitle,
	uint32 maxPlayerCount,
	uint8 gameModeIdentifier,
	bool isPrivate,
	const std::wstring& password,
	PlayerId hostPlayerId)
	: m_roomId(roomId),
	  m_roomTitle(roomTitle),
	  m_maxPlayerCount(maxPlayerCount),
	  m_gameModeIdentifier(gameModeIdentifier),
	  m_isPrivate(isPrivate),
	  m_password(password),
	  m_hostPlayerId(hostPlayerId),
	  m_playerIds{ hostPlayerId },
	  m_readyStates{ { hostPlayerId, false } }
{
	// Host도 다른 참가자와 동일하게 Room 생성 시점부터 Entity를 가집니다.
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
	_jobQueue.Shutdown();
}

RoomId Room::GetRoomId() const
{
	return m_roomId;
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

uint8 Room::GetGameModeIdentifier() const
{
	return m_gameModeIdentifier;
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

bool Room::StartHostAuthority(
	uint64 contentHash,
	uint32 randomSeed,
	std::span<const PlayerId> expectedPlayerIds,
	HostAuthorityWorldContext& context)
{
	context = {};
	LockGuard lock(m_lock);
	// WaitingRoom 권위 세션은 게임 시작 직전 새 epoch로 교체합니다. 이미 실제
	// 게임 권위 세션이 열린 경우에만 중복 시작으로 거절합니다.
	if ((m_hostAuthorityActive && m_waitingRoomAuthorityActive == false) ||
		m_hostPlayerId == InvalidPlayerId || m_isClosing ||
		m_state != RoomState::Waiting ||
		expectedPlayerIds.size() != m_playerIds.size() ||
		std::equal(
			expectedPlayerIds.begin(),
			expectedPlayerIds.end(),
			m_playerIds.begin()) == false)
	{
		return false;
	}
	for (const PlayerId playerId : m_playerIds)
	{
		if (playerId == m_hostPlayerId)
			continue;
		const auto ready = m_readyStates.find(playerId);
		if (ready == m_readyStates.end() || ready->second == false)
			return false;
	}

	if (m_nextWorldEpoch == 0)
		++m_nextWorldEpoch;
	if (m_nextAuthorityEpoch == 0)
		++m_nextAuthorityEpoch;

	m_hostAuthorityContext = {
		.RoomIdentifier = m_roomId,
		.WorldEpoch = m_nextWorldEpoch++,
		.AuthorityEpoch = m_nextAuthorityEpoch++
	};
	m_authorityHostPlayerId = m_hostPlayerId;
	m_hostAuthorityActive = true;
	m_waitingRoomAuthorityActive = false;
	ClearHostAuthorityMirrorLocked();
	m_authorityContentHash = contentHash;
	m_authorityRandomSeed = randomSeed;
	m_state = RoomState::Loading;
	context = m_hostAuthorityContext;
	return true;
}

bool Room::ConfigureWaitingRoomAuthority(
	uint64 contentHash,
	uint32 randomSeed,
	std::span<const PlayerId> expectedPlayerIds,
	bool forceNewContext,
	HostAuthorityWorldContext& context)
{
	context = {};
	LockGuard lock(m_lock);
	if (m_hostPlayerId == InvalidPlayerId || m_isClosing ||
		m_state != RoomState::Waiting ||
		(m_hostAuthorityActive && m_waitingRoomAuthorityActive == false) ||
		expectedPlayerIds.size() != m_playerIds.size() ||
		std::equal(
			expectedPlayerIds.begin(),
			expectedPlayerIds.end(),
			m_playerIds.begin()) == false)
	{
		return false;
	}

	// capability 재통지가 같은 명단에 대해 들어온 경우에는 현재 context를 그대로
	// 다시 보냅니다. 반면 입장/퇴장 호출부는 forceNewContext=true로 이전 명단의
	// UDP가 새 캐릭터 집합에 적용되지 않게 합니다.
	if (m_hostAuthorityActive && forceNewContext == false)
	{
		context = m_hostAuthorityContext;
		return true;
	}

	if (m_nextWorldEpoch == 0)
		++m_nextWorldEpoch;
	if (m_nextAuthorityEpoch == 0)
		++m_nextAuthorityEpoch;

	m_hostAuthorityContext = {
		.RoomIdentifier = m_roomId,
		.WorldEpoch = m_nextWorldEpoch++,
		.AuthorityEpoch = m_nextAuthorityEpoch++
	};
	m_authorityHostPlayerId = m_hostPlayerId;
	m_hostAuthorityActive = true;
	m_waitingRoomAuthorityActive = true;
	ClearHostAuthorityMirrorLocked();
	m_authorityContentHash = contentHash;
	m_authorityRandomSeed = randomSeed;

	// WaitingRoom은 이미 로드된 씬이라 별도 ready barrier를 두지 않습니다. 방 명단과
	// prefab은 TCP 응답/알림으로 먼저 전달하고 곧바로 9105를 보내 이동을 시작합니다.
	m_authoritySimulationStarted = true;
	m_lastHostSnapshotServerTick = GetTickCount();
	context = m_hostAuthorityContext;
	return true;
}

bool Room::StartLegacyGame(std::span<const PlayerId> expectedPlayerIds)
{
	LockGuard lock(m_lock);
	if (m_isClosing || m_hostAuthorityActive || m_state != RoomState::Waiting ||
		expectedPlayerIds.size() != m_playerIds.size() ||
		std::equal(
			expectedPlayerIds.begin(),
			expectedPlayerIds.end(),
			m_playerIds.begin()) == false)
	{
		return false;
	}
	for (const PlayerId playerId : m_playerIds)
	{
		if (playerId == m_hostPlayerId)
			continue;
		const auto ready = m_readyStates.find(playerId);
		if (ready == m_readyStates.end() || ready->second == false)
			return false;
	}
	m_state = RoomState::Loading;
	return true;
}

bool Room::EndHostAuthority(
	PlayerId expectedHostPlayerId,
	HostAuthorityEndedInfo& endedInfo)
{
	endedInfo = {};
	LockGuard lock(m_lock);
	if (m_hostAuthorityActive == false ||
		expectedHostPlayerId == InvalidPlayerId ||
		expectedHostPlayerId != m_authorityHostPlayerId)
	{
		return false;
	}
	EndHostAuthorityLocked(endedInfo);
	return true;
}

bool Room::EndHostAuthorityIfStalled(
	uint32 serverTick,
	uint32 timeoutMilliseconds,
	HostAuthorityEndedInfo& endedInfo)
{
	endedInfo = {};
	LockGuard lock(m_lock);
	if (m_hostAuthorityActive == false || m_waitingRoomAuthorityActive ||
		m_authoritySimulationStarted == false ||
		timeoutMilliseconds == 0 ||
		serverTick - m_lastHostSnapshotServerTick < timeoutMilliseconds)
	{
		return false;
	}
	EndHostAuthorityLocked(endedInfo);
	return true;
}

bool Room::IsHostAuthorityActive() const
{
	LockGuard lock(m_lock);
	return m_hostAuthorityActive;
}

bool Room::IsWaitingRoomAuthorityActive() const
{
	LockGuard lock(m_lock);
	return m_hostAuthorityActive && m_waitingRoomAuthorityActive;
}

HostAuthorityWorldContext Room::GetHostAuthorityContext() const
{
	LockGuard lock(m_lock);
	return m_hostAuthorityActive
		? m_hostAuthorityContext
		: HostAuthorityWorldContext{};
}

bool Room::ValidateHostAuthorityInput(
	const HostAuthorityWorldContext& context,
	PlayerId playerId,
	EntityId actorEntityId) const
{
	LockGuard lock(m_lock);
	if (ValidateHostAuthorityContextLocked(context) == false ||
		playerId == InvalidPlayerId)
	{
		return false;
	}

	const auto actor = m_entityIdsByPlayer.find(playerId);
	return actor != m_entityIdsByPlayer.end() && actor->second == actorEntityId;
}

bool Room::ValidateHostAuthoritySource(
	const HostAuthorityWorldContext& context,
	PlayerId playerId,
	bool requireHost) const
{
	LockGuard lock(m_lock);
	if (ValidateHostAuthorityContextLocked(context) == false ||
		playerId == InvalidPlayerId)
	{
		return false;
	}

	if (requireHost)
		return playerId == m_authorityHostPlayerId;
	return m_entityIdsByPlayer.contains(playerId);
}

HostAuthorityMutationResult Room::AcceptHostSnapshot(
	const HostAuthorityWorldContext& context,
	PlayerId hostPlayerId,
	uint32 snapshotId,
	uint32 hostTick,
	uint8 partIndex,
	uint8 partCount,
	std::span<const EntityId> characterEntityIds)
{
	LockGuard lock(m_lock);
	if (ValidateHostAuthorityContextLocked(context) == false ||
		hostPlayerId != m_authorityHostPlayerId ||
		partCount == 0 || partCount > 32 || partIndex >= partCount)
	{
		return HostAuthorityMutationResult::Rejected;
	}

	for (const EntityId entityId : characterEntityIds)
	{
		if (m_playerIdsByEntity.contains(entityId) == false)
			return HostAuthorityMutationResult::Rejected;
	}

	if (m_hasHostSnapshot)
	{
		if (hostTick == m_latestHostTick)
		{
			if (snapshotId != m_latestSnapshotId ||
				partCount != m_latestSnapshotPartCount)
			{
				return HostAuthorityMutationResult::Rejected;
			}
		}
		else if (IsNewerSerial(hostTick, m_latestHostTick) == false)
		{
			return HostAuthorityMutationResult::Rejected;
		}
		else
		{
			m_latestHostTick = hostTick;
			m_latestSnapshotId = snapshotId;
			m_latestSnapshotPartCount = partCount;
			m_latestSnapshotPartMask = 0;
		}
	}
	else
	{
		m_hasHostSnapshot = true;
		m_latestHostTick = hostTick;
		m_latestSnapshotId = snapshotId;
		m_latestSnapshotPartCount = partCount;
		m_latestSnapshotPartMask = 0;
	}

	const uint32 partBit = uint32{ 1 } << partIndex;
	if ((m_latestSnapshotPartMask & partBit) != 0)
	{
		m_lastHostSnapshotServerTick = GetTickCount();
		return HostAuthorityMutationResult::Duplicate;
	}
	m_latestSnapshotPartMask |= partBit;
	m_lastHostSnapshotServerTick = GetTickCount();
	return HostAuthorityMutationResult::Accepted;
}

HostAuthorityMutationResult Room::AcceptHostObjectSpawn(
	const HostAuthorityWorldContext& context,
	PlayerId hostPlayerId,
	EntityId entityId,
	EntityId ownerEntityId,
	uint32 revision,
	uint64 fingerprint)
{
	LockGuard lock(m_lock);
	const uint16 entityValue = static_cast<uint16>(entityId);
	if (ValidateHostAuthorityContextLocked(context) == false ||
		hostPlayerId != m_authorityHostPlayerId ||
		entityValue < DynamicEntityIdBase ||
		(ownerEntityId != InvalidEntityId &&
			m_playerIdsByEntity.contains(ownerEntityId) == false))
	{
		return HostAuthorityMutationResult::Rejected;
	}

	const auto found = m_authorityEntities.find(entityId);
	if (found != m_authorityEntities.end())
	{
		const AuthorityEntityMirror& mirror = found->second;
		return mirror.Active && mirror.Revision == revision &&
			mirror.Fingerprint == fingerprint
			? HostAuthorityMutationResult::Duplicate
			: HostAuthorityMutationResult::Rejected;
	}

	m_authorityEntities.emplace(
		entityId,
		AuthorityEntityMirror{
			.Revision = revision,
			.Fingerprint = fingerprint,
			.Active = true
		});
	return HostAuthorityMutationResult::Accepted;
}

HostAuthorityMutationResult Room::AcceptHostObjectDespawn(
	const HostAuthorityWorldContext& context,
	PlayerId hostPlayerId,
	EntityId entityId,
	uint32 revision,
	uint64 fingerprint)
{
	LockGuard lock(m_lock);
	if (ValidateHostAuthorityContextLocked(context) == false ||
		hostPlayerId != m_authorityHostPlayerId)
	{
		return HostAuthorityMutationResult::Rejected;
	}

	const auto found = m_authorityEntities.find(entityId);
	if (found == m_authorityEntities.end())
		return HostAuthorityMutationResult::Rejected;

	AuthorityEntityMirror& mirror = found->second;
	if (mirror.Active == false)
	{
		return mirror.Revision == revision && mirror.Fingerprint == fingerprint
			? HostAuthorityMutationResult::Duplicate
			: HostAuthorityMutationResult::Rejected;
	}
	if (IsNewerSerial(revision, mirror.Revision) == false)
		return HostAuthorityMutationResult::Rejected;

	mirror.Revision = revision;
	mirror.Fingerprint = fingerprint;
	mirror.Active = false;
	return HostAuthorityMutationResult::Accepted;
}

HostAuthorityMutationResult Room::AcceptObjectInteractionRequest(
	const HostAuthorityWorldContext& context,
	PlayerId playerId,
	uint64 requestIdentifier,
	uint64 fingerprint,
	EntityId& actorEntityId,
	uint64& ingressOrder)
{
	actorEntityId = InvalidEntityId;
	ingressOrder = 0;
	LockGuard lock(m_lock);
	if (ValidateHostAuthorityContextLocked(context) == false ||
		playerId == InvalidPlayerId || requestIdentifier == 0)
	{
		return HostAuthorityMutationResult::Rejected;
	}

	const auto actor = m_entityIdsByPlayer.find(playerId);
	if (actor == m_entityIdsByPlayer.end())
		return HostAuthorityMutationResult::Rejected;

	actorEntityId = actor->second;
	auto& requests = m_authorityObjectRequests[actorEntityId];
	const auto found = requests.find(requestIdentifier);
	if (found != requests.end())
	{
		ingressOrder = found->second.IngressOrder;
		return found->second.Fingerprint == fingerprint
			? HostAuthorityMutationResult::Duplicate
			: HostAuthorityMutationResult::Rejected;
	}

	ingressOrder = m_nextAuthorityIngressOrder++;
	requests.emplace(
		requestIdentifier,
		AuthorityObjectRequestMirror{
			.Fingerprint = fingerprint,
			.IngressOrder = ingressOrder
		});
	return HostAuthorityMutationResult::Accepted;
}

HostAuthorityMutationResult Room::AcceptHostObjectStateCommit(
	const HostAuthorityWorldContext& context,
	PlayerId hostPlayerId,
	EntityId actorEntityId,
	uint64 requestIdentifier,
	uint32 commitSequence,
	EntityId objectEntityId,
	uint32 objectRevision,
	uint64 fingerprint)
{
	LockGuard lock(m_lock);
	if (ValidateHostAuthorityContextLocked(context) == false ||
		hostPlayerId != m_authorityHostPlayerId ||
		actorEntityId == InvalidEntityId || requestIdentifier == 0 ||
		commitSequence == 0 || objectEntityId == InvalidEntityId || objectRevision == 0)
	{
		return HostAuthorityMutationResult::Rejected;
	}

	const auto requestGroup = m_authorityObjectRequests.find(actorEntityId);
	if (requestGroup == m_authorityObjectRequests.end())
		return HostAuthorityMutationResult::Rejected;
	const auto request = requestGroup->second.find(requestIdentifier);
	if (request == requestGroup->second.end())
		return HostAuthorityMutationResult::Rejected;

	AuthorityObjectRequestMirror& requestMirror = request->second;
	if (requestMirror.Committed)
	{
		return requestMirror.CommittedSequence == commitSequence &&
			requestMirror.CommitFingerprint == fingerprint
			? HostAuthorityMutationResult::Duplicate
			: HostAuthorityMutationResult::Rejected;
	}
	if (m_lastObjectCommitSequence != 0 &&
		IsNewerSerial(commitSequence, m_lastObjectCommitSequence) == false)
	{
		return HostAuthorityMutationResult::Rejected;
	}

	const auto object = m_authorityEntities.find(objectEntityId);
	if (object == m_authorityEntities.end() || object->second.Active == false ||
		IsNewerSerial(objectRevision, object->second.Revision) == false)
	{
		return HostAuthorityMutationResult::Rejected;
	}

	object->second.Revision = objectRevision;
	object->second.Fingerprint = fingerprint;
	requestMirror.Committed = true;
	requestMirror.CommittedSequence = commitSequence;
	requestMirror.CommitFingerprint = fingerprint;
	m_lastObjectCommitSequence = commitSequence;
	return HostAuthorityMutationResult::Accepted;
}

bool Room::ValidateHostObjectInteractionResult(
	const HostAuthorityWorldContext& context,
	PlayerId hostPlayerId,
	EntityId actorEntityId,
	uint64 requestIdentifier,
	uint32 committedSequence)
{
	LockGuard lock(m_lock);
	if (ValidateHostAuthorityContextLocked(context) == false ||
		hostPlayerId != m_authorityHostPlayerId ||
		actorEntityId == InvalidEntityId || requestIdentifier == 0)
	{
		return false;
	}
	const auto requestGroup = m_authorityObjectRequests.find(actorEntityId);
	if (requestGroup == m_authorityObjectRequests.end())
		return false;
	const auto request = requestGroup->second.find(requestIdentifier);
	if (request == requestGroup->second.end())
		return false;
	return committedSequence == 0 ||
		(request->second.Committed &&
			request->second.CommittedSequence == committedSequence);
}

HostAuthorityMutationResult Room::AcceptHostStateEffect(
	const HostAuthorityWorldContext& context,
	PlayerId hostPlayerId,
	uint32 effectInstanceId,
	EntityId targetEntityId,
	EntityId sourceEntityId,
	uint64 fingerprint)
{
	LockGuard lock(m_lock);
	if (ValidateHostAuthorityContextLocked(context) == false ||
		hostPlayerId != m_authorityHostPlayerId || effectInstanceId == 0 ||
		IsKnownAuthorityEntityLocked(targetEntityId) == false ||
		(sourceEntityId != InvalidEntityId &&
			IsKnownAuthorityEntityLocked(sourceEntityId) == false))
	{
		return HostAuthorityMutationResult::Rejected;
	}

	const auto found = m_authorityEffects.find(effectInstanceId);
	if (found != m_authorityEffects.end())
	{
		const AuthorityEffectMirror& mirror = found->second;
		return mirror.Active && mirror.TargetEntityId == targetEntityId &&
			mirror.Fingerprint == fingerprint
			? HostAuthorityMutationResult::Duplicate
			: HostAuthorityMutationResult::Rejected;
	}

	m_authorityEffects.emplace(
		effectInstanceId,
		AuthorityEffectMirror{
			.TargetEntityId = targetEntityId,
			.Fingerprint = fingerprint,
			.Active = true
		});
	return HostAuthorityMutationResult::Accepted;
}

HostAuthorityMutationResult Room::AcceptHostStateEffectRemoval(
	const HostAuthorityWorldContext& context,
	PlayerId hostPlayerId,
	uint32 effectInstanceId,
	EntityId targetEntityId,
	uint64 fingerprint)
{
	LockGuard lock(m_lock);
	if (ValidateHostAuthorityContextLocked(context) == false ||
		hostPlayerId != m_authorityHostPlayerId || effectInstanceId == 0)
	{
		return HostAuthorityMutationResult::Rejected;
	}

	const auto found = m_authorityEffects.find(effectInstanceId);
	if (found == m_authorityEffects.end() ||
		found->second.TargetEntityId != targetEntityId)
	{
		return HostAuthorityMutationResult::Rejected;
	}

	AuthorityEffectMirror& mirror = found->second;
	if (mirror.Active == false)
	{
		return mirror.Fingerprint == fingerprint
			? HostAuthorityMutationResult::Duplicate
			: HostAuthorityMutationResult::Rejected;
	}
	mirror.Active = false;
	mirror.Fingerprint = fingerprint;
	return HostAuthorityMutationResult::Accepted;
}

HostAuthorityMutationResult Room::AcceptHostLifecycle(
	const HostAuthorityWorldContext& context,
	PlayerId hostPlayerId,
	uint32 lifecycleRevision,
	uint8 phase,
	uint64 fingerprint)
{
	LockGuard lock(m_lock);
	if (ValidateHostAuthorityContextLocked(context) == false ||
		hostPlayerId != m_authorityHostPlayerId || phase > 5)
	{
		return HostAuthorityMutationResult::Rejected;
	}

	if (m_hasLifecycle)
	{
		if (lifecycleRevision == m_lifecycleRevision)
		{
			return fingerprint == m_lifecycleFingerprint
				? HostAuthorityMutationResult::Duplicate
				: HostAuthorityMutationResult::Rejected;
		}
		if (IsNewerSerial(lifecycleRevision, m_lifecycleRevision) == false)
			return HostAuthorityMutationResult::Rejected;
	}

	m_hasLifecycle = true;
	m_lifecycleRevision = lifecycleRevision;
	m_lifecycleFingerprint = fingerprint;
	return HostAuthorityMutationResult::Accepted;
}

bool Room::AcceptHostLifecycleReady(
	const HostAuthorityWorldContext& context,
	PlayerId playerId,
	uint32 lifecycleRevision,
	uint32 baselineRevision,
	bool isReady,
	EntityId& actorEntityId)
{
	actorEntityId = InvalidEntityId;
	LockGuard lock(m_lock);
	if (ValidateHostAuthorityContextLocked(context) == false ||
		playerId == InvalidPlayerId ||
		(m_hasLifecycle && lifecycleRevision != m_lifecycleRevision))
	{
		return false;
	}

	const auto actor = m_entityIdsByPlayer.find(playerId);
	if (actor == m_entityIdsByPlayer.end())
		return false;
	actorEntityId = actor->second;
	m_authorityReady[actorEntityId] = {
		.LifecycleRevision = lifecycleRevision,
		.BaselineRevision = baselineRevision,
		.IsReady = isReady
	};
	return true;
}

bool Room::AcceptHostSimulationReady(
	const HostAuthorityWorldContext& context,
	PlayerId playerId,
	uint64 contentHash,
	bool& simulationStarted,
	uint32& randomSeed)
{
	simulationStarted = false;
	randomSeed = 0;
	LockGuard lock(m_lock);
	if (ValidateHostAuthorityContextLocked(context) == false ||
		playerId == InvalidPlayerId ||
		m_entityIdsByPlayer.contains(playerId) == false ||
		contentHash != m_authorityContentHash)
	{
		return false;
	}

	m_authoritySimulationReadyPlayers.insert(playerId);
	if (m_authoritySimulationStarted == false &&
		m_authoritySimulationReadyPlayers.size() == m_playerIds.size())
	{
		m_authoritySimulationStarted = true;
		m_lastHostSnapshotServerTick = GetTickCount();
		simulationStarted = true;
		randomSeed = m_authorityRandomSeed;
	}
	return true;
}

uint64 Room::NextHostAuthorityIngressOrder(
	const HostAuthorityWorldContext& context,
	PlayerId playerId)
{
	LockGuard lock(m_lock);
	if (ValidateHostAuthorityContextLocked(context) == false ||
		m_entityIdsByPlayer.contains(playerId) == false)
	{
		return 0;
	}

	const uint64 order = m_nextAuthorityIngressOrder++;
	if (m_nextAuthorityIngressOrder == 0)
		m_nextAuthorityIngressOrder = 1;
	return order;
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
		// TCP Room 퇴장과 동시에 UDP lookup 및 snapshot 상태도 제거합니다.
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
	// WaitingRoom용 권위 세션은 참가자가 드나드는 동안에도 유지됩니다. 입장 성공 뒤
	// 새 context를 배포해 기존 명단의 UDP를 fence합니다. 실제 게임 권위 세션에는
	// 계속 입장할 수 없습니다.
	if (m_isClosing || m_state != RoomState::Waiting ||
		(m_hostAuthorityActive && m_waitingRoomAuthorityActive == false))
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

EntityId Room::AllocateEntityIdLocked()
{
	// 캐릭터 예약 영역 1~999 안에서만 발급하고, 한 바퀴를 돌기 전에는 해제 번호를 재사용하지 않습니다.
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

bool Room::ValidateHostAuthorityContextLocked(
	const HostAuthorityWorldContext& context) const
{
	return m_hostAuthorityActive &&
		context == m_hostAuthorityContext &&
		context.RoomIdentifier == m_roomId;
}

bool Room::IsKnownAuthorityEntityLocked(EntityId entityId) const
{
	if (entityId == InvalidEntityId)
		return false;
	if (m_playerIdsByEntity.contains(entityId))
		return true;
	const auto entity = m_authorityEntities.find(entityId);
	return entity != m_authorityEntities.end() && entity->second.Active;
}

void Room::ClearHostAuthorityMirrorLocked()
{
	m_hasHostSnapshot = false;
	m_latestHostTick = 0;
	m_latestSnapshotId = 0;
	m_latestSnapshotPartCount = 0;
	m_latestSnapshotPartMask = 0;
	m_hasLifecycle = false;
	m_lifecycleRevision = 0;
	m_lifecycleFingerprint = 0;
	m_authorityEntities.clear();
	m_authorityEffects.clear();
	m_authorityReady.clear();
	m_authorityObjectRequests.clear();
	m_lastObjectCommitSequence = 0;
	m_authorityContentHash = 0;
	m_authorityRandomSeed = 0;
	m_authoritySimulationStarted = false;
	m_authoritySimulationReadyPlayers.clear();
	m_nextAuthorityIngressOrder = 1;
	m_lastHostSnapshotServerTick = 0;
}

void Room::EndHostAuthorityLocked(HostAuthorityEndedInfo& endedInfo)
{
	endedInfo.Context = m_hostAuthorityContext;
	endedInfo.LifecycleRevision = m_hasLifecycle
		? m_lifecycleRevision + 1
		: 1;
	if (endedInfo.LifecycleRevision == 0)
		endedInfo.LifecycleRevision = 1;
	endedInfo.LastHostTick = m_latestHostTick;

	m_hostAuthorityActive = false;
	m_waitingRoomAuthorityActive = false;
	m_authorityHostPlayerId = InvalidPlayerId;
	m_hostAuthorityContext = {};
	m_state = RoomState::Finished;
	ClearHostAuthorityMirrorLocked();
}

bool Room::IsNewerSerial(uint32 candidate, uint32 current)
{
	const uint32 delta = candidate - current;
	return delta != 0 && delta < 0x80000000u;
}
