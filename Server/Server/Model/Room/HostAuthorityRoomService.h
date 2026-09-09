#pragma once

#include "Model/Room/RoomTypes.h"

#include <span>
#include <vector>
#include <unordered_map>
#include <unordered_set>

// Read/write room data required by the authority domain. Room constructs this
// only while its lock is held; the service never stores the reference.
struct HostAuthorityRoomAccess
{
	RoomId RoomIdentifier = InvalidRoomId;
	PlayerId HostPlayerId = InvalidPlayerId;
	bool IsClosing = false;
	RoomState& State;
	const std::vector<PlayerId>& PlayerIds;
	const std::unordered_map<PlayerId, bool>& ReadyStates;
	const std::unordered_map<PlayerId, EntityId>& EntityIdsByPlayer;
	const std::unordered_map<EntityId, PlayerId>& PlayerIdsByEntity;
};

// Per-Room host-authority domain service. Room owns this service and keeps
// membership, chat, and generic room settings separate from authority state.
class HostAuthorityRoomService final
{
public:
	bool Start(const HostAuthorityRoomAccess& room,
		uint64 contentHash, uint32 randomSeed,
		std::span<const PlayerId> expectedPlayerIds,
		HostAuthorityWorldContext& context);
	bool ConfigureWaitingRoom(const HostAuthorityRoomAccess& room,
		uint64 contentHash, uint32 randomSeed,
		std::span<const PlayerId> expectedPlayerIds, bool forceNewContext,
		HostAuthorityWorldContext& context);
	bool End(const HostAuthorityRoomAccess& room,
		PlayerId expectedHostPlayerId, HostAuthorityEndedInfo& endedInfo);
	bool EndIfStalled(const HostAuthorityRoomAccess& room,
		uint32 serverTick, uint32 timeoutMilliseconds,
		HostAuthorityEndedInfo& endedInfo);

	bool IsActive() const;
	// Room calls these only while it holds its own lock.
	bool IsActiveLocked() const noexcept;
	bool BlocksNewPlayerLocked() const noexcept;
	bool IsWaitingRoomActive() const;
	HostAuthorityWorldContext GetContext() const;
	bool ValidateInput(const HostAuthorityRoomAccess& room,
		const HostAuthorityWorldContext& context,
		PlayerId playerId, EntityId actorEntityId) const;
	bool ValidateSource(const HostAuthorityRoomAccess& room,
		const HostAuthorityWorldContext& context,
		PlayerId playerId, bool requireHost) const;
	HostAuthorityMutationResult AcceptSnapshot(
		const HostAuthorityRoomAccess& room,
		const HostAuthorityWorldContext& context, PlayerId hostPlayerId,
		uint32 snapshotId, uint32 hostTick, uint8 partIndex, uint8 partCount,
		std::span<const EntityId> characterEntityIds);
	HostAuthorityMutationResult AcceptObjectSpawn(
		const HostAuthorityRoomAccess& room,
		const HostAuthorityWorldContext& context, PlayerId hostPlayerId,
		EntityId entityId, EntityId ownerEntityId, uint32 revision,
		uint64 fingerprint);
	HostAuthorityMutationResult AcceptObjectDespawn(
		const HostAuthorityRoomAccess& room,
		const HostAuthorityWorldContext& context, PlayerId hostPlayerId,
		EntityId entityId, uint32 revision, uint64 fingerprint);
	HostAuthorityMutationResult AcceptStateEffect(
		const HostAuthorityRoomAccess& room,
		const HostAuthorityWorldContext& context, PlayerId hostPlayerId,
		uint32 effectInstanceId, EntityId targetEntityId, EntityId sourceEntityId,
		uint64 fingerprint);
	HostAuthorityMutationResult AcceptStateEffectRemoval(
		const HostAuthorityRoomAccess& room,
		const HostAuthorityWorldContext& context, PlayerId hostPlayerId,
		uint32 effectInstanceId, EntityId targetEntityId, uint64 fingerprint);
	HostAuthorityMutationResult AcceptLifecycle(
		const HostAuthorityRoomAccess& room,
		const HostAuthorityWorldContext& context, PlayerId hostPlayerId,
		uint32 lifecycleRevision, uint8 phase, uint64 fingerprint);
	bool AcceptLifecycleReady(const HostAuthorityRoomAccess& room,
		const HostAuthorityWorldContext& context,
		PlayerId playerId, uint32 lifecycleRevision, uint32 baselineRevision,
		bool isReady, EntityId& actorEntityId);
	bool AcceptSimulationReady(const HostAuthorityRoomAccess& room,
		const HostAuthorityWorldContext& context,
		PlayerId playerId, uint64 contentHash, bool& simulationStarted,
		uint32& randomSeed);
	uint64 NextIngressOrder(const HostAuthorityRoomAccess& room,
		const HostAuthorityWorldContext& context,
		PlayerId playerId);

private:
	struct EntityMirror { uint32 Revision = 0; uint64 Fingerprint = 0; bool Active = false; };
	struct EffectMirror { EntityId TargetEntityId = InvalidEntityId; uint64 Fingerprint = 0; bool Active = false; };
	struct ReadyMirror { uint32 LifecycleRevision = 0; uint32 BaselineRevision = 0; bool IsReady = false; };

	bool ValidateContextLocked(const HostAuthorityRoomAccess& room,
		const HostAuthorityWorldContext& context) const;
	bool IsKnownEntityLocked(const HostAuthorityRoomAccess& room,
		EntityId entityId) const;
	void ClearMirrorLocked();
	void EndLocked(const HostAuthorityRoomAccess& room,
		HostAuthorityEndedInfo& endedInfo);
	static bool IsNewerSerial(uint32 candidate, uint32 current);

	HostAuthorityWorldContext _context{};
	PlayerId _hostPlayerId = InvalidPlayerId;
	bool _active = false;
	bool _waitingRoomActive = false;
	uint32 _nextWorldEpoch = 1;
	uint32 _nextAuthorityEpoch = 1;
	bool _hasSnapshot = false;
	uint32 _latestHostTick = 0;
	uint32 _latestSnapshotId = 0;
	uint8 _latestSnapshotPartCount = 0;
	uint32 _latestSnapshotPartMask = 0;
	bool _hasLifecycle = false;
	uint32 _lifecycleRevision = 0;
	uint64 _lifecycleFingerprint = 0;
	std::unordered_map<EntityId, EntityMirror> _entities;
	std::unordered_map<uint32, EffectMirror> _effects;
	std::unordered_map<EntityId, ReadyMirror> _ready;
	uint64 _contentHash = 0;
	uint32 _randomSeed = 0;
	bool _simulationStarted = false;
	std::unordered_set<PlayerId> _simulationReadyPlayers;
	uint64 _nextIngressOrder = 1;
	uint32 _lastSnapshotServerTick = 0;
};
