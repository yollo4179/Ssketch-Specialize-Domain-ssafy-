#pragma once

#include "Model/Room/RoomTypes.h"
#include "Packets/HostAuthority/HostAuthorityPacket.h"

#include <memory>

class ClientSession;
class Room;

class HostAuthorityHandler final
{
public:
	static bool HandleProtocolCapability(
		ClientSession& session,
		const HostAuthorityPacket::C2SProtocolCapabilityRequestPacket& packet);
	static bool HandleSimulationReady(
		ClientSession& session,
		const HostAuthorityPacket::C2SSimulationReadyRequestPacket& packet);
	static bool HandleCharacterInteraction(
		ClientSession& session,
		const HostAuthorityPacket::C2SCharacterInteractionRequestPacket& packet);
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
	static bool HandleGameLifecycle(
		ClientSession& session,
		const HostAuthorityPacket::HostGameLifecyclePacket& packet);
	static bool HandleGameLifecycleReady(
		ClientSession& session,
		const HostAuthorityPacket::C2SGameLifecycleReadyPacket& packet);

	// 물리 호스트가 떠나면 로비 방장 승계와 별개로 현재 authority epoch를 종료합니다.
	static void HandleAuthorityHostDeparture(
		ClientSession& sourceSession,
		const std::shared_ptr<Room>& room,
		PlayerId departingPlayerId);
	static bool HandleAuthorityHostStall(
		ClientSession& sourceSession,
		const std::shared_ptr<Room>& room,
		uint32 serverTick);
	static void SendAuthorityContextNotifications(
		ClientSession& sourceSession,
		const std::shared_ptr<Room>& room);
	static void SendMembershipDeparture(
		ClientSession& sourceSession,
		const std::shared_ptr<Room>& room,
		PlayerId departingPlayerId);

private:
	HostAuthorityHandler() = delete;
};
