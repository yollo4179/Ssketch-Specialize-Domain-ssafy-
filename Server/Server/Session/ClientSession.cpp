#include "pch.h"

#include "Session/SessionManager.h"
#include "Session/ClientSession.h"
#include "Handler/PacketHandler.h"
#include "Handler/Room/RoomHandler.h"
#include "Network/UDP/UdpService.h"

#include <cstring>
#include <iostream>

#include "Model/Player/PlayerManager.h"
#include "Network/Packet/TCPPacketHeader.h"
#include "Network/Buffer/SendBuffer.h"

ClientSession::ClientSession(
	SessionManager& sessionManager,
	PlayerManager& playerManager,
	UdpService& udpService)
	:_sessionManager(sessionManager),
	_playerManager(playerManager),
	_udpService(udpService)
{
}

std::shared_ptr<Player> ClientSession::GetPlayer() const
{
	return _playerManager.FindPlayer(GetPlayerId());
}

bool ClientSession::BindPlayer(PlayerId playerId)
{
	return _sessionManager.BindPlayer(GetSessionId(), playerId);
}

SessionManager& ClientSession::GetSessionManager() const
{
	return _sessionManager;
}

UdpService& ClientSession::GetUdpService() const
{
	return _udpService;
}

VoiceSessionState ClientSession::GetVoiceState() const
{
	LockGuard lock(_voiceLock);
	return _voice;
}

void ClientSession::BindVoiceIdentity(
	const std::string& vivoxUserUri,
	uint64 issuedAt)
{
	LockGuard lock(_voiceLock);
	_voice.VivoxUserUri = vivoxUserUri;
	_voice.IdentityBound = true;
	_voice.LoggedIn = true;
	_voice.LastTokenIssuedAt = issuedAt;
}

void ClientSession::MarkVoiceTokenIssued(uint64 issuedAt)
{
	LockGuard lock(_voiceLock);
	_voice.LastTokenIssuedAt = issuedAt;
}

void ClientSession::ResetVoiceState()
{
	LockGuard lock(_voiceLock);
	_voice = {};
}

void ClientSession::SetHostAuthorityCapability(bool supported)
{
	_hostAuthorityCapability.store(supported);
}

bool ClientSession::HasHostAuthorityCapability() const
{
	return _hostAuthorityCapability.load();
}

void ClientSession::OnConnected()
{

	auto session =
		std::static_pointer_cast<ClientSession>(shared_from_this());

	const uint64 sessionId = _sessionManager.Add(session);

	std::cout
		<< "ClientSession Connected"
		<< "/SessionId: "
		<< sessionId
		<<"/SessionCount : "
		<<_sessionManager.GetSessionCount()
		<< std::endl;
}

void ClientSession::OnDisconnected()
{
	// Serialize removal with login binding before reading the identity for cleanup.
	// Keep PlayerId available until room departure has captured it.
	const uint64 sessionId = GetSessionId();
	_sessionManager.Remove(sessionId);
	_sessionId.store(0);
	const PlayerId playerId = GetPlayerId();
	SetHostAuthorityCapability(false);
	ResetVoiceState();
	_udpService.RemoveByPlayerId(playerId);
	RoomHandler::HandleDisconnect(*this);

	if (playerId != InvalidPlayerId)
	{
		_playerManager.RemovePlayer(playerId);
		_playerId.store(InvalidPlayerId);
	}

	std::cout
		<< "ClientSession Disconnected"
		<<"/ SessionId: "
		<<sessionId
		<<"/SessionCount: "
		<<_sessionManager.GetSessionCount()
		<< std::endl;

}

void ClientSession::OnRecvPacket(
	const char* buffer,
	uint32 len)
{
	if (buffer == nullptr)
		return;

	if (len < sizeof(TCPPacketHeader))
		return;

	TCPPacketHeader header{};
	std::memcpy(&header, buffer, sizeof(header));

	if (PacketHandler::GetInstance()->Dispatch(
		*this,
		buffer,
		len) == false)
	{
		LogManager::Warn(
			"tcp_packet_handling_failed",
			"packet_id=" + std::to_string(header.packetId) +
			" packet_bytes=" + std::to_string(len) +
			" declared_bytes=" + std::to_string(header.size));
	}
}
