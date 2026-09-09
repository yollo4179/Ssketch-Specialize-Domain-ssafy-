#pragma once

#include "Network/Packet/TCPPacketHeader.h"
#include "Model/Room/Types/RoomTypes.h"
#include "Model/Voice/VoiceTypes.h"
#include "Packets/PacketResultCode.h"
#include "Types.h"

class VoicePacket final
{
public:
	static constexpr uint16 MaximumIssuerBytes = 128;
	static constexpr uint16 MaximumRealmBytes = 128;
	static constexpr uint16 MaximumUriBytes = 512;
	static constexpr uint16 MaximumTokenBytes = 2048;

#pragma pack(push, 1)
	struct C2SVoiceTokenReqPrefix
	{
		TCPPacketHeader Header;
		uint32 RequestId;
		VoiceTokenAction Action;
		uint32 RequestedExpirationSec;
		uint16 IssuerLength;
		uint16 TargetUserUriLength;
		uint16 ChannelUriLength;
		uint16 FromUserUriLength;
		uint16 RealmLength;
	};

	struct S2CVoiceTokenResPrefix
	{
		TCPPacketHeader Header;
		PacketResultCode Result;
		uint32 RequestId;
		VoiceTokenAction Action;
		uint64 ExpiresAtUnixSec;
		uint16 TokenLength;
	};

	struct S2CVoiceIdentityNtfPrefix
	{
		TCPPacketHeader Header;
		PlayerId PlayerIdentifier;
		uint16 VivoxUserUriLength;
	};

	struct C2SVoiceMemberListReqPacket
	{
		TCPPacketHeader Header;
	};

	struct S2CVoiceMemberListResPrefix
	{
		TCPPacketHeader Header;
		PacketResultCode Result;
		uint8 MemberCount;
	};

	struct VoiceMemberSummaryPrefix
	{
		PlayerId PlayerIdentifier;
		uint16 VivoxUserUriLength;
	};
#pragma pack(pop)

private:
	VoicePacket() = delete;
};

static_assert(sizeof(VoicePacket::C2SVoiceTokenReqPrefix) == 23);
static_assert(sizeof(VoicePacket::S2CVoiceTokenResPrefix) == 21);
static_assert(sizeof(VoicePacket::S2CVoiceIdentityNtfPrefix) == 14);
static_assert(sizeof(VoicePacket::C2SVoiceMemberListReqPacket) == 4);
static_assert(sizeof(VoicePacket::S2CVoiceMemberListResPrefix) == 7);
static_assert(sizeof(VoicePacket::VoiceMemberSummaryPrefix) == 10);
