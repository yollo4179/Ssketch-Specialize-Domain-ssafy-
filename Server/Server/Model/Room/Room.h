#pragma once

#include "pch.h"
#include "Model/Movement/CharacterState.h"
#include "Model/Room/Types/ChatTypes.h"
#include "Model/Room/Services/HostAuthorityRoomService.h"
#include "Model/Room/Types/Host/HostAuthorityInputTypes.h"
#include "Model/Room/Types/RoomTypes.h"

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
public:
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
	bool StartHostAuthority(
		uint64 contentHash,
		uint32 randomSeed,
		std::span<const PlayerId> expectedPlayerIds,
		HostAuthorityWorldContext& context);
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
	JobQueue _jobQueue;
};
