#pragma once

#include "Types.h"

// UDP는 datagram 하나를 논리 패킷 하나로 사용하며 sequence로 중복·역전 수신을 판별합니다.
#pragma pack(push, 1)
struct UDPPacketHeader
{
	uint16 size;
	uint16 packetId;
	uint32 sequence;
};
#pragma pack(pop)

static_assert(sizeof(UDPPacketHeader) == 8);
