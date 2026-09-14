#pragma once

#include "Packets/PacketTypes.h"
#include "Packets/Room/RoomPacket.h"

class ClientSession;

class RoomHandler final
{
public:
    static void HandleDisconnect(ClientSession& session);

    static bool HandleRoomCreateRequest(
        ClientSession& session,
        const RoomPacket::C2SRoomCreateRequestPrefix& packet,
        PacketBytes payload);

    static bool HandleRoomListRequest(
        ClientSession& session,
        const RoomPacket::C2SRoomListRequestPacket& packet);

    static bool HandleRoomJoinRequest(
        ClientSession& session,
        const RoomPacket::C2SRoomJoinRequestPrefix& packet,
        PacketBytes payload);

    static bool HandleRoomFindByCodeRequest(
        ClientSession& session,
        const RoomPacket::C2SRoomFindByCodeRequestPacket& packet
    );

    static bool HandleRoomLeaveRequest(
        ClientSession& session,
        const RoomPacket::C2SRoomLeaveRequestPacket& packet);

    static bool HandleGameReadyRequest(
        ClientSession& session,
        const RoomPacket::C2SGameReadyRequestPacket& packet);

    static bool HandlePlayerKickRequest(
        ClientSession& session,
        const RoomPacket::C2SPlayerKickRequestPacket& packet);

    static bool HandleGameStartRequest(
        ClientSession& session,
        const RoomPacket::C2SGameStartRequestPacket& packet);

    static bool HandlePlayerSkinChangeRequest(
        ClientSession& session,
        const RoomPacket::C2SPlayerSkinChangeRequestPacket& packet);

private:
    RoomHandler() = delete;
};
