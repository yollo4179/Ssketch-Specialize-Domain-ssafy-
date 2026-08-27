#pragma once

#include "../Common/PacketHeader.h"
#include "../Common/PacketIdentifier.h"
#include "../Common/PacketResultCode.h"
#include "Types.h"

class RoomPacket final
{
public:
	inline static constexpr uint8 MaximumRoomTitleBytes = 20;
	inline static constexpr uint8 MaximumPasswordBytes = 20;

	enum class RoomState : uint8
	{
		Waiting = 0,
		Loading = 1,
		Playing = 2,
		Finished = 3
	};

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

	struct RoomSummaryPrefix
	{
		uint64 RoomIdentifier;
		RoomState State;
		uint8 PlayerCount;
		uint8 MaximumPlayers;
		uint8 RoomTitleByteLength;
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

	struct S2CRoomJoinResponsePrefix
	{
		PacketHeader Header;
		PacketResultCode Result;
		uint64 RoomIdentifier;
		uint64 HostPlayerIdentifier;
		uint8 MaximumPlayers;
		uint8 PlayerCount;
	};

	struct PlayerSummaryPrefix
	{
		uint64 PlayerIdentifier;
		uint8 IsReady;
		uint8 NicknameByteLength;
	};

	struct BroadRoomJoinNotificationPrefix
	{
		PacketHeader Header;
		uint64 PlayerIdentifier;
		uint8 IsReady;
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
		uint16 ReasonCode;
	};

	struct BroadRoomDeletedNotificationPacket
	{
		PacketHeader Header;
		uint64 RoomIdentifier;
		uint16 ReasonCode;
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
		uint16 ReasonCode;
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
static_assert(sizeof(RoomPacket::RoomSummaryPrefix) == 12);
static_assert(sizeof(RoomPacket::C2SRoomCreateRequestPrefix) == 13);
static_assert(sizeof(RoomPacket::S2CRoomCreateResponsePacket) == 18);
static_assert(sizeof(RoomPacket::C2SRoomJoinRequestPrefix) == 17);
static_assert(sizeof(RoomPacket::S2CRoomJoinResponsePrefix) == 28);
static_assert(sizeof(RoomPacket::PlayerSummaryPrefix) == 10);
static_assert(sizeof(RoomPacket::BroadRoomJoinNotificationPrefix) == 18);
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
static_assert(sizeof(RoomPacket::S2CRoomLeaveResponsePacket) == 10);
static_assert(sizeof(RoomPacket::BroadHostChangedNotificationPacket) == 16);
