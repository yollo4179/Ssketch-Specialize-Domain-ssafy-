#pragma once

#include "Model/Room/RoomTypes.h"
#include "Packets/Connect/ConnectPacket.h"
#include "Packets/PacketResultCode.h"
#include "Types.h"

#include <span>

class ClientSession;

class ConnectHandler final
{
public:
	using PacketBytes = std::span<const BYTE>;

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
