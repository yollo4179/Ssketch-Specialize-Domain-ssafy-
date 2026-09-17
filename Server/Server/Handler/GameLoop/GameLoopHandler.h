#pragma once

#include "Packets/InGame/GameLoop/GameLoopPacket.h"

class ClientSession;

class GameLoopHandler final
{
public:
	static bool HandleTransitionReady(
		ClientSession& session,
		const GameLoopPacket::C2SGamePhaseTransitionReadyRequestPacket& packet);

private:
	GameLoopHandler() = delete;
};
