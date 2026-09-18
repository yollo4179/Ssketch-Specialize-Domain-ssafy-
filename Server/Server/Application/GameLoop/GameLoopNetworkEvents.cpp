#include "pch.h"
#include "Application/GameLoop/GameLoopNetworkEvents.h"
#include "Network/Notifications/GameLoopBroadcaster.h"
#include "Network/Notifications/EvaluationBroadcaster.h"
#include "Application/HostAuthority/HostAuthorityRoomLifecycle.h"
#include "Network/Notifications/HostAuthorityBroadcaster.h"
#include "Model/Room/Room.h"
#include "Session/ClientSession.h"
#include "Session/SessionManager.h"

namespace
{
template<class... Visitors> struct Overloaded : Visitors...
{
    using Visitors::operator()...;
};
template<class... Visitors> Overloaded(Visitors...) -> Overloaded<Visitors...>;
}

GameLoopNetworkEvents::GameLoopNetworkEvents(std::weak_ptr<Room> room, SessionManager& sessions)
    : _room(std::move(room)), _sessions(sessions)
{
}

void GameLoopNetworkEvents::Publish(const GameLoopEvent& event)
{
    const auto room = _room.lock();
    if (!room)
        return;

    // Exhaustive visitor: adding a domain event requires an explicit transport mapping.
    std::visit(Overloaded{
        [&](const GameLoopStarted& e) {
            GameLoopBroadcaster::BroadcastGameLoopStart(_sessions, *room, e.State);
        },
        [&](const GameRoundStarted& e) {
            GameLoopBroadcaster::BroadcastGameRoundStart(_sessions, *room, e.State);
        },
        [&](const GameRoundEnded& e) {
            GameLoopBroadcaster::BroadcastGameRoundEnd(_sessions, *room, e.State);
        },
        [&](const GamePhaseStarted& e) {
            GameLoopBroadcaster::BroadcastGamePhaseStart(_sessions, *room, e.State);
        },
        [&](const NightItemsGranted& e) {
            for (const auto& grant : e.Grants)
                GameLoopBroadcaster::BroadcastNightItemGranted(_sessions, *room, grant);
        },
        [&](const GamePhaseEnded& e) {
            GameLoopBroadcaster::BroadcastGamePhaseEnd(_sessions, *room, e.State, e.Reason);
        },
        [&](const GameLoopEnded& e) {
            GameLoopBroadcaster::BroadcastGameLoopEnd(_sessions, *room, e.State, e.Reason);
        },
        [&](const GamePhaseTransitionStarted& e) {
            GameLoopBroadcaster::BroadcastGamePhaseTransition(_sessions, *room, e.State,
                e.TransitionId, e.NextPhase, e.Step);
        },
        [&](const GamePhaseTransitionReady& e) {
            GameLoopBroadcaster::BroadcastGamePhaseTransitionReady(_sessions, *room, e.State,
                e.TransitionId, e.PlayerIdentifier, e.ReadyPlayerCount);
        },
        [&](const EvaluationRoundFinalized& e) {
            EvaluationBroadcaster::BroadcastEvaluationResult(_sessions, *room, e.Result);
        },
        [&](const MatchCompleted& e) {
            const auto host = _sessions.FindByPlayerId(room->GetHostPlayerId());
            if (host && host->IsConnected())
                HostAuthorityRoomLifecycle::HandleMatchCompleted(*host, room, e.EndedInfo);
        },
        [&](const MatchRankingPublished& e) {
            EvaluationBroadcaster::BroadcastMatchRanking(_sessions, *room, e.Result);
        },
        [&](const ArtworkOwnershipPublished& e) {
            HostAuthorityBroadcaster::BroadcastArtworkOwnership(_sessions, *room, e);
        }
    }, event);
}
