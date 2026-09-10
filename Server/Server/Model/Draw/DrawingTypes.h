#pragma once

#include "Types.h"

#include "Model/Room/Types/RoomTypes.h"

#include<vector>

struct DrawingPoint
{
	uint16 X;
	uint16 Y;
};

struct DrawStroke
{
	PlayerId					DrawerPlayerIdentifier = InvalidPlayerId;

	uint64						StrokeIdentifier = 0;

	uint32						Color = 0;
	uint16						BrushSize = 0;

	uint32						NextChunkSequence = 0;

	bool						IsFinished = false;

	std::vector<DrawingPoint>	Points;
};

