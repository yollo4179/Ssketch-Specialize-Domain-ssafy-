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

	if (inserted)
	{
		m_currentArtworkOwners.emplace(
			targetPlayerId,
			targetPlayerId
		);
	}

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
	
	m_currentArtworkOwners.clear();
}

bool DrawingState::ChangeArtworkOwner(
	ArtworkId artworkId,
	PlayerId newOwnerPlayerId
)
{
	if (artworkId == InvalidArtworkId)
		return false;

	if (newOwnerPlayerId == InvalidPlayerId)
		return false;

	const auto board = m_boards.find(artworkId);

	if (board == m_boards.end())
		return false;

	m_currentArtworkOwners.insert_or_assign(
		artworkId,
		newOwnerPlayerId
	);

	return true;
}

PlayerId DrawingState::GetArtworkOwner(
	ArtworkId artworkId
) const
{
	if (artworkId == InvalidArtworkId)
		return InvalidPlayerId;

	const auto owner = m_currentArtworkOwners.find(artworkId);

	if (owner == m_currentArtworkOwners.end())
		return InvalidPlayerId;

	return owner->second;
}

std::vector<ArtworkSnapshot> DrawingState::CreateArtworkSnapshots() const
{
	std::vector<ArtworkSnapshot> snapshots;

	snapshots.reserve(m_boards.size());

	for (const auto& [originalOwnerPlayerId, board] : m_boards)
	{
		ArtworkSnapshot snapshot{};

		snapshot.ArtworkIdentifier = originalOwnerPlayerId;
		
		snapshot.OriginalOwnerPlayerIdentifier = originalOwnerPlayerId;

		const auto owner = m_currentArtworkOwners.find(originalOwnerPlayerId);
		
		//FALLBACK 오류시 원래주인에게 복귀
		if (owner == m_currentArtworkOwners.end())
		{
			snapshot.CurrentOwnerPlayerIdentifier = originalOwnerPlayerId;
		}
		else
		{
			snapshot.CurrentOwnerPlayerIdentifier = owner->second;
		}

		for (const DrawStroke& stroke : board.GetStrokes())
		{
			if (stroke.IsFinished == false)
				continue;

			if (stroke.IsRemoved)
				continue;

			snapshot.Strokes.push_back(stroke);
		}

		if (snapshot.Strokes.empty())
			continue;

		snapshots.push_back(std::move(snapshot));
	}
	return snapshots;
}
