#include "pch.h"

#include "NetworkTest.h"
#include "NetworkTestUtils.h"

#include "Packets/Connect/ConnectPacket.h"
#include "Packets/PacketIdentifier.h"

#include <cstring>
#include <iostream>
#include <string>
#include <vector>


bool SendConnectRequest(SOCKET socket)
{
	if (socket == INVALID_SOCKET)
		return false;

	const std::string nickname =
		"아아아";

	const uint32 packetSize =
		static_cast<uint32>(
			sizeof(
				ConnectPacket::C2SConnectRequestPrefix
				)
			+ nickname.size()
			);

	std::vector<char> packet(packetSize);

	auto* request =
		reinterpret_cast<
		ConnectPacket::C2SConnectRequestPrefix*
		>(packet.data());

	request->Header.size =
		static_cast<uint16>(
			packetSize
			);

	request->Header.packetId =
		static_cast<uint16>(
			PacketIdentifier::C2SConnectRequest
			);

	request->NicknameByteLength =
		static_cast<uint8>(
			nickname.size()
			);

	std::memcpy(
		packet.data()
		+ sizeof(
			ConnectPacket::C2SConnectRequestPrefix
			),
		nickname.data(),
		nickname.size()
	);

	std::cout
		<< "[Connect Request]"
		<< " Nickname : "
		<< nickname
		<< " / PacketSize : "
		<< packetSize
		<< std::endl;

	if (SendAll(
		socket,
		packet.data(),
		static_cast<int32>(
			packet.size()
			)
	) == false)
	{
		std::cout
			<< "Connect Request Send Failed"
			<< std::endl;

		return false;
	}

	return true;
}