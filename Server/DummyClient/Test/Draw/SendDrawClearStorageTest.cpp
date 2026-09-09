#include "pch.h"

#include <iostream>
#include "NetworkTest.h"
#include "Test/Connect/NetworkTestUtils.h"
#include "Network/Socket/SocketUtils.h"
#include "Model/Room/Types/RoomTypes.h"
#include "Packets/Draw/DrawPacket.h"
#include "Handler/Utils/PacketUtils.h"
#include "Network/Packet/TCPPacketHeader.h"


bool SendDrawClearStorageTest(
	SOCKET socket,
	PlayerId targetPlayerId)
{
	constexpr uint64 strokeIdentifier = 1;
	constexpr uint32 color = 0xFF0000FF;
	constexpr uint16 brushSize = 10;


	/*--------------------------------
		1. Clear 이전 Stroke 생성
	--------------------------------*/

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

	{
		const std::vector<DrawPacket::DrawPoint> points =
		{
			{ 300, 300 }
		};

		if (SendDrawStrokeChunkRequest(
			socket,
			targetPlayerId,
			strokeIdentifier,
			1,
			DrawPacket::StrokeFlags::None,
			color,
			brushSize,
			points) == false)
		{
			return false;
		}
	}

	{
		const std::vector<DrawPacket::DrawPoint> points =
		{
			{ 400, 400 }
		};

		if (SendDrawStrokeChunkRequest(
			socket,
			targetPlayerId,
			strokeIdentifier,
			2,
			DrawPacket::StrokeFlags::End,
			color,
			brushSize,
			points) == false)
		{
			return false;
		}
	}


	/*--------------------------------
				2. Clear
	--------------------------------*/

	if (SendDrawClearRequest(
		socket,
		targetPlayerId) == false)
	{
		return false;
	}


	/*--------------------------------
		3. 같은 StrokeId 다시 사용
	--------------------------------*/

	{
		const std::vector<DrawPacket::DrawPoint> points =
		{
			{ 500, 500 },
			{ 600, 600 }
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

	{
		const std::vector<DrawPacket::DrawPoint> points =
		{
			{ 700, 700 }
		};

		if (SendDrawStrokeChunkRequest(
			socket,
			targetPlayerId,
			strokeIdentifier,
			1,
			DrawPacket::StrokeFlags::End,
			color,
			brushSize,
			points) == false)
		{
			return false;
		}
	}


	std::cout
		<< "[Draw Clear Storage Test] Sent"
		<< std::endl;

	return true;
}