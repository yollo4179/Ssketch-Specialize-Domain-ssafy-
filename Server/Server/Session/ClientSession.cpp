#include "pch.h"

#include "Session/SessionManager.h"
#include "Session/ClientSession.h"
#include "Model/Player/Player.h"
#include "HandlerEx/PacketHandlerEx.h"
#include "HandlerEx/Room/RoomHandler.h"


#include <cstring>
#include <iostream>

#include "Network/Packet/TCPPacketHeader.h"
#include "Network/Buffer/SendBuffer.h"

ClientSession::ClientSession(
	SessionManager& sessionManager)
	:_sessionManager(sessionManager)
{
}

std::shared_ptr<Player> ClientSession::GetPlayer() const
{
	return _player;
}

SessionManager& ClientSession::GetSessionManager() const
{
	return _sessionManager;
}

void ClientSession::OnConnected()
{

	auto session =
		std::static_pointer_cast<ClientSession>(shared_from_this());

	_sessionId = _sessionManager.Add(session);
	_player = Player::Create(_sessionId);
	if (_player != nullptr)
		_player->SetNickname(L"Player" + std::to_wstring(_sessionId));

	std::cout
		<< "ClientSession Connected"
		<< "/SessionId: "
		<< _sessionId
		<<"/SessionCount : "
		<<_sessionManager.GetSessionCount()
		<< std::endl;
}

void ClientSession::OnDisconnected()
{
	const uint64 sessionId = _sessionId;
	RoomHandler::HandleDisconnect(*this);

	if (_sessionId != 0)
	{
		_sessionManager.Remove(_sessionId);
		_sessionId = 0;
	}
	_player.reset();

	std::cout
		<< "ClientSession Disconnected"
		<<"/ SessionId: "
		<<sessionId
		<<"/SessionCount: "
		<<_sessionManager.GetSessionCount()
		<< std::endl;

}

void ClientSession::OnRecvPacket(
	const char* buffer,
	uint32 len)
{
	if (buffer == nullptr)
		return;

	if (len < sizeof(TCPPacketHeader))
		return;

	PacketHandlerEx::GetInstance()->Dispatch(*this, buffer, len);
}
