#pragma once

#include "Types.h"

#include "Packets/AiVerdict/AiVerdictPacket.h"

#include <string>
#include <vector>

class Room;
class SessionManager;

// 서버 안에서 판정 한 건을 들고 다니는 형태입니다. 와이어 구조체와 달리 문자열을
// 소유합니다.
struct AiVerdictRecord
{
	PlayerId TargetPlayerIdentifier = InvalidPlayerId;
	uint8 Score = 0;
	bool Matched = false;
	AiVerdictPacket::JudgeSource Source = AiVerdictPacket::JudgeSource::Unknown;
	std::string Comment;
	std::string Seen;
};

// 2305 를 만들고 방에 보냅니다.
//
// 만드는 것(Build)과 보내는 것(Broadcast)을 나눈 이유는 EvaluationBroadcaster 와 같습니다 -
// 바이트 배치를 세션 없이 테스트로 못박을 수 있어야 합니다
// (Server/Tests/PacketNotificationTests.cpp). 그 골든 바이트는 클라이언트 쪽
// AiVerdictPacketTests.cs 의 기대값과 **같아야 합니다.**
class AiVerdictBroadcaster final
{
public:
	// 상한을 넘거나 비어 있으면 빈 벡터를 돌려줍니다 - 부르는 쪽이 보내지 않습니다.
	static std::vector<BYTE> BuildVerdict(
		uint32 gameLoopId,
		uint8 currentRound,
		uint32 revision,
		const std::vector<AiVerdictRecord>& verdicts
	);

	static void BroadcastVerdict(
		SessionManager& sessionManager,
		const Room& room,
		uint32 gameLoopId,
		uint8 currentRound,
		uint32 revision,
		const std::vector<AiVerdictRecord>& verdicts
	);

private:
	AiVerdictBroadcaster() = delete;
};
