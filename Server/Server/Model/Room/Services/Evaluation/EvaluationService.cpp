#include "pch.h"

#include "Model/Room/Services/Evaluation/EvaluationService.h"

#include <algorithm>
#include <unordered_set>

//TODO: 최고 점수의 그림의 데이터와
//점수, 한줄평남겨야함,
//동점처리는 어떻게할지,
//아무도 투표안했을때는 어떻게 처리하나

void EvaluationService::StartRound(
	uint32 gameLoopId,
	uint8 round,
	const std::vector<PlayerId>& playerIds
)
{
	std::lock_guard<std::mutex> lock(_mutex);

	_gameLoopId = gameLoopId;
	_round = round;

	_active = true;
	_finalized = false;

	_roundPlayerIds = playerIds;

	_submissions.clear();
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

	if (std::find(_roundPlayerIds.begin(),_roundPlayerIds.end(),evaluatorPlayerId) == _roundPlayerIds.end())
		return false;


	std::unordered_set<PlayerId> targetPlayerIds;

	for (const EvaluationEntry& evaluation:evaluations)
	{
		if (evaluation.TargetPlayerIdentifier == InvalidPlayerId)
			return false;

		if (std::find(_roundPlayerIds.begin(), _roundPlayerIds.end(), evaluation.TargetPlayerIdentifier) == _roundPlayerIds.end())
			return false;


		const bool inserted = targetPlayerIds.insert(evaluation.TargetPlayerIdentifier).second;

		if (inserted == false)
			return false;
	}

	_submissions.insert_or_assign(
		evaluatorPlayerId,
		evaluations
	);
	return true;
}

std::vector<EvaluationResult> EvaluationService::Finalize()
{

	std::lock_guard<std::mutex> lock(_mutex);

	if (_active == false || _finalized)
		return {};

	_active = false;
	_finalized = true;

	std::unordered_map<PlayerId, EvaluationResult> results;

	for (const PlayerId playerId : _roundPlayerIds)
	{
		if (playerId == InvalidPlayerId)
			continue;

		EvaluationResult result{};

		result.PlayerIdentifier = playerId;

		results.emplace(
			playerId,
			result
		);
	}

	for (const auto& [evaluatorPlayerId, evaluations] : _submissions)
	{
		static_cast<void>(evaluatorPlayerId);

		for (const EvaluationEntry& evaluation : evaluations)
		{
			const auto result = results.find(evaluation.TargetPlayerIdentifier);

			if (result == results.end())
				continue;

			result->second.TotalScore += evaluation.Score;

			++result->second.EvaluationCount;
		}
	}

	for (auto& [playerId, result] : results)
	{
		static_cast<void> (playerId);

		if (result.EvaluationCount == 0)
		{
			result.AverageScore = 0.0f;
			continue;
		}

		result.AverageScore = static_cast<float>(result.TotalScore / static_cast<float>(result.EvaluationCount));
	
	
	}
	std::vector<EvaluationResult> finalResults;

	finalResults.reserve(results.size());

	for (const PlayerId playerId : _roundPlayerIds)
	{
		const auto result = results.find(playerId);

		if (result == results.end())
			continue;

		finalResults.push_back(result->second);
	}


	return finalResults;
}

void EvaluationService::Reset()
{
	std::lock_guard<std::mutex> lock(_mutex);

	_gameLoopId = 0;
	_round = 0;

	_active = false;
	_finalized = false;

	_roundPlayerIds.clear();
	_submissions.clear();
}

bool EvaluationService::IsFinalized() const
{
	std::lock_guard<std::mutex> lock(_mutex);
	return _finalized;
}
