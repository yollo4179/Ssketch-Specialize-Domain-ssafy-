#include "pch.h"

#include "Model/Room/Room.h"
#include "Model/Room/RoomManager.h"
#include "Utils/UUIDUtils.h"

RoomManager::RoomManager() = default;

RoomManager::~RoomManager()
{
	OnDestroy();
}

HRESULT RoomManager::Initialize()
{
	LockGuard lock(m_lock);
	m_rooms.clear();

	return S_OK;
}

HRESULT RoomManager::OnDestroy()
{
	LockGuard lock(m_lock);
	m_rooms.clear();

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

	std::shared_ptr<Room> room = Room::CreateRoom(
		roomId,
		roomTitle,
		maxPlayerCount,
		gameModeIdentifier,
		isPrivate,
		password,
		hostPlayerId);

	if (room == nullptr)
		return nullptr;

	LockGuard lock(m_lock);
	const auto [iterator, inserted] = m_rooms.emplace(roomId, room);
	if (inserted == false)
		return nullptr;

	return iterator->second;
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
	LockGuard lock(m_lock);
	return m_rooms.erase(roomId) > 0;
}

bool RoomManager::RemoveRoomIfEmpty(RoomId roomId)
{
	std::shared_ptr<Room> room = FindRoom(roomId);
	if (room == nullptr || room->TryCloseIfEmpty() == false)
		return false;

	LockGuard lock(m_lock);
	const auto nowRoom = m_rooms.find(roomId);
	if (nowRoom == m_rooms.end() || nowRoom->second != room)
		return false;

	m_rooms.erase(nowRoom);
	return true;
}

uint32 RoomManager::GetRoomCount() const
{
	LockGuard lock(m_lock);
	return static_cast<uint32>(m_rooms.size());
}
