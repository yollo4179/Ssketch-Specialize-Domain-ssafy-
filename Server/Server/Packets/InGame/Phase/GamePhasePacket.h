#pragma once

#include "Network/Packet/TCPPacketHeader.h"
#include "Model/Room/Types/RoomTypes.h"
#include "Types.h"

class GamePhasePacket final
{
public:
#pragma pack(push,1)

	struct S2CGamePhaseUpdateNotificationPacket
	{
		TCPPacketHeader Header;

		GamePhase Phase;

		uint32 PhaseSequence;

		uint64 PhaseEndServerTimeMs;
	};

#pragma pack(pop)
private:
	GamePhasePacket() = delete;
};

static_assert(sizeof(GamePhasePacket::S2CGamePhaseUpdateNotificationPacket) == 17);