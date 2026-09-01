#include "pch.h"

#include "NetworkTest.h"
#include "Test/Connect/NetworkTestUtils.h"

#include "Packets/Room/RoomPacket.h"
#include "Packets/PacketIdentifier.h"
#include "Packets/PacketResultCode.h"
#include "Model/Room/RoomTypes.h"

#include <cstring>
#include <iostream>
#include <string>
#include <vector>


bool RoomCreateTest(SOCKET socket)
{
	if (socket == INVALID_SOCKET)
		return false;

	/*--------------------------------
			Test Data
	--------------------------------*/

	const std::u8string roomTitleUtf8 =
		u8"테스트방";

	const std::u8string passwordUtf8 =
		u8"1234";

	const std::string roomTitle(
		reinterpret_cast<const char*>(
			roomTitleUtf8.data()
			),
		roomTitleUtf8.size()
	);

	const std::string password(
		reinterpret_cast<const char*>(
			passwordUtf8.data()
			),
		passwordUtf8.size()
	);

	/*--------------------------------
			Packet Size
	--------------------------------*/

	const uint32 packetSize =
		static_cast<uint32>(
			sizeof(
				RoomPacket::C2SRoomCreateRequestPrefix
				)
			+ roomTitle.size()
			+ password.size()
			);

	std::vector<char> packet(packetSize);

	/*--------------------------------
			Prefix
	--------------------------------*/

	RoomPacket::C2SRoomCreateRequestPrefix request{};

	request.Header.size =
		static_cast<uint16>(
			packetSize
			);

	request.Header.packetId =
		static_cast<uint16>(
			PacketIdentifier::C2SRoomCreateRequest
			);

	request.MaximumPlayers = 4;

	request.GameModeIdentifier = 0;

	request.IsPrivateRoom = 1;

	request.RoomTitleByteLength =
		static_cast<uint8>(
			roomTitle.size()
			);

	request.PasswordByteLength =
		static_cast<uint8>(
			password.size()
			);

	/*--------------------------------
			Serialize
	--------------------------------*/

	uint32 offset = 0;

	std::memcpy(
		packet.data() + offset,
		&request,
		sizeof(request)
	);

	offset +=
		static_cast<uint32>(
			sizeof(request)
			);

	std::memcpy(
		packet.data() + offset,
		roomTitle.data(),
		roomTitle.size()
	);

	offset +=
		static_cast<uint32>(
			roomTitle.size()
			);

	std::memcpy(
		packet.data() + offset,
		password.data(),
		password.size()
	);

	/*--------------------------------
			Send
	--------------------------------*/

	std::cout
		<< "[Room Create Request]"
		<< " Title: "
		<< roomTitle
		<< " / MaxPlayers: "
		<< static_cast<uint32>(
			request.MaximumPlayers
			)
		<< " / GameMode: "
		<< static_cast<uint32>(
			request.GameModeIdentifier
			)
		<< " / Private: "
		<< static_cast<uint32>(
			request.IsPrivateRoom
			)
		<< " / PacketSize: "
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
			<< "Room Create Send Failed"
			<< std::endl;

		return false;
	}

	/*--------------------------------
			Response
	--------------------------------*/

	RoomPacket::S2CRoomCreateResponsePacket response{};

	char* responseBuffer =
		reinterpret_cast<char*>(
			&response
			);

	int32 receivedBytes = 0;

	while (receivedBytes <
		static_cast<int32>(
			sizeof(response)
			))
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
				<< "Room Create Response Recv Failed: "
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

	/*--------------------------------
			Response Validation
	--------------------------------*/

	if (response.Header.size !=
		static_cast<uint16>(
			sizeof(response)
			))
	{
		std::cout
			<< "Invalid Room Create Response Size: "
			<< response.Header.size
			<< std::endl;

		return false;
	}

	if (response.Header.packetId !=
		static_cast<uint16>(
			PacketIdentifier::S2CRoomCreateResponse
			))
	{
		std::cout
			<< "Invalid Room Create Response PacketId: "
			<< response.Header.packetId
			<< std::endl;

		return false;
	}

	/*--------------------------------
			Result
	--------------------------------*/

	std::cout
		<< "[Room Create Response]"
		<< " Result: "
		<< static_cast<uint16>(
			response.Result
			)
		<< " / RoomId: "
		<< response.RoomIdentifier
		<< std::endl;

	if (response.Result !=
		PacketResultCode::Success)
	{
		std::cout
			<< "Room Create Failed"
			<< std::endl;

		return false;
	}

	if (response.RoomIdentifier ==
		InvalidRoomId)
	{
		std::cout
			<< "Invalid RoomId"
			<< std::endl;

		return false;
	}

	std::cout
		<< "Room Create Test Success"
		<< std::endl;

	return true;
}