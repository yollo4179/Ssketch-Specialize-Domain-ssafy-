#pragma once

#include "Model/Room/Types/HostAuthorityRoomTypes.h"
#include "Model/Room/Types/Host/HostAuthorityInputTypes.h"

#include <span>
#include <array>
#include <unordered_map>
#include <unordered_set>
class HostAuthorityRoomService final
{
/*---------- 권한 세션 제어 ----------*/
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
	bool EndMigrationIfTimedOut(const HostAuthorityRoomAccess& room,
		uint32 serverTick, uint32 timeoutMilliseconds,
		HostAuthorityEndedInfo& endedInfo);
public:
/*---------- 권한 상태 및 검증 ----------*/
public:
	bool IsActive() const;
	bool IsActiveLocked() const noexcept;
	bool BlocksNewPlayerLocked() const noexcept;
	bool IsWaitingRoomActive() const;
	HostAuthorityWorldContext GetContext() const;
	uint32 GetLatestHostTick() const;
	bool TryGetMigrationInfo(HostAuthorityMigrationInfo& info) const;
	bool ValidateInput(const HostAuthorityRoomAccess& room,
		const HostAuthorityWorldContext& context,
		PlayerId playerId, EntityId actorEntityId) const;
	bool ValidateSource(const HostAuthorityRoomAccess& room,
		const HostAuthorityWorldContext& context,
		PlayerId playerId, bool requireHost) const;
public:
/*---------- 권한 동기화 처리 ----------*/
public:
	HostAuthorityMutationResult AcceptSnapshot(
		const HostAuthorityRoomAccess& room,
		const HostAuthorityWorldContext& context, PlayerId hostPlayerId,
		uint32 snapshotId, uint32 hostTick, uint8 partIndex, uint8 partCount,
		std::span<const EntityId> characterEntityIds,
		std::span<const HostAuthorityCharacterMigrationSeed> characterSeeds);
	bool AcceptMigrationReady(
		const HostAuthorityRoomAccess& room,
		const HostAuthorityMigrationReadyRequest& request);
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
	bool AcceptSimulationReady(const HostAuthorityRoomAccess& room,
		const HostAuthorityWorldContext& context,
		PlayerId playerId, uint64 contentHash, bool& simulationStarted,
		uint32& randomSeed);
	uint64 NextIngressOrder(const HostAuthorityRoomAccess& room,
		const HostAuthorityWorldContext& context,
		PlayerId playerId);
	HostAuthorityMutationResult AcceptObjectInteractionRequest(
		const HostAuthorityRoomAccess& room,
		const HostAuthorityWorldContext& context,
		PlayerId playerId,
		uint64 requestIdentifier,
		uint64 fingerprint,
		EntityId& actorEntityIdentifier,
		uint64& ingressOrder);
	bool ValidateObjectInteractionResult(
		const HostAuthorityRoomAccess& room,
		const HostAuthorityWorldContext& context,
		PlayerId hostPlayerId,
		EntityId actorEntityIdentifier,
		uint64 requestIdentifier,
		uint32 committedSequence);
	HostAuthorityMutationResult AcceptObjectStateCommit(
		const HostAuthorityRoomAccess& room,
		const HostAuthorityWorldContext& context,
		PlayerId hostPlayerId,
		EntityId actorEntityIdentifier,
		uint64 requestIdentifier,
		uint32 committedSequence,
		EntityId objectEntityIdentifier,
		uint32 objectRevision,
		uint64 fingerprint);
	HostAuthorityMutationResult AcceptAttackCommit(
		const HostAuthorityRoomAccess& room,
		const HostAuthorityAttackCommitRequest& request);
	HostAuthorityMutationResult AcceptWorldTransaction(
		const HostAuthorityRoomAccess& room,
		const HostAuthorityWorldTransactionRequest& request);
/*---------- 내부 구현 ----------*/
private:
	bool ValidateContextLocked(const HostAuthorityRoomAccess& room,
		const HostAuthorityWorldContext& context) const;
	bool IsKnownEntityLocked(const HostAuthorityRoomAccess& room,
		EntityId entityId) const;
	void ClearMirrorLocked();
	void EndLocked(const HostAuthorityRoomAccess& room,
		HostAuthorityEndedInfo& endedInfo);
	static bool IsNewerSerial(uint32 candidate, uint32 current);
private:
/*---------- 권한 도메인 상태 ----------*/
private:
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
	std::array<std::vector<HostAuthorityCharacterMigrationSeed>, 32>
		_snapshotCharacterSeedsByPart{};
	std::vector<HostAuthorityCharacterMigrationSeed> _latestCompleteCharacterSeeds;
	bool _migrationPending = false;
	uint64 _migrationIdentifier = 0;
	uint64 _nextMigrationIdentifier = 1;
	PlayerId _migrationHostPlayerId = InvalidPlayerId;
	std::vector<HostAuthorityCharacterMigrationSeed> _migrationCharacterSeeds;
	std::unordered_map<EntityId, HostAuthorityEntityMirror> _entities;
	std::unordered_map<uint32, HostAuthorityEffectMirror> _effects;
	std::unordered_map<uint64, HostAuthorityObjectInteractionMirror> _objectInteractions;
	std::unordered_map<EntityId, HostAuthorityObjectCommitMirror> _objectCommits;
	std::unordered_map<uint64, HostAuthorityAttackCommitMirror> _attackCommits;
	bool _hasWorldTransaction = false;
	uint32 _lastWorldTransactionSequence = 0;
	uint64 _lastWorldTransactionFingerprint = 0;
	uint64 _contentHash = 0;
	uint32 _randomSeed = 0;
	bool _simulationStarted = false;
	std::unordered_set<PlayerId> _simulationReadyPlayers;
	uint64 _nextIngressOrder = 1;
	uint32 _lastSnapshotServerTick = 0;
};
