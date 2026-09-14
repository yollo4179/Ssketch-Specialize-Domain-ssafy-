#pragma once

#include "pch.h"

#include "Types.h"

#include "Network/Packet/TCPPacketHeader.h"
#include "Model/Room/Types/RoomTypes.h"

class EvaluationPacket final
{
public:
	static constexpr uint8 MaximumEvaluationCount = MaxRoomPlayerCount;

#pragma pack(push,1)

	struct EvaluationEntry
	{
		PlayerId TargetPlayerIdentifier;
		uint8 Score;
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
		TCPPacketHeader header;

		uint32 GameLoopId;
		uint8 CurrentRound;
		uint8 PlayerCount;
	};

#pragma pack(pop)

private:
	EvaluationPacket() = delete;
};