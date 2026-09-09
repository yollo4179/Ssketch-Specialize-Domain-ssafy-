#pragma once

#include <WinSock2.h>

#include "Model/Room/Types/RoomTypes.h"
#include "Network/Iocp/IocpEvent.h"
#include "Network/Iocp/IocpObject.h"
#include "Types.h"

#include <array>
#include <atomic>
#include <deque>
#include <memory>
#include <mutex>
#include <optional>
#include <string_view>
#include <unordered_map>
#include <vector>

class IocpCore;
class SessionManager;
enum class PacketIdentifier : uint16;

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
	//자기 자신을 안전하게 Shared_ptr로 만들 수 있게 해주는 클래스.
	// shared_from_this()를 통해 자기 자신을 가리키는 shared_ptr을 얻을 수 있음.
	// 주로 객체가 자신을 참조하는 다른 객체에게 안전하게 `전달`될 때 사용됨.
{
public:
	inline static constexpr uint16 DefaultPort = 10'001;
	//UDP 기본 통신은 10001번 포트로 설정합니다.(Const-> 나중에 설정 헤더 파일로 옮기시오)
	inline static constexpr std::size_t MaximumDatagramBytes = 1'200;
	//최대 UDP Datagram 크기는 1200바이트로 설정합니다.
	// (최대 스냅샷 크기,MTU 고려)
	//IP 단편화(Fragmentation)가 일어나지 않도록 1500 이하로 제한하겠습니다.
	inline static constexpr std::size_t ConcurrentReceiveCount = 32;
	// UDP 수신 작업을 동시에 32개 미리 대기시켜 둔다.
	//UDP burst를 안정적으로 받아내기 위한 수신 파이프라인 깊이

	UdpService(IocpCore& iocpCore, SessionManager& sessionManager);
	~UdpService() override;

	bool Start(uint16 port = DefaultPort);
	void Stop();

	void TickHostAuthority();
	// Room별 3004 하나를 직렬화해 식별된 모든 참가자 endpoint에 전송합니다.

	void RemoveByPlayerId(PlayerId playerIdentifier);
	void ClearHostAuthorityRoom(RoomId roomIdentifier);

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
	// EndpointKey는 sockaddr_in 구조체의 IP 주소와 포트 번호를 기반으로 한 `고유 키`입니다.
	struct BindingEntry
	{
		uint64 TcpSessionIdentifier = 0;
		//UDP 바인딩 첫 등록 시점에 엔트리포인트를 통해 기존 TCP 세션을 찾은 뒤 저장

		PlayerId PlayerIdentifier = InvalidPlayerId;
		RoomId RoomIdentifier = InvalidRoomId;
		EntityId EntityIdentifier = InvalidEntityId;
		// UDP 바인딩 첫 등록 시점에 플레이어, 룸, 엔티티 식별자를 저장합니다.

		sockaddr_in Endpoint{};
		bool HasAcceptedSequence = false;
		uint32 LastAcceptedSequence = 0;
		uint64 AcceptedSequenceWindow = 0;
		// 서버가 UDP 송신자 IP + 패킷의 EntityId를 이용해 기존 TCP 세션을 역으로 찾은 뒤 저장
		//getpeername()	클라이언트의 TCP 주소를 얻습니다
	};

	// BindingEntry는 특정 UDP 엔드포인트와 관련된 세션 정보를 나타내며,
	// ReceiveEvent는 재사용하고 SendEvent는 완료 통지를 받은 시점에 폐기합니다.
	struct ReceiveEvent final : IocpEvent
	{
		ReceiveEvent();

		std::array<char, MaximumDatagramBytes> Buffer{};
		// 수신된 datagram을 담을 버퍼, 단편화가 일어나지 않도록 1200바이트로 제한
		sockaddr_in Source{};
		int32 SourceLength = sizeof(sockaddr_in);
		DWORD Flags = 0;
		// WSARecvFrom() 호출 시 사용되는 플래그, 수신 완료 후 이벤트 처리에서 사용
		// Flags의 값은 WSARecvFrom() 호출 시 0으로 초기화되며,
		// 수신 완료 후 세팅된 Flags를  통해 수신된 datagram의 상태를 확인할 수 있습니다.
	};

	struct SendEvent final : IocpEvent
	{
		SendEvent(std::vector<BYTE> bytes, const sockaddr_in& destination);

		std::vector<BYTE> Buffer;
		//송신할 대상(destination)으로 보낼 datagram을 담을 버퍼
		sockaddr_in Destination{};
		// 송신 대상 주소( _bindingsByEndpoint 맵에 바인딩된 엔드포인트)
	};

	enum class DiagnosticKind : std::size_t
	{
		ReceiveCompletionFailed,
		ReceiveRegistrationFailed,
		SendCompletionFailed,
		SendRegistrationFailed,
		InputMalformed,
		InputBindingRejected,
		InputContextRejected,
		InputSequenceRejected,
		InputRelayFailed,
		SnapshotMalformed,
		SnapshotBindingRejected,
		SnapshotSequenceRejected,
		SnapshotStateRejected,
		SnapshotRelayFailed,
		ClockBindingRejected,
		ClockContextRejected,
		ClockSequenceRejected,
		ClockRelayFailed,
		Count
	};

	struct DiagnosticBucket
	{
		std::atomic<uint64> Count = 0;
		std::atomic<uint32> LastLoggedAt = 0;
	};

	struct RoomActivity
	{
		uint32 FirstAcceptedAt = 0;
		uint32 LastInputAcceptedAt = 0;
		uint32 LastSnapshotAcceptedAt = 0;
		uint32 LastInputSilenceLoggedAt = 0;
		uint32 LastSnapshotSilenceLoggedAt = 0;
		uint64 AcceptedInputCount = 0;
		uint64 AcceptedSnapshotCount = 0;
	};

	using BindingMap =
		std::unordered_map<EndpointKey, BindingEntry, EndpointKeyHash>;
	// 클라이언트가 UDP로 접속할 떄,
	// BindingEntry(클라이언트가 서버의 서비스들을 이용할 수 있도록 바인딩된 세션 정보)를
	// EndpointKey(클라이언트의 IP 주소와 포트 번호)로 매핑하는 맵


	bool RegisterReceive(ReceiveEvent& event);
	void ProcessReceive(
		ReceiveEvent& event,
		uint32 numOfBytes,
		uint32 errorCode);
	void HandlePlayerInputBatch(
		const sockaddr_in& source,
		const BYTE* bytes,
		std::size_t size);
	void HandleHostWorldSnapshot(
		const sockaddr_in& source,
		const BYTE* bytes,
		std::size_t size);
	void HandleHostClockProbe(
		const sockaddr_in& source,
		const BYTE* bytes,
		std::size_t size);
	void HandleHostClockReply(
		const sockaddr_in& source,
		const BYTE* bytes,
		std::size_t size);
	bool SendTo(const sockaddr_in& destination, std::vector<BYTE> bytes);
	bool SendOrQueueForHost(RoomId roomIdentifier, std::vector<BYTE> bytes);
	void FlushPendingForHost(RoomId roomIdentifier, PlayerId hostPlayerId);

	bool TryGetOrBindSession(
		const sockaddr_in& endpoint,
		EntityId entityIdentifier,
		BoundUdpSession& binding,
		RoomId expectedRoomIdentifier = InvalidRoomId);
	std::optional<BoundUdpSession> ResolveSession(
		const sockaddr_in& endpoint,
		EntityId entityIdentifier,
		RoomId expectedRoomIdentifier) const;
	bool TryAcceptSequence(
		const sockaddr_in& endpoint,
		uint64 tcpSessionIdentifier,
		uint32 sequence,
		bool allowReordering = false);
	std::vector<sockaddr_in> GetRoomEndpoints(RoomId roomIdentifier) const;
	std::optional<sockaddr_in> GetPlayerEndpoint(PlayerId playerIdentifier) const;

	static EndpointKey MakeEndpointKey(const sockaddr_in& endpoint);
	static bool IsNewerSequence(uint32 candidate, uint32 current);
	static BoundUdpSession MakeBinding(const BindingEntry& entry);
	void EraseBindingLocked(BindingMap::iterator entry);
	void RecordRoomActivity(RoomId roomIdentifier, bool snapshot);
	void ReportRoomSilence(RoomId roomIdentifier, uint32 now);
	void ReportDiagnostic(
		DiagnosticKind kind,
		PacketIdentifier packetIdentifier,
		const sockaddr_in* endpoint = nullptr,
		RoomId roomIdentifier = InvalidRoomId,
		EntityId entityIdentifier = InvalidEntityId,
		uint32 errorCode = 0,
		std::string_view detail = {});

	IocpCore& _iocpCore;
	SessionManager& _sessionManager;
	SOCKET _socket = INVALID_SOCKET;
	std::atomic<bool> _running = false;
	std::atomic<uint32> _hostAuthoritySequence = 0;
	std::vector<std::unique_ptr<ReceiveEvent>> _receiveEvents;

	mutable std::mutex _bindingMutex;
	BindingMap _bindingsByEndpoint;
	std::unordered_map<PlayerId, EndpointKey> _endpointByPlayer;
	std::unordered_map<RoomId, std::deque<std::vector<BYTE>>> _pendingHostDatagrams;
	std::unordered_map<RoomId, RoomActivity> _roomActivity;
	inline static constexpr std::size_t MaximumPendingHostDatagramsPerRoom = 256;
	std::array<DiagnosticBucket, static_cast<std::size_t>(DiagnosticKind::Count)>
		_diagnosticBuckets{};
};
