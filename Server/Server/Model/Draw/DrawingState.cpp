#include "pch.h"

#include "Model/Draw/DrawingState.h"

bool DrawingState::AppendChunk(
	PlayerId drawerPlayerId,
	PlayerId targetPlayerId,
	uint64 strokeIdentifier,
	uint32 chunkSequence,
	bool isBegin,
	bool isEnd,
	uint32 color,
	uint16 brushSize,
	const std::vector<DrawingPoint>& points
)
{

	if (drawerPlayerId == InvalidPlayerId)
		return false;

	if (targetPlayerId == InvalidPlayerId)
		return false;

	auto [iterator, inserted] = m_boards.try_emplace(targetPlayerId);

	DrawingBoard& board = iterator->second;

	return board.AppendChunk(
		drawerPlayerId,
		strokeIdentifier,
		chunkSequence,
		isBegin,
		isEnd,
		color,
		brushSize,
		points
	);
}

bool DrawingState::UndoLastStroke(
    PlayerId drawerPlayerId,
    PlayerId targetPlayerId,
    uint64& removedStrokeIdentifier
)
{
    removedStrokeIdentifier = 0;

    if (drawerPlayerId == InvalidPlayerId)
        return false;

    if (targetPlayerId == InvalidPlayerId)
        return false;
    
    const auto iterator = m_boards.find(targetPlayerId);

    if (iterator == m_boards.end())
        return false;

    return iterator->second.UndoLastStroke(drawerPlayerId,removedStrokeIdentifier);
}

bool DrawingState::ClearBoard(PlayerId targetPlayerId)
{
	if (targetPlayerId == InvalidPlayerId)
		return false;

	const auto iterator = m_boards.find(targetPlayerId);

	if (iterator == m_boards.end())
		return false;

	iterator->second.Clear();

	return true;
}

void DrawingState::ClearAll()
{
	m_boards.clear();
}
