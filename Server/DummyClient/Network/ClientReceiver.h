#pragma once

#include <WinSock2.h>

class ClientTestContext;

class ClientReceiver final
{
public:
	static void Run(
		SOCKET socket,
		ClientTestContext& context);

private:
	ClientReceiver() = delete;
};