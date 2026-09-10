#pragma once

#include "Types.h"

class TimeUtils final
{
public:
	static uint64 GetUnixTimeMs();
	static uint64 GetSteadyTimeMs();

private:
	TimeUtils() = delete;
};