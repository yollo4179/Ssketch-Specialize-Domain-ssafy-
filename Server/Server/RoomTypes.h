#pragma once

#include "Types.h"

using RoomId = uint64;
using PlayerId = uint64;

inline constexpr RoomId InvalidRoomId = 0;
inline constexpr PlayerId InvalidPlayerId = 0;
inline constexpr uint32 MinRoomPlayerCount = 1;
inline constexpr uint32 MaxRoomPlayerCount = 6;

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
