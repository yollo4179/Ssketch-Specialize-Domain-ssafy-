#pragma once

#include "Types.h"

#include "Model/Room/Types/RoomTypes.h"
#include "Model/Draw/DrawingTypes.h"

#include <string>
#include <vector>



struct EvaluationEntry
{
	ArtworkId ArtworkIdentifier = InvalidArtworkId;

	uint8 Score = 0;

	std::string Comment;
};

// 호스트가 보낸 AI 판정 한 건입니다. HalfPointScore 는 0.5점 단위라 0~10 이 0~5점입니다.
// 판정 규칙(AiService/server.py)은 측정으로 고른 0~10 눈금이고, 사람 평가는 0~5점이므로
// 이 단위로 받아 평균에 넣을 때만 절반으로 읽습니다.
struct AiEvaluationEntry
{
	ArtworkId ArtworkIdentifier = InvalidArtworkId;

	uint8 HalfPointScore = 0;
};

struct ArtworkEvaluationResult
{
	ArtworkId ArtworkIdentifier = InvalidArtworkId;

	PlayerId OriginalOwnerPlayerIdentifier = InvalidPlayerId;

	PlayerId CurrentOwnerPlayerIdentifier = InvalidPlayerId;

	// 사람 평가만의 합과 인원입니다. AI 는 아래 두 필드에 따로 있습니다.
	uint32 TotalScore = 0;
	uint8 EvaluationCount = 0;

	// AI 를 평가자 한 명으로 셉니다. 판정이 없거나 늦으면 평균에서 빠집니다.
	bool HasAiScore = false;
	float AiScore = 0.0f;

	// 사람 점수와 AI 점수(있으면)를 더해 평가자 수로 나눈 값입니다.
	float AverageScore = 0.0f;

	std::vector<std::string> Comments;
};


struct PlayerEvaluationScore
{
	PlayerId PlayerIdentifier = InvalidPlayerId;

	float TotalScore = 0.0f;
};

struct BestArtworkRecord
{
	ArtworkSnapshot Artwork;

	uint32 TotalScore = 0;
	uint8 EvaluationCount = 0;

	float AverageScore = 0.0f;

	std::vector<std::string> Comments;
};

struct RoundEvaluationResult
{
	uint32 GameLoopId = 0;
	uint8 Round = 0;

	std::vector<ArtworkEvaluationResult> ArtworkResults;

	std::vector<PlayerEvaluationScore> TotalPlayerScores;
};

enum class MatchRankingStatus : uint8
{
	None = 0, AwaitingDeathmatch = 1, Deathmatch = 2, Final = 3
};

struct MatchRankingEntry
{
	PlayerId PlayerIdentifier = InvalidPlayerId;
	float TotalScore = 0;
	uint8 Rank = 0;
};

struct MatchRankingResult
{
	uint32 GameLoopId = 0;
	MatchRankingStatus Status = MatchRankingStatus::None;
	std::vector<MatchRankingEntry> Entries;
	// Frozen top-score group; only this group's ranks may change.
	std::vector<PlayerId> DeathmatchPlayers;
};

