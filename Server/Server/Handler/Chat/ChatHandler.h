#pragma once

#include "Packets/Chat/ChatPacket.h"
#include "Packets/PacketTypes.h"

class ClientSession;

class ChatHandler final
{
public:
	static bool HandleChatRequest(
		ClientSession& session,
		const ChatPacket::C2SChatReqPrefix& packet,
		PacketBytes payload);

private:
	ChatHandler() = delete;
};
