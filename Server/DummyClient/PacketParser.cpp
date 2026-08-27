#include "pch.h"

#include "PacketParser.h"

#include <iostream>

bool PacketParser::Push(const char* data, uint32 dataSize)
{
	if (data == nullptr || dataSize == 0)
		return false;

	const BYTE* begin = reinterpret_cast<const BYTE*>(data);
	m_buffer.insert(m_buffer.end(), begin, begin + dataSize);

	while (m_buffer.size() >= HeaderSize)
	{
		const uint16 packetSize = ReadUInt16LittleEndian(m_buffer.data());
		const uint16 packetId = ReadUInt16LittleEndian(m_buffer.data() + sizeof(uint16));

		if (packetSize < HeaderSize || packetSize > MaxPacketSize)
		{
			std::cout
				<< "[Packet Error] invalid size="
				<< packetSize
				<< std::endl;

			m_buffer.clear();
			return false;
		}

		if (m_buffer.size() < packetSize)
			return true;

		PrintPacket(packetId, packetSize);
		m_buffer.erase(m_buffer.begin(), m_buffer.begin() + packetSize);
	}

	return true;
}

uint16 PacketParser::ReadUInt16LittleEndian(const BYTE* data)
{
	return static_cast<uint16>(data[0]) |
		(static_cast<uint16>(data[1]) << 8);
}

void PacketParser::PrintPacket(uint16 packetId, uint16 packetSize)
{
	std::cout
		<< "[Recv Packet] id="
		<< packetId
		<< ", size="
		<< packetSize
		<< ", payload="
		<< packetSize - HeaderSize
		<< " bytes"
		<< std::endl;
}
