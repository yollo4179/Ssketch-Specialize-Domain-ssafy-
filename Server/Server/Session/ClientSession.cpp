#include "pch.h"

#include "Session/SessionManager.h"
#include "Session/ClientSession.h"


#include <cstring>
#include <iostream>

#include "Network/Packet/TCPPacketHeader.h"
#include "Network/Buffer/SendBuffer.h"

ClientSession::ClientSession(
	SessionManager& sessionManager)
	:_sessionManager(sessionManager)
{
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

	const TCPPacketHeader* header = reinterpret_cast<const TCPPacketHeader*>(buffer);


	std::cout
		<< "Packet Recv "
		<< "/ Id:"<<header->packetId
		<< " / Size: "<<header->size
		<< std::endl;

	auto sendBuffer =
		std::make_shared<SendBuffer>(len);

	std::memcpy(
		sendBuffer->Data(),
		buffer,
		len
	);
	Send(sendBuffer);
}