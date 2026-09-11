#include "pch.h"

#include "Handler/HostAuthority/HostAuthorityHandler.h"
#include "Handler/Utils/PacketUtils.h"

#include "Model/Player/Player.h"
#include "Model/Room/Room.h"
#include "Model/Room/Managers/RoomManager.h"

#include "Network/UDP/UdpService.h"

#include "Packets/PacketIdentifier.h"
#include "Packets/PacketResultCode.h"
#include "Packets/InGame/Phase/GamePhasePacket.h"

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

	HostAuthorityPacket::WorldContext ToWire(
		const HostAuthorityWorldContext& context)
	{
		return {
			.RoomIdentifier = static_cast<uint32>(context.RoomIdentifier),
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

	void SendObjectCommit(
		ClientSession& target,
		const HostAuthorityPacket::C2SHostObjectStateCommitRequestPrefix& sourcePrefix,
		PacketBytes payload,
		uint32 targetEntityIdentifier)
	{
		HostAuthorityPacket::C2SHostObjectStateCommitRequestPrefix prefix = sourcePrefix;
		prefix.Header.packetId = static_cast<uint16>(
			PacketIdentifier::S2CObjectStateCommitNotification);
		prefix.ChangeCount = 0;
		prefix.PayloadBytes = 0;

		std::vector<BYTE> bytes(sizeof(prefix));
		std::memcpy(bytes.data(), &prefix, sizeof(prefix));
		std::size_t offset = 0;
		while (offset < payload.size())
		{
			HostAuthorityPacket::ObjectChangeHeader change{};
			std::memcpy(&change, payload.data() + offset, sizeof(change));
			const std::size_t changeSize = sizeof(change) + change.PayloadBytes;
			if (change.AudienceEntityIdentifier == 0 ||
				change.AudienceEntityIdentifier == targetEntityIdentifier)
			{
				bytes.insert(
					bytes.end(),
					payload.begin() + static_cast<std::ptrdiff_t>(offset),
					payload.begin() + static_cast<std::ptrdiff_t>(offset + changeSize));
				++prefix.ChangeCount;
				prefix.PayloadBytes = static_cast<uint16>(
					prefix.PayloadBytes + changeSize);
			}
			offset += changeSize;
		}
		prefix.Header.size = static_cast<uint16>(bytes.size());
		std::memcpy(bytes.data(), &prefix, sizeof(prefix));
		PacketUtils::SendBytes(target, bytes);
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

	void BroadcastWorldTransaction(
		ClientSession& source,
		const std::shared_ptr<Room>& room,
		const HostAuthorityPacket::C2HWorldTransactionRequestPrefix& sourcePrefix,
		PacketBytes payload)
	{
		HostAuthorityPacket::C2HWorldTransactionRequestPrefix prefix = sourcePrefix;
		prefix.Header.packetId = static_cast<uint16>(
			PacketIdentifier::H2CWorldTransactionNotification);
		prefix.Header.size = static_cast<uint16>(sizeof(prefix) + payload.size());

		std::vector<BYTE> bytes(sizeof(prefix));
		std::memcpy(bytes.data(), &prefix, sizeof(prefix));
		bytes.insert(bytes.end(), payload.begin(), payload.end());
		for (const PlayerId playerId : room->GetPlayerIds())
		{
			const auto target = source.GetSessionManager().FindByPlayerId(playerId);
			if (target != nullptr && target->IsConnected())
				PacketUtils::SendBytes(*target, bytes);
		}
	}

	void SendAttackCommit(
		ClientSession& target,
		const HostAuthorityPacket::C2HAttackResultRequestPrefix& sourcePrefix,
		const HostAuthorityPacket::AttackChangeHeader& change,
		PacketBytes payload,
		uint32 targetEntityIdentifier)
	{
		HostAuthorityPacket::C2HAttackResultRequestPrefix prefix = sourcePrefix;
		prefix.Header.packetId = static_cast<uint16>(
			PacketIdentifier::S2CAttackResultNotification);
		const bool visible = change.AudienceEntityIdentifier == 0 ||
			change.AudienceEntityIdentifier == targetEntityIdentifier;
		prefix.ChangeCount = visible ? 1 : 0;
		prefix.PayloadBytes = visible ? static_cast<uint16>(payload.size()) : 0;

		std::vector<BYTE> bytes(sizeof(prefix));
		std::memcpy(bytes.data(), &prefix, sizeof(prefix));
		if (visible) bytes.insert(bytes.end(), payload.begin(), payload.end());
		prefix.Header.size = static_cast<uint16>(bytes.size());
		std::memcpy(bytes.data(), &prefix, sizeof(prefix));
		PacketUtils::SendBytes(target, bytes);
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
			PacketIdentifier::S2CSimulationEndedNotification,
			notification);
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
			room->PushJob([sessionRef, room]()
			{
				HostAuthorityHandler::ConfigureWaitingRoomAuthority(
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

		HostAuthorityPacket::S2CSimulationStartedNotificationPacket notification{};

		notification.Context = packet.Context;
		notification.StartHostTick = 1;
		notification.RandomSeed = randomSeed;

		BroadcastFixed(
			*sessionRef,
			room,
			InvalidPlayerId,
			PacketIdentifier::S2CSimulationStartedNotification,
			notification);
		room->SetState(RoomState::Playing);

		SessionManager* sessionManager = &sessionRef->GetSessionManager();

		/*
		 * Legacy GamePhase timer/broadcast path is intentionally kept but disabled.
		 * GameLoopService now owns server-time Phase/Round transitions and packets.
		 */
#if 0
		const std::weak_ptr<Room> weakRoom = room;
		room->SetPhaseUpdateCallback(
			[sessionManager, weakRoom](
				RoomId roomId, GamePhase phase, uint32 phaseSequence,
				uint64 phaseEndServerTimeMs)
			{
				const auto legacyRoom = weakRoom.lock();
				if (legacyRoom == nullptr || legacyRoom->GetRoomId() != roomId)
					return;
				GamePhasePacket::S2CGamePhaseUpdateNotificationPacket phaseNotification{};
				phaseNotification.Phase = phase;
				phaseNotification.PhaseSequence = phaseSequence;
				phaseNotification.PhaseEndServerTimeMs = phaseEndServerTimeMs;
				for (const PlayerId targetPlayerId : legacyRoom->GetPlayerIds())
				{
					const auto targetSession = sessionManager->FindByPlayerId(targetPlayerId);
					if (targetSession != nullptr && targetSession->IsConnected())
						PacketUtils::SendFixed(*targetSession,
							PacketIdentifier::S2CGamePhaseUpdateNotification,
							phaseNotification);
				}
			});
		room->StartPhase(GamePhase::Phase1, std::chrono::seconds(3));
#endif

		room->StartGameLoop(*sessionManager);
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
		BroadcastFixed(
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
			.Fingerprint = fingerprint
		};
		const HostAuthorityMutationResult accepted =
			room->AcceptHostObjectStateCommit(request);
		if (accepted != HostAuthorityMutationResult::Accepted)
		{
			if (accepted == HostAuthorityMutationResult::Rejected)
			{
				LogManager::ChannelWarn(
					"host_authority",
					"object_state_commit_rejected",
					"host_player_id=" + std::to_string(hostPlayerId) +
					" room_id=" + std::to_string(room->GetRoomId()) +
					" object_id=" + std::to_string(objectState.ObjectEntityIdentifier) +
					" request_id=" + std::to_string(prefix.RequestIdentifier) +
					" commit_sequence=" + std::to_string(prefix.CommitSequence));
			}
			return;
		}
		LogManager::ChannelInfo(
			"host_authority",
			"object_state_commit_accepted",
			"host_player_id=" + std::to_string(hostPlayerId) +
			" room_id=" + std::to_string(room->GetRoomId()) +
			" object_id=" + std::to_string(objectState.ObjectEntityIdentifier) +
			" request_id=" + std::to_string(prefix.RequestIdentifier) +
			" commit_sequence=" + std::to_string(prefix.CommitSequence));

		const PacketBytes committedPayload{
			payloadCopy.data(), payloadCopy.size() };
		for (const PlayerId playerId : room->GetPlayerIds())
		{
			const auto target = sessionRef->GetSessionManager().FindByPlayerId(playerId);
			if (target == nullptr || target->IsConnected() == false)
				continue;
			SendObjectCommit(
				*target,
				prefix,
				committedPayload,
				static_cast<uint32>(room->GetEntityId(playerId)));
		}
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
			SendAttackCommit(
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
		BroadcastWorldTransaction(
			*sessionRef, room, prefix, committedPayload);
	});
}

// 2400/2401은 "현재 호스트만 생성 확정 가능"한 TCP relay입니다. Room 검증이
// host player + WorldContext + 동적 EntityId 범위 + revision/idempotency를 한 번에 확인합니다.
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
			.Fingerprint = Fingerprint(packet.Record)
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
		BroadcastFixed(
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
		BroadcastFixed(
			*sessionRef,
			room,
			playerId,
			PacketIdentifier::S2CObjectDespawnNotification,
			notification);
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
		BroadcastFixed(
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
		BroadcastFixed(
			*sessionRef,
			room,
			playerId,
			PacketIdentifier::S2CStateEffectRemovedNotification,
			notification);
	});
}

// 게임 phase 역시 호스트가 제안하지만 Room의 단일 writer가 revision/epoch를 확정합니다.
// Teardown은 권위 세대를 닫아 이후 도착하는 UDP snapshot도 즉시 무효화합니다.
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
		const HostAuthorityLifecycleRequest request{
			.Context = ToDomain(packet.Context),
			.HostPlayerId = playerId,
			.LifecycleRevision = packet.Record.LifecycleRevision,
			.Phase = static_cast<uint8>(packet.Record.Phase),
			.Fingerprint = Fingerprint(packet.Record)
		};
		const HostAuthorityMutationResult result =
			room->AcceptHostLifecycle(request);
		if (result != HostAuthorityMutationResult::Accepted)
			return;

		HostAuthorityPacket::HostGameLifecyclePacket notification = packet;
		BroadcastFixed(
			*sessionRef,
			room,
			playerId,
			PacketIdentifier::S2CGameLifecycleNotification,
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
		const HostAuthorityLifecycleReadyRequest request{
			.Context = ToDomain(packet.Context),
			.PlayerIdentifier = playerId,
			.LifecycleRevision = packet.LifecycleRevision,
			.BaselineRevision = packet.BaselineRevision,
			.IsReady = packet.IsReady != 0,
			.ActorEntityIdentifier = actorEntityId
		};
		if (room->AcceptHostLifecycleReady(request) == false)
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
			PacketIdentifier::S2CGameLifecycleReadyNotification,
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
		PacketIdentifier::S2CGameLifecycleNotification,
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
	const RoomId roomIdentifier = room->GetRoomId();
	const PlayerId hostPlayerIdentifier = room->GetHostPlayerId();
	HostAuthorityEndedInfo ended{};
	const HostAuthorityStallCheckRequest request{
		.ServerTick = serverTick,
		.TimeoutMilliseconds = HostSnapshotStallTimeoutMilliseconds,
		.EndedInfo = ended
	};
	if (room->EndHostAuthorityIfStalled(request) == false)
	{
		return false;
	}

	LogManager::ChannelError(
		"host_authority",
		"host_snapshot_stalled",
		"room_id=" + std::to_string(roomIdentifier) +
		" host_player_id=" + std::to_string(hostPlayerIdentifier) +
		" world_epoch=" + std::to_string(ended.Context.WorldEpoch) +
		" authority_epoch=" + std::to_string(ended.Context.AuthorityEpoch) +
		" last_host_tick=" + std::to_string(ended.LastHostTick) +
		" timeout_ms=" +
			std::to_string(HostSnapshotStallTimeoutMilliseconds));

	HostAuthorityPacket::HostGameLifecyclePacket lifecycle{};
	lifecycle.Context = ToWire(ended.Context);
	lifecycle.Record.LifecycleRevision = ended.LifecycleRevision;
	lifecycle.Record.Phase = HostAuthorityPacket::GamePhase::Teardown;
	lifecycle.Record.EffectiveTick = ended.LastHostTick;
	BroadcastFixed(
		sourceSession,
		room,
		InvalidPlayerId,
		PacketIdentifier::S2CGameLifecycleNotification,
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

// 2502은 플레이어별 SelfEntityIdentifier만 달라지는 개인화 notification입니다.
// HostPlayerIdentifier와 WorldContext는 방 전체가 같아야 하며, 이후 모든 2000/2700
// 패킷이 이 context를 그대로 반향해야 합니다.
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
		notification.HostPlayerIdentifier = static_cast<uint32>(hostPlayerId);
		notification.SelfEntityIdentifier =
			static_cast<uint32>(room->GetEntityId(playerId));
		notification.SimulationFrequency = HostAuthorityPacket::SimulationHz;
		notification.InputSendFrequency = HostAuthorityPacket::InputSendHz;
		notification.SnapshotFrequency = HostAuthorityPacket::SnapshotHz;
		notification.DynamicEntityIdentifierBase =
			static_cast<uint32>(HostAuthorityPacket::DynamicEntityBase);
		notification.ContentHash = HostAuthorityPacket::ContentHash;
		notification.MaximumPlayers = static_cast<uint8>(
			std::min<uint32>(4, room->GetMaxPlayerCount()));
		PacketUtils::SendFixed(
			*target,
			PacketIdentifier::S2CAuthorityContextNotification,
			notification);
	}
}

void HostAuthorityHandler::SendSimulationStartedNotifications(
	ClientSession& sourceSession,
	const std::shared_ptr<Room>& room,
	uint32 startHostTick,
	uint32 randomSeed)
{
	if (room == nullptr || room->IsHostAuthorityActive() == false)
		return;

	HostAuthorityPacket::S2CSimulationStartedNotificationPacket notification{};
	notification.Context = ToWire(room->GetHostAuthorityContext());
	notification.StartHostTick = startHostTick;
	notification.RandomSeed = randomSeed;
	BroadcastFixed(
		sourceSession,
		room,
		InvalidPlayerId,
		PacketIdentifier::S2CSimulationStartedNotification,
		notification);
}

bool HostAuthorityHandler::ConfigureWaitingRoomAuthority(
	ClientSession& sourceSession,
	const std::shared_ptr<Room>& room,
	bool forceNewContext)
{
	if (room == nullptr || room->GetState() != RoomState::Waiting ||
		room->GetRoomId() > std::numeric_limits<uint32>::max())
	{
		return false;
	}

	const std::vector<PlayerId> playerIds = room->GetPlayerIds();
	if (playerIds.empty() || playerIds.size() > 4)
		return false;

	// 구형 좌표 fallback은 없습니다. 모두 같은 v3 schema를 협상한 방만 2000~2003를
	// 열고, 혼합 버전 방은 정적 대기실로 남겨 GameStart 검증에서 명확히 거절합니다.
	for (const PlayerId playerId : playerIds)
	{
		const auto target = sourceSession.GetSessionManager().FindByPlayerId(playerId);
		if (target == nullptr || target->IsConnected() == false ||
			target->HasHostAuthorityCapability() == false)
		{
			return false;
		}
	}

	HostAuthorityWorldContext context{};
	const uint32 waitingRoomSeed = static_cast<uint32>(room->GetRoomId());
	const HostAuthorityWaitingRoomConfigurationRequest request{
		.ContentHash = HostAuthorityPacket::ContentHash,
		.RandomSeed = waitingRoomSeed,
		.ExpectedPlayerIds = playerIds,
		.ForceNewContext = forceNewContext,
		.Context = context
	};
	if (room->ConfigureWaitingRoomAuthority(request) == false)
	{
		return false;
	}

	// context가 바뀌면 이전 호스트 endpoint를 기다리던 입력도 같은 세대가 아니므로
	// 제거합니다. 다음 2000부터 현재 호스트 endpoint로 다시 큐잉됩니다.
	if (forceNewContext)
		sourceSession.GetUdpService().ClearHostAuthorityRoom(room->GetRoomId());

	SendAuthorityContextNotifications(sourceSession, room);
	SendSimulationStartedNotifications(sourceSession, room, 1, waitingRoomSeed);
	return true;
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
	const HostAuthorityIngressOrderRequest request{
		.Context = context,
		.PlayerIdentifier = departingPlayerId
	};
	const uint64 ingressOrder = room->NextHostAuthorityIngressOrder(request);
	if (actorEntityId == InvalidEntityId || ingressOrder == 0)
		return;

	const auto host = sourceSession.GetSessionManager().FindByPlayerId(
		room->GetHostPlayerId());
	if (host == nullptr || host->IsConnected() == false)
		return;

	HostAuthorityPacket::S2CMembershipChangeNotificationPacket notification{};
	notification.Context = ToWire(context);
	notification.ActorEntityIdentifier = static_cast<uint32>(actorEntityId);
	notification.PlayerIdentifier = static_cast<uint32>(departingPlayerId);
	notification.State = HostAuthorityPacket::MembershipState::Disconnected;
	notification.IngressOrder = ingressOrder;
	PacketUtils::SendFixed(
		*host,
		PacketIdentifier::S2CMembershipChangeNotification,
		notification);
}
