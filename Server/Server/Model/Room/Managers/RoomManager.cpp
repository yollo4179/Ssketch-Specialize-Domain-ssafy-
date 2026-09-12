#include "pch.h"

#include "Utils/Logging/RoomChatLogger.h"
#include "Model/Room/Room.h"
#include "Model/Room/Managers/RoomManager.h"
#include "Threading/Scheduler/Scheduler.h"
#include "Utils/UUIDUtils.h"

#include <random>

RoomManager::RoomManager() = default;

RoomManager::~RoomManager()
{
	OnDestroy();
}

void RoomManager::SetScheduler(Scheduler& scheduler)
{
	LockGuard lock(m_lock);
	m_scheduler = &scheduler;
}

HRESULT RoomManager::Initialize()
{
	std::vector<RoomId> roomIds;
	{
		LockGuard lock(m_lock);
		roomIds.reserve(m_rooms.size());
		for (const auto& [roomId, room] : m_rooms)
		{
			static_cast<void>(room);
			roomIds.push_back(roomId);
		}
		m_rooms.clear();
		m_roomIdsByCode.clear();
	}

	for (const RoomId roomId : roomIds)
		RoomChatLogger::UnregisterRoom(roomId);

	return S_OK;
}

HRESULT RoomManager::OnDestroy()
{
	std::vector<RoomId> roomIds;
	{
		LockGuard lock(m_lock);
		roomIds.reserve(m_rooms.size());
		for (const auto& [roomId, room] : m_rooms)
		{
			static_cast<void>(room);
			roomIds.push_back(roomId);
		}
		m_rooms.clear();
		m_roomIdsByCode.clear();
	}

	for (const RoomId roomId : roomIds)
		RoomChatLogger::UnregisterRoom(roomId);

	return S_OK;
}

std::shared_ptr<Room> RoomManager::CreateRoom(
	const std::wstring& roomTitle,
	uint32 maxPlayerCount,
	uint8 maxDay,
	bool isPrivate,
	const std::wstring& password,
	PlayerId hostPlayerId)
{
	if (hostPlayerId == InvalidPlayerId)
	{
		LogManager::Warn(
			"room_create_debug",
			"reason=invalid_host_player_id");

		return nullptr;
	}

	if (maxPlayerCount < MinRoomPlayerCount ||
		maxPlayerCount > MaxRoomPlayerCount)
	{
		LogManager::Warn(
			"room_create_debug",
			"reason=invalid_max_player_count"
			" value=" + std::to_string(maxPlayerCount));

		return nullptr;
	}

	if (maxDay < Room::MinimumGameDayCount ||
		maxDay > Room::MaximumGameDayCount)
	{
		return nullptr;
	}

	if (Room::ValidateRoomTitle(roomTitle) != Room::SettingResult::Success)
	{
		LogManager::Warn(
			"room_create_debug",
			"reason=invalid_room_title");

		return nullptr;
	}

	if (isPrivate)
	{
		if (Room::ValidatePassword(password) != Room::SettingResult::Success)
			return nullptr;
	}
	else if (password.empty() == false)
	{
		return nullptr;
	}

	const RoomId roomId = UUIDUtils::FetchUUID();
	if (roomId == 0)
	{
		LogManager::Warn(
			"room_create_debug",
			"reason=invalid_room_id");

		return nullptr;
	}

	

	std::shared_ptr<Room> room;



	{
		// 코드 발급부터 두 map 등록까지를 한 락 안에서 끝냅니다. 발급과 등록을 나누면
		// 그 사이에 다른 스레드가 같은 코드를 발급받을 수 있습니다.
		LockGuard lock(m_lock);

		// Scheduler 는 SetScheduler 가 같은 락 아래에서 심어 둡니다. 방을 만들기 전에
		// 확인해야 Scheduler 없이 만들어진 방이 두 map 에 남지 않습니다.
		if (m_scheduler == nullptr)
		{
			LogManager::Warn(
				"room_create_debug",
				"reason=scheduler_null");

			return nullptr;
		}

		const uint32 roomCode = AllocateRoomCodeLocked();
		if (roomCode == InvalidRoomCode)
		{
			LogManager::Warn(
				"room_code_allocation_failed",
				"live_rooms=" + std::to_string(m_rooms.size()));
			return nullptr;
		}

		room = Room::CreateRoom(
			roomId,
			roomCode,
			roomTitle,
			maxPlayerCount,
			maxDay,
			isPrivate,
			password,
			hostPlayerId,
			*m_scheduler);

		if (room == nullptr)
			return nullptr;

		const auto [roomIterator, roomInserted] = m_rooms.emplace(roomId, room);
	
		if (room == nullptr)
		{
			LogManager::Warn(
				"room_create_debug",
				"reason=Room::CreateRoom_returned_null");

			return nullptr;
		}

		const auto [codeIterator, codeInserted] = m_roomIdsByCode.emplace(roomCode, roomId);

		if(codeInserted==false)
		{
			m_rooms.erase(roomIterator);
			return nullptr;
		}


	}

	if (RoomChatLogger::RegisterRoom(roomId) == false)
	{
		LogManager::Warn(
			"room_chat_log_registration_failed",
			"room_id=" + std::to_string(roomId));
	}

	return room;
}

std::shared_ptr<Room> RoomManager::FindRoom(RoomId roomId) const
{
	LockGuard lock(m_lock);
	const auto room = m_rooms.find(roomId);
	if (room == m_rooms.end())
		return nullptr;

	return room->second;
}

std::shared_ptr<Room> RoomManager::FindRoomByCode(uint32 roomCode) const
{
	if (IsValidRoomCode(roomCode) == false)
		return nullptr;

	LockGuard lock(m_lock);
	const auto mapping = m_roomIdsByCode.find(roomCode);
	if (mapping == m_roomIdsByCode.end())
		return nullptr;

	const auto room = m_rooms.find(mapping->second);
	if (room == m_rooms.end())
		return nullptr;

	return room->second;
}

// m_lock 을 이미 잡은 상태에서만 부릅니다.
uint32 RoomManager::AllocateRoomCodeLocked() const
{
	// 코드 공간이 90만 개라 동시에 열린 방 수보다 훨씬 큽니다. 충돌은 사실상 없지만,
	// 방이 비정상적으로 많을 때 무한 루프가 되지 않도록 시도 횟수에 상한을 둡니다.
	constexpr int MaxAllocationAttempts = 10;

	static thread_local std::mt19937 generator{ std::random_device{}() };
	std::uniform_int_distribution<uint32> distribution(MinRoomCode, MaxRoomCode);

	for (int attempt = 0; attempt < MaxAllocationAttempts; ++attempt)
	{
		const uint32 candidate = distribution(generator);
		if (m_roomIdsByCode.find(candidate) == m_roomIdsByCode.end())
			return candidate;
	}

	return InvalidRoomCode;
}

// m_lock 을 이미 잡은 상태에서만 부릅니다. 코드가 정말 이 방의 것일 때만 지웁니다 -
// 코드가 재사용된 뒤라면 남의 방 것을 지우게 됩니다.
void RoomManager::ReleaseRoomCodeLocked(
	const std::shared_ptr<Room>& room,
	RoomId roomId)
{
	if (room == nullptr)
		return;

	const auto mapping = m_roomIdsByCode.find(room->GetRoomCode());
	if (mapping != m_roomIdsByCode.end() && mapping->second == roomId)
		m_roomIdsByCode.erase(mapping);
}

std::vector<std::shared_ptr<Room>> RoomManager::GetRooms() const
{
	LockGuard lock(m_lock);
	std::vector<std::shared_ptr<Room>> rooms;
	rooms.reserve(m_rooms.size());
	for (const auto& [roomId, room] : m_rooms)
	{
		static_cast<void>(roomId);
		rooms.push_back(room);
	}
	return rooms;
}

bool RoomManager::RemoveRoom(RoomId roomId)
{
	bool removed = false;
	{
		LockGuard lock(m_lock);
		const auto iterator = m_rooms.find(roomId);
		if (iterator != m_rooms.end())
		{
			ReleaseRoomCodeLocked(iterator->second, roomId);
			m_rooms.erase(iterator);
			removed = true;
		}
	}

	if (removed)
		RoomChatLogger::UnregisterRoom(roomId);

	return removed;
}

bool RoomManager::RemoveRoomIfEmpty(RoomId roomId)
{
	std::shared_ptr<Room> room = FindRoom(roomId);
	if (room == nullptr || room->TryCloseIfEmpty() == false)
		return false;

	{
		LockGuard lock(m_lock);
		const auto nowRoom = m_rooms.find(roomId);
		if (nowRoom == m_rooms.end() || nowRoom->second != room)
			return false;

		ReleaseRoomCodeLocked(nowRoom->second, roomId);
		m_rooms.erase(nowRoom);
	}

	RoomChatLogger::UnregisterRoom(roomId);
	return true;
}

uint32 RoomManager::GetRoomCount() const
{
	LockGuard lock(m_lock);
	return static_cast<uint32>(m_rooms.size());
}
