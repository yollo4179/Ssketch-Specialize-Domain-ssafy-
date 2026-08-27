#include "pch.h"


#include "ClientSession.h"


void ClientSession::OnConnected()
{
	std::cout
		<< "ClientSession Connected"
		<< std::endl;
}

void ClientSession::OnDisconnected()
{
	std::cout
		<< "ClientSession Disconnected"
		<< std::endl;
}

void ClientSession::OnRecv(
	const char* buffer,
	uint32 len)
{
	
	std::cout
		<< "Recv :"
		<< len
		<< " bytes"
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