#pragma once

#include "Model/Room/Types/RoomTypes.h"

#include <span>
#include <vector>

/*---------- HostAuthority 입력 요청 ----------*/
enum class HostAuthoritySourceRequirement : uint8
{
	RoomMember = 0,
	CurrentHost = 1
};

struct HostAuthorityStartRequest
{
	uint64 ContentHash = 0;
	uint32 RandomSeed = 0;
	std::span<const PlayerId> ExpectedPlayerIds{};
	HostAuthorityWorldContext& Context;
};

struct HostAuthorityWaitingRoomConfigurationRequest
{
	uint64 ContentHash = 0;
	uint32 RandomSeed = 0;
	std::span<const PlayerId> ExpectedPlayerIds{};
	bool ForceNewContext = false;
	HostAuthorityWorldContext& Context;
};

struct HostAuthorityStallCheckRequest
{
	uint32 ServerTick = 0;
	uint32 TimeoutMilliseconds = 0;
	HostAuthorityEndedInfo& EndedInfo;
};

struct HostAuthorityInputValidationRequest
{
	HostAuthorityWorldContext Context{};
	PlayerId PlayerIdentifier = InvalidPlayerId;
	EntityId ActorEntityIdentifier = InvalidEntityId;
};

struct HostAuthoritySourceValidationRequest
{
	HostAuthorityWorldContext Context{};
	PlayerId PlayerIdentifier = InvalidPlayerId;
	HostAuthoritySourceRequirement Requirement =
		HostAuthoritySourceRequirement::RoomMember;
};

struct HostAuthorityCharacterMigrationSeed
{
	EntityId EntityIdentifier = InvalidEntityId;
	float PositionX = 0.0f;
	float PositionY = 0.0f;
	float PositionZ = 0.0f;
	float VisualYaw = 0.0f;
};

struct HostAuthoritySnapshotRequest
{
	HostAuthorityWorldContext Context{};
	PlayerId HostPlayerId = InvalidPlayerId;
	uint32 SnapshotId = 0;
	uint32 HostTick = 0;
	uint8 PartIndex = 0;
	uint8 PartCount = 0;
	std::span<const EntityId> CharacterEntityIds{};
	std::span<const HostAuthorityCharacterMigrationSeed> CharacterSeeds{};
};

enum class HostAuthorityMigrationRestoreDisposition : uint8
{
	SeedApplied = 1,
	SpawnFallback = 2
};

struct HostAuthorityMigrationInfo
{
	HostAuthorityWorldContext Context{};
	uint64 MigrationIdentifier = 0;
	PlayerId HostPlayerIdentifier = InvalidPlayerId;
	std::vector<HostAuthorityCharacterMigrationSeed> CharacterSeeds;
};

struct HostAuthorityMigrationReadyRequest
{
	HostAuthorityWorldContext Context{};
	uint64 MigrationIdentifier = 0;
	PlayerId PlayerIdentifier = InvalidPlayerId;
	HostAuthorityMigrationRestoreDisposition Disposition =
		HostAuthorityMigrationRestoreDisposition::SpawnFallback;
	bool& SimulationStarted;
	uint32& RandomSeed;
};

struct HostAuthorityObjectSpawnRequest
{
	HostAuthorityWorldContext Context{};
	PlayerId HostPlayerId = InvalidPlayerId;
	EntityId EntityIdentifier = InvalidEntityId;
	EntityId OwnerEntityIdentifier = InvalidEntityId;
	uint32 Revision = 0;
	uint64 Fingerprint = 0;
	bool IsPainting = false;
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

struct HostAuthorityObjectInteractionRequest
{
	HostAuthorityWorldContext Context{};
	PlayerId PlayerIdentifier = InvalidPlayerId;
	uint64 RequestIdentifier = 0;
	uint64 Fingerprint = 0;
	EntityId& ActorEntityIdentifier;
	uint64& IngressOrder;
};

struct HostAuthorityObjectInteractionResultValidationRequest
{
	HostAuthorityWorldContext Context{};
	PlayerId HostPlayerIdentifier = InvalidPlayerId;
	EntityId ActorEntityIdentifier = InvalidEntityId;
	uint64 RequestIdentifier = 0;
	uint32 CommittedSequence = 0;
};

struct HostAuthorityObjectStateCommitRequest
{
	HostAuthorityWorldContext Context{};
	PlayerId HostPlayerIdentifier = InvalidPlayerId;
	EntityId ActorEntityIdentifier = InvalidEntityId;
	uint64 RequestIdentifier = 0;
	uint32 CommittedSequence = 0;
	EntityId ObjectEntityIdentifier = InvalidEntityId;
	uint32 ObjectRevision = 0;
	uint64 Fingerprint = 0;
	bool IsPainting = false;
	bool IsCarried = false;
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

