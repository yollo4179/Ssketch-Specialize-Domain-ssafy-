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