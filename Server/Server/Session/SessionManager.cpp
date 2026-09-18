#include "pch.h"

#include "Session/SessionManager.h"

#include "Session/ClientSession.h"

uint64 SessionManager::Add(
	const ClientSessionRef& session
)
{
	if (session == nullptr)
		return 0;

	std::lock_guard<std::mutex> lock(_mutex);
	if (session->GetSessionId() != 0)
		return 0;

	const uint64 sessionId = _nextSessionId++;

	_sessions.emplace(sessionId, session);
	session->_sessionId.store(sessionId);
	
	return sessionId;
}

bool SessionManager::BindPlayer(uint64 sessionId, uint64 playerId)
{
	if (playerId == InvalidPlayerId)
		return false;
	std::lock_guard<std::mutex> lock(_mutex);
	const auto found = _sessions.find(sessionId);
	if (found == _sessions.end() || found->second->GetPlayerId() != InvalidPlayerId ||
		_sessionsByPlayerId.contains(playerId))
		return false;
	_sessionsByPlayerId.emplace(playerId, found->second);
	found->second->_playerId.store(playerId);
	return true;
}

void SessionManager::Remove(
	uint64 sessionId
)
{
	std::lock_guard<std::mutex> lock(_mutex);
	const auto found = _sessions.find(sessionId);
	if (found == _sessions.end())
		return;
	const auto playerId = found->second->GetPlayerId();
	const auto indexed = _sessionsByPlayerId.find(playerId);
	if (indexed != _sessionsByPlayerId.end() && indexed->second == found->second)
		_sessionsByPlayerId.erase(indexed);
	_sessions.erase(found);
}

ClientSessionRef SessionManager::Find(uint64 sessionId)
{
	std::lock_guard<std::mutex> lock(_mutex);

	auto it = _sessions.find(sessionId);

	if (it == _sessions.end())
		return nullptr;

	return it->second;
}

ClientSessionRef SessionManager::FindByPlayerId(uint64 playerId)
{
	std::lock_guard<std::mutex> lock(_mutex);
	const auto found = _sessionsByPlayerId.find(playerId);
	return found == _sessionsByPlayerId.end() ? nullptr : found->second;
}

uint32 SessionManager::GetSessionCount() const
{
	std::lock_guard<std::mutex> lock(_mutex);

	return static_cast<uint32>(_sessions.size());
}

std::vector<ClientSessionRef> SessionManager::GetSessionSnapshot() const
{
	std::vector<ClientSessionRef> sessions;
	{
		std::lock_guard<std::mutex> lock(_mutex);

		sessions.reserve(_sessions.size());

		for (const auto& [sessionId, session] : _sessions)
		{
			static_cast<void>(sessionId);

			if (session != nullptr)
			{
				sessions.push_back(session);
			}
		}
	}

	return sessions;
}

