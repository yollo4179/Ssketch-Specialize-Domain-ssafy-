#pragma once

#include "Types.h"

enum class PacketIdentifier : uint16
{
 
	// Decimal PacketIdentifier 대역
	// PacketIdentifier는 1000 단위 대분류와 100 단위 소분류로 관리합니다.
	// 0000~0999   : Communication / Connection
	// 1000~1999   : Room / Lobby
	// 2000~2999   : InGame
	
	/*---------------------------------------------------
					0000~0999: Communication / Connection
	----------------------------------------------------*/

	// 0800~0899: 채팅 / 음성
	C2SChatRequest =						800,			// C2S
	S2CChatNotification =					801,			// S2C Broad
	C2SVoiceTokenRequest =					802,			// C2S
	S2CVoiceTokenResponse =					803,			// S2C
	S2CVoiceIdentityNotification =			804,			// S2C
	C2SVoiceMemberListRequest =				805,			// C2S
	S2CVoiceMemberListResponse =			806,			// S2C

	// 0900~0999: 연결 / Heartbeat
	C2SConnectRequest =						900,			// C2S
	S2CConnectResponse =					901,			// S2C
	S2CHeartbeatRequest =					902,			// S2C
	C2SHeartbeatResponse =					903,			// C2S
	

	/*---------------------------------------------------
					1000~1999: Room / Lobby
	----------------------------------------------------*/

	// 1000~1099: 방 생성 / 조회 / 참가 / 준비 / 시작
	C2SRoomCreateRequest =					1000,			// C2S
	S2CRoomCreateResponse =					1001,			// S2C
	C2SRoomListRequest =					1002,           // C2S
	S2CRoomListResponse =					1003,           // S2C
	C2SRoomJoinRequest =					1004,           // C2S
	S2CRoomJoinResponse =					1005,           // S2C
	S2CRoomJoinNotification =				1006,			// S2C Broad
	C2SRoomLeaveRequest =					1007,           // C2S
	S2CRoomLeaveNotification =				1008,			// S2C Broad
	S2CRoomDeletedNotification =			1009,			// S2C Broad
	C2SGameReadyRequest =					1010,           // C2S
	S2CGameReadyResponse =					1011,           // S2C
	S2CGameReadyNotification =				1012,			// S2C Broad
	C2SPlayerKickRequest =					1013,           // C2S
	S2CPlayerKickResponse =					1014,			// S2C
	S2CPlayerKickNotification =				1015,			// S2C Broad
	C2SGameStartRequest =					1016,           // C2S
	S2CGameStartResponse =					1017,			// S2C
	S2CGameStartNotification =				1018,			// S2C Broad
	C2SPlayerSkinChangeRequest =			1019,			// C2S
	S2CRoomLeaveResponse =					1020,			// S2C
	S2CHostChangedNotification =			1021,			// S2C Broad
	S2CPlayerSkinChangeResponse =			1022,			// S2C
	S2CPlayerSkinChangeNotification =		1023,			// S2C Broad
	C2SRoomFindByCodeRequest =				1024,           // C2S
	S2CRoomFindByCodeResponse =				1025,           // S2C

	/*---------------------------------------------------
					2000~2999: InGame
	----------------------------------------------------*/

	// 2000-2099: Player Movement
	C2SPlayerInputBatchRequest =			2000,			// C2S UDP
	S2CPlayerInputBatchNotification =		2001,			// S2H UDP (Host only)
	C2SHostWorldSnapshotRequest =			2002,			// H2S UDP (Host only)
	S2CWorldSnapshotNotification =			2003,			// S2C UDP Broad
	
	// 2100-2199: Day  phase(Drawing)
	C2SDrawStrokeChunkRequest=				2100,			//C2S
	S2CDrawStrokeChunkNotification=			2101,			//Broad
	C2SDrawClearRequest=					2102,			//C2S
	S2CDrawClearNotification=				2103,			//Broad
	C2SDrawUndoRequest=						2104,			//C2S
	S2CDrawUndoNotification=				2105,			//Broad
	
	// 2200-2299: Night Phase
	S2CNightItemGrantedNotification = 2200, // S2C TCP Broad, one grant per player
	

	// 2300-2399: Dawn Phase(evaluation)
	C2SEvaluationSubmitRequest=				2300,			//C2S
	S2CEvaluationResultNotification=		2301,			//Broad

	S2CMatchRankingNotification = 2302,
	C2SDeathmatchResultRequest = 2303, // Current host only

	// 2304/2305 는 아직 팀 계약이 아닙니다 - AI 판정을 호스트에서 한 번만 내고
	// 방에 뿌리기 위한 로컬 실험입니다. 설계는 커밋되지 않는 클라이언트 쪽 문서
	// Client/Docs/Project/Dev/AiVerdictLocal/PACKET_DESIGN.md 에 있습니다.
	// PACKET_SPEC.md 확정은 역할 A 합의 후입니다.
	C2SHostAiVerdictRequest =				2304,			// C2S (Host only)
	S2CAiVerdictNotification =				2305,			// Broad

	// 2400~2499: Object
	C2SHostObjectSpawnRequest =				2400,			// H2S (Host only)
	S2CObjectSpawnNotification =			2401,			// S2C Broad
	C2SHostObjectDespawnRequest =			2402,			// H2S (Host only)
	S2CObjectDespawnNotification =			2403,			// S2C Broad
	C2SObjectInteractionRequest =			2404,			// C2S
	S2CHostObjectInteractionNotification =	2405,			// S2C (Host only)
	C2SHostObjectInteractionResultRequest =	2406,			// C2S (Host only)
	S2CObjectInteractionResponse =			2407,			// S2C (requester only)
	C2SHostObjectStateCommitRequest =		2408,			// C2S (Host only)
	S2CObjectStateCommitNotification =		2409,			// S2C Broad / owner-filtered records

	C2SArtworkHouseEntryRequest = 2414, // Current host's house trigger decision
	S2CArtworkOwnershipNotification = 2415,

	// 2500~2599: Host
	C2SProtocolCapabilityRequest =			2500,			// C2S
	S2CProtocolCapabilityResponse =			2501,			// S2C
	S2CAuthorityContextNotification =		2502,			// S2C
	C2SSimulationReadyRequest =				2503,			// C2S
	S2CMembershipChangeNotification =		2504,			// S2 (Host only)
	C2SHostClockProbeRequest =				2505,			// C2S UDP
	S2CHostClockProbeNotification =			2506,			// S2C UDP (Host only)
	C2SHostClockReplyRequest =				2507,			// C2S UDP (Host only)
	S2CHostClockProbeResponse =				2508,			// S2C UDP
	S2CHostMigrationSeedNotification =		2509,			// S2C TCP (selected Host only)
	C2SHostMigrationReadyRequest =			2510,			// C2S TCP (selected Host only)
	// 2600~2699: Simulation lifecycle
	S2CSimulationStartedNotification =		2600,			// S2C Broad
	S2CSimulationEndedNotification =		2601,			// S2C Broad
	
	// 2700~2799: Common
	C2SCharacterInteractionRequest =		2700,			// C2S
	S2CCharacterInteractionResponse =		2701,			// S2C
	S2CCharacterInteractionNotification =	2702,			// S2C Broad

	C2SHostStateEffectApplyRequest =		2703,			// C2S (Host only)
	S2CStateEffectAppliedNotification =		2704,			// S2C Broad
	C2SHostStateEffectRemoveRequest =		2705,			// C2S (Host only)
	S2CStateEffectRemovedNotification =		2706,			// S2C Broad
	C2HAttackResultRequest =				2707,			// C2H (현재 Host만 송신)
	S2CAttackResultNotification =			2708,			// S2C Broad / audience-filtered
	C2HWorldTransactionRequest =			2709,			// C2H (Host only)
	H2CWorldTransactionNotification =		2710,			// H2C Broad

	//2900~2999: Server Authoritative GameLoop
	S2CGameLoopStartNotification =			2900,			// S2C Broad
	S2CGameLoopEndNotification =			2901,			// S2C Broad
	S2CGameRoundStartNotification =			2902,			// S2C Broad
	S2CGameRoundEndNotification =			2903,			// S2C Broad
	S2CGamePhaseStartNotification =			2904,			// S2C Broad
	S2CGamePhaseEndNotification =			2905,			// S2C Broad
	S2CGamePhaseTransitionNotification =	2906,			// S2C Broad
	C2SGamePhaseTransitionReadyRequest =	2907,			// C2S
	S2CGamePhaseTransitionReadyNotification = 2908,		// S2C Broad

};
