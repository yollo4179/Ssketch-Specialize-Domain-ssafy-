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

		uint32		chunkSequence,

		bool		isBegin,
		bool		isEnd,

		uint32		color,
		uint16		brushSize,

		const std::vector<DrawingPoint>& points
	);

	bool UndoLastStroke(
		PlayerId drawerPlayerId,
		PlayerId targetPlayerId,
		uint64& removedStrokeIdentifier
	);

public:
	bool PickupArtwork(
		PlayerId playerId,
		ArtworkId artworkId
	);

	bool DropArtwork(
		PlayerId playerId,
		ArtworkId artworkId
	);

	bool EnterArtworkHouse(
		ArtworkId artworkId,
		PlayerId houseOwnerPlayerId
	);

	void ClearAllCarryState();

	ArtworkId GetCarriedArtwork(
		PlayerId playerId
	) const;

	PlayerId GetArtworkCarrier(
		ArtworkId artworkId
	) const;

public:

	bool ClearBoard(PlayerId targetPlayerId);

	void ClearAll();

	bool ChangeArtworkOwner(
		ArtworkId artworkId,
		PlayerId newOwnerPlayerId
	);

	PlayerId GetArtworkOwner(
		ArtworkId artworkId
	) const;

	std::vector<ArtworkSnapshot> CreateArtworkSnapshots(
		const std::vector<PlayerId>& participantIds) const;

private:

	std::unordered_map<PlayerId, DrawingBoard> m_boards;

	std::unordered_map<ArtworkId, PlayerId> m_currentArtworkOwners;

	std::unordered_map<PlayerId, ArtworkId> m_carriedArtworkByPlayer;

	std::unordered_map<ArtworkId, PlayerId> m_artworkCarrierByArtwork;

};

