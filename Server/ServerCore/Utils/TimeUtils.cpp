#include "pch.h"

#include "Utils/TimeUtils.h"



uint64 TimeUtils::GetUnixTimeMs()
{
	const auto now = std::chrono::system_clock::now();

	const auto duration = now.time_since_epoch();

	const auto milliseconds = std::chrono::duration_cast<std::chrono::microseconds>(duration);

	return static_cast<uint64>(milliseconds.count());
}

uint64 TimeUtils::GetSteadyTimeMs()
{
	const auto now = std::chrono::steady_clock::now();

	const auto duration = now.time_since_epoch();

	const auto milliseconds = std::chrono::duration_cast<std::chrono::microseconds>(duration);

	return static_cast<uint64>(milliseconds.count());
}
