#pragma once

#include "Types.h"

enum class PacketIdentifier : uint16
{
	LoginRequest = 900,                // C2S
	LoginResponse = 901,               // S2C

	RoomCreateRequest = 1000,          // C2S
	RoomCreateResponse = 1001,         // S2C
	RoomListRequest = 1002,            // C2S
	RoomListResponse = 1003,           // S2C
	RoomJoinRequest = 1004,            // C2S
	RoomJoinResponse = 1005,           // S2C
	RoomJoinNotification = 1006,       // Broad
	RoomLeaveRequest = 1007,           // C2S
	RoomLeaveNotification = 1008,      // Broad
	RoomDeletedNotification = 1009,    // Broad
	GameReadyRequest = 1010,           // C2S
	GameReadyResponse = 1011,          // S2C
	GameReadyNotification = 1012,      // Broad
	PlayerKickRequest = 1013,          // C2S
	PlayerKickResponse = 1014,         // S2C
	PlayerKickNotification = 1015,     // Broad
	GameStartRequest = 1016,           // C2S
	GameStartResponse = 1017,          // S2C
	GameStartNotification = 1018,      // Broad
	PlayerSkinChangeRequest = 1019,    // C2S
	RoomLeaveResponse = 1020,          // S2C
	HostChangedNotification = 1021,    // Broad
	PlayerSkinChangeResponse = 1022,   // S2C
	PlayerSkinChangeNotification = 1023 // Broad
};
