#include "pch.h"

#include "Network/ClientReceiver.h"

#include "Handler/ClientPacketHandler.h"

#include "Network/Packet/TCPPacketHeader.h"

#include "Test/ClientTestContext.h"

#include <array>
#include <cstring>
#include <iostream>
#include <vector>


void ClientReceiver::Run(
	SOCKET socket,
	ClientTestContext& context)
{
	std::array<char, 4096> recvBuffer{};

	std::vector<char> pendingBuffer;
	pendingBuffer.reserve(8192);

	bool running = true;

	while (running)
	{
		const int32 recvBytes =
			::recv(
				socket,
				recvBuffer.data(),
				static_cast<int32>(
					recvBuffer.size()),
				0);

		if (recvBytes == SOCKET_ERROR)
		{
			std::cout
				<< "Recv Failed: "
				<< ::WSAGetLastError()
				<< std::endl;

			break;
		}

		if (recvBytes == 0)
		{
			std::cout
				<< "Server Disconnected"
				<< std::endl;

			break;
		}

		/*-----------------------------
			Append
		-----------------------------*/

		pendingBuffer.insert(
			pendingBuffer.end(),
			recvBuffer.data(),
			recvBuffer.data() + recvBytes);

		/*-----------------------------
			Packet Framing
		-----------------------------*/

		uint32 offset = 0;

		while (true)
		{
			const uint32 remainSize =
				static_cast<uint32>(
					pendingBuffer.size())
				- offset;

			if (remainSize <
				sizeof(TCPPacketHeader))
			{
				break;
			}

			TCPPacketHeader header{};

			std::memcpy(
				&header,
				pendingBuffer.data() + offset,
				sizeof(header));

			if (header.size <
				sizeof(TCPPacketHeader))
			{
				std::cout
					<< "Invalid Packet Size"
					<< std::endl;

				running = false;
				break;
			}

			if (header.size > 4096)
			{
				std::cout
					<< "Packet Too Large: "
					<< header.size
					<< std::endl;

				running = false;
				break;
			}

			if (remainSize <
				header.size)
			{
				break;
			}

			ClientPacketHandler::Dispatch(
				socket,
				context,
				pendingBuffer.data() + offset,
				header.size);

			offset +=
				header.size;
		}

		/*-----------------------------
			Consumed Data 제거
		-----------------------------*/

		if (offset > 0)
		{
			pendingBuffer.erase(
				pendingBuffer.begin(),
				pendingBuffer.begin() + offset);
		}
	}

	/*-----------------------------
			Disconnected
	-----------------------------*/

	context.SetDisconnected();
}