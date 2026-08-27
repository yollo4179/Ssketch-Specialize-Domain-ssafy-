#pragma once

#include "Types.h"

#pragma pack(push, 1)
struct PacketHeader
{
	uint16 size;
	uint16 packetId;
	uint32 sequence;
};
#pragma pack(pop)

static_assert(sizeof(PacketHeader) == 8);
