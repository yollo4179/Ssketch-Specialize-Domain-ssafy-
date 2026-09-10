#include "pch.h"

#include "Model/Room/Room.h"

#include <algorithm>

bool Room::StartHostAuthority(const HostAuthorityStartRequest& request)
{
	LockGuard lock(m_lock);
	return m_hostAuthorityService.Start(
		GetHostAuthorityRoomAccessLocked(),
		request.ContentHash, request.RandomSeed, request.ExpectedPlayerIds,
		request.Context);
}

bool Room::ConfigureWaitingRoomAuthority(
	const HostAuthorityWaitingRoomConfigurationRequest& request)
{
	LockGuard lock(m_lock);
	return m_hostAuthorityService.ConfigureWaitingRoom(
		GetHostAuthorityRoomAccessLocked(),
		request.ContentHash, request.RandomSeed, request.ExpectedPlayerIds,
		request.ForceNewContext, request.Context);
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
	const HostAuthorityStallCheckRequest& request)
{
	LockGuard lock(m_lock);
	return m_hostAuthorityService.EndIfStalled(
		GetHostAuthorityRoomAccessLocked(),
		request.ServerTick, request.TimeoutMilliseconds, request.EndedInfo);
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
	const HostAuthorityInputValidationRequest& request) const
{
	LockGuard lock(m_lock);
	return m_hostAuthorityService.ValidateInput(
		GetHostAuthorityRoomAccessLocked(), request.Context,
		request.PlayerIdentifier, request.ActorEntityIdentifier);
}

bool Room::ValidateHostAuthoritySource(
	const HostAuthoritySourceValidationRequest& request) const
{
	LockGuard lock(m_lock);
	return m_hostAuthorityService.ValidateSource(
		GetHostAuthorityRoomAccessLocked(), request.Context,
		request.PlayerIdentifier,
		request.Requirement == HostAuthoritySourceRequirement::CurrentHost);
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
	const HostAuthorityObjectInteractionRequest& request)
{
	LockGuard lock(m_lock);
	return m_hostAuthorityService.AcceptObjectInteractionRequest(
		GetHostAuthorityRoomAccessLocked(), request.Context,
		request.PlayerIdentifier, request.RequestIdentifier, request.Fingerprint,
		request.ActorEntityIdentifier, request.IngressOrder);
}

bool Room::ValidateHostObjectInteractionResult(
	const HostAuthorityObjectInteractionResultValidationRequest& request)
{
	LockGuard lock(m_lock);
	return m_hostAuthorityService.ValidateObjectInteractionResult(
		GetHostAuthorityRoomAccessLocked(), request.Context,
		request.HostPlayerIdentifier, request.ActorEntityIdentifier,
		request.RequestIdentifier, request.CommittedSequence);
}

HostAuthorityMutationResult Room::AcceptHostObjectStateCommit(
	const HostAuthorityObjectStateCommitRequest& request)
{
	LockGuard lock(m_lock);
	return m_hostAuthorityService.AcceptObjectStateCommit(
		GetHostAuthorityRoomAccessLocked(), request.Context,
		request.HostPlayerIdentifier, request.ActorEntityIdentifier,
		request.RequestIdentifier, request.CommittedSequence,
		request.ObjectEntityIdentifier, request.ObjectRevision,
		request.Fingerprint);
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


