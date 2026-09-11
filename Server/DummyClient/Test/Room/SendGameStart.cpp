#include "pch.h"

#include "NetworkTest.h"

#include "Packets/PacketIdentifier.h"
#include "Packets/Room/RoomPacket.h"

#include "Test/Connect/NetworkTestUtils.h"

#include <iostream>

bool SendGameStartTest(
	SOCKET socket)
{
	RoomPacket::
		C2SGameStartRequestPacket
		request{};

	request.Header.size =
		static_cast<uint16>(
			sizeof(request));

	request.Header.packetId =
		static_cast<uint16>(
			PacketIdentifier::
			C2SGameStartRequest);

	if (SendAll(
		socket,
		reinterpret_cast<const char*>(
			&request),
		sizeof(request)) == false)
	{
		std::cout
			<< "[Game Start] Send Failed"
			<< std::endl;

		return false;
	}

	std::cout
		<< "[Game Start] Request Sent"
		<< std::endl;

	return true;
}