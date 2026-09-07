#include "pch.h"

#include "Handler/HostAuthority/HostAuthorityHandler.h"

#include "Handler/Utils/PacketUtils.h"
#include "Model/Player/Player.h"
#include "Model/Room/Room.h"
#include "Model/Room/RoomManager.h"
#include "Network/UDP/UdpService.h"
#include "Packets/PacketIdentifier.h"
#include "Packets/PacketResultCode.h"
#include "Session/ClientSession.h"
#include "Session/SessionManager.h"

#include <cmath>
#include <cstring>
#include <string>
#include <type_traits>

namespace
{
	struct SessionRoom
	{
		std::shared_ptr<Player> Player;
		std::shared_ptr<Room> Room;
		PlayerId PlayerIdentifier = InvalidPlayerId;
	};

	SessionRoom ResolveSessionRoom(ClientSession& session)
	{
		SessionRoom resolved{};
		resolved.Player = session.GetPlayer();
		if (resolved.Player == nullptr)
			return resolved;
		resolved.PlayerIdentifier = resolved.Player->GetPlayerId();
		const RoomId roomId = resolved.Player->GetNowRoomId();
		if (roomId != InvalidRoomId)
			resolved.Room = RoomManager::GetInstance()->FindRoom(roomId);
		return resolved;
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

	HostAuthorityPacket::WorldContext ToWire(
		const HostAuthorityWorldContext& context)
	{
		return {
			.RoomIdentifier = context.RoomIdentifier,
			.WorldEpoch = context.WorldEpoch,
			.AuthorityEpoch = context.AuthorityEpoch
		};
	}

	template <typename Value>
	uint64 Fingerprint(const Value& value)
	{
		static_assert(std::is_trivially_copyable_v<Value>);
		const auto* bytes = reinterpret_cast<const BYTE*>(&value);
		uint64 hash = 14695981039346656037ull;
		for (std::size_t index = 0; index < sizeof(Value); ++index)
		{
			hash ^= bytes[index];
			hash *= 1099511628211ull;
		}
		return hash;
	}

	template <typename Packet>
	void BroadcastFixed(
		ClientSession& source,
		const std::shared_ptr<Room>& room,
		PlayerId excludedPlayerId,
		PacketIdentifier identifier,
		const Packet& packet)
	{
		if (room == nullptr)
			return;
		for (const PlayerId playerId : room->GetPlayerIds())
		{
			if (playerId == excludedPlayerId)
				continue;
			const auto target = source.GetSessionManager().FindByPlayerId(playerId);
			if (target != nullptr && target->IsConnected())
				PacketUtils::SendFixed(*target, identifier, packet);
		}
	}

	bool IsFinite(float value)
	{
		return std::isfinite(value);
	}

	bool IsValidSpawn(const HostAuthorityPacket::ObjectSpawnRecord& record)
	{
		if (record.EntityIdentifier == InvalidEntityId ||
			record.PrefabDefinitionIdentifier == 0)
		{
			return false;
		}
		if (IsFinite(record.PositionX) == false ||
			IsFinite(record.PositionY) == false ||
			IsFinite(record.PositionZ) == false ||
			IsFinite(record.RotationX) == false ||
			IsFinite(record.RotationY) == false ||
			IsFinite(record.RotationZ) == false ||
			IsFinite(record.RotationW) == false)
		{
			return false;
		}

		const float magnitude =
			record.RotationX * record.RotationX +
			record.RotationY * record.RotationY +
			record.RotationZ * record.RotationZ +
			record.RotationW * record.RotationW;
		return magnitude >= 0.98f && magnitude <= 1.02f;
	}

	void LogRelayRejected(
		std::string_view operation,
		PlayerId playerId,
		RoomId roomId)
	{
		LogManager::ChannelWarn(
			"host_authority",
			operation,
			"player_id=" + std::to_string(playerId) +
			" room_id=" + std::to_string(roomId));
	}

	void BroadcastSimulationEnded(
		ClientSession& source,
		const std::shared_ptr<Room>& room,
		const HostAuthorityWorldContext& context,
		HostAuthorityPacket::SimulationEndReason reason,
		PlayerId excludedPlayerId)
	{
		HostAuthorityPacket::S2CSimulationEndedNotificationPacket notification{};
		notification.Context = ToWire(context);
		notification.Reason = reason;
		BroadcastFixed(
			source,
			room,
			excludedPlayerId,
			PacketIdentifier::SimulationEndedNotification,
			notification);
	}
}

bool HostAuthorityHandler::HandleProtocolCapability(
	ClientSession& session,
	const HostAuthorityPacket::C2SProtocolCapabilityRequestPacket& packet)
{
	const bool supported =
		packet.RequestedProtocolVersion == HostAuthorityPacket::ProtocolVersion &&
		packet.RequestedSchemaVersion == HostAuthorityPacket::SchemaVersion &&
		packet.RequestedSchemaHash == HostAuthorityPacket::SchemaHash;
	session.SetHostAuthorityCapability(supported);

	HostAuthorityPacket::S2CProtocolCapabilityResponsePacket response{};
	response.Result = static_cast<uint16>(supported
		? PacketResultCode::Success
		: PacketResultCode::InvalidPacket);
	response.NegotiatedProtocolVersion = HostAuthorityPacket::ProtocolVersion;
	response.NegotiatedSchemaVersion = HostAuthorityPacket::SchemaVersion;
	response.NegotiatedSchemaHash = HostAuthorityPacket::SchemaHash;
	PacketUtils::SendFixed(
		session,
		PacketIdentifier::ProtocolCapabilityResponse,
		response);
	return true;
}

bool HostAuthorityHandler::HandleSimulationReady(
	ClientSession& session,
	const HostAuthorityPacket::C2SSimulationReadyRequestPacket& packet)
{
	const SessionRoom resolved = ResolveSessionRoom(session);
	if (resolved.Room == nullptr || session.HasHostAuthorityCapability() == false)
		return false;

	const auto sessionRef =
		std::static_pointer_cast<ClientSession>(session.shared_from_this());
	const auto room = resolved.Room;
	const PlayerId playerId = resolved.PlayerIdentifier;
	return room->PushJob([sessionRef, room, playerId, packet]()
	{
		bool simulationStarted = false;
		uint32 randomSeed = 0;
		if (room->AcceptHostSimulationReady(
			ToDomain(packet.Context),
			playerId,
			packet.ContentHash,
			simulationStarted,
			randomSeed) == false || simulationStarted == false)
		{
			return;
		}

		HostAuthorityPacket::S2CSimulationStartedNotificationPacket notification{};
		notification.Context = packet.Context;
		notification.StartHostTick = 1;
		notification.RandomSeed = randomSeed;
		BroadcastFixed(
			*sessionRef,
			room,
			InvalidPlayerId,
			PacketIdentifier::SimulationStartedNotification,
			notification);
		room->SetState(RoomState::Playing);
	});
}

bool HostAuthorityHandler::HandleCharacterInteraction(
	ClientSession& session,
	const HostAuthorityPacket::C2SCharacterInteractionRequestPacket& packet)
{
	const SessionRoom resolved = ResolveSessionRoom(session);
	if (resolved.Player == nullptr || resolved.Room == nullptr)
	{
		HostAuthorityPacket::S2CCharacterInteractionResponsePacket response{};
		response.Result = static_cast<uint16>(PacketResultCode::NotInRoom);
		response.Action = packet.Action;
		PacketUtils::SendFixed(
			session,
			PacketIdentifier::CharacterInteractionResponse,
			response);
		return true;
	}

	const auto sessionRef =
		std::static_pointer_cast<ClientSession>(session.shared_from_this());
	const auto room = resolved.Room;
	const PlayerId playerId = resolved.PlayerIdentifier;
	return room->PushJob([sessionRef, room, playerId, packet]()
	{
		PacketResultCode result = PacketResultCode::Success;
		if (packet.Action == HostAuthorityPacket::CharacterActionState::None ||
			static_cast<uint8>(packet.Action) >
				static_cast<uint8>(HostAuthorityPacket::CharacterActionState::Emote) ||
			static_cast<uint8>(packet.TargetKind) >
				static_cast<uint8>(HostAuthorityPacket::InteractionTargetKind::WorldObject))
		{
			result = PacketResultCode::InvalidPacket;
		}
		else if (room->Contains(playerId) == false)
		{
			result = PacketResultCode::NotInRoom;
		}
		else if (packet.TargetKind !=
			HostAuthorityPacket::InteractionTargetKind::Player ||
			packet.TargetIdentifier == InvalidPlayerId ||
			room->Contains(packet.TargetIdentifier) == false)
		{
			// WorldObject는 ID/소유권 계약이 연결될 때까지 예약 상태입니다.
			result = PacketResultCode::InvalidState;
		}

		HostAuthorityPacket::S2CCharacterInteractionResponsePacket response{};
		response.Result = static_cast<uint16>(result);
		response.Action = packet.Action;
		PacketUtils::SendFixed(
			*sessionRef,
			PacketIdentifier::CharacterInteractionResponse,
			response);
		if (result != PacketResultCode::Success)
			return;

		HostAuthorityPacket::S2CCharacterInteractionNotificationPacket notification{};
		notification.ActorEntityIdentifier = room->GetEntityId(playerId);
		notification.TargetKind = packet.TargetKind;
		notification.TargetIdentifier = packet.TargetIdentifier;
		notification.Action = packet.Action;
		BroadcastFixed(
			*sessionRef,
			room,
			InvalidPlayerId,
			PacketIdentifier::CharacterInteractionNotification,
			notification);
	});
}

bool HostAuthorityHandler::HandleObjectSpawn(
	ClientSession& session,
	const HostAuthorityPacket::HostObjectSpawnPacket& packet)
{
	const SessionRoom resolved = ResolveSessionRoom(session);
	if (resolved.Room == nullptr || IsValidSpawn(packet.Record) == false)
		return false;

	const auto sessionRef =
		std::static_pointer_cast<ClientSession>(session.shared_from_this());
	const auto room = resolved.Room;
	const PlayerId playerId = resolved.PlayerIdentifier;
	return room->PushJob([sessionRef, room, playerId, packet]()
	{
		const HostAuthorityMutationResult result = room->AcceptHostObjectSpawn(
			ToDomain(packet.Context),
			playerId,
			packet.Record.EntityIdentifier,
			packet.Record.OwnerEntityIdentifier,
			packet.Record.SpawnRevision,
			Fingerprint(packet.Record));
		if (result == HostAuthorityMutationResult::Rejected)
		{
			LogRelayRejected("object_spawn_rejected", playerId, room->GetRoomId());
			return;
		}
		if (result == HostAuthorityMutationResult::Duplicate)
			return;

		HostAuthorityPacket::HostObjectSpawnPacket notification = packet;
		BroadcastFixed(
			*sessionRef,
			room,
			playerId,
			PacketIdentifier::ObjectSpawnNotification,
			notification);
	});
}

bool HostAuthorityHandler::HandleObjectDespawn(
	ClientSession& session,
	const HostAuthorityPacket::HostObjectDespawnPacket& packet)
{
	const SessionRoom resolved = ResolveSessionRoom(session);
	if (resolved.Room == nullptr || packet.Record.EntityIdentifier == InvalidEntityId)
		return false;

	const auto sessionRef =
		std::static_pointer_cast<ClientSession>(session.shared_from_this());
	const auto room = resolved.Room;
	const PlayerId playerId = resolved.PlayerIdentifier;
	return room->PushJob([sessionRef, room, playerId, packet]()
	{
		const HostAuthorityMutationResult result = room->AcceptHostObjectDespawn(
			ToDomain(packet.Context),
			playerId,
			packet.Record.EntityIdentifier,
			packet.Record.StateRevision,
			Fingerprint(packet.Record));
		if (result != HostAuthorityMutationResult::Accepted)
			return;

		HostAuthorityPacket::HostObjectDespawnPacket notification = packet;
		BroadcastFixed(
			*sessionRef,
			room,
			playerId,
			PacketIdentifier::ObjectDespawnNotification,
			notification);
	});
}

bool HostAuthorityHandler::HandleStateEffectApply(
	ClientSession& session,
	const HostAuthorityPacket::HostStateEffectApplyPacket& packet)
{
	const SessionRoom resolved = ResolveSessionRoom(session);
	if (resolved.Room == nullptr || packet.Record.EffectInstanceIdentifier == 0 ||
		packet.Record.TargetEntityIdentifier == InvalidEntityId ||
		packet.Record.DefinitionIdentifier == 0 ||
		(packet.Record.EndTick != 0 && packet.Record.EndTick < packet.Record.StartTick))
	{
		return false;
	}

	const auto sessionRef =
		std::static_pointer_cast<ClientSession>(session.shared_from_this());
	const auto room = resolved.Room;
	const PlayerId playerId = resolved.PlayerIdentifier;
	return room->PushJob([sessionRef, room, playerId, packet]()
	{
		const HostAuthorityMutationResult result = room->AcceptHostStateEffect(
			ToDomain(packet.Context),
			playerId,
			packet.Record.EffectInstanceIdentifier,
			packet.Record.TargetEntityIdentifier,
			packet.Record.SourceEntityIdentifier,
			Fingerprint(packet.Record));
		if (result != HostAuthorityMutationResult::Accepted)
			return;

		HostAuthorityPacket::HostStateEffectApplyPacket notification = packet;
		BroadcastFixed(
			*sessionRef,
			room,
			playerId,
			PacketIdentifier::StateEffectAppliedNotification,
			notification);
	});
}

bool HostAuthorityHandler::HandleStateEffectRemove(
	ClientSession& session,
	const HostAuthorityPacket::HostStateEffectRemovePacket& packet)
{
	const SessionRoom resolved = ResolveSessionRoom(session);
	if (resolved.Room == nullptr || packet.Record.EffectInstanceIdentifier == 0 ||
		packet.Record.TargetEntityIdentifier == InvalidEntityId)
	{
		return false;
	}

	const auto sessionRef =
		std::static_pointer_cast<ClientSession>(session.shared_from_this());
	const auto room = resolved.Room;
	const PlayerId playerId = resolved.PlayerIdentifier;
	return room->PushJob([sessionRef, room, playerId, packet]()
	{
		const HostAuthorityMutationResult result = room->AcceptHostStateEffectRemoval(
			ToDomain(packet.Context),
			playerId,
			packet.Record.EffectInstanceIdentifier,
			packet.Record.TargetEntityIdentifier,
			Fingerprint(packet.Record));
		if (result != HostAuthorityMutationResult::Accepted)
			return;

		HostAuthorityPacket::HostStateEffectRemovePacket notification = packet;
		BroadcastFixed(
			*sessionRef,
			room,
			playerId,
			PacketIdentifier::StateEffectRemovedNotification,
			notification);
	});
}

bool HostAuthorityHandler::HandleGameLifecycle(
	ClientSession& session,
	const HostAuthorityPacket::HostGameLifecyclePacket& packet)
{
	const SessionRoom resolved = ResolveSessionRoom(session);
	if (resolved.Room == nullptr ||
		static_cast<uint8>(packet.Record.Phase) >
			static_cast<uint8>(HostAuthorityPacket::GamePhase::Teardown))
	{
		return false;
	}

	const auto sessionRef =
		std::static_pointer_cast<ClientSession>(session.shared_from_this());
	const auto room = resolved.Room;
	const PlayerId playerId = resolved.PlayerIdentifier;
	return room->PushJob([sessionRef, room, playerId, packet]()
	{
		const HostAuthorityMutationResult result = room->AcceptHostLifecycle(
			ToDomain(packet.Context),
			playerId,
			packet.Record.LifecycleRevision,
			static_cast<uint8>(packet.Record.Phase),
			Fingerprint(packet.Record));
		if (result != HostAuthorityMutationResult::Accepted)
			return;

		HostAuthorityPacket::HostGameLifecyclePacket notification = packet;
		BroadcastFixed(
			*sessionRef,
			room,
			playerId,
			PacketIdentifier::GameLifecycleNotification,
			notification);

		if (packet.Record.Phase == HostAuthorityPacket::GamePhase::Playing)
			room->SetState(RoomState::Playing);
		else if (packet.Record.Phase == HostAuthorityPacket::GamePhase::Teardown)
		{
			HostAuthorityEndedInfo ended{};
			if (room->EndHostAuthority(playerId, ended))
			{
				BroadcastSimulationEnded(
					*sessionRef,
					room,
					ended.Context,
					HostAuthorityPacket::SimulationEndReason::Normal,
					InvalidPlayerId);
				sessionRef->GetUdpService().ClearHostAuthorityRoom(room->GetRoomId());
			}
		}
	});
}

bool HostAuthorityHandler::HandleGameLifecycleReady(
	ClientSession& session,
	const HostAuthorityPacket::C2SGameLifecycleReadyPacket& packet)
{
	const SessionRoom resolved = ResolveSessionRoom(session);
	if (resolved.Room == nullptr || packet.IsReady > 1)
		return false;

	const auto sessionRef =
		std::static_pointer_cast<ClientSession>(session.shared_from_this());
	const auto room = resolved.Room;
	const PlayerId playerId = resolved.PlayerIdentifier;
	return room->PushJob([sessionRef, room, playerId, packet]()
	{
		EntityId actorEntityId = InvalidEntityId;
		if (room->AcceptHostLifecycleReady(
			ToDomain(packet.Context),
			playerId,
			packet.LifecycleRevision,
			packet.BaselineRevision,
			packet.IsReady != 0,
			actorEntityId) == false)
		{
			return;
		}

		const auto host = sessionRef->GetSessionManager().FindByPlayerId(
			room->GetHostPlayerId());
		if (host == nullptr || host->IsConnected() == false)
			return;

		HostAuthorityPacket::S2CGameLifecycleReadyNotificationPacket notification{};
		notification.Context = packet.Context;
		notification.ActorEntityIdentifier = actorEntityId;
		notification.LifecycleRevision = packet.LifecycleRevision;
		notification.BaselineRevision = packet.BaselineRevision;
		notification.IsReady = packet.IsReady;
		PacketUtils::SendFixed(
			*host,
			PacketIdentifier::GameLifecycleReadyNotification,
			notification);
	});
}

void HostAuthorityHandler::HandleAuthorityHostDeparture(
	ClientSession& sourceSession,
	const std::shared_ptr<Room>& room,
	PlayerId departingPlayerId)
{
	if (room == nullptr || departingPlayerId == InvalidPlayerId)
		return;

	HostAuthorityEndedInfo ended{};
	if (room->EndHostAuthority(departingPlayerId, ended) == false)
		return;

	HostAuthorityPacket::HostGameLifecyclePacket notification{};
	notification.Context = ToWire(ended.Context);
	notification.Record.LifecycleRevision = ended.LifecycleRevision;
	notification.Record.Phase = HostAuthorityPacket::GamePhase::Teardown;
	notification.Record.EffectiveTick = ended.LastHostTick;
	notification.Record.RandomSeed = 0;
	BroadcastFixed(
		sourceSession,
		room,
		departingPlayerId,
		PacketIdentifier::GameLifecycleNotification,
		notification);
	BroadcastSimulationEnded(
		sourceSession,
		room,
		ended.Context,
		HostAuthorityPacket::SimulationEndReason::HostLeft,
		departingPlayerId);
	sourceSession.GetUdpService().ClearHostAuthorityRoom(room->GetRoomId());
}

bool HostAuthorityHandler::HandleAuthorityHostStall(
	ClientSession& sourceSession,
	const std::shared_ptr<Room>& room,
	uint32 serverTick)
{
	if (room == nullptr)
		return false;
	// 기획 수치가 확정되기 전의 보수적인 초기 운용값입니다.
	constexpr uint32 HostSnapshotStallTimeoutMilliseconds = 10'000;
	HostAuthorityEndedInfo ended{};
	if (room->EndHostAuthorityIfStalled(
		serverTick,
		HostSnapshotStallTimeoutMilliseconds,
		ended) == false)
	{
		return false;
	}

	HostAuthorityPacket::HostGameLifecyclePacket lifecycle{};
	lifecycle.Context = ToWire(ended.Context);
	lifecycle.Record.LifecycleRevision = ended.LifecycleRevision;
	lifecycle.Record.Phase = HostAuthorityPacket::GamePhase::Teardown;
	lifecycle.Record.EffectiveTick = ended.LastHostTick;
	BroadcastFixed(
		sourceSession,
		room,
		InvalidPlayerId,
		PacketIdentifier::GameLifecycleNotification,
		lifecycle);
	BroadcastSimulationEnded(
		sourceSession,
		room,
		ended.Context,
		HostAuthorityPacket::SimulationEndReason::HostStalled,
		InvalidPlayerId);
	sourceSession.GetUdpService().ClearHostAuthorityRoom(room->GetRoomId());
	return true;
}

void HostAuthorityHandler::SendAuthorityContextNotifications(
	ClientSession& sourceSession,
	const std::shared_ptr<Room>& room)
{
	if (room == nullptr || room->IsHostAuthorityActive() == false)
		return;
	const HostAuthorityWorldContext context = room->GetHostAuthorityContext();
	const PlayerId hostPlayerId = room->GetHostPlayerId();
	for (const PlayerId playerId : room->GetPlayerIds())
	{
		const auto target = sourceSession.GetSessionManager().FindByPlayerId(playerId);
		if (target == nullptr || target->IsConnected() == false ||
			target->HasHostAuthorityCapability() == false)
		{
			continue;
		}

		HostAuthorityPacket::S2CAuthorityContextNotificationPacket notification{};
		notification.Context = ToWire(context);
		notification.HostPlayerIdentifier = hostPlayerId;
		notification.SelfEntityIdentifier = room->GetEntityId(playerId);
		notification.SimulationFrequency = HostAuthorityPacket::SimulationHz;
		notification.InputSendFrequency = HostAuthorityPacket::InputSendHz;
		notification.SnapshotFrequency = HostAuthorityPacket::SnapshotHz;
		notification.DynamicEntityIdentifierBase =
			HostAuthorityPacket::DynamicEntityBase;
		notification.ContentHash = HostAuthorityPacket::ContentHash;
		notification.MaximumPlayers = static_cast<uint8>(room->GetMaxPlayerCount());
		PacketUtils::SendFixed(
			*target,
			PacketIdentifier::AuthorityContextNotification,
			notification);
	}
}

void HostAuthorityHandler::SendMembershipDeparture(
	ClientSession& sourceSession,
	const std::shared_ptr<Room>& room,
	PlayerId departingPlayerId)
{
	if (room == nullptr || room->IsHostAuthorityActive() == false ||
		departingPlayerId == room->GetHostPlayerId())
	{
		return;
	}
	const HostAuthorityWorldContext context = room->GetHostAuthorityContext();
	const EntityId actorEntityId = room->GetEntityId(departingPlayerId);
	const uint64 ingressOrder = room->NextHostAuthorityIngressOrder(
		context,
		departingPlayerId);
	if (actorEntityId == InvalidEntityId || ingressOrder == 0)
		return;

	const auto host = sourceSession.GetSessionManager().FindByPlayerId(
		room->GetHostPlayerId());
	if (host == nullptr || host->IsConnected() == false)
		return;

	HostAuthorityPacket::S2CMembershipChangeNotificationPacket notification{};
	notification.Context = ToWire(context);
	notification.ActorEntityIdentifier = actorEntityId;
	notification.PlayerIdentifier = departingPlayerId;
	notification.State = HostAuthorityPacket::MembershipState::Disconnected;
	notification.IngressOrder = ingressOrder;
	PacketUtils::SendFixed(
		*host,
		PacketIdentifier::MembershipChangeNotification,
		notification);
}
