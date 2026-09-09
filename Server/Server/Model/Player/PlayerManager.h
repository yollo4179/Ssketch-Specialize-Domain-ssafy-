#pragma once

#include "pch.h"

#include "Model/Room/Types/RoomTypes.h"

class Player;

class PlayerManager
{
public:
	PlayerManager() = default;
	~PlayerManager();

	PlayerManager(const PlayerManager&) = delete;
	PlayerManager& operator=(const PlayerManager&) = delete;

public:

	PlayerId CreatePlayer(
		const std::wstring& nickname
	);

	bool RemovePlayer(
		PlayerId playerId
	);

	bool Contains(
		PlayerId playerId
	)const;

	std::shared_ptr<Player> FindPlayer(
		PlayerId playerId
	) const;

	uint32 GetPlayerCount() const;

private:
	PlayerId GeneratePlayerId();

private:
	mutable Mutex m_lock;

	std::unordered_map<PlayerId, std::shared_ptr<Player>> m_players;

	PlayerId m_nextPlayerId = 1;

};

