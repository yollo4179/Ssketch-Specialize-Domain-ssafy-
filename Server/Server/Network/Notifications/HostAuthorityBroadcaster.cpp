#include "pch.h"
#include "Network/Notifications/HostAuthorityBroadcaster.h"

std::vector<BYTE> HostAuthorityBroadcaster::BuildArtworkOwnership(const ArtworkOwnershipPublished& event)
{
    if (event.Artworks.size() > MaxRoomPlayerCount) return {};
    HostAuthorityPacket::S2CArtworkOwnershipPrefix prefix{};
    prefix.GameLoopId = event.GameLoopId;
    prefix.Round = event.Round;
    prefix.ArtworkCount = static_cast<uint8>(event.Artworks.size());
    PacketUtils::SetHeader(prefix.Header, PacketIdentifier::S2CArtworkOwnershipNotification,
        sizeof(prefix) + event.Artworks.size() * sizeof(HostAuthorityPacket::ArtworkOwnershipRecord));
    std::vector<BYTE> bytes;
    PacketUtils::Append(bytes, prefix);
    for (const auto& artwork : event.Artworks)
        PacketUtils::Append(bytes, HostAuthorityPacket::ArtworkOwnershipRecord{
            artwork.ArtworkIdentifier, artwork.OriginalOwner, artwork.CurrentOwner, artwork.Carrier,
            artwork.CurrentHouseOwner});
    return bytes;
}

void HostAuthorityBroadcaster::BroadcastArtworkOwnership(SessionManager& sessions, const Room& room,
    const ArtworkOwnershipPublished& event)
{
    const auto bytes = BuildArtworkOwnership(event);
    if (bytes.empty()) return;
    for (const auto player : room.GetPlayerIds())
        if (const auto session = sessions.FindByPlayerId(player))
            PacketUtils::SendBytes(*session, bytes);
}
#include <algorithm>

namespace
{
HostAuthorityPacket::WorldContext ToWire(
		const HostAuthorityWorldContext& context)
	{
		return {
			.RoomIdentifier = static_cast<uint32>(context.RoomIdentifier),
			.WorldEpoch = context.WorldEpoch,
			.AuthorityEpoch = context.AuthorityEpoch
		};
	}
}

void HostAuthorityBroadcaster::SendObjectCommit(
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

void HostAuthorityBroadcaster::BroadcastWorldTransaction(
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

void HostAuthorityBroadcaster::SendAttackCommit(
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

void HostAuthorityBroadcaster::BroadcastSimulationEnded(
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

void HostAuthorityBroadcaster::SendAuthorityContextNotifications(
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

void HostAuthorityBroadcaster::SendSimulationStartedNotifications(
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

bool HostAuthorityBroadcaster::SendMigrationSeed(
	ClientSession& sourceSession,
	const HostAuthorityMigrationInfo& migration)
{
	if (migration.MigrationIdentifier == 0 ||
		migration.HostPlayerIdentifier == InvalidPlayerId ||
		migration.CharacterSeeds.size() > HostAuthorityPacket::MaximumCharactersPerRoom)
	{
		return false;
	}

	const auto target = sourceSession.GetSessionManager().FindByPlayerId(
		migration.HostPlayerIdentifier);
	if (target == nullptr || target->IsConnected() == false ||
		target->HasHostAuthorityCapability() == false)
	{
		return false;
	}

	HostAuthorityPacket::S2CHostMigrationSeedNotificationPrefix prefix{};
	prefix.Context = ToWire(migration.Context);
	prefix.MigrationIdentifier = migration.MigrationIdentifier;
	prefix.HasSeed = migration.CharacterSeeds.empty() ? 0 : 1;
	prefix.CharacterCount = static_cast<uint8>(migration.CharacterSeeds.size());
	const std::size_t packetSize = sizeof(prefix) +
		migration.CharacterSeeds.size() *
			sizeof(HostAuthorityPacket::HostMigrationCharacterSeedRecord);
	PacketUtils::SetHeader(
		prefix.Header,
		PacketIdentifier::S2CHostMigrationSeedNotification,
		packetSize);

	std::vector<BYTE> bytes;
	bytes.reserve(packetSize);
	PacketUtils::Append(bytes, prefix);
	for (const HostAuthorityCharacterMigrationSeed& seed : migration.CharacterSeeds)
	{
		PacketUtils::Append(bytes,
			HostAuthorityPacket::HostMigrationCharacterSeedRecord{
				.EntityIdentifier = static_cast<uint32>(seed.EntityIdentifier),
				.PositionX = seed.PositionX,
				.PositionY = seed.PositionY,
				.PositionZ = seed.PositionZ,
				.VisualYaw = seed.VisualYaw
			});
	}
	PacketUtils::SendBytes(*target, bytes);
	return true;
}

void HostAuthorityBroadcaster::SendMembershipDeparture(
    ClientSession& sourceSession, const std::shared_ptr<Room>& room,
    PlayerId departingPlayerId, EntityId actorEntityId, uint64 ingressOrder)
{
	const auto host = sourceSession.GetSessionManager().FindByPlayerId(
		room->GetHostPlayerId());
	if (host == nullptr || host->IsConnected() == false)
		return;

	HostAuthorityPacket::S2CMembershipChangeNotificationPacket notification{};
	notification.Context = ToWire(room->GetHostAuthorityContext());
	notification.ActorEntityIdentifier = static_cast<uint32>(actorEntityId);
	notification.PlayerIdentifier = static_cast<uint32>(departingPlayerId);
	notification.State = HostAuthorityPacket::MembershipState::Disconnected;
	notification.IngressOrder = ingressOrder;
	PacketUtils::SendFixed(
		*host,
		PacketIdentifier::S2CMembershipChangeNotification,
		notification);
}
