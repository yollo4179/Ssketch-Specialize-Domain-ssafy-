#pragma once

#include "Network/Session/Session.h"
#include "Model/Room/Types/RoomTypes.h"
#include "Model/Voice/VoiceSessionState.h"

#include <atomic>

class SessionManager;
class Player;
class PlayerManager;
class UdpService;

class ClientSession :public Session
{

public:
	explicit ClientSession(
		SessionManager& sessionManager,
		PlayerManager& playerManager,
		UdpService& udpService
	);

	uint64 GetSessionId() const
	{
		return _sessionId;
	}
	std::shared_ptr<Player> GetPlayer() const;
	SessionManager& GetSessionManager() const;
	UdpService& GetUdpService() const;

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

	VoiceSessionState GetVoiceState() const;
	void BindVoiceIdentity(const std::string& vivoxUserUri, uint64 issuedAt);
	void MarkVoiceTokenIssued(uint64 issuedAt);
	void ResetVoiceState();
	void SetHostAuthorityCapability(bool supported);
	bool HasHostAuthorityCapability() const;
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
	UdpService& _udpService;

	PlayerId _playerId = InvalidPlayerId;
	VoiceSessionState _voice;
	mutable Mutex _voiceLock;
	std::atomic<bool> _hostAuthorityCapability = false;

	uint64 _sessionId = 0;
};

