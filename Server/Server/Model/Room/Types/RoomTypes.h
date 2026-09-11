#pragma once

#include "Types.h"

using RoomId = uint64;
using PlayerId = uint64;


enum class GamePhase : uint8
{
	Phase1 = 0,//낮
	Phase2=  1,//저녁
	Phase3=  2,//아침
	PhaseEnd,
};

/*---------- 엔티티 식별자 ----------*/
enum class EntityId : uint16
{
	Invalid = 0,
	TestCahracter = 1,
	CharacterEnd = 999
};

inline constexpr RoomId InvalidRoomId = 0;
inline constexpr PlayerId InvalidPlayerId = 0;
inline constexpr EntityId InvalidEntityId = EntityId::Invalid;
inline constexpr uint32 MinRoomPlayerCount = 1;
inline constexpr uint32 MaxRoomPlayerCount = 6;
inline constexpr uint16 DynamicEntityIdBase = 1'024;

inline constexpr bool IsCharacterEntityId(EntityId entityId)
{
	const uint16 value = static_cast<uint16>(entityId);
	return value >= static_cast<uint16>(EntityId::TestCahracter) &&
		value <= static_cast<uint16>(EntityId::CharacterEnd);
}

static_assert(sizeof(EntityId) == sizeof(uint16));

/*---------- 룸 및 권한 상태 ----------*/
enum class RoomState : uint8
{
	Waiting = 0,
	Loading = 1,
	Playing = 2,
	Finished = 3
};

struct HostAuthorityWorldContext
{
	RoomId RoomIdentifier = InvalidRoomId;
	uint32 WorldEpoch = 0;
	uint32 AuthorityEpoch = 0;

	bool operator==(const HostAuthorityWorldContext&) const = default;
};

enum class HostAuthorityMutationResult : uint8
{
	Accepted,
	Duplicate,
	Rejected
};

struct HostAuthorityEndedInfo
{
	HostAuthorityWorldContext Context{};
	uint32 LifecycleRevision = 0;
	uint32 LastHostTick = 0;
};

/*---------- 룸 요청 결과 ----------*/
enum class JoinRoomResult : uint8
{
	Success,
	InvalidPlayer,
	AlreadyJoined,
	RoomFull,
	PasswordMismatch,
	RoomClosing
};

enum class LeaveRoomResult : uint8
{
	Success,
	InvalidPlayer,
	NotInRoom
};

enum class SettingRoomResult : uint8
{
	Success,
	EmptyRoomTitle,
	RoomTitleTooLong,
	InvalidRoomTitleCharacter,
	PasswordRequired,
	PasswordTooLong,
	InvalidPasswordCharacter,
	PublicRoomPasswordNotAllowed
};

enum class PlayerRoomResult : uint8
{
	Success,
	InvalidRoom,
	AlreadyInRoom,
	NotInRoom,
	RoomMismatch
};

