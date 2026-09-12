#include "pch.h"

#include "NetworkTest.h"
#include "Test/Connect/NetworkTestUtils.h"

#include "Packets/Room/RoomPacket.h"
#include "Packets/PacketIdentifier.h"

#include <cstring>
#include <iostream>
#include <string>
#include <vector>


bool SendRoomCreateRequest(SOCKET socket)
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
	// request.GameModeIdentifier = 0; // 현재 방 생성 패킷에는 GameModeIdentifier가 없음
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
		// << " / GameMode: "
		// << static_cast<uint32>(
		// 	request.GameModeIdentifier
		// 	)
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
			<< "Room Create Request Send Failed"
			<< std::endl;

		return false;
	}

	return true;
}
