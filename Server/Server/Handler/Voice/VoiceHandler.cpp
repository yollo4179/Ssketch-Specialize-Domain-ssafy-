#include "pch.h"

#include "Handler/Voice/VoiceHandler.h"

#include "Handler/Utils/PacketUtils.h"
#include "Handler/Utils/StringUtils.h"
#include "Model/Player/Player.h"
#include "Model/Room/Room.h"
#include "Model/Room/Managers/RoomManager.h"
#include "Model/Voice/VivoxTokenManager.h"
#include "Session/ClientSession.h"
#include "Session/SessionManager.h"

#include <chrono>
#include <limits>

namespace
{
	struct VoiceTokenRequest
	{
		std::string Issuer;
		std::string TargetUserUri;
		std::string ChannelUri;
		std::string FromUserUri;
		std::string Realm;
	};

	uint64 GetUnixTimeSeconds()
	{
		return static_cast<uint64>(std::chrono::duration_cast<std::chrono::seconds>(
			std::chrono::system_clock::now().time_since_epoch()).count());
	}

	bool IsValidUtf8Text(const std::string& value)
	{
		if (value.find('\0') != std::string::npos)
			return false;
		std::wstring decoded;
		return StringUtils::DecodeUtf8(
			PacketBytes{ reinterpret_cast<const BYTE*>(value.data()), value.size() },
			decoded);
	}

	bool ParseRequest(
		const VoicePacket::C2SVoiceTokenReqPrefix& packet,
		PacketBytes payload,
		VoiceTokenRequest& request)
	{
		if (packet.IssuerLength > VoicePacket::MaximumIssuerBytes ||
			packet.TargetUserUriLength > VoicePacket::MaximumUriBytes ||
			packet.ChannelUriLength > VoicePacket::MaximumUriBytes ||
			packet.FromUserUriLength > VoicePacket::MaximumUriBytes ||
			packet.RealmLength > VoicePacket::MaximumRealmBytes)
		{
			return false;
		}

		const std::size_t totalLength =
			static_cast<std::size_t>(packet.IssuerLength) +
			packet.TargetUserUriLength + packet.ChannelUriLength +
			packet.FromUserUriLength + packet.RealmLength;
		if (payload.size() != totalLength)
			return false;

		std::size_t offset = 0;
		auto read = [&](uint16 length, std::string& value)
		{
			value.assign(
				reinterpret_cast<const char*>(payload.data() + offset),
				length);
			offset += length;
			return IsValidUtf8Text(value);
		};

		return read(packet.IssuerLength, request.Issuer) &&
			read(packet.TargetUserUriLength, request.TargetUserUri) &&
			read(packet.ChannelUriLength, request.ChannelUri) &&
			read(packet.FromUserUriLength, request.FromUserUri) &&
			read(packet.RealmLength, request.Realm);
	}

	void SendTokenResponse(
		ClientSession& session,
		const VoicePacket::C2SVoiceTokenReqPrefix& request,
		PacketResultCode result,
		uint64 expiresAt,
		const std::string& token = {})
	{
		VoicePacket::S2CVoiceTokenResPrefix response{};
		response.Result = result;
		response.RequestId = request.RequestId;
		response.Action = request.Action;
		response.ExpiresAtUnixSec = expiresAt;
		response.TokenLength = static_cast<uint16>(token.size());

		std::vector<BYTE> bytes;
		bytes.reserve(sizeof(response) + token.size());
		PacketUtils::Append(bytes, response);
		PacketUtils::Append(bytes, token);
		auto* prefix = reinterpret_cast<VoicePacket::S2CVoiceTokenResPrefix*>(
			bytes.data());
		PacketUtils::SetHeader(
			prefix->Header,
			PacketIdentifier::S2CVoiceTokenResponse,
			bytes.size());
		PacketUtils::SendBytes(session, bytes);
	}

	void BroadcastIdentity(
		ClientSession& source,
		const std::shared_ptr<Room>& room,
		PlayerId playerId,
		const std::string& userUri)
	{
		VoicePacket::S2CVoiceIdentityNtfPrefix notification{};
		notification.PlayerIdentifier = playerId;
		notification.VivoxUserUriLength = static_cast<uint16>(userUri.size());
		std::vector<BYTE> bytes;
		bytes.reserve(sizeof(notification) + userUri.size());
		PacketUtils::Append(bytes, notification);
		PacketUtils::Append(bytes, userUri);
		auto* prefix = reinterpret_cast<VoicePacket::S2CVoiceIdentityNtfPrefix*>(
			bytes.data());
		PacketUtils::SetHeader(
			prefix->Header,
			PacketIdentifier::S2CVoiceIdentityNotification,
			bytes.size());

		for (const PlayerId targetId : room->GetPlayerIds())
		{
			const auto target = source.GetSessionManager().FindByPlayerId(targetId);
			if (target != nullptr)
				PacketUtils::SendBytes(*target, bytes);
		}
	}
}

bool VoiceHandler::HandleTokenRequest(
	ClientSession& session,
	const VoicePacket::C2SVoiceTokenReqPrefix& packet,
	PacketBytes payload)
{
	VoiceTokenRequest request;
	if (!ParseRequest(packet, payload, request))
	{
		SendTokenResponse(session, packet, PacketResultCode::InvalidPacket, 0);
		return true;
	}

	if (packet.Action != VoiceTokenAction::Login &&
		packet.Action != VoiceTokenAction::Join)
	{
		SendTokenResponse(session, packet, PacketResultCode::VoiceInvalidAction, 0);
		return true;
	}

	auto& tokenManager = VivoxTokenManager::GetInstance();
	if (!tokenManager.IsAvailable())
	{
		SendTokenResponse(session, packet, PacketResultCode::VoiceNotAvailable, 0);
		return true;
	}

	const auto player = session.GetPlayer();
	if (player == nullptr || session.IsLoggedIn() == false)
	{
		SendTokenResponse(session, packet, PacketResultCode::InvalidState, 0);
		return true;
	}

	if (!tokenManager.MatchesEnvironment(request.Issuer, request.Realm))
	{
		SendTokenResponse(session, packet, PacketResultCode::VoiceIdentityMismatch, 0);
		return true;
	}

	const PlayerId playerId = player->GetPlayerId();
	const std::string expectedUserUri = tokenManager.BuildUserUri(playerId);
	if (request.FromUserUri != expectedUserUri || !request.TargetUserUri.empty())
	{
		SendTokenResponse(session, packet, PacketResultCode::VoiceIdentityMismatch, 0);
		return true;
	}

	std::shared_ptr<Room> room;
	if (packet.Action == VoiceTokenAction::Login)
	{
		if (!request.ChannelUri.empty())
		{
			SendTokenResponse(session, packet, PacketResultCode::VoiceChannelDenied, 0);
			return true;
		}
	}
	else
	{
		const VoiceSessionState voice = session.GetVoiceState();
		if (!voice.IdentityBound || voice.VivoxUserUri != expectedUserUri)
		{
			SendTokenResponse(session, packet, PacketResultCode::VoiceNotAvailable, 0);
			return true;
		}
		if (!player->IsInRoom())
		{
			SendTokenResponse(session, packet, PacketResultCode::InvalidState, 0);
			return true;
		}
		room = RoomManager::GetInstance()->FindRoom(player->GetNowRoomId());
		if (room == nullptr || !room->Contains(playerId))
		{
			SendTokenResponse(session, packet, PacketResultCode::InvalidState, 0);
			return true;
		}
		if (request.ChannelUri != tokenManager.BuildChannelUri(room->GetRoomId()))
		{
			SendTokenResponse(session, packet, PacketResultCode::VoiceChannelDenied, 0);
			return true;
		}
	}

	const uint64 issuedAt = GetUnixTimeSeconds();
	const uint32 ttl = tokenManager.ResolveExpiration(packet.RequestedExpirationSec);
	if (ttl == 0 || issuedAt > std::numeric_limits<uint64>::max() - ttl)
	{
		SendTokenResponse(session, packet, PacketResultCode::VoiceTokenExpired, 0);
		return true;
	}
	const uint64 expiresAt = issuedAt + ttl;

	std::string token;
	if (!tokenManager.GenerateToken(
		packet.Action, expectedUserUri, request.ChannelUri, expiresAt, token) ||
		token.size() > VoicePacket::MaximumTokenBytes)
	{
		SendTokenResponse(
			session, packet, PacketResultCode::VoiceTokenGenerationFailed, 0);
		return true;
	}

	if (packet.Action == VoiceTokenAction::Login)
	{
		session.BindVoiceIdentity(expectedUserUri, issuedAt);
		if (player->IsInRoom())
			room = RoomManager::GetInstance()->FindRoom(player->GetNowRoomId());
	}
	else
	{
		session.MarkVoiceTokenIssued(issuedAt);
	}

	SendTokenResponse(session, packet, PacketResultCode::Success, expiresAt, token);
	if (packet.Action == VoiceTokenAction::Login && room != nullptr &&
		room->Contains(playerId))
	{
		BroadcastIdentity(session, room, playerId, expectedUserUri);
	}
	return true;
}

bool VoiceHandler::HandleMemberListRequest(
	ClientSession& session,
	const VoicePacket::C2SVoiceMemberListReqPacket&)
{
	VoicePacket::S2CVoiceMemberListResPrefix response{};
	std::vector<std::pair<PlayerId, std::string>> members;
	const auto player = session.GetPlayer();
	if (player == nullptr || !player->IsInRoom())
	{
		response.Result = PacketResultCode::NotInRoom;
	}
	else
	{
		const auto room = RoomManager::GetInstance()->FindRoom(player->GetNowRoomId());
		if (room == nullptr || !room->Contains(player->GetPlayerId()))
		{
			response.Result = PacketResultCode::NotInRoom;
		}
		else
		{
			response.Result = PacketResultCode::Success;
			for (const PlayerId playerId : room->GetPlayerIds())
			{
				const auto memberSession =
					session.GetSessionManager().FindByPlayerId(playerId);
				if (memberSession == nullptr)
					continue;
				const VoiceSessionState voice = memberSession->GetVoiceState();
				if (voice.IdentityBound && !voice.VivoxUserUri.empty() &&
					voice.VivoxUserUri.size() <= VoicePacket::MaximumUriBytes)
				{
					members.emplace_back(playerId, voice.VivoxUserUri);
				}
			}
		}
	}

	response.MemberCount = static_cast<uint8>(std::min<std::size_t>(
		members.size(), std::numeric_limits<uint8>::max()));
	std::vector<BYTE> bytes;
	PacketUtils::Append(bytes, response);
	for (std::size_t index = 0; index < response.MemberCount; ++index)
	{
		VoicePacket::VoiceMemberSummaryPrefix summary{};
		summary.PlayerIdentifier = members[index].first;
		summary.VivoxUserUriLength =
			static_cast<uint16>(members[index].second.size());
		PacketUtils::Append(bytes, summary);
		PacketUtils::Append(bytes, members[index].second);
	}
	PacketUtils::SetHeader(
		reinterpret_cast<VoicePacket::S2CVoiceMemberListResPrefix*>(bytes.data())->Header,
		PacketIdentifier::S2CVoiceMemberListResponse,
		bytes.size());
	PacketUtils::SendBytes(session, bytes);
	return true;
}
