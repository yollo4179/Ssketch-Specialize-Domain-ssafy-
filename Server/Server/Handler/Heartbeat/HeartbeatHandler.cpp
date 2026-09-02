#include "pch.h"

#include "Handler/Heartbeat/HeartbeatHandler.h"

#include "Handler/Utils/PacketUtils.h"

#include "Session/SessionManager.h"
#include "Session/ClientSession.h"

#include "Packets/PacketIdentifier.h"

namespace
{
	constexpr auto HeartbeatTimeout = std::chrono::seconds(15);
}



bool HeartbeatHandler::HandleHeartbeatResponse(
	ClientSession& session, 
	const HeartbeatPacket::C2SHeartbeatResponsePacket& packet
)
{
	static_cast<void>(session);
	static_cast<void>(packet);
	return true;
}

void HeartbeatHandler::Tick(SessionManager& sessionManager)
{
	const auto sessions = sessionManager.GetSessionSnapshot();

	for (const ClientSessionRef& session : sessions)
	{
		if (session == nullptr)
			continue;

		if (session->IsConnected() == false)
			continue;

		//마지막 패킷 수신으로부터 15초 경과
		if (session->IsRecvTimedOut(HeartbeatTimeout))
		{
			LogManager::Info(
				"heartbeat_timeout",
				"session_id=" +
				std::to_string(session->GetSessionId())
			);
			session->Disconnect();
			continue;
		}

		HeartbeatPacket::S2CHeartbeatRequestPacket request{};

		PacketUtils::SendFixed(
			*session,
			PacketIdentifier::S2CHeartbeatRequestPacket,
			request
		);
	}
}
