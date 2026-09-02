#include "pch.h"

#include "NetworkTest.h"

#include <iostream>
#include <array>

bool SessionManagerTest()
{
	constexpr int32 CLIENT_COUNT = 3;

	std::array<SOCKET, CLIENT_COUNT> sockets{};

	for (SOCKET& socket : sockets)
		socket = INVALID_SOCKET;

	/*-----------------------------
		Connect Clients
	-----------------------------*/

	for (int32 i = 0; i < CLIENT_COUNT; ++i)
	{
		if (ConnectTest(sockets[i]) == false)
		{
			std::cout
				<< "Client Connect Failed / Index : "
				<< i
				<< std::endl;

			for (SOCKET socket : sockets)
			{
				if (socket != INVALID_SOCKET)
					::closesocket(socket);
			}

			return false;
		}

		std::cout
			<< "Client Connected / Index : "
			<< i
			<< std::endl;

		::Sleep(100);
	}

	std::cout
		<< "All Clients Connected"
		<< std::endl;

	::Sleep(500);

	/*-----------------------------
		Disconnect Clients
	-----------------------------*/

	for (int32 i = 0; i < CLIENT_COUNT; ++i)
	{
		if (sockets[i] != INVALID_SOCKET)
		{
			::closesocket(sockets[i]);
			sockets[i] = INVALID_SOCKET;
		}

		std::cout
			<< "Client Disconnected / Index : "
			<< i
			<< std::endl;

		::Sleep(100);
	}

	std::cout
		<< "Session Manager Test Finished"
		<< std::endl;

	return true;
}