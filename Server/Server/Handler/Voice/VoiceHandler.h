#pragma once

#include "Packets/PacketTypes.h"
#include "Packets/Voice/VoicePacket.h"

class ClientSession;

class VoiceHandler final
{
public:
	static bool HandleTokenRequest(
		ClientSession& session,
		const VoicePacket::C2SVoiceTokenReqPrefix& packet,
		PacketBytes payload);

	static bool HandleMemberListRequest(
		ClientSession& session,
		const VoicePacket::C2SVoiceMemberListReqPacket& packet);

private:
	VoiceHandler() = delete;
};
