#pragma once

#include "Types.h"

#include "Packets/PacketTypes.h"

#include "Packets/AiVerdict/AiVerdictPacket.h"

class ClientSession;

// 2304 를 받아 검증하고 2305 로 방 전체에 중계합니다.
//
// **아직 팀 계약이 아닙니다** - 로컬 실험입니다. 설계는 클라이언트 쪽
// Client/Docs/Project/Dev/AiVerdictLocal/PACKET_DESIGN.md (커밋되지 않음)에 있습니다.
//
// 응답 패킷이 없습니다. 거절은 조용히 버리고, 받아들이면 2305 를 보냅니다
// (2300 과 같은 관례).
class AiVerdictHandler final
{
public:
	static bool HandleHostAiVerdictRequest(
		ClientSession& session,
		const AiVerdictPacket::C2SHostAiVerdictRequestPrefix& request,
		PacketBytes payload
	);

private:
	AiVerdictHandler() = delete;
};
