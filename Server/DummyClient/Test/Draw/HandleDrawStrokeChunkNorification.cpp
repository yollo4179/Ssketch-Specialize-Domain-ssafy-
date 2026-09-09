#include "pch.h"

#include <iostream>
#include "NetworkTest.h"
#include "Test/Connect/NetworkTestUtils.h"
#include "Network/Socket/SocketUtils.h"
#include "Model/Room/Types/RoomTypes.h"
#include "Packets/Draw/DrawPacket.h"
#include "Handler/Utils/PacketUtils.h"
#include "Network/Packet/TCPPacketHeader.h"

bool HandleDrawStrokeChunkNotification(
    const char* buffer,
    uint32 size)
{
    if (buffer == nullptr)
        return false;

    if (size <
        sizeof(DrawPacket::S2CDrawStrokeChunkNotificationPrefix))
    {
        return false;
    }

    DrawPacket::S2CDrawStrokeChunkNotificationPrefix packet{};

    std::memcpy(
        &packet,
        buffer,
        sizeof(packet));

    if (packet.PointCount == 0 ||
        packet.PointCount > DrawPacket::MaximumPointCount)
    {
        return false;
    }

    const uint32 expectedSize =
        static_cast<uint32>(
            sizeof(packet) +
            static_cast<size_t>(packet.PointCount) *
            sizeof(DrawPacket::DrawPoint));

    if (size != expectedSize)
        return false;

    const BYTE* pointBytes =
        reinterpret_cast<const BYTE*>(buffer) +
        sizeof(packet);

    std::cout
        << "[Draw Notification]"
        << "\nDrawerPlayerId: "
        << packet.DrawerPlayerIdentifier
        << "\nTargetPlayerId: "
        << packet.TargetPlayerIdentifier
        << "\nStrokeId: "
        << packet.StrokeIdentifier
        << "\nChunkSequence: "
        << packet.ChunkSequence
        << "\nBrushSize: "
        << packet.BrushSize
        << "\nPointCount: "
        << static_cast<uint32>(packet.PointCount)
        << std::endl;

    for (uint32 i = 0; i < packet.PointCount; ++i)
    {
        DrawPacket::DrawPoint point{};

        std::memcpy(
            &point,
            pointBytes +
            i * sizeof(DrawPacket::DrawPoint),
            sizeof(point));

        std::cout
            << "Point[" << i << "] = ("
            << point.X << ", "
            << point.Y << ")"
            << std::endl;
    }

    return true;
}
