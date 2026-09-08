
#include "NetworkTest.h"
#include "Test/Connect/NetworkTestUtils.h"

#include "Packets/Room/RoomPacket.h"
#include "Packets/PacketIdentifier.h"
#include "Handler/Utils/PacketUtils.h"
#include "Network/Packet/TCPPacketHeader.h"
#include <iostream>

bool SendRoomJoinRequest(
	SOCKET socket,
	RoomId roomId,
	const std::string& password)
{
	if (roomId == InvalidRoomId)
		return false;

	if (password.size() >
		RoomPacket::MaximumPasswordBytes)
	{
		return false;
	}

	RoomPacket::C2SRoomJoinRequestPrefix packet{};

	packet.RoomIdentifier = roomId;

	packet.PasswordByteLength =
		static_cast<uint8>(password.size());

	std::vector<BYTE> bytes;

	bytes.reserve(
		sizeof(packet) +
		password.size()
	);

	PacketUtils::Append(
		bytes,
		packet
	);

	/*-----------------------------
			Password
	-----------------------------*/

	bytes.insert(
		bytes.end(),
		reinterpret_cast<const BYTE*>(
			password.data()),
		reinterpret_cast<const BYTE*>(
			password.data()) +
		password.size()
	);

	/*-----------------------------
			Header
	-----------------------------*/

	auto* prefix =
		reinterpret_cast<
		RoomPacket::C2SRoomJoinRequestPrefix*>(
			bytes.data());

	PacketUtils::SetHeader(
		prefix->Header,
		PacketIdentifier::C2SRoomJoinRequest,
		bytes.size()
	);

	std::cout
		<< "[Room Join Request]"
		<< " RoomId: "
		<< roomId
		<< " / PasswordBytes: "
		<< static_cast<uint32>(
			packet.PasswordByteLength)
		<< " / PacketSize: "
		<< bytes.size()
		<< std::endl;

	return SendAll(
		socket,
		reinterpret_cast<const char*>(
			bytes.data()),
		static_cast<int32>(
			bytes.size())
	);
}