#pragma once

#include <array>

#include "Types.h"

class ClientSession;

class PacketHandler
{
public:
	using HandlerFunc = void(*)(
		ClientSession& session,
		const char* buffer,
		uint32 len
		);

public:
	static void Handle(
		ClientSession& session,
		const char* buffer,
		uint32 len
	);

private:
	static constexpr uint32 HandlerTableSize = 1024;

	static const std::array<HandlerFunc,HandlerTableSize>& GetHandlerTable();

private:
	PacketHandler() = delete;
};

