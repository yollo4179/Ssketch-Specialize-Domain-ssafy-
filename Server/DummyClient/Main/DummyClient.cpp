#include "pch.h"

#include <iostream>
#include <limits>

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
		<< " / PlayerId: "
		<< context.GetPlayerId()
		<< std::endl;
	/*-----------------------------
		Host Authority Capability
-----------------------------*/

	if (SendProtocolCapabilityTest(
		socket) == false)
	{
		std::cout
			<< "Protocol Capability Request Send Failed"
			<< std::endl;

		::shutdown(socket, SD_BOTH);
		::closesocket(socket);

		if (recvThread.joinable())
			recvThread.join();

		SocketUtils::Clear();

		return 1;
	}
	/*-----------------------------
			Test Mode
	-----------------------------*/

	int32 mode = 0;

	std::cout
		<< std::endl
		<< "1. Host" << std::endl
		<< "2. Guest" << std::endl
		<< "> ";

	std::cin >> mode;

	// 뒤의 std::cin.get()을 위해 개행 제거
	std::cin.ignore(
		std::numeric_limits<std::streamsize>::max(),
		'\n'
	);

	/*-----------------------------
				Host
	-----------------------------*/

	if (mode == 1)
	{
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

			return 10;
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

			return 20;
		}

		std::cout
			<< "Room Create Test Success"
			<< " / RoomId: "
			<< context.GetRoomId()
			<< std::endl;

		std::cout
			<< std::endl
			<< "Guest를 실행해서 RoomId "
			<< context.GetRoomId()
			<< " 에 입장시킨 뒤 Enter를 누르세요."
			<< std::endl;

		std::cin.get();
		/*-----------------------------
		Game Start
-----------------------------*/

		if (SendGameStartTest(
			socket) == false)
		{
			std::cout
				<< "Game Start Request Send Failed"
				<< std::endl;

			return 1;
		}

		std::cout
			<< "Game Start 요청 완료."
			<< std::endl;
		/*-----------------------------
				Draw Test
		-----------------------------*/

		/*
		 * 일단 자기 자신의 Canvas에 그림을 그리는 테스트.
		 *
		 * Drawer = Host
		 * Target = Host
		 *
		 * 서버는 Host 자신을 제외하고 Guest에게
		 * S2CDrawStrokeChunkNotification을 보냅니다.
		 */
		/*if (SendDrawUndoTest(
			socket,
			context.GetPlayerId()) == false)
		{
			std::cout
				<< "[Draw Undo Test] Failed"
				<< std::endl;
		}*/
	}

	/*-----------------------------
				Guest
	-----------------------------*/

	else if (mode == 2)
	{
		/*-----------------------------
				Room Find By Code
		-----------------------------*/

		uint32 roomCode = InvalidRoomCode;

		std::cout
			<< "Room Code: ";

		std::cin >> roomCode;

		if (SendRoomFindByCodeRequest(
			socket,
			roomCode) == false)
		{
			std::cout
				<< "Room Find By Code Request Send Failed"
				<< std::endl;

			return 1;
		}

		if (context.WaitRoomFindByCode() == false)
		{
			std::cout
				<< "Room Find By Code Failed"
				<< std::endl;

			return 1;
		}

		const RoomId roomId =
			context.GetRoomId();

		std::cout
			<< "Room Find By Code Success"
			<< " / RoomCode: "
			<< roomCode
			<< " / RoomId: "
			<< roomId
			<< std::endl;

		/*-----------------------------
				Password
		-----------------------------*/

		std::string password;

		std::cout
			<< "Password: ";

		std::cin >> password;

		std::cin.ignore(
			std::numeric_limits<std::streamsize>::max(),
			'\n'
		);

		/*-----------------------------
				Room Join
		-----------------------------*/

		if (SendRoomJoinRequest(
			socket,
			roomId,
			password) == false)
		{
			std::cout
				<< "Room Join Request Send Failed"
				<< std::endl;

			::shutdown(socket, SD_BOTH);
			::closesocket(socket);

			if (recvThread.joinable())
				recvThread.join();

			SocketUtils::Clear();

			return 1;
		}

		if (context.WaitRoomJoin() == false)
		{
			std::cout
				<< "Room Join Failed"
				<< std::endl;

			::shutdown(socket, SD_BOTH);
			::closesocket(socket);

			if (recvThread.joinable())
				recvThread.join();

			SocketUtils::Clear();

			return 1;
		}

		std::cout
			<< "Room Join Test Success"
			<< " / RoomId: "
			<< context.GetRoomId()
			<< std::endl;

		/*-----------------------------
				Game Ready
		-----------------------------*/

		if (SendGameReadyTest(
			socket,
			true) == false)
		{
			std::cout
				<< "Game Ready Send Failed"
				<< std::endl;

			return 1;
		}

		std::cout
			<< "Guest Ready 완료. Host GameStart 대기..."
			<< std::endl;

		std::cout
			<< std::endl
			<< "Host가 Draw 패킷을 보낼 때까지 대기합니다."
			<< std::endl;
	}
	else
	{
		std::cout
			<< "Invalid Mode"
			<< std::endl;

		::shutdown(socket, SD_BOTH);
		::closesocket(socket);

		if (recvThread.joinable())
			recvThread.join();

		SocketUtils::Clear();

		return 1;
	}

	/*-----------------------------
			Heartbeat / Wait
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