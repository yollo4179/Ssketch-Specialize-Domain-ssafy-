#pragma once

#include "Types.h"

#include "Network/Packet/TCPPacketHeader.h"
#include "Model/Room/Types/RoomTypes.h"
#include "Packets/Evaluation/EvaluationPacket.h"

// ---------------------------------------------------------------------------
// AI 판정 브로드캐스트 - 2304 / 2305
//
// **아직 팀 계약이 아닙니다.** 설계 근거는 저장소에 올리지 않는 클라이언트 쪽 로컬 문서
// Client/Docs/Project/Dev/AiVerdictLocal/PACKET_DESIGN.md 에 있습니다. 받아들여지면
// 그 배치표를 PACKET_SPEC.md 로 옮기고 확정해야 합니다.
//
// 왜 필요한가: AI 판정 점수가 순위에 들어가는데 클라이언트마다 따로 판정을 부르면
// 같은 그림에 다른 점수가 나와 순위가 사람마다 갈립니다. 호스트가 한 번만 판정하고
// 서버가 검증해 방 전체에 같은 값을 뿌립니다. 2400/2401(오브젝트 spawn)과 같은 모양입니다.
//
// 서버는 AI 를 직접 호출하지 않습니다 - 점수를 만드는 것은 Unity 호스트이고, 서버는
// 검증과 중계만 합니다.
// ---------------------------------------------------------------------------

class AiVerdictPacket final
{
public:
	// 평가 목록과 같은 상한입니다.
	static constexpr uint8 MaximumVerdictCount = EvaluationPacket::MaximumEvaluationCount;

	static constexpr uint16 MaximumCommentByteLength =
		EvaluationPacket::MaximumCommentByteLength;

	// "AI 가 본 것" 은 화면 한 줄이면 충분합니다.
	static constexpr uint16 MaximumSeenByteLength = 60;

	static constexpr uint8 MaximumScore = 10;

	// 정의된 flags 비트. 이외의 비트가 서 있으면 거부합니다 - 뜻을 모르는 값을 받아
	// 두면 나중에 비트를 추가할 때 옛 클라이언트가 조용히 오동작합니다.
	static constexpr uint8 FlagMatched = 0x01;
	static constexpr uint8 KnownFlags = FlagMatched;

	// 점수를 낸 판정기 종류. 화면이 "진짜 AI 판정인가, 대체 채점인가" 를 구분합니다.
	enum class JudgeSource : uint8
	{
		Unknown = 0,
		Gms = 1,
		Mock = 2,
		Coverage = 3,
		OnDevice = 4,
	};

	static constexpr uint8 MaximumJudgeSource = static_cast<uint8>(JudgeSource::OnDevice);

#pragma pack(push,1)

	struct C2SHostAiVerdictRequestPrefix
	{
		TCPPacketHeader Header;

		uint32 GameLoopId;

		uint8 CurrentRound;
		uint8 VerdictCount;
	};

	struct S2CAiVerdictNotificationPrefix
	{
		TCPPacketHeader Header;

		uint32 GameLoopId;

		uint8 CurrentRound;
		uint8 VerdictCount;

		// 갱신마다 증가합니다. 받는 쪽은 낮은 값을 버립니다 - 없으면 늦게 도착한 옛
		// 값이 새 값을 덮어씁니다.
		uint32 Revision;
	};

	// 2304 와 2305 가 같은 항목 구조를 씁니다.
	struct AiVerdictEntryPrefix
	{
		PlayerId TargetPlayerIdentifier;    // 그림을 그린 사람

		uint8 Score;                        // 0~10, 0.5점 단위 (10 = 5점)
		uint8 Flags;                        // bit0 matched
		uint8 JudgeSourceValue;             // JudgeSource
		uint8 Reserved;                     // 0 이어야 함

		uint16 CommentByteLength;           // 0~120
		uint16 SeenByteLength;              // 0~60
	};

#pragma pack(pop)

private:
	AiVerdictPacket() = delete;
};

// 클라이언트(AiVerdictMessages.cs)와 바이트가 어긋나면 여기서 먼저 멈춥니다.
static_assert(sizeof(AiVerdictPacket::C2SHostAiVerdictRequestPrefix) == 10);
static_assert(sizeof(AiVerdictPacket::S2CAiVerdictNotificationPrefix) == 14);
static_assert(sizeof(AiVerdictPacket::AiVerdictEntryPrefix) == 16);
