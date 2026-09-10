#include "pch.h"

#include <iostream>
#include "NetworkTest.h"
#include "Test/Connect/NetworkTestUtils.h"
#include "Network/Socket/SocketUtils.h"
#include "Model/Room/Types/RoomTypes.h"
#include "Packets/Draw/DrawPacket.h"
#include "Handler/Utils/PacketUtils.h"
#include "Network/Packet/TCPPacketHeader.h"

bool SendDrawClearRequest(
	SOCKET socket,
	PlayerId targetPlayerId)
{
	if (targetPlayerId == InvalidPlayerId)
		return false;

	DrawPacket::C2SDrawClearRequestPacket packet{};

	packet.TargetPlayerIdentifier =
		targetPlayerId;

	PacketUtils::SetHeader(
		packet.Header,
		PacketIdentifier::C2SDrawClearRequest,
		sizeof(packet)
	);

	std::cout
		<< "[Draw Clear Request]"
		<< " TargetPlayerId: "
		<< targetPlayerId
		<< std::endl;

	return SendAll(
		socket,
		reinterpret_cast<const char*>(&packet),
		static_cast<int32>(sizeof(packet))
	);
}