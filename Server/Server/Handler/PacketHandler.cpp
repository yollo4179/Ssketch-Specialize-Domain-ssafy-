#include "pch.h"

#include "Handler/PacketHandler.h"

#include "Handler/Chat/ChatHandler.h"
#include "Handler/Connect/ConnectHandler.h"
#include "Handler/Room/RoomHandler.h"
#include "Handler/Voice/VoiceHandler.h"
#include "Handler/Heartbeat/HeartbeatHandler.h"
#include "Handler/HostAuthority/HostAuthorityHandler.h"
#include "Handler/Draw/DrawHandler.h"
#include "Handler/GameLoop/GameLoopHandler.h"
#include "Handler/Evaluation/EvaluationHandler.h"
#include "Handler/Evaluation/AiVerdictHandler.h"

#include "Network/Packet/TCPPacketHeader.h"

#include "Packets/Connect/ConnectPacket.h"
#include "Packets/Chat/ChatPacket.h"
#include "Packets/Room/RoomPacket.h"
#include "Packets/Voice/VoicePacket.h"
#include "Packets/Heartbeat/HeartbeatPacket.h"
#include "Packets/HostAuthority/HostAuthorityPacket.h"
#include "Packets/Draw/DrawPacket.h"
#include "Packets/InGame/GameLoop/GameLoopPacket.h"
#include "Packets/Evaluation/EvaluationPacket.h"
#include "Packets/AiVerdict/AiVerdictPacket.h"

PacketHandler::PacketHandler()
{
	Register();
}

bool PacketHandler::Dispatch(
	ClientSession& session,
	const char* buffer,
	uint32 size) const
{
	if (buffer == nullptr || size < sizeof(TCPPacketHeader))
		return false;

	TCPPacketHeader header{};
	std::memcpy(&header, buffer, sizeof(header));
	if (header.size != size)
		return false;

	const PacketIdentifier identifier =
		static_cast<PacketIdentifier>(header.packetId);
	const auto handler = _handlers.find(identifier);
	if (handler == _handlers.end())
		return false;

	const auto* bytes = reinterpret_cast<const BYTE*>(buffer);
	return handler->second(session, PacketBytes{ bytes, size });
}

void PacketHandler::Register()
{
	RegisterConnect();
	RegisterChat();
	RegisterRoom();
	RegisterVoice();
	RegisterHeartbeat();
	RegisterHostAuthority();
	RegisterDraw();
	RegisterGameLoop();
	RegisterEvaluation();
}

void PacketHandler::RegisterConnect()
{
	RegisterVariable<ConnectPacket::C2SConnectRequestPrefix>(
		PacketIdentifier::C2SConnectRequest,
		ConnectHandler::HandleConnect);
}
void PacketHandler::RegisterChat()
{
	RegisterVariable<ChatPacket::C2SChatReqPrefix>(
		PacketIdentifier::C2SChatRequest,
		ChatHandler::HandleChatRequest);
}
void PacketHandler::RegisterRoom()
{
	RegisterVariable<RoomPacket::C2SRoomCreateRequestPrefix>(
		PacketIdentifier::C2SRoomCreateRequest,
		RoomHandler::HandleRoomCreateRequest);

	RegisterFixed<RoomPacket::C2SRoomListRequestPacket>(
		PacketIdentifier::C2SRoomListRequest,
		RoomHandler::HandleRoomListRequest);

	RegisterVariable<RoomPacket::C2SRoomJoinRequestPrefix>(
		PacketIdentifier::C2SRoomJoinRequest,
		RoomHandler::HandleRoomJoinRequest);

	RegisterFixed<RoomPacket::C2SRoomLeaveRequestPacket>(
		PacketIdentifier::C2SRoomLeaveRequest,
		RoomHandler::HandleRoomLeaveRequest);

	RegisterFixed<RoomPacket::C2SGameReadyRequestPacket>(
		PacketIdentifier::C2SGameReadyRequest,
		RoomHandler::HandleGameReadyRequest);

	RegisterFixed<RoomPacket::C2SPlayerKickRequestPacket>(
		PacketIdentifier::C2SPlayerKickRequest,
		RoomHandler::HandlePlayerKickRequest);

	RegisterFixed<RoomPacket::C2SGameStartRequestPacket>(
		PacketIdentifier::C2SGameStartRequest,
		RoomHandler::HandleGameStartRequest);

	RegisterFixed<RoomPacket::C2SPlayerSkinChangeRequestPacket>(
		PacketIdentifier::C2SPlayerSkinChangeRequest,
		RoomHandler::HandlePlayerSkinChangeRequest);

	RegisterFixed<RoomPacket::C2SRoomFindByCodeRequestPacket>(
		PacketIdentifier::C2SRoomFindByCodeRequest,
		RoomHandler::HandleRoomFindByCodeRequest
	);
}
void PacketHandler::RegisterVoice()
{
	RegisterVariable<VoicePacket::C2SVoiceTokenReqPrefix>(
		PacketIdentifier::C2SVoiceTokenRequest,
		VoiceHandler::HandleTokenRequest);

	RegisterFixed<VoicePacket::C2SVoiceMemberListReqPacket>(
		PacketIdentifier::C2SVoiceMemberListRequest,
		VoiceHandler::HandleMemberListRequest);
}
void PacketHandler::RegisterHeartbeat()
{
	RegisterFixed<HeartbeatPacket::C2SHeartbeatResponsePacket>(
		PacketIdentifier::C2SHeartbeatResponse,
		HeartbeatHandler::HandleHeartbeatResponse
	);
}
void PacketHandler::RegisterHostAuthority()
{
	RegisterFixed<HostAuthorityPacket::C2SArtworkHouseEntryPacket>(
		PacketIdentifier::C2SArtworkHouseEntryRequest, HostAuthorityHandler::HandleArtworkHouseEntry);
	// TCP control plane과 유실되면 안 되는 확정 이벤트만 여기 등록합니다.
	// 고빈도 2000/2002은 TCP handler가 아니라 UdpService가 검증·중계합니다.
	RegisterFixed<HostAuthorityPacket::C2SProtocolCapabilityRequestPacket>(
		PacketIdentifier::C2SProtocolCapabilityRequest,
		HostAuthorityHandler::HandleProtocolCapability);

	RegisterFixed<HostAuthorityPacket::C2SSimulationReadyRequestPacket>(
		PacketIdentifier::C2SSimulationReadyRequest,
		HostAuthorityHandler::HandleSimulationReady);

	RegisterFixed<HostAuthorityPacket::C2SHostMigrationReadyRequestPacket>(
		PacketIdentifier::C2SHostMigrationReadyRequest,
		HostAuthorityHandler::HandleMigrationReady);

	RegisterFixed<HostAuthorityPacket::C2SCharacterInteractionRequestPacket>(
		PacketIdentifier::C2SCharacterInteractionRequest,
		HostAuthorityHandler::HandleCharacterInteraction);

	RegisterFixed<HostAuthorityPacket::C2SObjectInteractionRequestPacket>(
		PacketIdentifier::C2SObjectInteractionRequest,
		HostAuthorityHandler::HandleObjectInteraction);

	RegisterFixed<HostAuthorityPacket::C2SHostObjectInteractionResultRequestPacket>(
		PacketIdentifier::C2SHostObjectInteractionResultRequest,
		HostAuthorityHandler::HandleObjectInteractionResult);

	RegisterVariable<HostAuthorityPacket::C2SHostObjectStateCommitRequestPrefix>(
		PacketIdentifier::C2SHostObjectStateCommitRequest,
		HostAuthorityHandler::HandleObjectStateCommit);

	RegisterVariable<HostAuthorityPacket::C2HAttackResultRequestPrefix>(
		PacketIdentifier::C2HAttackResultRequest,
		HostAuthorityHandler::HandleAttackResult);

	RegisterVariable<HostAuthorityPacket::C2HWorldTransactionRequestPrefix>(
		PacketIdentifier::C2HWorldTransactionRequest,
		HostAuthorityHandler::HandleWorldTransaction);

	RegisterFixed<HostAuthorityPacket::HostObjectSpawnPacket>(
		PacketIdentifier::C2SHostObjectSpawnRequest,
		HostAuthorityHandler::HandleObjectSpawn);

	RegisterFixed<HostAuthorityPacket::HostObjectDespawnPacket>(
		PacketIdentifier::C2SHostObjectDespawnRequest,
		HostAuthorityHandler::HandleObjectDespawn);

	RegisterFixed<HostAuthorityPacket::HostStateEffectApplyPacket>(
		PacketIdentifier::C2SHostStateEffectApplyRequest,
		HostAuthorityHandler::HandleStateEffectApply);

	RegisterFixed<HostAuthorityPacket::HostStateEffectRemovePacket>(
		PacketIdentifier::C2SHostStateEffectRemoveRequest,
		HostAuthorityHandler::HandleStateEffectRemove);

}
void PacketHandler::RegisterDraw()
{
	RegisterVariable<DrawPacket::C2SDrawStrokeChunkRequestPrefix>(
		PacketIdentifier::C2SDrawStrokeChunkRequest,
		DrawHandler::HandleDrawStrokeChunk
	);

	RegisterFixed<DrawPacket::C2SDrawClearRequestPacket>(
		PacketIdentifier::C2SDrawClearRequest,
		DrawHandler::HandleDrawClear
	);

	RegisterFixed<DrawPacket::C2SDrawUndoRequestPacket>(
		PacketIdentifier::C2SDrawUndoRequest,
		DrawHandler::HandleDrawUndo
	);
}

void PacketHandler::RegisterGameLoop()
{
	RegisterFixed<GameLoopPacket::C2SGamePhaseTransitionReadyRequestPacket>(
		PacketIdentifier::C2SGamePhaseTransitionReadyRequest,
		GameLoopHandler::HandleTransitionReady);
}

void PacketHandler::RegisterEvaluation()
{
	RegisterVariable<EvaluationPacket::C2SDeathmatchResultRequestPrefix>(
		PacketIdentifier::C2SDeathmatchResultRequest, EvaluationHandler::HandleDeathmatchResult);
	RegisterVariable<AiVerdictPacket::C2SHostAiVerdictRequestPrefix>(
		PacketIdentifier::C2SHostAiVerdictRequest,
		AiVerdictHandler::HandleHostAiVerdictRequest
	);
	RegisterVariable<EvaluationPacket::C2SEvaluationSubmitRequestPrefix>(
		PacketIdentifier::C2SEvaluationSubmitRequest,
		EvaluationHandler::HandleEvaluationSubmitRequest
	);
}
