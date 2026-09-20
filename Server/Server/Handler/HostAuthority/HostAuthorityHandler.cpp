#include "pch.h"
#include "Application/GameLoop/GameLoopNetworkEvents.h"

#include "Handler/HostAuthority/HostAuthorityHandler.h"
#include "Network/Packet/PacketUtils.h"
#include "Network/Notifications/HostAuthorityBroadcaster.h"
#include "Application/HostAuthority/HostAuthorityRoomLifecycle.h"

#include "Model/Player/Player.h"
#include "Model/Room/Room.h"
#include "Model/Room/Managers/RoomManager.h"

#include "Network/UDP/UdpService.h"

#include "Packets/PacketIdentifier.h"
#include "Packets/PacketResultCode.h"

#include "Session/ClientSession.h"
#include "Session/SessionManager.h"

#include <cmath>
#include <cstddef>
#include <cstring>
#include <limits>
#include <string>
#include <type_traits>
#include <vector>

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
			.RoomIdentifier = static_cast<RoomId>(context.RoomIdentifier),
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

	uint64 FingerprintBytes(PacketBytes bytes)
	{
		uint64 hash = 14695981039346656037ull;
		for (const BYTE value : bytes)
		{
			hash ^= value;
			hash *= 1099511628211ull;
		}
		return hash;
	}

	bool ParseObjectCommit(
		const HostAuthorityPacket::C2SHostObjectStateCommitRequestPrefix& prefix,
		PacketBytes payload,
		HostAuthorityPacket::ObjectStateRecord& objectState)
	{
		if (prefix.ChangeCount != 3 || prefix.PayloadBytes != payload.size())
			return false;

		bool hasObject = false;
		bool hasEquipment = false;
		bool hasInventory = false;
		HostAuthorityPacket::EquipmentStateRecord equipment{};
		HostAuthorityPacket::InventoryStateRecord inventory{};
		std::size_t offset = 0;
		while (offset < payload.size())
		{
			if (payload.size() - offset <
				sizeof(HostAuthorityPacket::ObjectChangeHeader))
			{
				return false;
			}
			HostAuthorityPacket::ObjectChangeHeader change{};
			std::memcpy(&change, payload.data() + offset, sizeof(change));
			offset += sizeof(change);
			if (change.PayloadBytes > payload.size() - offset)
				return false;

			switch (change.Kind)
			{
			case HostAuthorityPacket::ObjectChangeKind::ObjectState:
				if (hasObject || change.AudienceEntityIdentifier != 0 ||
					change.PayloadBytes != sizeof(objectState))
					return false;
				std::memcpy(&objectState, payload.data() + offset, sizeof(objectState));
				hasObject = true;
				break;
			case HostAuthorityPacket::ObjectChangeKind::EquipmentState:
				if (hasEquipment || change.AudienceEntityIdentifier != 0 ||
					change.PayloadBytes != sizeof(equipment))
					return false;
				std::memcpy(&equipment, payload.data() + offset, sizeof(equipment));
				hasEquipment = true;
				break;
			case HostAuthorityPacket::ObjectChangeKind::InventoryState:
				if (hasInventory ||
					change.AudienceEntityIdentifier != prefix.ActorEntityIdentifier ||
					change.PayloadBytes != sizeof(inventory))
					return false;
				std::memcpy(&inventory, payload.data() + offset, sizeof(inventory));
				hasInventory = true;
				break;
			default:
				return false;
			}
			offset += change.PayloadBytes;
		}
		if (offset != payload.size() || hasObject == false ||
			hasEquipment == false || hasInventory == false ||
			objectState.ObjectEntityIdentifier == 0 || objectState.ObjectRevision == 0 ||
			objectState.Mode > HostAuthorityPacket::ObjectMode::Placed ||
			equipment.ActorEntityIdentifier != prefix.ActorEntityIdentifier ||
			inventory.ActorEntityIdentifier != prefix.ActorEntityIdentifier)
		{
			return false;
		}
		const float values[] = {
			objectState.PositionX, objectState.PositionY, objectState.PositionZ,
			objectState.RotationX, objectState.RotationY, objectState.RotationZ,
			objectState.RotationW, objectState.LinearVelocityX,
			objectState.LinearVelocityY, objectState.LinearVelocityZ,
			objectState.AngularVelocityX, objectState.AngularVelocityY,
			objectState.AngularVelocityZ
		};
		for (const float value : values)
		{
			if (std::isfinite(value) == false)
				return false;
		}

		const bool isEquipped =
			objectState.Mode == HostAuthorityPacket::ObjectMode::Equipped;
		const bool isCarried =
			objectState.Mode == HostAuthorityPacket::ObjectMode::Carried;
		const bool isWorld =
			objectState.Mode == HostAuthorityPacket::ObjectMode::WorldDynamic;
		if (objectState.PaintingIdentifier != 0 &&
			(objectState.PaintingIdentifier != objectState.ObjectEntityIdentifier ||
			 (!isCarried && !isWorld)))
			return false;
		if (isEquipped)
		{
			return objectState.HolderEntityIdentifier == prefix.ActorEntityIdentifier &&
				(objectState.AttachmentIdentifier == 1 || objectState.AttachmentIdentifier == 2) &&
				equipment.EquippedObjectEntityIdentifier == objectState.ObjectEntityIdentifier &&
				inventory.OwnedWeaponEntityIdentifier == objectState.ObjectEntityIdentifier;
		}
		if (isCarried)
		{
			return objectState.PaintingIdentifier != 0 &&
				objectState.HolderEntityIdentifier == prefix.ActorEntityIdentifier &&
				objectState.AttachmentIdentifier == 3 &&
				equipment.EquippedObjectEntityIdentifier == 0 &&
				equipment.CarriedPaintingEntityIdentifier ==
					objectState.ObjectEntityIdentifier &&
				inventory.OwnedWeaponEntityIdentifier == 0;
		}
		if (isWorld)
		{
			return objectState.HolderEntityIdentifier == 0 &&
				objectState.AttachmentIdentifier == 0 &&
				equipment.EquippedObjectEntityIdentifier == 0 &&
				equipment.CarriedPaintingEntityIdentifier == 0 &&
				inventory.OwnedWeaponEntityIdentifier == 0;
		}
		return false;
	}

	bool ParseAttackCommit(
		const HostAuthorityPacket::C2HAttackResultRequestPrefix& prefix,
		PacketBytes payload,
		HostAuthorityPacket::AttackChangeHeader& change,
		HostAuthorityPacket::AttackResultRecord& attack)
	{
		constexpr std::size_t ExpectedBytes =
			sizeof(HostAuthorityPacket::AttackChangeHeader) +
			sizeof(HostAuthorityPacket::AttackResultRecord);
		if (prefix.RequestIdentifier != 0 || prefix.ChangeCount != 1 ||
			prefix.PayloadBytes != payload.size() || payload.size() != ExpectedBytes)
		{
			return false;
		}

		std::memcpy(&change, payload.data(), sizeof(change));
		std::memcpy(&attack, payload.data() + sizeof(change), sizeof(attack));
		if (change.Kind != HostAuthorityPacket::AttackChangeKind::AttackResult ||
			change.PayloadBytes != sizeof(attack) ||
			attack.ActorEntityIdentifier != prefix.ActorEntityIdentifier ||
			attack.ActorEntityIdentifier == 0 || attack.ShotIdentifier == 0 ||
			attack.InputTick == 0 || attack.WeaponEntityIdentifier == 0 ||
			attack.WeaponDefinitionIdentifier == 0 ||
			attack.Mode > HostAuthorityPacket::AttackMode::Hitscan ||
			attack.Outcome > HostAuthorityPacket::AttackOutcome::Entity ||
			attack.Result > HostAuthorityPacket::ObjectResultCode::Expired)
		{
			return false;
		}

		const bool rejected =
			attack.Outcome == HostAuthorityPacket::AttackOutcome::Rejected;
		if ((rejected && change.AudienceEntityIdentifier != prefix.ActorEntityIdentifier) ||
			(rejected == false && change.AudienceEntityIdentifier != 0) ||
			(rejected == false && attack.Result != HostAuthorityPacket::ObjectResultCode::Success))
		{
			return false;
		}

		const float values[] = {
			attack.OriginX, attack.OriginY, attack.OriginZ,
			attack.EndPointX, attack.EndPointY, attack.EndPointZ,
			attack.HitNormalX, attack.HitNormalY, attack.HitNormalZ
		};
		return std::all_of(std::begin(values), std::end(values),
			[](float value) { return std::isfinite(value); });
	}

	bool ParseWorldTransaction(
		const HostAuthorityPacket::C2HWorldTransactionRequestPrefix& prefix,
		PacketBytes payload,
		HostAuthorityPacket::PhaseChangeRecord& phase)
	{
		constexpr std::size_t ExpectedBytes =
			sizeof(HostAuthorityPacket::WorldTransactionChangeHeader) +
			sizeof(HostAuthorityPacket::PhaseChangeRecord);
		if (prefix.EventSequence == 0 || prefix.ActorEntityIdentifier != 0 ||
			prefix.RequestIdentifier != 0 || prefix.ChangeCount != 1 ||
			payload.size() != ExpectedBytes)
		{
			return false;
		}

		HostAuthorityPacket::WorldTransactionChangeHeader change{};
		std::memcpy(&change, payload.data(), sizeof(change));
		std::memcpy(&phase, payload.data() + sizeof(change), sizeof(phase));
		if (change.Kind != HostAuthorityPacket::WorldChangeKind::Phase ||
			change.PayloadBytes != sizeof(phase) ||
			change.AudienceEntityIdentifier != 0 ||
			phase.Phase == 0 || phase.Phase > 5 ||
			phase.RuleRevision == 0)
		{
			return false;
		}

		const bool finalPhase = phase.Phase == 5;
		if (finalPhase)
			return phase.PhaseEndTick == 0;
		return phase.PhaseEndTick != 0 &&
			static_cast<int32>(phase.PhaseEndTick - prefix.HostTick) > 0;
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

}

// 2500 capability는 로그인/TCP 연결 직후 처리합니다. 이 값을 ClientSession에 보관해
// GameStart 시 방 참가자 전원이 정확히 같은 v3 schema인지 확인합니다. 하나라도 다르면
// 구형 좌표 방식으로 fallback하지 않고 시작을 거절합니다.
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
	response.Header.sequence = packet.Header.sequence;
	response.Result = static_cast<uint16>(supported
		? PacketResultCode::Success
		: PacketResultCode::InvalidPacket);
	response.NegotiatedProtocolVersion = HostAuthorityPacket::ProtocolVersion;
	response.NegotiatedSchemaVersion = HostAuthorityPacket::SchemaVersion;
	response.NegotiatedSchemaHash = HostAuthorityPacket::SchemaHash;
	PacketUtils::SendFixed(
		session,
		PacketIdentifier::S2CProtocolCapabilityResponse,
		response);

	// capability 요청이 방 생성/참가 직후 늦게 처리되는 경우에도 WaitingRoom 이동을
	// 시작할 수 있게 합니다. Room Job에서 다시 명단을 확인하므로 퇴장과 경합하지 않습니다.
	if (supported)
	{
		const SessionRoom resolved = ResolveSessionRoom(session);
		if (resolved.Room != nullptr && resolved.Room->GetState() == RoomState::Waiting)
		{
			const auto sessionRef =
				std::static_pointer_cast<ClientSession>(session.shared_from_this());
			const auto room = resolved.Room;
			(void)room->PushJob([sessionRef, room]()
			{
				HostAuthorityRoomLifecycle::ConfigureWaitingRoomAuthority(
					*sessionRef,
					room,
					false);
			});
		}
	}
	return true;
}

// 2503 ready barrier입니다. 권위 context와 콘텐츠 hash가 모두 맞는 참가자가 전원
// 준비된 순간에만 2600를 broadcast합니다. 먼저 도착한 ready는 Room 단일 writer 안에
// 보관되며, 중복 ready가 게임을 두 번 시작시키지 않습니다.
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
		const HostAuthoritySimulationReadyRequest request{
			.Context = ToDomain(packet.Context),
			.PlayerIdentifier = playerId,
			.ContentHash = packet.ContentHash,
			.SimulationStarted = simulationStarted,
			.RandomSeed = randomSeed
		};
		if (room->AcceptHostSimulationReady(request) == false ||
			simulationStarted == false)
		{
			return;
		}
		LogManager::ChannelInfo(
			"host_authority",
			"simulation_ready_barrier_passed",
			"room_id=" + std::to_string(room->GetRoomId()) +
			" player_id=" + std::to_string(playerId));

		HostAuthorityPacket::S2CSimulationStartedNotificationPacket notification{};

		notification.Context = packet.Context;
		notification.StartHostTick = 1;
		notification.RandomSeed = randomSeed;

		HostAuthorityBroadcaster::BroadcastFixed(
			*sessionRef,
			room,
			InvalidPlayerId,
			PacketIdentifier::S2CSimulationStartedNotification,
			notification);
		room->SetState(RoomState::Playing);

        room->StartGameLoop(std::make_shared<GameLoopNetworkEvents>(
            room, sessionRef->GetSessionManager()));
	});
}

bool HostAuthorityHandler::HandleMigrationReady(
	ClientSession& session,
	const HostAuthorityPacket::C2SHostMigrationReadyRequestPacket& packet)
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
		HostAuthorityMigrationRestoreDisposition disposition{};
		switch (packet.Disposition)
		{
		case HostAuthorityPacket::MigrationRestoreDisposition::SeedApplied:
			disposition = HostAuthorityMigrationRestoreDisposition::SeedApplied;
			break;
		case HostAuthorityPacket::MigrationRestoreDisposition::SpawnFallback:
			disposition = HostAuthorityMigrationRestoreDisposition::SpawnFallback;
			break;
		default:
			return;
		}

		bool simulationStarted = false;
		uint32 randomSeed = 0;
		const HostAuthorityMigrationReadyRequest request{
			.Context = ToDomain(packet.Context),
			.MigrationIdentifier = packet.MigrationIdentifier,
			.PlayerIdentifier = playerId,
			.Disposition = disposition,
			.SimulationStarted = simulationStarted,
			.RandomSeed = randomSeed
		};
		if (room->AcceptHostMigrationReady(request) == false ||
			simulationStarted == false)
		{
			return;
		}

		LogManager::ChannelInfo(
			"host_authority",
			"waiting_room_host_migration_restored",
			"room_id=" + std::to_string(room->GetRoomId()) +
			" player_id=" + std::to_string(playerId) +
			" migration_id=" + std::to_string(packet.MigrationIdentifier) +
			" disposition=" + std::to_string(static_cast<uint8>(packet.Disposition)));

		HostAuthorityBroadcaster::SendSimulationStartedNotifications(
			*sessionRef, room, 1, randomSeed);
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
			PacketIdentifier::S2CCharacterInteractionResponse,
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
			PacketIdentifier::S2CCharacterInteractionResponse,
			response);
		if (result != PacketResultCode::Success)
			return;

		HostAuthorityPacket::S2CCharacterInteractionNotificationPacket notification{};
		notification.ActorEntityIdentifier = room->GetEntityId(playerId);
		notification.TargetKind = packet.TargetKind;
		notification.TargetIdentifier = packet.TargetIdentifier;
		notification.Action = packet.Action;
		HostAuthorityBroadcaster::BroadcastFixed(
			*sessionRef,
			room,
			InvalidPlayerId,
			PacketIdentifier::S2CCharacterInteractionNotification,
			notification);
	});
}

bool HostAuthorityHandler::HandleObjectInteraction(
	ClientSession& session,
	const HostAuthorityPacket::C2SObjectInteractionRequestPacket& packet)
{
	const SessionRoom resolved = ResolveSessionRoom(session);
	if (resolved.Room == nullptr || packet.RequestIdentifier == 0 ||
		packet.ObjectEntityIdentifier == 0 ||
		static_cast<uint8>(packet.Action) >
			static_cast<uint8>(HostAuthorityPacket::ObjectAction::PlacePainting))
	{
		return false;
	}

	auto requestIdentity = packet;
	requestIdentity.Header = {};
	const uint64 fingerprint = Fingerprint(requestIdentity);
	const auto sessionRef =
		std::static_pointer_cast<ClientSession>(session.shared_from_this());
	const auto room = resolved.Room;
	const PlayerId playerId = resolved.PlayerIdentifier;
	return room->PushJob([sessionRef, room, playerId, packet, fingerprint]()
	{
		EntityId actorEntityId = InvalidEntityId;
		uint64 ingressOrder = 0;
		const HostAuthorityObjectInteractionRequest request{
			.Context = ToDomain(packet.Context),
			.PlayerIdentifier = playerId,
			.RequestIdentifier = packet.RequestIdentifier,
			.Fingerprint = fingerprint,
			.ActorEntityIdentifier = actorEntityId,
			.IngressOrder = ingressOrder
		};
		const HostAuthorityMutationResult accepted =
			room->AcceptObjectInteractionRequest(request);
		if (accepted != HostAuthorityMutationResult::Accepted)
			return;

		const auto host = sessionRef->GetSessionManager().FindByPlayerId(
			room->GetHostPlayerId());
		if (host == nullptr || host->IsConnected() == false)
			return;
		LogManager::ChannelInfo(
			"host_authority",
			"object_interaction_accepted",
			"player_id=" + std::to_string(playerId) +
			" room_id=" + std::to_string(room->GetRoomId()) +
			" object_id=" + std::to_string(packet.ObjectEntityIdentifier) +
			" request_id=" + std::to_string(packet.RequestIdentifier));

		HostAuthorityPacket::S2CHostObjectInteractionNotificationPacket notification{};
		notification.Header.sequence = packet.Header.sequence;
		notification.Context = packet.Context;
		notification.RequestIdentifier = packet.RequestIdentifier;
		notification.InputTick = packet.InputTick;
		notification.Action = packet.Action;
		notification.ObjectEntityIdentifier = packet.ObjectEntityIdentifier;
		notification.ExpectedObjectRevision = packet.ExpectedObjectRevision;
		notification.ExpectedEquipmentRevision = packet.ExpectedEquipmentRevision;
		notification.TargetEntityIdentifier = packet.TargetEntityIdentifier;
		notification.PlacementSlotIdentifier = packet.PlacementSlotIdentifier;
		notification.AttemptIdentifier = packet.AttemptIdentifier;
		notification.ActorEntityIdentifier = static_cast<uint32>(actorEntityId);
		notification.IngressOrder = ingressOrder;
		PacketUtils::SendFixed(
			*host,
			PacketIdentifier::S2CHostObjectInteractionNotification,
			notification);
		LogManager::ChannelInfo(
			"host_authority",
			"object_interaction_forwarded",
			"host_player_id=" + std::to_string(room->GetHostPlayerId()) +
			" room_id=" + std::to_string(room->GetRoomId()) +
			" object_id=" + std::to_string(packet.ObjectEntityIdentifier) +
			" request_id=" + std::to_string(packet.RequestIdentifier));
	});
}

bool HostAuthorityHandler::HandleObjectInteractionResult(
	ClientSession& session,
	const HostAuthorityPacket::C2SHostObjectInteractionResultRequestPacket& packet)
{
	const SessionRoom resolved = ResolveSessionRoom(session);
	if (resolved.Room == nullptr || packet.RequestIdentifier == 0 ||
		packet.ActorEntityIdentifier == 0 ||
		static_cast<uint16>(packet.Result) >
			static_cast<uint16>(HostAuthorityPacket::ObjectResultCode::Expired))
	{
		return false;
	}

	const auto sessionRef =
		std::static_pointer_cast<ClientSession>(session.shared_from_this());
	const auto room = resolved.Room;
	const PlayerId hostPlayerId = resolved.PlayerIdentifier;
	return room->PushJob([sessionRef, room, hostPlayerId, packet]()
	{
		if (packet.ActorEntityIdentifier >
			std::numeric_limits<uint16>::max())
		{
			return;
		}
		const EntityId actorEntityId = static_cast<EntityId>(
			static_cast<uint16>(packet.ActorEntityIdentifier));
		const HostAuthorityObjectInteractionResultValidationRequest request{
			.Context = ToDomain(packet.Context),
			.HostPlayerIdentifier = hostPlayerId,
			.ActorEntityIdentifier = actorEntityId,
			.RequestIdentifier = packet.RequestIdentifier,
			.CommittedSequence = packet.CommittedSequence
		};
		if (room->ValidateHostObjectInteractionResult(request) == false)
		{
			LogManager::ChannelWarn(
				"host_authority",
				"object_interaction_result_rejected",
				"host_player_id=" + std::to_string(hostPlayerId) +
				" room_id=" + std::to_string(room->GetRoomId()) +
				" actor_entity_id=" + std::to_string(packet.ActorEntityIdentifier) +
				" request_id=" + std::to_string(packet.RequestIdentifier) +
				" commit_sequence=" + std::to_string(packet.CommittedSequence));
			return;
		}
		LogManager::ChannelInfo(
			"host_authority",
			"object_interaction_result_accepted",
			"host_player_id=" + std::to_string(hostPlayerId) +
			" room_id=" + std::to_string(room->GetRoomId()) +
			" request_id=" + std::to_string(packet.RequestIdentifier) +
			" commit_sequence=" + std::to_string(packet.CommittedSequence));

		const PlayerId actorPlayerId = room->GetPlayerId(actorEntityId);
		const auto actor = sessionRef->GetSessionManager().FindByPlayerId(actorPlayerId);
		if (actor == nullptr || actor->IsConnected() == false)
			return;

		HostAuthorityPacket::S2CObjectInteractionResponsePacket response{};
		response.Header.sequence = packet.Header.sequence;
		response.Context = packet.Context;
		response.RequestIdentifier = packet.RequestIdentifier;
		response.ActorEntityIdentifier = packet.ActorEntityIdentifier;
		response.Result = packet.Result;
		response.CommittedSequence = packet.CommittedSequence;
		response.AttemptIdentifier = packet.AttemptIdentifier;
		response.HostTick = packet.HostTick;
		PacketUtils::SendFixed(
			*actor,
			PacketIdentifier::S2CObjectInteractionResponse,
			response);
	});
}

bool HostAuthorityHandler::HandleObjectStateCommit(
	ClientSession& session,
	const HostAuthorityPacket::C2SHostObjectStateCommitRequestPrefix& prefix,
	PacketBytes payload)
{
	HostAuthorityPacket::ObjectStateRecord objectState{};
	if (prefix.CommitSequence == 0 || prefix.RequestIdentifier == 0 ||
		prefix.ActorEntityIdentifier == 0 || payload.size() > 8 * 1024 ||
		ParseObjectCommit(prefix, payload, objectState) == false)
	{
		return false;
	}

	const SessionRoom resolved = ResolveSessionRoom(session);
	if (resolved.Room == nullptr)
		return false;
	const auto sessionRef =
		std::static_pointer_cast<ClientSession>(session.shared_from_this());
	const auto room = resolved.Room;
	const PlayerId hostPlayerId = resolved.PlayerIdentifier;
	const std::vector<BYTE> payloadCopy(payload.begin(), payload.end());
	return room->PushJob([sessionRef, room, hostPlayerId, prefix, objectState,
		payloadCopy]()
	{
		if (prefix.ActorEntityIdentifier > std::numeric_limits<uint16>::max() ||
			objectState.ObjectEntityIdentifier > std::numeric_limits<uint16>::max())
		{
			return;
		}
		const EntityId actorEntityId = static_cast<EntityId>(
			static_cast<uint16>(prefix.ActorEntityIdentifier));
		const EntityId objectEntityId = static_cast<EntityId>(
			static_cast<uint16>(objectState.ObjectEntityIdentifier));
		const uint64 fingerprint = Fingerprint(objectState);
		const HostAuthorityObjectStateCommitRequest request{
			.Context = ToDomain(prefix.Context),
			.HostPlayerIdentifier = hostPlayerId,
			.ActorEntityIdentifier = actorEntityId,
			.RequestIdentifier = prefix.RequestIdentifier,
			.CommittedSequence = prefix.CommitSequence,
			.ObjectEntityIdentifier = objectEntityId,
			.ObjectRevision = objectState.ObjectRevision,
			.Fingerprint = fingerprint,
			.IsPainting = objectState.PaintingIdentifier != 0,
			.IsCarried = objectState.Mode == HostAuthorityPacket::ObjectMode::Carried
		};
		const HostAuthorityMutationResult accepted =
			room->AcceptHostObjectStateCommit(request);
		if (accepted != HostAuthorityMutationResult::Accepted)
		{
			// The service logs the rejection reason and compared state under the room lock.
			return;
		}
		LogManager::ChannelInfo(
			"host_authority",
			"object_state_commit_accepted",
			"host_player_id=" + std::to_string(hostPlayerId) +
			" room_id=" + std::to_string(room->GetRoomId()) +
			" object_id=" + std::to_string(objectState.ObjectEntityIdentifier) +
			" request_id=" + std::to_string(prefix.RequestIdentifier) +
			" commit_sequence=" + std::to_string(prefix.CommitSequence) +
			" object_revision=" + std::to_string(objectState.ObjectRevision) +
			" world_epoch=" + std::to_string(prefix.Context.WorldEpoch) +
			" authority_epoch=" + std::to_string(prefix.Context.AuthorityEpoch));

		const PacketBytes committedPayload{
			payloadCopy.data(), payloadCopy.size() };
		for (const PlayerId playerId : room->GetPlayerIds())
		{
			const auto target = sessionRef->GetSessionManager().FindByPlayerId(playerId);
			if (target == nullptr || target->IsConnected() == false)
				continue;
			HostAuthorityBroadcaster::SendObjectCommit(
				*target,
				prefix,
				committedPayload,
				static_cast<uint32>(room->GetEntityId(playerId)));
		}
		if (request.IsPainting) room->PublishArtworkOwnership();
	});
}

bool HostAuthorityHandler::HandleAttackResult(
	ClientSession& session,
	const HostAuthorityPacket::C2HAttackResultRequestPrefix& prefix,
	PacketBytes payload)
{
	HostAuthorityPacket::AttackChangeHeader change{};
	HostAuthorityPacket::AttackResultRecord attack{};
	if (prefix.CommitSequence == 0 || payload.size() > 8 * 1024 ||
		ParseAttackCommit(prefix, payload, change, attack) == false)
	{
		return false;
	}

	const SessionRoom resolved = ResolveSessionRoom(session);
	if (resolved.Room == nullptr)
		return false;
	const auto sessionRef =
		std::static_pointer_cast<ClientSession>(session.shared_from_this());
	const auto room = resolved.Room;
	const PlayerId hostPlayerId = resolved.PlayerIdentifier;
	const std::vector<BYTE> payloadCopy(payload.begin(), payload.end());
	return room->PushJob([sessionRef, room, hostPlayerId, prefix, change, attack,
		payloadCopy]()
	{
		if (attack.ActorEntityIdentifier > std::numeric_limits<uint16>::max() ||
			attack.WeaponEntityIdentifier > std::numeric_limits<uint16>::max() ||
			attack.TargetEntityIdentifier > std::numeric_limits<uint16>::max())
		{
			return;
		}

		HostAuthorityAttackCommitRequest request{};
		request.Context = ToDomain(prefix.Context);
		request.HostPlayerIdentifier = hostPlayerId;
		request.ActorEntityIdentifier = static_cast<EntityId>(attack.ActorEntityIdentifier);
		request.WeaponEntityIdentifier = static_cast<EntityId>(attack.WeaponEntityIdentifier);
		request.TargetEntityIdentifier = static_cast<EntityId>(attack.TargetEntityIdentifier);
		request.ShotIdentifier = attack.ShotIdentifier;
		request.CommitSequence = prefix.CommitSequence;
		request.Outcome = static_cast<uint8>(attack.Outcome);
		request.Fingerprint = Fingerprint(attack);

		const HostAuthorityMutationResult accepted =
			room->AcceptHostAttackCommit(request);
		if (accepted != HostAuthorityMutationResult::Accepted)
		{
			if (accepted == HostAuthorityMutationResult::Rejected)
			{
				LogManager::ChannelWarn(
					"host_authority",
					"attack_result_rejected",
					"host_player_id=" + std::to_string(hostPlayerId) +
					" room_id=" + std::to_string(room->GetRoomId()) +
					" actor_entity_id=" + std::to_string(attack.ActorEntityIdentifier) +
					" shot_id=" + std::to_string(attack.ShotIdentifier) +
					" commit_sequence=" + std::to_string(prefix.CommitSequence));
			}
			return;
		}

		LogManager::ChannelInfo(
			"host_authority",
			"attack_result_accepted",
			"host_player_id=" + std::to_string(hostPlayerId) +
			" room_id=" + std::to_string(room->GetRoomId()) +
			" actor_entity_id=" + std::to_string(attack.ActorEntityIdentifier) +
			" target_entity_id=" + std::to_string(attack.TargetEntityIdentifier) +
			" shot_id=" + std::to_string(attack.ShotIdentifier));

		const PacketBytes committedPayload{ payloadCopy.data(), payloadCopy.size() };
		for (const PlayerId playerId : room->GetPlayerIds())
		{
			const auto target = sessionRef->GetSessionManager().FindByPlayerId(playerId);
			if (target == nullptr || target->IsConnected() == false)
				continue;
			HostAuthorityBroadcaster::SendAttackCommit(
				*target,
				prefix,
				change,
				committedPayload,
				static_cast<uint32>(room->GetEntityId(playerId)));
		}
	});
}

// 2709는 현재 호스트가 제안한 월드 페이즈를 Room에서 검증한 뒤 2710으로 확정합니다.
bool HostAuthorityHandler::HandleWorldTransaction(
	ClientSession& session,
	const HostAuthorityPacket::C2HWorldTransactionRequestPrefix& prefix,
	PacketBytes payload)
{
	HostAuthorityPacket::PhaseChangeRecord phase{};
	if (payload.size() > 8 * 1024 ||
		ParseWorldTransaction(prefix, payload, phase) == false)
	{
		return false;
	}

	const SessionRoom resolved = ResolveSessionRoom(session);
	if (resolved.Room == nullptr)
		return false;
	const auto sessionRef =
		std::static_pointer_cast<ClientSession>(session.shared_from_this());
	const auto room = resolved.Room;
	const PlayerId hostPlayerId = resolved.PlayerIdentifier;
	const std::vector<BYTE> payloadCopy(payload.begin(), payload.end());
	return room->PushJob([sessionRef, room, hostPlayerId, prefix, phase,
		payloadCopy]()
	{
		const PacketBytes committedPayload{
			payloadCopy.data(), payloadCopy.size() };
		HostAuthorityWorldTransactionRequest request{};
		request.Context = ToDomain(prefix.Context);
		request.HostPlayerIdentifier = hostPlayerId;
		request.EventSequence = prefix.EventSequence;
		request.Fingerprint = FingerprintBytes(committedPayload);

		const HostAuthorityMutationResult accepted =
			room->AcceptHostWorldTransaction(request);
		if (accepted == HostAuthorityMutationResult::Rejected)
		{
			LogManager::ChannelWarn(
				"host_authority",
				"world_transaction_rejected",
				"host_player_id=" + std::to_string(hostPlayerId) +
				" room_id=" + std::to_string(room->GetRoomId()) +
				" event_sequence=" + std::to_string(prefix.EventSequence) +
				" phase=" + std::to_string(phase.Phase));
			return;
		}

		if (accepted == HostAuthorityMutationResult::Accepted)
		{
			LogManager::ChannelInfo(
				"host_authority",
				"world_phase_accepted",
				"host_player_id=" + std::to_string(hostPlayerId) +
				" room_id=" + std::to_string(room->GetRoomId()) +
				" event_sequence=" + std::to_string(prefix.EventSequence) +
				" phase=" + std::to_string(phase.Phase) +
				" round_index=" + std::to_string(phase.RoundIndex));
		}

		// 송신 완료가 아니라 방 전체가 받은 2710 확정이 페이즈 변경의 근거입니다.
		// 호스트 자신도 포함해야 모든 참가자가 같은 경계를 적용합니다.
		HostAuthorityBroadcaster::BroadcastWorldTransaction(
			*sessionRef, room, prefix, committedPayload);
	});
}

// 2400/2401은 "현재 호스트만 생성 확정 가능"한 TCP relay입니다. Room 검증이
// host player + WorldContext + 동적 EntityId 범위 + revision/idempotency를 한 번에 확인합니다.
bool HostAuthorityHandler::HandleArtworkHouseEntry(ClientSession& session,
    const HostAuthorityPacket::C2SArtworkHouseEntryPacket& packet)
{
    const auto resolved = ResolveSessionRoom(session);
    if (!resolved.Room || packet.Sequence == 0)
        return false;
    return resolved.Room->PushJob([room = resolved.Room, host = resolved.PlayerIdentifier, packet]() {
        if (!room->AcceptArtworkHouseEntry(host, ToDomain(packet.Context), packet.GameLoopId,
            packet.Round, packet.ObjectEntityIdentifier, packet.HouseOwnerPlayerIdentifier, packet.Sequence))
            LogManager::ChannelWarn("host_authority", "artwork_house_entry_rejected",
                "room_id=" + std::to_string(room->GetRoomId()) + " object_id=" +
                std::to_string(static_cast<uint16>(packet.ObjectEntityIdentifier)) +
                " sequence=" + std::to_string(packet.Sequence));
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
		const HostAuthorityObjectSpawnRequest request{
			.Context = ToDomain(packet.Context),
			.HostPlayerId = playerId,
			.EntityIdentifier = packet.Record.EntityIdentifier,
			.OwnerEntityIdentifier = packet.Record.OwnerEntityIdentifier,
			.Revision = packet.Record.SpawnRevision,
			.Fingerprint = Fingerprint(packet.Record),
			.IsPainting = packet.Record.PrefabDefinitionIdentifier ==
				HostAuthorityPacket::PaintingPrefabDefinitionIdentifier
		};
		const HostAuthorityMutationResult result =
			room->AcceptHostObjectSpawn(request);
		if (result == HostAuthorityMutationResult::Rejected)
		{
			LogRelayRejected("object_spawn_rejected", playerId, room->GetRoomId());
			return;
		}
		if (result == HostAuthorityMutationResult::Duplicate)
			return;
		LogManager::ChannelInfo(
			"host_authority",
			"object_spawn_accepted",
			"host_player_id=" + std::to_string(playerId) +
			" room_id=" + std::to_string(room->GetRoomId()) +
			" object_id=" + std::to_string(
				static_cast<uint16>(packet.Record.EntityIdentifier)) +
			" definition_id=" + std::to_string(packet.Record.PrefabDefinitionIdentifier));

		HostAuthorityPacket::HostObjectSpawnPacket notification = packet;
		HostAuthorityBroadcaster::BroadcastFixed(
			*sessionRef,
			room,
			InvalidPlayerId,
			PacketIdentifier::S2CObjectSpawnNotification,
			notification);
	});
}

// 삭제도 생성과 같은 authority/epoch fence를 통과해야 합니다. 늦게 도착한 이전
// 호스트의 삭제가 새 월드 오브젝트를 지우지 못하도록 state revision까지 검사합니다.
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
		const HostAuthorityObjectDespawnRequest request{
			.Context = ToDomain(packet.Context),
			.HostPlayerId = playerId,
			.EntityIdentifier = packet.Record.EntityIdentifier,
			.Revision = packet.Record.StateRevision,
			.Fingerprint = Fingerprint(packet.Record)
		};
		const HostAuthorityMutationResult result =
			room->AcceptHostObjectDespawn(request);
		if (result != HostAuthorityMutationResult::Accepted)
			return;

		HostAuthorityPacket::HostObjectDespawnPacket notification = packet;
		HostAuthorityBroadcaster::BroadcastFixed(
			*sessionRef,
			room,
			playerId,
			PacketIdentifier::S2CObjectDespawnNotification,
			notification);
		room->PublishArtworkOwnership();
	});
}

// 상태 효과의 적중/대상 판정은 Unity 호스트가 끝냅니다. 서버는 그 판정을 다시 계산하지
// 않고 현재 호스트 출처, epoch, effectInstanceId 멱등성만 검증해 방에 확정 전파합니다.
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
		const HostAuthorityStateEffectRequest request{
			.Context = ToDomain(packet.Context),
			.HostPlayerId = playerId,
			.EffectInstanceId = packet.Record.EffectInstanceIdentifier,
			.TargetEntityIdentifier = packet.Record.TargetEntityIdentifier,
			.SourceEntityIdentifier = packet.Record.SourceEntityIdentifier,
			.Fingerprint = Fingerprint(packet.Record)
		};
		const HostAuthorityMutationResult result =
			room->AcceptHostStateEffect(request);
		if (result != HostAuthorityMutationResult::Accepted)
			return;

		HostAuthorityPacket::HostStateEffectApplyPacket notification = packet;
		HostAuthorityBroadcaster::BroadcastFixed(
			*sessionRef,
			room,
			playerId,
			PacketIdentifier::S2CStateEffectAppliedNotification,
			notification);
	});
}

// 적용과 해제는 같은 effectInstanceId 원장을 공유합니다. 같은 해제의 재전송은
// Duplicate로 흡수하며 참가자에게 동일 이벤트를 두 번 broadcast하지 않습니다.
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
		const HostAuthorityStateEffectRemovalRequest request{
			.Context = ToDomain(packet.Context),
			.HostPlayerId = playerId,
			.EffectInstanceId = packet.Record.EffectInstanceIdentifier,
			.TargetEntityIdentifier = packet.Record.TargetEntityIdentifier,
			.Fingerprint = Fingerprint(packet.Record)
		};
		const HostAuthorityMutationResult result =
			room->AcceptHostStateEffectRemoval(request);
		if (result != HostAuthorityMutationResult::Accepted)
			return;

		HostAuthorityPacket::HostStateEffectRemovePacket notification = packet;
		HostAuthorityBroadcaster::BroadcastFixed(
			*sessionRef,
			room,
			playerId,
			PacketIdentifier::S2CStateEffectRemovedNotification,
			notification);
	});
}
