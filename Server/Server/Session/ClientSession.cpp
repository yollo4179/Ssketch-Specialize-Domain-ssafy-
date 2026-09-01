#include "pch.h"

#include "Session/SessionManager.h"
#include "Session/ClientSession.h"
#include "HandlerEx/PacketHandlerEx.h"
#include "HandlerEx/Room/RoomHandler.h"
#include "Packets/PacketHandler.h"

#include <cstring>
#include <iostream>

#include "Model/Player/PlayerManager.h"
#include "Network/Packet/TCPPacketHeader.h"
#include "Network/Buffer/SendBuffer.h"

ClientSession::ClientSession(
	SessionManager& sessionManager,
	PlayerManager& playerManager)
	:_sessionManager(sessionManager),
	_playerManager(playerManager)
{
}

std::shared_ptr<Player> ClientSession::GetPlayer() const
{
	return _playerManager.FindPlayer(_playerId);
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
	RoomHandler::HandleDisconnect(*this);

	if (_playerId != InvalidPlayerId)
	{
		_playerManager.RemovePlayer(_playerId);
		_playerId = InvalidPlayerId;
	}

	const uint64 sessionId = _sessionId;

	if (_sessionId != 0)
	{
		_sessionManager.Remove(_sessionId);
		_sessionId = 0;
	}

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

	if (PacketHandlerEx::GetInstance()->Dispatch(*this, buffer, len))
		return;

	PacketHandler::Handle(
		*this,
		buffer,
		len);
}
