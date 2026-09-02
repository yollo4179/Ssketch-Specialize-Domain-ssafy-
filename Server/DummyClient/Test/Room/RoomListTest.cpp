#include "pch.h"

#include "NetworkTest.h"
#include "Test/Connect/NetworkTestUtils.h"

#include "Packets/Room/RoomPacket.h"
#include "Packets/PacketIdentifier.h"
#include "Packets/PacketResultCode.h"

#include <cstring>
#include <iostream>
#include <vector>
#include <string>


namespace
{
	bool RecvExact(
		SOCKET socket,
		char* buffer,
		int32 size)
	{
		int32 receivedBytes = 0;

		while (receivedBytes < size)
		{
			const int32 result =
				::recv(
					socket,
					buffer + receivedBytes,
					size - receivedBytes,
					0
				);

			if (result == SOCKET_ERROR)
			{
				std::cout
					<< "Recv Failed : "
					<< ::WSAGetLastError()
					<< std::endl;

				return false;
			}

			if (result == 0)
			{
				std::cout
					<< "Server Disconnected"
					<< std::endl;

				return false;
			}

			receivedBytes += result;
		}

		return true;
	}
}


bool RoomListTest(SOCKET socket)
{
	if (socket == INVALID_SOCKET)
		return false;

	/*--------------------------------
			Request
	--------------------------------*/

	RoomPacket::C2SRoomListRequestPacket request{};

	request.Header.size =
		static_cast<uint16>(
			sizeof(request)
			);

	request.Header.packetId =
		static_cast<uint16>(
			PacketIdentifier::C2SRoomListRequest
			);

	std::cout
		<< "[Room List Request]"
		<< std::endl;

	if (SendAll(
		socket,
		reinterpret_cast<const char*>(
			&request
			),
		static_cast<int32>(
			sizeof(request)
			)
	) == false)
	{
		std::cout
			<< "Room List Request Send Failed"
			<< std::endl;

		return false;
	}

	/*--------------------------------
			Header Receive
	--------------------------------*/

	TCPPacketHeader header{};

	if (RecvExact(
		socket,
		reinterpret_cast<char*>(
			&header
			),
		sizeof(header)
	) == false)
	{
		return false;
	}

	if (header.packetId !=
		static_cast<uint16>(
			PacketIdentifier::S2CRoomListResponse
			))
	{
		std::cout
			<< "Invalid Room List PacketId : "
			<< header.packetId
			<< std::endl;

		return false;
	}

	if (header.size <
		sizeof(
			RoomPacket::S2CRoomListResponsePrefix
			))
	{
		std::cout
			<< "Invalid Room List Packet Size"
			<< std::endl;

		return false;
	}

	/*--------------------------------
			Entire Packet Receive
	--------------------------------*/

	std::vector<BYTE> packet(
		header.size
	);

	std::memcpy(
		packet.data(),
		&header,
		sizeof(header)
	);

	const uint32 remainSize =
		header.size
		- static_cast<uint32>(
			sizeof(header)
			);

	if (remainSize > 0)
	{
		if (RecvExact(
			socket,
			reinterpret_cast<char*>(
				packet.data()
				+ sizeof(header)
				),
			static_cast<int32>(
				remainSize
				)
		) == false)
		{
			return false;
		}
	}

	/*--------------------------------
			Response Prefix
	--------------------------------*/

	RoomPacket::S2CRoomListResponsePrefix response{};

	std::memcpy(
		&response,
		packet.data(),
		sizeof(response)
	);

	std::cout
		<< "[Room List Response]"
		<< " Result : "
		<< static_cast<uint16>(
			response.Result
			)
		<< " / RoomCount : "
		<< response.RoomCount
		<< std::endl;

	if (response.Result !=
		PacketResultCode::Success)
	{
		std::cout
			<< "Room List Failed"
			<< std::endl;

		return false;
	}

	/*--------------------------------
			Room Entries
	--------------------------------*/

	uint32 offset =
		sizeof(
			RoomPacket::S2CRoomListResponsePrefix
			);

	for (uint16 i = 0;
		i < response.RoomCount;
		++i)
	{
		// Summary가 들어갈 공간이 있는지 확인
		if (offset
			+ sizeof(
				RoomPacket::RoomSummaryPrefix
				)
		> packet.size())
		{
			std::cout
				<< "Invalid Room Summary"
				<< std::endl;

			return false;
		}

		RoomPacket::RoomSummaryPrefix summary{};

		std::memcpy(
			&summary,
			packet.data() + offset,
			sizeof(summary)
		);

		offset +=
			sizeof(summary);

		// 방 제목이 packet 범위를 벗어나지 않는지 확인
		if (offset
			+ summary.RoomTitleByteLength
		> packet.size())
		{
			std::cout
				<< "Invalid Room Title"
				<< std::endl;

			return false;
		}

		const std::string roomTitle(
			reinterpret_cast<const char*>(
				packet.data() + offset
				),
			summary.RoomTitleByteLength
		);

		offset +=
			summary.RoomTitleByteLength;

		std::cout
			<< "Room[" << i << "]"
			<< " / RoomId : "
			<< summary.RoomIdentifier
			<< " / Title : "
			<< roomTitle
			<< " / Players : "
			<< static_cast<uint32>(
				summary.PlayerCount
				)
			<< "/"
			<< static_cast<uint32>(
				summary.MaximumPlayers
				)
			<< " / GameMode : "
			<< static_cast<uint32>(
				summary.GameModeIdentifier
				)
			<< " / Private : "
			<< static_cast<uint32>(
				summary.IsPrivateRoom
				)
			<< " / State : "
			<< static_cast<uint32>(
				summary.State
				)
			<< std::endl;
	}

	/*--------------------------------
			Final Validation
	--------------------------------*/

	if (offset != packet.size())
	{
		std::cout
			<< "Room List Packet Parse Size Mismatch"
			<< std::endl;

		return false;
	}

	std::cout
		<< "Room List Test Success"
		<< std::endl;

	return true;
}