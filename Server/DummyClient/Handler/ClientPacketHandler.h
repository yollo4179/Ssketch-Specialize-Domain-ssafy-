#pragma once

#include <WinSock2.h>
#include "Test/ClientTestContext.h"
#include "Types.h"

class ClientTestContext;

class ClientPacketHandler final
{
public:
	static bool Dispatch(
		SOCKET socket,
		ClientTestContext& context,
		const char* buffer,
		uint32 size);

private:
	ClientPacketHandler() = delete;
};

