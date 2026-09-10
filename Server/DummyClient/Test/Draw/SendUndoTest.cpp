#include "pch.h"

#include <iostream>
#include "NetworkTest.h"
#include "Test/Connect/NetworkTestUtils.h"
#include "Network/Socket/SocketUtils.h"
#include "Model/Room/Types/RoomTypes.h"
#include "Packets/Draw/DrawPacket.h"
#include "Handler/Utils/PacketUtils.h"
#include "Network/Packet/TCPPacketHeader.h"

bool SendDrawUndoTest(
	SOCKET socket,
	PlayerId targetPlayerId)
{
	constexpr uint32 color =
		0xFF0000FF;

	constexpr uint16 brushSize =
		10;

	constexpr DrawPacket::StrokeFlags beginEndFlags =
		static_cast<DrawPacket::StrokeFlags>(
			static_cast<uint8>(
				DrawPacket::StrokeFlags::Begin) |
			static_cast<uint8>(
				DrawPacket::StrokeFlags::End));


	/*------------------------
			Stroke 100
	--------------------------*/
	{
		const std::vector<DrawPacket::DrawPoint> points =
		{
			{ 100, 100 },
			{ 200, 200 }
		};

		if (SendDrawStrokeChunkRequest(
			socket,
			targetPlayerId,
			100,
			0,
			beginEndFlags,
			color,
			brushSize,
			points) == false)
		{
			return false;
		}
	}


	/*------------------------
			Stroke 101
	--------------------------*/
	{
		const std::vector<DrawPacket::DrawPoint> points =
		{
			{ 300, 300 },
			{ 400, 400 }
		};

		if (SendDrawStrokeChunkRequest(
			socket,
			targetPlayerId,
			101,
			0,
			beginEndFlags,
			color,
			brushSize,
			points) == false)
		{
			return false;
		}
	}


	/*------------------------
			Stroke 102
	--------------------------*/
	{
		const std::vector<DrawPacket::DrawPoint> points =
		{
			{ 500, 500 },
			{ 600, 600 }
		};

		if (SendDrawStrokeChunkRequest(
			socket,
			targetPlayerId,
			102,
			0,
			beginEndFlags,
			color,
			brushSize,
			points) == false)
		{
			return false;
		}
	}


	/*------------------------
			 Undo x 4
	--------------------------*/
	for (int32 i = 0; i < 4; ++i)
	{
		if (SendDrawUndoRequest(
			socket,
			targetPlayerId) == false)
		{
			return false;
		}
	}

	std::cout
		<< "[Draw Undo Test] Sent"
		<< std::endl;

	return true;
}