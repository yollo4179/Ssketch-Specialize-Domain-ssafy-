#pragma once

#include <memory>
#include <mutex>
#include <unordered_map>
#include <chrono>

#include "Types.h"

class ClientSession;

using ClientSessionRef = std::shared_ptr<ClientSession>;

class SessionManager
{

public:
	uint64 Add(const ClientSessionRef& session);
	bool BindPlayer(uint64 sessionId, uint64 playerId);

	void Remove(uint64 sessionId);

	ClientSessionRef Find(uint64 sessionId);
	ClientSessionRef FindByPlayerId(uint64 playerId);

	uint32 GetSessionCount() const;

	std::vector<ClientSessionRef>GetSessionSnapshot() const;
private:
	mutable std::mutex _mutex;

	std::unordered_map<uint64, ClientSessionRef> _sessions;
	// Updated together with _sessions and login identity under _mutex.
	std::unordered_map<uint64, ClientSessionRef> _sessionsByPlayerId;

	uint64 _nextSessionId = 1;
};

