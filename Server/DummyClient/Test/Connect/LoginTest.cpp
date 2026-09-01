#include "pch.h"

#include "NetworkTest.h"
#include "NetworkTestUtils.h"

#include "Packets/Connect/ConnectPacket.h"
#include "Packets/PacketIdentifier.h"
#include "Packets/PacketResultCode.h"
#include "Model/Room/RoomTypes.h"

#include <cstring>
#include <iostream>
#include <string>
#include <vector>


bool LoginTest(SOCKET socket)
{
	if (socket == INVALID_SOCKET)
		return false;

	const std::string nickname =
		"아아아";

	const uint32 packetSize =
		static_cast<uint32>(
			sizeof(
				ConnectPacket::C2SConnectRequestPrefix
				)
			+ nickname.size()
			);

	std::vector<char> packet(packetSize);

	auto* request =
		reinterpret_cast<
		ConnectPacket::C2SConnectRequestPrefix*
		>(packet.data());

	request->Header.size =
		static_cast<uint16>(
			packetSize
			);

	request->Header.packetId =
		static_cast<uint16>(
			PacketIdentifier::C2SConnectRequestPacket
			);

	request->NicknameByteLength =
		static_cast<uint8>(
			nickname.size()
			);

	std::memcpy(
		packet.data()
		+ sizeof(
			ConnectPacket::C2SConnectRequestPrefix
			),
		nickname.data(),
		nickname.size()
	);

	std::cout
		<< "[Login Request]"
		<< " Nickname : "
		<< nickname
		<< " / PacketSize : "
		<< packetSize
		<< std::endl;

	if (SendAll(
		socket,
		packet.data(),
		static_cast<int32>(
			packet.size()
			)
	) == false)
	{
		std::cout
			<< "Login Request Send Failed"
			<< std::endl;

		return false;
	}

	// 다음 단계에서 Response 수신
	ConnectPacket::S2CConnectResponsePacket response{};

	char* responseBuffer =
		reinterpret_cast<char*>(
			&response
			);

	int32 receivedBytes = 0;

	while (receivedBytes <
		static_cast<int32>(sizeof(response)))
	{
		const int32 recvResult =
			::recv(
				socket,
				responseBuffer
				+ receivedBytes,
				static_cast<int32>(
					sizeof(response)
					) - receivedBytes,
				0
			);

		if (recvResult == SOCKET_ERROR)
		{
			std::cout
				<< "Login Response Recv Failed : "
				<< ::WSAGetLastError()
				<< std::endl;

			return false;
		}

		if (recvResult == 0)
		{
			std::cout
				<< "Server Disconnected"
				<< std::endl;

			return false;
		}

		receivedBytes += recvResult;
	}
	if (response.Header.size !=
		sizeof(
			ConnectPacket::
			S2CConnectResponsePacket
			))
	{
		std::cout
			<< "Invalid Response Size"
			<< std::endl;

		return false;
	}

	if (response.Header.packetId !=
		static_cast<uint16>(
			PacketIdentifier::S2CConnectResponsePacket
			))
	{
		std::cout
			<< "Invalid Response PacketId : "
			<< response.Header.packetId
			<< std::endl;

		return false;
	}
	std::cout
		<< "[Login Response]"
		<< " Result : "
		<< static_cast<uint16>(
			response.Result
			)
		<< " / PlayerId : "
		<< response.PlayerIdentifier
		<< std::endl;

	if (response.Result !=
		PacketResultCode::Success)
	{
		std::cout
			<< "Login Failed"
			<< std::endl;

		return false;
	}

	if (response.PlayerIdentifier ==
		InvalidPlayerId)
	{
		std::cout
			<< "Invalid PlayerId"
			<< std::endl;

		return false;
	}

	std::cout
		<< "Login Test Success"
		<< std::endl;

	return true;
}
