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
	std::vector<std::shared_ptr<Room>> GetRooms() const;
	bool RemoveRoom(RoomId roomId);
	bool RemoveRoomIfEmpty(RoomId roomId);
	uint32 GetRoomCount() const;

private:
	RoomManager();
	~RoomManager();

	RoomManager(const RoomManager&) = delete;
	RoomManager& operator=(const RoomManager&) = delete;

	mutable Mutex m_lock;
	std::unordered_map<RoomId, std::shared_ptr<Room>> m_rooms;
	Scheduler* m_scheduler = nullptr;

};
