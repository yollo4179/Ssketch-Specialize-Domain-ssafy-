#pragma once

#include "Model/Draw/DrawingTypes.h"

#include <unordered_map>
#include <vector>

class DrawingBoard final
{
private:
	struct StrokeKey
	{
		PlayerId DrawerPlayerIdentifier=InvalidPlayerId;
		uint64 StrokeIdentifier=0;

		bool operator==(const StrokeKey& other)const
		{
			return
				DrawerPlayerIdentifier == other.DrawerPlayerIdentifier &&
				StrokeIdentifier == other.StrokeIdentifier;
		}
	};


	struct StrokeKeyHash
	{
		size_t operator()(const StrokeKey& key)const
		{
			const size_t h1 = std::hash<PlayerId> {}(key.DrawerPlayerIdentifier);

			const size_t h2 = std::hash<uint64>{}(key.StrokeIdentifier);

			return h1 ^ (h2 << 1);
		}
	};

public:
	bool AppendChunk(
		PlayerId							drawerPlayerId,
		uint64								strokeIdentifier,
		uint32								chunkSequence,
		bool								isBegin,
		bool								isEnd,
		uint32								color,
		uint16								brushSize,
		const std::vector<DrawingPoint>&	points
	);

	bool UndoLastStroke(
		PlayerId							drawerPlayerId,
		uint64&								removedStrokeIdentifier
	);

	void Clear();

	const std::vector<DrawStroke>& GetStrokes() const;

private:
	std::vector<DrawStroke> m_strokes;

	std::unordered_map<StrokeKey, size_t, StrokeKeyHash> m_strokeIndices;

	std::unordered_map<PlayerId, std::vector<size_t>> m_completedStrokeIndices;
};

