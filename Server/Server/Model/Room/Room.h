#pragma once

#include "pch.h"
#include "Model/Movement/CharacterState.h"
#include "Model/Room/ChatTypes.h"
#include "Model/Room/RoomTypes.h"

#include "Threading/JobQueue/JobQueue.h"

#include <deque>
#include <span>
#include <unordered_set>

class Room
{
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

	RoomId GetRoomId() const;
	std::wstring GetRoomTitle() const;
	uint32 GetMaxPlayerCount() const;
	uint32 GetPlayerCount() const;
	RoomState GetState() const;
	uint8 GetGameModeIdentifier() const;
	PlayerId GetHostPlayerId() const;
	std::vector<PlayerId> GetPlayerIds() const;
	std::vector<RoomChatLog> GetChatLogs() const;

	// EntityId는 Room 범위에서만 유효하며 UDP snapshot의 조회 키로 사용합니다.
	EntityId GetEntityId(PlayerId playerId) const;
	PlayerId GetPlayerId(EntityId entityId) const;
	std::vector<CharacterState> GetCharacterStates() const;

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
	HostAuthorityMutationResult AcceptHostSnapshot(
		const HostAuthorityWorldContext& context,
		PlayerId hostPlayerId,
		uint32 snapshotId,
		uint32 hostTick,
		uint8 partIndex,
		uint8 partCount,
		std::span<const EntityId> characterEntityIds);
	HostAuthorityMutationResult AcceptHostObjectSpawn(
		const HostAuthorityWorldContext& context,
		PlayerId hostPlayerId,
		EntityId entityId,
		EntityId ownerEntityId,
		uint32 revision,
		uint64 fingerprint);
	HostAuthorityMutationResult AcceptHostObjectDespawn(
		const HostAuthorityWorldContext& context,
		PlayerId hostPlayerId,
		EntityId entityId,
		uint32 revision,
		uint64 fingerprint);
	HostAuthorityMutationResult AcceptObjectInteractionRequest(
		const HostAuthorityWorldContext& context,
		PlayerId playerId,
		uint64 requestIdentifier,
		uint64 fingerprint,
		EntityId& actorEntityId,
		uint64& ingressOrder);
	HostAuthorityMutationResult AcceptHostObjectStateCommit(
		const HostAuthorityWorldContext& context,
		PlayerId hostPlayerId,
		EntityId actorEntityId,
		uint64 requestIdentifier,
		uint32 commitSequence,
		EntityId objectEntityId,
		uint32 objectRevision,
		uint64 fingerprint);
	bool ValidateHostObjectInteractionResult(
		const HostAuthorityWorldContext& context,
		PlayerId hostPlayerId,
		EntityId actorEntityId,
		uint64 requestIdentifier,
		uint32 committedSequence);
	HostAuthorityMutationResult AcceptHostStateEffect(
		const HostAuthorityWorldContext& context,
		PlayerId hostPlayerId,
		uint32 effectInstanceId,
		EntityId targetEntityId,
		EntityId sourceEntityId,
		uint64 fingerprint);
	HostAuthorityMutationResult AcceptHostStateEffectRemoval(
		const HostAuthorityWorldContext& context,
		PlayerId hostPlayerId,
		uint32 effectInstanceId,
		EntityId targetEntityId,
		uint64 fingerprint);
	HostAuthorityMutationResult AcceptHostLifecycle(
		const HostAuthorityWorldContext& context,
		PlayerId hostPlayerId,
		uint32 lifecycleRevision,
		uint8 phase,
		uint64 fingerprint);
	bool AcceptHostLifecycleReady(
		const HostAuthorityWorldContext& context,
		PlayerId playerId,
		uint32 lifecycleRevision,
		uint32 baselineRevision,
		bool isReady,
		EntityId& actorEntityId);
	bool AcceptHostSimulationReady(
		const HostAuthorityWorldContext& context,
		PlayerId playerId,
		uint64 contentHash,
		bool& simulationStarted,
		uint32& randomSeed);
	uint64 NextHostAuthorityIngressOrder(
		const HostAuthorityWorldContext& context,
		PlayerId playerId);

	JoinRoomResult CanEnter(PlayerId playerId, const std::wstring& password) const;
	JoinRoomResult Enter(PlayerId playerId, const std::wstring& password);
	LeaveRoomResult Leave(PlayerId playerId);
	SettingRoomResult ChangeRoomTitle(const std::wstring& roomTitle);
	SettingRoomResult ChangePassword(const std::wstring& password);

public:
	bool PushJob(JobQueue::Job job);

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

	JoinRoomResult CanEnterLocked(PlayerId playerId, const std::wstring& password) const;
	EntityId AllocateEntityIdLocked();
	bool TryCloseIfEmpty();
	bool ValidateHostAuthorityContextLocked(
		const HostAuthorityWorldContext& context) const;
	bool IsKnownAuthorityEntityLocked(EntityId entityId) const;
	void ClearHostAuthorityMirrorLocked();
	void EndHostAuthorityLocked(HostAuthorityEndedInfo& endedInfo);
	static bool IsNewerSerial(uint32 candidate, uint32 current);

	struct AuthorityEntityMirror
	{
		uint32 Revision = 0;
		uint64 Fingerprint = 0;
		bool Active = false;
	};

	struct AuthorityEffectMirror
	{
		EntityId TargetEntityId = InvalidEntityId;
		uint64 Fingerprint = 0;
		bool Active = false;
	};

	struct AuthorityReadyMirror
	{
		uint32 LifecycleRevision = 0;
		uint32 BaselineRevision = 0;
		bool IsReady = false;
	};

	struct AuthorityObjectRequestMirror
	{
		uint64 Fingerprint = 0;
		uint64 CommitFingerprint = 0;
		uint64 IngressOrder = 0;
		uint32 CommittedSequence = 0;
		bool Committed = false;
	};

	RoomId m_roomId = InvalidRoomId;
	std::wstring m_roomTitle;
	uint32 m_maxPlayerCount = 0;
	RoomState m_state = RoomState::Waiting;
	uint8 m_gameModeIdentifier = 0;
	bool m_isPrivate = false;
	std::wstring m_password;
	PlayerId m_hostPlayerId = InvalidPlayerId;
	std::vector<PlayerId> m_playerIds;
	std::unordered_map<PlayerId, bool> m_readyStates;
	std::unordered_map<PlayerId, EntityId> m_entityIdsByPlayer;
	std::unordered_map<EntityId, PlayerId> m_playerIdsByEntity;
	std::unordered_map<EntityId, CharacterState> m_characterStates;
	std::deque<RoomChatLog> m_chatLogs;
	EntityId m_nextEntityId = EntityId::TestCahracter;
	bool m_isClosing = false;
	HostAuthorityWorldContext m_hostAuthorityContext{};
	PlayerId m_authorityHostPlayerId = InvalidPlayerId;
	bool m_hostAuthorityActive = false;
	bool m_waitingRoomAuthorityActive = false;
	uint32 m_nextWorldEpoch = 1;
	uint32 m_nextAuthorityEpoch = 1;
	bool m_hasHostSnapshot = false;
	uint32 m_latestHostTick = 0;
	uint32 m_latestSnapshotId = 0;
	uint8 m_latestSnapshotPartCount = 0;
	uint32 m_latestSnapshotPartMask = 0;
	bool m_hasLifecycle = false;
	uint32 m_lifecycleRevision = 0;
	uint64 m_lifecycleFingerprint = 0;
	std::unordered_map<EntityId, AuthorityEntityMirror> m_authorityEntities;
	std::unordered_map<uint32, AuthorityEffectMirror> m_authorityEffects;
	std::unordered_map<EntityId, AuthorityReadyMirror> m_authorityReady;
	std::unordered_map<EntityId, std::unordered_map<uint64, AuthorityObjectRequestMirror>>
		m_authorityObjectRequests;
	uint32 m_lastObjectCommitSequence = 0;
	uint64 m_authorityContentHash = 0;
	uint32 m_authorityRandomSeed = 0;
	bool m_authoritySimulationStarted = false;
	std::unordered_set<PlayerId> m_authoritySimulationReadyPlayers;
	uint64 m_nextAuthorityIngressOrder = 1;
	uint32 m_lastHostSnapshotServerTick = 0;
	mutable Mutex m_lock;

private:
	JobQueue _jobQueue;
};
