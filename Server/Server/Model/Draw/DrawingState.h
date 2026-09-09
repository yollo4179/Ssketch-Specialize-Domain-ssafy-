#pragma once

#include "Model/Draw/DrawingBoard.h"

#include <unordered_map>
#include <vector>


class DrawingState final
{
public:

	bool AppendChunk(
		PlayerId	drawerPlayerId,
		PlayerId	targetPlayerId,

		uint64		strokeIdentifier,

		bool		isBegin,
		bool		isEnd,

		uint32		color,
		uint16		brushSize,

		const std::vector<DrawingPoint>& points
	);

	void ClearBoard(PlayerId targetPlayerId);

	void ClearAll();

private:

	std::unordered_map<
		PlayerId,
		DrawingBoard> m_boards;
};

