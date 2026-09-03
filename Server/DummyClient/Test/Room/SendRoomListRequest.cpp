#include "pch.h"

#include "NetworkTest.h"
#include "Test/Connect/NetworkTestUtils.h"

#include "Packets/Room/RoomPacket.h"
#include "Packets/PacketIdentifier.h"

#include <iostream>


bool SendRoomListRequest(SOCKET socket)
{
	if (socket == INVALID_SOCKET)
		return false;

	RoomPacket::C2SRoomListRequestPacket request{};

	request.Header.size =
		static_cast<uint16>(
			sizeof(request)
			);

	request.Header.packetId =
		static_cast<uint16>(
			PacketIdentifier::C2SRoomListRequest
			);

	std::cout
		<< "[Room List Request]"
		<< std::endl;

	if (SendAll(
		socket,
		reinterpret_cast<const char*>(
			&request
			),
		static_cast<int32>(
			sizeof(request)
			)
	) == false)
	{
		std::cout
			<< "Room List Request Send Failed"
			<< std::endl;

		return false;
	}

	return true;
}