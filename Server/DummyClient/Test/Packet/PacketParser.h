#pragma once

#include "Types.h"

#include <cstddef>
#include <vector>

class PacketParser
{
public:
	static constexpr uint16 HeaderSize = sizeof(uint16) * 2;
	static constexpr uint16 MaxPacketSize = 4'096;

	bool Push(const char* data, uint32 dataSize);

private:
	static uint16 ReadUInt16LittleEndian(const BYTE* data);
	static void PrintPacket(uint16 packetId, uint16 packetSize);

	std::vector<BYTE> m_buffer;
};
