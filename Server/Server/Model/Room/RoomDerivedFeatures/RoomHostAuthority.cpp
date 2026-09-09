#include "pch.h"

#include "Model/Room/Room.h"

#include <algorithm>

bool Room::StartHostAuthority(
	uint64 contentHash,
	uint32 randomSeed,
	std::span<const PlayerId> expectedPlayerIds,
	HostAuthorityWorldContext& context)
{
	LockGuard lock(m_lock);
	return m_hostAuthorityService.Start(
		GetHostAuthorityRoomAccessLocked(),
		contentHash, randomSeed, expectedPlayerIds, context);
}

bool Room::ConfigureWaitingRoomAuthority(
	uint64 contentHash,
	uint32 randomSeed,
	std::span<const PlayerId> expectedPlayerIds,
	bool forceNewContext,
	HostAuthorityWorldContext& context)
{
	LockGuard lock(m_lock);
	return m_hostAuthorityService.ConfigureWaitingRoom(
		GetHostAuthorityRoomAccessLocked(),
		contentHash, randomSeed, expectedPlayerIds, forceNewContext, context);
}

bool Room::StartLegacyGame(std::span<const PlayerId> expectedPlayerIds)
{
	LockGuard lock(m_lock);
	if (m_isClosing || m_hostAuthorityService.IsActiveLocked() ||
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
	m_state = RoomState::Loading;
	return true;
}

bool Room::EndHostAuthority(
	PlayerId expectedHostPlayerId,
	HostAuthorityEndedInfo& endedInfo)
{
	LockGuard lock(m_lock);
	return m_hostAuthorityService.End(
		GetHostAuthorityRoomAccessLocked(), expectedHostPlayerId, endedInfo);
}

bool Room::EndHostAuthorityIfStalled(
	uint32 serverTick,
	uint32 timeoutMilliseconds,
	HostAuthorityEndedInfo& endedInfo)
{
	LockGuard lock(m_lock);
	return m_hostAuthorityService.EndIfStalled(
		GetHostAuthorityRoomAccessLocked(),
		serverTick, timeoutMilliseconds, endedInfo);
}

bool Room::IsHostAuthorityActive() const
{
	LockGuard lock(m_lock);
	return m_hostAuthorityService.IsActive();
}

bool Room::IsWaitingRoomAuthorityActive() const
{
	LockGuard lock(m_lock);
	return m_hostAuthorityService.IsWaitingRoomActive();
}

HostAuthorityWorldContext Room::GetHostAuthorityContext() const
{
	LockGuard lock(m_lock);
	return m_hostAuthorityService.GetContext();
}

bool Room::ValidateHostAuthorityInput(
	const HostAuthorityWorldContext& context,
	PlayerId playerId,
	EntityId actorEntityId) const
{
	LockGuard lock(m_lock);
	return m_hostAuthorityService.ValidateInput(
		GetHostAuthorityRoomAccessLocked(), context, playerId, actorEntityId);
}

bool Room::ValidateHostAuthoritySource(
	const HostAuthorityWorldContext& context,
	PlayerId playerId,
	bool requireHost) const
{
	LockGuard lock(m_lock);
	return m_hostAuthorityService.ValidateSource(
		GetHostAuthorityRoomAccessLocked(), context, playerId, requireHost);
}

HostAuthorityMutationResult Room::AcceptHostSnapshot(const HostAuthoritySnapshotRequest& request)
{
	LockGuard lock(m_lock);
	return m_hostAuthorityService.AcceptSnapshot(
		GetHostAuthorityRoomAccessLocked(), request.Context, request.HostPlayerId,
		request.SnapshotId, request.HostTick, request.PartIndex, request.PartCount,
		request.CharacterEntityIds);
}

HostAuthorityMutationResult Room::AcceptHostObjectSpawn(const HostAuthorityObjectSpawnRequest& request)
{
	LockGuard lock(m_lock);
	return m_hostAuthorityService.AcceptObjectSpawn(
		GetHostAuthorityRoomAccessLocked(), request.Context, request.HostPlayerId,
		request.EntityIdentifier, request.OwnerEntityIdentifier,
		request.Revision, request.Fingerprint);
}

HostAuthorityMutationResult Room::AcceptHostObjectDespawn(const HostAuthorityObjectDespawnRequest& request)
{
	LockGuard lock(m_lock);
	return m_hostAuthorityService.AcceptObjectDespawn(
		GetHostAuthorityRoomAccessLocked(), request.Context, request.HostPlayerId,
		request.EntityIdentifier, request.Revision, request.Fingerprint);
}

HostAuthorityMutationResult Room::AcceptHostStateEffect(const HostAuthorityStateEffectRequest& request)
{
	LockGuard lock(m_lock);
	return m_hostAuthorityService.AcceptStateEffect(
		GetHostAuthorityRoomAccessLocked(), request.Context, request.HostPlayerId,
		request.EffectInstanceId, request.TargetEntityIdentifier,
		request.SourceEntityIdentifier, request.Fingerprint);
}

HostAuthorityMutationResult Room::AcceptHostStateEffectRemoval(const HostAuthorityStateEffectRemovalRequest& request)
{
	LockGuard lock(m_lock);
	return m_hostAuthorityService.AcceptStateEffectRemoval(
		GetHostAuthorityRoomAccessLocked(), request.Context, request.HostPlayerId,
		request.EffectInstanceId, request.TargetEntityIdentifier, request.Fingerprint);
}

HostAuthorityMutationResult Room::AcceptHostLifecycle(const HostAuthorityLifecycleRequest& request)
{
	LockGuard lock(m_lock);
	return m_hostAuthorityService.AcceptLifecycle(
		GetHostAuthorityRoomAccessLocked(), request.Context, request.HostPlayerId,
		request.LifecycleRevision, request.Phase, request.Fingerprint);
}

bool Room::AcceptHostLifecycleReady(const HostAuthorityLifecycleReadyRequest& request)
{
	LockGuard lock(m_lock);
	return m_hostAuthorityService.AcceptLifecycleReady(
		GetHostAuthorityRoomAccessLocked(), request.Context, request.PlayerIdentifier,
		request.LifecycleRevision, request.BaselineRevision, request.IsReady,
		request.ActorEntityIdentifier);
}

bool Room::AcceptHostSimulationReady(const HostAuthoritySimulationReadyRequest& request)
{
	LockGuard lock(m_lock);
	return m_hostAuthorityService.AcceptSimulationReady(
		GetHostAuthorityRoomAccessLocked(), request.Context, request.PlayerIdentifier,
		request.ContentHash, request.SimulationStarted, request.RandomSeed);
}

uint64 Room::NextHostAuthorityIngressOrder(const HostAuthorityIngressOrderRequest& request)
{
	LockGuard lock(m_lock);
	return m_hostAuthorityService.NextIngressOrder(
		GetHostAuthorityRoomAccessLocked(), request.Context, request.PlayerIdentifier);
}

HostAuthorityMutationResult Room::AcceptObjectInteractionRequest(
	const HostAuthorityWorldContext& context,
	PlayerId playerId,
	uint64 requestIdentifier,
	uint64 fingerprint,
	EntityId& actorEntityIdentifier,
	uint64& ingressOrder)
{
	LockGuard lock(m_lock);
	return m_hostAuthorityService.AcceptObjectInteractionRequest(
		GetHostAuthorityRoomAccessLocked(), context, playerId, requestIdentifier,
		fingerprint, actorEntityIdentifier, ingressOrder);
}

bool Room::ValidateHostObjectInteractionResult(
	const HostAuthorityWorldContext& context,
	PlayerId hostPlayerId,
	EntityId actorEntityIdentifier,
	uint64 requestIdentifier,
	uint32 committedSequence)
{
	LockGuard lock(m_lock);
	return m_hostAuthorityService.ValidateObjectInteractionResult(
		GetHostAuthorityRoomAccessLocked(), context, hostPlayerId,
		actorEntityIdentifier, requestIdentifier, committedSequence);
}

HostAuthorityMutationResult Room::AcceptHostObjectStateCommit(
	const HostAuthorityWorldContext& context,
	PlayerId hostPlayerId,
	EntityId actorEntityIdentifier,
	uint64 requestIdentifier,
	uint32 committedSequence,
	EntityId objectEntityIdentifier,
	uint32 objectRevision,
	uint64 fingerprint)
{
	LockGuard lock(m_lock);
	return m_hostAuthorityService.AcceptObjectStateCommit(
		GetHostAuthorityRoomAccessLocked(), context, hostPlayerId,
		actorEntityIdentifier, requestIdentifier, committedSequence,
		objectEntityIdentifier, objectRevision, fingerprint);
}

HostAuthorityMutationResult Room::AcceptHostAttackCommit(
	const HostAuthorityAttackCommitRequest& request)
{
	LockGuard lock(m_lock);
	return m_hostAuthorityService.AcceptAttackCommit(
		GetHostAuthorityRoomAccessLocked(), request);
}

HostAuthorityMutationResult Room::AcceptHostWorldTransaction(
	const HostAuthorityWorldTransactionRequest& request)
{
	LockGuard lock(m_lock);
	return m_hostAuthorityService.AcceptWorldTransaction(
		GetHostAuthorityRoomAccessLocked(), request);
}


