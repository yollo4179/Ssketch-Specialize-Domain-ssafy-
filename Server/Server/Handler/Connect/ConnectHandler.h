#pragma once

#include "Model/Room/Types/RoomTypes.h"
#include "Packets/Connect/ConnectPacket.h"
#include "Packets/PacketResultCode.h"
#include "Packets/PacketTypes.h"

class ClientSession;

class ConnectHandler final
{
public:
	static bool HandleConnect(
		ClientSession& session,
		const ConnectPacket::C2SConnectRequestPrefix& prefix,
		PacketBytes payload);

private:
	static void SendConnectResponse(
		ClientSession& session,
		PacketResultCode result,
		PlayerId playerId);

private:
	ConnectHandler() = delete;
};
