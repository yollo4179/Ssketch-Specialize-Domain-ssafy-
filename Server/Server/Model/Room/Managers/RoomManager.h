#pragma once

#include "pch.h"
#include "Model/Room/Types/RoomTypes.h"

class Scheduler;

class Room;
class RoomManager
{
	DECLARE_SHARED_SINGLETON(RoomManager);

public:
	HRESULT Initialize();
	HRESULT OnDestroy();

	void SetScheduler(class Scheduler& scheduler);

	std::shared_ptr<Room> CreateRoom(
		const std::wstring& roomTitle,
		uint32 maxPlayerCount,
		uint8 gameModeIdentifier,
		bool isPrivate,
		const std::wstring& password,
		PlayerId hostPlayerId);

	std::shared_ptr<Room> FindRoom(RoomId roomId) const;

	// 6자리 방 코드로 찾습니다. 없으면 nullptr 입니다.
	std::shared_ptr<Room> FindRoomByCode(uint32 roomCode) const;
	std::vector<std::shared_ptr<Room>> GetRooms() const;
	bool RemoveRoom(RoomId roomId);
	bool RemoveRoomIfEmpty(RoomId roomId);
	uint32 GetRoomCount() const;

private:
	RoomManager();
	~RoomManager();

	RoomManager(const RoomManager&) = delete;
	RoomManager& operator=(const RoomManager&) = delete;

	// m_lock 을 이미 잡은 상태에서 부릅니다. 비어 있는 6자리 코드를 돌려주고,
	// 상한까지 못 찾으면 InvalidRoomCode 를 돌려줍니다.
	uint32 AllocateRoomCodeLocked() const;

	// m_lock 을 이미 잡은 상태에서 부릅니다. 코드가 이 방의 것일 때만 회수합니다.
	void ReleaseRoomCodeLocked(const std::shared_ptr<Room>& room, RoomId roomId);

	mutable Mutex m_lock;
	std::unordered_map<RoomId, std::shared_ptr<Room>> m_rooms;

	// 코드 -> 방. 발급 시 유일성 검사와 코드 조회에 함께 씁니다.
	// m_rooms 와 반드시 같이 갱신합니다 - 여기 남으면 코드가 새어 다시 발급되지 않습니다.
	std::unordered_map<uint32, RoomId> m_roomIdsByCode;

	Scheduler* m_scheduler = nullptr;
};
