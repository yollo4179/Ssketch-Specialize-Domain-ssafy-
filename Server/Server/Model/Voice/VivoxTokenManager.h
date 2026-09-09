#pragma once

#include "Model/Room/Types/RoomTypes.h"
#include "Model/Voice/VoiceTypes.h"
#include "Types.h"

#include <atomic>
#include <string>

struct VivoxConfig
{
	std::string Issuer;
	std::string Realm;
	std::string SigningKey;
	uint32 TokenTtlSec = 90;
	bool Enabled = false;
};

class VivoxTokenManager final
{
public:
	static VivoxTokenManager& GetInstance();

	bool IsAvailable() const;
	bool MatchesEnvironment(
		const std::string& issuer,
		const std::string& realm) const;
	uint32 ResolveExpiration(uint32 requestedExpirationSec) const;
	std::string BuildUserUri(PlayerId playerId) const;
	std::string BuildChannelUri(RoomId roomId) const;

	bool GenerateToken(
		VoiceTokenAction action,
		const std::string& fromUserUri,
		const std::string& channelUri,
		uint64 expiresAtUnixSec,
		std::string& token);

private:
	VivoxTokenManager();
	VivoxTokenManager(const VivoxTokenManager&) = delete;
	VivoxTokenManager& operator=(const VivoxTokenManager&) = delete;

	VivoxConfig _config;
	std::atomic<uint64> _vxi{ 1 };
};
