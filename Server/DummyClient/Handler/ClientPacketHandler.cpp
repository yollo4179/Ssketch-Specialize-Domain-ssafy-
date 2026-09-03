#include "pch.h"

#include "Handler/ClientPacketHandler.h"

#include "Network/Packet/TCPPacketHeader.h"

#include "Packets/PacketIdentifier.h"
#include "Packets/PacketResultCode.h"

#include "Packets/Connect/ConnectPacket.h"
#include "Packets/Room/RoomPacket.h"
#include "Packets/Heartbeat/HeartbeatPacket.h"

#include "Test/ClientTestContext.h"
#include "Test/Connect/NetworkTestUtils.h"

#include <cstring>
#include <iostream>


namespace
{
	bool HandleHeartbeatRequest(
		SOCKET socket)
	{
		HeartbeatPacket::C2SHeartbeatResponsePacket response{};

		response.Header.size =
			static_cast<uint16>(
				sizeof(response));

		response.Header.packetId =
			static_cast<uint16>(
				PacketIdentifier::C2SHeartbeatResponse);

		if (SendAll(
			socket,
			reinterpret_cast<const char*>(
				&response),
			sizeof(response)) == false)
		{
			std::cout
				<< "[Heartbeat] Response Send Failed"
				<< std::endl;

			return false;
		}

		std::cout
			<< "[Heartbeat] Response Sent"
			<< std::endl;

		return true;
	}


	bool HandleConnectResponse(
		ClientTestContext& context,
		const char* buffer,
		uint32 size)
	{
		if (size !=
			sizeof(
				ConnectPacket::
				S2CConnectResponsePacket))
		{
			context.SetConnectResult(
				false,
				InvalidPlayerId);

			return false;
		}

		ConnectPacket::
			S2CConnectResponsePacket response{};

		std::memcpy(
			&response,
			buffer,
			sizeof(response));

		std::cout
			<< "[Connect Response]"
			<< " Result: "
			<< static_cast<uint16>(
				response.Result)
			<< " / PlayerId: "
			<< response.PlayerIdentifier
			<< std::endl;

		const bool success =
			response.Result ==
			PacketResultCode::Success &&
			response.PlayerIdentifier !=
			InvalidPlayerId;

		context.SetConnectResult(
			success,
			success
			? response.PlayerIdentifier
			: InvalidPlayerId);

		return success;
	}


	bool HandleRoomCreateResponse(
		ClientTestContext& context,
		const char* buffer,
		uint32 size)
	{
		if (size !=
			sizeof(
				RoomPacket::
				S2CRoomCreateResponsePacket))
		{
			context.SetRoomCreateResult(
				false,
				InvalidRoomId);

			return false;
		}

		RoomPacket::
			S2CRoomCreateResponsePacket response{};

		std::memcpy(
			&response,
			buffer,
			sizeof(response));

		std::cout
			<< "[Room Create Response]"
			<< " Result: "
			<< static_cast<uint16>(
				response.Result)
			<< " / RoomId: "
			<< response.RoomIdentifier
			<< std::endl;

		const bool success =
			response.Result ==
			PacketResultCode::Success &&
			response.RoomIdentifier !=
			InvalidRoomId;

		context.SetRoomCreateResult(
			success,
			success
			? response.RoomIdentifier
			: InvalidRoomId);

		return success;
	}


	bool HandleRoomListResponse(
		ClientTestContext& context,
		const char* buffer,
		uint32 size)
	{
		if (size <
			sizeof(
				RoomPacket::
				S2CRoomListResponsePrefix))
		{
			std::cout
				<< "[RoomList] Invalid Prefix Size"
				<< " / Size: " << size
				<< std::endl;

			context.SetRoomListResult(false);
			return false;
		}

		RoomPacket::
			S2CRoomListResponsePrefix response{};

		std::memcpy(
			&response,
			buffer,
			sizeof(response));

		std::cout
			<< "[Room List Response]"
			<< " Result: "
			<< static_cast<uint16>(
				response.Result)
			<< " / RoomCount: "
			<< response.RoomCount
			<< " / PacketSize: "
			<< size
			<< std::endl;

		if (response.Result !=
			PacketResultCode::Success)
		{
			std::cout
				<< "[RoomList] Server Result Failed"
				<< std::endl;

			context.SetRoomListResult(false);
			return false;
		}

		uint32 offset =
			sizeof(response);

		for (uint16 i = 0;
			i < response.RoomCount;
			++i)
		{
			if (offset +
				sizeof(
					RoomPacket::
					RoomSummaryPrefix)
			> size)
			{
				std::cout
					<< "[RoomList] Summary Out Of Range"
					<< " / Offset: " << offset
					<< " / Size: " << size
					<< std::endl;

				context.SetRoomListResult(false);
				return false;
			}

			RoomPacket::
				RoomSummaryPrefix summary{};

			std::memcpy(
				&summary,
				buffer + offset,
				sizeof(summary));

			offset += sizeof(summary);

			if (offset +
				summary.RoomTitleByteLength
		> size)
			{
				std::cout
					<< "[RoomList] Title Out Of Range"
					<< " / Offset: " << offset
					<< " / TitleBytes: "
					<< static_cast<uint32>(
						summary.RoomTitleByteLength)
					<< " / Size: " << size
					<< std::endl;

				context.SetRoomListResult(false);
				return false;
			}

			const std::string roomTitle(
				buffer + offset,
				summary.RoomTitleByteLength);

			offset +=
				summary.RoomTitleByteLength;


			/*-----------------------------
				Host Nickname Length
			-----------------------------*/

			if (offset + sizeof(uint8) > size)
			{
				std::cout
					<< "[RoomList] Host Nickname Length Out Of Range"
					<< std::endl;

				context.SetRoomListResult(false);
				return false;
			}

			uint8 hostNicknameByteLength = 0;

			std::memcpy(
				&hostNicknameByteLength,
				buffer + offset,
				sizeof(hostNicknameByteLength));

			offset += sizeof(hostNicknameByteLength);


			/*-----------------------------
				Host Nickname
			-----------------------------*/

			if (offset + hostNicknameByteLength > size)
			{
				std::cout
					<< "[RoomList] Host Nickname Out Of Range"
					<< " / Offset: "
					<< offset
					<< " / NicknameBytes: "
					<< static_cast<uint32>(
						hostNicknameByteLength)
					<< " / Size: "
					<< size
					<< std::endl;

				context.SetRoomListResult(false);
				return false;
			}

			const std::string hostNickname(
				buffer + offset,
				hostNicknameByteLength);

			offset += hostNicknameByteLength;


			/*-----------------------------
				Print
			-----------------------------*/

			std::cout
				<< "Room[" << i << "]"
				<< " / RoomId: "
				<< summary.RoomIdentifier
				<< " / Title: "
				<< roomTitle
				<< " / Host: "
				<< hostNickname
				<< " / Players: "
				<< static_cast<uint32>(
					summary.PlayerCount)
				<< "/"
				<< static_cast<uint32>(
					summary.MaximumPlayers)
				<< std::endl;
		}

		if (offset != size)
		{
			std::cout
				<< "[RoomList] Packet Size Mismatch"
				<< " / Parsed: " << offset
				<< " / Actual: " << size
				<< std::endl;

			context.SetRoomListResult(false);
			return false;
		}

		std::cout
			<< "[RoomList] Parse Success"
			<< std::endl;

		context.SetRoomListResult(true);

		return true;
	}
}
bool ClientPacketHandler::Dispatch(
	SOCKET socket,
	ClientTestContext& context,
	const char* buffer,
	uint32 size)
{
	if (buffer == nullptr ||
		size < sizeof(TCPPacketHeader))
	{
		return false;
	}

	TCPPacketHeader header{};

	std::memcpy(
		&header,
		buffer,
		sizeof(header));

	if (header.size != size)
		return false;

	const PacketIdentifier identifier =
		static_cast<PacketIdentifier>(
			header.packetId);

	switch (identifier)
	{
	case PacketIdentifier::S2CHeartbeatRequest:

		return HandleHeartbeatRequest(
			socket);

	case PacketIdentifier::S2CConnectResponse:

		return HandleConnectResponse(
			context,
			buffer,
			size);

	case PacketIdentifier::S2CRoomCreateResponse:

		return HandleRoomCreateResponse(
			context,
			buffer,
			size);

	case PacketIdentifier::S2CRoomListResponse:

		return HandleRoomListResponse(
			context,
			buffer,
			size);

	default:

		std::cout
			<< "[Unhandled Packet]"
			<< " PacketId: "
			<< header.packetId
			<< " / Size: "
			<< header.size
			<< std::endl;

		return false;
	}
}