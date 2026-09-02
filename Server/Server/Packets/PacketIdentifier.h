#pragma once

#include "Types.h"

enum class PacketIdentifier : uint16
{
	C2SConnectRequestPacket = 900,                // C2S
	S2CConnectResponsePacket = 901,               // S2C
	S2CHeartbeatRequestPacket = 902,	  // S2C
	C2SHeartbeatResponsePacket=903,		  // C2S

	C2SChatRequest = 0x0801,                      // C2S_CHAT_REQ
	S2CChatNotification = 0x0802,                 // S2C_CHAT_NTF
	C2SVoiceTokenRequest = 0x0805,
	S2CVoiceTokenResponse = 0x0806,
	S2CVoiceIdentityNotification = 0x0807,
	C2SVoiceMemberListRequest = 0x0808,
	S2CVoiceMemberListResponse = 0x0809,

	C2SRoomCreateRequest = 1000,          // C2S
	S2CRoomCreateResponse = 1001,         // S2C
	C2SRoomListRequest = 1002,            // C2S
	S2CRoomListResponse = 1003,           // S2C
	C2SRoomJoinRequest = 1004,            // C2S
	S2CRoomJoinResponse = 1005,           // S2C
	S2CRoomJoinNotification = 1006,       // Broad
	C2SRoomLeaveRequest = 1007,           // C2S
	S2CRoomLeaveNotification = 1008,      // Broad
	S2CRoomDeletedNotification = 1009,    // Broad
	C2SGameReadyRequest = 1010,           // C2S
	S2CGameReadyResponse = 1011,          // S2C
	S2CGameReadyNotification = 1012,      // Broad
	C2SPlayerKickRequest = 1013,          // C2S
	S2CPlayerKickResponse = 1014,         // S2C
	S2CPlayerKickNotification = 1015,     // Broad
	C2SGameStartRequest = 1016,           // C2S
	S2CGameStartResponse = 1017,          // S2C
	S2CGameStartNotification = 1018,      // Broad
	C2SPlayerSkinChangeRequest = 1019,    // C2S
	S2CRoomLeaveResponse = 1020,          // S2C
	S2CHostChangedNotification = 1021,    // Broad
	S2CPlayerSkinChangeResponse = 1022,   // S2C
	S2CPlayerSkinChangeNotification = 1023 // Broad
};
