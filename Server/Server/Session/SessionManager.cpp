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

	const uint64 sessionId = _nextSessionId++;

	_sessions.emplace(sessionId, session);
	
	return sessionId;
}

void SessionManager::Remove(
	uint64 sessionId
)
{
	std::lock_guard<std::mutex> lock(_mutex);
	_sessions.erase(sessionId);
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
	for (const auto& [sessionId, session] : _sessions)
	{
		static_cast<void>(sessionId);
		if (session != nullptr &&
			session->GetPlayerId() == playerId)
		{
			return session;
		}
	}

	return nullptr;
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

