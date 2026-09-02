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

	void Remove(uint64 sessionId);

	ClientSessionRef Find(uint64 sessionId);
	ClientSessionRef FindByPlayerId(uint64 playerId);

	uint32 GetSessionCount() const;

	std::vector<ClientSessionRef>GetSessionSnapshot() const;
private:
	mutable std::mutex _mutex;

	std::unordered_map<uint64, ClientSessionRef> _sessions;

	uint64 _nextSessionId = 1;
};

