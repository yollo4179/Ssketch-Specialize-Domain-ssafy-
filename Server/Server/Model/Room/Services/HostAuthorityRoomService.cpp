#include "pch.h"

#include "Model/Room/Services/HostAuthorityRoomService.h"
#include "Model/Room/Room.h"

#include <algorithm>

bool HostAuthorityRoomService::IsActiveLocked() const noexcept
{
    return _active;
}

bool HostAuthorityRoomService::BlocksNewPlayerLocked() const noexcept
{
    return _active && _waitingRoomActive == false;
}

bool HostAuthorityRoomService::Start(
	const HostAuthorityRoomAccess& room,
	uint64 contentHash,
	uint32 randomSeed,
	std::span<const PlayerId> expectedPlayerIds,
	HostAuthorityWorldContext& context)
{
	context = {};
	if ((_active && _waitingRoomActive == false) ||
		room.HostPlayerId == InvalidPlayerId || room.IsClosing ||
		room.State != RoomState::Waiting ||
		expectedPlayerIds.size() != room.PlayerIds.size() ||
		std::equal(
			expectedPlayerIds.begin(),
			expectedPlayerIds.end(),
			room.PlayerIds.begin()) == false)
	{
		return false;
	}
	for (const PlayerId playerId : room.PlayerIds)
	{
		if (playerId == room.HostPlayerId)
			continue;
		const auto ready = room.ReadyStates.find(playerId);
		if (ready == room.ReadyStates.end() || ready->second == false)
			return false;
	}

	if (_nextWorldEpoch == 0)
		++_nextWorldEpoch;
	if (_nextAuthorityEpoch == 0)
		++_nextAuthorityEpoch;

	_context = {
		.RoomIdentifier = room.RoomIdentifier,
		.WorldEpoch = _nextWorldEpoch++,
		.AuthorityEpoch = _nextAuthorityEpoch++
	};
	_hostPlayerId = room.HostPlayerId;
	_active = true;
	_waitingRoomActive = false;
	ClearMirrorLocked();
	_contentHash = contentHash;
	_randomSeed = randomSeed;
	room.State = RoomState::Loading;
	context = _context;
	return true;
}

bool HostAuthorityRoomService::ConfigureWaitingRoom(
	const HostAuthorityRoomAccess& room,
	uint64 contentHash,
	uint32 randomSeed,
	std::span<const PlayerId> expectedPlayerIds,
	bool forceNewContext,
	HostAuthorityWorldContext& context)
{
	context = {};
	if (room.HostPlayerId == InvalidPlayerId || room.IsClosing ||
		room.State != RoomState::Waiting ||
		(_active && _waitingRoomActive == false) ||
		expectedPlayerIds.size() != room.PlayerIds.size() ||
		std::equal(
			expectedPlayerIds.begin(),
			expectedPlayerIds.end(),
			room.PlayerIds.begin()) == false)
	{
		return false;
	}
	if (_active && forceNewContext == false)
	{
		context = _context;
		return true;
	}

	if (_nextWorldEpoch == 0)
		++_nextWorldEpoch;
	if (_nextAuthorityEpoch == 0)
		++_nextAuthorityEpoch;

	_context = {
		.RoomIdentifier = room.RoomIdentifier,
		.WorldEpoch = _nextWorldEpoch++,
		.AuthorityEpoch = _nextAuthorityEpoch++
	};
	_hostPlayerId = room.HostPlayerId;
	_active = true;
	_waitingRoomActive = true;
	ClearMirrorLocked();
	_contentHash = contentHash;
	_randomSeed = randomSeed;
	_simulationStarted = true;
	_lastSnapshotServerTick = GetTickCount();
	context = _context;
	return true;
}

bool HostAuthorityRoomService::End(
	const HostAuthorityRoomAccess& room,
	PlayerId expectedHostPlayerId,
	HostAuthorityEndedInfo& endedInfo)
{
	endedInfo = {};
	if (_active == false ||
		expectedHostPlayerId == InvalidPlayerId ||
		expectedHostPlayerId != _hostPlayerId)
	{
		return false;
	}
	EndLocked(room, endedInfo);
	return true;
}

bool HostAuthorityRoomService::EndIfStalled(
	const HostAuthorityRoomAccess& room,
	uint32 serverTick,
	uint32 timeoutMilliseconds,
	HostAuthorityEndedInfo& endedInfo)
{
	endedInfo = {};
	if (_active == false || _waitingRoomActive ||
		_simulationStarted == false ||
		timeoutMilliseconds == 0 ||
		serverTick - _lastSnapshotServerTick < timeoutMilliseconds)
	{
		return false;
	}
	EndLocked(room, endedInfo);
	return true;
}

bool HostAuthorityRoomService::IsActive() const
{
	return _active;
}

bool HostAuthorityRoomService::IsWaitingRoomActive() const
{
	return _active && _waitingRoomActive;
}

HostAuthorityWorldContext HostAuthorityRoomService::GetContext() const
{
	return _active
		? _context
		: HostAuthorityWorldContext{};
}

bool HostAuthorityRoomService::ValidateInput(
	const HostAuthorityRoomAccess& room,
	const HostAuthorityWorldContext& context,
	PlayerId playerId,
	EntityId actorEntityId) const
{
	if (ValidateContextLocked(room, context) == false ||
		playerId == InvalidPlayerId)
	{
		return false;
	}

	const auto actor = room.EntityIdsByPlayer.find(playerId);
	return actor != room.EntityIdsByPlayer.end() && actor->second == actorEntityId;
}

bool HostAuthorityRoomService::ValidateSource(
	const HostAuthorityRoomAccess& room,
	const HostAuthorityWorldContext& context,
	PlayerId playerId,
	bool requireHost) const
{
	if (ValidateContextLocked(room, context) == false ||
		playerId == InvalidPlayerId)
	{
		return false;
	}

	if (requireHost)
		return playerId == _hostPlayerId;
	return room.EntityIdsByPlayer.contains(playerId);
}

HostAuthorityMutationResult HostAuthorityRoomService::AcceptSnapshot(
	const HostAuthorityRoomAccess& room,
	const HostAuthorityWorldContext& context,
	PlayerId hostPlayerId,
	uint32 snapshotId,
	uint32 hostTick,
	uint8 partIndex,
	uint8 partCount,
	std::span<const EntityId> characterEntityIds)
{
	if (ValidateContextLocked(room, context) == false ||
		hostPlayerId != _hostPlayerId ||
		partCount == 0 || partCount > 32 || partIndex >= partCount)
	{
		return HostAuthorityMutationResult::Rejected;
	}

	for (const EntityId entityId : characterEntityIds)
	{
		if (room.PlayerIdsByEntity.contains(entityId) == false)
			return HostAuthorityMutationResult::Rejected;
	}

	if (_hasSnapshot)
	{
		if (hostTick == _latestHostTick)
		{
			if (snapshotId != _latestSnapshotId ||
				partCount != _latestSnapshotPartCount)
			{
				return HostAuthorityMutationResult::Rejected;
			}
		}
		else if (IsNewerSerial(hostTick, _latestHostTick) == false)
		{
			return HostAuthorityMutationResult::Rejected;
		}
		else
		{
			_latestHostTick = hostTick;
			_latestSnapshotId = snapshotId;
			_latestSnapshotPartCount = partCount;
			_latestSnapshotPartMask = 0;
		}
	}
	else
	{
		_hasSnapshot = true;
		_latestHostTick = hostTick;
		_latestSnapshotId = snapshotId;
		_latestSnapshotPartCount = partCount;
		_latestSnapshotPartMask = 0;
	}

	const uint32 partBit = uint32{ 1 } << partIndex;
	if ((_latestSnapshotPartMask & partBit) != 0)
	{
		_lastSnapshotServerTick = GetTickCount();
		return HostAuthorityMutationResult::Duplicate;
	}
	_latestSnapshotPartMask |= partBit;
	_lastSnapshotServerTick = GetTickCount();
	return HostAuthorityMutationResult::Accepted;
}

HostAuthorityMutationResult HostAuthorityRoomService::AcceptObjectSpawn(
	const HostAuthorityRoomAccess& room,
	const HostAuthorityWorldContext& context,
	PlayerId hostPlayerId,
	EntityId entityId,
	EntityId ownerEntityId,
	uint32 revision,
	uint64 fingerprint)
{
	const uint16 entityValue = static_cast<uint16>(entityId);
	if (ValidateContextLocked(room, context) == false ||
		hostPlayerId != _hostPlayerId ||
		entityValue < DynamicEntityIdBase ||
		(ownerEntityId != InvalidEntityId &&
			room.PlayerIdsByEntity.contains(ownerEntityId) == false))
	{
		return HostAuthorityMutationResult::Rejected;
	}

	const auto found = _entities.find(entityId);
	if (found != _entities.end())
	{
		const HostAuthorityEntityMirror& mirror = found->second;
		return mirror.Active && mirror.Revision == revision &&
			mirror.Fingerprint == fingerprint
			? HostAuthorityMutationResult::Duplicate
			: HostAuthorityMutationResult::Rejected;
	}

	_entities.emplace(
		entityId,
		HostAuthorityEntityMirror{
			.Revision = revision,
			.Fingerprint = fingerprint,
			.Active = true
		});
	return HostAuthorityMutationResult::Accepted;
}

HostAuthorityMutationResult HostAuthorityRoomService::AcceptObjectDespawn(
	const HostAuthorityRoomAccess& room,
	const HostAuthorityWorldContext& context,
	PlayerId hostPlayerId,
	EntityId entityId,
	uint32 revision,
	uint64 fingerprint)
{
	if (ValidateContextLocked(room, context) == false ||
		hostPlayerId != _hostPlayerId)
	{
		return HostAuthorityMutationResult::Rejected;
	}

	const auto found = _entities.find(entityId);
	if (found == _entities.end())
		return HostAuthorityMutationResult::Rejected;

	HostAuthorityEntityMirror& mirror = found->second;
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

HostAuthorityMutationResult HostAuthorityRoomService::AcceptStateEffect(
	const HostAuthorityRoomAccess& room,
	const HostAuthorityWorldContext& context,
	PlayerId hostPlayerId,
	uint32 effectInstanceId,
	EntityId targetEntityId,
	EntityId sourceEntityId,
	uint64 fingerprint)
{
	if (ValidateContextLocked(room, context) == false ||
		hostPlayerId != _hostPlayerId || effectInstanceId == 0 ||
		IsKnownEntityLocked(room, targetEntityId) == false ||
		(sourceEntityId != InvalidEntityId &&
			IsKnownEntityLocked(room, sourceEntityId) == false))
	{
		return HostAuthorityMutationResult::Rejected;
	}

	const auto found = _effects.find(effectInstanceId);
	if (found != _effects.end())
	{
		const HostAuthorityEffectMirror& mirror = found->second;
		return mirror.Active && mirror.TargetEntityId == targetEntityId &&
			mirror.Fingerprint == fingerprint
			? HostAuthorityMutationResult::Duplicate
			: HostAuthorityMutationResult::Rejected;
	}

	_effects.emplace(
		effectInstanceId,
		HostAuthorityEffectMirror{
			.TargetEntityId = targetEntityId,
			.Fingerprint = fingerprint,
			.Active = true
		});
	return HostAuthorityMutationResult::Accepted;
}

HostAuthorityMutationResult HostAuthorityRoomService::AcceptStateEffectRemoval(
	const HostAuthorityRoomAccess& room,
	const HostAuthorityWorldContext& context,
	PlayerId hostPlayerId,
	uint32 effectInstanceId,
	EntityId targetEntityId,
	uint64 fingerprint)
{
	if (ValidateContextLocked(room, context) == false ||
		hostPlayerId != _hostPlayerId || effectInstanceId == 0)
	{
		return HostAuthorityMutationResult::Rejected;
	}

	const auto found = _effects.find(effectInstanceId);
	if (found == _effects.end() ||
		found->second.TargetEntityId != targetEntityId)
	{
		return HostAuthorityMutationResult::Rejected;
	}

	HostAuthorityEffectMirror& mirror = found->second;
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

HostAuthorityMutationResult HostAuthorityRoomService::AcceptLifecycle(
	const HostAuthorityRoomAccess& room,
	const HostAuthorityWorldContext& context,
	PlayerId hostPlayerId,
	uint32 lifecycleRevision,
	uint8 phase,
	uint64 fingerprint)
{
	if (ValidateContextLocked(room, context) == false ||
		hostPlayerId != _hostPlayerId || phase > 5)
	{
		return HostAuthorityMutationResult::Rejected;
	}

	if (_hasLifecycle)
	{
		if (lifecycleRevision == _lifecycleRevision)
		{
			return fingerprint == _lifecycleFingerprint
				? HostAuthorityMutationResult::Duplicate
				: HostAuthorityMutationResult::Rejected;
		}
		if (IsNewerSerial(lifecycleRevision, _lifecycleRevision) == false)
			return HostAuthorityMutationResult::Rejected;
	}

	_hasLifecycle = true;
	_lifecycleRevision = lifecycleRevision;
	_lifecycleFingerprint = fingerprint;
	return HostAuthorityMutationResult::Accepted;
}

bool HostAuthorityRoomService::AcceptLifecycleReady(
	const HostAuthorityRoomAccess& room,
	const HostAuthorityWorldContext& context,
	PlayerId playerId,
	uint32 lifecycleRevision,
	uint32 baselineRevision,
	bool isReady,
	EntityId& actorEntityId)
{
	actorEntityId = InvalidEntityId;
	if (ValidateContextLocked(room, context) == false ||
		playerId == InvalidPlayerId ||
		(_hasLifecycle && lifecycleRevision != _lifecycleRevision))
	{
		return false;
	}

	const auto actor = room.EntityIdsByPlayer.find(playerId);
	if (actor == room.EntityIdsByPlayer.end())
		return false;
	actorEntityId = actor->second;
	_ready[actorEntityId] = {
		.LifecycleRevision = lifecycleRevision,
		.BaselineRevision = baselineRevision,
		.IsReady = isReady
	};
	return true;
}

bool HostAuthorityRoomService::AcceptSimulationReady(
	const HostAuthorityRoomAccess& room,
	const HostAuthorityWorldContext& context,
	PlayerId playerId,
	uint64 contentHash,
	bool& simulationStarted,
	uint32& randomSeed)
{
	simulationStarted = false;
	randomSeed = 0;
	if (ValidateContextLocked(room, context) == false ||
		playerId == InvalidPlayerId ||
		room.EntityIdsByPlayer.contains(playerId) == false ||
		contentHash != _contentHash)
	{
		return false;
	}

	_simulationReadyPlayers.insert(playerId);
	if (_simulationStarted == false &&
		_simulationReadyPlayers.size() == room.PlayerIds.size())
	{
		_simulationStarted = true;
		_lastSnapshotServerTick = GetTickCount();
		simulationStarted = true;
		randomSeed = _randomSeed;
	}
	return true;
}

uint64 HostAuthorityRoomService::NextIngressOrder(
	const HostAuthorityRoomAccess& room,
	const HostAuthorityWorldContext& context,
	PlayerId playerId)
{
	if (ValidateContextLocked(room, context) == false ||
		room.EntityIdsByPlayer.contains(playerId) == false)
	{
		return 0;
	}

	const uint64 order = _nextIngressOrder++;
	if (_nextIngressOrder == 0)
		_nextIngressOrder = 1;
	return order;
}

HostAuthorityMutationResult HostAuthorityRoomService::AcceptObjectInteractionRequest(
	const HostAuthorityRoomAccess& room,
	const HostAuthorityWorldContext& context,
	PlayerId playerId,
	uint64 requestIdentifier,
	uint64 fingerprint,
	EntityId& actorEntityIdentifier,
	uint64& ingressOrder)
{
	actorEntityIdentifier = InvalidEntityId;
	ingressOrder = 0;
	if (requestIdentifier == 0 || fingerprint == 0 ||
		ValidateContextLocked(room, context) == false)
	{
		return HostAuthorityMutationResult::Rejected;
	}

	const auto actor = room.EntityIdsByPlayer.find(playerId);
	if (actor == room.EntityIdsByPlayer.end())
		return HostAuthorityMutationResult::Rejected;

	actorEntityIdentifier = actor->second;
	const auto existing = _objectInteractions.find(requestIdentifier);
	if (existing != _objectInteractions.end())
	{
		return existing->second.ActorEntityIdentifier == actorEntityIdentifier &&
			existing->second.Fingerprint == fingerprint
			? HostAuthorityMutationResult::Duplicate
			: HostAuthorityMutationResult::Rejected;
	}

	ingressOrder = _nextIngressOrder++;
	if (_nextIngressOrder == 0)
		_nextIngressOrder = 1;
	_objectInteractions.emplace(requestIdentifier, HostAuthorityObjectInteractionMirror{
		.ActorEntityIdentifier = actorEntityIdentifier,
		.Fingerprint = fingerprint
	});
	return HostAuthorityMutationResult::Accepted;
}

bool HostAuthorityRoomService::ValidateObjectInteractionResult(
	const HostAuthorityRoomAccess& room,
	const HostAuthorityWorldContext& context,
	PlayerId hostPlayerId,
	EntityId actorEntityIdentifier,
	uint64 requestIdentifier,
	uint32 committedSequence)
{
	if (ValidateContextLocked(room, context) == false ||
		hostPlayerId != _hostPlayerId)
	{
		return false;
	}

	const auto interaction = _objectInteractions.find(requestIdentifier);
	if (interaction == _objectInteractions.end() ||
		interaction->second.ActorEntityIdentifier != actorEntityIdentifier)
	{
		return false;
	}

	// 상태를 바꾸는 성공 결과는 먼저 승인된 2408 commit을 가리켜야 합니다.
	// 실패·Pending·상태 무변경 결과는 명세대로 sequence 0을 허용합니다.
	return interaction->second.CommittedSequence == committedSequence;
}

HostAuthorityMutationResult HostAuthorityRoomService::AcceptObjectStateCommit(
	const HostAuthorityRoomAccess& room,
	const HostAuthorityWorldContext& context,
	PlayerId hostPlayerId,
	EntityId actorEntityIdentifier,
	uint64 requestIdentifier,
	uint32 committedSequence,
	EntityId objectEntityIdentifier,
	uint32 objectRevision,
	uint64 fingerprint)
{
	if (committedSequence == 0 || objectRevision == 0 || fingerprint == 0 ||
		ValidateContextLocked(room, context) == false || hostPlayerId != _hostPlayerId ||
		IsKnownEntityLocked(room, objectEntityIdentifier) == false)
	{
		return HostAuthorityMutationResult::Rejected;
	}

	auto interaction = _objectInteractions.find(requestIdentifier);
	if (interaction == _objectInteractions.end() ||
		interaction->second.ActorEntityIdentifier != actorEntityIdentifier)
	{
		return HostAuthorityMutationResult::Rejected;
	}
	uint32& recordedSequence = interaction->second.CommittedSequence;
	if (recordedSequence != 0 && recordedSequence != committedSequence)
		return HostAuthorityMutationResult::Rejected;

	const auto existing = _objectCommits.find(objectEntityIdentifier);
	if (existing != _objectCommits.end())
	{
		const HostAuthorityObjectCommitMirror& mirror = existing->second;
		if (mirror.Revision == objectRevision)
		{
			return mirror.Fingerprint == fingerprint
				? HostAuthorityMutationResult::Duplicate
				: HostAuthorityMutationResult::Rejected;
		}
		if (IsNewerSerial(objectRevision, mirror.Revision) == false)
			return HostAuthorityMutationResult::Rejected;
	}

	_objectCommits[objectEntityIdentifier] = {
		.Revision = objectRevision,
		.Fingerprint = fingerprint
	};
	recordedSequence = committedSequence;
	return HostAuthorityMutationResult::Accepted;
}

HostAuthorityMutationResult HostAuthorityRoomService::AcceptAttackCommit(
	const HostAuthorityRoomAccess& room,
	const HostAuthorityAttackCommitRequest& request)
{
	if (request.ShotIdentifier == 0 || request.CommitSequence == 0 ||
		request.Fingerprint == 0 || request.Outcome > 3 ||
		ValidateContextLocked(room, request.Context) == false ||
		request.HostPlayerIdentifier != _hostPlayerId ||
		room.PlayerIdsByEntity.contains(request.ActorEntityIdentifier) == false ||
		IsKnownEntityLocked(room, request.WeaponEntityIdentifier) == false)
	{
		return HostAuthorityMutationResult::Rejected;
	}

	const bool hitEntity = request.Outcome == 3;
	if (hitEntity)
	{
		if (request.TargetEntityIdentifier == request.ActorEntityIdentifier ||
			room.PlayerIdsByEntity.contains(request.TargetEntityIdentifier) == false)
		{
			return HostAuthorityMutationResult::Rejected;
		}
	}
	else if (request.TargetEntityIdentifier != InvalidEntityId)
	{
		return HostAuthorityMutationResult::Rejected;
	}

	const uint64 key =
		(static_cast<uint64>(request.ActorEntityIdentifier) << 32) |
		request.ShotIdentifier;
	const auto existing = _attackCommits.find(key);
	if (existing != _attackCommits.end())
	{
		return existing->second.CommitSequence == request.CommitSequence &&
			existing->second.Fingerprint == request.Fingerprint
			? HostAuthorityMutationResult::Duplicate
			: HostAuthorityMutationResult::Rejected;
	}

	_attackCommits.emplace(key, HostAuthorityAttackCommitMirror{
		.CommitSequence = request.CommitSequence,
		.Fingerprint = request.Fingerprint
	});
	return HostAuthorityMutationResult::Accepted;
}

HostAuthorityMutationResult HostAuthorityRoomService::AcceptWorldTransaction(
	const HostAuthorityRoomAccess& room,
	const HostAuthorityWorldTransactionRequest& request)
{
	if (request.EventSequence == 0 || request.Fingerprint == 0 ||
		ValidateContextLocked(room, request.Context) == false ||
		request.HostPlayerIdentifier != _hostPlayerId)
	{
		return HostAuthorityMutationResult::Rejected;
	}

	if (_hasWorldTransaction)
	{
		if (request.EventSequence == _lastWorldTransactionSequence)
		{
			return request.Fingerprint == _lastWorldTransactionFingerprint
				? HostAuthorityMutationResult::Duplicate
				: HostAuthorityMutationResult::Rejected;
		}

		if (request.EventSequence != _lastWorldTransactionSequence + 1u)
		{
			return HostAuthorityMutationResult::Rejected;
		}
	}
	else if (request.EventSequence != 1)
	{
		return HostAuthorityMutationResult::Rejected;
	}

	_hasWorldTransaction = true;
	_lastWorldTransactionSequence = request.EventSequence;
	_lastWorldTransactionFingerprint = request.Fingerprint;
	return HostAuthorityMutationResult::Accepted;
}

bool HostAuthorityRoomService::ValidateContextLocked(
	const HostAuthorityRoomAccess& room,
	const HostAuthorityWorldContext& context) const
{
	return _active &&
		context == _context &&
		context.RoomIdentifier == room.RoomIdentifier;
}

bool HostAuthorityRoomService::IsKnownEntityLocked(
	const HostAuthorityRoomAccess& room,
	EntityId entityId) const
{
	if (entityId == InvalidEntityId)
		return false;
	if (room.PlayerIdsByEntity.contains(entityId))
		return true;
	const auto entity = _entities.find(entityId);
	return entity != _entities.end() && entity->second.Active;
}

void HostAuthorityRoomService::ClearMirrorLocked()
{
	_hasSnapshot = false;
	_latestHostTick = 0;
	_latestSnapshotId = 0;
	_latestSnapshotPartCount = 0;
	_latestSnapshotPartMask = 0;
	_hasLifecycle = false;
	_lifecycleRevision = 0;
	_lifecycleFingerprint = 0;
	_entities.clear();
	_effects.clear();
	_ready.clear();
	_objectInteractions.clear();
	_objectCommits.clear();
	_attackCommits.clear();
	_hasWorldTransaction = false;
	_lastWorldTransactionSequence = 0;
	_lastWorldTransactionFingerprint = 0;
	_contentHash = 0;
	_randomSeed = 0;
	_simulationStarted = false;
	_simulationReadyPlayers.clear();
	_nextIngressOrder = 1;
	_lastSnapshotServerTick = 0;
}

void HostAuthorityRoomService::EndLocked(
	const HostAuthorityRoomAccess& room,
	HostAuthorityEndedInfo& endedInfo)
{
	endedInfo.Context = _context;
	endedInfo.LifecycleRevision = _hasLifecycle
		? _lifecycleRevision + 1
		: 1;
	if (endedInfo.LifecycleRevision == 0)
		endedInfo.LifecycleRevision = 1;
	endedInfo.LastHostTick = _latestHostTick;

	_active = false;
	_waitingRoomActive = false;
	_hostPlayerId = InvalidPlayerId;
	_context = {};
	room.State = RoomState::Finished;
	ClearMirrorLocked();
}

bool HostAuthorityRoomService::IsNewerSerial(uint32 candidate, uint32 current)
{
	const uint32 delta = candidate - current;
	return delta != 0 && delta < 0x80000000u;
}


