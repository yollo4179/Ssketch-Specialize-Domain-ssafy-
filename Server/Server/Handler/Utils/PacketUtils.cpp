#include "pch.h"

#include "Handler/Utils/PacketUtils.h"

void PacketUtils::SetHeader(
	TCPPacketHeader& header,
	PacketIdentifier identifier,
	std::size_t packetSize)
{
	header.size = static_cast<uint16>(packetSize);
	header.packetId = static_cast<uint16>(identifier);
}

void PacketUtils::SendBytes(
	ClientSession& session,
	const std::vector<BYTE>& bytes)
{
	if (bytes.empty())
		return;

	auto sendBuffer =
		std::make_shared<SendBuffer>(static_cast<uint32>(bytes.size()));
	std::memcpy(sendBuffer->Data(), bytes.data(), bytes.size());
	session.Send(sendBuffer);
}

void PacketUtils::Append(
	std::vector<BYTE>& bytes,
	std::string_view value)
{
	bytes.insert(bytes.end(), value.begin(), value.end());
}
