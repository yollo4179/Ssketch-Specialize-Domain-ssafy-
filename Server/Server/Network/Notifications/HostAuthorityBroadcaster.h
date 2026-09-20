#pragma once
#include "Network/Packet/PacketUtils.h"
#include "Packets/HostAuthority/HostAuthorityPacket.h"
#include "Packets/PacketTypes.h"
#include "Model/Room/Room.h"
#include "Session/SessionManager.h"

class HostAuthorityBroadcaster final
{
public:
	static std::vector<BYTE> BuildArtworkOwnership(const ArtworkOwnershipPublished& event);
	static void BroadcastArtworkOwnership(SessionManager& sessions, const Room& room,
		const ArtworkOwnershipPublished& event);
    template<typename Packet>
    static void BroadcastFixed(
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
    static void SendAuthorityContextNotifications(
	ClientSession& sourceSession,
	const std::shared_ptr<Room>& room);
    static void SendSimulationStartedNotifications(
	ClientSession& sourceSession,
	const std::shared_ptr<Room>& room,
	uint32 startHostTick,
	uint32 randomSeed);
	static bool SendMigrationSeed(
		ClientSession& sourceSession,
		const HostAuthorityMigrationInfo& migration);
    static void SendObjectCommit(
		ClientSession& target,
		const HostAuthorityPacket::C2SHostObjectStateCommitRequestPrefix& sourcePrefix,
		PacketBytes payload,
		uint32 targetEntityIdentifier);
    static void BroadcastWorldTransaction(
		ClientSession& source,
		const std::shared_ptr<Room>& room,
		const HostAuthorityPacket::C2HWorldTransactionRequestPrefix& sourcePrefix,
		PacketBytes payload);
    static void SendAttackCommit(
		ClientSession& target,
		const HostAuthorityPacket::C2HAttackResultRequestPrefix& sourcePrefix,
		const HostAuthorityPacket::AttackChangeHeader& change,
		PacketBytes payload,
		uint32 targetEntityIdentifier);

    static void BroadcastSimulationEnded(ClientSession&, const std::shared_ptr<Room>&,
        const HostAuthorityWorldContext&, HostAuthorityPacket::SimulationEndReason, PlayerId);
    static void SendMembershipDeparture(ClientSession&, const std::shared_ptr<Room>&,
        PlayerId departingPlayerId, EntityId actorEntityId, uint64 ingressOrder);
private:
    HostAuthorityBroadcaster() = delete;
};
