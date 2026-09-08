#pragma once

#include "Types.h"

enum class PacketIdentifier : uint16
{
 
	// Decimal PacketIdentifier 대역
	// 0000~0999  : 시작 화면 / 연결 / heartbeat
	// 1000~1999  : Room / Lobby
	// 2000~2999  : Ingame
	// 7000~7999  : 공통 InGame - 상호작용·오브젝트 수명·효과·게임 생명 주기(2500번대)
	// 9000~9999  : Common / System - 권위 협상·시계·baseline·복구
	// 10000~10999: Communication - 채팅 / 음성(100번대)
	//
	// 연속 위치·속도는 3000번대만 사용합니다. 7000번대 위치 이벤트는
	// spawn/teleport/attach 같은 저빈도 구조 변경이며 snapshot과 중복 전파하지 않습니다.

	/*---------------------------------------------------
					0000-0999: 시작화면/연결
	----------------------------------------------------*/

	C2SConnectRequest =					900,			// C2S
	S2CConnectResponse=					901,			// S2C
	S2CHeartbeatRequest=				902,			// S2C
	C2SHeartbeatResponse=				903,			// C2S
	

	/*---------------------------------------------------
					1000-1999: Room/Lobby
	----------------------------------------------------*/

	C2SRoomCreateRequest =				1000,			// C2S
	S2CRoomCreateResponse =				1001,			// S2C
	C2SRoomListRequest =				1002,           // C2S
	S2CRoomListResponse =				1003,           // S2C
	C2SRoomJoinRequest =				1004,           // C2S
	S2CRoomJoinResponse =				1005,           // S2C
	S2CRoomJoinNotification =			1006,			// Broad
	C2SRoomLeaveRequest =				1007,           // C2S
	S2CRoomLeaveNotification =			1008,			// Broad
	S2CRoomDeletedNotification =		1009,			// Broad
	C2SGameReadyRequest =				1010,           // C2S
	S2CGameReadyResponse =				1011,           // S2C
	S2CGameReadyNotification =			1012,			// Broad
	C2SPlayerKickRequest =				1013,           // C2S
	S2CPlayerKickResponse =				1014,			// S2C
	S2CPlayerKickNotification =			1015,			// Broad
	C2SGameStartRequest =				1016,           // C2S
	S2CGameStartResponse =				1017,			// S2C
	S2CGameStartNotification =			1018,			// Broad
	C2SPlayerSkinChangeRequest =		1019,			// C2S
	S2CRoomLeaveResponse =				1020,			// S2C
	S2CHostChangedNotification =		1021,			// Broad
	S2CPlayerSkinChangeResponse =		1022,			// S2C
	S2CPlayerSkinChangeNotification =	1023,			// Broad

	/*---------------------------------------------------
					2000-2999: InGame
	----------------------------------------------------*/

	// 2000-2099: Player Movement
	
	// 2100-2199: Day	 phase(Drawing)
	C2SDrawStrokeChunkRequest=			2100,			//C2S
	S2CDrawStrokeChunkNotification=		2101,			//Broad

	// 2200-2299: Night  Phase
	
	// 2300-2399: Dawn	 Phase(evaluation)
	
	// 2400-2499: Object
	
	// 2500-2999: common 

	/*---------------------------------------------------
					3000-3999: 인게임
	----------------------------------------------------*/
	CreateGameSessionRequest =			3001,
	CreateGameSessionResponse =			3002,
	// 3005~3099: 플레이어 이동/상태 확장용 예약 영역

	// Host-authority movement (UDP, 항상 8B header).
	// 3101 C2S: 각 참가자가 좌표 대신 입력 history를 서버에 제출합니다.
	PlayerInputBatchRequest =			3101,
	// 3102 S2C(host only): 서버가 actor를 세션 값으로 확정한 입력입니다.
	PlayerInputBatchNotification =		3102,
	// 3103 C2S(host only): Unity 권위 호스트가 물리 처리 후 만든 확정 상태입니다.
	HostWorldSnapshotRequest =			3103,
	// 3104 S2C(room): 서버가 출처/epoch를 검증한 3103을 방 전체에 배포합니다.
	WorldSnapshotNotification =			3104,


	// Common InGame authority (TCP). 연속 위치/속도는 위 3100번대 UDP만 사용합니다.
	CharacterInteractionRequest =		7000,
	CharacterInteractionResponse =		7001,
	CharacterInteractionNotification =	7002,
	HostObjectSpawnRequest =			7020,
	ObjectSpawnNotification =			7021,
	HostObjectDespawnRequest =			7022,
	ObjectDespawnNotification =			7023,
	HostStateEffectApplyRequest =		7040,
	StateEffectAppliedNotification =	7041,
	HostStateEffectRemoveRequest =		7042,
	StateEffectRemovedNotification =	7043,
	HostGameLifecycleRequest =			7060,
	GameLifecycleNotification =			7061,
	GameLifecycleReadyRequest =			7062,
	GameLifecycleReadyNotification =	7063,

	// Host-authority capability/control plane (Common / System).
	ProtocolCapabilityRequest =			9101,
	ProtocolCapabilityResponse =		9102,
	AuthorityContextNotification =		9103,
	SimulationReadyRequest =			9104,
	SimulationStartedNotification =		9105,
	SimulationEndedNotification =		9106,
	MembershipChangeNotification =		9107,
	HostClockProbeRequest =				9111,
	HostClockProbeNotification =		9112,
	HostClockReplyRequest =				9113,
	HostClockProbeResponse =			9114,

	
	C2SChatRequest =					10000,                       // C2S_CHAT_REQ
	S2CChatNotification =				10001,                  // S2C_CHAT_NTF
	C2SVoiceTokenRequest =				10002,
	S2CVoiceTokenResponse =				10003,
	S2CVoiceIdentityNotification =		10004,
	C2SVoiceMemberListRequest =			10005,
	S2CVoiceMemberListResponse =		10006,

};
