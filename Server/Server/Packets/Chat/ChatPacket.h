#pragma once

#include "Model/Room/Types/ChatTypes.h"
#include "Network/Packet/TCPPacketHeader.h"
#include "Types.h"

class ChatPacket final
{
public:
	static constexpr uint16 MaximumMessageBytes = 512;
	static constexpr uint16 MaximumMessageCharacters = 160;

#pragma pack(push, 1)
	struct C2SChatReqPrefix
	{
		TCPPacketHeader Header;
		ChatChannel Channel = ChatChannel::Room;
		uint16 MessageLength = 0;
	};

	struct S2CChatNtfPrefix
	{
		TCPPacketHeader Header;
		PlayerId SenderPlayerId = InvalidPlayerId;
		ChatChannel Channel = ChatChannel::Room;
		uint16 MessageLength = 0;
	};
#pragma pack(pop)

private:
	ChatPacket() = delete;
};

static_assert(sizeof(ChatPacket::C2SChatReqPrefix) == 7);
static_assert(sizeof(ChatPacket::S2CChatNtfPrefix) == 15);
