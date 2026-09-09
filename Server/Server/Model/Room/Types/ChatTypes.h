#pragma once

#include "Model/Room/Types/RoomTypes.h"
#include "Types.h"

#include <string>

/*---------- 룸 채팅 타입 ----------*/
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

