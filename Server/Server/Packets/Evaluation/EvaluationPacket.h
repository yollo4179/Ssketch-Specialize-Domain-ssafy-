#pragma once

#include "Types.h"

#include "Network/Packet/TCPPacketHeader.h"
#include "Model/Room/Types/RoomTypes.h"
#include "Model/Draw/DrawingTypes.h"

class EvaluationPacket final
{
public:
	static constexpr uint8 MaximumEvaluationCount = MaxRoomPlayerCount;

	static constexpr uint16 MaximumCommentByteLength = 120;

#pragma pack(push,1)
	struct S2CMatchRankingNotificationPrefix
	{
		TCPPacketHeader Header;
		uint32 GameLoopId;
		uint8 Status; // 1 awaiting deathmatch, 2 deathmatch, 3 final
		uint8 EntryCount;
		uint8 DeathmatchPlayerCount;
	};
	struct MatchRankingEntryRecord
	{
		PlayerId PlayerIdentifier;
		float TotalScore;
		uint8 Rank;
	};
	struct C2SDeathmatchResultRequestPrefix
	{
		TCPPacketHeader Header;
		uint32 GameLoopId;
		uint8 PlayerCount; // payload: PlayerId array, first place first
	};

	struct EvaluationEntryPrefix
	{
		ArtworkId ArtworkIdentifier;

		uint8 Score;

		uint16 CommentByteLength;
	};

	struct C2SEvaluationSubmitRequestPrefix
	{
		TCPPacketHeader Header;

		uint32 GameLoopId;

		uint8 CurrentRound;
		uint8 EvaluationCount;
	};

	struct S2CEvaluationResultNotificationPrefix
	{
		TCPPacketHeader Header;

		uint32 GameLoopId;

		uint8 CurrentRound;

		uint8 ArtworkResultCount;
	};

	struct ArtworkEvaluationResultPrefix
	{
		ArtworkId ArtworkIdentifier;

		float AverageScore;

		uint8 CommentCount;
	};

	struct CommentPrefix
	{
		uint16 CommentByteLength;
	};


#pragma pack(pop)

private:
	EvaluationPacket() = delete;
};

static_assert(sizeof(EvaluationPacket::EvaluationEntryPrefix) == 11);
static_assert(sizeof(EvaluationPacket::C2SEvaluationSubmitRequestPrefix) == 10);
static_assert(sizeof(EvaluationPacket::S2CEvaluationResultNotificationPrefix) == 10);
static_assert(sizeof(EvaluationPacket::ArtworkEvaluationResultPrefix) == 13);
static_assert(sizeof(EvaluationPacket::CommentPrefix) == 2);
static_assert(sizeof(EvaluationPacket::S2CMatchRankingNotificationPrefix) == 11);
static_assert(sizeof(EvaluationPacket::MatchRankingEntryRecord) == 13);
static_assert(sizeof(EvaluationPacket::C2SDeathmatchResultRequestPrefix) == 9);
