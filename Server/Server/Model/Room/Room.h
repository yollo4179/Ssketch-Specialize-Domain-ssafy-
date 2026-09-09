#pragma once

#include "pch.h"
#include "Model/Movement/CharacterState.h"
#include "Model/Room/Types/ChatTypes.h"
#include "Model/Room/Services/HostAuthorityRoomService.h"
#include "Model/Room/Types/Host/HostAuthorityInputTypes.h"
#include "Model/Room/Types/RoomTypes.h"
#include "Model/Draw/DrawingBoard.h"

#include "Threading/JobQueue/JobQueue.h"

#include <deque>
#include <span>
#include <unordered_set>

class Room
{
/*---------- 생성 및 유효성 검증 ----------*/
public:
	using JoinResult = ::JoinRoomResult;
	using JoinRoomResult = ::JoinRoomResult;
	using LeaveResult = ::LeaveRoomResult;
	using LeaveRoomResult = ::LeaveRoomResult;
	using SettingResult = ::SettingRoomResult;
	using SettingRoomResult = ::SettingRoomResult;

	static constexpr uint32 MaxRoomTitleLength = 20;
	static constexpr uint32 MaxPasswordLength = 20;
	static constexpr size_t MaxChatLogEntries = 100;

	static SettingRoomResult ValidateRoomTitle(const std::wstring& roomTitle);
	static SettingRoomResult ValidatePassword(const std::wstring& password);

	static std::shared_ptr<Room> CreateRoom(
		RoomId roomId,
		const std::wstring& roomTitle,
		uint32 maxPlayerCount,
		uint8 gameModeIdentifier,
		bool isPrivate,
		const std::wstring& password,
		PlayerId hostPlayerId);

	~Room();
public:
/*---------- 룸 정보 조회 ----------*/
public:
	RoomId GetRoomId() const;
	std::wstring GetRoomTitle() const;
	uint32 GetMaxPlayerCount() const;
	uint32 GetPlayerCount() const;
	RoomState GetState() const;
	uint8 GetGameModeIdentifier() const;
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
/*---------- 일반 룸 기능 ----------*/
public:
	bool IsPrivate() const;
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
/*---------- HostAuthority ----------*/
public:
	// Host-authority match state. Room 입장/퇴장과 동일한 lock 경계에서 권한과 epoch를
	// 확인하며, Unity 호스트가 확정한 결과의 최소 mirror만 보관합니다.
	bool StartHostAuthority(
		uint64 contentHash,
		uint32 randomSeed,
		std::span<const PlayerId> expectedPlayerIds,
		HostAuthorityWorldContext& context);
	// WaitingRoom도 2000~2003 입력/호스트 snapshot 경로를 사용합니다. 참가자가
	// 드나들 수 있으므로 게임 세션과 달리 RoomState는 Waiting으로 유지하고,
	// 명단이 바뀔 때마다 새 world/authority epoch로 이전 datagram을 차단합니다.
	bool ConfigureWaitingRoomAuthority(
		uint64 contentHash,
		uint32 randomSeed,
		std::span<const PlayerId> expectedPlayerIds,
		bool forceNewContext,
		HostAuthorityWorldContext& context);

	bool StartLegacyGame(std::span<const PlayerId> expectedPlayerIds);

	bool EndHostAuthority(
		PlayerId expectedHostPlayerId,
		HostAuthorityEndedInfo& endedInfo);

	bool EndHostAuthorityIfStalled(
		uint32 serverTick,
		uint32 timeoutMilliseconds,
		HostAuthorityEndedInfo& endedInfo);

	bool IsHostAuthorityActive() const;

	bool IsWaitingRoomAuthorityActive() const;

	HostAuthorityWorldContext GetHostAuthorityContext() const;

	bool ValidateHostAuthorityInput(
		const HostAuthorityWorldContext& context,
		PlayerId playerId,
		EntityId actorEntityId) const;

	bool ValidateHostAuthoritySource(
		const HostAuthorityWorldContext& context,
		PlayerId playerId,
		bool requireHost) const;
	HostAuthorityMutationResult AcceptHostSnapshot(const HostAuthoritySnapshotRequest& request);
	HostAuthorityMutationResult AcceptHostObjectSpawn(const HostAuthorityObjectSpawnRequest& request);
	HostAuthorityMutationResult AcceptHostObjectDespawn(const HostAuthorityObjectDespawnRequest& request);
	HostAuthorityMutationResult AcceptHostStateEffect(const HostAuthorityStateEffectRequest& request);
	HostAuthorityMutationResult AcceptHostStateEffectRemoval(const HostAuthorityStateEffectRemovalRequest& request);
	HostAuthorityMutationResult AcceptHostLifecycle(const HostAuthorityLifecycleRequest& request);
	bool AcceptHostLifecycleReady(const HostAuthorityLifecycleReadyRequest& request);
	bool AcceptHostSimulationReady(const HostAuthoritySimulationReadyRequest& request);
	uint64 NextHostAuthorityIngressOrder(const HostAuthorityIngressOrderRequest& request);
	HostAuthorityMutationResult AcceptObjectInteractionRequest(
		const HostAuthorityWorldContext& context,
		PlayerId playerId,
		uint64 requestIdentifier,
		uint64 fingerprint,
		EntityId& actorEntityIdentifier,
		uint64& ingressOrder);
	bool ValidateHostObjectInteractionResult(
		const HostAuthorityWorldContext& context,
		PlayerId hostPlayerId,
		EntityId actorEntityIdentifier,
		uint64 requestIdentifier,
		uint32 committedSequence);
	HostAuthorityMutationResult AcceptHostObjectStateCommit(
		const HostAuthorityWorldContext& context,
		PlayerId hostPlayerId,
		EntityId actorEntityIdentifier,
		uint64 requestIdentifier,
		uint32 committedSequence,
		EntityId objectEntityIdentifier,
		uint32 objectRevision,
		uint64 fingerprint);
	HostAuthorityMutationResult AcceptHostAttackCommit(
		const HostAuthorityAttackCommitRequest& request);
	HostAuthorityMutationResult AcceptHostWorldTransaction(
		const HostAuthorityWorldTransactionRequest& request);

	/*---------- HostAuthority 기존 호출 호환 ----------*/
	HostAuthorityMutationResult AcceptHostSnapshot(const HostAuthorityWorldContext& context, PlayerId hostPlayerId, uint32 snapshotId, uint32 hostTick, uint8 partIndex, uint8 partCount, std::span<const EntityId> characterEntityIds)
	{
		return AcceptHostSnapshot({ context, hostPlayerId, snapshotId, hostTick, partIndex, partCount, characterEntityIds });
	}
	HostAuthorityMutationResult AcceptHostObjectSpawn(const HostAuthorityWorldContext& context, PlayerId hostPlayerId, EntityId entityId, EntityId ownerEntityId, uint32 revision, uint64 fingerprint)
	{
		return AcceptHostObjectSpawn({ context, hostPlayerId, entityId, ownerEntityId, revision, fingerprint });
	}
	HostAuthorityMutationResult AcceptHostObjectDespawn(const HostAuthorityWorldContext& context, PlayerId hostPlayerId, EntityId entityId, uint32 revision, uint64 fingerprint)
	{
		return AcceptHostObjectDespawn({ context, hostPlayerId, entityId, revision, fingerprint });
	}
	HostAuthorityMutationResult AcceptHostStateEffect(const HostAuthorityWorldContext& context, PlayerId hostPlayerId, uint32 effectInstanceId, EntityId targetEntityId, EntityId sourceEntityId, uint64 fingerprint)
	{
		return AcceptHostStateEffect({ context, hostPlayerId, effectInstanceId, targetEntityId, sourceEntityId, fingerprint });
	}
	HostAuthorityMutationResult AcceptHostStateEffectRemoval(const HostAuthorityWorldContext& context, PlayerId hostPlayerId, uint32 effectInstanceId, EntityId targetEntityId, uint64 fingerprint)
	{
		return AcceptHostStateEffectRemoval({ context, hostPlayerId, effectInstanceId, targetEntityId, fingerprint });
	}
	HostAuthorityMutationResult AcceptHostLifecycle(const HostAuthorityWorldContext& context, PlayerId hostPlayerId, uint32 lifecycleRevision, uint8 phase, uint64 fingerprint)
	{
		return AcceptHostLifecycle({ context, hostPlayerId, lifecycleRevision, phase, fingerprint });
	}
	bool AcceptHostLifecycleReady(const HostAuthorityWorldContext& context, PlayerId playerId, uint32 lifecycleRevision, uint32 baselineRevision, bool isReady, EntityId& actorEntityId)
	{
		return AcceptHostLifecycleReady({ context, playerId, lifecycleRevision, baselineRevision, isReady, actorEntityId });
	}
	bool AcceptHostSimulationReady(const HostAuthorityWorldContext& context, PlayerId playerId, uint64 contentHash, bool& simulationStarted, uint32& randomSeed)
	{
		return AcceptHostSimulationReady({ context, playerId, contentHash, simulationStarted, randomSeed });
	}
	uint64 NextHostAuthorityIngressOrder(const HostAuthorityWorldContext& context, PlayerId playerId)
	{
		return NextHostAuthorityIngressOrder({ context, playerId });
	}
public:
/*---------- 룸 입장 및 설정 ----------*/
public:
	JoinRoomResult CanEnter(PlayerId playerId, const std::wstring& password) const;
	JoinRoomResult Enter(PlayerId playerId, const std::wstring& password);
	LeaveRoomResult Leave(PlayerId playerId);
	SettingRoomResult ChangeRoomTitle(const std::wstring& roomTitle);
	SettingRoomResult ChangePassword(const std::wstring& password);
public:
/*---------- 비동기 작업 ----------*/
public:
	
	bool AppendDrawChunk(
		PlayerId drawerPlayerId,
		PlayerId targetPlayerId,
		uint64 strokeIdentifier,
		bool isBegin,
		bool isEnd,
		uint32 color,
		uint16 brushSize,
		const std::vector<DrawingPoint>& points
	);

public:
	bool PushJob(JobQueue::Job job);
/*---------- 내부 구현 ----------*/
private:
	friend class RoomManager;
	Room(
		RoomId roomId,
		const std::wstring& roomTitle,
		uint32 maxPlayerCount,
		uint8 gameModeIdentifier,
		bool isPrivate,
		const std::wstring& password,
		PlayerId hostPlayerId);

	Room(const Room&) = delete;
	Room& operator=(const Room&) = delete;
	
private:

	JoinRoomResult CanEnterLocked(PlayerId playerId, const std::wstring& password) const;
	HostAuthorityRoomAccess GetHostAuthorityRoomAccessLocked() const;
	EntityId AllocateEntityIdLocked();
	bool TryCloseIfEmpty();
private:
/*---------- 룸 기본 상태 ----------*/
private:
	RoomId m_roomId = InvalidRoomId;
	std::wstring m_roomTitle;
	uint32 m_maxPlayerCount = 0;
	RoomState m_state = RoomState::Waiting;
	uint8 m_gameModeIdentifier = 0;
	bool m_isPrivate = false;
	std::wstring m_password;
private:
/*---------- 플레이어 및 엔티티 상태 ----------*/
private:
	PlayerId m_hostPlayerId = InvalidPlayerId;
	std::vector<PlayerId> m_playerIds;
	std::unordered_map<PlayerId, bool> m_readyStates;
	std::unordered_map<PlayerId, EntityId> m_entityIdsByPlayer;
	std::unordered_map<EntityId, PlayerId> m_playerIdsByEntity;
	std::unordered_map<EntityId, CharacterState> m_characterStates;
private:
/*---------- 채팅 및 종료 상태 ----------*/
private:
	std::deque<RoomChatLog> m_chatLogs;
	EntityId m_nextEntityId = EntityId::TestCahracter;
	bool m_isClosing = false;
private:
/*---------- HostAuthority 구성 ----------*/
private:
	HostAuthorityRoomService m_hostAuthorityService;
	mutable Mutex m_lock;
private:
/*---------- 비동기 작업 큐 ----------*/

private:
/*---------- 드로잉 보드 ----------*/
	std::unordered_map < PlayerId, DrawingBoard> m_drawingBoards;
private:
	JobQueue _jobQueue;
};
