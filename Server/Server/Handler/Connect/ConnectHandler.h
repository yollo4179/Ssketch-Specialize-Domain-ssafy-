#pragma once

#include "Types.h"

#include "Model/Room/RoomTypes.h"

#include "Packets/PacketResultCode.h"

class ClientSession;

class ConnectHandler
{

public:
	using PacketBytes = std::span<const BYTE>;

	static void HandleConnect(
		ClientSession& session,
		PacketBytes packet
	);
private:
	static void SendConnectResponse(
		ClientSession& session,
		PacketResultCode result,
		PlayerId playerId
	);


private:
	ConnectHandler() = delete;
};
