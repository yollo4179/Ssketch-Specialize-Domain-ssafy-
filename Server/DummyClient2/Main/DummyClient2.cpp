#include "CorePch.h"

#include "Model/Room/RoomTypes.h"
#include "Network/Packet/TCPPacketHeader.h"
#include "Network/Socket/SocketUtils.h"
#include "Packets/Chat/ChatPacket.h"
#include "Packets/Connect/ConnectPacket.h"
#include "Packets/PacketIdentifier.h"
#include "Packets/PacketResultCode.h"
#include "Packets/Room/RoomPacket.h"

#include <cstring>
#include <string>

namespace
{
	constexpr uint16 ServerPort = 10'000;
	constexpr DWORD ReceiveTimeoutMilliseconds = 5'000;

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
		ConnectPacket::C2SConnectRequestPrefix request{};
		request.NicknameByteLength = static_cast<uint8>(nickname.size());
		const auto packet = MakeVariablePacket(
			request,
			PacketIdentifier::C2SConnectRequestPacket,
			nickname);
		if (SendAll(socket, packet.data(), packet.size()) == false)
			return false;

		std::vector<BYTE> responseBytes;
		if (ReceiveExpected(
			socket,
			PacketIdentifier::S2CConnectResponsePacket,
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

	bool SendChat(SOCKET socket, std::string_view content)
	{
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
}

int main()
{
	::SetConsoleOutputCP(CP_UTF8);
	if (SocketUtils::Init() == false)
		return 1;

	SocketHandle first{ Connect() };
	SocketHandle second{ Connect() };
	if (first.Value == INVALID_SOCKET || second.Value == INVALID_SOCKET)
	{
		std::cerr << "[FAIL] 서버 연결 실패\n";
		first.Close();
		second.Close();
		SocketUtils::Clear();
		return 1;
	}

	PlayerId firstPlayerId = InvalidPlayerId;
	PlayerId secondPlayerId = InvalidPlayerId;
	RoomId roomId = InvalidRoomId;
	const std::string message = ToUtf8(u8"같은 방 채팅 검증 메시지");

	bool passed = Login(first.Value, "chat_tester_1", firstPlayerId) &&
		Login(second.Value, "chat_tester_2", secondPlayerId) &&
		CreateRoom(first.Value, roomId) &&
		JoinRoom(second.Value, roomId);

	// 두 번째 참가자의 입장 알림을 첫 번째 클라이언트에서 소비합니다.
	std::vector<BYTE> joinNotification;
	passed = passed && ReceiveExpected(
		first.Value,
		PacketIdentifier::S2CRoomJoinNotification,
		joinNotification);

	passed = passed && SendChat(first.Value, message) &&
		VerifyChat(first.Value, firstPlayerId, message) &&
		VerifyChat(second.Value, firstPlayerId, message);

	if (passed)
	{
		std::cout
			<< "[PASS] room_id=" << roomId
			<< " 같은 방의 두 클라이언트가 채팅을 수신했습니다.\n";
	}
	else
	{
		std::cerr << "[FAIL] 같은 방 채팅 검증에 실패했습니다.\n";
	}

	first.Close();
	second.Close();
	SocketUtils::Clear();
	return passed ? 0 : 1;
}
