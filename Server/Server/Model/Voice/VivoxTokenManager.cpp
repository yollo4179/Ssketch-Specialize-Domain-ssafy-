#include "pch.h"

#include "Model/Voice/VivoxTokenManager.h"

#include <bcrypt.h>
#include <chrono>
#include <cstdlib>
#include <limits>
#include <vector>

#pragma comment(lib, "bcrypt.lib")

namespace
{
	std::string GetEnvironment(const char* name)
	{
		char* value = nullptr;
		size_t length = 0;
		if (_dupenv_s(&value, &length, name) != 0 || value == nullptr)
			return {};
		std::string result(value);
		std::free(value);
		return result;
	}

	std::string EscapeJson(const std::string& value)
	{
		std::string escaped;
		escaped.reserve(value.size());
		for (const unsigned char character : value)
		{
			switch (character)
			{
			case '\\': escaped += "\\\\"; break;
			case '"': escaped += "\\\""; break;
			case '\b': escaped += "\\b"; break;
			case '\f': escaped += "\\f"; break;
			case '\n': escaped += "\\n"; break;
			case '\r': escaped += "\\r"; break;
			case '\t': escaped += "\\t"; break;
			default:
				if (character < 0x20)
					return {};
				escaped.push_back(static_cast<char>(character));
				break;
			}
		}
		return escaped;
	}

	std::string Base64UrlEncode(const BYTE* data, std::size_t size)
	{
		static constexpr char alphabet[] =
			"ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_";
		std::string result;
		result.reserve((size * 4 + 2) / 3);
		for (std::size_t index = 0; index < size; index += 3)
		{
			const uint32 value =
				(static_cast<uint32>(data[index]) << 16) |
				(index + 1 < size ? static_cast<uint32>(data[index + 1]) << 8 : 0) |
				(index + 2 < size ? static_cast<uint32>(data[index + 2]) : 0);
			result.push_back(alphabet[(value >> 18) & 0x3f]);
			result.push_back(alphabet[(value >> 12) & 0x3f]);
			if (index + 1 < size)
				result.push_back(alphabet[(value >> 6) & 0x3f]);
			if (index + 2 < size)
				result.push_back(alphabet[value & 0x3f]);
		}
		return result;
	}

	std::string Base64UrlEncode(const std::string& value)
	{
		return Base64UrlEncode(
			reinterpret_cast<const BYTE*>(value.data()),
			value.size());
	}

	bool HmacSha256(
		const std::string& key,
		const std::string& message,
		std::vector<BYTE>& digest)
	{
		BCRYPT_ALG_HANDLE algorithm = nullptr;
		BCRYPT_HASH_HANDLE hash = nullptr;
		DWORD objectLength = 0;
		DWORD hashLength = 0;
		DWORD bytesCopied = 0;
		std::vector<BYTE> hashObject;

		NTSTATUS status = BCryptOpenAlgorithmProvider(
			&algorithm,
			BCRYPT_SHA256_ALGORITHM,
			nullptr,
			BCRYPT_ALG_HANDLE_HMAC_FLAG);
		if (!BCRYPT_SUCCESS(status))
			return false;

		status = BCryptGetProperty(
			algorithm, BCRYPT_OBJECT_LENGTH,
			reinterpret_cast<PUCHAR>(&objectLength), sizeof(objectLength),
			&bytesCopied, 0);
		if (BCRYPT_SUCCESS(status))
		{
			status = BCryptGetProperty(
				algorithm, BCRYPT_HASH_LENGTH,
				reinterpret_cast<PUCHAR>(&hashLength), sizeof(hashLength),
				&bytesCopied, 0);
		}
		if (BCRYPT_SUCCESS(status))
		{
			hashObject.resize(objectLength);
			digest.resize(hashLength);
			status = BCryptCreateHash(
				algorithm, &hash, hashObject.data(), objectLength,
				reinterpret_cast<PUCHAR>(const_cast<char*>(key.data())),
				static_cast<ULONG>(key.size()), 0);
		}
		if (BCRYPT_SUCCESS(status))
		{
			status = BCryptHashData(
				hash,
				reinterpret_cast<PUCHAR>(const_cast<char*>(message.data())),
				static_cast<ULONG>(message.size()), 0);
		}
		if (BCRYPT_SUCCESS(status))
			status = BCryptFinishHash(hash, digest.data(), hashLength, 0);

		if (hash != nullptr)
			BCryptDestroyHash(hash);
		BCryptCloseAlgorithmProvider(algorithm, 0);
		return BCRYPT_SUCCESS(status);
	}
}

VivoxTokenManager& VivoxTokenManager::GetInstance()
{
	static VivoxTokenManager instance;
	return instance;
}

VivoxTokenManager::VivoxTokenManager()
{
	_vxi.store(static_cast<uint64>(std::chrono::duration_cast<std::chrono::milliseconds>(
		std::chrono::system_clock::now().time_since_epoch()).count()));
	_config.Issuer = GetEnvironment("VIVOX_ISSUER");
	_config.Realm = GetEnvironment("VIVOX_REALM");
	_config.SigningKey = GetEnvironment("VIVOX_SIGNING_KEY");
	const std::string ttl = GetEnvironment("VIVOX_TOKEN_TTL_SEC");
	if (!ttl.empty())
	{
		try
		{
			const unsigned long parsed = std::stoul(ttl);
			if (parsed > 0 && parsed <= 600)
				_config.TokenTtlSec = static_cast<uint32>(parsed);
		}
		catch (...)
		{
		}
	}
	_config.Enabled = !_config.Issuer.empty() &&
		!_config.Realm.empty() && !_config.SigningKey.empty();
}

bool VivoxTokenManager::IsAvailable() const
{
	return _config.Enabled;
}

bool VivoxTokenManager::MatchesEnvironment(
	const std::string& issuer,
	const std::string& realm) const
{
	if (issuer != _config.Issuer)
		return false;

	// Vivox SDK can omit realm in the token-provider callback. In that case,
	// the server-owned realm remains authoritative. A realm explicitly supplied
	// by the client must still match the configured value.
	return realm.empty() || realm == _config.Realm;
}

uint32 VivoxTokenManager::ResolveExpiration(uint32 requestedExpirationSec) const
{
	if (requestedExpirationSec == 0)
		return _config.TokenTtlSec;
	return std::min(requestedExpirationSec, _config.TokenTtlSec);
}

std::string VivoxTokenManager::BuildUserUri(PlayerId playerId) const
{
	return "sip:." + _config.Issuer + "." + std::to_string(playerId) +
		".@" + _config.Realm;
}

std::string VivoxTokenManager::BuildChannelUri(RoomId roomId) const
{
	return "sip:confctl-g-" + _config.Issuer + ".room_" +
		std::to_string(roomId) + "@" + _config.Realm;
}

bool VivoxTokenManager::GenerateToken(
	VoiceTokenAction action,
	const std::string& fromUserUri,
	const std::string& channelUri,
	uint64 expiresAtUnixSec,
	std::string& token)
{
	token.clear();
	if (!IsAvailable() || fromUserUri.empty())
		return false;
	if (action == VoiceTokenAction::Join && channelUri.empty())
		return false;

	const std::string issuer = EscapeJson(_config.Issuer);
	const std::string from = EscapeJson(fromUserUri);
	const std::string to = EscapeJson(channelUri);
	if (issuer.empty() || from.empty() ||
		(action == VoiceTokenAction::Join && to.empty()))
	{
		return false;
	}

	std::string payload = "{\"iss\":\"" + issuer +
		"\",\"vxa\":\"" +
		(action == VoiceTokenAction::Login ? "login" : "join") +
		"\",\"vxi\":" + std::to_string(_vxi.fetch_add(1)) +
		",\"exp\":" + std::to_string(expiresAtUnixSec) +
		",\"f\":\"" + from + "\"";
	if (action == VoiceTokenAction::Join)
		payload += ",\"t\":\"" + to + "\"";
	payload += '}';

	const std::string signingInput = Base64UrlEncode("{}") + '.' +
		Base64UrlEncode(payload);
	std::vector<BYTE> digest;
	if (!HmacSha256(_config.SigningKey, signingInput, digest))
		return false;

	token = signingInput + '.' + Base64UrlEncode(digest.data(), digest.size());
	return true;
}
