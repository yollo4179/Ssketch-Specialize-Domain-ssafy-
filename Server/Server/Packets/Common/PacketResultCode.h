#pragma once

#include "Types.h"

enum class PacketResultCode : uint16
{
	Success = 0,
	InvalidPacket = 1,
	RoomNotFound = 10,
	RoomFull = 11,
	NotRoomHost = 12,
	InvalidState = 13,
	PasswordMismatch = 14,
	InvalidRoomTitle = 15,
	InvalidPassword = 16,
	AlreadyInRoom = 17,
	NotInRoom = 18,
	InternalError = 500
};
