#include "pch.h"

#include "Utils/Logging/RoomChatLogger.h"
#include "Model/Room/Room.h"
#include "Model/Room/Managers/RoomManager.h"
#include "Threading/Scheduler/Scheduler.h"
#include "Utils/UUIDUtils.h"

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
	}

	for (const RoomId roomId : roomIds)
		RoomChatLogger::UnregisterRoom(roomId);

	return S_OK;
}

std::shared_ptr<Room> RoomManager::CreateRoom(
	const std::wstring& roomTitle,
	uint32 maxPlayerCount,
	uint8 gameModeIdentifier,
	bool isPrivate,
	const std::wstring& password,
	PlayerId hostPlayerId)
{
	if (hostPlayerId == InvalidPlayerId)
		return nullptr;

	if (maxPlayerCount < MinRoomPlayerCount || maxPlayerCount > MaxRoomPlayerCount)
		return nullptr;

	if (Room::ValidateRoomTitle(roomTitle) != Room::SettingResult::Success)
		return nullptr;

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
		return nullptr;

	if (m_scheduler == nullptr)
		return nullptr;

	std::shared_ptr<Room> room = Room::CreateRoom(
		roomId,
		roomTitle,
		maxPlayerCount,
		gameModeIdentifier,
		isPrivate,
		password,
		hostPlayerId,
		*m_scheduler);

	if (room == nullptr)
		return nullptr;

	{
		LockGuard lock(m_lock);
		const auto [iterator, inserted] = m_rooms.emplace(roomId, room);
		if (inserted == false)
			return nullptr;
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
		removed = m_rooms.erase(roomId) > 0;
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
