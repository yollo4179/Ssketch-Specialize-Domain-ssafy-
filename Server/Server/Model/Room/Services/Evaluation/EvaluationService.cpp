#include "pch.h"

#include "Model/Room/Services/Evaluation/EvaluationService.h"

#include <algorithm>
#include <unordered_set>

//TODO: 최고 점수의 그림의 데이터와
//점수, 한줄평남겨야함,
//동점처리는 어떻게할지,
//아무도 투표안했을때는 어떻게 처리하나

namespace
{
	// AI 점수는 0.5점 단위로 옵니다. 10 이 5점입니다.
	constexpr uint8 MaximumAiHalfPointScore = 10;
}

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
	_aiScores.clear();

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
	_matchRanking = {};
}

void EvaluationService::StartRound(
	uint32 gameLoopId,
	uint8 round,
	const std::vector<ArtworkSnapshot>& artworks
)
{
	std::lock_guard<std::mutex> lock(_mutex);
	if (_matchRanking.Status != MatchRankingStatus::None)
		return;

	_gameLoopId = gameLoopId;
	_round = round;

	_active = true;
	_finalized = false;

	_roundArtworks.clear();
	_submissions.clear();
	_aiScores.clear();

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

bool EvaluationService::SubmitAiScores(
	uint32 gameLoopId,
	uint8 round,
	const std::vector<AiEvaluationEntry>& entries
)
{
	std::lock_guard<std::mutex> lock(_mutex);

	if (_active == false || _finalized)
		return false;

	if (_gameLoopId != gameLoopId || _round != round)
		return false;

	if (entries.empty())
		return false;

	std::unordered_set<ArtworkId> artworkIds;

	for (const AiEvaluationEntry& entry : entries)
	{
		if (_roundArtworks.contains(entry.ArtworkIdentifier) == false)
			return false;

		if (entry.HalfPointScore > MaximumAiHalfPointScore)
			return false;

		if (artworkIds.insert(entry.ArtworkIdentifier).second == false)
			return false;
	}

	for (const AiEvaluationEntry& entry : entries)
	{
		_aiScores.insert_or_assign(entry.ArtworkIdentifier, entry.HalfPointScore);
	}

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


	// AI 는 평가자 한 명입니다. 판정이 오지 않은 그림은 사람 평균만 씁니다 -
	// 미제출자를 분모에서 빼는 것과 같은 규칙입니다.
	for (const auto& [artworkId, halfPointScore] : _aiScores)
	{
		const auto result = results.find(artworkId);

		if (result == results.end())
			continue;

		result->second.HasAiScore = true;
		result->second.AiScore = static_cast<float>(halfPointScore) * 0.5f;
	}

	for (auto& [artworkId, result] : results)
	{
		static_cast<void> (artworkId);

		const uint32 evaluatorCount =
			static_cast<uint32>(result.EvaluationCount) + (result.HasAiScore ? 1u : 0u);

		if (evaluatorCount == 0)
		{
			result.AverageScore = 0.0f;
			continue;
		}

		const float scoreSum =
			static_cast<float>(result.TotalScore) + (result.HasAiScore ? result.AiScore : 0.0f);

		result.AverageScore = scoreSum / static_cast<float>(evaluatorCount);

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
	_aiScores.clear();

	_playerTotalScores.clear();
	_bestArtwork.reset();
	_matchRanking = {};
}

MatchRankingResult EvaluationService::SealMatchRanking()
{
	std::lock_guard<std::mutex> lock(_mutex);
	if (!_finalized || _gameLoopId == 0 || _playerTotalScores.empty())
		return {};
	if (_matchRanking.Status != MatchRankingStatus::None)
		return _matchRanking;
	_matchRanking.GameLoopId = _gameLoopId;
	for (const auto& [player, score] : _playerTotalScores)
		_matchRanking.Entries.push_back({player, score, 0});
	std::sort(_matchRanking.Entries.begin(), _matchRanking.Entries.end(),
		[](const auto& a, const auto& b) {
			return a.TotalScore != b.TotalScore ? a.TotalScore > b.TotalScore
				: a.PlayerIdentifier < b.PlayerIdentifier;
		});
	uint8 rank = 1;
	for (size_t i = 0; i < _matchRanking.Entries.size(); ++i)
	{
		auto& entry = _matchRanking.Entries[i];
		if (i && entry.TotalScore != _matchRanking.Entries[i - 1].TotalScore)
			rank = static_cast<uint8>(i + 1);
		entry.Rank = rank;
		if (rank == 1) _matchRanking.DeathmatchPlayers.push_back(entry.PlayerIdentifier);
	}
	if (_matchRanking.DeathmatchPlayers.size() > 1)
		_matchRanking.Status = MatchRankingStatus::AwaitingDeathmatch;
	else
	{
		_matchRanking.Status = MatchRankingStatus::Final;
		_matchRanking.DeathmatchPlayers.clear();
	}
	return _matchRanking;
}

MatchRankingResult EvaluationService::GetMatchRanking() const
{
	std::lock_guard<std::mutex> lock(_mutex);
	return _matchRanking;
}

bool EvaluationService::BeginDeathmatch(uint32 gameLoopId)
{
	std::lock_guard<std::mutex> lock(_mutex);
	if (_matchRanking.GameLoopId != gameLoopId ||
		_matchRanking.Status != MatchRankingStatus::AwaitingDeathmatch)
		return false;
	_matchRanking.Status = MatchRankingStatus::Deathmatch;
	return true;
}

bool EvaluationService::CompleteDeathmatch(uint32 gameLoopId,
	const std::vector<PlayerId>& orderedPlayers)
{
	std::lock_guard<std::mutex> lock(_mutex);
	if (_matchRanking.GameLoopId != gameLoopId ||
		_matchRanking.Status != MatchRankingStatus::Deathmatch ||
		orderedPlayers.size() != _matchRanking.DeathmatchPlayers.size())
		return false;
	auto expected = _matchRanking.DeathmatchPlayers;
	auto actual = orderedPlayers;
	std::sort(expected.begin(), expected.end());
	std::sort(actual.begin(), actual.end());
	if (actual != expected) return false;
	for (size_t i = 0; i < orderedPlayers.size(); ++i)
		for (auto& entry : _matchRanking.Entries)
			if (entry.PlayerIdentifier == orderedPlayers[i])
				entry.Rank = static_cast<uint8>(i + 1);
	std::sort(_matchRanking.Entries.begin(), _matchRanking.Entries.end(),
		[](const auto& a, const auto& b) {
			return a.Rank != b.Rank ? a.Rank < b.Rank : a.PlayerIdentifier < b.PlayerIdentifier;
		});
	_matchRanking.Status = MatchRankingStatus::Final;
	return true;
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
	if (result.EvaluationCount == 0 && result.HasAiScore == false)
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
