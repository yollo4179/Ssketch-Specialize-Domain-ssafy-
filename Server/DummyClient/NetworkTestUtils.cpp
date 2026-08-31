#include "pch.h"

#include "NetworkTestUtils.h"

#include <cstring>
#include <iostream>

#include "Network/Packet/TCPPacketHeader.h"

bool SendAll(
	SOCKET socket,
	const char* buffer,
	int32 len
)
{
	if (socket == INVALID_SOCKET)
		return false;

	if (buffer == nullptr)
		return false;

	if (len <= 0)
		return false;

	int32 totalSent = 0;

	while (totalSent < len)
	{
		const int32 sendResult = ::send(
			socket,
			buffer + totalSent,
			len - totalSent,
			0
		);

		if (sendResult == SOCKET_ERROR)
		{
			std::cout
				<< "SendFailed: "
				<< ::WSAGetLastError()
				<< std::endl;

			return false;
		}

		if (sendResult == 0)
			return false;

		totalSent += sendResult;
	}
	return true;
}

std::vector<char> MakeTestPacket(
	uint16 packetId,
	const char* payload,
	uint16 payloadSize
)
{
	const uint16  packetSize = static_cast<uint16>(sizeof(TCPPacketHeader) + payloadSize);

	std::vector<char> packet(packetSize);

	TCPPacketHeader header{};

	header.size = packetSize;
	header.packetId = packetId;

	std::memcpy(
		packet.data(),
		&header,
		sizeof(TCPPacketHeader)
	);

	if (payload != nullptr && payloadSize > 0)
	{
		std::memcpy(
			packet.data() + sizeof(TCPPacketHeader),
			payload,
			payloadSize
			);
	}
	return packet;
}