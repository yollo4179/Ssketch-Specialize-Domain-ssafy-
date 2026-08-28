#pragma once

#include "Types.h"

#pragma pack(push,1)

struct UDPPacketHeader
{
	uint16 packetId;
	uint16 sequence;
};

#pragma pack(pop)