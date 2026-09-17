#pragma once

#include "Network/Buffer/SendBuffer.h"
#include "Network/Packet/TCPPacketHeader.h"
#include "Packets/PacketIdentifier.h"
#include "Session/ClientSession.h"
#include "Types.h"

#include <cstddef>
#include <cstring>
#include <string_view>
#include <type_traits>
#include <vector>

class PacketUtils final
{
public:
	template <typename Header>
	static void SetHeader(
		Header& header,
		PacketIdentifier identifier,
		std::size_t packetSize)
	{
		header.size = static_cast<uint16>(packetSize);
		header.packetId = static_cast<uint16>(identifier);
		// v3 8B header의 sequence는 호출자가 정합니다. zero-initialized notification은
		// 0을 유지하고, request/response는 handler가 요청 sequence를 명시적으로 반향합니다.
	}

	static void SendBytes(
		ClientSession& session,
		const std::vector<BYTE>& bytes);

	template <typename Packet>
	static void SendFixed(
		ClientSession& session,
		PacketIdentifier identifier,
		Packet packet)
	{
		static_assert(std::is_trivially_copyable_v<Packet>);

		SetHeader(packet.Header, identifier, sizeof(Packet));
		auto sendBuffer =
			std::make_shared<SendBuffer>(static_cast<uint32>(sizeof(Packet)));
		std::memcpy(sendBuffer->Data(), &packet, sizeof(Packet));
		session.Send(sendBuffer);
	}

	template <typename Value>
	requires std::is_trivially_copyable_v<Value>
	static void Append(std::vector<BYTE>& bytes, const Value& value)
	{
		const std::size_t offset = bytes.size();
		bytes.resize(offset + sizeof(Value));
		std::memcpy(bytes.data() + offset, &value, sizeof(Value));
	}

	static void Append(
		std::vector<BYTE>& bytes,
		std::string_view value);

private:
	PacketUtils() = delete;
};
