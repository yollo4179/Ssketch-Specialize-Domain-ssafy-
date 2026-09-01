#include "pch.h"

#include "Packets/PacketHandler.h"

#include "Session/ClientSession.h"

#include "Handler/ConnectHandler.h"

#include "Network/Packet/TCPPacketHeader.h"
#include "Packets/PacketIdentifier.h"

const std::array<
	PacketHandler::HandlerFunc,
	PacketHandler::HandlerTableSize>
	& PacketHandler::GetHandlerTable()
{
	static const std::array<
		HandlerFunc,
		HandlerTableSize
	>handlerTable = []()
	{
			std::array<
				HandlerFunc,
				HandlerTableSize
			>handlers{};

			handlers[
				static_cast<uint16>(PacketIdentifier::C2SConnectRequestPacket)
			] = &ConnectHandler::HandleLogin;
			return handlers;
		}();
	return handlerTable;
}

void PacketHandler::Handle(
	ClientSession& session,
	const char* buffer,
	uint32 len
)
{
	if (buffer == nullptr)
		return;

	if (len < sizeof(TCPPacketHeader))
		return;

	const TCPPacketHeader* header = reinterpret_cast<const TCPPacketHeader*>(buffer);

	const uint16 packetId = header->packetId;

	if (packetId >= HandlerTableSize)
	{
		std::cout
			<< "Invalid PacketId: "
			<< packetId
			<< std::endl;
		return;
	}

	const auto& handlerTable = GetHandlerTable();

	const HandlerFunc handler = handlerTable[packetId];

	if (handler == nullptr)
	{
		std::cout
			<< "Unregistered PacketId: "
			<< packetId
			<<std::endl;
		return;
	}
	handler(session, buffer, len);
}
