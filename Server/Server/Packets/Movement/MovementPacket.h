#pragma once

#include "Model/Room/Types/RoomTypes.h"
#include "Network/Packet/UDPPacketHeader.h"
#include "Types.h"

class MovementPacket final
{
public:
	inline static constexpr uint8 MaximumEntitiesPerRoom = 6;
	inline static constexpr uint16 KnownCharacterStateFlags = 0x000F;

#pragma pack(push, 1)
	// DOCX 3003: 헤더를 포함해 정확히 51 bytes입니다.
	struct C2SUpdateCharacterStateRequestPacket
	{
		UDPPacketHeader Header;
		EntityId EntityIdentifier;
		uint32 ClientTick;
		float PositionX;
		float PositionY;
		float PositionZ;
		float Yaw;
		float VelocityX;
		float VelocityY;
		float VelocityZ;
		uint16 StateFlags;
		uint8 ActionState;
		uint16 ActionSequence;
		uint32 ActionStartTick;
	};

	// DOCX 3004: 13-byte prefix 뒤에 39-byte record가 EntityCount개 이어집니다.
	struct S2CRoomCharacterSnapshotPrefix
	{
		UDPPacketHeader Header;
		uint32 ServerTick;
		uint8 EntityCount;
	};

	struct CharacterSnapshotRecord
	{
		EntityId EntityIdentifier;
		float PositionX;
		float PositionY;
		float PositionZ;
		float Yaw;
		float VelocityX;
		float VelocityY;
		float VelocityZ;
		uint16 StateFlags;
		uint8 ActionState;
		uint16 ActionSequence;
		uint32 ActionStartTick;
	};
#pragma pack(pop)

private:
	MovementPacket() = delete;
};

static_assert(sizeof(MovementPacket::C2SUpdateCharacterStateRequestPacket) == 51);
static_assert(sizeof(MovementPacket::S2CRoomCharacterSnapshotPrefix) == 13);
static_assert(sizeof(MovementPacket::CharacterSnapshotRecord) == 39);
