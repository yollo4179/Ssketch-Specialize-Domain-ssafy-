#include "CorePch.h"

#include "Model/Room/Types/RoomTypes.h"
#include "Network/Packet/TCPPacketHeader.h"
#include "Network/Socket/SocketUtils.h"
#include "Packets/Chat/ChatPacket.h"
#include "Packets/Connect/ConnectPacket.h"
#include "Packets/PacketIdentifier.h"
#include "Packets/PacketResultCode.h"
#include "Packets/Room/RoomPacket.h"
#include "Test/ObjectInteractionPacketTest.h"
#include "Test/RoomChatE2ETest.h"

#include <cstring>
#include <string>

namespace
{
	constexpr uint16 ServerPort = 10'000;
	constexpr DWORD ReceiveTimeoutMilliseconds = 5'000;

	// 테스트 도중 어느 경로로 종료되더라도 소켓이 닫히도록 소유권을 관리합니다.
	struct SocketHandle
	{
		SOCKET Value = INVALID_SOCKET;

		~SocketHandle()
		{
			Close();
		}

		void Close()
		{
			if (Value != INVALID_SOCKET)
			{
				::closesocket(Value);
				Value = INVALID_SOCKET;
			}
		}
	};

	std::string ToUtf8(const std::u8string& value)
	{
		return {
			reinterpret_cast<const char*>(value.data()),
			value.size() };
	}

	bool SendAll(SOCKET socket, const BYTE* bytes, std::size_t size)
	{
		std::size_t sentBytes = 0;
		while (sentBytes < size)
		{
			const int result = ::send(
				socket,
				reinterpret_cast<const char*>(bytes + sentBytes),
				static_cast<int>(size - sentBytes),
				0);
			if (result <= 0)
				return false;

			sentBytes += static_cast<std::size_t>(result);
		}
		return true;
	}

	bool ReceiveAll(SOCKET socket, BYTE* bytes, std::size_t size)
	{
		std::size_t receivedBytes = 0;
		while (receivedBytes < size)
		{
			const int result = ::recv(
				socket,
				reinterpret_cast<char*>(bytes + receivedBytes),
				static_cast<int>(size - receivedBytes),
				0);
			if (result <= 0)
				return false;

			receivedBytes += static_cast<std::size_t>(result);
		}
		return true;
	}

	bool ReceivePacket(SOCKET socket, std::vector<BYTE>& packet)
	{
		// TCP 스트림에서 4바이트 헤더를 먼저 읽고 header.size만큼 본문을 이어서 읽습니다.
		TCPPacketHeader header{};
		if (ReceiveAll(
			socket,
			reinterpret_cast<BYTE*>(&header),
			sizeof(header)) == false)
		{
			return false;
		}

		if (header.size < sizeof(header))
			return false;

		packet.resize(header.size);
		std::memcpy(packet.data(), &header, sizeof(header));
		return ReceiveAll(
			socket,
			packet.data() + sizeof(header),
			packet.size() - sizeof(header));
	}

	bool ReceiveExpected(
		SOCKET socket,
		PacketIdentifier identifier,
		std::vector<BYTE>& packet)
	{
		if (ReceivePacket(socket, packet) == false)
			return false;

		TCPPacketHeader header{};
		std::memcpy(&header, packet.data(), sizeof(header));
		if (header.packetId != static_cast<uint16>(identifier))
		{
			std::cerr
				<< "Unexpected packet. expected="
				<< static_cast<uint16>(identifier)
				<< " actual=" << header.packetId << '\n';
			return false;
		}
		return true;
	}

	SOCKET Connect()
	{
		// 수신 실패 시 테스트가 무한 대기하지 않도록 소켓에 5초 타임아웃을 둡니다.
		SOCKET socket = SocketUtils::CreateSocket();
		if (socket == INVALID_SOCKET)
			return INVALID_SOCKET;

		::setsockopt(
			socket,
			SOL_SOCKET,
			SO_RCVTIMEO,
			reinterpret_cast<const char*>(&ReceiveTimeoutMilliseconds),
			sizeof(ReceiveTimeoutMilliseconds));

		sockaddr_in address{};
		address.sin_family = AF_INET;
		address.sin_port = ::htons(ServerPort);
		::inet_pton(AF_INET, "127.0.0.1", &address.sin_addr);

		if (::connect(
			socket,
			reinterpret_cast<sockaddr*>(&address),
			sizeof(address)) == SOCKET_ERROR)
		{
			::closesocket(socket);
			return INVALID_SOCKET;
		}
		return socket;
	}

	template <typename Prefix>
	std::vector<BYTE> MakeVariablePacket(
		Prefix prefix,
		PacketIdentifier identifier,
		std::string_view payload)
	{
		// 가변 길이 패킷은 Prefix 바로 뒤에 UTF-8 payload를 붙이는 공통 규격을 사용합니다.
		const std::size_t packetSize = sizeof(prefix) + payload.size();
		prefix.Header.size = static_cast<uint16>(packetSize);
		prefix.Header.packetId = static_cast<uint16>(identifier);

		std::vector<BYTE> packet(packetSize);
		std::memcpy(packet.data(), &prefix, sizeof(prefix));
		std::memcpy(
			packet.data() + sizeof(prefix),
			payload.data(),
			payload.size());
		return packet;
	}

	bool Login(SOCKET socket, std::string_view nickname, PlayerId& playerId)
	{
		// 각 소켓을 서로 다른 플레이어 세션으로 만들기 위해 별도 닉네임으로 로그인합니다.
		ConnectPacket::C2SConnectRequestPrefix request{};
		request.NicknameByteLength = static_cast<uint8>(nickname.size());
		const auto packet = MakeVariablePacket(
			request,
			PacketIdentifier::C2SConnectRequest,
			nickname);
		if (SendAll(socket, packet.data(), packet.size()) == false)
			return false;

		std::vector<BYTE> responseBytes;
		if (ReceiveExpected(
			socket,
			PacketIdentifier::S2CConnectResponse,
			responseBytes) == false ||
			responseBytes.size() != sizeof(ConnectPacket::S2CConnectResponsePacket))
		{
			return false;
		}

		ConnectPacket::S2CConnectResponsePacket response{};
		std::memcpy(&response, responseBytes.data(), sizeof(response));
		playerId = response.PlayerIdentifier;
		return response.Result == PacketResultCode::Success &&
			playerId != InvalidPlayerId;
	}

	bool CreateRoom(SOCKET socket, RoomId& roomId)
	{
		// 첫 번째 클라이언트가 공개 방을 생성하고 응답에서 테스트 대상 roomId를 얻습니다.
		const std::string title = ToUtf8(u8"채팅검증방");
		RoomPacket::C2SRoomCreateRequestPrefix request{};
		request.MaximumPlayers = 4;
		request.GameModeIdentifier = 0;
		request.IsPrivateRoom = 0;
		request.RoomTitleByteLength = static_cast<uint8>(title.size());
		request.PasswordByteLength = 0;

		const auto packet = MakeVariablePacket(
			request,
			PacketIdentifier::C2SRoomCreateRequest,
			title);
		if (SendAll(socket, packet.data(), packet.size()) == false)
			return false;

		std::vector<BYTE> responseBytes;
		if (ReceiveExpected(
			socket,
			PacketIdentifier::S2CRoomCreateResponse,
			responseBytes) == false ||
			responseBytes.size() != sizeof(RoomPacket::S2CRoomCreateResponsePacket))
		{
			return false;
		}

		RoomPacket::S2CRoomCreateResponsePacket response{};
		std::memcpy(&response, responseBytes.data(), sizeof(response));
		roomId = response.RoomIdentifier;
		return response.Result == PacketResultCode::Success &&
			roomId != InvalidRoomId;
	}

	bool JoinRoom(SOCKET socket, RoomId roomId)
	{
		// 두 번째 클라이언트는 첫 번째 클라이언트가 생성한 정확한 roomId로 참가합니다.
		RoomPacket::C2SRoomJoinRequestPrefix request{};
		request.RoomIdentifier = roomId;
		request.PasswordByteLength = 0;
		const auto packet = MakeVariablePacket(
			request,
			PacketIdentifier::C2SRoomJoinRequest,
			{});
		if (SendAll(socket, packet.data(), packet.size()) == false)
			return false;

		std::vector<BYTE> responseBytes;
		if (ReceiveExpected(
			socket,
			PacketIdentifier::S2CRoomJoinResponse,
			responseBytes) == false ||
			responseBytes.size() < sizeof(RoomPacket::S2CRoomJoinResponsePrefix))
		{
			return false;
		}

		RoomPacket::S2CRoomJoinResponsePrefix response{};
		std::memcpy(&response, responseBytes.data(), sizeof(response));
		return response.Result == PacketResultCode::Success &&
			response.RoomIdentifier == roomId;
	}

	bool SetReady(SOCKET socket, bool isReady)
	{
		RoomPacket::C2SGameReadyRequestPacket request{};
		request.Header.size = sizeof(request);
		request.Header.packetId = static_cast<uint16>(
			PacketIdentifier::C2SGameReadyRequest);
		request.IsReady = isReady ? 1 : 0;
		return SendAll(
			socket,
			reinterpret_cast<const BYTE*>(&request),
			sizeof(request));
	}

	bool VerifyReadyResponse(SOCKET socket, bool expectedReady)
	{
		std::vector<BYTE> packet;
		if (ReceiveExpected(
			socket,
			PacketIdentifier::S2CGameReadyResponse,
			packet) == false ||
			packet.size() != sizeof(RoomPacket::S2CGameReadyResponsePacket))
		{
			return false;
		}

		RoomPacket::S2CGameReadyResponsePacket response{};
		std::memcpy(&response, packet.data(), sizeof(response));
		return response.Result == PacketResultCode::Success &&
			response.IsReady == (expectedReady ? 1 : 0);
	}

	bool VerifyReadyNotification(
		SOCKET socket,
		PlayerId expectedPlayerId,
		bool expectedReady)
	{
		std::vector<BYTE> packet;
		if (ReceiveExpected(
			socket,
			PacketIdentifier::S2CGameReadyNotification,
			packet) == false ||
			packet.size() != sizeof(RoomPacket::BroadGameReadyNotificationPacket))
		{
			return false;
		}

		RoomPacket::BroadGameReadyNotificationPacket notification{};
		std::memcpy(&notification, packet.data(), sizeof(notification));
		return notification.PlayerIdentifier == expectedPlayerId &&
			notification.IsReady == (expectedReady ? 1 : 0);
	}

	bool SendChat(SOCKET socket, std::string_view content)
	{
		// 입력 문자열의 UTF-8 바이트 길이를 Prefix에 넣고 Room 채널로 전송합니다.
		ChatPacket::C2SChatReqPrefix request{};
		request.Channel = ChatChannel::Room;
		request.MessageLength = static_cast<uint16>(content.size());
		const auto packet = MakeVariablePacket(
			request,
			PacketIdentifier::C2SChatRequest,
			content);
		return SendAll(socket, packet.data(), packet.size());
	}

	bool VerifyChat(
		SOCKET socket,
		PlayerId expectedSender,
		std::string_view expectedContent)
	{
		// S2C_CHAT_NTF의 발신자, 채널, 길이, 본문이 전송값과 모두 같은지 확인합니다.
		std::vector<BYTE> packet;
		if (ReceiveExpected(
			socket,
			PacketIdentifier::S2CChatNotification,
			packet) == false ||
			packet.size() < sizeof(ChatPacket::S2CChatNtfPrefix))
		{
			return false;
		}

		ChatPacket::S2CChatNtfPrefix prefix{};
		std::memcpy(&prefix, packet.data(), sizeof(prefix));
		const std::string_view content(
			reinterpret_cast<const char*>(packet.data() + sizeof(prefix)),
			packet.size() - sizeof(prefix));
		return prefix.SenderPlayerId == expectedSender &&
			prefix.Channel == ChatChannel::Room &&
			prefix.MessageLength == content.size() &&
			content == expectedContent;
	}

	bool FindChatRoom(SOCKET socket, RoomId& roomId)
	{
		// 실행 중인 다른 테스트 창이 만든 채팅검증방을 방 목록에서 찾습니다.
		RoomPacket::C2SRoomListRequestPacket request{};
		request.Header.size = sizeof(request);
		request.Header.packetId = static_cast<uint16>(
			PacketIdentifier::C2SRoomListRequest);
		if (SendAll(
			socket,
			reinterpret_cast<const BYTE*>(&request),
			sizeof(request)) == false)
		{
			return false;
		}

		std::vector<BYTE> packet;
		if (ReceiveExpected(
			socket,
			PacketIdentifier::S2CRoomListResponse,
			packet) == false ||
			packet.size() < sizeof(RoomPacket::S2CRoomListResponsePrefix))
		{
			return false;
		}

		RoomPacket::S2CRoomListResponsePrefix response{};
		std::memcpy(&response, packet.data(), sizeof(response));
		if (response.Result != PacketResultCode::Success)
			return false;

		const std::string targetTitle = ToUtf8(u8"채팅검증방");
		std::size_t offset = sizeof(response);
		for (uint16 index = 0; index < response.RoomCount; ++index)
		{
			if (offset + sizeof(RoomPacket::RoomSummaryPrefix) > packet.size())
				return false;

			RoomPacket::RoomSummaryPrefix summary{};
			std::memcpy(&summary, packet.data() + offset, sizeof(summary));
			offset += sizeof(summary);

			if (offset + summary.RoomTitleByteLength + sizeof(uint8) > packet.size())
				return false;
			const std::string_view title(
				reinterpret_cast<const char*>(packet.data() + offset),
				summary.RoomTitleByteLength);
			offset += summary.RoomTitleByteLength;

			const uint8 hostNicknameLength = packet[offset++];
			if (offset + hostNicknameLength > packet.size())
				return false;

			if (title == targetTitle &&
				summary.State == RoomState::Waiting &&
				summary.PlayerCount < summary.MaximumPlayers)
			{
				roomId = summary.RoomIdentifier;
				return true;
			}

			offset += hostNicknameLength;
		}

		roomId = InvalidRoomId;
		return true;
	}

	void ReceiveChatLoop(SOCKET socket, std::atomic_bool& running)
	{
		// 각 콘솔 창은 자신의 소켓에서 브로드캐스트 알림을 독립적으로 수신합니다.
		while (running)
		{
			std::vector<BYTE> packet;
			if (ReceivePacket(socket, packet) == false)
				break;

			TCPPacketHeader header{};
			std::memcpy(&header, packet.data(), sizeof(header));
			if (header.packetId != static_cast<uint16>(
				PacketIdentifier::S2CChatNotification))
			{
				continue;
			}

			if (packet.size() < sizeof(ChatPacket::S2CChatNtfPrefix))
				continue;

			ChatPacket::S2CChatNtfPrefix prefix{};
			std::memcpy(&prefix, packet.data(), sizeof(prefix));
			const std::string_view content(
				reinterpret_cast<const char*>(packet.data() + sizeof(prefix)),
				packet.size() - sizeof(prefix));
			if (prefix.Channel != ChatChannel::Room ||
				prefix.MessageLength != content.size())
			{
				continue;
			}

			std::cout
				<< "\n[CHAT][sender=" << prefix.SenderPlayerId << "] "
				<< content << "\n> " << std::flush;
		}
	}

	int RunInteractiveClient()
	{
		SocketHandle client{ Connect() };
		if (client.Value == INVALID_SOCKET)
		{
			std::cerr << "[FAIL] 서버 연결 실패\n";
			return 1;
		}

		PlayerId playerId = InvalidPlayerId;
		const std::string nickname =
			"chat_tester_" + std::to_string(::GetCurrentProcessId());
		if (Login(client.Value, nickname, playerId) == false)
		{
			std::cerr << "[FAIL] 로그인 실패\n";
			return 1;
		}

		RoomId roomId = InvalidRoomId;
		if (FindChatRoom(client.Value, roomId) == false)
		{
			std::cerr << "[FAIL] 방 목록 조회 실패\n";
			return 1;
		}

		if (roomId == InvalidRoomId)
		{
			if (CreateRoom(client.Value, roomId) == false)
			{
				std::cerr << "[FAIL] 채팅검증방 생성 실패\n";
				return 1;
			}
			std::cout << "[ROOM] room_id=" << roomId << " 방을 생성했습니다.\n";
		}
		else
		{
			if (JoinRoom(client.Value, roomId) == false)
			{
				std::cerr << "[FAIL] 기존 채팅검증방 참가 실패\n";
				return 1;
			}
			std::cout << "[ROOM] room_id=" << roomId << " 방에 참가했습니다.\n";
		}

		// 초기 설정에 사용한 수신 타임아웃을 해제하고 전용 수신 스레드를 시작합니다.
		const DWORD noTimeout = 0;
		::setsockopt(
			client.Value,
			SOL_SOCKET,
			SO_RCVTIMEO,
			reinterpret_cast<const char*>(&noTimeout),
			sizeof(noTimeout));

		std::atomic_bool running = true;
		std::thread receiver(ReceiveChatLoop, client.Value, std::ref(running));

		std::cout << "메시지를 입력하세요. 종료하려면 /quit을 입력하세요.\n";
		bool succeeded = true;
		std::string message;
		while (succeeded)
		{
			std::cout << "> " << std::flush;
			if (!std::getline(std::cin, message) || message == "/quit")
				break;
			if (message.empty())
				continue;
			if (message.size() > ChatPacket::MaximumMessageBytes)
			{
				std::cerr << "[FAIL] 메시지는 UTF-8 기준 최대 512바이트입니다.\n";
				continue;
			}

			succeeded = SendChat(client.Value, message);
			if (succeeded == false)
				std::cerr << "[FAIL] 채팅 전송 실패\n";
		}

		running = false;
		::shutdown(client.Value, SD_BOTH);
		receiver.join();
		return succeeded ? 0 : 1;
	}

	RoomChatE2ETestContext CreateRoomChatE2ETestContext()
	{
		return {
			.Connect = Connect,
			.Login = Login,
			.CreateRoom = CreateRoom,
			.JoinRoom = JoinRoom,
			.ReceiveExpected = ReceiveExpected,
			.SetReady = SetReady,
			.VerifyReadyResponse = VerifyReadyResponse,
			.VerifyReadyNotification = VerifyReadyNotification,
			.SendChat = SendChat,
			.VerifyChat = VerifyChat
		};
	}

	int SelectRunMode()
	{
		std::cout
			<< "실행할 DummyClient2 Main을 선택하세요.\n"
			<< "  1. Interactive chat client\n"
			<< "  2. Room/chat E2E test\n"
			<< "  3. Object interaction packet test\n"
			<< "> " << std::flush;
		int selection = 0;
		if (!(std::cin >> selection))
			return 0;
		return selection;
	}
}

int main(int argc, char* argv[])
{
	::SetConsoleOutputCP(CP_UTF8);
	::SetConsoleCP(CP_UTF8);
	if (SocketUtils::Init() == false)
		return 1;

	int result = 1;
	if (argc == 1)
	{
		switch (SelectRunMode())
		{
		case 1: result = RunInteractiveClient(); break;
		case 2: result = RoomChatE2ETest::Execute(CreateRoomChatE2ETestContext()); break;
		case 3: result = ObjectInteractionPacketTest::Execute(); break;
		default:
			std::cerr << "[FAIL] 알 수 없는 Main 선택입니다.\n";
			break;
		}
	}
	else
	{
		const std::string_view argument = argv[1];
		if (argument == "--once" || argument == "--test=room-chat")
			result = RoomChatE2ETest::Execute(CreateRoomChatE2ETestContext());
		else if (argument == "--test=object-interaction")
			result = ObjectInteractionPacketTest::Execute();
		else if (argument == "--interactive")
			result = RunInteractiveClient();
		else
			std::cerr << "Usage: --interactive | --once | --test=room-chat | --test=object-interaction\n";
	}

	SocketUtils::Clear();
	return result;
}
