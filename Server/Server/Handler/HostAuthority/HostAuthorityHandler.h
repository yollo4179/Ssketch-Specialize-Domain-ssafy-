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
	static bool HandleProtocolCapability(
		ClientSession& session,
		const HostAuthorityPacket::C2SProtocolCapabilityRequestPacket& packet);
	static bool HandleSimulationReady(
		ClientSession& session,
		const HostAuthorityPacket::C2SSimulationReadyRequestPacket& packet);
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
	static bool HandleGameLifecycle(
		ClientSession& session,
		const HostAuthorityPacket::HostGameLifecyclePacket& packet);
	static bool HandleGameLifecycleReady(
		ClientSession& session,
		const HostAuthorityPacket::C2SGameLifecycleReadyPacket& packet);
	// 같은 코드의 참가자 전원이 v3 capability를 협상한 WaitingRoom에 입력 기반
	// 권위 세션을 열거나, 명단 변경 뒤 새 epoch로 갱신합니다.
	static bool ConfigureWaitingRoomAuthority(
		ClientSession& sourceSession,
		const std::shared_ptr<Room>& room,
		bool forceNewContext);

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
	// WaitingRoom은 로딩 barrier 없이 이미 준비된 씬이므로 2502 직후 2600를 보냅니다.
	static void SendSimulationStartedNotifications(
		ClientSession& sourceSession,
		const std::shared_ptr<Room>& room,
		uint32 startHostTick,
		uint32 randomSeed);
	static void SendMembershipDeparture(
		ClientSession& sourceSession,
		const std::shared_ptr<Room>& room,
		PlayerId departingPlayerId);

private:
	HostAuthorityHandler() = delete;
};
