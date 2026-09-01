#pragma once

#include "Network/Packet/TCPPacketHeader.h"
#include "Packets/PacketResultCode.h"
#include "Types.h"

class ConnectPacket final
{
public:
	inline static constexpr uint8 MaximumNicknameBytes = 60;

#pragma pack(push, 1)
	// NicknameByteLength bytes of NicknameUtf8 follow this prefix.
	struct C2SConnectRequestPrefix
	{
		TCPPacketHeader Header;
		uint8 NicknameByteLength;
	};

	struct S2CConnectResponsePacket
	{
		TCPPacketHeader Header;
		PacketResultCode Result;
		uint64 PlayerIdentifier;
	};
#pragma pack(pop)

private:
	ConnectPacket() = delete;
};

static_assert(sizeof(ConnectPacket::C2SConnectRequestPrefix) == 5);
static_assert(sizeof(ConnectPacket::S2CConnectResponsePacket) == 14);
