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
#include "Packets/HostAuthority/HostAuthorityPacket.h"
#include "Packets/PacketIdentifier.h"
#include "Handler/HostAuthority/HostAuthorityHandler.h"
#include "Session/ClientSession.h"
#include "Session/SessionManager.h"

#include <cmath>
#include <cstring>
#include <limits>
#include <unordered_set>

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

	HostAuthorityWorldContext ToDomain(
		const HostAuthorityPacket::WorldContext& context)
	{
		return {
			.RoomIdentifier = context.RoomIdentifier,
			.WorldEpoch = context.WorldEpoch,
			.AuthorityEpoch = context.AuthorityEpoch
		};
	}

	bool IsValidHostInput(const HostAuthorityPacket::InputCommand& command)
	{
		if (command.MoveX == std::numeric_limits<int8>::min() ||
			command.MoveZ == std::numeric_limits<int8>::min() ||
			command.AimPitch < -9000 || command.AimPitch > 9000 ||
			(command.HeldButtons & ~HostAuthorityPacket::KnownHeldButtons) != 0 ||
			(command.PressedButtons & ~HostAuthorityPacket::KnownPressedButtons) != 0)
		{
			return false;
		}

		const bool fire =
			(command.PressedButtons & HostAuthorityPacket::FirePressedButton) != 0;
		return fire == (command.ShotIdentifier != 0);
	}

	bool IsValidHostCharacter(
		const HostAuthorityPacket::CharacterStateRecord& record)
	{
		return IsCharacterEntityId(record.EntityIdentifier) &&
			(record.Flags & ~HostAuthorityPacket::KnownCharacterStateFlags) == 0 &&
			IsFiniteInRange(record.PositionX, MaximumAbsoluteCoordinate) &&
			IsFiniteInRange(record.PositionY, MaximumAbsoluteCoordinate) &&
			IsFiniteInRange(record.PositionZ, MaximumAbsoluteCoordinate) &&
			IsFiniteInRange(record.VisualYaw, MaximumAbsoluteCoordinate) &&
			IsFiniteInRange(record.MotorVelocityX, MaximumAbsoluteVelocity) &&
			IsFiniteInRange(record.MotorVelocityY, MaximumAbsoluteVelocity) &&
			IsFiniteInRange(record.MotorVelocityZ, MaximumAbsoluteVelocity) &&
			IsFiniteInRange(record.ExternalVelocityX, MaximumAbsoluteVelocity) &&
			IsFiniteInRange(record.ExternalVelocityY, MaximumAbsoluteVelocity) &&
			IsFiniteInRange(record.ExternalVelocityZ, MaximumAbsoluteVelocity);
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
	_pendingHostDatagrams.clear();
}

void UdpService::ClearHostAuthorityRoom(RoomId roomIdentifier)
{
	if (roomIdentifier == InvalidRoomId)
		return;
	std::lock_guard<std::mutex> lock(_bindingMutex);
	_pendingHostDatagrams.erase(roomIdentifier);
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
		if (room == nullptr || room->GetState() == RoomState::Finished)
			continue;
		if (room->IsHostAuthorityActive())
		{
			const auto host = _sessionManager.FindByPlayerId(room->GetHostPlayerId());
			if (host != nullptr && host->IsConnected())
				HostAuthorityHandler::HandleAuthorityHostStall(
					*host,
					room,
					GetTickCount());
			continue;
		}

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
		if (header.size == numOfBytes)
		{
			const auto identifier = static_cast<PacketIdentifier>(header.packetId);
			const auto* bytes = reinterpret_cast<const BYTE*>(event.Buffer.data());
			switch (identifier)
			{
			case PacketIdentifier::UpdateCharacterStateRequest:
				HandleCharacterState(event.Source, bytes, numOfBytes);
				break;
			case PacketIdentifier::PlayerInputBatchRequest:
				HandlePlayerInputBatch(event.Source, bytes, numOfBytes);
				break;
			case PacketIdentifier::HostWorldSnapshotRequest:
				HandleHostWorldSnapshot(event.Source, bytes, numOfBytes);
				break;
			default:
				break;
			}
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
		room->IsHostAuthorityActive() ||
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

void UdpService::HandlePlayerInputBatch(
	const sockaddr_in& source,
	const BYTE* bytes,
	std::size_t size)
{
	if (bytes == nullptr ||
		size < sizeof(HostAuthorityPacket::C2SPlayerInputBatchPrefix))
	{
		return;
	}

	HostAuthorityPacket::C2SPlayerInputBatchPrefix prefix{};
	std::memcpy(&prefix, bytes, sizeof(prefix));
	if (prefix.CommandCount == 0 ||
		prefix.CommandCount > HostAuthorityPacket::MaximumInputCommandsPerBatch ||
		size != sizeof(prefix) +
			static_cast<std::size_t>(prefix.CommandCount) *
				sizeof(HostAuthorityPacket::InputCommand))
	{
		return;
	}

	for (uint8 index = 0; index < prefix.CommandCount; ++index)
	{
		HostAuthorityPacket::InputCommand command{};
		std::memcpy(
			&command,
			bytes + sizeof(prefix) +
				static_cast<std::size_t>(index) * sizeof(command),
			sizeof(command));
		if (IsValidHostInput(command) == false)
			return;
	}

	BoundUdpSession binding{};
	if (TryGetOrBindSession(
		source,
		prefix.ActorEntityIdentifier,
		binding,
		prefix.Context.RoomIdentifier) == false)
	{
		return;
	}

	const auto room = RoomManager::GetInstance()->FindRoom(binding.RoomIdentifier);
	if (room == nullptr ||
		room->ValidateHostAuthorityInput(
			ToDomain(prefix.Context),
			binding.PlayerIdentifier,
			prefix.ActorEntityIdentifier) == false)
	{
		return;
	}

	// 겹치는 input history 자체는 허용하되, 동일 UDP datagram의 replay는 64칸
	// sequence window에서 제거합니다. 실제 명령 dedup은 호스트의 inputTick 버퍼가 맡습니다.
	if (TryAcceptSequence(
		source,
		binding.TcpSessionIdentifier,
		prefix.Header.sequence,
		true) == false)
	{
		return;
	}

	std::vector<BYTE> notification(bytes, bytes + size);
	UDPPacketHeader header{};
	std::memcpy(&header, notification.data(), sizeof(header));
	uint32 sequence = _hostAuthoritySequence.fetch_add(1) + 1;
	if (sequence == 0)
		sequence = _hostAuthoritySequence.fetch_add(1) + 1;
	SetUdpHeader(
		header,
		PacketIdentifier::PlayerInputBatchNotification,
		notification.size(),
		sequence);
	std::memcpy(notification.data(), &header, sizeof(header));
	SendOrQueueForHost(binding.RoomIdentifier, std::move(notification));
}

void UdpService::HandleHostWorldSnapshot(
	const sockaddr_in& source,
	const BYTE* bytes,
	std::size_t size)
{
	if (bytes == nullptr ||
		size < sizeof(HostAuthorityPacket::C2SHostWorldSnapshotPrefix))
	{
		return;
	}

	HostAuthorityPacket::C2SHostWorldSnapshotPrefix prefix{};
	std::memcpy(&prefix, bytes, sizeof(prefix));
	if (prefix.PartCount == 0 ||
		prefix.PartCount > HostAuthorityPacket::MaximumSnapshotParts ||
		prefix.PartIndex >= prefix.PartCount ||
		prefix.CharacterCount > HostAuthorityPacket::MaximumCharactersPerRoom ||
		size != sizeof(prefix) +
			static_cast<std::size_t>(prefix.CharacterCount) *
				sizeof(HostAuthorityPacket::CharacterStateRecord))
	{
		return;
	}

	const auto room = RoomManager::GetInstance()->FindRoom(prefix.Context.RoomIdentifier);
	if (room == nullptr)
		return;
	const PlayerId hostPlayerId = room->GetHostPlayerId();
	const EntityId hostEntityId = room->GetEntityId(hostPlayerId);
	if (hostPlayerId == InvalidPlayerId || hostEntityId == InvalidEntityId)
		return;

	BoundUdpSession binding{};
	if (TryGetOrBindSession(
		source,
		hostEntityId,
		binding,
		prefix.Context.RoomIdentifier) == false ||
		binding.PlayerIdentifier != hostPlayerId)
	{
		return;
	}
	if (TryAcceptSequence(
		source,
		binding.TcpSessionIdentifier,
		prefix.Header.sequence,
		true) == false)
	{
		return;
	}

	std::vector<EntityId> characterEntityIds;
	characterEntityIds.reserve(prefix.CharacterCount);
	std::unordered_set<EntityId> uniqueCharacterEntityIds;
	for (uint8 index = 0; index < prefix.CharacterCount; ++index)
	{
		HostAuthorityPacket::CharacterStateRecord record{};
		std::memcpy(
			&record,
			bytes + sizeof(prefix) +
				static_cast<std::size_t>(index) * sizeof(record),
			sizeof(record));
		if (IsValidHostCharacter(record) == false)
			return;
		if (uniqueCharacterEntityIds.insert(record.EntityIdentifier).second == false)
			return;
		characterEntityIds.push_back(record.EntityIdentifier);
	}

	const HostAuthorityMutationResult accepted = room->AcceptHostSnapshot(
		ToDomain(prefix.Context),
		binding.PlayerIdentifier,
		prefix.SnapshotIdentifier,
		prefix.HostTick,
		prefix.PartIndex,
		prefix.PartCount,
		characterEntityIds);
	if (accepted != HostAuthorityMutationResult::Accepted)
		return;

	FlushPendingForHost(binding.RoomIdentifier, binding.PlayerIdentifier);

	std::vector<BYTE> notification(bytes, bytes + size);
	UDPPacketHeader header{};
	std::memcpy(&header, notification.data(), sizeof(header));
	uint32 sequence = _hostAuthoritySequence.fetch_add(1) + 1;
	if (sequence == 0)
		sequence = _hostAuthoritySequence.fetch_add(1) + 1;
	SetUdpHeader(
		header,
		PacketIdentifier::WorldSnapshotNotification,
		notification.size(),
		sequence);
	std::memcpy(notification.data(), &header, sizeof(header));

	for (const sockaddr_in& endpoint : GetRoomEndpoints(binding.RoomIdentifier))
	{
		if (MakeEndpointKey(endpoint) == MakeEndpointKey(binding.Endpoint))
			continue;
		SendTo(endpoint, notification);
	}
}

bool UdpService::SendOrQueueForHost(
	RoomId roomIdentifier,
	std::vector<BYTE> bytes)
{
	const auto room = RoomManager::GetInstance()->FindRoom(roomIdentifier);
	if (room == nullptr)
		return false;
	const PlayerId hostPlayerId = room->GetHostPlayerId();
	const auto endpoint = GetPlayerEndpoint(hostPlayerId);
	if (endpoint.has_value())
		return SendTo(*endpoint, std::move(bytes));

	std::lock_guard<std::mutex> lock(_bindingMutex);
	auto& pending = _pendingHostDatagrams[roomIdentifier];
	if (pending.size() >= MaximumPendingHostDatagramsPerRoom)
		pending.pop_front();
	pending.push_back(std::move(bytes));
	return true;
}

void UdpService::FlushPendingForHost(
	RoomId roomIdentifier,
	PlayerId hostPlayerId)
{
	std::deque<std::vector<BYTE>> pending;
	sockaddr_in endpoint{};
	{
		std::lock_guard<std::mutex> lock(_bindingMutex);
		const auto endpointKey = _endpointByPlayer.find(hostPlayerId);
		if (endpointKey == _endpointByPlayer.end())
			return;
		const auto binding = _bindingsByEndpoint.find(endpointKey->second);
		if (binding == _bindingsByEndpoint.end() ||
			binding->second.RoomIdentifier != roomIdentifier)
		{
			return;
		}
		endpoint = binding->second.Endpoint;
		const auto queued = _pendingHostDatagrams.find(roomIdentifier);
		if (queued == _pendingHostDatagrams.end())
			return;
		pending = std::move(queued->second);
		_pendingHostDatagrams.erase(queued);
	}

	for (auto& datagram : pending)
		SendTo(endpoint, std::move(datagram));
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
	BoundUdpSession& binding,
	RoomId expectedRoomIdentifier)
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
			if (found->second.EntityIdentifier != entityIdentifier ||
				(expectedRoomIdentifier != InvalidRoomId &&
					found->second.RoomIdentifier != expectedRoomIdentifier))
				return false;
			binding = MakeBinding(found->second);
			return true;
		}
	}

	const auto resolved = ResolveSession(
		endpoint,
		entityIdentifier,
		expectedRoomIdentifier);
	if (resolved.has_value() == false)
		return false;

	std::lock_guard<std::mutex> lock(_bindingMutex);
	const auto concurrentlyBound = _bindingsByEndpoint.find(endpointKey);
	if (concurrentlyBound != _bindingsByEndpoint.end())
	{
		if (concurrentlyBound->second.EntityIdentifier != entityIdentifier ||
			(expectedRoomIdentifier != InvalidRoomId &&
				concurrentlyBound->second.RoomIdentifier != expectedRoomIdentifier))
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
	EntityId entityIdentifier,
	RoomId expectedRoomIdentifier) const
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
		if (expectedRoomIdentifier != InvalidRoomId &&
			player->GetNowRoomId() != expectedRoomIdentifier)
		{
			continue;
		}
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

std::optional<sockaddr_in> UdpService::GetPlayerEndpoint(
	PlayerId playerIdentifier) const
{
	std::lock_guard<std::mutex> lock(_bindingMutex);
	const auto endpoint = _endpointByPlayer.find(playerIdentifier);
	if (endpoint == _endpointByPlayer.end())
		return std::nullopt;
	const auto binding = _bindingsByEndpoint.find(endpoint->second);
	if (binding == _bindingsByEndpoint.end())
		return std::nullopt;
	return binding->second.Endpoint;
}

bool UdpService::TryAcceptSequence(
	const sockaddr_in& endpoint,
	uint64 tcpSessionIdentifier,
	uint32 sequence,
	bool allowReordering)
{
	std::lock_guard<std::mutex> lock(_bindingMutex);
	const auto found = _bindingsByEndpoint.find(MakeEndpointKey(endpoint));
	if (found == _bindingsByEndpoint.end() ||
		found->second.TcpSessionIdentifier != tcpSessionIdentifier)
	{
		return false;
	}

	BindingEntry& entry = found->second;
	if (entry.HasAcceptedSequence == false)
	{
		entry.HasAcceptedSequence = true;
		entry.LastAcceptedSequence = sequence;
		entry.AcceptedSequenceWindow = 1;
		return true;
	}

	// Legacy 좌표 업로드는 늦은 상태를 적용하면 위치가 되감기므로 최신 sequence만 받습니다.
	if (allowReordering == false)
	{
		if (IsNewerSequence(sequence, entry.LastAcceptedSequence) == false)
			return false;
		entry.LastAcceptedSequence = sequence;
		entry.AcceptedSequenceWindow = 1;
		return true;
	}

	// Host-authority UDP는 snapshot part 역순 도착을 허용하되 동일 datagram replay는
	// 거부합니다. uint32 wraparound는 signed delta로 비교합니다.
	const int32 delta = static_cast<int32>(sequence - entry.LastAcceptedSequence);
	if (delta > 0)
	{
		entry.AcceptedSequenceWindow = delta >= 64
			? uint64{ 1 }
			: (entry.AcceptedSequenceWindow << delta) | uint64{ 1 };
		entry.LastAcceptedSequence = sequence;
		return true;
	}
	if (delta == 0)
		return false;

	const uint32 distance = entry.LastAcceptedSequence - sequence;
	if (distance >= 64)
		return false;
	const uint64 bit = uint64{ 1 } << distance;
	if ((entry.AcceptedSequenceWindow & bit) != 0)
		return false;
	entry.AcceptedSequenceWindow |= bit;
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
