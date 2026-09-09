#pragma once

#include "CorePch.h"

#include "Model/Room/RoomTypes.h"
#include "Packets/PacketIdentifier.h"

#include <functional>
#include <string_view>
#include <vector>

struct RoomChatE2ETestContext
{
	std::function<SOCKET()> Connect;
	std::function<bool(SOCKET, std::string_view, PlayerId&)> Login;
	std::function<bool(SOCKET, RoomId&)> CreateRoom;
	std::function<bool(SOCKET, RoomId)> JoinRoom;
	std::function<bool(SOCKET, PacketIdentifier, std::vector<BYTE>&)> ReceiveExpected;
	std::function<bool(SOCKET, bool)> SetReady;
	std::function<bool(SOCKET, bool)> VerifyReadyResponse;
	std::function<bool(SOCKET, PlayerId, bool)> VerifyReadyNotification;
	std::function<bool(SOCKET, std::string_view)> SendChat;
	std::function<bool(SOCKET, PlayerId, std::string_view)> VerifyChat;
};

class RoomChatE2ETest final
{
public:
	static int Execute(const RoomChatE2ETestContext& context);

private:
	RoomChatE2ETest() = delete;
};
