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

	// 호스트의 AI 판정을 이번 라운드 평균에 넣을 점수로 받아 둡니다. 같은 그림이 다시
	// 오면 나중 것으로 바꿉니다. 하나라도 이번 라운드 그림이 아니면 전부 거부합니다.
	bool SubmitAiScores(
		uint32 gameLoopId,
		uint8 round,
		const std::vector<AiEvaluationEntry>& entries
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

	// 그림별 AI 점수(0.5점 단위)입니다.
	std::unordered_map<ArtworkId, uint8> _aiScores;
	
	std::unordered_map<PlayerId,float> _playerTotalScores;

	std::optional <BestArtworkRecord> _bestArtwork;
	MatchRankingResult _matchRanking;

};

