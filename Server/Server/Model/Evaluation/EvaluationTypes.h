#pragma once

#include "Types.h"

#include "Model/Room/Types/RoomTypes.h"

struct EvaluationEntry
{
	PlayerId TargetPlayerIdentifier = InvalidPlayerId;

	uint8 Score = 0;
};

struct EvaluationResult
{
	PlayerId PlayerIdentifier = InvalidPlayerId;

	uint32 TotalScore = 0;
	uint8 EvaluationCount = 0;

	float AverageScore = 0.0f;
};