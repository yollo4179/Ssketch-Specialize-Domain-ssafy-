#include "pch.h"
#include "Network/Notifications/GameLoopBroadcaster.h"
#include "Network/Packet/PacketUtils.h"
#include "Model/Room/Room.h"
#include "Session/SessionManager.h"

GameLoopPacket::S2CNightItemGrantedNotificationPacket GameLoopBroadcaster::BuildNightItemGranted(const NightItemGrant& grant)
{
    GameLoopPacket::S2CNightItemGrantedNotificationPacket packet{};
    packet.GameLoopId = grant.GameLoopId;
    packet.Round = grant.Round;
    packet.PlayerIdentifier = grant.PlayerIdentifier;
    packet.ItemDefinitionId = grant.ItemDefinitionId;
    PacketUtils::SetHeader(packet.Header, PacketIdentifier::S2CNightItemGrantedNotification, sizeof(packet));
    return packet;
}

void GameLoopBroadcaster::BroadcastNightItemGranted(SessionManager& sessions, const Room& room,
    const NightItemGrant& grant)
{
    const auto packet = BuildNightItemGranted(grant);
    LogManager::ChannelInfo("game_loop", "night_item_granted_2200",
        "room_id=" + std::to_string(room.GetRoomId()) +
        " loop=" + std::to_string(grant.GameLoopId) +
        " round=" + std::to_string(grant.Round) +
        " player_id=" + std::to_string(grant.PlayerIdentifier) +
        " item_definition_id=" + std::to_string(grant.ItemDefinitionId));
    BroadcastFixed(sessions, room, PacketIdentifier::S2CNightItemGrantedNotification, &packet, sizeof(packet));
}

GameLoopPacket::S2CGameLoopStartNotificationPacket GameLoopBroadcaster::BuildGameLoopStart(const GameLoopState& state)
{
	GameLoopPacket::S2CGameLoopStartNotificationPacket packet{};
	packet.GameLoopId = state.GameLoopId;
	packet.Revision = state.Revision;
	packet.TotalRounds = state.TotalRounds;
	packet.CurrentRound = state.CurrentRound;
	packet.Phase = state.Phase;
	packet.PhaseStartServerTimeMs = state.PhaseStartServerTimeMs;
	packet.PhaseEndServerTimeMs = state.PhaseEndServerTimeMs;
    PacketUtils::SetHeader(packet.Header, PacketIdentifier::S2CGameLoopStartNotification, sizeof(packet));
    return packet;
}

GameLoopPacket::S2CGameLoopEndNotificationPacket GameLoopBroadcaster::BuildGameLoopEnd(const GameLoopState& state, GameLoopEndReason reason)
{
	GameLoopPacket::S2CGameLoopEndNotificationPacket packet{};
	packet.GameLoopId = state.GameLoopId;
	packet.Revision = state.Revision;
	packet.Reason = reason;
	packet.CompletedRounds = state.CurrentRound;
	packet.EndServerTimeMs = state.PhaseEndServerTimeMs;
    PacketUtils::SetHeader(packet.Header, PacketIdentifier::S2CGameLoopEndNotification, sizeof(packet));
    return packet;
}

GameLoopPacket::S2CGameRoundStartNotificationPacket GameLoopBroadcaster::BuildGameRoundStart(const GameLoopState& state)
{
	GameLoopPacket::S2CGameRoundStartNotificationPacket packet{};
	packet.GameLoopId = state.GameLoopId;
	packet.Revision = state.Revision;
	packet.CurrentRound = state.CurrentRound;
	packet.TotalRounds = state.TotalRounds;
	packet.RoundStartServerTimeMs = state.PhaseStartServerTimeMs;
    PacketUtils::SetHeader(packet.Header, PacketIdentifier::S2CGameRoundStartNotification, sizeof(packet));
    return packet;
}

GameLoopPacket::S2CGameRoundEndNotificationPacket GameLoopBroadcaster::BuildGameRoundEnd(const GameLoopState& state)
{
	GameLoopPacket::S2CGameRoundEndNotificationPacket packet{};
	packet.GameLoopId = state.GameLoopId;
	packet.Revision = state.Revision;
	packet.EndedRound = state.CurrentRound;
	packet.TotalRounds = state.TotalRounds;
	packet.RoundEndServerTimeMs = state.PhaseEndServerTimeMs;
    PacketUtils::SetHeader(packet.Header, PacketIdentifier::S2CGameRoundEndNotification, sizeof(packet));
    return packet;
}

GameLoopPacket::S2CGamePhaseStartNotificationPacket GameLoopBroadcaster::BuildGamePhaseStart(const GameLoopState& state)
{
	GameLoopPacket::S2CGamePhaseStartNotificationPacket packet{};
	packet.GameLoopId = state.GameLoopId;
	packet.Revision = state.Revision;
	packet.CurrentRound = state.CurrentRound;
	packet.Phase = state.Phase;
	packet.PhaseStartServerTimeMs = state.PhaseStartServerTimeMs;
	packet.PhaseEndServerTimeMs = state.PhaseEndServerTimeMs;
    PacketUtils::SetHeader(packet.Header, PacketIdentifier::S2CGamePhaseStartNotification, sizeof(packet));
    return packet;
}

GameLoopPacket::S2CGamePhaseEndNotificationPacket GameLoopBroadcaster::BuildGamePhaseEnd(const GameLoopState& state, GameLoopPhaseEndReason reason)
{
	GameLoopPacket::S2CGamePhaseEndNotificationPacket packet{};
	packet.GameLoopId = state.GameLoopId;
	packet.Revision = state.Revision;
	packet.CurrentRound = state.CurrentRound;
	packet.Phase = state.Phase;
	packet.Reason = reason;
	packet.PhaseEndServerTimeMs = state.PhaseEndServerTimeMs;
    PacketUtils::SetHeader(packet.Header, PacketIdentifier::S2CGamePhaseEndNotification, sizeof(packet));
    return packet;
}

GameLoopPacket::S2CGamePhaseTransitionNotificationPacket GameLoopBroadcaster::BuildGamePhaseTransition(const GameLoopState& state, uint32 transitionId, GameLoopPhase nextPhase, GameLoopTransitionStep step)
{
	GameLoopPacket::S2CGamePhaseTransitionNotificationPacket packet{};
	packet.GameLoopId = state.GameLoopId;
	packet.Revision = state.Revision;
	packet.CurrentRound = state.CurrentRound;
	packet.EndingPhase = state.Phase;
	packet.NextPhase = nextPhase;
	packet.Step = step;
	packet.TransitionId = transitionId;
    PacketUtils::SetHeader(packet.Header, PacketIdentifier::S2CGamePhaseTransitionNotification, sizeof(packet));
    return packet;
}

GameLoopPacket::S2CGamePhaseTransitionReadyNotificationPacket GameLoopBroadcaster::BuildGamePhaseTransitionReady(const GameLoopState& state, uint32 transitionId, PlayerId playerId, uint8 readyCount)
{
	GameLoopPacket::S2CGamePhaseTransitionReadyNotificationPacket packet{};
	packet.GameLoopId = state.GameLoopId;
	packet.Revision = state.Revision;
	packet.TransitionId = transitionId;
	packet.PlayerIdentifier = playerId;
	packet.ReadyPlayerCount = readyCount;
    PacketUtils::SetHeader(packet.Header, PacketIdentifier::S2CGamePhaseTransitionReadyNotification, sizeof(packet));
    return packet;
}

void GameLoopBroadcaster::BroadcastFixed(
	SessionManager& sessions, const Room& room, PacketIdentifier identifier,
	const void* data, std::size_t size)
{
    std::vector<BYTE> bytes(size);
    std::memcpy(bytes.data(), data, size);
    PacketUtils::SetHeader(*reinterpret_cast<TCPPacketHeader*>(bytes.data()), identifier, size);
	for (const PlayerId playerId : room.GetPlayerIds())
	{
		const auto target = sessions.FindByPlayerId(playerId);
		if (target == nullptr || target->IsConnected() == false)
			continue;
		PacketUtils::SendBytes(*target, bytes);
	}
}

void GameLoopBroadcaster::BroadcastGameLoopStart(SessionManager& sessions, const Room& room, const GameLoopState& state)
{
    const auto packet = BuildGameLoopStart(state);
	BroadcastFixed(sessions, room, PacketIdentifier::S2CGameLoopStartNotification, &packet, sizeof(packet));
}

void GameLoopBroadcaster::BroadcastGameLoopEnd(SessionManager& sessions, const Room& room, const GameLoopState& state, GameLoopEndReason reason)
{
    const auto packet = BuildGameLoopEnd(state, reason);
	LogManager::ChannelInfo("game_loop", "loop_end_2901",
		"loop=" + std::to_string(state.GameLoopId) +
		" revision=" + std::to_string(state.Revision) +
		" round=" + std::to_string(state.CurrentRound) +
		" reason=" + std::to_string(static_cast<uint8>(reason)));
	BroadcastFixed(sessions, room, PacketIdentifier::S2CGameLoopEndNotification, &packet, sizeof(packet));
}

void GameLoopBroadcaster::BroadcastGameRoundStart(SessionManager& sessions, const Room& room, const GameLoopState& state)
{
    const auto packet = BuildGameRoundStart(state);
	BroadcastFixed(sessions, room, PacketIdentifier::S2CGameRoundStartNotification, &packet, sizeof(packet));
}

void GameLoopBroadcaster::BroadcastGameRoundEnd(SessionManager& sessions, const Room& room, const GameLoopState& state)
{
    const auto packet = BuildGameRoundEnd(state);
	BroadcastFixed(sessions, room, PacketIdentifier::S2CGameRoundEndNotification, &packet, sizeof(packet));
}

void GameLoopBroadcaster::BroadcastGamePhaseStart(SessionManager& sessions, const Room& room, const GameLoopState& state)
{
    const auto packet = BuildGamePhaseStart(state);
	LogManager::ChannelInfo("game_loop", "phase_start_2904",
		"loop=" + std::to_string(state.GameLoopId) +
		" revision=" + std::to_string(state.Revision) +
		" phase=" + std::to_string(static_cast<uint8>(state.Phase)) +
		" round=" + std::to_string(state.CurrentRound) +
		" start_ms=" + std::to_string(state.PhaseStartServerTimeMs) +
		" end_ms=" + std::to_string(state.PhaseEndServerTimeMs));
	BroadcastFixed(sessions, room, PacketIdentifier::S2CGamePhaseStartNotification, &packet, sizeof(packet));

	// 2800은 기존 클라이언트와의 호환용이다. 기존 Room::StartPhase 타이머를
	// 다시 시작하지 않고, 현재 authoritative GameLoop의 동일한 phase를 전달한다.
}

void GameLoopBroadcaster::BroadcastGamePhaseEnd(
	SessionManager& sessions,
	const Room& room,
	const GameLoopState& state,
	GameLoopPhaseEndReason reason)
{
    const auto packet = BuildGamePhaseEnd(state, reason);
	LogManager::ChannelInfo("game_loop", "phase_end_2905",
		"loop=" + std::to_string(state.GameLoopId) +
		" revision=" + std::to_string(state.Revision) +
		" phase=" + std::to_string(static_cast<uint8>(state.Phase)) +
		" round=" + std::to_string(state.CurrentRound) +
		" reason=" + std::to_string(static_cast<uint8>(reason)) +
		" end_ms=" + std::to_string(state.PhaseEndServerTimeMs));
	BroadcastFixed(sessions, room, PacketIdentifier::S2CGamePhaseEndNotification, &packet, sizeof(packet));
}

void GameLoopBroadcaster::BroadcastGamePhaseTransition(
	SessionManager& sessions,
	const Room& room,
	const GameLoopState& state,
	uint32 transitionId,
	GameLoopPhase nextPhase,
	GameLoopTransitionStep step)
{
    const auto packet = BuildGamePhaseTransition(state, transitionId, nextPhase, step);
	LogManager::ChannelInfo("game_loop", "phase_transition_2906",
		"loop=" + std::to_string(state.GameLoopId) +
		" revision=" + std::to_string(state.Revision) +
		" ending_phase=" + std::to_string(static_cast<uint8>(state.Phase)) +
		" next_phase=" + std::to_string(static_cast<uint8>(nextPhase)) +
		" transition_id=" + std::to_string(transitionId) +
		" step=" + std::to_string(static_cast<uint8>(step)));
	BroadcastFixed(sessions, room, PacketIdentifier::S2CGamePhaseTransitionNotification, &packet, sizeof(packet));
}

void GameLoopBroadcaster::BroadcastGamePhaseTransitionReady(SessionManager& sessions, const Room& room, const GameLoopState& state, uint32 transitionId, PlayerId playerId, uint8 readyCount)
{
    const auto packet = BuildGamePhaseTransitionReady(state, transitionId, playerId, readyCount);
	LogManager::ChannelInfo("game_loop", "phase_transition_ready_2908",
		"loop=" + std::to_string(state.GameLoopId) +
		" revision=" + std::to_string(state.Revision) +
		" transition_id=" + std::to_string(transitionId) +
		" player_id=" + std::to_string(playerId) +
		" ready_count=" + std::to_string(readyCount));
	BroadcastFixed(sessions, room, PacketIdentifier::S2CGamePhaseTransitionReadyNotification, &packet, sizeof(packet));
}
