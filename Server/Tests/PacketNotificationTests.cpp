#include "pch.h"
#include "Network/Notifications/GameLoopBroadcaster.h"
#include "Network/Notifications/EvaluationBroadcaster.h"
#include "Network/Notifications/HostAuthorityBroadcaster.h"
#include "Network/Notifications/AiVerdictBroadcaster.h"
#include "Packets/Evaluation/EvaluationPacket.h"
#include <stdexcept>

void Check(bool ok, const char* message)
{
    if (!ok) throw std::runtime_error(message);
}

template<class Packet> void Golden(const Packet& packet, std::initializer_list<BYTE> expected)
{
    Check(sizeof(Packet) == expected.size(), "wire size changed");
    Check(std::memcmp(&packet, expected.begin(), expected.size()) == 0, "wire bytes changed");
}

void GameLoopWireFormat()
{
    GameLoopState state{};
    state.GameLoopId = 0x04030201;
    state.Revision = 0x08070605;
    state.TotalRounds = 5;
    state.CurrentRound = 2;
    state.Phase = GameLoopPhase::Night;
    state.PhaseStartServerTimeMs = 0x0c0b0a09;
    state.PhaseEndServerTimeMs = 0x100f0e0d;
    Golden(GameLoopBroadcaster::BuildNightItemGranted(
        {state.GameLoopId, 2, 0x0807060504030201ULL, 11}),
        {21,0,0x98,0x08, 1,2,3,4, 2, 1,2,3,4,5,6,7,8, 11,0,0,0});
    Check(GameLoopBroadcaster::BuildNightItemGranted({1,1,1,1}).ItemDefinitionId == 1,
        "item one must be valid");
    // Fixed bytes pin packet IDs, field order/width, enum values, and little-endian encoding.
    Golden(GameLoopBroadcaster::BuildGameLoopStart(state),
        {23,0,0x54,0x0b, 1,2,3,4, 5,6,7,8, 5,2,1, 9,10,11,12, 13,14,15,16});
    Golden(GameLoopBroadcaster::BuildGameLoopEnd(state, GameLoopEndReason::HostLeft),
        {18,0,0x55,0x0b, 1,2,3,4, 5,6,7,8, 1,2, 13,14,15,16});
    Golden(GameLoopBroadcaster::BuildGameRoundStart(state),
        {18,0,0x56,0x0b, 1,2,3,4, 5,6,7,8, 2,5, 9,10,11,12});
    Golden(GameLoopBroadcaster::BuildGameRoundEnd(state),
        {18,0,0x57,0x0b, 1,2,3,4, 5,6,7,8, 2,5, 13,14,15,16});
    Golden(GameLoopBroadcaster::BuildGamePhaseStart(state),
        {22,0,0x58,0x0b, 1,2,3,4, 5,6,7,8, 2,1, 9,10,11,12, 13,14,15,16});
    Golden(GameLoopBroadcaster::BuildGamePhaseEnd(state, GameLoopPhaseEndReason::MatchAborted),
        {19,0,0x59,0x0b, 1,2,3,4, 5,6,7,8, 2,1,3, 13,14,15,16});
    Golden(GameLoopBroadcaster::BuildGamePhaseTransition(state, 0x14131211,
        GameLoopPhase::Dawn, GameLoopTransitionStep::WaitingClients),
        {20,0,0x5a,0x0b, 1,2,3,4, 5,6,7,8, 2,1,2,5, 17,18,19,20});
    Golden(GameLoopBroadcaster::BuildGamePhaseTransitionReady(state, 0x14131211, 0x1c1b1a1918171615ULL, 3),
        {25,0,0x5c,0x0b, 1,2,3,4, 5,6,7,8, 17,18,19,20, 21,22,23,24,25,26,27,28, 3});
}

void EvaluationWireFormatAndLimits()
{
    RoundEvaluationResult result{};
    result.GameLoopId = 0x04030201;
    result.Round = 2;
    ArtworkEvaluationResult artwork{};
    artwork.ArtworkIdentifier = 0x0807060504030201ULL;
    artwork.AverageScore = 1.5f;
    artwork.Comments = {"", "OK", std::string(121, 'x')};
    result.ArtworkResults.push_back(artwork);
    const std::vector<BYTE> expected = {
        27,0,0xfd,0x08, 1,2,3,4, 2,1, // result prefix, ID 2301
        1,2,3,4,5,6,7,8, 0,0,0xc0,0x3f, 1, // artwork and IEEE float 1.5
        2,0,'O','K' // only a nonempty comment of at most 120 bytes
    };
    Check(EvaluationBroadcaster::BuildResult(result) == expected, "evaluation wire format/filter changed");
    result.ArtworkResults.front().Comments = {std::string(120, 'z')};
    const auto boundary = EvaluationBroadcaster::BuildResult(result);
    Check(boundary.size() == 145 && boundary[22] == 1 && boundary[23] == 120 && boundary[24] == 0,
        "120-byte comment rejected or prefix wrong");
    result.ArtworkResults.clear();
    const std::vector<BYTE> empty = {10,0,0xfd,0x08, 1,2,3,4, 2,0};
    Check(EvaluationBroadcaster::BuildResult(result) == empty, "empty evaluation round changed");
    result.ArtworkResults.resize(EvaluationPacket::MaximumEvaluationCount + 1);
    Check(EvaluationBroadcaster::BuildResult(result).empty(), "oversized result accepted");
}

void MatchRankingWireFormat()
{
    MatchRankingResult result{0x04030201, MatchRankingStatus::Final,
        {{0x0807060504030201ULL, 1.5f, 1}}, {}};
    const std::vector<BYTE> expected = {24,0,0xfe,0x08,1,2,3,4,3,1,0,
        1,2,3,4,5,6,7,8,0,0,0xc0,0x3f,1};
    Check(EvaluationBroadcaster::BuildMatchRanking(result) == expected, "ranking wire mismatch");
    result.Status = MatchRankingStatus::Deathmatch;
    result.Entries.push_back({9, 1.5f, 1});
    result.DeathmatchPlayers = {result.Entries[0].PlayerIdentifier, 9};
    const auto bytes = EvaluationBroadcaster::BuildMatchRanking(result);
    Check(bytes.size() == 53 && bytes[8] == 2 && bytes[9] == 2 && bytes[10] == 2,
        "deathmatch roster header mismatch");
    PlayerId last = 0;
    std::memcpy(&last, bytes.data() + bytes.size() - sizeof(last), sizeof(last));
    Check(last == 9, "deathmatch roster payload mismatch");
    EvaluationPacket::C2SDeathmatchResultRequestPrefix request{};
    request.Header.size = 25;
    request.Header.packetId = 2303;
    request.GameLoopId = 0x04030201;
    request.PlayerCount = 2;
    Golden(request, {25,0,0xff,0x08,1,2,3,4,2});
    result.Entries.resize(MaxRoomPlayerCount + 1);
    Check(EvaluationBroadcaster::BuildMatchRanking(result).empty(), "oversized ranking accepted");
}

void ArtworkOwnershipWireFormat()
{
    ArtworkOwnershipPublished event{7, 2, {{2, 2, 3, 1, 0}}};
    const auto bytes = HostAuthorityBroadcaster::BuildArtworkOwnership(event);
    Check(bytes.size() == 50 && bytes[2] == 0x6f && bytes[3] == 9 && bytes[8] == 2 && bytes[9] == 1,
        "ownership header wrong");
    HostAuthorityPacket::ArtworkOwnershipRecord record{};
    std::memcpy(&record, bytes.data() + 10, sizeof(record));
    Check(record.ArtworkIdentifier == 2 && record.OriginalOwner == 2 && record.CurrentOwner == 3 && record.Carrier == 1 && record.CurrentHouseOwner == 0,
        "owner and carrier wire fields conflated");
}

// 2305 의 바이트를 못박습니다. **이 기대값은 클라이언트 쪽
// Client/Assets/Game/Tests/Editor/AiVerdictPacketTests.cs 의
// Golden_AiVerdictNotification 과 같아야 합니다** - 한쪽만 고치면 왕복이 깨집니다.
// (아직 팀 계약이 아닌 로컬 실험입니다. PACKET_SPEC.md 확정은 역할 A 합의 후입니다.)
void AiVerdictWireFormat()
{
    std::vector<AiVerdictRecord> verdicts;

    AiVerdictRecord verdict{};
    verdict.TargetPlayerIdentifier = 100;
    verdict.Score = 8;
    verdict.Matched = true;
    verdict.Source = AiVerdictPacket::JudgeSource::Gms;
    verdict.Comment = "ok";
    verdict.Seen = "cat";
    verdicts.push_back(verdict);

    const std::vector<BYTE> expected{
        0x23,0x00, 0x01,0x09,               // size 35, id 2305
        0x01,0x00,0x00,0x00,                // gameLoopId 1
        0x01, 0x01,                         // round 1, count 1
        0x07,0x00,0x00,0x00,                // revision 7
        0x64,0x00,0x00,0x00,0x00,0x00,0x00,0x00, // targetPlayerId 100
        0x08, 0x01, 0x01, 0x00,             // score 8, flags matched, source gms, reserved
        0x02,0x00, 0x03,0x00,               // commentLength 2, seenLength 3
        0x6F,0x6B,                          // "ok"
        0x63,0x61,0x74                      // "cat"
    };

    Check(AiVerdictBroadcaster::BuildVerdict(1, 1, 7, verdicts) == expected,
        "ai verdict wire format changed");

    // 상한과 빈 목록은 만들지 않습니다 - 부르는 쪽이 보내지 않도록.
    Check(AiVerdictBroadcaster::BuildVerdict(1, 1, 7, {}).empty(),
        "empty ai verdict accepted");
    Check(AiVerdictBroadcaster::BuildVerdict(0, 1, 7, verdicts).empty(),
        "zero game loop accepted");
    Check(AiVerdictBroadcaster::BuildVerdict(1, 0, 7, verdicts).empty(),
        "zero round accepted");

    std::vector<AiVerdictRecord> tooMany(AiVerdictPacket::MaximumVerdictCount + 1, verdict);
    Check(AiVerdictBroadcaster::BuildVerdict(1, 1, 7, tooMany).empty(),
        "oversized ai verdict accepted");

    std::vector<AiVerdictRecord> badScore{ verdict };
    badScore[0].Score = AiVerdictPacket::MaximumScore + 1;
    Check(AiVerdictBroadcaster::BuildVerdict(1, 1, 7, badScore).empty(),
        "out of range ai score accepted");

    std::vector<AiVerdictRecord> longComment{ verdict };
    longComment[0].Comment =
        std::string(AiVerdictPacket::MaximumCommentByteLength + 1, 'x');
    Check(AiVerdictBroadcaster::BuildVerdict(1, 1, 7, longComment).empty(),
        "oversized comment accepted");
}

void SessionManagerIndexTests();
void SessionLookupBenchmark();

int main(int argc, char** argv)
{
    if (argc == 2 && std::string(argv[1]) == "--session-lookup-benchmark")
    {
        SessionLookupBenchmark();
        return 0;
    }
    try
    {
        SessionManagerIndexTests();
        std::cout << "PASS player-session index lifecycle, duplicate identity and concurrent removal\n";
        GameLoopWireFormat();
        ArtworkOwnershipWireFormat();
        std::cout << "PASS artwork ownership packet\n";
        MatchRankingWireFormat();
        std::cout << "PASS ranking and deathmatch packet byte fixtures\n";
        std::cout << "PASS all eight game-loop packet byte fixtures\n";
        EvaluationWireFormatAndLimits();
        std::cout << "PASS evaluation encoding, filtering, boundary, empty and oversized results\n";
        AiVerdictWireFormat();
        std::cout << "PASS ai verdict 2305 byte fixture and limits\n";
        return 0;
    }
    catch (const std::exception& error)
    {
        std::cerr << "FAIL " << error.what() << '\n';
        return 1;
    }
}
