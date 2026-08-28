#pragma once

#include "../Common/PacketHeader.h"
#include "../Common/PacketIdentifier.h"
#include "../Common/PacketResultCode.h"
#include "../../RoomTypes.h"
#include "Types.h"

class RoomPacket final
{
public:
	inline static constexpr uint8 MaximumRoomTitleBytes = 60;
	inline static constexpr uint8 MaximumPasswordBytes = 20;
	inline static constexpr uint8 MaximumNicknameBytes = 60;

	using RoomState = ::RoomState;

#pragma pack(push, 1)
	struct C2SRoomListRequestPacket
	{
		PacketHeader Header;
	};

	struct S2CRoomListResponsePrefix
	{
		PacketHeader Header;
		PacketResultCode Result;
		uint16 RoomCount;
	};

	// Each entry is RoomSummaryPrefix followed by RoomTitleByteLength bytes of RoomTitleUtf8.
	struct RoomSummaryPrefix
	{
		uint64 RoomIdentifier;
		RoomState State;
		uint8 PlayerCount;
		uint8 MaximumPlayers;
		uint8 GameModeIdentifier;
		uint8 IsPrivateRoom;
		uint8 RoomTitleByteLength;
	};

	enum class LeaveReasonCode : uint16
	{
		SelfLeave = 0,
		Kicked = 1,
		Disconnected = 2,
		RoomClosed = 3,
		HostLeft = 4
	};

	// Payload order: RoomTitleUtf8, then PasswordUtf8.
	struct C2SRoomCreateRequestPrefix
	{
		PacketHeader Header;
		uint8 MaximumPlayers;
		uint8 GameModeIdentifier;
		uint8 IsPrivateRoom;
		uint8 RoomTitleByteLength;
		uint8 PasswordByteLength;
	};

	struct S2CRoomCreateResponsePacket
	{
		PacketHeader Header;
		PacketResultCode Result;
		uint64 RoomIdentifier;
	};

	// PasswordByteLength bytes of PasswordUtf8 follow this prefix.
	struct C2SRoomJoinRequestPrefix
	{
		PacketHeader Header;
		uint64 RoomIdentifier;
		uint8 PasswordByteLength;
	};

	// Success payload order:
	// 1. RoomTitleByteLength bytes of RoomTitleUtf8.
	// 2. PlayerCount entries, each PlayerSummaryPrefix followed by NicknameUtf8.
	struct S2CRoomJoinResponsePrefix
	{
		PacketHeader Header;
		PacketResultCode Result;
		uint64 RoomIdentifier;
		uint64 HostPlayerIdentifier;
		uint8 MaximumPlayers;
		uint8 PlayerCount;
		RoomState State;
		uint8 GameModeIdentifier;
		uint8 IsPrivateRoom;
		uint8 RoomTitleByteLength;
	};

	// NicknameByteLength bytes of NicknameUtf8 follow this prefix.
	struct PlayerSummaryPrefix
	{
		uint64 PlayerIdentifier;
		uint8 IsReady;
		uint32 SkinIdentifier;
		uint8 NicknameByteLength;
	};

	// NicknameByteLength bytes of NicknameUtf8 follow this prefix.
	struct BroadRoomJoinNotificationPrefix
	{
		PacketHeader Header;
		uint64 PlayerIdentifier;
		uint8 IsReady;
		uint32 SkinIdentifier;
		uint8 NicknameByteLength;
	};

	struct C2SRoomLeaveRequestPacket
	{
		PacketHeader Header;
	};

	struct BroadRoomLeaveNotificationPacket
	{
		PacketHeader Header;
		uint64 PlayerIdentifier;
		LeaveReasonCode ReasonCode;
	};

	struct BroadRoomDeletedNotificationPacket
	{
		PacketHeader Header;
		uint64 RoomIdentifier;
		LeaveReasonCode ReasonCode;
	};

	struct C2SGameReadyRequestPacket
	{
		PacketHeader Header;
		uint8 IsReady;
	};

	struct S2CGameReadyResponsePacket
	{
		PacketHeader Header;
		PacketResultCode Result;
		uint8 IsReady;
	};

	struct BroadGameReadyNotificationPacket
	{
		PacketHeader Header;
		uint64 PlayerIdentifier;
		uint8 IsReady;
	};

	struct C2SPlayerKickRequestPacket
	{
		PacketHeader Header;
		uint64 TargetPlayerIdentifier;
	};

	struct S2CPlayerKickResponsePacket
	{
		PacketHeader Header;
		PacketResultCode Result;
		uint64 TargetPlayerIdentifier;
	};

	struct BroadPlayerKickNotificationPacket
	{
		PacketHeader Header;
		uint64 TargetPlayerIdentifier;
		uint64 HostPlayerIdentifier;
		LeaveReasonCode ReasonCode;
	};

	struct C2SGameStartRequestPacket
	{
		PacketHeader Header;
	};

	struct S2CGameStartResponsePacket
	{
		PacketHeader Header;
		PacketResultCode Result;
	};

	struct BroadGameStartNotificationPacket
	{
		PacketHeader Header;
		uint32 StartServerTick;
		uint32 RandomSeed;
		uint16 SceneIdentifier;
	};

	struct C2SPlayerSkinChangeRequestPacket
	{
		PacketHeader Header;
		uint32 SkinIdentifier;
	};

	struct S2CPlayerSkinChangeResponsePacket
	{
		PacketHeader Header;
		PacketResultCode Result;
		uint32 SkinIdentifier;
	};

	struct BroadPlayerSkinChangeNotificationPacket
	{
		PacketHeader Header;
		uint64 PlayerIdentifier;
		uint32 SkinIdentifier;
	};

	struct S2CRoomLeaveResponsePacket
	{
		PacketHeader Header;
		PacketResultCode Result;
	};

	struct BroadHostChangedNotificationPacket
	{
		PacketHeader Header;
		uint64 NewHostPlayerIdentifier;
	};
#pragma pack(pop)

private:
	RoomPacket() = delete;
};

static_assert(sizeof(RoomPacket::C2SRoomListRequestPacket) == 8);
static_assert(sizeof(RoomPacket::S2CRoomListResponsePrefix) == 12);
static_assert(sizeof(RoomPacket::RoomSummaryPrefix) == 14);
static_assert(sizeof(RoomPacket::C2SRoomCreateRequestPrefix) == 13);
static_assert(sizeof(RoomPacket::S2CRoomCreateResponsePacket) == 18);
static_assert(sizeof(RoomPacket::C2SRoomJoinRequestPrefix) == 17);
static_assert(sizeof(RoomPacket::S2CRoomJoinResponsePrefix) == 32);
static_assert(sizeof(RoomPacket::PlayerSummaryPrefix) == 14);
static_assert(sizeof(RoomPacket::BroadRoomJoinNotificationPrefix) == 22);
static_assert(sizeof(RoomPacket::C2SRoomLeaveRequestPacket) == 8);
static_assert(sizeof(RoomPacket::BroadRoomLeaveNotificationPacket) == 18);
static_assert(sizeof(RoomPacket::BroadRoomDeletedNotificationPacket) == 18);
static_assert(sizeof(RoomPacket::C2SGameReadyRequestPacket) == 9);
static_assert(sizeof(RoomPacket::S2CGameReadyResponsePacket) == 11);
static_assert(sizeof(RoomPacket::BroadGameReadyNotificationPacket) == 17);
static_assert(sizeof(RoomPacket::C2SPlayerKickRequestPacket) == 16);
static_assert(sizeof(RoomPacket::S2CPlayerKickResponsePacket) == 18);
static_assert(sizeof(RoomPacket::BroadPlayerKickNotificationPacket) == 26);
static_assert(sizeof(RoomPacket::C2SGameStartRequestPacket) == 8);
static_assert(sizeof(RoomPacket::S2CGameStartResponsePacket) == 10);
static_assert(sizeof(RoomPacket::BroadGameStartNotificationPacket) == 18);
static_assert(sizeof(RoomPacket::C2SPlayerSkinChangeRequestPacket) == 12);
static_assert(sizeof(RoomPacket::S2CPlayerSkinChangeResponsePacket) == 14);
static_assert(sizeof(RoomPacket::BroadPlayerSkinChangeNotificationPacket) == 20);
static_assert(sizeof(RoomPacket::S2CRoomLeaveResponsePacket) == 10);
static_assert(sizeof(RoomPacket::BroadHostChangedNotificationPacket) == 16);
