#include "pch.h"
#include "DrawingBoard.h"

bool DrawingBoard::AppendChunk(
	PlayerId drawerPlayerId,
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

	if (strokeIdentifier == 0)
		return false;

	if (brushSize == 0)
		return false;

	if (points.empty())
		return false;

	const StrokeKey key
	{
		drawerPlayerId,
		strokeIdentifier
	};

	/*-------------------
			Begin
	-------------------*/
	
	if (isBegin)
	{
		if (chunkSequence != 0)
			return false;

		if (m_strokeIndices.contains(key))
			return false;

		DrawStroke stroke{};

		stroke.DrawerPlayerIdentifier = drawerPlayerId;
		stroke.StrokeIdentifier = strokeIdentifier;
		stroke.Color = color;
		stroke.BrushSize = brushSize;
		stroke.NextChunkSequence = 0;
		stroke.IsFinished = false;

		const size_t strokeIndex = m_strokes.size();

		m_strokes.push_back(std::move(stroke));
		m_strokeIndices.emplace(key, strokeIndex);
	}

	/*------------------
			Finish
	------------------*/

	const auto iterator = m_strokeIndices.find(key);

	if (iterator == m_strokeIndices.end())
		return false;

	DrawStroke& stroke = m_strokes[iterator->second];

	if (stroke.IsFinished)
		return false;


	if (chunkSequence != stroke.NextChunkSequence)
		return false;

	if (stroke.Color != color || stroke.BrushSize != brushSize)
		return false;

	

	stroke.Points.insert(
		stroke.Points.end(),
		points.begin(),
		points.end()
	);

	++stroke.NextChunkSequence;

	if (isEnd)
	{
		stroke.IsFinished = true;

		m_completedStrokeIndices[drawerPlayerId].push_back(iterator->second);
	}
	
	return true;
}

bool DrawingBoard::UndoLastStroke(
	PlayerId drawerPlayerId,
	uint64& removedStrokeIdentifier
)
{
	removedStrokeIdentifier = 0;

	if (drawerPlayerId == InvalidPlayerId)
		return false;

	const auto iterator = m_completedStrokeIndices.find(drawerPlayerId);

	if (iterator == m_completedStrokeIndices.end())
	{
		return false;
	}

	auto& strokeIndices = iterator->second;

	if (strokeIndices.empty())
		return false;

	const size_t strokeIndex = strokeIndices.back();

	strokeIndices.pop_back();

	if (strokeIndex >= m_strokes.size())
		return false;

	DrawStroke& stroke = m_strokes[strokeIndex];

	if (stroke.IsFinished == false)
		return false;

	if (stroke.IsRemoved)
		return false;

	stroke.IsRemoved = true;

	removedStrokeIdentifier = stroke.StrokeIdentifier;

	return true;
}

void DrawingBoard::Clear()
{
	m_strokes.clear();
	m_strokeIndices.clear();
	m_completedStrokeIndices.clear();
}

const std::vector<DrawStroke>& DrawingBoard::GetStrokes() const
{
	return m_strokes;
}
