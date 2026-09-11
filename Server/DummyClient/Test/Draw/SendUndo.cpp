#include "pch.h"

#include <iostream>
#include "NetworkTest.h"
#include "Test/Connect/NetworkTestUtils.h"
#include "Network/Socket/SocketUtils.h"
#include "Model/Room/Types/RoomTypes.h"
#include "Packets/Draw/DrawPacket.h"
#include "Handler/Utils/PacketUtils.h"
#include "Network/Packet/TCPPacketHeader.h"


bool SendDrawUndoRequest(
	SOCKET socket,
	PlayerId targetPlayerId)
{
	DrawPacket::C2SDrawUndoRequestPacket packet{};

	packet.TargetPlayerIdentifier =
		targetPlayerId;

	PacketUtils::SetHeader(
		packet.Header,
		PacketIdentifier::C2SDrawUndoRequest,
		sizeof(packet));

	return SendAll(
		socket,
		reinterpret_cast<const char*>(&packet),
		sizeof(packet));
}