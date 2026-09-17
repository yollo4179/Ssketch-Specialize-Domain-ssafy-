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

struct ArtworkEvaluationResult
{
	ArtworkId ArtworkIdentifier = InvalidArtworkId;

	PlayerId OriginalOwnerPlayerIdentifier = InvalidPlayerId;

	PlayerId CurrentOwnerPlayerIdentifier = InvalidPlayerId;

	uint32 TotalScore = 0;
	uint8 EvaluationCount = 0;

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

