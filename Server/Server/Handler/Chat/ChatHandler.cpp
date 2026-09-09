#include "pch.h"

#include "Handler/Chat/ChatHandler.h"

#include "Handler/Utils/PacketUtils.h"
#include "Handler/Utils/StringUtils.h"
#include "Utils/Logging/RoomChatLogger.h"
#include "Model/Player/Player.h"
#include "Model/Room/Room.h"
#include "Model/Room/Managers/RoomManager.h"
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
	//플레이어 (sender)를 가져온다.
	const auto player = session.GetPlayer();
	if (player == nullptr || player->IsInRoom() == false)
		return true;

	//플레이어가 .속한 룸을 찾고 룸이 존재하지 않거나 플레이어가 룸에 속해있지 않으면 true를 반환한다.
	const PlayerId senderPlayerId = player->GetPlayerId();
	const auto room = RoomManager::GetInstance()->FindRoom(player->GetNowRoomId());
	if (room == nullptr || room->Contains(senderPlayerId) == false)
		return true;
	//payload를 UTF-8로 디코딩하고 유효성을 검사한다.
	std::wstring content;
	if (StringUtils::DecodeUtf8(payload, content) == false ||
		IsValidContent(content) == false)
	{
		return true;
	}
	//content를 UTF-8로 인코딩하고 유효성을 검사한다.
	std::string encodedContent;
	if (StringUtils::EncodeUtf8(content, encodedContent) == false ||
		encodedContent.size() > ChatPacket::MaximumMessageBytes)
	{
		return true;
	}
	//룸에 채팅 로그를 추가하고 실패하면 true를 반환한다.
	if (room->AppendChatLog(senderPlayerId, content) == false)
		return true;
	//룸에 속한 모든 플레이어에게 채팅 메시지를 브로드캐스트한다.
	ChatPacket::S2CChatNtfPrefix notification{};
	notification.SenderPlayerId = senderPlayerId;
	notification.Channel = ChatChannel::Room;
	notification.MessageLength = static_cast<uint16>(encodedContent.size());
	//notification.Header.size = sizeof(notification) + encodedContent.size();
	std::vector<BYTE> bytes;
	bytes.reserve(sizeof(notification) + encodedContent.size());
	PacketUtils::Append(bytes, notification);
	PacketUtils::Append(bytes, encodedContent);
	// prefix 중 채팅 알림 패킷의 헤더를 설정한다.
	auto* prefix =
		reinterpret_cast<ChatPacket::S2CChatNtfPrefix*>(bytes.data());
	PacketUtils::SetHeader(
		prefix->Header,
		PacketIdentifier::S2CChatNotification,
		bytes.size());
	// 룸에 속한 모든 플레이어에게 채팅 메시지를 브로드캐스트한다.
	BroadcastToRoom(session, room, bytes);
	RoomChatLogger::LogMessage(
		room->GetRoomId(),
		senderPlayerId,
		encodedContent);
	return true;
}
