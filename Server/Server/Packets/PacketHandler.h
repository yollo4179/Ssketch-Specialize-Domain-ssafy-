#pragma once

#include <array>
#include <cstddef>
#include <cstring>
#include <functional>
#include <span>

#include "Packets/PacketIdentifier.h"
#include "Types.h"

class ClientSession;

class PacketHandler final
{
private:
	using PacketBytes = std::span<const BYTE>;
	using Handler = std::function<bool(ClientSession&, PacketBytes)>;
	static constexpr std::size_t HandlerTableSize = 1024;
	using HandlerTable = std::array<Handler, HandlerTableSize>;

public:
	static bool Handle(
		ClientSession& session,
		const char* buffer,
		uint32 len);

private:
	template <typename Packet>
	static void RegisterFixed(
		HandlerTable& handlers,
		PacketIdentifier identifier,
		bool(*handler)(ClientSession&, const Packet&))
	{
		const std::size_t index = static_cast<uint16>(identifier);
		if (index >= handlers.size())
			return;

		handlers[index] = [handler](ClientSession& session, PacketBytes packetBytes)
		{
			if (packetBytes.size() != sizeof(Packet))
				return false;

			Packet packet{};
			std::memcpy(&packet, packetBytes.data(), sizeof(Packet));
			return handler(session, packet);
		};
	}

	template <typename PacketPrefix>
	static void RegisterVariable(
		HandlerTable& handlers,
		PacketIdentifier identifier,
		bool(*handler)(ClientSession&, const PacketPrefix&, PacketBytes))
	{
		const std::size_t index = static_cast<uint16>(identifier);
		if (index >= handlers.size())
			return;

		handlers[index] = [handler](ClientSession& session, PacketBytes packetBytes)
		{
			if (packetBytes.size() < sizeof(PacketPrefix))
				return false;

			PacketPrefix prefix{};
			std::memcpy(&prefix, packetBytes.data(), sizeof(PacketPrefix));
			return handler(
				session,
				prefix,
				packetBytes.subspan(sizeof(PacketPrefix)));
		};
	}

	static void RegisterConnect(HandlerTable& handlers);
	static void RegisterRoom(HandlerTable& handlers);
	static const HandlerTable& GetHandlerTable();

private:
	PacketHandler() = delete;
};

