#pragma once
#include "pch.h"

#include "Packets/PacketIdentifier.h"
#include "Session/ClientSession.h"

class PacketHandler
{
	DECLARE_SHARED_SINGLETON(PacketHandler)

private:
	using PacketBytes = std::span<const BYTE>;
	using Handler = std::function<bool(ClientSession&, PacketBytes)>;

	PacketHandler();
public:
	~PacketHandler() = default;


	bool Dispatch(
		ClientSession& session,
		const char* iocpMessageBufffer,
		uint32 size)const;


	template <typename Packet>
	void RegisterFixed(
		PacketIdentifier identifier,
		bool((*handler)(ClientSession&, const Packet&)))
		{
			_handlers.emplace(
				identifier,
				[handler](
					ClientSession& session,
					PacketBytes packetBytes)
				{
					//Packet의 사이즈가 같아야 함.
					if (packetBytes.size() != sizeof(Packet))
						return false;

					//크기만큼 파싱한다.
					Packet packet{};
					std::memcpy(
						&packet,
						packetBytes.data(),
						sizeof(Packet));
					//값을 채우고 핸들러에 넘긴다.(세션과 함께)
				return handler(session, packet);
			});

		}

	template <typename PacketPrefix>
	void RegisterVariable(
		PacketIdentifier identifier,
		bool((*handler)(ClientSession&, const PacketPrefix&, PacketBytes)))
	{
		_handlers.emplace(
			identifier,
			[handler](
				ClientSession& session,
				PacketBytes packetBytes)
			{
				if (packetBytes.size() < sizeof(PacketPrefix))
					return false;

				PacketPrefix packetPrefix{};
				std::memcpy(
					&packetPrefix,
					packetBytes.data(),
					sizeof(PacketPrefix));

				return handler(
					session,
					packetPrefix,
					packetBytes.subspan(sizeof(PacketPrefix)));
			});
	}

private:
	void Register();
	void RegisterConnect();
	void RegisterRoom();

	//size_t로 형변환
	struct PacketIdentifierHash {
		size_t operator()(PacketIdentifier id)const noexcept {
			return static_cast<size_t>(id);
		 }
	};
	std::unordered_map<
		PacketIdentifier,
		Handler,
		PacketIdentifierHash // Key를 해시값으로 바꾸는 hash함수
	> _handlers;


};

