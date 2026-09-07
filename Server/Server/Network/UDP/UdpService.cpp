#include "pch.h"

#include "Network/UDP/UdpService.h"

#include "Model/Movement/CharacterState.h"
#include "Model/Player/Player.h"
#include "Model/Room/Room.h"
#include "Model/Room/RoomManager.h"
#include "Network/Iocp/IocpCore.h"
#include "Network/Packet/UDPPacketHeader.h"
#include "Network/Socket/SocketUtils.h"
#include "Packets/Movement/MovementPacket.h"
#include "Packets/PacketIdentifier.h"
#include "Session/ClientSession.h"
#include "Session/SessionManager.h"

#include <cmath>
#include <cstring>
#include <limits>

namespace
{
	constexpr float MaximumAbsoluteCoordinate = 100'000.0f;
	constexpr float MaximumAbsoluteVelocity = 1'000.0f;
	//헤더 세팅
	void SetUdpHeader(
		UDPPacketHeader& header,
		PacketIdentifier identifier,
		std::size_t size,
		uint32 sequence)
	{
		header.size = static_cast<uint16>(size);
		header.packetId = static_cast<uint16>(identifier);
		header.sequence = sequence;
	}
	//검증 공통
	bool IsFiniteInRange(float value, float maximumAbsoluteValue)
	{
		return std::isfinite(value) &&
			value >= -maximumAbsoluteValue &&
			value <= maximumAbsoluteValue;
	}
	//검증 실행
	bool IsValidState(
		const MovementPacket::C2SUpdateCharacterStateRequestPacket& packet)
	{
		return IsCharacterEntityId(packet.EntityIdentifier) &&
			IsFiniteInRange(packet.PositionX, MaximumAbsoluteCoordinate) &&
			IsFiniteInRange(packet.PositionY, MaximumAbsoluteCoordinate) &&
			IsFiniteInRange(packet.PositionZ, MaximumAbsoluteCoordinate) &&
			IsFiniteInRange(packet.Yaw, MaximumAbsoluteCoordinate) &&
			IsFiniteInRange(packet.VelocityX, MaximumAbsoluteVelocity) &&
			IsFiniteInRange(packet.VelocityY, MaximumAbsoluteVelocity) &&
			IsFiniteInRange(packet.VelocityZ, MaximumAbsoluteVelocity);
	}

	float NormalizeYaw(float yaw)
	{
		float normalized = std::fmod(yaw, 360.0f);
		if (normalized < 0.0f)
			normalized += 360.0f;
		return normalized;
	}
}
//ReceiveEvent 구조체의 생성자 정의 (이너 클래스)
UdpService::ReceiveEvent::ReceiveEvent()
	: IocpEvent(EventType::UdpRecv)
{
}
//SendEvent 구조체의 생성자 정의 (이너 클래스)
UdpService::SendEvent::SendEvent(
	std::vector<BYTE> bytes,
	const sockaddr_in& destination)
	: IocpEvent(EventType::UdpSend),
	  Buffer(std::move(bytes)),
	  Destination(destination)
{
}

UdpService::UdpService(
	IocpCore& iocpCore,
	SessionManager& sessionManager)
	: _iocpCore(iocpCore),
	  _sessionManager(sessionManager)
{
}

UdpService::~UdpService()
{
	Stop();
}
//UDP 서비스 시작(소켓 생성, 바인딩, IOCP 등록, 수신 이벤트 등록)
bool UdpService::Start(uint16 port)
{
	if (_running.load() || _socket != INVALID_SOCKET || port == 0)
		return false;

	_socket = WSASocket(
		AF_INET,
		SOCK_DGRAM,
		IPPROTO_UDP,
		nullptr,
		0,
		WSA_FLAG_OVERLAPPED);
	if (_socket == INVALID_SOCKET)
		return false;

	sockaddr_in address{};
	address.sin_family = AF_INET;
	address.sin_addr.s_addr = htonl(INADDR_ANY);
	address.sin_port = htons(port);

	if (bind(
		_socket,
		reinterpret_cast<const sockaddr*>(&address),
		sizeof(address)) == SOCKET_ERROR ||
		_iocpCore.Register(this) == false)
	{
		Stop();
		return false;
	}
	//UDP 소켓을 특정 IP와 포트에 연결 +IOCP에 등록
	_running.store(true);

	_receiveEvents.reserve(ConcurrentReceiveCount);
	// 벡터에 32개를 저장할 메모리만 미리 확보.reserve

	//수신 요청(32개)을 등록하고 OS가 수신 완료 시 IOCP로 알림 이벤트를 POST하면 워커 스레드가 이벤트를 처리합니다.
	for (std::size_t index = 0; index < ConcurrentReceiveCount; ++index)
	{
		auto event = std::make_unique<ReceiveEvent>();
		if (RegisterReceive(*event) == false)
		{
			Stop();
			return false;
		}
		_receiveEvents.push_back(std::move(event));
	}
	// UDP 서비스가 정상적으로 시작되었음을 알립니다.
	return true;
}

void UdpService::Stop()
{
	_running.store(false);
	SocketUtils::Close(_socket);
	std::lock_guard<std::mutex> lock(_bindingMutex);
	_bindingsByEndpoint.clear();
	_endpointByPlayer.clear();
}
//방에서 ip/port를 통해서 플레이어를 찾고, 플레이어가 존재하면 바인딩을 제거합니다.
void UdpService::RemoveByPlayerId(PlayerId playerIdentifier)
{
	if (playerIdentifier == InvalidPlayerId)
		return;

	std::lock_guard<std::mutex> lock(_bindingMutex);
	const auto endpoint = _endpointByPlayer.find(playerIdentifier);
	if (endpoint == _endpointByPlayer.end())
		return;
	const auto binding = _bindingsByEndpoint.find(endpoint->second);
	// *iter = pair<EndpointKey, BindingEntry>
	if (binding != _bindingsByEndpoint.end())
		EraseBindingLocked(binding);
	else
		_endpointByPlayer.erase(endpoint);
}

void UdpService::BroadcastRoomSnapshots()
{
	if (_running.load() == false)
		return;

	const auto rooms = RoomManager::GetInstance()->GetRooms();
	for (const auto& room : rooms)
	{
		// WaitingRoom이 실제 동기화 대상이므로 종료된 Room만 제외합니다.
		if (room == nullptr || room->GetState() == RoomState::Finished)
			continue;

		const std::vector<CharacterState> states = room->GetCharacterStates();
		if (states.size() > MovementPacket::MaximumEntitiesPerRoom)
			continue;

		const std::vector<sockaddr_in> endpoints = GetRoomEndpoints(room->GetRoomId());
		if (endpoints.empty())
			continue;

		uint32 sequence = _snapshotSequence.fetch_add(1) + 1;
		if (sequence == 0)
			sequence = _snapshotSequence.fetch_add(1) + 1;

		MovementPacket::S2CRoomCharacterSnapshotPrefix prefix{};
		prefix.ServerTick = GetTickCount();
		prefix.EntityCount = static_cast<uint8>(states.size());
		const std::size_t packetSize = sizeof(prefix) +
			states.size() * sizeof(MovementPacket::CharacterSnapshotRecord);
		if (packetSize > MaximumDatagramBytes ||
			packetSize > std::numeric_limits<uint16>::max())
		{
			continue;
		}
		SetUdpHeader(
			prefix.Header,
			PacketIdentifier::RoomCharacterSnapshotNotification,
			packetSize,
			sequence);

		std::vector<BYTE> bytes(packetSize);
		std::memcpy(bytes.data(), &prefix, sizeof(prefix));
		std::size_t offset = sizeof(prefix);
		for (const CharacterState& state : states)
		{
			MovementPacket::CharacterSnapshotRecord record{};
			record.EntityIdentifier = state.EntityIdentifier;
			record.PositionX = state.PositionX;
			record.PositionY = state.PositionY;
			record.PositionZ = state.PositionZ;
			record.Yaw = state.Yaw;
			record.VelocityX = state.VelocityX;
			record.VelocityY = state.VelocityY;
			record.VelocityZ = state.VelocityZ;
			record.StateFlags = state.StateFlags;
			record.ActionState = state.ActionState;
			record.ActionSequence = state.ActionSequence;
			record.ActionStartTick = state.ActionStartTick;
			std::memcpy(bytes.data() + offset, &record, sizeof(record));
			offset += sizeof(record);
		}

		// Network broadcast 주소가 아니라 같은 Room의 각 UDP endpoint로 동일 snapshot을 보냅니다.
		for (const sockaddr_in& endpoint : endpoints)
			SendTo(endpoint, bytes);
	}
}

HANDLE UdpService::GetHandle()
{
	return reinterpret_cast<HANDLE>(_socket);
}

void UdpService::Dispatch(
	IocpEvent* event,
	uint32 numOfBytes,
	uint32 errorCode)
{
	if (event == nullptr)
		return;

	switch (event->eventType)
	{
	case EventType::UdpRecv:
		ProcessReceive(
			*static_cast<ReceiveEvent*>(event),
			numOfBytes,
			errorCode);
		break;
	case EventType::UdpSend:
		delete static_cast<SendEvent*>(event);
		break;
	default:
		break;
	}
}

bool UdpService::RegisterReceive(ReceiveEvent& event)
{
	if (_running.load() == false || _socket == INVALID_SOCKET)
		return false;

	event.Init();
	event.SetOwner(shared_from_this());
	event.Source = {};
	event.SourceLength = sizeof(event.Source);
	event.Flags = 0;
	WSABUF buffer{};
	buffer.buf = event.Buffer.data();
	buffer.len = static_cast<ULONG>(event.Buffer.size());
	DWORD receivedBytes = 0;
	const int32 result = WSARecvFrom(
		_socket,
		&buffer,
		1,
		&receivedBytes,
		&event.Flags,
		reinterpret_cast<sockaddr*>(&event.Source),
		&event.SourceLength,
		&event,
		nullptr);
	if (result == SOCKET_ERROR)
	{
		const int32 errorCode = WSAGetLastError();
		if (errorCode != WSA_IO_PENDING)
		{
			event.ReleaseOwner();
			return false;
		}
	}
	return true;
}

void UdpService::ProcessReceive(
	ReceiveEvent& event,
	uint32 numOfBytes,
	uint32 errorCode)
{
	if (errorCode == 0 && numOfBytes >= sizeof(UDPPacketHeader) &&
		numOfBytes <= event.Buffer.size())
	{
		UDPPacketHeader header{};
		std::memcpy(&header, event.Buffer.data(), sizeof(header));
		if (header.size == numOfBytes &&
			static_cast<PacketIdentifier>(header.packetId) ==
				PacketIdentifier::UpdateCharacterStateRequest)
		{
			HandleCharacterState(
				event.Source,
				reinterpret_cast<const BYTE*>(event.Buffer.data()),
				numOfBytes);
		}
	}

	if (_running.load())
		RegisterReceive(event);
}

void UdpService::HandleCharacterState(
	const sockaddr_in& source,
	const BYTE* bytes,
	std::size_t size)
{
	if (bytes == nullptr ||
		size != sizeof(MovementPacket::C2SUpdateCharacterStateRequestPacket))
	{
		return;
	}

	MovementPacket::C2SUpdateCharacterStateRequestPacket request{};
	std::memcpy(&request, bytes, sizeof(request));

	// 문서 순서대로 endpoint → Session → Room/Entity → sequence를 검증합니다.
	BoundUdpSession binding{};
	if (TryGetOrBindSession(source, request.EntityIdentifier, binding) == false)
		return;

	const auto session = _sessionManager.Find(binding.TcpSessionIdentifier);
	const auto player = session == nullptr ? nullptr : session->GetPlayer();
	const auto room = RoomManager::GetInstance()->FindRoom(binding.RoomIdentifier);
	if (player == nullptr || room == nullptr ||
		room->GetState() == RoomState::Finished ||
		player->GetPlayerId() != binding.PlayerIdentifier ||
		player->GetNowRoomId() != binding.RoomIdentifier ||
		request.EntityIdentifier != binding.EntityIdentifier ||
		room->GetPlayerId(request.EntityIdentifier) != binding.PlayerIdentifier)
	{
		RemoveByPlayerId(binding.PlayerIdentifier);
		return;
	}

	if (TryAcceptSequence(
		source,
		binding.TcpSessionIdentifier,
		request.Header.sequence) == false)
	{
		return;
	}

	if (IsValidState(request) == false)
		return;

	CharacterState state{};
	state.EntityIdentifier = request.EntityIdentifier;
	state.ClientTick = request.ClientTick;
	state.PositionX = request.PositionX;
	state.PositionY = request.PositionY;
	state.PositionZ = request.PositionZ;
	state.Yaw = NormalizeYaw(request.Yaw);
	state.VelocityX = request.VelocityX;
	state.VelocityY = request.VelocityY;
	state.VelocityZ = request.VelocityZ;
	state.StateFlags = request.StateFlags & MovementPacket::KnownCharacterStateFlags;
	state.ActionState = request.ActionState;
	state.ActionSequence = request.ActionSequence;
	state.ActionStartTick = request.ActionStartTick;
	// Room에는 수신 packet queue가 아니라 Entity별 최신 상태 하나만 남깁니다.
	room->UpdateCharacterState(
		binding.PlayerIdentifier,
		binding.EntityIdentifier,
		state);
}

bool UdpService::SendTo(
	const sockaddr_in& destination,
	std::vector<BYTE> bytes)
{
	if (_running.load() == false || _socket == INVALID_SOCKET ||
		bytes.empty() || bytes.size() > MaximumDatagramBytes)
	{
		return false;
	}

	auto* event = new SendEvent(std::move(bytes), destination);
	event->Init();
	event->SetOwner(shared_from_this());
	WSABUF buffer{};
	buffer.buf = reinterpret_cast<char*>(event->Buffer.data());
	buffer.len = static_cast<ULONG>(event->Buffer.size());
	DWORD sentBytes = 0;
	//송신 완료 후 Dispatch()에서 SendEvent를 delete합니다. (SendEvent는 재사용하지 않습니다.)
	const int32 result = WSASendTo(
		_socket,
		&buffer,
		1,
		&sentBytes,
		0,
		reinterpret_cast<const sockaddr*>(&event->Destination),
		sizeof(event->Destination),
		event,
		nullptr);

	if (result == SOCKET_ERROR)
	{
		const int32 errorCode = WSAGetLastError();
		if (errorCode != WSA_IO_PENDING)
		{
			event->ReleaseOwner();
			delete event;
			return false;
		}
	}
	return true;
}

bool UdpService::TryGetOrBindSession(
	const sockaddr_in& endpoint,
	EntityId entityIdentifier,
	BoundUdpSession& binding)
{
	binding = {};
	if (endpoint.sin_family != AF_INET ||
		IsCharacterEntityId(entityIdentifier) == false)
	{
		return false;
	}

	const EndpointKey endpointKey = MakeEndpointKey(endpoint);
	{
		std::lock_guard<std::mutex> lock(_bindingMutex);
		const auto found = _bindingsByEndpoint.find(endpointKey);
		if (found != _bindingsByEndpoint.end())
		{
			if (found->second.EntityIdentifier != entityIdentifier)
				return false;
			binding = MakeBinding(found->second);
			return true;
		}
	}

	const auto resolved = ResolveSession(endpoint, entityIdentifier);
	if (resolved.has_value() == false)
		return false;

	std::lock_guard<std::mutex> lock(_bindingMutex);
	const auto concurrentlyBound = _bindingsByEndpoint.find(endpointKey);
	if (concurrentlyBound != _bindingsByEndpoint.end())
	{
		if (concurrentlyBound->second.EntityIdentifier != entityIdentifier)
			return false;
		binding = MakeBinding(concurrentlyBound->second);
		return true;
	}

	// 클라이언트 UDP source port가 바뀌면 같은 Player의 이전 endpoint를 교체합니다.
	const auto previousEndpoint = _endpointByPlayer.find(resolved->PlayerIdentifier);
	if (previousEndpoint != _endpointByPlayer.end())
	{
		const auto previousBinding =
			_bindingsByEndpoint.find(previousEndpoint->second);
		if (previousBinding != _bindingsByEndpoint.end())
			EraseBindingLocked(previousBinding);
		else
			_endpointByPlayer.erase(previousEndpoint);
	}

	BindingEntry entry{};
	entry.TcpSessionIdentifier = resolved->TcpSessionIdentifier;
	entry.PlayerIdentifier = resolved->PlayerIdentifier;
	entry.RoomIdentifier = resolved->RoomIdentifier;
	entry.EntityIdentifier = resolved->EntityIdentifier;
	entry.Endpoint = endpoint;
	const auto [inserted, success] =
		_bindingsByEndpoint.emplace(endpointKey, entry);
	if (success == false)
		return false;
	_endpointByPlayer[entry.PlayerIdentifier] = endpointKey;
	binding = MakeBinding(inserted->second);
	return true;
}

std::optional<BoundUdpSession> UdpService::ResolveSession(
	const sockaddr_in& endpoint,
	EntityId entityIdentifier) const
{
	std::optional<BoundUdpSession> candidate;
	for (const auto& session : _sessionManager.GetSessionSnapshot())
	{
		if (session == nullptr || session->IsConnected() == false)
			continue;

		sockaddr_in tcpEndpoint{};
		if (session->TryGetPeerEndpoint(tcpEndpoint) == false ||
			tcpEndpoint.sin_addr.s_addr != endpoint.sin_addr.s_addr)
		{
			continue;
		}

		const auto player = session->GetPlayer();
		if (player == nullptr || player->IsInRoom() == false)
			continue;
		const auto room =
			RoomManager::GetInstance()->FindRoom(player->GetNowRoomId());
		if (room == nullptr || room->GetState() == RoomState::Finished ||
			room->GetEntityId(player->GetPlayerId()) != entityIdentifier)
		{
			continue;
		}

		// 같은 IP에서 동일한 Room 범위 EntityId 후보가 둘 이상이면 잘못 묶지 않고 거부합니다.
		if (candidate.has_value())
			return std::nullopt;

		candidate = BoundUdpSession{
			.TcpSessionIdentifier = session->GetSessionId(),
			.PlayerIdentifier = player->GetPlayerId(),
			.RoomIdentifier = room->GetRoomId(),
			.EntityIdentifier = entityIdentifier,
			.Endpoint = endpoint
		};
	}
	return candidate;
}

bool UdpService::TryAcceptSequence(
	const sockaddr_in& endpoint,
	uint64 tcpSessionIdentifier,
	uint32 sequence)
{
	std::lock_guard<std::mutex> lock(_bindingMutex);
	const auto found = _bindingsByEndpoint.find(MakeEndpointKey(endpoint));
	if (found == _bindingsByEndpoint.end() ||
		found->second.TcpSessionIdentifier != tcpSessionIdentifier)
	{
		return false;
	}

	BindingEntry& entry = found->second;
	// 부호 있는 차이를 사용해 uint32 wraparound 뒤의 새 sequence도 정상 처리합니다.
	if (entry.HasAcceptedSequence &&
		IsNewerSequence(sequence, entry.LastAcceptedSequence) == false)
	{
		return false;
	}
	entry.HasAcceptedSequence = true;
	entry.LastAcceptedSequence = sequence;
	return true;
}

std::vector<sockaddr_in> UdpService::GetRoomEndpoints(
	RoomId roomIdentifier) const
{
	std::vector<sockaddr_in> endpoints;
	std::lock_guard<std::mutex> lock(_bindingMutex);
	for (const auto& [endpoint, entry] : _bindingsByEndpoint)
	{
		static_cast<void>(endpoint);
		if (entry.RoomIdentifier == roomIdentifier)
			endpoints.push_back(entry.Endpoint);
	}
	return endpoints;
}

std::size_t UdpService::EndpointKeyHash::operator()(
	const EndpointKey& key) const noexcept
{
	const std::size_t address = static_cast<std::size_t>(key.Address);
	const std::size_t port = static_cast<std::size_t>(key.Port);
	return address ^ (port + 0x9e3779b9U + (address << 6U) + (address >> 2U));
}

UdpService::EndpointKey UdpService::MakeEndpointKey(
	const sockaddr_in& endpoint)
{
	return { endpoint.sin_addr.s_addr, endpoint.sin_port };
}

bool UdpService::IsNewerSequence(uint32 candidate, uint32 current)
{
	return static_cast<int32>(candidate - current) > 0;
}

BoundUdpSession UdpService::MakeBinding(const BindingEntry& entry)
{
	BoundUdpSession binding{};
	binding.TcpSessionIdentifier = entry.TcpSessionIdentifier;
	binding.PlayerIdentifier = entry.PlayerIdentifier;
	binding.RoomIdentifier = entry.RoomIdentifier;
	binding.EntityIdentifier = entry.EntityIdentifier;
	binding.Endpoint = entry.Endpoint;
	return binding;
}

void UdpService::EraseBindingLocked(BindingMap::iterator entry)
{
	if (entry == _bindingsByEndpoint.end())
		return;
	const auto playerEndpoint = _endpointByPlayer.find(entry->second.PlayerIdentifier);
	if (playerEndpoint != _endpointByPlayer.end() &&
		playerEndpoint->second == entry->first)
	{
		_endpointByPlayer.erase(playerEndpoint);
	}
	_bindingsByEndpoint.erase(entry);
}
