#pragma once

#include "Types.h"

#include "Model/Room/Types/RoomTypes.h"
#include "Model/Evaluation/EvaluationTypes.h"

#include <mutex>
#include <unordered_map>
#include <vector>

class EvaluationService final
{
public:


	void StartRound(
		uint32 gameLoopId,
		uint8 round,
		const std::vector<PlayerId>& playerIds
	);

	bool Submit(
		PlayerId evaluatorPlayerId,
		uint32 gameLoopId,
		uint8 round,
		const std::vector<EvaluationEntry>& evaluations
	);

	std::vector<EvaluationResult> Finalize();

	void Reset();

	bool IsFinalized() const;

private:
	mutable std::mutex _mutex;

	uint32 _gameLoopId = 0;
	uint8 _round = 0;

	bool _active = false;
	bool _finalized = false;

	std::vector<PlayerId> _roundPlayerIds;

	std::unordered_map<PlayerId, std::vector<EvaluationEntry>> _submissions;
};

