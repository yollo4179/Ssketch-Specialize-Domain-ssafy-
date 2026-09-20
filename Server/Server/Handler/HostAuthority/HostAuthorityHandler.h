#pragma once

#include "Model/Room/Types/RoomTypes.h"
#include "Packets/HostAuthority/HostAuthorityPacket.h"
#include "Packets/PacketTypes.h"

#include <memory>

class ClientSession;
class Room;

class HostAuthorityHandler final
{
public:
	static bool HandleArtworkHouseEntry(ClientSession& session,
		const HostAuthorityPacket::C2SArtworkHouseEntryPacket& packet);
	static bool HandleProtocolCapability(
		ClientSession& session,
		const HostAuthorityPacket::C2SProtocolCapabilityRequestPacket& packet);

	static bool HandleSimulationReady(
		ClientSession& session,
		const HostAuthorityPacket::C2SSimulationReadyRequestPacket& packet);
	static bool HandleMigrationReady(
		ClientSession& session,
		const HostAuthorityPacket::C2SHostMigrationReadyRequestPacket& packet);

	static bool HandleCharacterInteraction(
		ClientSession& session,
		const HostAuthorityPacket::C2SCharacterInteractionRequestPacket& packet);

	static bool HandleObjectInteraction(
		ClientSession& session,
		const HostAuthorityPacket::C2SObjectInteractionRequestPacket& packet);

	static bool HandleObjectInteractionResult(
		ClientSession& session,
		const HostAuthorityPacket::C2SHostObjectInteractionResultRequestPacket& packet);

	static bool HandleObjectStateCommit(
		ClientSession& session,
		const HostAuthorityPacket::C2SHostObjectStateCommitRequestPrefix& prefix,
		PacketBytes payload);

	static bool HandleAttackResult(
		ClientSession& session,
		const HostAuthorityPacket::C2HAttackResultRequestPrefix& prefix,
		PacketBytes payload);

	static bool HandleWorldTransaction(
		ClientSession& session,
		const HostAuthorityPacket::C2HWorldTransactionRequestPrefix& prefix,
		PacketBytes payload);

	static bool HandleObjectSpawn(
		ClientSession& session,
		const HostAuthorityPacket::HostObjectSpawnPacket& packet);

	static bool HandleObjectDespawn(
		ClientSession& session,
		const HostAuthorityPacket::HostObjectDespawnPacket& packet);

	static bool HandleStateEffectApply(
		ClientSession& session,
		const HostAuthorityPacket::HostStateEffectApplyPacket& packet);

	static bool HandleStateEffectRemove(
		ClientSession& session,
		const HostAuthorityPacket::HostStateEffectRemovePacket& packet);

private:
	HostAuthorityHandler() = delete;
};
