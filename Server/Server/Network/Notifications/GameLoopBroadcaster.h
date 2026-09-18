#pragma once
#include "Model/Room/Types/GameLoopTypes.h"
#include "Packets/InGame/GameLoop/GameLoopPacket.h"
#include "Packets/PacketIdentifier.h"
#include <cstddef>
class Room;
class SessionManager;

class GameLoopBroadcaster final
{
public:
    static GameLoopPacket::S2CNightItemGrantedNotificationPacket BuildNightItemGranted(const NightItemGrant& grant);
    static void BroadcastNightItemGranted(SessionManager&, const Room&, const NightItemGrant&);
    static GameLoopPacket::S2CGameLoopStartNotificationPacket BuildGameLoopStart(const GameLoopState& state);
    static GameLoopPacket::S2CGameLoopEndNotificationPacket BuildGameLoopEnd(const GameLoopState& state, GameLoopEndReason reason);
    static GameLoopPacket::S2CGameRoundStartNotificationPacket BuildGameRoundStart(const GameLoopState& state);
    static GameLoopPacket::S2CGameRoundEndNotificationPacket BuildGameRoundEnd(const GameLoopState& state);
    static GameLoopPacket::S2CGamePhaseStartNotificationPacket BuildGamePhaseStart(const GameLoopState& state);
    static GameLoopPacket::S2CGamePhaseEndNotificationPacket BuildGamePhaseEnd(const GameLoopState& state, GameLoopPhaseEndReason reason);
    static GameLoopPacket::S2CGamePhaseTransitionNotificationPacket BuildGamePhaseTransition(const GameLoopState& state, uint32 transitionId, GameLoopPhase nextPhase, GameLoopTransitionStep step);
    static GameLoopPacket::S2CGamePhaseTransitionReadyNotificationPacket BuildGamePhaseTransitionReady(const GameLoopState& state, uint32 transitionId, PlayerId playerId, uint8 readyCount);

	static void BroadcastGameLoopStart(SessionManager&, const Room&, const GameLoopState&);
	static void BroadcastGameLoopEnd(SessionManager&, const Room&, const GameLoopState&, GameLoopEndReason);
	static void BroadcastGameRoundStart(SessionManager&, const Room&, const GameLoopState&);
	static void BroadcastGameRoundEnd(SessionManager&, const Room&, const GameLoopState&);
	static void BroadcastGamePhaseStart(SessionManager&, const Room&, const GameLoopState&);
	static void BroadcastGamePhaseEnd(SessionManager&, const Room&, const GameLoopState&, GameLoopPhaseEndReason);
	static void BroadcastGamePhaseTransition(SessionManager&, const Room&, const GameLoopState&, uint32, GameLoopPhase, GameLoopTransitionStep);
	static void BroadcastGamePhaseTransitionReady(SessionManager&, const Room&, const GameLoopState&, uint32, PlayerId, uint8);

private:
    static void BroadcastFixed(SessionManager&, const Room&, PacketIdentifier, const void*, std::size_t);
    GameLoopBroadcaster() = delete;
};
