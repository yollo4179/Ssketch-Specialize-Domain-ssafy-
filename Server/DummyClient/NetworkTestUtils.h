#pragma once

#include <WinSock2.h>

#include <vector>

#include "Types.h"

bool SendAll(
	SOCKET socket,
	const char* buffer,
	int32 len
);

std::vector<char> MakeTestPacket(
	uint16 packetId,
	const char* payload,
	uint16 payloadSIze
);