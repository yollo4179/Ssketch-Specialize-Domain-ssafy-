#pragma once

#include "Model/Room/Services/GameLoop/GameLoopService.h"
#include "Packets/InGame/GameLoop/GameLoopPacket.h"
#include "Packets/PacketIdentifier.h"

#include <cstddef>

class ClientSession;
class Room;
class SessionManager;

class GameLoopHandler final
{
public:
	static bool HandleTransitionReady(
		ClientSession& session,
		const GameLoopPacket::C2SGamePhaseTransitionReadyRequestPacket& packet);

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
	GameLoopHandler() = delete;
};
