#pragma once

#include "Types.h"

#include "Model/Room/Types/RoomTypes.h"

#include<vector>

using ArtworkId = PlayerId;

inline constexpr ArtworkId InvalidArtworkId = 0;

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

	bool						IsFinished = false;
	bool						IsRemoved = false;

	uint32						NextChunkSequence = 0;

	std::vector<DrawingPoint>	Points;
};

struct ArtworkSnapshot
{
	ArtworkId ArtworkIdentifier = InvalidArtworkId;

	PlayerId OriginalOwnerPlayerIdentifier = InvalidPlayerId;

	PlayerId CurrentOwnerPlayerIdentifier = InvalidPlayerId;

	std::vector<DrawStroke> Strokes;

};

struct ArtworkOwnershipState
{
	ArtworkId ArtworkIdentifier = InvalidArtworkId;
	PlayerId OriginalOwner = InvalidPlayerId;
	PlayerId CurrentOwner = InvalidPlayerId;
	PlayerId Carrier = InvalidPlayerId;
	PlayerId CurrentHouseOwner = InvalidPlayerId; // 0 = outside, does not clear CurrentOwner
};
