#pragma once

#include<WinSock2.h>
#include <array>

#include "Network/Iocp/IocpEvent.h"

class AcceptEvent :public IocpEvent
{
public:
	AcceptEvent() :IocpEvent(EventType::Accept)
	{

	}

public:
	SOCKET acceptSocket = INVALID_SOCKET;

	static constexpr int32 ADDRESS_SIZE = sizeof(SOCKADDR_IN) + 16;

	//여러개를 걸어놓는 방식도있따.
	std::array<char, ADDRESS_SIZE * 2>addressBuffer{};
};