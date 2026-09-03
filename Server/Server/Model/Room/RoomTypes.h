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
