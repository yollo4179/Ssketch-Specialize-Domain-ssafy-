#include "pch.h"

#include <iostream>

#include "Network/ClientReceiver.h"
#include "Network/Socket/SocketUtils.h"

#include "NetworkTest.h"

#include "Test/ClientTestContext.h"


int main()
{
	::SetConsoleOutputCP(CP_UTF8);
	::SetConsoleCP(CP_UTF8);

	if (SocketUtils::Init() == false)
		return 1;

	SOCKET socket = INVALID_SOCKET;

	/*-----------------------------
			TCP Connect
	-----------------------------*/

	if (ConnectTest(socket) == false)
	{
		SocketUtils::Clear();
		return 1;
	}

	ClientTestContext context;

	/*-----------------------------
			Recv Thread
	-----------------------------*/

	std::thread recvThread(
		[&socket, &context]()
		{
			ClientReceiver::Run(
				socket,
				context
			);
		}
	);

	/*-----------------------------
			Connect Packet
	-----------------------------*/

	if (SendConnectRequest(socket) == false)
	{
		std::cout
			<< "Connect Request Send Failed"
			<< std::endl;

		::shutdown(socket, SD_BOTH);
		::closesocket(socket);

		if (recvThread.joinable())
			recvThread.join();

		SocketUtils::Clear();

		return 1;
	}

	/*-----------------------------
			Connect Response Wait
	-----------------------------*/

	if (context.WaitConnect() == false)
	{
		std::cout
			<< "Connect Failed"
			<< std::endl;

		::shutdown(socket, SD_BOTH);
		::closesocket(socket);

		if (recvThread.joinable())
			recvThread.join();

		SocketUtils::Clear();

		return 1;
	}

	std::cout
		<< "Connect Test Success"
		<< std::endl;

	/*-----------------------------
		Room Create
-----------------------------*/

	if (SendRoomCreateRequest(socket) == false)
	{
		std::cout
			<< "Room Create Request Send Failed"
			<< std::endl;

		::shutdown(socket, SD_BOTH);
		::closesocket(socket);

		if (recvThread.joinable())
			recvThread.join();

		SocketUtils::Clear();

		return 1;
	}

	if (context.WaitRoomCreate() == false)
	{
		std::cout
			<< "Room Create Failed"
			<< std::endl;

		::shutdown(socket, SD_BOTH);
		::closesocket(socket);

		if (recvThread.joinable())
			recvThread.join();

		SocketUtils::Clear();

		return 1;
	}

	std::cout
		<< "Room Create Test Success"
		<< " / RoomId: "
		<< context.GetRoomId()
		<< std::endl;

	/*-----------------------------
		Room List
-----------------------------*/

	if (SendRoomListRequest(socket) == false)
	{
		std::cout
			<< "Room List Request Send Failed"
			<< std::endl;

		::shutdown(socket, SD_BOTH);
		::closesocket(socket);

		if (recvThread.joinable())
			recvThread.join();

		SocketUtils::Clear();

		return 20;
	}

	if (context.WaitRoomList() == false)
	{
		std::cout
			<< "Room List Test Failed"
			<< std::endl;


		std::cin.get();
		::shutdown(socket, SD_BOTH);
		::closesocket(socket);

		if (recvThread.joinable())
			recvThread.join();

		SocketUtils::Clear();

		return 10;
	}

	std::cout
		<< "Room List Test Success"
		<< std::endl;
	/*-----------------------------
			Heartbeat Test
	-----------------------------*/

	std::cout
		<< "Heartbeat Running..."
		<< std::endl;

	std::cout
		<< "Press Enter To Exit..."
		<< std::endl;

	std::cin.get();

	/*-----------------------------
			Shutdown
	-----------------------------*/

	::shutdown(
		socket,
		SD_BOTH
	);

	::closesocket(socket);

	socket = INVALID_SOCKET;

	if (recvThread.joinable())
		recvThread.join();

	SocketUtils::Clear();

	return 0;
}