#include "pch.h"

#include "Packets/HostAuthority/HostAuthorityPacket.h"
#include "Packets/PacketIdentifier.h"

#include "Test/Connect/NetworkTestUtils.h"

#include <iostream>

bool SendProtocolCapabilityTest(
	SOCKET socket)
{
	HostAuthorityPacket::
		C2SProtocolCapabilityRequestPacket
		request{};

	request.Header.size =
		static_cast<uint16>(
			sizeof(request));

	request.Header.packetId =
		static_cast<uint16>(
			PacketIdentifier::
			C2SProtocolCapabilityRequest);

	request.RequestedProtocolVersion =
		HostAuthorityPacket::ProtocolVersion;

	request.RequestedSchemaVersion =
		HostAuthorityPacket::SchemaVersion;

	request.RequestedSchemaHash =
		HostAuthorityPacket::SchemaHash;

	if (SendAll(
		socket,
		reinterpret_cast<const char*>(
			&request),
		sizeof(request)) == false)
	{
		std::cout
			<< "[Capability] Send Failed"
			<< std::endl;

		return false;
	}

	std::cout
		<< "[Capability] Sent"
		<< std::endl;

	return true;
}