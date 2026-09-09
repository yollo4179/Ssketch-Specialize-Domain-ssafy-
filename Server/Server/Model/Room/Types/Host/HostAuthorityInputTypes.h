#pragma once

#include "Model/Room/Types/RoomTypes.h"

#include <span>

/*---------- HostAuthority 입력 요청 ----------*/
struct HostAuthoritySnapshotRequest
{
	HostAuthorityWorldContext Context{};
	PlayerId HostPlayerId = InvalidPlayerId;
	uint32 SnapshotId = 0;
	uint32 HostTick = 0;
	uint8 PartIndex = 0;
	uint8 PartCount = 0;
	std::span<const EntityId> CharacterEntityIds{};
};

struct HostAuthorityObjectSpawnRequest
{
	HostAuthorityWorldContext Context{};
	PlayerId HostPlayerId = InvalidPlayerId;
	EntityId EntityIdentifier = InvalidEntityId;
	EntityId OwnerEntityIdentifier = InvalidEntityId;
	uint32 Revision = 0;
	uint64 Fingerprint = 0;
};

struct HostAuthorityObjectDespawnRequest
{
	HostAuthorityWorldContext Context{};
	PlayerId HostPlayerId = InvalidPlayerId;
	EntityId EntityIdentifier = InvalidEntityId;
	uint32 Revision = 0;
	uint64 Fingerprint = 0;
};

struct HostAuthorityStateEffectRequest
{
	HostAuthorityWorldContext Context{};
	PlayerId HostPlayerId = InvalidPlayerId;
	uint32 EffectInstanceId = 0;
	EntityId TargetEntityIdentifier = InvalidEntityId;
	EntityId SourceEntityIdentifier = InvalidEntityId;
	uint64 Fingerprint = 0;
};

struct HostAuthorityStateEffectRemovalRequest
{
	HostAuthorityWorldContext Context{};
	PlayerId HostPlayerId = InvalidPlayerId;
	uint32 EffectInstanceId = 0;
	EntityId TargetEntityIdentifier = InvalidEntityId;
	uint64 Fingerprint = 0;
};

struct HostAuthorityLifecycleRequest
{
	HostAuthorityWorldContext Context{};
	PlayerId HostPlayerId = InvalidPlayerId;
	uint32 LifecycleRevision = 0;
	uint8 Phase = 0;
	uint64 Fingerprint = 0;
};

struct HostAuthorityLifecycleReadyRequest
{
	HostAuthorityWorldContext Context{};
	PlayerId PlayerIdentifier = InvalidPlayerId;
	uint32 LifecycleRevision = 0;
	uint32 BaselineRevision = 0;
	bool IsReady = false;
	EntityId& ActorEntityIdentifier;
};

struct HostAuthoritySimulationReadyRequest
{
	HostAuthorityWorldContext Context{};
	PlayerId PlayerIdentifier = InvalidPlayerId;
	uint64 ContentHash = 0;
	bool& SimulationStarted;
	uint32& RandomSeed;
};

struct HostAuthorityIngressOrderRequest
{
	HostAuthorityWorldContext Context{};
	PlayerId PlayerIdentifier = InvalidPlayerId;
};

struct HostAuthorityAttackCommitRequest
{
	HostAuthorityWorldContext Context{};
	PlayerId HostPlayerIdentifier = InvalidPlayerId;
	EntityId ActorEntityIdentifier = InvalidEntityId;
	EntityId WeaponEntityIdentifier = InvalidEntityId;
	EntityId TargetEntityIdentifier = InvalidEntityId;
	uint32 ShotIdentifier = 0;
	uint32 CommitSequence = 0;
	uint8 Outcome = 0;
	uint64 Fingerprint = 0;
};

struct HostAuthorityWorldTransactionRequest
{
	HostAuthorityWorldContext Context{};
	PlayerId HostPlayerIdentifier = InvalidPlayerId;
	uint32 EventSequence = 0;
	uint64 Fingerprint = 0;
};

