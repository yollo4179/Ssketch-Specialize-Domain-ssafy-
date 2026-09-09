#include "pch.h"

#include <iostream>
#include "NetworkTest.h"
#include "Test/Connect/NetworkTestUtils.h"
#include "Network/Socket/SocketUtils.h"
#include "Model/Room/Types/RoomTypes.h"
#include "Packets/Draw/DrawPacket.h"
#include "Handler/Utils/PacketUtils.h"
#include "Network/Packet/TCPPacketHeader.h"

bool SendDrawStrokeChunkRequest(
    SOCKET socket,
    PlayerId targetPlayerId)
{
    DrawPacket::C2SDrawStrokeChunkRequestPrefix packet{};

    packet.TargetPlayerIdentifier = targetPlayerId;

    packet.StrokeIdentifier = 1;
    packet.ChunkSequence = 0;

    packet.Flags =
        DrawPacket::StrokeFlags::Begin;

    packet.Color = 0xFF0000FF; // RGBA: Red
    packet.BrushSize = 10;

    std::vector<DrawPacket::DrawPoint> points =
    {
        { 100, 100 },
        { 200, 200 },
        { 300, 300 }
    };

    packet.PointCount =
        static_cast<uint8>(points.size());

    std::vector<BYTE> bytes;

    bytes.reserve(
        sizeof(packet) +
        points.size() * sizeof(DrawPacket::DrawPoint));

    PacketUtils::Append(
        bytes,
        packet);

    for (const auto& point : points)
    {
        PacketUtils::Append(
            bytes,
            point);
    }

    auto* prefix =
        reinterpret_cast<
        DrawPacket::C2SDrawStrokeChunkRequestPrefix*>(
            bytes.data());

    PacketUtils::SetHeader(
        prefix->Header,
        PacketIdentifier::C2SDrawStrokeChunkRequest,
        bytes.size());

    return SendAll(
        socket,
        reinterpret_cast<const char*>(bytes.data()),
        static_cast<int32>(bytes.size()));
}
