#pragma once

#include "pch.h"

#include "Packets/PacketIdentifier.h"
#include "Packets/PacketTypes.h"

class ClientSession;

class PacketHandler final
{
	DECLARE_SHARED_SINGLETON(PacketHandler)

private:
	using Handler = std::function<bool(ClientSession&, PacketBytes)>;

public:
	~PacketHandler() = default;

	bool Dispatch(
		ClientSession& session,
		const char* buffer,
		uint32 size) const;

private:
	template <typename Packet>
	void RegisterFixed(
		PacketIdentifier identifier,
		bool(*handler)(ClientSession&, const Packet&))
	{
		_handlers.emplace(
			identifier,
			[handler](ClientSession& session, PacketBytes packetBytes)
			{
				if (packetBytes.size() != sizeof(Packet))
					return false;

				Packet packet{};
				std::memcpy(&packet, packetBytes.data(), sizeof(Packet));
				return handler(session, packet);
			});
	}

	template <typename PacketPrefix>
	void RegisterVariable(
		PacketIdentifier identifier,
		bool(*handler)(ClientSession&, const PacketPrefix&, PacketBytes))
	{
		_handlers.emplace(
			identifier,
			[handler](ClientSession& session, PacketBytes packetBytes)
			{
				if (packetBytes.size() < sizeof(PacketPrefix))
					return false;

				PacketPrefix prefix{};
				std::memcpy(&prefix, packetBytes.data(), sizeof(PacketPrefix));
				return handler(
					session,
					prefix,
					packetBytes.subspan(sizeof(PacketPrefix)));
			});
	}

	void Register();
	void RegisterConnect();
	void RegisterChat();
	void RegisterRoom();
	void RegisterVoice();
	void RegisterHeartbeat();
	void RegisterHostAuthority();
	void RegisterDraw();
	void RegisterGameLoop();
	void RegisterEvaluation();

	struct PacketIdentifierHash
	{
		std::size_t operator()(PacketIdentifier identifier) const noexcept
		{
			return static_cast<std::size_t>(identifier);
		}
	};

	std::unordered_map<
		PacketIdentifier,
		Handler,
		PacketIdentifierHash> _handlers;

private:
	PacketHandler();
};
