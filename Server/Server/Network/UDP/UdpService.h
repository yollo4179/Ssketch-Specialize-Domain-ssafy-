#pragma once

#include <WinSock2.h>

#include "Model/Room/RoomTypes.h"
#include "Network/Iocp/IocpEvent.h"
#include "Network/Iocp/IocpObject.h"
#include "Types.h"

#include <array>
#include <atomic>
#include <memory>
#include <mutex>
#include <optional>
#include <unordered_map>
#include <vector>

class IocpCore;
class SessionManager;

struct BoundUdpSession
{
	uint64 TcpSessionIdentifier = 0;
	PlayerId PlayerIdentifier = InvalidPlayerId;
	RoomId RoomIdentifier = InvalidRoomId;
	EntityId EntityIdentifier = InvalidEntityId;
	sockaddr_in Endpoint{};
};

class UdpService final :
	public IocpObject,
	public std::enable_shared_from_this<UdpService>
{
public:
	inline static constexpr uint16 DefaultPort = 10'001;
	inline static constexpr std::size_t MaximumDatagramBytes = 1'200;
	inline static constexpr std::size_t ConcurrentReceiveCount = 32;

	UdpService(IocpCore& iocpCore, SessionManager& sessionManager);
	~UdpService() override;

	bool Start(uint16 port = DefaultPort);
	void Stop();
	// Room별 3004 하나를 직렬화해 식별된 모든 참가자 endpoint에 전송합니다.
	void BroadcastRoomSnapshots();
	void RemoveByPlayerId(PlayerId playerIdentifier);

	HANDLE GetHandle() override;
	void Dispatch(
		IocpEvent* event,
		uint32 numOfBytes,
		uint32 errorCode) override;

private:
	struct EndpointKey
	{
		uint32 Address = 0;
		uint16 Port = 0;

		bool operator==(const EndpointKey&) const = default;
	};

	struct EndpointKeyHash
	{
		std::size_t operator()(const EndpointKey& key) const noexcept;
	};

	struct BindingEntry
	{
		uint64 TcpSessionIdentifier = 0;
		PlayerId PlayerIdentifier = InvalidPlayerId;
		RoomId RoomIdentifier = InvalidRoomId;
		EntityId EntityIdentifier = InvalidEntityId;
		sockaddr_in Endpoint{};
		bool HasAcceptedSequence = false;
		uint32 LastAcceptedSequence = 0;
	};

	// ReceiveEvent는 재사용하고 SendEvent는 완료 통지를 받은 시점에 폐기합니다.
	struct ReceiveEvent final : IocpEvent
	{
		ReceiveEvent();

		std::array<char, MaximumDatagramBytes> Buffer{};
		sockaddr_in Source{};
		int32 SourceLength = sizeof(sockaddr_in);
		DWORD Flags = 0;
	};

	struct SendEvent final : IocpEvent
	{
		SendEvent(std::vector<BYTE> bytes, const sockaddr_in& destination);

		std::vector<BYTE> Buffer;
		sockaddr_in Destination{};
	};

	using BindingMap =
		std::unordered_map<EndpointKey, BindingEntry, EndpointKeyHash>;

	bool RegisterReceive(ReceiveEvent& event);
	void ProcessReceive(
		ReceiveEvent& event,
		uint32 numOfBytes,
		uint32 errorCode);
	void HandleCharacterState(
		const sockaddr_in& source,
		const BYTE* bytes,
		std::size_t size);
	bool SendTo(const sockaddr_in& destination, std::vector<BYTE> bytes);

	bool TryGetOrBindSession(
		const sockaddr_in& endpoint,
		EntityId entityIdentifier,
		BoundUdpSession& binding);
	std::optional<BoundUdpSession> ResolveSession(
		const sockaddr_in& endpoint,
		EntityId entityIdentifier) const;
	bool TryAcceptSequence(
		const sockaddr_in& endpoint,
		uint64 tcpSessionIdentifier,
		uint32 sequence);
	std::vector<sockaddr_in> GetRoomEndpoints(RoomId roomIdentifier) const;

	static EndpointKey MakeEndpointKey(const sockaddr_in& endpoint);
	static bool IsNewerSequence(uint32 candidate, uint32 current);
	static BoundUdpSession MakeBinding(const BindingEntry& entry);
	void EraseBindingLocked(BindingMap::iterator entry);

	IocpCore& _iocpCore;
	SessionManager& _sessionManager;
	SOCKET _socket = INVALID_SOCKET;
	std::atomic<bool> _running = false;
	std::atomic<uint32> _snapshotSequence = 0;
	std::vector<std::unique_ptr<ReceiveEvent>> _receiveEvents;

	mutable std::mutex _bindingMutex;
	BindingMap _bindingsByEndpoint;
	std::unordered_map<PlayerId, EndpointKey> _endpointByPlayer;
};
