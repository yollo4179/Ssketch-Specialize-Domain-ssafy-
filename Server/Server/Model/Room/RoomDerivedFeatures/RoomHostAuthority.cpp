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
    PlayerId expectedHostPlayerId, HostAuthorityEndedInfo& endedInfo, GameLoopEndReason reason)
{
    {
        LockGuard lock(m_lock);
        if (!m_hostAuthorityService.End(GetHostAuthorityRoomAccessLocked(), expectedHostPlayerId, endedInfo))
            return false;
    }
    FinalizeMatchState(reason);
    return true;
}

bool Room::EndHostAuthorityIfStalled(const HostAuthorityStallCheckRequest& request)
{
    {
        LockGuard lock(m_lock);
        if (!m_hostAuthorityService.EndIfStalled(GetHostAuthorityRoomAccessLocked(),
            request.ServerTick, request.TimeoutMilliseconds, request.EndedInfo))
            return false;
    }
    FinalizeMatchState(GameLoopEndReason::HostStalled);
    return true;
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

bool Room::EndHostAuthorityMigrationIfTimedOut(
	const HostAuthorityStallCheckRequest& request)
{
	{
		LockGuard lock(m_lock);
		if (!m_hostAuthorityService.EndMigrationIfTimedOut(
			GetHostAuthorityRoomAccessLocked(), request.ServerTick,
			request.TimeoutMilliseconds, request.EndedInfo))
		{
			return false;
		}
	}
	FinalizeMatchState(GameLoopEndReason::HostStalled);
	return true;
}

uint32 Room::GetHostAuthorityLatestHostTick() const
{
	LockGuard lock(m_lock);
	return m_hostAuthorityService.GetLatestHostTick();
}

bool Room::TryGetHostAuthorityMigrationInfo(HostAuthorityMigrationInfo& info) const
{
	LockGuard lock(m_lock);
	return m_hostAuthorityService.TryGetMigrationInfo(info);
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
		request.CharacterEntityIds, request.CharacterSeeds);
}

bool Room::AcceptHostMigrationReady(const HostAuthorityMigrationReadyRequest& request)
{
	LockGuard lock(m_lock);
	return m_hostAuthorityService.AcceptMigrationReady(
		GetHostAuthorityRoomAccessLocked(), request);
}

HostAuthorityMutationResult Room::AcceptHostObjectSpawn(const HostAuthorityObjectSpawnRequest& request)
{
	LockGuard lock(m_lock);
	const auto state = m_gameLoopService.GetState();
	if (request.IsPainting && (state.Status != GameLoopStatus::Running ||
		state.Phase != GameLoopPhase::Night || !m_playerIdsByEntity.contains(request.OwnerEntityIdentifier)))
		return HostAuthorityMutationResult::Rejected;
	if (request.IsPainting)
		for (const auto& [entity, binding] : m_paintingObjects)
			if (entity != request.EntityIdentifier && binding.GameLoopId == state.GameLoopId &&
				binding.Round == state.CurrentRound &&
				binding.Artwork == m_playerIdsByEntity.at(request.OwnerEntityIdentifier))
				return HostAuthorityMutationResult::Rejected;
	const auto result = m_hostAuthorityService.AcceptObjectSpawn(
		GetHostAuthorityRoomAccessLocked(), request.Context, request.HostPlayerId,
		request.EntityIdentifier, request.OwnerEntityIdentifier,
		request.Revision, request.Fingerprint);
	if (result == HostAuthorityMutationResult::Accepted && request.IsPainting)
		m_paintingObjects.emplace(request.EntityIdentifier, PaintingObjectBinding{
			m_playerIdsByEntity.at(request.OwnerEntityIdentifier), state.GameLoopId, state.CurrentRound});
	return result;
}

HostAuthorityMutationResult Room::AcceptHostObjectDespawn(const HostAuthorityObjectDespawnRequest& request)
{
	LockGuard lock(m_lock);
	const auto result = m_hostAuthorityService.AcceptObjectDespawn(
		GetHostAuthorityRoomAccessLocked(), request.Context, request.HostPlayerId,
		request.EntityIdentifier, request.Revision, request.Fingerprint);
	if (result == HostAuthorityMutationResult::Accepted)
	{
		const auto binding = m_paintingObjects.find(request.EntityIdentifier);
		if (binding != m_paintingObjects.end())
		{
			const auto carrier = m_drawingState.GetArtworkCarrier(binding->second.Artwork);
			if (carrier != InvalidPlayerId) m_drawingState.DropArtwork(carrier, binding->second.Artwork);
			m_paintingObjects.erase(binding);
		}
	}
	return result;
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
	const auto binding = m_paintingObjects.find(request.ObjectEntityIdentifier);
	if (request.IsPainting != (binding != m_paintingObjects.end()))
		return HostAuthorityMutationResult::Rejected;
	PlayerId carrier = InvalidPlayerId;
	if (request.IsPainting)
	{
		const auto state = m_gameLoopService.GetState();
		const auto actor = m_playerIdsByEntity.find(request.ActorEntityIdentifier);
		if (state.Status != GameLoopStatus::Running || state.Phase != GameLoopPhase::Night ||
			binding->second.GameLoopId != state.GameLoopId || binding->second.Round != state.CurrentRound ||
			actor == m_playerIdsByEntity.end())
			return HostAuthorityMutationResult::Rejected;
		carrier = actor->second;
		const bool valid = request.IsCarried
			? m_drawingState.CanPickupArtwork(carrier, binding->second.Artwork)
			: m_drawingState.CanDropArtwork(carrier, binding->second.Artwork);
		if (!valid)
			return HostAuthorityMutationResult::Rejected;
	}
	const auto result = m_hostAuthorityService.AcceptObjectStateCommit(
		GetHostAuthorityRoomAccessLocked(), request.Context,
		request.HostPlayerIdentifier, request.ActorEntityIdentifier,
		request.RequestIdentifier, request.CommittedSequence,
		request.ObjectEntityIdentifier, request.ObjectRevision,
		request.Fingerprint);
	if (result == HostAuthorityMutationResult::Accepted && request.IsPainting)
	{
		if (request.IsCarried) m_drawingState.PickupArtwork(carrier, binding->second.Artwork);
		else m_drawingState.DropArtwork(carrier, binding->second.Artwork);
	}
	return result;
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


