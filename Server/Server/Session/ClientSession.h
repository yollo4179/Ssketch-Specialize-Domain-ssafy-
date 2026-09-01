#pragma once

#include "Network/Session/Session.h"

class SessionManager;
class Player;

class ClientSession :public Session
{

public:
	explicit ClientSession(SessionManager& sessionManager);
	uint64 GetSessiondId() const
	{
		return _sessionId;
	}
	std::shared_ptr<Player> GetPlayer() const;
	SessionManager& GetSessionManager() const;

protected:
	virtual void OnConnected() override;
	
	virtual void OnDisconnected()override;

	virtual void OnRecvPacket(
		const char* buffer,
		uint32 len
	)override;

private:
	SessionManager& _sessionManager;

	uint64 _sessionId = 0;
	std::shared_ptr<Player> _player;
};

