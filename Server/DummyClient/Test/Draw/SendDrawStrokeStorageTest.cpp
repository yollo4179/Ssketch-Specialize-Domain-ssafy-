#include "pch.h"

#include <iostream>
#include "NetworkTest.h"
#include "Test/Connect/NetworkTestUtils.h"
#include "Network/Socket/SocketUtils.h"
#include "Model/Room/Types/RoomTypes.h"
#include "Packets/Draw/DrawPacket.h"
#include "Handler/Utils/PacketUtils.h"
#include "Network/Packet/TCPPacketHeader.h"

bool SendDrawStrokeStorageTest(
    SOCKET socket,
    PlayerId targetPlayerId)
{
    static uint64 nextStrokeIdentifier = 1;

    const uint64 strokeIdentifier =
        nextStrokeIdentifier++;

    constexpr uint32 color =
        0xFF0000FF;

    constexpr uint16 brushSize =
        10;


    /*-----------------------------
            Chunk 0 - Begin
    -----------------------------*/

    const std::vector<DrawPacket::DrawPoint> beginPoints =
    {
        { 100, 100 },
        { 200, 200 }
    };

    if (SendDrawStrokeChunkRequest(
        socket,
        targetPlayerId,
        strokeIdentifier,
        0,
        DrawPacket::StrokeFlags::Begin,
        color,
        brushSize,
        beginPoints) == false)
    {
        return false;
    }


    /*-----------------------------
            Chunk 1 - None
    -----------------------------*/

    const std::vector<DrawPacket::DrawPoint> middlePoints =
    {
        { 300, 300 },
        { 400, 400 }
    };

    if (SendDrawStrokeChunkRequest(
        socket,
        targetPlayerId,
        strokeIdentifier,
        1,
        DrawPacket::StrokeFlags::None,
        color,
        brushSize,
        middlePoints) == false)
    {
        return false;
    }


    /*-----------------------------
            Chunk 2 - End
    -----------------------------*/

    const std::vector<DrawPacket::DrawPoint> endPoints =
    {
        { 500, 500 }
    };

    if (SendDrawStrokeChunkRequest(
        socket,
        targetPlayerId,
        strokeIdentifier,
        2,
        DrawPacket::StrokeFlags::End,
        color,
        brushSize,
        endPoints) == false)
    {
        return false;
    }


    std::cout
        << "[Draw Storage Test] "
        << "Begin -> None -> End Sent"
        << " / StrokeId: "
        << strokeIdentifier
        << std::endl;

    return true;
}