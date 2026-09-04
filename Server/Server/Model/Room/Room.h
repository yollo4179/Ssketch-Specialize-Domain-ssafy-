#pragma once

#include "pch.h"
#include "Model/Movement/CharacterState.h"
#include "Model/Room/ChatTypes.h"
#include "Model/Room/RoomTypes.h"

#include "Threading/JobQueue/JobQueue.h"

#include <deque>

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

	JoinRoomResult CanEnter(PlayerId playerId, const std::wstring& password) const;
	JoinRoomResult Enter(PlayerId playerId, const std::wstring& password);
	LeaveRoomResult Leave(PlayerId playerId);
	SettingRoomResult ChangeRoomTitle(const std::wstring& roomTitle);
	SettingRoomResult ChangePassword(const std::wstring& password);

public:
	void PushJob(JobQueue::Job job);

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
	mutable Mutex m_lock;

private:
	JobQueue _jobQueue;
};
