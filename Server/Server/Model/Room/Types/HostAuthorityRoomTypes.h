#pragma once

#include "Model/Room/Types/RoomTypes.h"

#include <unordered_map>
#include <vector>

/*---------- 룸 권한 접근 데이터 ----------*/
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

/*---------- 권한 상태 mirror 타입 ----------*/
struct HostAuthorityEntityMirror
{
	uint32 Revision = 0;
	uint64 Fingerprint = 0;
	bool Active = false;
};

struct HostAuthorityEffectMirror
{
	EntityId TargetEntityId = InvalidEntityId;
	uint64 Fingerprint = 0;
	bool Active = false;
};

struct HostAuthorityReadyMirror
{
	uint32 LifecycleRevision = 0;
	uint32 BaselineRevision = 0;
	bool IsReady = false;
};

struct HostAuthorityObjectInteractionMirror
{
	EntityId ActorEntityIdentifier = InvalidEntityId;
	uint64 Fingerprint = 0;
	uint32 CommittedSequence = 0;
};

struct HostAuthorityObjectCommitMirror
{
	uint32 Revision = 0;
	uint64 Fingerprint = 0;
};

struct HostAuthorityAttackCommitMirror
{
	uint32 CommitSequence = 0;
	uint64 Fingerprint = 0;
};

