#pragma once

#include "Packets/Heartbeat/HeartbeatPacket.h"

class ClientSession;
class SessionManager;

class HeartbeatHandler final
{
public:
	static bool HandleHeartbeatResponse(
		ClientSession& session,
		const HeartbeatPacket::C2SHeartbeatResponsePacket& packet
	);

	static void Tick(SessionManager& sessionManager);

private:
	HeartbeatHandler() = delete;
};

