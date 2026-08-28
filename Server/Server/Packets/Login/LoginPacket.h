#pragma once

#include "../Common/PacketHeader.h"
#include "../Common/PacketResultCode.h"
#include "Types.h"

class LoginPacket final
{
public:
	inline static constexpr uint8 MaximumNicknameBytes = 60;

#pragma pack(push, 1)
	// NicknameByteLength bytes of NicknameUtf8 follow this prefix.
	struct C2SLoginRequestPrefix
	{
		PacketHeader Header;
		uint8 NicknameByteLength;
	};

	struct S2CLoginResponsePacket
	{
		PacketHeader Header;
		PacketResultCode Result;
		uint64 PlayerIdentifier;
	};
#pragma pack(pop)

private:
	LoginPacket() = delete;
};

static_assert(sizeof(LoginPacket::C2SLoginRequestPrefix) == 9);
static_assert(sizeof(LoginPacket::S2CLoginResponsePacket) == 18);
