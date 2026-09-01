#pragma once

#include "Types.h"

struct UDPPacketHeader
{
	uint16 packetId;
	uint16 sequence;
};

#pragma pack(pop)