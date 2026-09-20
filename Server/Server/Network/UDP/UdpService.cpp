#include "pch.h"

#include "Network/UDP/UdpService.h"

#include "Model/Player/Player.h"
#include "Model/Room/Room.h"
#include "Model/Room/Managers/RoomManager.h"
#include "Network/Iocp/IocpCore.h"
#include "Network/Packet/UDPPacketHeader.h"
#include "Network/Socket/SocketUtils.h"
#include "Packets/HostAuthority/HostAuthorityPacket.h"
#include "Packets/PacketIdentifier.h"
#include "Application/HostAuthority/HostAuthorityRoomLifecycle.h"
#include "Network/Notifications/HostAuthorityBroadcaster.h"
#include "Session/ClientSession.h"
#include "Session/SessionManager.h"

#include <cmath>
#include <cstring>
#include <limits>
#include <mstcpip.h>
#include <unordered_set>

namespace
{
	constexpr float MaximumAbsoluteCoordinate = 100'000.0f;
	constexpr float MaximumAbsoluteVelocity = 1'000.0f;
	// UDP relay가 새 송신자가 되므로 datagram sequence도 서버가 다시 발급합니다.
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
	// NaN/Inf와 비정상적으로 큰 좌표를 relay 전에 차단합니다.
	bool IsFiniteInRange(float value, float maximumAbsoluteValue)
	{
		return std::isfinite(value) &&
			value >= -maximumAbsoluteValue &&
			value <= maximumAbsoluteValue;
	}
	// wire의 u32 RoomId를 현재 서버 도메인 RoomId로 옮기는 단일 경계입니다.
	HostAuthorityWorldContext ToDomain(
		const HostAuthorityPacket::WorldContext& context)
	{
		return {
			.RoomIdentifier = static_cast<RoomId>(context.RoomIdentifier),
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

	std::string_view FindInvalidHostCharacterField(
		const HostAuthorityPacket::CharacterStateRecord& record)
	{
		if (record.EntityIdentifier > std::numeric_limits<uint16>::max())
			return "entity_identifier";
		const EntityId entityIdentifier = static_cast<EntityId>(record.EntityIdentifier);
		if (IsCharacterEntityId(entityIdentifier) == false)
			return "entity_identifier";
		if ((record.Flags & ~HostAuthorityPacket::KnownCharacterStateFlags) != 0)
			return "flags";
		if (record.MovementMode > 3)
			return "movement_mode";
		if (!IsFiniteInRange(record.PositionX, MaximumAbsoluteCoordinate))
			return "position_x";
		if (!IsFiniteInRange(record.PositionY, MaximumAbsoluteCoordinate))
			return "position_y";
		if (!IsFiniteInRange(record.PositionZ, MaximumAbsoluteCoordinate))
			return "position_z";
		if (!IsFiniteInRange(record.VisualYaw, MaximumAbsoluteCoordinate))
			return "visual_yaw";
		if (!IsFiniteInRange(record.MotorVelocityX, MaximumAbsoluteVelocity))
			return "motor_velocity_x";
		if (!IsFiniteInRange(record.MotorVelocityY, MaximumAbsoluteVelocity))
			return "motor_velocity_y";
		if (!IsFiniteInRange(record.MotorVelocityZ, MaximumAbsoluteVelocity))
			return "motor_velocity_z";
		if (!IsFiniteInRange(record.ExternalVelocityX, MaximumAbsoluteVelocity))
			return "external_velocity_x";
		if (!IsFiniteInRange(record.ExternalVelocityY, MaximumAbsoluteVelocity))
			return "external_velocity_y";
		if (!IsFiniteInRange(record.ExternalVelocityZ, MaximumAbsoluteVelocity))
			return "external_velocity_z";
		return {};
	}

	bool IsValidHostBody(const HostAuthorityPacket::BodyStateRecord& record)
	{
		return record.EntityIdentifier != 0 &&
			(record.Flags & ~HostAuthorityPacket::KnownBodyStateFlags) == 0 &&
			IsFiniteInRange(record.PositionX, MaximumAbsoluteCoordinate) &&
			IsFiniteInRange(record.PositionY, MaximumAbsoluteCoordinate) &&
			IsFiniteInRange(record.PositionZ, MaximumAbsoluteCoordinate) &&
			IsFiniteInRange(record.RotationX, 1.0f) &&
			IsFiniteInRange(record.RotationY, 1.0f) &&
			IsFiniteInRange(record.RotationZ, 1.0f) &&
			IsFiniteInRange(record.RotationW, 1.0f) &&
			IsFiniteInRange(record.LinearVelocityX, MaximumAbsoluteVelocity) &&
			IsFiniteInRange(record.LinearVelocityY, MaximumAbsoluteVelocity) &&
			IsFiniteInRange(record.LinearVelocityZ, MaximumAbsoluteVelocity) &&
			IsFiniteInRange(record.AngularVelocityX, MaximumAbsoluteVelocity) &&
			IsFiniteInRange(record.AngularVelocityY, MaximumAbsoluteVelocity) &&
			IsFiniteInRange(record.AngularVelocityZ, MaximumAbsoluteVelocity);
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

void UdpService::ReportDiagnostic(
	DiagnosticKind kind,
	PacketIdentifier packetIdentifier,
	const sockaddr_in* endpoint,
	RoomId roomIdentifier,
	EntityId entityIdentifier,
	uint32 errorCode,
	std::string_view detail)
{
	const std::size_t index = static_cast<std::size_t>(kind);
	if (index >= _diagnosticBuckets.size())
		return;

	DiagnosticBucket& bucket = _diagnosticBuckets[index];
	const uint64 count = bucket.Count.fetch_add(1) + 1;
	const uint32 now = GetTickCount();
	uint32 lastLoggedAt = bucket.LastLoggedAt.load();
	if (lastLoggedAt != 0 && now - lastLoggedAt < 1'000)
		return;
	if (bucket.LastLoggedAt.compare_exchange_strong(lastLoggedAt, now) == false)
		return;

	std::string_view event = "udp_unknown_failure";
	switch (kind)
	{
	case DiagnosticKind::ReceiveCompletionFailed:
		event = "udp_receive_completion_failed";
		break;
	case DiagnosticKind::ReceiveRegistrationFailed:
		event = "udp_receive_registration_failed";
		break;
	case DiagnosticKind::SendCompletionFailed:
		event = "udp_send_completion_failed";
		break;
	case DiagnosticKind::SendRegistrationFailed:
		event = "udp_send_registration_failed";
		break;
	case DiagnosticKind::InputMalformed:
		event = "host_input_malformed";
		break;
	case DiagnosticKind::InputBindingRejected:
		event = "host_input_binding_rejected";
		break;
	case DiagnosticKind::InputContextRejected:
		event = "host_input_context_rejected";
		break;
	case DiagnosticKind::InputSequenceRejected:
		event = "host_input_sequence_rejected";
		break;
	case DiagnosticKind::InputRelayFailed:
		event = "host_input_relay_failed";
		break;
	case DiagnosticKind::SnapshotMalformed:
		event = "host_snapshot_malformed";
		break;
	case DiagnosticKind::SnapshotBindingRejected:
		event = "host_snapshot_binding_rejected";
		break;
	case DiagnosticKind::SnapshotSequenceRejected:
		event = "host_snapshot_sequence_rejected";
		break;
	case DiagnosticKind::SnapshotStateRejected:
		event = "host_snapshot_state_rejected";
		break;
	case DiagnosticKind::SnapshotRelayFailed:
		event = "host_snapshot_relay_failed";
		break;
	case DiagnosticKind::ClockBindingRejected:
		event = "host_clock_binding_rejected";
		break;
	case DiagnosticKind::ClockContextRejected:
		event = "host_clock_context_rejected";
		break;
	case DiagnosticKind::ClockSequenceRejected:
		event = "host_clock_sequence_rejected";
		break;
	case DiagnosticKind::ClockRelayFailed:
		event = "host_clock_relay_failed";
		break;
	default:
		break;
	}

	std::string message =
		"count=" + std::to_string(count) +
		" packet_id=" + std::to_string(static_cast<uint16>(packetIdentifier));
	if (endpoint != nullptr)
	{
		char address[INET_ADDRSTRLEN]{};
		const char* converted = InetNtopA(
			AF_INET,
			const_cast<IN_ADDR*>(&endpoint->sin_addr),
			address,
			static_cast<DWORD>(sizeof(address)));
		message += " endpoint=";
		message += converted != nullptr ? converted : "unknown";
		message += ":" + std::to_string(ntohs(endpoint->sin_port));
	}
	if (roomIdentifier != InvalidRoomId)
		message += " room_id=" + std::to_string(roomIdentifier);
	if (entityIdentifier != InvalidEntityId)
		message += " entity_id=" +
			std::to_string(static_cast<uint16>(entityIdentifier));
	if (errorCode != 0)
		message += " error_code=" + std::to_string(errorCode);
	if (detail.empty() == false)
		message += " " + std::string(detail);

	LogManager::ChannelWarn("host_authority", event, message);
}

void UdpService::RecordRoomActivity(RoomId roomIdentifier, bool snapshot)
{
	if (roomIdentifier == InvalidRoomId)
		return;
	const uint32 now = GetTickCount();
	std::lock_guard<std::mutex> lock(_bindingMutex);
	RoomActivity& activity = _roomActivity[roomIdentifier];
	if (activity.FirstAcceptedAt == 0)
		activity.FirstAcceptedAt = now;
	if (snapshot)
	{
		activity.LastSnapshotAcceptedAt = now;
		activity.AcceptedSnapshotCount++;
	}
	else
	{
		activity.LastInputAcceptedAt = now;
		activity.AcceptedInputCount++;
	}
}

void UdpService::ReportRoomSilence(RoomId roomIdentifier, uint32 now)
{
	constexpr uint32 SilenceThresholdMilliseconds = 3'000;
	constexpr uint32 RepeatIntervalMilliseconds = 5'000;

	bool inputSilent = false;
	bool snapshotSilent = false;
	uint32 inputSilence = 0;
	uint32 snapshotSilence = 0;
	uint64 inputCount = 0;
	uint64 snapshotCount = 0;
	{
		std::lock_guard<std::mutex> lock(_bindingMutex);
		const auto found = _roomActivity.find(roomIdentifier);
		if (found == _roomActivity.end())
			return;

		RoomActivity& activity = found->second;
		const uint32 inputBaseline = activity.LastInputAcceptedAt != 0
			? activity.LastInputAcceptedAt
			: activity.FirstAcceptedAt;
		const uint32 snapshotBaseline = activity.LastSnapshotAcceptedAt != 0
			? activity.LastSnapshotAcceptedAt
			: activity.FirstAcceptedAt;
		inputSilence = now - inputBaseline;
		snapshotSilence = now - snapshotBaseline;
		inputCount = activity.AcceptedInputCount;
		snapshotCount = activity.AcceptedSnapshotCount;

		if (inputSilence >= SilenceThresholdMilliseconds &&
			(activity.LastInputSilenceLoggedAt == 0 ||
				now - activity.LastInputSilenceLoggedAt >= RepeatIntervalMilliseconds))
		{
			activity.LastInputSilenceLoggedAt = now;
			inputSilent = true;
		}
		if (snapshotSilence >= SilenceThresholdMilliseconds &&
			(activity.LastSnapshotSilenceLoggedAt == 0 ||
				now - activity.LastSnapshotSilenceLoggedAt >= RepeatIntervalMilliseconds))
		{
			activity.LastSnapshotSilenceLoggedAt = now;
			snapshotSilent = true;
		}
	}

	if (inputSilent)
	{
		LogManager::ChannelError(
			"host_authority",
			"host_input_stream_silent",
			"room_id=" + std::to_string(roomIdentifier) +
			" silence_ms=" + std::to_string(inputSilence) +
			" accepted_count=" + std::to_string(inputCount));
	}
	if (snapshotSilent)
	{
		LogManager::ChannelError(
			"host_authority",
			"host_snapshot_stream_silent",
			"room_id=" + std::to_string(roomIdentifier) +
			" silence_ms=" + std::to_string(snapshotSilence) +
			" accepted_count=" + std::to_string(snapshotCount));
	}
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

	// Windows는 이전 UDP 송신 대상에서 ICMP Port Unreachable이 돌아오면 대기 중인
	// WSARecvFrom을 ERROR_PORT_UNREACHABLE(1234)로 완료할 수 있습니다. UDP 서버는
	// 여러 endpoint를 한 소켓에서 받으므로 이 알림이 32개 수신 슬롯을 연속 실패시키지
	// 않도록 connection-reset 보고를 비활성화합니다.
	BOOL reportPortUnreachable = FALSE;
	DWORD controlBytes = 0;
	if (WSAIoctl(
		_socket,
		SIO_UDP_CONNRESET,
		&reportPortUnreachable,
		sizeof(reportPortUnreachable),
		nullptr,
		0,
		&controlBytes,
		nullptr,
		nullptr) == SOCKET_ERROR)
	{
		Stop();
		return false;
	}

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
	_roomActivity.clear();
}

void UdpService::ClearHostAuthorityRoom(RoomId roomIdentifier)
{
	if (roomIdentifier == InvalidRoomId)
		return;
	std::lock_guard<std::mutex> lock(_bindingMutex);
	_pendingHostDatagrams.erase(roomIdentifier);
	_roomActivity.erase(roomIdentifier);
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

void UdpService::TickHostAuthority()
{
	if (_running.load() == false)
		return;

	const auto rooms = RoomManager::GetInstance()->GetRooms();
	for (const auto& room : rooms)
	{
		if (room == nullptr ||
			room->IsHostAuthorityActive() == false)
		{
			continue;
		}

		const uint32 now = GetTickCount();
		const auto host = _sessionManager.FindByPlayerId(room->GetHostPlayerId());
		if (room->IsWaitingRoomAuthorityActive())
		{
			if (host != nullptr && host->IsConnected())
			{
				const auto context = room->GetHostAuthorityContext();
				(void)room->PushJob([room, host, context]() {
					if (room->GetHostAuthorityContext() == context)
						HostAuthorityRoomLifecycle::HandleWaitingRoomMigrationTimeout(
							*host, room, GetTickCount());
				});
			}
			continue;
		}

		ReportRoomSilence(room->GetRoomId(), now);

		if (host != nullptr &&
			host->IsConnected())
		{
            const auto context = room->GetHostAuthorityContext();
            // Use execution time, not enqueue time: newer snapshots may arrive while queued.
            // A rejected periodic check is logged by Room and retried on the next tick.
            (void)room->PushJob([room, host, context]() {
                if (room->GetHostAuthorityContext() == context)
                    HostAuthorityRoomLifecycle::HandleAuthorityHostStall(*host, room, GetTickCount());
            });
		}

		// Network broadcast 주소가 아니라 같은 Room의 각 UDP endpoint로 동일 snapshot을 보냅니다.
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
	{
		auto* sendEvent = static_cast<SendEvent*>(event);
		if (errorCode != 0 || numOfBytes != sendEvent->Buffer.size())
		{
			PacketIdentifier identifier = static_cast<PacketIdentifier>(0);
			if (sendEvent->Buffer.size() >= sizeof(UDPPacketHeader))
			{
				UDPPacketHeader header{};
				std::memcpy(&header, sendEvent->Buffer.data(), sizeof(header));
				identifier = static_cast<PacketIdentifier>(header.packetId);
			}
			ReportDiagnostic(
				DiagnosticKind::SendCompletionFailed,
				identifier,
				&sendEvent->Destination,
				InvalidRoomId,
				InvalidEntityId,
				errorCode);
		}
		delete sendEvent;
		break;
	}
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
			ReportDiagnostic(
				DiagnosticKind::ReceiveRegistrationFailed,
				static_cast<PacketIdentifier>(0),
				nullptr,
				InvalidRoomId,
				InvalidEntityId,
				static_cast<uint32>(errorCode));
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
	if (errorCode != 0 && _running.load())
	{
		ReportDiagnostic(
			DiagnosticKind::ReceiveCompletionFailed,
			static_cast<PacketIdentifier>(0),
			&event.Source,
			InvalidRoomId,
			InvalidEntityId,
			errorCode);
	}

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
			case PacketIdentifier::C2SPlayerInputBatchRequest:
				HandlePlayerInputBatch(event.Source, bytes, numOfBytes);
				break;
			case PacketIdentifier::C2SHostWorldSnapshotRequest:
				HandleHostWorldSnapshot(event.Source, bytes, numOfBytes);
				break;
			case PacketIdentifier::C2SHostClockProbeRequest:
				HandleHostClockProbe(event.Source, bytes, numOfBytes);
				break;
			case PacketIdentifier::C2SHostClockReplyRequest:
				HandleHostClockReply(event.Source, bytes, numOfBytes);
				break;
			default:
				break;
			}
		}
	}

	if (_running.load())
		RegisterReceive(event);
}

// 2000 → 2001 C2S.
// 참가자가 적은 ActorEntityIdentifier는 신뢰하지 않습니다. UDP endpoint를 TCP
// session에 결합하고 Room이 보관한 EntityId와 일치할 때만 현재 호스트에게 전달합니다.
void UdpService::HandlePlayerInputBatch(
	const sockaddr_in& source,
	const BYTE* bytes,
	std::size_t size)
{
	if (bytes == nullptr ||
		size < sizeof(HostAuthorityPacket::C2SPlayerInputBatchPrefix))
	{
		ReportDiagnostic(
			DiagnosticKind::InputMalformed,
			PacketIdentifier::C2SPlayerInputBatchRequest,
			&source);
		return;
	}

	HostAuthorityPacket::C2SPlayerInputBatchPrefix prefix{};
	std::memcpy(&prefix, bytes, sizeof(prefix));
	if (prefix.ActorEntityIdentifier > std::numeric_limits<uint16>::max() ||
		prefix.CommandCount == 0 ||
		prefix.CommandCount > HostAuthorityPacket::MaximumInputCommandsPerBatch ||
		size != sizeof(prefix) +
			static_cast<std::size_t>(prefix.CommandCount) *
				sizeof(HostAuthorityPacket::InputCommand))
	{
		ReportDiagnostic(
			DiagnosticKind::InputMalformed,
			PacketIdentifier::C2SPlayerInputBatchRequest,
			&source,
			static_cast<RoomId>(prefix.Context.RoomIdentifier));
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
		{
			ReportDiagnostic(
				DiagnosticKind::InputMalformed,
				PacketIdentifier::C2SPlayerInputBatchRequest,
				&source,
				static_cast<RoomId>(prefix.Context.RoomIdentifier),
				static_cast<EntityId>(prefix.ActorEntityIdentifier));
			return;
		}
	}

	BoundUdpSession binding{};
	const EntityId actorEntityIdentifier =
		static_cast<EntityId>(prefix.ActorEntityIdentifier);
	if (TryGetOrBindSession(
		source,
		actorEntityIdentifier,
		binding,
		static_cast<RoomId>(prefix.Context.RoomIdentifier)) == false)
	{
		ReportDiagnostic(
			DiagnosticKind::InputBindingRejected,
			PacketIdentifier::C2SPlayerInputBatchRequest,
			&source,
			static_cast<RoomId>(prefix.Context.RoomIdentifier),
			actorEntityIdentifier);
		return;
	}

	const auto room = RoomManager::GetInstance()->FindRoom(binding.RoomIdentifier);
	const HostAuthorityInputValidationRequest validationRequest{
		.Context = ToDomain(prefix.Context),
		.PlayerIdentifier = binding.PlayerIdentifier,
		.ActorEntityIdentifier = actorEntityIdentifier
	};
	if (room == nullptr ||
		room->ValidateHostAuthorityInput(validationRequest) == false)
	{
		ReportDiagnostic(
			DiagnosticKind::InputContextRejected,
			PacketIdentifier::C2SPlayerInputBatchRequest,
			&source,
			binding.RoomIdentifier,
			actorEntityIdentifier);
		return;
	}

	// 겹치는 input history 자체는 유실 복구용이므로 허용하되, 동일 datagram replay는
	// 64칸 sequence window에서 제거합니다. 명령 단위 중복은 호스트의 inputTick이 제거합니다.
	if (TryAcceptSequence(
		source,
		binding.TcpSessionIdentifier,
		prefix.Header.sequence,
		true) == false)
	{
		ReportDiagnostic(
			DiagnosticKind::InputSequenceRejected,
			PacketIdentifier::C2SPlayerInputBatchRequest,
			&source,
			binding.RoomIdentifier,
			actorEntityIdentifier);
		return;
	}

	RecordRoomActivity(binding.RoomIdentifier, false);
	std::vector<BYTE> notification(bytes, bytes + size);
	UDPPacketHeader header{};
	std::memcpy(&header, notification.data(), sizeof(header));
	uint32 sequence = _hostAuthoritySequence.fetch_add(1) + 1;
	if (sequence == 0)
		sequence = _hostAuthoritySequence.fetch_add(1) + 1;
	SetUdpHeader(
		header,
		PacketIdentifier::S2CPlayerInputBatchNotification,
		notification.size(),
		sequence);
	std::memcpy(notification.data(), &header, sizeof(header));
	if (SendOrQueueForHost(binding.RoomIdentifier, std::move(notification)) == false)
	{
		ReportDiagnostic(
			DiagnosticKind::InputRelayFailed,
			PacketIdentifier::S2CPlayerInputBatchNotification,
			&source,
			binding.RoomIdentifier,
			actorEntityIdentifier);
	}
}

// 2002 → 2003 C2S → S2C.
// 서버는 "현재 권위 호스트가 현재 epoch에 보냈는가"와 schema/단조성만 검증합니다.
// 위치·충돌의 물리적 정당성은 Unity 호스트가 책임지며 relay 서버가 재시뮬레이션하지 않습니다.
void UdpService::HandleHostWorldSnapshot(
	const sockaddr_in& source,
	const BYTE* bytes,
	std::size_t size)
{
	if (bytes == nullptr ||
		size < sizeof(HostAuthorityPacket::C2SHostWorldSnapshotPrefix))
	{
		ReportDiagnostic(
			DiagnosticKind::SnapshotMalformed,
			PacketIdentifier::C2SHostWorldSnapshotRequest,
			&source);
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
				sizeof(HostAuthorityPacket::CharacterStateRecord) +
			static_cast<std::size_t>(prefix.BodyCount) *
				sizeof(HostAuthorityPacket::BodyStateRecord))
	{
		ReportDiagnostic(
			DiagnosticKind::SnapshotMalformed,
			PacketIdentifier::C2SHostWorldSnapshotRequest,
			&source,
			static_cast<RoomId>(prefix.Context.RoomIdentifier));
		return;
	}

	const auto room = RoomManager::GetInstance()->FindRoom(
		static_cast<RoomId>(prefix.Context.RoomIdentifier));
	if (room == nullptr)
	{
		ReportDiagnostic(
			DiagnosticKind::SnapshotStateRejected,
			PacketIdentifier::C2SHostWorldSnapshotRequest,
			&source,
			static_cast<RoomId>(prefix.Context.RoomIdentifier));
		return;
	}
	const PlayerId hostPlayerId = room->GetHostPlayerId();
	const EntityId hostEntityId = room->GetEntityId(hostPlayerId);
	if (hostPlayerId == InvalidPlayerId || hostEntityId == InvalidEntityId)
	{
		ReportDiagnostic(
			DiagnosticKind::SnapshotStateRejected,
			PacketIdentifier::C2SHostWorldSnapshotRequest,
			&source,
			static_cast<RoomId>(prefix.Context.RoomIdentifier));
		return;
	}

	BoundUdpSession binding{};
	if (TryGetOrBindSession(
		source,
		hostEntityId,
		binding,
		static_cast<RoomId>(prefix.Context.RoomIdentifier)) == false ||
		binding.PlayerIdentifier != hostPlayerId)
	{
		ReportDiagnostic(
			DiagnosticKind::SnapshotBindingRejected,
			PacketIdentifier::C2SHostWorldSnapshotRequest,
			&source,
			static_cast<RoomId>(prefix.Context.RoomIdentifier),
			hostEntityId);
		return;
	}
	if (TryAcceptSequence(
		source,
		binding.TcpSessionIdentifier,
		prefix.Header.sequence,
		true) == false)
	{
		ReportDiagnostic(
			DiagnosticKind::SnapshotSequenceRejected,
			PacketIdentifier::C2SHostWorldSnapshotRequest,
			&source,
			binding.RoomIdentifier,
			hostEntityId);
		return;
	}

	std::vector<EntityId> characterEntityIds;
	characterEntityIds.reserve(prefix.CharacterCount);
	std::vector<HostAuthorityCharacterMigrationSeed> characterSeeds;
	characterSeeds.reserve(prefix.CharacterCount);
	std::unordered_set<EntityId> uniqueCharacterEntityIds;
	for (uint8 index = 0; index < prefix.CharacterCount; ++index)
	{
		HostAuthorityPacket::CharacterStateRecord record{};
		std::memcpy(
			&record,
			bytes + sizeof(prefix) +
				static_cast<std::size_t>(index) * sizeof(record),
			sizeof(record));
		const std::string_view invalidField = FindInvalidHostCharacterField(record);
		if (invalidField.empty() == false)
		{
			ReportDiagnostic(
				DiagnosticKind::SnapshotMalformed,
				PacketIdentifier::C2SHostWorldSnapshotRequest,
				&source,
				binding.RoomIdentifier,
				static_cast<EntityId>(record.EntityIdentifier),
				0,
				"host_tick=" + std::to_string(prefix.HostTick) +
				" invalid_field=" + std::string(invalidField));
			return;
		}
		const EntityId entityIdentifier = static_cast<EntityId>(record.EntityIdentifier);
		if (uniqueCharacterEntityIds.insert(entityIdentifier).second == false)
		{
			ReportDiagnostic(
				DiagnosticKind::SnapshotMalformed,
				PacketIdentifier::C2SHostWorldSnapshotRequest,
				&source,
				binding.RoomIdentifier,
				hostEntityId);
			return;
		}
		characterEntityIds.push_back(entityIdentifier);
		characterSeeds.push_back(HostAuthorityCharacterMigrationSeed{
			.EntityIdentifier = entityIdentifier,
			.PositionX = record.PositionX,
			.PositionY = record.PositionY,
			.PositionZ = record.PositionZ,
			.VisualYaw = record.VisualYaw
		});
	}

	std::unordered_set<uint32> uniqueBodyEntityIds;
	const std::size_t bodyOffset = sizeof(prefix) +
		static_cast<std::size_t>(prefix.CharacterCount) *
			sizeof(HostAuthorityPacket::CharacterStateRecord);
	for (uint8 index = 0; index < prefix.BodyCount; ++index)
	{
		HostAuthorityPacket::BodyStateRecord record{};
		std::memcpy(
			&record,
			bytes + bodyOffset +
				static_cast<std::size_t>(index) * sizeof(record),
			sizeof(record));
		if (IsValidHostBody(record) == false ||
			uniqueBodyEntityIds.insert(record.EntityIdentifier).second == false)
		{
			ReportDiagnostic(
				DiagnosticKind::SnapshotMalformed,
				PacketIdentifier::C2SHostWorldSnapshotRequest,
				&source,
				binding.RoomIdentifier,
				hostEntityId);
			return;
		}
	}

	const HostAuthoritySnapshotRequest request{
		.Context = ToDomain(prefix.Context),
		.HostPlayerId = binding.PlayerIdentifier,
		.SnapshotId = prefix.SnapshotIdentifier,
		.HostTick = prefix.HostTick,
		.PartIndex = prefix.PartIndex,
		.PartCount = prefix.PartCount,
		.CharacterEntityIds = characterEntityIds,
		.CharacterSeeds = characterSeeds
	};
	const HostAuthorityMutationResult accepted =
		room->AcceptHostSnapshot(request);
	if (accepted != HostAuthorityMutationResult::Accepted)
	{
		if (accepted == HostAuthorityMutationResult::Rejected)
		{
			ReportDiagnostic(
				DiagnosticKind::SnapshotStateRejected,
				PacketIdentifier::C2SHostWorldSnapshotRequest,
				&source,
				binding.RoomIdentifier,
				hostEntityId);
		}
		return;
	}

	RecordRoomActivity(binding.RoomIdentifier, true);
	FlushPendingForHost(binding.RoomIdentifier, binding.PlayerIdentifier);

	std::vector<BYTE> notification(bytes, bytes + size);
	UDPPacketHeader header{};
	std::memcpy(&header, notification.data(), sizeof(header));
	uint32 sequence = _hostAuthoritySequence.fetch_add(1) + 1;
	if (sequence == 0)
		sequence = _hostAuthoritySequence.fetch_add(1) + 1;
	SetUdpHeader(
		header,
		PacketIdentifier::S2CWorldSnapshotNotification,
		notification.size(),
		sequence);
	std::memcpy(notification.data(), &header, sizeof(header));

	for (const sockaddr_in& endpoint : GetRoomEndpoints(binding.RoomIdentifier))
	{
		if (SendTo(endpoint, notification) == false)
		{
			ReportDiagnostic(
				DiagnosticKind::SnapshotRelayFailed,
				PacketIdentifier::S2CWorldSnapshotNotification,
				&endpoint,
				binding.RoomIdentifier,
				hostEntityId);
		}
	}
}

// 2505 → 2506 C2S → S2C.
// 요청 actor를 UDP endpoint의 TCP 세션과 대조한 뒤 현재 권위 호스트에게만 전달합니다.
void UdpService::HandleHostClockProbe(
	const sockaddr_in& source,
	const BYTE* bytes,
	std::size_t size)
{
	if (bytes == nullptr || size != sizeof(HostAuthorityPacket::HostClockProbePacket))
		return;

	HostAuthorityPacket::HostClockProbePacket packet{};
	std::memcpy(&packet, bytes, sizeof(packet));
	if (packet.ActorEntityIdentifier > std::numeric_limits<uint16>::max())
		return;

	const EntityId actorEntityIdentifier =
		static_cast<EntityId>(packet.ActorEntityIdentifier);
	BoundUdpSession binding{};
	if (TryGetOrBindSession(
		source,
		actorEntityIdentifier,
		binding,
		static_cast<RoomId>(packet.Context.RoomIdentifier)) == false)
	{
		ReportDiagnostic(
			DiagnosticKind::ClockBindingRejected,
			PacketIdentifier::C2SHostClockProbeRequest,
			&source,
			static_cast<RoomId>(packet.Context.RoomIdentifier),
			actorEntityIdentifier);
		return;
	}

	const auto room = RoomManager::GetInstance()->FindRoom(binding.RoomIdentifier);
	const HostAuthorityInputValidationRequest validationRequest{
		.Context = ToDomain(packet.Context),
		.PlayerIdentifier = binding.PlayerIdentifier,
		.ActorEntityIdentifier = actorEntityIdentifier
	};
	if (room == nullptr ||
		room->ValidateHostAuthorityInput(validationRequest) == false)
	{
		ReportDiagnostic(
			DiagnosticKind::ClockContextRejected,
			PacketIdentifier::C2SHostClockProbeRequest,
			&source,
			binding.RoomIdentifier,
			actorEntityIdentifier);
		return;
	}
	if (TryAcceptSequence(
			source,
			binding.TcpSessionIdentifier,
			packet.Header.sequence,
			true) == false)
	{
		ReportDiagnostic(
			DiagnosticKind::ClockSequenceRejected,
			PacketIdentifier::C2SHostClockProbeRequest,
			&source,
			binding.RoomIdentifier,
			actorEntityIdentifier);
		return;
	}

	const auto hostEndpoint = GetPlayerEndpoint(room->GetHostPlayerId());
	if (hostEndpoint.has_value() == false)
	{
		ReportDiagnostic(
			DiagnosticKind::ClockRelayFailed,
			PacketIdentifier::S2CHostClockProbeNotification,
			&source,
			binding.RoomIdentifier,
			actorEntityIdentifier);
		return;
	}

	std::vector<BYTE> notification(bytes, bytes + size);
	uint32 sequence = _hostAuthoritySequence.fetch_add(1) + 1;
	if (sequence == 0)
		sequence = _hostAuthoritySequence.fetch_add(1) + 1;
	SetUdpHeader(
		packet.Header,
		PacketIdentifier::S2CHostClockProbeNotification,
		notification.size(),
		sequence);
	std::memcpy(notification.data(), &packet.Header, sizeof(packet.Header));
	if (SendTo(*hostEndpoint, std::move(notification)) == false)
	{
		ReportDiagnostic(
			DiagnosticKind::ClockRelayFailed,
			PacketIdentifier::S2CHostClockProbeNotification,
			&*hostEndpoint,
			binding.RoomIdentifier,
			actorEntityIdentifier);
	}
}

// 2507 → 2508 C2S → S2C.
// 단조 시계 값은 Unity 호스트가 만들고, relay는 현재 host/epoch와 목적 actor만 검증합니다.
void UdpService::HandleHostClockReply(
	const sockaddr_in& source,
	const BYTE* bytes,
	std::size_t size)
{
	if (bytes == nullptr || size != sizeof(HostAuthorityPacket::HostClockReplyPacket))
		return;

	HostAuthorityPacket::HostClockReplyPacket packet{};
	std::memcpy(&packet, bytes, sizeof(packet));
	if (packet.ActorEntityIdentifier > std::numeric_limits<uint16>::max() ||
		packet.HostSendMicroseconds < packet.HostReceiveMicroseconds ||
		packet.HostSendMicroseconds < packet.HostTickEndMicroseconds)
	{
		return;
	}

	const RoomId roomIdentifier = static_cast<RoomId>(packet.Context.RoomIdentifier);
	const auto room = RoomManager::GetInstance()->FindRoom(roomIdentifier);
	if (room == nullptr)
		return;

	const PlayerId hostPlayerIdentifier = room->GetHostPlayerId();
	const EntityId hostEntityIdentifier = room->GetEntityId(hostPlayerIdentifier);
	if (hostPlayerIdentifier == InvalidPlayerId || hostEntityIdentifier == InvalidEntityId)
		return;

	BoundUdpSession binding{};
	if (TryGetOrBindSession(
		source,
		hostEntityIdentifier,
		binding,
		roomIdentifier) == false ||
		binding.PlayerIdentifier != hostPlayerIdentifier)
	{
		ReportDiagnostic(
			DiagnosticKind::ClockBindingRejected,
			PacketIdentifier::C2SHostClockReplyRequest,
			&source,
			roomIdentifier,
			hostEntityIdentifier);
		return;
	}
	const HostAuthoritySourceValidationRequest validationRequest{
		.Context = ToDomain(packet.Context),
		.PlayerIdentifier = binding.PlayerIdentifier,
		.Requirement = HostAuthoritySourceRequirement::CurrentHost
	};
	if (room->ValidateHostAuthoritySource(validationRequest) == false)
	{
		ReportDiagnostic(
			DiagnosticKind::ClockContextRejected,
			PacketIdentifier::C2SHostClockReplyRequest,
			&source,
			roomIdentifier,
			hostEntityIdentifier);
		return;
	}
	if (TryAcceptSequence(
			source,
			binding.TcpSessionIdentifier,
			packet.Header.sequence,
			true) == false)
	{
		ReportDiagnostic(
			DiagnosticKind::ClockSequenceRejected,
			PacketIdentifier::C2SHostClockReplyRequest,
			&source,
			roomIdentifier,
			hostEntityIdentifier);
		return;
	}

	const EntityId actorEntityIdentifier =
		static_cast<EntityId>(packet.ActorEntityIdentifier);
	const PlayerId targetPlayerIdentifier = room->GetPlayerId(actorEntityIdentifier);
	if (targetPlayerIdentifier == InvalidPlayerId)
	{
		ReportDiagnostic(
			DiagnosticKind::ClockRelayFailed,
			PacketIdentifier::S2CHostClockProbeResponse,
			&source,
			roomIdentifier,
			actorEntityIdentifier);
		return;
	}
	const auto targetEndpoint = GetPlayerEndpoint(targetPlayerIdentifier);
	if (targetEndpoint.has_value() == false)
	{
		ReportDiagnostic(
			DiagnosticKind::ClockRelayFailed,
			PacketIdentifier::S2CHostClockProbeResponse,
			&source,
			roomIdentifier,
			actorEntityIdentifier);
		return;
	}

	std::vector<BYTE> response(bytes, bytes + size);
	uint32 sequence = _hostAuthoritySequence.fetch_add(1) + 1;
	if (sequence == 0)
		sequence = _hostAuthoritySequence.fetch_add(1) + 1;
	SetUdpHeader(
		packet.Header,
		PacketIdentifier::S2CHostClockProbeResponse,
		response.size(),
		sequence);
	std::memcpy(response.data(), &packet.Header, sizeof(packet.Header));
	if (SendTo(*targetEndpoint, std::move(response)) == false)
	{
		ReportDiagnostic(
			DiagnosticKind::ClockRelayFailed,
			PacketIdentifier::S2CHostClockProbeResponse,
			&*targetEndpoint,
			roomIdentifier,
			actorEntityIdentifier);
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
			PacketIdentifier identifier = static_cast<PacketIdentifier>(0);
			if (event->Buffer.size() >= sizeof(UDPPacketHeader))
			{
				UDPPacketHeader header{};
				std::memcpy(&header, event->Buffer.data(), sizeof(header));
				identifier = static_cast<PacketIdentifier>(header.packetId);
			}
			ReportDiagnostic(
				DiagnosticKind::SendRegistrationFailed,
				identifier,
				&event->Destination,
				InvalidRoomId,
				InvalidEntityId,
				static_cast<uint32>(errorCode));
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
