#pragma once

#include "Types.h"

#pragma pack(push, 1)
struct TCPPacketHeader
{
	uint16 size;
	uint16 packetId;
};
#pragma pack(pop)

static_assert(sizeof(TCPPacketHeader) == 4);
