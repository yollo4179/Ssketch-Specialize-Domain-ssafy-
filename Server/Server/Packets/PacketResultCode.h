#pragma once

#include "Types.h"

enum class PacketResultCode : uint16
{
	Success = 0,
	InvalidPacket = 1,
	InvalidNickname = 2,
	RoomNotFound = 10,
	RoomFull = 11,
	NotRoomHost = 12,
	InvalidState = 13,
	PasswordMismatch = 14,
	InvalidRoomTitle = 15,
	InvalidPassword = 16,
	AlreadyInRoom = 17,
	NotInRoom = 18,
	EmptyRoomTitle = 19,
	RoomTitleTooLong = 20,
	InvalidRoomTitleCharacter = 21,
	PasswordRequired = 22,
	PasswordTooLong = 23,
	InvalidPasswordCharacter = 24,
	PublicRoomPasswordNotAllowed = 25,
	VoiceNotAvailable = 90,
	VoiceInvalidAction = 91,
	VoiceIdentityMismatch = 92,
	VoiceChannelDenied = 93,
	VoiceTokenGenerationFailed = 94,
	VoiceTokenExpired = 95,
	InternalError = 500
};
