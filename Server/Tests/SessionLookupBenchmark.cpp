#include "pch.h"
#include "Session/SessionManager.h"
#include "Session/ClientSession.h"
#include "Model/Player/PlayerManager.h"
#include "Network/Iocp/IocpCore.h"
#include "Network/UDP/UdpService.h"
#include <algorithm>
#include <chrono>
#include <iomanip>
#include <iostream>
#include <random>

// Mirror the former lookup algorithm using the same sessions, identity reads,
// map insertion order and lock type as the current implementation.
void SessionLookupBenchmark()
{
    using Clock = std::chrono::steady_clock;
    uint64 checksum = 0;
    std::cout << "sessions,kind,queries_per_repeat,scan_ns,index_ns,speedup,reduction_percent\n";
    for (const int count : {4, 40, 100, 200, 1000})
    {
        IocpCore iocp;
        SessionManager sessions;
        PlayerManager players;
        UdpService udp(iocp, sessions);
        std::unordered_map<uint64, ClientSessionRef> legacy;
        std::mutex legacyMutex;
        for (int i = 1; i <= count; ++i)
        {
            auto session = std::make_shared<ClientSession>(sessions, players, udp);
            const auto id = sessions.Add(session);
            session->BindPlayer(0x100000000ULL + i);
            legacy.emplace(id, session);
        }
        auto scan = [&](uint64 player) -> ClientSessionRef {
            std::lock_guard<std::mutex> lock(legacyMutex);
            for (const auto& [id, session] : legacy)
                if (session && session->GetPlayerId() == player) return session;
            return nullptr;
        };
        for (const bool miss : {false, true})
        {
            std::vector<uint64> queries;
            const int repeats = (std::max)(20, 20000 / count);
            for (int r = 0; r < repeats; ++r)
                for (int i = 1; i <= count; ++i)
                    queries.push_back(0x100000000ULL + i + (miss ? count : 0));
            std::mt19937 rng(20260918);
            std::shuffle(queries.begin(), queries.end(), rng);
            auto measure = [&](auto&& lookup) {
                const auto start = Clock::now();
                uint64 sum = 0;
                for (const auto player : queries)
                {
                    const auto result = lookup(player);
                    sum += result ? result->GetSessionId() : 1;
                }
                const auto elapsed = Clock::now() - start;
                checksum += sum;
                return std::chrono::duration<double, std::nano>(elapsed).count() / queries.size();
            };
            auto indexed = [&](uint64 player) { return sessions.FindByPlayerId(player); };
            measure(scan);
            measure(indexed);
            std::vector<double> before, after;
            for (int r = 0; r < 7; ++r)
            {
                if (r % 2 == 0) { before.push_back(measure(scan)); after.push_back(measure(indexed)); }
                else { after.push_back(measure(indexed)); before.push_back(measure(scan)); }
            }
            std::sort(before.begin(), before.end());
            std::sort(after.begin(), after.end());
            std::cout << count << ',' << (miss ? "miss" : "hit") << ',' << queries.size()
                << std::fixed << std::setprecision(2) << ',' << before[3] << ',' << after[3]
                << ',' << before[3] / after[3] << ',' << (1 - after[3] / before[3]) * 100 << '\n';
        }
    }
    std::cerr << "benchmark checksum=" << checksum << '\n';
}
