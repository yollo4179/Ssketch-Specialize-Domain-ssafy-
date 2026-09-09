#include "CorePch.h"

#include "Test/RoomChatE2ETest.h"

#include <iostream>

namespace
{
	struct SocketHandle
	{
		SOCKET Value = INVALID_SOCKET;

		~SocketHandle()
		{
			if (Value != INVALID_SOCKET)
				::closesocket(Value);
		}
	};
}

int RoomChatE2ETest::Execute(const RoomChatE2ETestContext& context)
{
	SocketHandle first{ context.Connect() };
	SocketHandle second{ context.Connect() };
	if (first.Value == INVALID_SOCKET || second.Value == INVALID_SOCKET)
	{
		std::cerr << "[FAIL] 서버 연결 실패\n";
		return 1;
	}

	PlayerId firstPlayerId = InvalidPlayerId;
	PlayerId secondPlayerId = InvalidPlayerId;
	RoomId roomId = InvalidRoomId;
	bool passed = context.Login(first.Value, "chat_tester_1", firstPlayerId) &&
		context.Login(second.Value, "chat_tester_2", secondPlayerId) &&
		context.CreateRoom(first.Value, roomId) &&
		context.JoinRoom(second.Value, roomId);

	std::vector<BYTE> joinNotification;
	passed = passed && context.ReceiveExpected(
		first.Value,
		PacketIdentifier::S2CRoomJoinNotification,
		joinNotification);
	passed = passed && context.SetReady(second.Value, true) &&
		context.VerifyReadyResponse(second.Value, true) &&
		context.VerifyReadyNotification(first.Value, secondPlayerId, true);

	const std::string message = "same room chat test";
	passed = passed && context.SendChat(first.Value, message) &&
		context.VerifyChat(first.Value, firstPlayerId, message) &&
		context.VerifyChat(second.Value, firstPlayerId, message);

	if (passed)
	{
		std::cout << "[PASS] room_id=" << roomId
			<< " room/chat E2E completed.\n";
	}
	else
	{
		std::cerr << "[FAIL] same-room ready/chat verification failed.\n";
	}
	return passed ? 0 : 1;
}
