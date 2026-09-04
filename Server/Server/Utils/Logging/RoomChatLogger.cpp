#include "pch.h"

#include "Utils/Logging/RoomChatLogger.h"

namespace
{
	std::string MakeChannelName(RoomId roomId)
	{
		return "room_chat_" + std::to_string(roomId);
	}

	std::string EscapeContent(std::string_view content)
	{
		std::string escaped;
		escaped.reserve(content.size());
		for (const char character : content)
		{
			if (character == '\\' || character == '"')
				escaped.push_back('\\');
			escaped.push_back(character);
		}
		return escaped;
	}
}

bool RoomChatLogger::RegisterRoom(RoomId roomId)
{
	if (roomId == InvalidRoomId)
		return false;

	return LogManager::RegisterChannel({
		.name = MakeChannelName(roomId),
		.fileName =
			std::filesystem::path("Chat") /
			("room_chat_" + std::to_string(roomId) + ".log"),
		.mirrorToSystem = false,
		.consoleEnabled = false });
}

void RoomChatLogger::UnregisterRoom(RoomId roomId)
{
	if (roomId == InvalidRoomId)
		return;

	LogManager::UnregisterChannel(MakeChannelName(roomId));
}

void RoomChatLogger::LogMessage(
	RoomId roomId,
	PlayerId senderPlayerId,
	std::string_view content)
{
	if (roomId == InvalidRoomId || senderPlayerId == InvalidPlayerId)
		return;

	LogManager::ChannelInfo(
		MakeChannelName(roomId),
		"room_chat_sent",
		"sender_player_id=" + std::to_string(senderPlayerId) +
		" content=\"" + EscapeContent(content) + "\"");
}
