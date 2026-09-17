#pragma once

#include "Types.h"

#include "Model/Room/Types/RoomTypes.h"
#include "Model/Evaluation/EvaluationTypes.h"

#include <mutex>
#include <optional>
#include <unordered_map>
#include <vector>

//TODO deathmatch 보내야함
class EvaluationService final
{
public:

	void StartGame(const std::vector<PlayerId>& playerIds);

	void StartRound(
		uint32 gameLoopId,
		uint8 round,
		const std::vector<ArtworkSnapshot>& artworks
	);

	bool Submit(
		PlayerId evaluatorPlayerId,
		uint32 gameLoopId,
		uint8 round,
		const std::vector<EvaluationEntry>& evaluations
	);

	RoundEvaluationResult FinalizeRound();


	std::vector<PlayerEvaluationScore> GetPlayerScores() const;

	std::optional<BestArtworkRecord> GetBestArtwork() const;

	void Reset();

	bool IsFinalized() const;
	MatchRankingResult SealMatchRanking();
	MatchRankingResult GetMatchRanking() const;
	bool BeginDeathmatch(uint32 gameLoopId);
	bool CompleteDeathmatch(uint32 gameLoopId, const std::vector<PlayerId>& orderedPlayers);


private:

	void UpdateBestArtwork(const ArtworkEvaluationResult& result);


private:

	mutable std::mutex _mutex;

	uint32 _gameLoopId = 0;
	uint8 _round = 0;

	bool _active = false;
	bool _finalized = false;

	std::unordered_map<ArtworkId, ArtworkSnapshot> _roundArtworks;

	std::unordered_map<PlayerId, std::vector<EvaluationEntry>> _submissions;
	
	std::unordered_map<PlayerId,float> _playerTotalScores;

	std::optional <BestArtworkRecord> _bestArtwork;
	MatchRankingResult _matchRanking;

};

