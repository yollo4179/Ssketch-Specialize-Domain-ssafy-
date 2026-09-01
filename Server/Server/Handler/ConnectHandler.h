#pragma once

#include "Types.h"

#include "Model/Room/RoomTypes.h"

#include "Packets/PacketResultCode.h"

class ClientSession;

class ConnectHandler
{

public:
	static void HandleLogin(
		ClientSession& session,
		const char* buffer,
		uint32 len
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
