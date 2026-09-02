#pragma once

#include "Model/Room/RoomTypes.h"
#include "Types.h"

#include <string>

enum class ChatChannel : uint8
{
	Room = 0,
	Team = 1,
	System = 2
};

struct RoomChatLog
{
	PlayerId SenderPlayerId = InvalidPlayerId;
	std::wstring Content;
};
