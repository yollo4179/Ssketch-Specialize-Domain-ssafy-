#pragma once
#include "Model/Evaluation/EvaluationTypes.h"
#include <vector>
class Room;
class SessionManager;

class EvaluationBroadcaster final
{
public:
    static std::vector<BYTE> BuildResult(const RoundEvaluationResult& result);
    static std::vector<BYTE> BuildMatchRanking(const MatchRankingResult& result);
    static void BroadcastMatchRanking(SessionManager&, const Room&, const MatchRankingResult&);
    static void BroadcastEvaluationResult(SessionManager&, const Room&, const RoundEvaluationResult&);
private:
    EvaluationBroadcaster() = delete;
};
