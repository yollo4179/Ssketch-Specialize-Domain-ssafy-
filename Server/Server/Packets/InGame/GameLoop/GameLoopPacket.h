#pragma once

#include "Network/Packet/TCPPacketHeader.h"
#include "Model/Room/Types/GameLoopTypes.h"

class GameLoopPacket final
{
public:
#pragma pack(push, 1)
	struct S2CNightItemGrantedNotificationPacket
	{
		TCPPacketHeader Header;
		uint32 GameLoopId;
		uint8 Round;
		PlayerId PlayerIdentifier;
		uint32 ItemDefinitionId;
	};

	struct S2CGameLoopStartNotificationPacket
	{
		TCPPacketHeader Header;
		uint32 GameLoopId;
		uint32 Revision;
		uint8 TotalRounds;
		uint8 CurrentRound;
		GameLoopPhase Phase;
		uint32 PhaseStartServerTimeMs;
		uint32 PhaseEndServerTimeMs;
	};

	struct S2CGameLoopEndNotificationPacket
	{
		TCPPacketHeader Header;
		uint32 GameLoopId;
		uint32 Revision;
		GameLoopEndReason Reason;
		uint8 CompletedRounds;
		uint32 EndServerTimeMs;
	};

	struct S2CGameRoundStartNotificationPacket
	{
		TCPPacketHeader Header;
		uint32 GameLoopId;
		uint32 Revision;
		uint8 CurrentRound;
		uint8 TotalRounds;
		uint32 RoundStartServerTimeMs;
	};

	struct S2CGameRoundEndNotificationPacket
	{
		TCPPacketHeader Header;
		uint32 GameLoopId;
		uint32 Revision;
		uint8 EndedRound;
		uint8 TotalRounds;
		uint32 RoundEndServerTimeMs;
	};

	struct S2CGamePhaseStartNotificationPacket
	{
		TCPPacketHeader Header;
		uint32 GameLoopId;
		uint32 Revision;
		uint8 CurrentRound;
		GameLoopPhase Phase;
		uint32 PhaseStartServerTimeMs;
		uint32 PhaseEndServerTimeMs;
	};

	struct S2CGamePhaseEndNotificationPacket
	{
		TCPPacketHeader Header;
		uint32 GameLoopId;
		uint32 Revision;
		uint8 CurrentRound;
		GameLoopPhase Phase;
		GameLoopPhaseEndReason Reason;
		uint32 PhaseEndServerTimeMs;
	};

	struct S2CGamePhaseTransitionNotificationPacket
	{
		TCPPacketHeader Header;
		uint32 GameLoopId;
		uint32 Revision;
		uint8 CurrentRound;
		GameLoopPhase EndingPhase;
		GameLoopPhase NextPhase;
		GameLoopTransitionStep Step;
		uint32 TransitionId;
	};

	struct C2SGamePhaseTransitionReadyRequestPacket
	{
		TCPPacketHeader Header;
		uint32 GameLoopId;
		uint32 TransitionId;
		uint32 Revision;
		uint8 IsReady;
	};

	struct S2CGamePhaseTransitionReadyNotificationPacket
	{
		TCPPacketHeader Header;
		uint32 GameLoopId;
		uint32 Revision;
		uint32 TransitionId;
		PlayerId PlayerIdentifier;
		uint8 ReadyPlayerCount;
	};
#pragma pack(pop)

private:
	GameLoopPacket() = delete;
};

static_assert(sizeof(GameLoopPacket::S2CGameLoopStartNotificationPacket) == 23);
static_assert(sizeof(GameLoopPacket::S2CNightItemGrantedNotificationPacket) == 21);
static_assert(sizeof(GameLoopPacket::S2CGameLoopEndNotificationPacket) == 18);
static_assert(sizeof(GameLoopPacket::S2CGameRoundStartNotificationPacket) == 18);
static_assert(sizeof(GameLoopPacket::S2CGameRoundEndNotificationPacket) == 18);
static_assert(sizeof(GameLoopPacket::S2CGamePhaseStartNotificationPacket) == 22);
static_assert(sizeof(GameLoopPacket::S2CGamePhaseEndNotificationPacket) == 19);
static_assert(sizeof(GameLoopPacket::S2CGamePhaseTransitionNotificationPacket) == 20);
static_assert(sizeof(GameLoopPacket::C2SGamePhaseTransitionReadyRequestPacket) == 17);
static_assert(sizeof(GameLoopPacket::S2CGamePhaseTransitionReadyNotificationPacket) == 25);
