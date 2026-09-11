#include "pch.h"

#include "Handler/ClientPacketHandler.h"

#include "Network/Packet/TCPPacketHeader.h"

#include "Packets/PacketIdentifier.h"
#include "Packets/PacketResultCode.h"
#include "Packets/HostAuthority/HostAuthorityPacket.h"
#include "Packets/Connect/ConnectPacket.h"
#include "Packets/Room/RoomPacket.h"
#include "Packets/Heartbeat/HeartbeatPacket.h"

#include "Test/ClientTestContext.h"
#include "Test/Connect/NetworkTestUtils.h"

#include "Packets/Draw/DrawPacket.h"
#include "Packets/InGame/Phase/GamePhasePacket.h"

#include <cstring>
#include <iostream>


namespace
{
	
	bool SendSimulationReadyRequest(
		SOCKET socket,
		const HostAuthorityPacket::WorldContext& context,
		uint64 contentHash)
	{
		HostAuthorityPacket::
			C2SSimulationReadyRequestPacket
			request{};

		request.Header.size =
			static_cast<uint16>(
				sizeof(request));

		request.Header.packetId =
			static_cast<uint16>(
				PacketIdentifier::
				C2SSimulationReadyRequest);

		request.Context =
			context;

		request.ContentHash =
			contentHash;

		if (SendAll(
			socket,
			reinterpret_cast<const char*>(
				&request),
			sizeof(request)) == false)
		{
			std::cout
				<< "[SimulationReady] Send Failed"
				<< std::endl;

			return false;
		}

		std::cout
			<< "[SimulationReady] Sent"
			<< " / RoomId: "
			<< context.RoomIdentifier
			<< " / WorldEpoch: "
			<< context.WorldEpoch
			<< " / AuthorityEpoch: "
			<< context.AuthorityEpoch
			<< std::endl;

		return true;
	}
	bool HandleAuthorityContextNotification(
		SOCKET socket,
		const char* buffer,
		uint32 size)
	{
		using Packet =
			HostAuthorityPacket::
			S2CAuthorityContextNotificationPacket;

		if (buffer == nullptr ||
			size != sizeof(Packet))
		{
			return false;
		}

		Packet notification{};

		std::memcpy(
			&notification,
			buffer,
			sizeof(notification));

		std::cout
			<< "[Authority Context]"
			<< " RoomId: "
			<< notification.Context.RoomIdentifier
			<< " / WorldEpoch: "
			<< notification.Context.WorldEpoch
			<< " / AuthorityEpoch: "
			<< notification.Context.AuthorityEpoch
			<< " / HostPlayerId: "
			<< notification.HostPlayerIdentifier
			<< std::endl;

		return SendSimulationReadyRequest(
			socket,
			notification.Context,
			notification.ContentHash);
	}

	bool HandleProtocolCapabilityResponse(
		const char* buffer,
		uint32 size)
	{
		using Packet =
			HostAuthorityPacket::
			S2CProtocolCapabilityResponsePacket;

		if (buffer == nullptr ||
			size != sizeof(Packet))
		{
			return false;
		}

		Packet response{};

		std::memcpy(
			&response,
			buffer,
			sizeof(response));

		std::cout
			<< "[Capability Response]"
			<< " Result: "
			<< response.Result
			<< " / ProtocolVersion: "
			<< response.NegotiatedProtocolVersion
			<< " / SchemaVersion: "
			<< response.NegotiatedSchemaVersion
			<< std::endl;

		return true;
	}

	bool HandleGamePhaseUpdateNotification(
		const char* buffer,
		uint32 size)
	{
		if (buffer == nullptr)
			return false;

		if (size !=
			sizeof(
				GamePhasePacket::
				S2CGamePhaseUpdateNotificationPacket))
		{
			std::cout
				<< "[GamePhase] Invalid Packet Size"
				<< " / Size: "
				<< size
				<< " / Expected: "
				<< sizeof(
					GamePhasePacket::
					S2CGamePhaseUpdateNotificationPacket)
				<< std::endl;

			return false;
		}

		GamePhasePacket::
			S2CGamePhaseUpdateNotificationPacket
			notification{};

		std::memcpy(
			&notification,
			buffer,
			sizeof(notification));

		std::cout
			<< "[GamePhase Update]"
			<< " Phase: "
			<< static_cast<uint32>(
				notification.Phase)
			<< " / Sequence: "
			<< notification.PhaseSequence
			<< " / EndServerTimeMs: "
			<< notification.PhaseEndServerTimeMs
			<< std::endl;

		return true;
	}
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
	
	bool HandleRoomFindByCodeResponse(
		ClientTestContext& context,
		const char* buffer,
		uint32 size)
	{
		if (buffer == nullptr ||
			size != sizeof(
				RoomPacket::
				S2CRoomFindByCodeResponsePacket))
		{
			context.SetRoomFindByCodeResult(
				false,
				InvalidRoomId);

			return false;
		}

		RoomPacket::
			S2CRoomFindByCodeResponsePacket
			response{};

		std::memcpy(
			&response,
			buffer,
			sizeof(response));

		const bool success =
			response.Result == PacketResultCode::Success &&
			response.RoomIdentifier != InvalidRoomId;

		std::cout
			<< "[Room Find By Code Response]"
			<< " Result: "
			<< static_cast<uint16>(response.Result)
			<< " / RoomId: "
			<< response.RoomIdentifier
			<< std::endl;

		context.SetRoomFindByCodeResult(
			success,
			success
			? response.RoomIdentifier
			: InvalidRoomId);

		return true;
	}
	bool HandleDrawStrokeChunkNotification(
		const char* buffer,
		uint32 size)
	{
		if (buffer == nullptr)
			return false;

		if (size <
			sizeof(
				DrawPacket::
				S2CDrawStrokeChunkNotificationPrefix))
		{
			std::cout
				<< "[Draw] Invalid Prefix Size"
				<< " / Size: "
				<< size
				<< std::endl;

			return false;
		}

		DrawPacket::
			S2CDrawStrokeChunkNotificationPrefix notification{};

		std::memcpy(
			&notification,
			buffer,
			sizeof(notification));

		/*-----------------------------
				Point Count
		-----------------------------*/

		if (notification.PointCount == 0 ||
			notification.PointCount >
			DrawPacket::MaximumPointCount)
		{
			std::cout
				<< "[Draw] Invalid PointCount: "
				<< static_cast<uint32>(
					notification.PointCount)
				<< std::endl;

			return false;
		}

		/*-----------------------------
				Packet Size
		-----------------------------*/

		const uint32 expectedSize =
			static_cast<uint32>(
				sizeof(notification) +
				static_cast<size_t>(
					notification.PointCount) *
				sizeof(DrawPacket::DrawPoint));

		if (size != expectedSize)
		{
			std::cout
				<< "[Draw] Packet Size Mismatch"
				<< " / Expected: "
				<< expectedSize
				<< " / Actual: "
				<< size
				<< std::endl;

			return false;
		}

		/*-----------------------------
					Print
		-----------------------------*/

		std::cout
			<< "[Draw Notification]"
			<< " / Drawer: "
			<< notification.DrawerPlayerIdentifier
			<< " / Target: "
			<< notification.TargetPlayerIdentifier
			<< " / StrokeId: "
			<< notification.StrokeIdentifier
			<< " / ChunkSequence: "
			<< notification.ChunkSequence
			<< " / Flags: "
			<< static_cast<uint32>(
				notification.Flags)
			<< " / Color: 0x"
			<< std::hex
			<< notification.Color
			<< std::dec
			<< " / BrushSize: "
			<< notification.BrushSize
			<< " / PointCount: "
			<< static_cast<uint32>(
				notification.PointCount)
			<< std::endl;

		/*-----------------------------
					Points
		-----------------------------*/

		uint32 offset =
			sizeof(notification);

		for (uint32 i = 0;
			i < notification.PointCount;
			++i)
		{
			DrawPacket::DrawPoint point{};

			std::memcpy(
				&point,
				buffer + offset,
				sizeof(point));

			offset +=
				sizeof(point);

			std::cout
				<< "  Point[" << i << "]"
				<< " X: " << point.X
				<< " / Y: " << point.Y
				<< std::endl;
		}

		if (offset != size)
			return false;

		return true;
	}
	bool HandleRoomJoinResponse(
		ClientTestContext& context,
		const char* buffer,
		uint32 size)
	{
		if (size <
			sizeof(
				RoomPacket::
				S2CRoomJoinResponsePrefix))
		{
			std::cout
				<< "[Room Join] Invalid Prefix Size"
				<< std::endl;

			context.SetRoomJoinResult(
				false,
				InvalidRoomId);

			return false;
		}

		RoomPacket::
			S2CRoomJoinResponsePrefix response{};

		std::memcpy(
			&response,
			buffer,
			sizeof(response));

		/*-----------------------------
				Result
		-----------------------------*/

		if (response.Result !=
			PacketResultCode::Success)
		{
			std::cout
				<< "[Room Join Response]"
				<< " Result: "
				<< static_cast<uint16>(
					response.Result)
				<< std::endl;

			context.SetRoomJoinResult(
				false,
				InvalidRoomId);

			return false;
		}

		if (response.RoomIdentifier ==
			InvalidRoomId)
		{
			context.SetRoomJoinResult(
				false,
				InvalidRoomId);

			return false;
		}

		uint32 offset =
			sizeof(response);

		/*-----------------------------
				Room Title
		-----------------------------*/

		if (offset +
			response.RoomTitleByteLength >
			size)
		{
			std::cout
				<< "[Room Join] Room Title Out Of Range"
				<< std::endl;

			context.SetRoomJoinResult(
				false,
				InvalidRoomId);

			return false;
		}

		const std::string roomTitle(
			buffer + offset,
			response.RoomTitleByteLength);

		offset +=
			response.RoomTitleByteLength;

		/*-----------------------------
				Print Room
		-----------------------------*/

		std::cout
			<< "[Room Join Response]"
			<< " Result: "
			<< static_cast<uint16>(
				response.Result)
			<< " / RoomId: "
			<< response.RoomIdentifier
			<< " / Title: "
			<< roomTitle
			<< " / HostPlayerId: "
			<< response.HostPlayerIdentifier
			<< " / Players: "
			<< static_cast<uint32>(
				response.PlayerCount)
			<< "/"
			<< static_cast<uint32>(
				response.MaximumPlayers)
			<< std::endl;

		/*-----------------------------
				Player List
		-----------------------------*/

		for (uint32 i = 0;
			i < response.PlayerCount;
			++i)
		{
			if (offset +
				sizeof(
					RoomPacket::
					PlayerSummaryPrefix) >
				size)
			{
				std::cout
					<< "[Room Join] Player Summary Out Of Range"
					<< std::endl;

				context.SetRoomJoinResult(
					false,
					InvalidRoomId);

				return false;
			}

			RoomPacket::
				PlayerSummaryPrefix player{};

			std::memcpy(
				&player,
				buffer + offset,
				sizeof(player));

			offset +=
				sizeof(player);

			/*-----------------------------
					Nickname
			-----------------------------*/

			if (offset +
				player.NicknameByteLength >
				size)
			{
				std::cout
					<< "[Room Join] Nickname Out Of Range"
					<< std::endl;

				context.SetRoomJoinResult(
					false,
					InvalidRoomId);

				return false;
			}

			const std::string nickname(
				buffer + offset,
				player.NicknameByteLength);

			offset +=
				player.NicknameByteLength;

			std::cout
				<< "Player[" << i << "]"
				<< " / PlayerId: "
				<< player.PlayerIdentifier
				<< " / Ready: "
				<< static_cast<uint32>(
					player.IsReady)
				<< " / Skin: "
				<< player.SkinIdentifier
				<< " / Nickname: "
				<< nickname
				<< std::endl;
		}

		/*-----------------------------
				Final Size
		-----------------------------*/

		if (offset != size)
		{
			std::cout
				<< "[Room Join] Packet Size Mismatch"
				<< " / Parsed: "
				<< offset
				<< " / Actual: "
				<< size
				<< std::endl;

			context.SetRoomJoinResult(
				false,
				InvalidRoomId);

			return false;
		}

		context.SetRoomJoinResult(
			true,
			response.RoomIdentifier);

		return true;
	}
	bool HandleDrawClearNotification(
		const char* buffer,
		uint32 size)
	{
		if (buffer == nullptr)
			return false;

		if (size !=
			sizeof(
				DrawPacket::
				S2CDrawClearNotificationPacket))
		{
			std::cout
				<< "[Draw Clear] Invalid Packet Size"
				<< " / Expected: "
				<< sizeof(
					DrawPacket::
					S2CDrawClearNotificationPacket)
				<< " / Actual: "
				<< size
				<< std::endl;

			return false;
		}

		DrawPacket::
			S2CDrawClearNotificationPacket notification{};

		std::memcpy(
			&notification,
			buffer,
			sizeof(notification));

		std::cout
			<< "[Draw Clear Notification]"
			<< " / ClearPlayerId: "
			<< notification.ClearPlayerIdentifier
			<< " / TargetPlayerId: "
			<< notification.TargetPlayerIdentifier
			<< std::endl;

		return true;
	}

	bool HandleDrawUndoNotification(
		const char* buffer,
		uint32 size)
	{
		if (size !=
			sizeof(
				DrawPacket::
				S2CDrawUndoNotificationPacket))
		{
			return false;
		}

		const auto* packet =
			reinterpret_cast<
			const DrawPacket::
			S2CDrawUndoNotificationPacket*>(
				buffer);

		std::cout
			<< "[Draw Undo Notification]"
			<< " UndoPlayerId="
			<< packet->UndoPlayerIdentifier
			<< " TargetPlayerId="
			<< packet->TargetPlayerIdentifier
			<< " StrokeId="
			<< packet->StrokeIdentifier
			<< std::endl;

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
	case PacketIdentifier::S2CRoomFindByCodeResponse:

		return HandleRoomFindByCodeResponse(
			context,
			buffer,
			size);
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
	case PacketIdentifier::S2CGamePhaseUpdateNotification:

		return HandleGamePhaseUpdateNotification(
			buffer,
			size);
	case PacketIdentifier::S2CDrawStrokeChunkNotification:
	{
		return HandleDrawStrokeChunkNotification(
			buffer,
			size);
	}
	case PacketIdentifier::S2CRoomJoinResponse:

		return HandleRoomJoinResponse(
			context,
			buffer,
			size);
	case PacketIdentifier::S2CDrawClearNotification:
	{
		return HandleDrawClearNotification(
			buffer,
			size);
	}
	case PacketIdentifier::
	S2CDrawUndoNotification:
	{
		return HandleDrawUndoNotification(
			buffer,
			size);
	}
	case PacketIdentifier::
	S2CProtocolCapabilityResponse:

		return HandleProtocolCapabilityResponse(
			buffer,
			size);
	case PacketIdentifier::
	S2CAuthorityContextNotification:

		return HandleAuthorityContextNotification(
			socket,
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