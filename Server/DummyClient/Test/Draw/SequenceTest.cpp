#include "pch.h"

#include <iostream>
#include "NetworkTest.h"
#include "Test/Connect/NetworkTestUtils.h"
#include "Network/Socket/SocketUtils.h"
#include "Model/Room/Types/RoomTypes.h"
#include "Packets/Draw/DrawPacket.h"
#include "Handler/Utils/PacketUtils.h"
#include "Network/Packet/TCPPacketHeader.h"


bool SendDrawChunkSequenceTest(
	SOCKET socket,
	PlayerId targetPlayerId)
{
	constexpr uint64 strokeIdentifier = 100;
	constexpr uint32 color = 0xFF0000FF;
	constexpr uint16 brushSize = 10;


	/*-----------------------------
			0 - Begin
	-----------------------------*/

	{
		const std::vector<DrawPacket::DrawPoint> points =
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
			points) == false)
		{
			return false;
		}
	}


	/*-----------------------------
			2 - Wrong Sequence
	-----------------------------*/

	{
		const std::vector<DrawPacket::DrawPoint> points =
		{
			{ 300, 300 }
		};

		if (SendDrawStrokeChunkRequest(
			socket,
			targetPlayerId,
			strokeIdentifier,
			2, // 일부러 1을 건너뜀
			DrawPacket::StrokeFlags::None,
			color,
			brushSize,
			points) == false)
		{
			return false;
		}
	}


	/*-----------------------------
			3 - End
	-----------------------------*/

	{
		const std::vector<DrawPacket::DrawPoint> points =
		{
			{ 400, 400 }
		};

		if (SendDrawStrokeChunkRequest(
			socket,
			targetPlayerId,
			strokeIdentifier,
			3,
			DrawPacket::StrokeFlags::End,
			color,
			brushSize,
			points) == false)
		{
			return false;
		}
	}


	std::cout
		<< "[Draw ChunkSequence Test] Sent"
		<< std::endl;

	return true;
}