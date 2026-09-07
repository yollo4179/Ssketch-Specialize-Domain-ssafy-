#pragma once

#include "Types.h"

using RoomId = uint64;
using PlayerId = uint64;

// Entity ID 영역을 종류별로 예약합니다. 현재 서버가 발급하는 Entity는 캐릭터뿐입니다.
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

enum class RoomState : uint8
{
	Waiting = 0,
	Loading = 1,
	Playing = 2,
	Finished = 3
};

// Host-authority context는 현재 클라이언트 계약에 맞춰 RoomId만 64-bit를 유지합니다.
// worldEpoch은 매치 incarnation, authorityEpoch은 이전 호스트 패킷을 막는 fencing 값입니다.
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
