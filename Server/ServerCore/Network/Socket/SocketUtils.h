#pragma once

#include <winSock2.h>
#include<MSWSock.h>

#include "Types.h"

class SocketUtils
{
public:
	static bool Init();
	static void Clear();

	static SOCKET CreateSocket();
	static void Close(SOCKET& socket);

	static bool BindAnyAddress(
		SOCKET socket,
		uint16 port);

	static bool Listen(
		SOCKET socket,
		int32 backlog = SOMAXCONN);

	static LPFN_ACCEPTEX GetAcceptEx(SOCKET socket);


};

