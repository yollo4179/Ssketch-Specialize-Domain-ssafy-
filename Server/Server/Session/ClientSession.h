#pragma once

#include "Network/Session/Session.h"
#include "Model/Room/RoomTypes.h"

class SessionManager;
class PlayerManager;

class ClientSession :public Session
{

public:
	explicit ClientSession(
		SessionManager& sessionManager,
		PlayerManager& playerManager
	);

	uint64 GetSessionId() const
	{
		return _sessionId;
	}

	PlayerId GetPlayerId() const
	{
		return _playerId;
	}

	bool IsLoggedIn() const
	{
		return _playerId != InvalidPlayerId;
	}

	PlayerManager& GetPlayerManager()
	{
		return _playerManager;
	}

	bool BindPlayer(PlayerId playerId)
	{
		if (playerId == InvalidPlayerId)
			return false;

		if (_playerId != InvalidPlayerId)
			return false;

		_playerId = playerId;
		return true;
	}
protected:
	virtual void OnConnected() override;
	
	virtual void OnDisconnected()override;

	virtual void OnRecvPacket(
		const char* buffer,
		uint32 len
	)override;

private:
	SessionManager& _sessionManager;
	PlayerManager& _playerManager;

	PlayerId _playerId = InvalidPlayerId;

	uint64 _sessionId = 0;
};

