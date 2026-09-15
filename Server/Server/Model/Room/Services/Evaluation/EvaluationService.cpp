#include "pch.h"

#include "Model/Room/Services/Evaluation/EvaluationService.h"

#include <algorithm>
#include <unordered_set>

//TODO: 최고 점수의 그림의 데이터와
//점수, 한줄평남겨야함,
//동점처리는 어떻게할지,
//아무도 투표안했을때는 어떻게 처리하나

void EvaluationService::StartGame(
	const std::vector<PlayerId>& playerIds
)
{
	std::lock_guard<std::mutex> lock(_mutex);

	_gameLoopId = 0;
	_round = 0;

	_active = false;
	_finalized = false;

	_roundArtworks.clear();
	_submissions.clear();

	_playerTotalScores.clear();

	for (const PlayerId playerId : playerIds)
	{
		if (playerId == InvalidPlayerId)
			continue;

		_playerTotalScores.emplace(
			playerId,
			0.0f
		);
	}

	_bestArtwork.reset();
}

void EvaluationService::StartRound(
	uint32 gameLoopId,
	uint8 round,
	const std::vector<ArtworkSnapshot>& artworks
)
{
	std::lock_guard<std::mutex> lock(_mutex);

	_gameLoopId = gameLoopId;
	_round = round;

	_active = true;
	_finalized = false;

	_roundArtworks.clear();
	_submissions.clear();

	for (const ArtworkSnapshot& artwork : artworks)
	{
		if (artwork.ArtworkIdentifier == InvalidArtworkId)
			continue;

		if (artwork.CurrentOwnerPlayerIdentifier == InvalidPlayerId)
			continue;

		_roundArtworks.insert_or_assign(
			artwork.ArtworkIdentifier,
			artwork
		);
	}
}

bool EvaluationService::Submit(
	PlayerId evaluatorPlayerId,
	uint32 gameLoopId,
	uint8 round,
	const std::vector<EvaluationEntry>& evaluations
)
{

	if (evaluatorPlayerId == InvalidPlayerId)
		return false;


	std::lock_guard<std::mutex> lock(_mutex);

	if (_active == false || _finalized)
		return false;

	if (_gameLoopId != gameLoopId || _round != round)
		return false;

	if (_playerTotalScores.contains(evaluatorPlayerId) == false)
		return false;

	std::unordered_set<ArtworkId> artworkIds;

	for (const EvaluationEntry& evaluation : evaluations)
	{
		if (evaluation.ArtworkIdentifier == InvalidArtworkId)
			return false;

		if (_roundArtworks.contains(evaluation.ArtworkIdentifier) == false)
			return false;

		const bool inserted = artworkIds.insert(evaluation.ArtworkIdentifier).second;

		if (inserted == false)
			return false;
	}


	_submissions.insert_or_assign(
		evaluatorPlayerId,
		evaluations
	);
	return true;
}

RoundEvaluationResult EvaluationService::FinalizeRound()
{

	std::lock_guard<std::mutex> lock(_mutex);

	RoundEvaluationResult roundResult{};

	if (_active == false || _finalized)
		return roundResult;

	_active = false;
	_finalized = true;

	roundResult.GameLoopId = _gameLoopId;

	roundResult.Round = _round;

	std::unordered_map<ArtworkId, ArtworkEvaluationResult> results;


	for (const auto& [artworkId, artwork] : _roundArtworks)
	{
		ArtworkEvaluationResult result{};

		result.ArtworkIdentifier = artworkId;
		result.OriginalOwnerPlayerIdentifier = artwork.OriginalOwnerPlayerIdentifier;
		result.CurrentOwnerPlayerIdentifier = artwork.CurrentOwnerPlayerIdentifier;

		results.emplace(artworkId, std::move(result));
	}
	

	for (const auto& [evaluatorPlayerId, evaluations] : _submissions)
	{
		static_cast<void>(evaluatorPlayerId);

		for (const EvaluationEntry& evaluation : evaluations)
		{
			const auto result = results.find(evaluation.ArtworkIdentifier);

			if (result == results.end())
				continue;

			result->second.TotalScore += evaluation.Score;

			++result->second.EvaluationCount;

			if (evaluation.Comment.empty() == false)
			{
				result->second.Comments.push_back(evaluation.Comment);
			}
		}
	}


	for (auto& [artworkId, result] : results)
	{
		static_cast<void> (artworkId);

		if (result.EvaluationCount == 0)
		{
			result.AverageScore = 0.0f;
			continue;
		}

		result.AverageScore = static_cast<float>(result.TotalScore) / static_cast<float>(result.EvaluationCount);

		const auto playerScore = _playerTotalScores.find(result.CurrentOwnerPlayerIdentifier);

		if (playerScore != _playerTotalScores.end())
		{
			playerScore->second += result.AverageScore;
		}

		UpdateBestArtwork(result);

	}

	roundResult.ArtworkResults.reserve(results.size());

	for (const auto& [artworkId, artwork] : _roundArtworks)
	{
		static_cast<void>(artwork);

		const auto result = results.find(artworkId);

		if (result == results.end())
			continue;

		roundResult.ArtworkResults.push_back(result->second);
	}

	for (const auto& [playerId, totalScore] : _playerTotalScores)
	{
		PlayerEvaluationScore score{};

		score.PlayerIdentifier = playerId;

		score.TotalScore = totalScore;

		roundResult.TotalPlayerScores.push_back(score);
	}
	return roundResult;
}

std::vector<PlayerEvaluationScore> EvaluationService::GetPlayerScores() const
{
	std::lock_guard<std::mutex> lock(_mutex);

	std::vector<PlayerEvaluationScore> scores;

	scores.reserve(_playerTotalScores.size());

	for (const auto& [playerId, totalScore] : _playerTotalScores)
	{
		PlayerEvaluationScore score{};

		score.PlayerIdentifier = playerId;

		score.TotalScore = totalScore;

		scores.push_back(score);
	}
	
	return scores;
}

std::optional<BestArtworkRecord> EvaluationService::GetBestArtwork() const
{
	std::lock_guard<std::mutex> lock(_mutex);

	return _bestArtwork;
}

void EvaluationService::Reset()
{
	std::lock_guard<std::mutex> lock(_mutex);

	_gameLoopId = 0;
	_round = 0;

	_active = false;
	_finalized = false;

	_roundArtworks.clear();
	_submissions.clear();

	_playerTotalScores.clear();
	_bestArtwork.reset();
}

bool EvaluationService::IsFinalized() const
{
	std::lock_guard<std::mutex> lock(_mutex);
	return _finalized;
}

//TODO 최고점끼리의 동점일시 데스매치
void EvaluationService::UpdateBestArtwork(
	const ArtworkEvaluationResult& result
)
{
	if (result.EvaluationCount == 0)
		return;

	if (_bestArtwork.has_value() && result.AverageScore <= _bestArtwork->AverageScore)
		return;

	const auto artwork = _roundArtworks.find(result.ArtworkIdentifier);

	if (artwork == _roundArtworks.end())
		return;

	BestArtworkRecord best{};
	
	best.Artwork = artwork->second;

	best.TotalScore = result.TotalScore;
	best.EvaluationCount = result.EvaluationCount;
	best.AverageScore = result.AverageScore;

	best.Comments = result.Comments;
	_bestArtwork = std::move(best);
}
