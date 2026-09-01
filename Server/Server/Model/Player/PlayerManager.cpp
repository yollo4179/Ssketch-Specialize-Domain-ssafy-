#include "pch.h"

#include "Model/Player/PlayerManager.h"

#include "Model/Player/Player.h"

PlayerManager::~PlayerManager()
{
	LockGuard lock(m_lock);
	m_players.clear();
}

PlayerId PlayerManager::CreatePlayer(const std::wstring& nickname)
{
	const PlayerId playerId = GeneratePlayerId();

	if (playerId == InvalidPlayerId)
		return InvalidPlayerId;

	auto player = Player::Create(playerId);
	if (player == nullptr)
		return InvalidPlayerId;

	if (player->SetNickname(nickname) == false)
		return InvalidPlayerId;

	{
		LockGuard lock(m_lock);

		const auto [iterator, inserted] = m_players.emplace(playerId, player);
	
		if (inserted == false)
			return InvalidPlayerId;
	}


	return playerId;
}

bool PlayerManager::RemovePlayer(PlayerId playerId)
{
	if (playerId == InvalidPlayerId)
		return false;

	LockGuard lock(m_lock);

	const auto iterator = m_players.find(playerId);

	if (iterator == m_players.end())
		return false;

	m_players.erase(iterator);

	return true;
}

bool PlayerManager::Contains(PlayerId playerId) const
{
	if (playerId == InvalidPlayerId)
		return false;

	LockGuard lock(m_lock);

	return m_players.find(playerId) != m_players.end();
}

std::shared_ptr<Player> PlayerManager::FindPlayer(PlayerId playerId) const
{
	if (playerId == InvalidPlayerId)
		return nullptr;

	LockGuard lock(m_lock);
	const auto player = m_players.find(playerId);
	if (player == m_players.end())
		return nullptr;

	return player->second;
}

uint32 PlayerManager::GetPlayerCount() const
{
	LockGuard lock(m_lock);
	
	return static_cast<uint32>(m_players.size());
}

PlayerId PlayerManager::GeneratePlayerId()
{
	LockGuard lock(m_lock);

	const PlayerId playerId = m_nextPlayerId++;

	if (playerId == InvalidPlayerId)
		return InvalidPlayerId;

	return playerId;
}
