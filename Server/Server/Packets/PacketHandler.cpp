#include "pch.h"

#include "Packets/PacketHandler.h"

#include "Session/ClientSession.h"

#include "Handler/ConnectHandler.h"
#include "Handler/Room/RoomHandler.h"

#include "Network/Packet/TCPPacketHeader.h"
#include "Packets/PacketIdentifier.h"
#include "Packets/Room/RoomPacket.h"

const PacketHandler::HandlerTable& PacketHandler::GetHandlerTable()
{
	//핸들러는 공용임(static)
	static const HandlerTable handlerTable = []()
	{
		HandlerTable handlers{};
		RegisterConnect(handlers);
		RegisterRoom(handlers);
		return handlers;
	}();

	return handlerTable;
}

bool PacketHandler::Handle(
	ClientSession& session,
	const char* buffer,
	uint32 len)
{
	if (buffer == nullptr)
		return false;

	if (len < sizeof(TCPPacketHeader))
		return false;

	TCPPacketHeader header{};
	std::memcpy(&header, buffer, sizeof(header));
	if (header.size != len)
		return false;

	const uint16 packetId = header.packetId;

	if (packetId >= HandlerTableSize)
	{
		std::cout
			<< "Invalid PacketId: "
			<< packetId
			<< std::endl;
		return false;
	}

	const auto& handlerTable = GetHandlerTable();
	const Handler& handler = handlerTable[packetId];

	if (!handler)
	{
		std::cout
			<< "Unregistered PacketId: "
			<< packetId
			<< std::endl;
		return false;
	}

	const auto* bytes = reinterpret_cast<const BYTE*>(buffer);
	return handler(session, PacketBytes{ bytes, len });
}

void PacketHandler::RegisterConnect(HandlerTable& handlers)
{
	const std::size_t index = static_cast<uint16>(PacketIdentifier::C2SConnectRequestPacket);
	if (index >= handlers.size())
		return;

	handlers[index] = [](ClientSession& session, PacketBytes packetBytes)
	{
		ConnectHandler::HandleLogin(
			session,
			reinterpret_cast<const char*>(packetBytes.data()),
			static_cast<uint32>(packetBytes.size()));
		return true;
	};
}

void PacketHandler::RegisterRoom(HandlerTable& handlers)
{
	RegisterVariable<RoomPacket::C2SRoomCreateRequestPrefix>(
		handlers,
		PacketIdentifier::C2SRoomCreateRequest,
		RoomHandler::HandleRoomCreateRequest);

	RegisterFixed<RoomPacket::C2SRoomListRequestPacket>(
		handlers,
		PacketIdentifier::C2SRoomListRequest,
		RoomHandler::HandleRoomListRequest);

	RegisterVariable<RoomPacket::C2SRoomJoinRequestPrefix>(
		handlers,
		PacketIdentifier::C2SRoomJoinRequest,
		RoomHandler::HandleRoomJoinRequest);

	RegisterFixed<RoomPacket::C2SRoomLeaveRequestPacket>(
		handlers,
		PacketIdentifier::C2SRoomLeaveRequest,
		RoomHandler::HandleRoomLeaveRequest);

	RegisterFixed<RoomPacket::C2SGameReadyRequestPacket>(
		handlers,
		PacketIdentifier::C2SGameReadyRequest,
		RoomHandler::HandleGameReadyRequest);

	RegisterFixed<RoomPacket::C2SPlayerKickRequestPacket>(
		handlers,
		PacketIdentifier::C2SPlayerKickRequest,
		RoomHandler::HandlePlayerKickRequest);

	RegisterFixed<RoomPacket::C2SGameStartRequestPacket>(
		handlers,
		PacketIdentifier::C2SGameStartRequest,
		RoomHandler::HandleGameStartRequest);

	RegisterFixed<RoomPacket::C2SPlayerSkinChangeRequestPacket>(
		handlers,
		PacketIdentifier::C2SPlayerSkinChangeRequest,
		RoomHandler::HandlePlayerSkinChangeRequest);
}
