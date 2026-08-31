#include "pch.h"

#include "Utils/UUIDUtils.h"

#include <limits>

namespace
{
	Atomic<uint64> g_nextUuid = 1;
}

uint64 UUIDUtils::FetchUUID()
{
	uint64 nowUuid = g_nextUuid.load(std::memory_order_relaxed);

	while (nowUuid != 0)
	{
		const uint64 nextUuid =
			nowUuid == std::numeric_limits<uint64>::max()
			? 0
			: nowUuid + 1;

		if (g_nextUuid.compare_exchange_weak(
			nowUuid,
			nextUuid,
			std::memory_order_relaxed,
			std::memory_order_relaxed))
		{
			return nowUuid;
		}
	}

	return 0;
}
