#include "pch.h"

#include "Handler/Connect/ConnectHandler.h"

#include "Model/Player/PlayerManager.h"
#include "Packets/PacketIdentifier.h"
#include "Session/ClientSession.h"
#include "Handler/Utils/PacketUtils.h"
#include "Handler/Utils/StringUtils.h"

bool ConnectHandler::HandleConnect(
	ClientSession& session,
	const ConnectPacket::C2SConnectRequestPrefix& prefix,
	PacketBytes payload)
{
	if (session.IsLoggedIn())
	{
		SendConnectResponse(
			session,
			PacketResultCode::InvalidState,
			InvalidPlayerId);
		return true;
	}

	const uint32 nicknameByteLength = prefix.NicknameByteLength;
	if (nicknameByteLength == 0 ||
		nicknameByteLength > ConnectPacket::MaximumNicknameBytes ||
		payload.size() != nicknameByteLength)
	{
		SendConnectResponse(
			session,
			PacketResultCode::InvalidPacket,
			InvalidPlayerId);
		return true;
	}

	std::wstring nickname;
	if (StringUtils::DecodeUtf8(payload, nickname) == false)
	{
		SendConnectResponse(
			session,
			PacketResultCode::InvalidPacket,
			InvalidPlayerId);
		return true;
	}

	PlayerManager& playerManager = session.GetPlayerManager();
	const PlayerId playerId = playerManager.CreatePlayer(nickname);
	if (playerId == InvalidPlayerId)
	{
		SendConnectResponse(
			session,
			PacketResultCode::InvalidPacket,
			InvalidPlayerId);
		return true;
	}

	if (session.BindPlayer(playerId) == false)
	{
		playerManager.RemovePlayer(playerId);
		SendConnectResponse(
			session,
			PacketResultCode::InternalError,
			InvalidPlayerId);
		return true;
	}

	std::wcout
		<< L"Login Success"
		<< L" / PlayerId: "
		<< playerId
		<< L" / Nickname: "
		<< nickname
		<< std::endl;

	SendConnectResponse(
		session,
		PacketResultCode::Success,
		playerId);
	return true;
}

void ConnectHandler::SendConnectResponse(
	ClientSession& session,
	PacketResultCode result,
	PlayerId playerId)
{
	ConnectPacket::S2CConnectResponsePacket response{};
	response.Result = result;
	response.PlayerIdentifier = playerId;
	PacketUtils::SendFixed(
		session,
		PacketIdentifier::S2CConnectResponsePacket,
		response);
}
