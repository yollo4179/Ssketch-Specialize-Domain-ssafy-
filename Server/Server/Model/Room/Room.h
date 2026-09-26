#pragma once

#include "pch.h"

#include "Model/Movement/CharacterState.h"
#include "Model/Room/Types/ChatTypes.h"
#include "Model/Room/Types/Host/HostAuthorityInputTypes.h"
#include "Model/Room/Types/RoomTypes.h"

#include "Model/Draw/DrawingState.h"

#include "Model/Room/Services/HostAuthorityRoomService.h"
#include "Model/Room/Services/GameLoop/GameLoopService.h"
#include "Model/Room/Services/Evaluation/EvaluationService.h"

#include "Model/Draw/DrawingBoard.h"

#include "Threading/JobQueue/JobQueue.h"

#include <atomic>
#include <deque>
#include <span>
#include <unordered_set>
#include <memory>
#include <chrono>

class Scheduler;

class Room final :public std::enable_shared_from_this<Room>
{
	
	/*---------- 생성 및 유효성 검증 ----------*/
public:

	using JoinResult = ::JoinRoomResult;

	using LeaveResult = ::LeaveRoomResult;
	
	using SettingResult = ::SettingRoomResult;

	static constexpr uint32 MaxRoomTitleLength = 20;
	static constexpr uint32 MaxPasswordLength = 20;
	static constexpr size_t MaxChatLogEntries = 100;

	static SettingRoomResult ValidateRoomTitle(const std::wstring& roomTitle);
	static SettingRoomResult ValidatePassword(const std::wstring& password);

	static std::shared_ptr<Room> CreateRoom(
		RoomId roomId,
		uint32 roomCode,
		const std::wstring& roomTitle,
		uint32 maxPlayerCount,
		uint8 totalRounds,
		bool isPrivate,
		const std::wstring& password,
		PlayerId hostPlayerId,
		Scheduler& scheduler
	);

	~Room();
/*------------------------------------
				Room
-------------------------------------*/
public:
	RoomId GetRoomId() const;

	// 방을 만들 때 RoomManager 가 발급한 6자리 코드입니다. 생성 후 바뀌지 않습니다.
	uint32 GetRoomCode() const;
	std::wstring GetRoomTitle() const;
	uint32 GetMaxPlayerCount() const;
	uint32 GetPlayerCount() const;
	RoomState GetState() const;
	uint8 GetTotalRounds() const;
	PlayerId GetHostPlayerId() const;
	std::vector<PlayerId> GetPlayerIds() const;
	std::vector<RoomChatLog> GetChatLogs() const;


	/*---------- 엔티티 및 상태 조회 ----------*/
public:

	// EntityId는 Room 범위에서만 유효하며 UDP snapshot의 조회 키로 사용합니다.
	EntityId GetEntityId(PlayerId playerId) const;
	PlayerId GetPlayerId(EntityId entityId) const;
	std::vector<CharacterState> GetCharacterStates() const;


public:
	bool IsPrivate() const;
	// 방을 만들 때 "인공지능 평가자"를 켰는지입니다(1000 roomOptions bit0). 끈 방은 2304 를 거부합니다.
	bool IsAiEvaluatorEnabled() const;
	void SetAiEvaluatorEnabled(bool enabled);
	bool IsEmpty() const;
	bool Contains(PlayerId playerId) const;
	bool IsReady(PlayerId playerId) const;
	bool SetReady(PlayerId playerId, bool isReady);
	bool AreAllGuestsReady() const;
	bool AppendChatLog(PlayerId senderPlayerId, const std::wstring& content);
	bool UpdateCharacterState(
		PlayerId playerId,
		EntityId entityId,
		const CharacterState& state);
	void SetState(RoomState state);

public:
	// Host-authority match state. Room 입장/퇴장과 동일한 lock 경계에서 권한과 epoch를
	// 확인하며, Unity 호스트가 확정한 결과의 최소 mirror만 보관합니다.
	bool StartHostAuthority(const HostAuthorityStartRequest& request);
	/*------------------------------
			Game Loop
	-----------------------------*/
	void StartGameLoop(uint32 startServerTick);
    void StartGameLoop(std::shared_ptr<IGameLoopEventSink> events = {});
	void StopGameLoop();

	void ResetMatchState();
	bool CompleteMatch(HostAuthorityEndedInfo& endedInfo);

	bool SetGameLoopTotalRound(uint32 totalRound);
	bool IsGameLoopRunning() const;
	GameLoopState GetGameLoopState() const;
	std::vector<NightItemGrant> GetNightItemGrants() const;
	bool AcceptGameLoopTransitionReady(
		PlayerId playerId,
		uint32 gameLoopId,
		uint32 transitionId,
		uint32 revision,
		bool isReady);
	/*------------------------------
			Game Loop
	-----------------------------*/


	// WaitingRoom도 2000~2003 입력/호스트 snapshot 경로를 사용합니다. 일반 게스트의
	// 입장·퇴장은 기존 actor와 위치를 보존한 채 같은 context에서 반영하고, 호스트
	// 교체처럼 권위 주체가 바뀌는 경우에만 새 world/authority epoch를 발급합니다.
	bool ConfigureWaitingRoomAuthority(
		const HostAuthorityWaitingRoomConfigurationRequest& request);

	bool StartLegacyGame(std::span<const PlayerId> expectedPlayerIds);

	bool EndHostAuthority(
		PlayerId expectedHostPlayerId,
		HostAuthorityEndedInfo& endedInfo,
		GameLoopEndReason reason = GameLoopEndReason::Aborted);

	bool EndHostAuthorityIfStalled(
		const HostAuthorityStallCheckRequest& request);
	bool EndHostAuthorityMigrationIfTimedOut(
		const HostAuthorityStallCheckRequest& request);

	bool IsHostAuthorityActive() const;

	bool IsWaitingRoomAuthorityActive() const;

	HostAuthorityWorldContext GetHostAuthorityContext() const;
	uint32 GetHostAuthorityLatestHostTick() const;
	bool TryGetHostAuthorityMigrationInfo(HostAuthorityMigrationInfo& info) const;

	bool ValidateHostAuthorityInput(
		const HostAuthorityInputValidationRequest& request) const;

	bool ValidateHostAuthoritySource(
		const HostAuthoritySourceValidationRequest& request) const;

	HostAuthorityMutationResult AcceptHostSnapshot(const HostAuthoritySnapshotRequest& request);
	bool AcceptHostMigrationReady(const HostAuthorityMigrationReadyRequest& request);
	HostAuthorityMutationResult AcceptHostObjectSpawn(const HostAuthorityObjectSpawnRequest& request);
	HostAuthorityMutationResult AcceptHostObjectDespawn(const HostAuthorityObjectDespawnRequest& request);
	HostAuthorityMutationResult AcceptHostStateEffect(const HostAuthorityStateEffectRequest& request);
	HostAuthorityMutationResult AcceptHostStateEffectRemoval(const HostAuthorityStateEffectRemovalRequest& request);

	bool AcceptHostSimulationReady(const HostAuthoritySimulationReadyRequest& request);
	uint64 NextHostAuthorityIngressOrder(const HostAuthorityIngressOrderRequest& request);
	HostAuthorityMutationResult AcceptObjectInteractionRequest(const HostAuthorityObjectInteractionRequest& request);
	bool ValidateHostObjectInteractionResult(const HostAuthorityObjectInteractionResultValidationRequest& request);
	HostAuthorityMutationResult AcceptHostObjectStateCommit(const HostAuthorityObjectStateCommitRequest& request);
	HostAuthorityMutationResult AcceptHostAttackCommit(const HostAuthorityAttackCommitRequest& request);
	HostAuthorityMutationResult AcceptHostWorldTransaction(const HostAuthorityWorldTransactionRequest& request);
public:
	/*---------- 룸 입장 및 설정 ----------*/

	JoinRoomResult CanEnter(PlayerId playerId, const std::wstring& password) const;
	JoinRoomResult Enter(PlayerId playerId, const std::wstring& password);
	LeaveRoomResult Leave(PlayerId playerId);
	SettingRoomResult ChangeRoomTitle(const std::wstring& roomTitle);
	SettingRoomResult ChangePassword(const std::wstring& password);



	/*---------------------------
				Draw
	-----------------------------*/
public:

	bool AppendDrawChunk(
		PlayerId drawerPlayerId,
		PlayerId targetPlayerId,
		uint64 strokeIdentifier,
		uint32 chunkSequence,
		bool isBegin,
		bool isEnd,
		uint32 color,
		uint16 brushSize,
		const std::vector<DrawingPoint>& points
	);

	bool UndoLastDrawStroke(
		PlayerId drawerPlayerId,
		PlayerId targetPlayerId,
		uint64& removedStrokeIdentifier
	);
	bool CanDraw(
		PlayerId drawerPlayerId,
		PlayerId targetPlayerId
	)	const;

	bool CanUndo(
		PlayerId undoPlayerId,
		PlayerId targetPlayerId
	)	const;

	bool CanClear(
		PlayerId clearPlayerId,
		PlayerId targetPlayerId
	)	const;


	bool ClearDrawingBoard(PlayerId targetPlayerId);

	bool ChangeArtworkOwner(
		ArtworkId artworkId,
		PlayerId newOwnerPlayerId
	);

	void ClearAllDrawingBoards();
	void BeginPaintingNight();
	void EndPaintingNight();
	std::vector<ArtworkOwnershipState> GetArtworkOwnershipStates() const;
	void PublishArtworkOwnership();
	bool AcceptArtworkHouseEntry(PlayerId host, const HostAuthorityWorldContext& context,
		uint32 gameLoopId, uint8 round, EntityId objectId, PlayerId houseOwner, uint32 sequence);
	
/*------------------------------
		Evaluation	
-----------------------------*/
public:

	void StartEvaluationRound(
		uint32 gameLoopId,
		uint8 round
	);

	bool SubmitEvaluation(
		PlayerId evaluatorPlayerId,
		uint32 gameLoopId,
		uint8 round,
		const std::vector<EvaluationEntry>& evaluations
	);

	// 인공지능 평가자를 켠 방에서, 호스트만, 아침(Dawn) 동안에만 받습니다. 결과 페이즈에
	// 들어서 평균이 확정된 뒤 도착한 판정은 거부됩니다 - 그 그림은 사람 평균만 씁니다.
	bool SubmitAiEvaluation(
		PlayerId hostPlayerId,
		uint32 gameLoopId,
		uint8 round,
		const std::vector<AiEvaluationEntry>& entries
	);

	RoundEvaluationResult FinalizeEvaluationRound();

	std::vector<PlayerEvaluationScore> GetPlayerEvaluationScores() const;
	MatchRankingResult SealMatchRanking();
	MatchRankingResult GetMatchRanking() const;
	bool BeginDeathmatch(uint32 gameLoopId);
	bool SubmitDeathmatchResult(PlayerId hostPlayerId, uint32 gameLoopId,
		const std::vector<PlayerId>& orderedPlayers);

	std::optional<BestArtworkRecord> GetBestArtwork() const;

/*------------------------------
			Phase	
-----------------------------*/
public:
	GamePhase GetGamePhase() const;

private:
	friend class RoomManager;
	friend class GameLoopService;
	Room(
		RoomId roomId,
		uint32 roomCode,
		const std::wstring& roomTitle,
		uint32 maxPlayerCount,
		uint8 totalRounds,
		bool isPrivate,
		const std::wstring& password,
		PlayerId hostPlayerId,
		Scheduler& scheduler
	);

	Room(const Room&) = delete;
	Room& operator=(const Room&) = delete;

public:
    // State mutations must execute in this room's queue.
    [[nodiscard]] bool PushJob(JobQueue::Job job);
    // Reserved for server-generated timers and disconnect cleanup, never client input.
    [[nodiscard]] bool PushControlJob(JobQueue::Job job);


private:

	JoinRoomResult CanEnterLocked(PlayerId playerId, const std::wstring& password) const;
	HostAuthorityRoomAccess GetHostAuthorityRoomAccessLocked() const;
	EntityId AllocateEntityIdLocked();
	bool TryCloseIfEmpty();
	void FinalizeMatchState(GameLoopEndReason reason);

private:
	RoomId m_roomId = InvalidRoomId;
	uint32 m_roomCode = InvalidRoomCode;
	std::wstring m_roomTitle;
	uint32 m_maxPlayerCount = 0;
	RoomState m_state = RoomState::Waiting;
	uint8 m_totalRounds = 3;
	bool m_isPrivate = false;
	// 방 생성 처리와 방 작업 큐(2304) 양쪽에서 읽으므로 atomic 입니다.
	std::atomic<bool> m_aiEvaluatorEnabled{ false };
	std::wstring m_password;

private:
	PlayerId m_hostPlayerId = InvalidPlayerId;
	std::vector<PlayerId> m_playerIds;
	std::unordered_map<PlayerId, bool> m_readyStates;
	std::unordered_map<PlayerId, EntityId> m_entityIdsByPlayer;
	std::unordered_map<EntityId, PlayerId> m_playerIdsByEntity;
	std::unordered_map<EntityId, CharacterState> m_characterStates;

private:
	/*---------- 채팅 및 종료 상태 ----------*/
	std::deque<RoomChatLog> m_chatLogs;
	EntityId m_nextEntityId = EntityId::TestCahracter;
	bool m_isClosing = false;


private:
	HostAuthorityRoomService m_hostAuthorityService;
	GameLoopService m_gameLoopService;
	mutable Mutex m_lock;


private:
	DrawingState m_drawingState;
	struct PaintingObjectBinding
	{
		ArtworkId Artwork;
		uint32 GameLoopId;
		uint8 Round;
		uint32 HouseSequence = 0;
	};
	std::unordered_map<EntityId, PaintingObjectBinding> m_paintingObjects;

	EvaluationService m_evaluationService;
private:

	JobQueue _jobQueue;

private:
	Scheduler& m_scheduler;

};
