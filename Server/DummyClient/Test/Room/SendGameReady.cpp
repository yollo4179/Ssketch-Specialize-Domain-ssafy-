#include "pch.h"

#include "NetworkTest.h"

#include "Packets/PacketIdentifier.h"
#include "Packets/Room/RoomPacket.h"

#include "Test/Connect/NetworkTestUtils.h"

#include <iostream>

bool SendGameReadyTest(
	SOCKET socket,
	bool isReady)
{
	RoomPacket::
		C2SGameReadyRequestPacket
		request{};

	request.Header.size =
		static_cast<uint16>(
			sizeof(request));

	request.Header.packetId =
		static_cast<uint16>(
			PacketIdentifier::
			C2SGameReadyRequest);

	request.IsReady =
		isReady ? 1 : 0;

	if (SendAll(
		socket,
		reinterpret_cast<const char*>(
			&request),
		sizeof(request)) == false)
	{
		std::cout
			<< "[Game Ready] Send Failed"
			<< std::endl;

		return false;
	}

	std::cout
		<< "[Game Ready] Sent"
		<< " / IsReady: "
		<< static_cast<uint32>(
			request.IsReady)
		<< std::endl;

	return true;
}