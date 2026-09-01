#include "pch.h"

#include "Handler/Connect/ConnectHandler.h"

#include "Session/ClientSession.h"
#include "Model/Player/PlayerManager.h"

#include "Packets/Connect/ConnectPacket.h"
#include "Packets/PacketIdentifier.h"

#include "Network/Buffer/SendBuffer.h"

#include <cstring>
#include <string>


namespace
{
	bool ConvertUtf8ToWide(
		const char* buffer,
		uint32 byteLength,
		std::wstring& result)
	{
		result.clear();

		if (buffer == nullptr)
			return false;

		if (byteLength == 0)
			return false;

		const int32 wideLength =
			::MultiByteToWideChar(
				CP_UTF8,
				MB_ERR_INVALID_CHARS,
				buffer,
				static_cast<int32>(byteLength),
				nullptr,
				0
			);

		if (wideLength <= 0)
			return false;

		result.resize(wideLength);

		const int32 convertedLength =
			::MultiByteToWideChar(
				CP_UTF8,
				MB_ERR_INVALID_CHARS,
				buffer,
				static_cast<int32>(byteLength),
				result.data(),
				wideLength
			);

		return convertedLength == wideLength;
	}

}

void ConnectHandler::HandleConnect(
	ClientSession& session,
	PacketBytes packet
)
{

	const char* buffet = reinterpret_cast<const char*>(packet.data);

	const uint32 len = packet.size;
	using ConnectRequest = ConnectPacket::C2SConnectRequestPrefix;


	/*---------------------------------
				Login State
	---------------------------------*/

	if (session.IsLoggedIn())
	{
		SendConnectResponse(
			session,
			PacketResultCode::InvalidState,
			InvalidPlayerId
		);
		return;
	}

	/*--------------------------------
			Pakcet Validation
	--------------------------------*/
	
	if (buffer == nullptr)
		return;

	if (len < sizeof(ConnectRequest))
	{
		SendConnectResponse(
			session,
			PacketResultCode::InvalidPacket,
			InvalidPlayerId
		);
		return;
	}

	const ConnectRequest* request = reinterpret_cast<const ConnectRequest*>(buffer);

	if (request->Header.size != len)
	{
		SendConnectResponse(
			session,
			PacketResultCode::InvalidPacket,
			InvalidPlayerId
		);
		return;
	}

	const uint32 nicknameByteLength = request->NicknameByteLength;

	if (nicknameByteLength == 0 || nicknameByteLength > ConnectPacket::MaximumNicknameBytes)
	{
		SendConnectResponse(
			session,
			PacketResultCode::InvalidPacket,
			InvalidPlayerId
		);
		return;
	}

	const uint32 expectedPacketSize = static_cast<uint32>(sizeof(ConnectRequest)) + nicknameByteLength;

	if (len != expectedPacketSize)
	{
		SendConnectResponse(
			session,
			PacketResultCode::InvalidPacket,
			InvalidPlayerId
		);
		return;
	}

	/*--------------------------------
				Nick name
	---------------------------------*/
	
	const char* nicknameUtf8 = buffer + sizeof(ConnectRequest);

	std::wstring nickname;

	if (ConvertUtf8ToWide(nicknameUtf8, nicknameByteLength, nickname) == false)
	{
		SendConnectResponse(
			session,
			PacketResultCode::InvalidPacket,
			InvalidPlayerId
		);
		return;
	}

	/*-------------------------------
			Create Player
	-------------------------------*/
	
	PlayerManager& playerManager = session.GetPlayerManager();

	const PlayerId playerId = playerManager.CreatePlayer(nickname);

	if (playerId == InvalidPlayerId)
	{
		SendConnectResponse(
			session,
			PacketResultCode::InvalidPacket,
			InvalidPlayerId
		);
		return;
	}

	/*-------------------------------
				Bind Player
	-------------------------------*/
	
	if (session.BindPlayer(playerId) == false)
	{
		playerManager.RemovePlayer(playerId);

		SendConnectResponse(
			session,
			PacketResultCode::InternalError,
			InvalidPlayerId
		);
		return;
	}

	/*------------------------------------
					Success
	------------------------------------*/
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
		playerId
	);
}

void ConnectHandler::SendConnectResponse(
	ClientSession& session,
	PacketResultCode result,
	PlayerId playerId
)
{
	ConnectPacket::S2CConnectResponsePacket response{};

	response.Header.size = static_cast<uint16>(sizeof(response));

	response.Header.packetId = static_cast<uint16>(PacketIdentifier::S2CConnectResponsePacket);

	response.Result = result;

	response.PlayerIdentifier = playerId;

	auto sendBuffer = std::make_shared<SendBuffer>(sizeof(response));

	std::memcpy(sendBuffer->Data(), &response, sizeof(response));

	session.Send(sendBuffer);
}
