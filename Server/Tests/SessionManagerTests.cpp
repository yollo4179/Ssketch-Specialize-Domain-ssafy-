#include "pch.h"
#include "Session/SessionManager.h"
#include "Session/ClientSession.h"
#include "Model/Player/PlayerManager.h"
#include "Network/Iocp/IocpCore.h"
#include "Network/UDP/UdpService.h"
#include <barrier>
#include <thread>

void Check(bool ok, const char* message);

void SessionManagerIndexTests()
{
    IocpCore iocp;
    SessionManager sessions;
    PlayerManager players;
    UdpService udp(iocp, sessions);
    auto create = [&]() { return std::make_shared<ClientSession>(sessions, players, udp); };

    auto first = create();
    auto second = create();
    Check(!first->BindPlayer(7), "unregistered session bound a player");
    const auto firstId = sessions.Add(first);
    const auto secondId = sessions.Add(second);
    Check(firstId && secondId && firstId != secondId && first->GetSessionId() == firstId,
        "session registration identity invalid");
    Check(sessions.Add(first) == 0 && sessions.GetSessionCount() == 2, "duplicate registration accepted");
    Check(!sessions.FindByPlayerId(0), "unbound session indexed as player zero");
    Check(!first->BindPlayer(0), "invalid player bound");
    const PlayerId playerId = 0x100000007ULL;
    Check(first->BindPlayer(playerId), "player binding failed");
    Check(sessions.FindByPlayerId(playerId) == first && sessions.Find(firstId) == first,
        "session indices disagree");
    Check(!first->BindPlayer(8) && !second->BindPlayer(playerId), "duplicate identity accepted");
    Check(first->GetPlayerId() == playerId && second->GetPlayerId() == 0 &&
        !sessions.FindByPlayerId(8), "failed binding changed identity");

    sessions.Remove(firstId);
    Check(!sessions.Find(firstId) && !sessions.FindByPlayerId(playerId), "removal left stale index");
    Check(!first->BindPlayer(9), "removed session re-bound");
    Check(second->BindPlayer(playerId), "released player id could not bind to new session");
    sessions.Remove(firstId);
    Check(sessions.FindByPlayerId(playerId) == second, "old removal deleted new player's index");
    const std::weak_ptr<ClientSession> weak = second;
    second.reset();
    sessions.Remove(secondId);
    Check(weak.expired() && sessions.GetSessionSnapshot().empty(), "index retained removed session");

    // Exercise both possible lock acquisition orders for login/removal, with concurrent lookup.
    for (uint64 i = 0; i < 100; ++i)
    {
        auto session = create();
        const auto id = sessions.Add(session);
        const uint64 player = 1000 + i;
        std::barrier gate(3);
        std::thread bind([&]() { gate.arrive_and_wait(); (void)session->BindPlayer(player); });
        std::thread remove([&]() { gate.arrive_and_wait(); sessions.Remove(id); });
        gate.arrive_and_wait();
        const auto during = sessions.FindByPlayerId(player);
        bind.join();
        remove.join();
        Check(!during || during == session, "concurrent lookup returned another session");
        Check(!sessions.FindByPlayerId(player) && !sessions.Find(id), "login/removal race left stale index");
    }
    Check(sessions.GetSessionCount() == 0, "race tests retained sessions");
}
