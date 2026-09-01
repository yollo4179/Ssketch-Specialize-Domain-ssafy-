#include "pch.h"
#include "HandlerEx/PacketHandlerEx.h"
#include "Network/Packet/TCPPacketHeader.h"
#include "HandlerEx/Room/RoomHandler.h"
#include "Packets/Room/RoomPacket.h"

PacketHandlerEx::PacketHandlerEx()
{
    Register();
}

void PacketHandlerEx::Register()
{
    RegisterRoom();
}

bool PacketHandlerEx::Dispatch(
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

void PacketHandlerEx::RegisterRoom()
{
    RegisterVariable<RoomPacket::C2SRoomCreateRequestPrefix>(
        PacketIdentifier::RoomCreateRequest,
        RoomHandler::HandleRoomCreateRequest);

    RegisterFixed<RoomPacket::C2SRoomListRequestPacket>(
        PacketIdentifier::RoomListRequest,
        RoomHandler::HandleRoomListRequest);

    RegisterVariable<RoomPacket::C2SRoomJoinRequestPrefix>(
        PacketIdentifier::RoomJoinRequest,
        RoomHandler::HandleRoomJoinRequest);

    RegisterFixed<RoomPacket::C2SRoomLeaveRequestPacket>(
        PacketIdentifier::RoomLeaveRequest,
        RoomHandler::HandleRoomLeaveRequest);

    RegisterFixed<RoomPacket::C2SGameReadyRequestPacket>(
        PacketIdentifier::GameReadyRequest,
        RoomHandler::HandleGameReadyRequest);

    RegisterFixed<RoomPacket::C2SPlayerKickRequestPacket>(
        PacketIdentifier::PlayerKickRequest,
        RoomHandler::HandlePlayerKickRequest);

    RegisterFixed<RoomPacket::C2SGameStartRequestPacket>(
        PacketIdentifier::GameStartRequest,
        RoomHandler::HandleGameStartRequest);

    RegisterFixed<RoomPacket::C2SPlayerSkinChangeRequestPacket>(
        PacketIdentifier::PlayerSkinChangeRequest,
        RoomHandler::HandlePlayerSkinChangeRequest);
}
