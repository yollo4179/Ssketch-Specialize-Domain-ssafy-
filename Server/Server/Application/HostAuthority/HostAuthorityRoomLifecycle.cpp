#include "pch.h"
#include "Application/HostAuthority/HostAuthorityRoomLifecycle.h"
#include "Network/Notifications/HostAuthorityBroadcaster.h"
#include "Network/UDP/UdpService.h"
#include "Model/Room/Room.h"
#include "Session/SessionManager.h"
#include <algorithm>
#include <limits>

void HostAuthorityRoomLifecycle::HandleAuthorityHostDeparture(
	ClientSession& sourceSession,
	const std::shared_ptr<Room>& room,
	PlayerId departingPlayerId)
{
	if (room == nullptr || departingPlayerId == InvalidPlayerId)
		return;

	HostAuthorityEndedInfo ended{};
	if (room->EndHostAuthority(departingPlayerId, ended, GameLoopEndReason::HostLeft) == false)
		return;

	HostAuthorityBroadcaster::BroadcastSimulationEnded(
		sourceSession,
		room,
		ended.Context,
		HostAuthorityPacket::SimulationEndReason::HostLeft,
		departingPlayerId);
	sourceSession.GetUdpService().ClearHostAuthorityRoom(room->GetRoomId());
}

bool HostAuthorityRoomLifecycle::HandleAuthorityHostStall(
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

	HostAuthorityBroadcaster::BroadcastSimulationEnded(
		sourceSession,
		room,
		ended.Context,
		HostAuthorityPacket::SimulationEndReason::HostStalled,
		InvalidPlayerId);
	sourceSession.GetUdpService().ClearHostAuthorityRoom(room->GetRoomId());
	ConfigureWaitingRoomAuthority(sourceSession, room, false);
	return true;
}

bool HostAuthorityRoomLifecycle::ConfigureWaitingRoomAuthority(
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
	const HostAuthorityWorldContext previousContext =
		room->GetHostAuthorityContext();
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
	if (context != previousContext)
		sourceSession.GetUdpService().ClearHostAuthorityRoom(room->GetRoomId());

	// 호스트가 유지되는 대기실 명단 변경은 현재 host tick을 이어 줍니다. 1부터
	// 다시 시작시키면 새 참가자의 입력이 과거 tick이 되고 남은 actor도 재생성됩니다.
	HostAuthorityBroadcaster::SendAuthorityContextNotifications(sourceSession, room);

	HostAuthorityMigrationInfo migration{};
	if (room->TryGetHostAuthorityMigrationInfo(migration))
	{
		// actor 구성과 seed 적용은 허용하지만, 새 호스트가 실제 적용 완료를
		// 2510으로 확인하기 전에는 2600을 보내지 않습니다. 따라서 첫 물리 tick과
		// 2002 송신이 스폰 위치에서 먼저 시작될 수 없습니다.
		return HostAuthorityBroadcaster::SendMigrationSeed(
			sourceSession, migration);
	}

	const uint32 startHostTick = std::max<uint32>(
		1,
		room->GetHostAuthorityLatestHostTick());
	HostAuthorityBroadcaster::SendSimulationStartedNotifications(
		sourceSession, room, startHostTick, waitingRoomSeed);
	return true;
}

bool HostAuthorityRoomLifecycle::HandleWaitingRoomMigrationTimeout(
	ClientSession& sourceSession,
	const std::shared_ptr<Room>& room,
	uint32 serverTick)
{
	if (room == nullptr)
		return false;
	constexpr uint32 MigrationRestoreTimeoutMilliseconds = 10'000;
	const RoomId roomIdentifier = room->GetRoomId();
	const PlayerId hostPlayerIdentifier = room->GetHostPlayerId();
	HostAuthorityEndedInfo ended{};
	const HostAuthorityStallCheckRequest request{
		.ServerTick = serverTick,
		.TimeoutMilliseconds = MigrationRestoreTimeoutMilliseconds,
		.EndedInfo = ended
	};
	if (room->EndHostAuthorityMigrationIfTimedOut(request) == false)
		return false;

	LogManager::ChannelError(
		"host_authority",
		"waiting_room_migration_restore_timed_out",
		"room_id=" + std::to_string(roomIdentifier) +
		" host_player_id=" + std::to_string(hostPlayerIdentifier) +
		" world_epoch=" + std::to_string(ended.Context.WorldEpoch) +
		" authority_epoch=" + std::to_string(ended.Context.AuthorityEpoch) +
		" timeout_ms=" + std::to_string(MigrationRestoreTimeoutMilliseconds));

	// 응답이 없다고 spawn 복원이 끝났다고 간주하지 않습니다. 권위 세션을 종료해
	// 정적 대기실로 돌아가며, 다음 명단 변경 때 새 context로 다시 협상할 수 있습니다.
	HostAuthorityBroadcaster::BroadcastSimulationEnded(
		sourceSession,
		room,
		ended.Context,
		HostAuthorityPacket::SimulationEndReason::ProtocolFailure,
		InvalidPlayerId);
	sourceSession.GetUdpService().ClearHostAuthorityRoom(roomIdentifier);
	return true;
}

bool HostAuthorityRoomLifecycle::HandleMatchCompleted(
	ClientSession& sourceSession,
	const std::shared_ptr<Room>& room,
	const HostAuthorityEndedInfo& endedInfo
)
{
	if (room == nullptr ||
		room->GetState() != RoomState::Waiting)
	{
		return false;
	}

	if (endedInfo.Context.RoomIdentifier != room->GetRoomId())
		return false;

	HostAuthorityBroadcaster::BroadcastSimulationEnded(
		sourceSession,
		room,
		endedInfo.Context,
		HostAuthorityPacket::SimulationEndReason::Normal,
		InvalidPlayerId
	);

	sourceSession.GetUdpService().ClearHostAuthorityRoom(room->GetRoomId());

	return ConfigureWaitingRoomAuthority(
		sourceSession,
		room,
		false
	);
}

void HostAuthorityRoomLifecycle::SendMembershipDeparture(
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

    HostAuthorityBroadcaster::SendMembershipDeparture(
        sourceSession, room, departingPlayerId, actorEntityId, ingressOrder);
}
