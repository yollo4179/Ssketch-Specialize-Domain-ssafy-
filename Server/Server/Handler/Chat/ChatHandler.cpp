#include "pch.h"

#include "Handler/Chat/ChatHandler.h"

#include "Handler/Utils/PacketUtils.h"
#include "Handler/Utils/StringUtils.h"
#include "Model/Player/Player.h"
#include "Model/Room/Room.h"
#include "Model/Room/RoomManager.h"
#include "Session/ClientSession.h"
#include "Session/SessionManager.h"

#include <algorithm>

namespace
{
	bool IsValidContent(const std::wstring& content)
	{
		if (content.empty() ||
			content.size() > ChatPacket::MaximumMessageCharacters)
		{
			return false;
		}

		const bool hasVisibleCharacter = std::any_of(
			content.begin(),
			content.end(),
			[](wchar_t character)
			{
				return character != L' ' && character != L'\t';
			});
		if (hasVisibleCharacter == false)
			return false;

		return std::none_of(
			content.begin(),
			content.end(),
			[](wchar_t character)
			{
				return character < L' ' && character != L'\t';
			});
	}

	void BroadcastToRoom(
		ClientSession& senderSession,
		const std::shared_ptr<Room>& room,
		const std::vector<BYTE>& bytes)
	{
		for (const PlayerId playerId : room->GetPlayerIds())
		{
			const auto targetSession =
				senderSession.GetSessionManager().FindByPlayerId(playerId);
			if (targetSession != nullptr)
				PacketUtils::SendBytes(*targetSession, bytes);
		}
	}
}

bool ChatHandler::HandleChatRequest(
	ClientSession& session,
	const ChatPacket::C2SChatReqPrefix& packet,
	PacketBytes payload)
{
	if (packet.MessageLength == 0 ||
		packet.MessageLength > ChatPacket::MaximumMessageBytes ||
		payload.size() != packet.MessageLength)
	{
		return false;
	}

	// 현재 서버 채팅은 Room 채널만 지원합니다.
	if (packet.Channel != ChatChannel::Room)
		return true;

	const auto player = session.GetPlayer();
	if (player == nullptr || player->IsInRoom() == false)
		return true;

	const PlayerId senderPlayerId = player->GetPlayerId();
	const auto room = RoomManager::GetInstance()->FindRoom(player->GetNowRoomId());
	if (room == nullptr || room->Contains(senderPlayerId) == false)
		return true;

	std::wstring content;
	if (StringUtils::DecodeUtf8(payload, content) == false ||
		IsValidContent(content) == false)
	{
		return true;
	}

	std::string encodedContent;
	if (StringUtils::EncodeUtf8(content, encodedContent) == false ||
		encodedContent.size() > ChatPacket::MaximumMessageBytes)
	{
		return true;
	}

	if (room->AppendChatLog(senderPlayerId, content) == false)
		return true;

	ChatPacket::S2CChatNtfPrefix notification{};
	notification.SenderPlayerId = senderPlayerId;
	notification.Channel = ChatChannel::Room;
	notification.MessageLength = static_cast<uint16>(encodedContent.size());

	std::vector<BYTE> bytes;
	bytes.reserve(sizeof(notification) + encodedContent.size());
	PacketUtils::Append(bytes, notification);
	PacketUtils::Append(bytes, encodedContent);

	auto* prefix =
		reinterpret_cast<ChatPacket::S2CChatNtfPrefix*>(bytes.data());
	PacketUtils::SetHeader(
		prefix->Header,
		PacketIdentifier::S2CChatNotification,
		bytes.size());

	BroadcastToRoom(session, room, bytes);
	LogManager::ChannelInfo(
		"chat",
		"room_chat_sent",
		"player_id=" + std::to_string(senderPlayerId) +
		" room_id=" + std::to_string(room->GetRoomId()) +
		" message_bytes=" + std::to_string(encodedContent.size()));
	return true;
}
