#include "Test/Connect/NetworkTestUtils.h"

#include "Packets/Room/RoomPacket.h"
#include "Packets/PacketIdentifier.h"

#include<iostream>
bool SendRoomFindByCodeRequest(
	SOCKET socket,
	uint32 roomCode)
{
	RoomPacket::C2SRoomFindByCodeRequestPacket request{};

	request.Header.size =
		static_cast<uint16>(
			sizeof(request));

	request.Header.packetId =
		static_cast<uint16>(
			PacketIdentifier::
			C2SRoomFindByCodeRequest);

	request.RoomCode = roomCode;

	if (SendAll(
		socket,
		reinterpret_cast<const char*>(
			&request),
		sizeof(request)) == false)
	{
		std::cout
			<< "[Room Find By Code] Send Failed"
			<< " / RoomCode: "
			<< roomCode
			<< std::endl;

		return false;
	}

	std::cout
		<< "[Room Find By Code] Sent"
		<< " / RoomCode: "
		<< roomCode
		<< std::endl;

	return true;
}