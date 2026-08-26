#include "pch.h"


#include "GameSession.h"


void GameSession::OnConnected()
{
	std::cout
		<< "GameSession Connected"
		<< std::endl;
}

void GameSession::OnDisconnected()
{
	std::cout
		<< "GameSession Disconnected"
		<< std::endl;
}

void GameSession::OnRecv(
	const char* buffer,
	uint32 len)
{
	std::cout
		<< "Recv :"
		<< len
		<< " bytes"
		<< std::endl;
}