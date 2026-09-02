#pragma once

#include "Types.h"

#include <string>

struct VoiceSessionState
{
	std::string VivoxUserUri;
	bool IdentityBound = false;
	bool LoggedIn = false;
	uint64 LastTokenIssuedAt = 0;
};
