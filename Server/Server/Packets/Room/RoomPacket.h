#pragma once

#include "Network/Packet/TCPPacketHeader.h"
#include "Packets/PacketIdentifier.h"
#include "Packets/PacketResultCode.h"
#include "Model/Room/Types/RoomTypes.h"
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
		TCPPacketHeader Header;
	};

	struct S2CRoomListResponsePrefix
	{
		TCPPacketHeader Header;
		PacketResultCode Result;
		uint16 RoomCount;
	};

	// Each entry is RoomSummaryPrefix, RoomTitleUtf8, HostNicknameByteLength,
	// and HostNicknameUtf8 in that order.
	struct RoomSummaryPrefix
	{
		uint64 RoomIdentifier;
		// 사람이 부를 수 있는 6자리 코드입니다. PACKET_SPEC.md 3.4 를 봅니다.
		uint32 RoomCode;
		RoomState State;
		uint8 PlayerCount;
		uint8 MaximumPlayers;
		uint8 TotalRounds;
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
		TCPPacketHeader Header;
		uint8 MaximumPlayers;
		uint8 TotalRounds;
		uint8 IsPrivateRoom;
		uint8 RoomTitleByteLength;
		uint8 PasswordByteLength;
		// bit0 = 인공지능 평가자. 켠 방에서만 AI 판정(2304)을 받습니다. 나머지 비트는 0.
		uint8 RoomOptions;
	};

	inline static constexpr uint8 RoomOptionAiEvaluator = 0x01;
	inline static constexpr uint8 KnownRoomOptions = RoomOptionAiEvaluator;

	struct S2CRoomCreateResponsePacket
	{
		TCPPacketHeader Header;
		PacketResultCode Result;
		uint64 RoomIdentifier;
		// Room 자체가 아니라 생성과 동시에 Spawn된 방장 캐릭터의 EntityId입니다.
		EntityId CreatorEntityIdentifier;
		// 방장이 남에게 알려 줄 수 있도록 생성 응답에도 코드를 싣습니다. 실패 시 0입니다.
		uint32 RoomCode;
	};

	// PasswordByteLength bytes of PasswordUtf8 follow this prefix.
	struct C2SRoomJoinRequestPrefix
	{
		TCPPacketHeader Header;
		uint64 RoomIdentifier;
		uint8 PasswordByteLength;
	};

	// Success payload order:
	// 1. RoomTitleByteLength bytes of RoomTitleUtf8.
	// 2. PlayerCount entries, each PlayerSummaryPrefix followed by NicknameUtf8.
	struct S2CRoomJoinResponsePrefix
	{
		TCPPacketHeader Header;
		PacketResultCode Result;
		uint64 RoomIdentifier;
		uint64 HostPlayerIdentifier;
		uint8 MaximumPlayers;
		uint8 PlayerCount;
		RoomState State;
		uint8 TotalRounds;
		uint8 IsPrivateRoom;
		uint8 RoomTitleByteLength;
	};

	struct C2SRoomFindByCodeRequestPacket
	{
		TCPPacketHeader Header;
		uint32 RoomCode;
	};

	struct S2CRoomFindByCodeResponsePacket
	{
		TCPPacketHeader Header;
		PacketResultCode Result;
		uint64 RoomIdentifier;
	};

	// NicknameByteLength bytes of NicknameUtf8 follow this prefix.
	struct PlayerSummaryPrefix
	{
		uint64 PlayerIdentifier;
		EntityId EntityIdentifier;
		uint8 IsReady;
		uint32 SkinIdentifier;
		uint8 NicknameByteLength;
	};

	// NicknameByteLength bytes of NicknameUtf8 follow this prefix.
	struct BroadRoomJoinNotificationPrefix
	{
		TCPPacketHeader Header;
		uint64 PlayerIdentifier;
		EntityId EntityIdentifier;
		uint8 IsReady;
		uint32 SkinIdentifier;
		uint8 NicknameByteLength;
	};

	struct C2SRoomLeaveRequestPacket
	{
		TCPPacketHeader Header;
	};

	struct BroadRoomLeaveNotificationPacket
	{
		TCPPacketHeader Header;
		uint64 PlayerIdentifier;
		LeaveReasonCode ReasonCode;
	};

	struct BroadRoomDeletedNotificationPacket
	{
		TCPPacketHeader Header;
		uint64 RoomIdentifier;
		LeaveReasonCode ReasonCode;
	};

	struct C2SGameReadyRequestPacket
	{
		TCPPacketHeader Header;
		uint8 IsReady;
	};

	struct S2CGameReadyResponsePacket
	{
		TCPPacketHeader Header;
		PacketResultCode Result;
		uint8 IsReady;
	};

	struct BroadGameReadyNotificationPacket
	{
		TCPPacketHeader Header;
		uint64 PlayerIdentifier;
		uint8 IsReady;
	};

	struct C2SPlayerKickRequestPacket
	{
		TCPPacketHeader Header;
		uint64 TargetPlayerIdentifier;
	};

	struct S2CPlayerKickResponsePacket
	{
		TCPPacketHeader Header;
		PacketResultCode Result;
		uint64 TargetPlayerIdentifier;
	};

	struct BroadPlayerKickNotificationPacket
	{
		TCPPacketHeader Header;
		uint64 TargetPlayerIdentifier;
		uint64 HostPlayerIdentifier;
		LeaveReasonCode ReasonCode;
	};

	struct C2SGameStartRequestPacket
	{
		TCPPacketHeader Header;
	};

	struct S2CGameStartResponsePacket
	{
		TCPPacketHeader Header;
		PacketResultCode Result;
	};

	struct BroadGameStartNotificationPacket
	{
		TCPPacketHeader Header;
		uint32 StartServerTick;
		uint32 RandomSeed;
		uint16 TotalRounds;
	};

	struct C2SPlayerSkinChangeRequestPacket
	{
		TCPPacketHeader Header;
		uint32 SkinIdentifier;
	};

	struct S2CPlayerSkinChangeResponsePacket
	{
		TCPPacketHeader Header;
		PacketResultCode Result;
		uint32 SkinIdentifier;
	};

	struct BroadPlayerSkinChangeNotificationPacket
	{
		TCPPacketHeader Header;
		uint64 PlayerIdentifier;
		uint32 SkinIdentifier;
	};

	struct S2CRoomLeaveResponsePacket
	{
		TCPPacketHeader Header;
		PacketResultCode Result;
	};

	struct BroadHostChangedNotificationPacket
	{
		TCPPacketHeader Header;
		uint64 NewHostPlayerIdentifier;
	};
#pragma pack(pop)

private:
	RoomPacket() = delete;
};

static_assert(sizeof(RoomPacket::C2SRoomListRequestPacket) == 4);
static_assert(sizeof(RoomPacket::S2CRoomListResponsePrefix) == 8);
static_assert(sizeof(RoomPacket::RoomSummaryPrefix) == 18);
static_assert(sizeof(RoomPacket::C2SRoomCreateRequestPrefix) == 10);
static_assert(sizeof(RoomPacket::S2CRoomCreateResponsePacket) == 20);
static_assert(sizeof(RoomPacket::C2SRoomJoinRequestPrefix) == 13);
static_assert(sizeof(RoomPacket::S2CRoomJoinResponsePrefix) == 28);
static_assert(sizeof(RoomPacket::PlayerSummaryPrefix) == 16);
static_assert(sizeof(RoomPacket::BroadRoomJoinNotificationPrefix) == 20);
static_assert(sizeof(RoomPacket::C2SRoomLeaveRequestPacket) == 4);
static_assert(sizeof(RoomPacket::BroadRoomLeaveNotificationPacket) == 14);
static_assert(sizeof(RoomPacket::BroadRoomDeletedNotificationPacket) == 14);
static_assert(sizeof(RoomPacket::C2SGameReadyRequestPacket) == 5);
static_assert(sizeof(RoomPacket::S2CGameReadyResponsePacket) == 7);
static_assert(sizeof(RoomPacket::BroadGameReadyNotificationPacket) == 13);
static_assert(sizeof(RoomPacket::C2SPlayerKickRequestPacket) == 12);
static_assert(sizeof(RoomPacket::S2CPlayerKickResponsePacket) == 14);
static_assert(sizeof(RoomPacket::BroadPlayerKickNotificationPacket) == 22);
static_assert(sizeof(RoomPacket::C2SGameStartRequestPacket) == 4);
static_assert(sizeof(RoomPacket::S2CGameStartResponsePacket) == 6);
static_assert(sizeof(RoomPacket::BroadGameStartNotificationPacket) == 14);
static_assert(sizeof(RoomPacket::C2SPlayerSkinChangeRequestPacket) == 8);
static_assert(sizeof(RoomPacket::S2CPlayerSkinChangeResponsePacket) == 10);
static_assert(sizeof(RoomPacket::BroadPlayerSkinChangeNotificationPacket) == 16);
static_assert(sizeof(RoomPacket::S2CRoomLeaveResponsePacket) == 6);
static_assert(sizeof(RoomPacket::BroadHostChangedNotificationPacket) == 12);
static_assert(sizeof(RoomPacket::C2SRoomFindByCodeRequestPacket) == 8);
static_assert(sizeof(RoomPacket::S2CRoomFindByCodeResponsePacket) == 14);