#include "pch.h"
#include "Handler/PacketHandler.h"
#include "Network/Packet/TCPPacketHeader.h"
#include "Handler/Room/RoomHandler.h"
#include "Packets/Room/RoomPacket.h"
#include "Packets/Connect/ConnectPacket.h"
#include "Handler/Connect/ConnectHandler.h"
PacketHandler::PacketHandler()
{
    Register();
}

void PacketHandler::Register()
{
    RegisterRoom();
}

bool PacketHandler::Dispatch(
    ClientSession& session,
    const char* buffer,
    uint32 size) const
{
    if (buffer == nullptr ||
        size < sizeof(TCPPacketHeader))
    {
        return false;
    }

    TCPPacketHeader header{};
    std::memcpy(&header, buffer, sizeof(header));

    if (header.size != size)
        return false;

    const auto identifier =
        static_cast<PacketIdentifier>(header.packetId);

    const auto it = _handlers.find(identifier);

    if (it == _handlers.end())
        return false;

    const auto* bytes =
        reinterpret_cast<const BYTE*>(buffer);

    return it->second(
        session,
        PacketBytes{ bytes, size });
}
void PacketHandler::RegisterConnect()
{
    RegisterVariable<ConnectPacket::C2SConnectRequestPrefix>(
        PacketIdentifier::C2SConnectRequestPacket,
        ConnectHandler::HandleConnect
    );
}
void PacketHandler::RegisterRoom()
{
    RegisterVariable<RoomPacket::C2SRoomCreateRequestPrefix>(
        PacketIdentifier::C2SRoomCreateRequest,
        RoomHandler::HandleRoomCreateRequest);

    RegisterFixed<RoomPacket::C2SRoomListRequestPacket>(
        PacketIdentifier::C2SRoomListRequest,
        RoomHandler::HandleRoomListRequest);

    RegisterVariable<RoomPacket::C2SRoomJoinRequestPrefix>(
        PacketIdentifier::C2SRoomJoinRequest,
        RoomHandler::HandleRoomJoinRequest);

    RegisterFixed<RoomPacket::C2SRoomLeaveRequestPacket>(
        PacketIdentifier::C2SRoomLeaveRequest,
        RoomHandler::HandleRoomLeaveRequest);

    RegisterFixed<RoomPacket::C2SGameReadyRequestPacket>(
        PacketIdentifier::C2SGameReadyRequest,
        RoomHandler::HandleGameReadyRequest);

    RegisterFixed<RoomPacket::C2SPlayerKickRequestPacket>(
        PacketIdentifier::C2SPlayerKickRequest,
        RoomHandler::HandlePlayerKickRequest);

    RegisterFixed<RoomPacket::C2SGameStartRequestPacket>(
        PacketIdentifier::C2SGameStartRequest,
        RoomHandler::HandleGameStartRequest);

    RegisterFixed<RoomPacket::C2SPlayerSkinChangeRequestPacket>(
        PacketIdentifier::C2SPlayerSkinChangeRequest,
        RoomHandler::HandlePlayerSkinChangeRequest);
}
