#pragma once

#include "Network/Packet/TCPPacketHeader.h"

class HeartbeatPacket final
{
public:
#pragma pack(push,1)
	struct S2CHeartbeatRequestPacket
	{
		TCPPacketHeader Header;
	};

	struct C2SHeartbeatResponsePacket
	{
		TCPPacketHeader Header;
	};

#pragma pack(pop)
private:
	HeartbeatPacket() = delete;
};

static_assert(sizeof(HeartbeatPacket::S2CHeartbeatRequestPacket) == 4);
static_assert(sizeof(HeartbeatPacket::C2SHeartbeatResponsePacket) == 4);