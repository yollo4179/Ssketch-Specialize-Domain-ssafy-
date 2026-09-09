#pragma once

#include "Model/Room/Types/RoomTypes.h"

#include <cstddef>
#include <string_view>

class RoomChatLogger final
{
public:
	static bool RegisterRoom(RoomId roomId);
	static void UnregisterRoom(RoomId roomId);
	static void LogMessage(
		RoomId roomId,
		PlayerId senderPlayerId,
		std::string_view content);

private:
	RoomChatLogger() = delete;
};
