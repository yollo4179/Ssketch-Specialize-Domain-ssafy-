#include "pch.h"

#include "Handler/GameLoop/GameLoopHandler.h"
#include "Model/Player/Player.h"
#include "Model/Room/Room.h"
#include "Model/Room/Managers/RoomManager.h"
#include "Session/ClientSession.h"

namespace
{
std::shared_ptr<Room> GetCurrentRoom(ClientSession& session)
{
	const auto player = session.GetPlayer();
	if (player == nullptr || player->GetNowRoomId() == InvalidRoomId)
		return nullptr;
	return RoomManager::GetInstance()->FindRoom(player->GetNowRoomId());
}
}

bool GameLoopHandler::HandleTransitionReady(
	ClientSession& session,
	const GameLoopPacket::C2SGamePhaseTransitionReadyRequestPacket& packet)
{
	const auto room = GetCurrentRoom(session);
	const auto player = session.GetPlayer();
	if (room == nullptr || player == nullptr)
		return false;

    if (packet.IsReady > 1)
        return false;
    return room->PushJob([room, playerId = player->GetPlayerId(), packet]() {
        room->AcceptGameLoopTransitionReady(playerId, packet.GameLoopId,
            packet.TransitionId, packet.Revision, packet.IsReady != 0);
    });
}
