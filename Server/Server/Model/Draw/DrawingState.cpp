#include "pch.h"

#include "Model/Draw/DrawingState.h"

void DrawingState::BeginNight(const std::vector<PlayerId>& playerIds)
{
    ClearAllCarryState();
    for (const auto player : playerIds)
    {
        if (player == InvalidPlayerId) continue;
        m_boards.try_emplace(player);
        m_currentArtworkOwners[player] = player;
        m_currentHouses[player] = player;
    }
}

std::vector<ArtworkOwnershipState> DrawingState::GetOwnershipStates() const
{
    std::vector<ArtworkOwnershipState> result;
    for (const auto& [artwork, owner] : m_currentArtworkOwners)
        result.push_back({artwork, artwork, owner, GetArtworkCarrier(artwork), m_currentHouses.contains(artwork) ? m_currentHouses.at(artwork) : InvalidPlayerId});
    return result;
}

bool DrawingState::CanPickupArtwork(PlayerId player, ArtworkId artwork) const
{
    return player != InvalidPlayerId && artwork != InvalidArtworkId &&
        !m_carriedArtworkByPlayer.contains(player) && !m_artworkCarrierByArtwork.contains(artwork) &&
        m_currentArtworkOwners.contains(artwork);
}

bool DrawingState::CanDropArtwork(PlayerId player, ArtworkId artwork) const
{
    return player != InvalidPlayerId && artwork != InvalidArtworkId &&
        GetCarriedArtwork(player) == artwork && GetArtworkCarrier(artwork) == player;
}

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

bool DrawingState::PickupArtwork(
	PlayerId playerId,
	ArtworkId artworkId
)
{
	if (playerId == InvalidPlayerId || artworkId == InvalidArtworkId)
		return false;

	if(m_carriedArtworkByPlayer.contains(playerId))
		return false;

	if (m_artworkCarrierByArtwork.contains(artworkId))
		return false;

	if (m_currentArtworkOwners.contains(artworkId) == false)
		return false;

	m_carriedArtworkByPlayer.emplace(
		playerId,
		artworkId
	);

	m_artworkCarrierByArtwork.emplace(
		artworkId,
		playerId
	);

	return true;
}

bool DrawingState::DropArtwork(
	PlayerId playerId,
	ArtworkId artworkId
)
{
	const auto player = m_carriedArtworkByPlayer.find(playerId);

	if (player == m_carriedArtworkByPlayer.end())
		return false;

	if(player->second!=artworkId)
		return false;

	const auto artwork = m_artworkCarrierByArtwork.find(artworkId);

	if (artwork == m_artworkCarrierByArtwork.end())
		return false;

	if (artwork->second != playerId)
		return false;

	m_carriedArtworkByPlayer.erase(player);
	m_artworkCarrierByArtwork.erase(artwork);

	return true;
}

bool DrawingState::EnterArtworkHouse(
	ArtworkId artworkId,
	PlayerId houseOwnerPlayerId
)
{
	if (artworkId == InvalidArtworkId || houseOwnerPlayerId == InvalidPlayerId)
		return false;

	const auto owner = m_currentArtworkOwners.find(artworkId);

	if (owner == m_currentArtworkOwners.end())
		return false;

	owner->second = houseOwnerPlayerId;
	m_currentHouses[artworkId] = houseOwnerPlayerId;

	return true;
}

bool DrawingState::ExitArtworkHouse(ArtworkId artworkId)
{
    if (!m_currentArtworkOwners.contains(artworkId)) return false;
    m_currentHouses[artworkId] = InvalidPlayerId;
    return true;
}

void DrawingState::ClearAllCarryState()
{
	m_carriedArtworkByPlayer.clear();
	m_artworkCarrierByArtwork.clear();
}

ArtworkId DrawingState::GetCarriedArtwork(
	PlayerId playerId
) const
{
	const auto artwork = m_carriedArtworkByPlayer.find(playerId);

	return artwork == m_carriedArtworkByPlayer.end()
		? InvalidArtworkId : artwork->second;
}

PlayerId DrawingState::GetArtworkCarrier(
	ArtworkId artworkId
) const
{
	const auto player = m_artworkCarrierByArtwork.find(artworkId);

	return player == m_artworkCarrierByArtwork.end()
		? InvalidPlayerId : player->second;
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
	m_currentHouses.clear();

	m_carriedArtworkByPlayer.clear();
	m_artworkCarrierByArtwork.clear();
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

std::vector<ArtworkSnapshot> DrawingState::CreateArtworkSnapshots(
	const std::vector<PlayerId>& participantIds) const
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

		snapshots.push_back(std::move(snapshot));
	}
	// Every participant has an artwork, even before the first drawing packet.
	for (const PlayerId playerId : participantIds)
	{
		if (playerId == InvalidPlayerId || m_boards.contains(playerId))
			continue;
		ArtworkSnapshot blank{};
		blank.ArtworkIdentifier = playerId;
		blank.OriginalOwnerPlayerIdentifier = playerId;
		blank.CurrentOwnerPlayerIdentifier = playerId;
		snapshots.push_back(std::move(blank));
	}
	return snapshots;
}
