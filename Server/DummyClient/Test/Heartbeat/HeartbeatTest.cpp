	#include "pch.h"

	#include "Test/Connect/NetworkTestUtils.h"

	#include "Packets/Heartbeat/HeartbeatPacket.h"
	#include "Packets/PacketIdentifier.h"

	#include "Network/Packet/TCPPacketHeader.h"

	#include <iostream>


	namespace
	{
		bool RecvExact(
			SOCKET socket,
			char* buffer,
			int32 size)
		{
			int32 receivedBytes = 0;

			while (receivedBytes < size)
			{
				const int32 result =
					::recv(
						socket,
						buffer + receivedBytes,
						size - receivedBytes,
						0
					);

				if (result == SOCKET_ERROR)
				{
					std::cout
						<< "Recv Failed: "
						<< ::WSAGetLastError()
						<< std::endl;

					return false;
				}

				if (result == 0)
				{
					std::cout
						<< "Server Disconnected"
						<< std::endl;

					return false;
				}

				receivedBytes += result;
			}

			return true;
		}
	}


	void HeartbeatLoop(SOCKET socket)
	{
		while (true)
		{
			TCPPacketHeader header{};

			// 먼저 TCP Header 4바이트 수신
			if (RecvExact(
				socket,
				reinterpret_cast<char*>(&header),
				sizeof(header)) == false)
			{
				break;
			}

			if (header.size < sizeof(TCPPacketHeader))
			{
				std::cout
					<< "Invalid Packet Size"
					<< std::endl;

				break;
			}

			// Heartbeat Request인지 확인
			if (header.packetId ==
				static_cast<uint16>(
					PacketIdentifier::S2CHeartbeatRequestPacket))
			{
				HeartbeatPacket::
					C2SHeartbeatResponsePacket response{};

				response.Header.size =
					static_cast<uint16>(
						sizeof(response));

				response.Header.packetId =
					static_cast<uint16>(
						PacketIdentifier::C2SHeartbeatResponsePacket);

				if (SendAll(
					socket,
					reinterpret_cast<const char*>(
						&response),
					sizeof(response)) == false)
				{
					std::cout
						<< "Heartbeat Response Send Failed"
						<< std::endl;

					break;
				}

				std::cout
					<< "[Heartbeat] Request Received"
					<< " -> Response Sent"
					<< std::endl;

				continue;
			}

			// 지금 Heartbeat 테스트 단계에서는
			// 예상하지 않은 패킷이 들어오면 body를 소비해야 함.
			const int32 bodySize =
				static_cast<int32>(
					header.size -
					sizeof(TCPPacketHeader));

			if (bodySize > 0)
			{
				std::vector<char> body(bodySize);

				if (RecvExact(
					socket,
					body.data(),
					bodySize) == false)
				{
					break;
				}
			}

			std::cout
				<< "Unhandled PacketId: "
				<< header.packetId
				<< std::endl;
		}
	}