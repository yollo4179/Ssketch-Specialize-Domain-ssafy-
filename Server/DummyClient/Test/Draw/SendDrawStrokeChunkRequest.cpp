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
    PlayerId targetPlayerId,
    uint64 strokeIdentifier,
    uint32 chunkSequence,
    DrawPacket::StrokeFlags flags,
    uint32 color,
    uint16 brushSize,
    const std::vector<DrawPacket::DrawPoint>& points)
{
    if (targetPlayerId == InvalidPlayerId)
        return false;

    if (strokeIdentifier == 0)
        return false;

    if (brushSize == 0)
        return false;

    if (points.empty() ||
        points.size() > DrawPacket::MaximumPointCount)
    {
        return false;
    }

    DrawPacket::C2SDrawStrokeChunkRequestPrefix packet{};

    packet.TargetPlayerIdentifier =
        targetPlayerId;

    packet.StrokeIdentifier =
        strokeIdentifier;

    packet.ChunkSequence =
        chunkSequence;

    packet.Flags =
        flags;

    packet.Color =
        color;

    packet.BrushSize =
        brushSize;

    packet.PointCount =
        static_cast<uint8>(points.size());


    std::vector<BYTE> bytes;

    bytes.reserve(
        sizeof(packet) +
        points.size() *
        sizeof(DrawPacket::DrawPoint));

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


    std::cout
        << "[Draw Request]"
        << " StrokeId: "
        << strokeIdentifier
        << " / Chunk: "
        << chunkSequence
        << " / Flags: "
        << static_cast<uint32>(flags)
        << " / Points: "
        << points.size()
        << " / PacketSize: "
        << bytes.size()
        << std::endl;


    return SendAll(
        socket,
        reinterpret_cast<const char*>(
            bytes.data()),
        static_cast<int32>(
            bytes.size()));
}
