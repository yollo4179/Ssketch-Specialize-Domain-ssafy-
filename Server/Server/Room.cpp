#include "pch.h"

#include "Room.h"

#include <algorithm>

std::shared_ptr<Room> Room::CreateRoom(
	RoomId roomId,
	const std::wstring& roomTitle,
	uint32 maxPlayerCount,
	bool isPrivate,
	const std::wstring& password,
	PlayerId hostPlayerId)
{
	if (roomId == InvalidRoomId || hostPlayerId == InvalidPlayerId)
		return nullptr;

	if (maxPlayerCount < MinRoomPlayerCount || maxPlayerCount > MaxRoomPlayerCount)
		return nullptr;

	if (ValidateRoomTitle(roomTitle) != SettingResult::Success)
		return nullptr;

	if (isPrivate)
	{
		if (ValidatePassword(password) != SettingResult::Success)
			return nullptr;
	}
	else if (password.empty() == false)
	{
		return nullptr;
	}

	return std::shared_ptr<Room>(new Room(
		roomId,
		roomTitle,
		maxPlayerCount,
		isPrivate,
		password,
		hostPlayerId));
}

Room::Room(
	RoomId roomId,
	const std::wstring& roomTitle,
	uint32 maxPlayerCount,
	bool isPrivate,
	const std::wstring& password,
	PlayerId hostPlayerId)
	: m_roomId(roomId),
	  m_roomTitle(roomTitle),
	  m_maxPlayerCount(maxPlayerCount),
	  m_isPrivate(isPrivate),
	  m_password(password),
	  m_hostPlayerId(hostPlayerId),
	  m_playerIds{ hostPlayerId }
{
}

Room::~Room() = default;

RoomId Room::GetRoomId() const
{
	return m_roomId;
}

std::wstring Room::GetRoomTitle() const
{
	LockGuard lock(m_lock);
	return m_roomTitle;
}

uint32 Room::GetMaxPlayerCount() const
{
	return m_maxPlayerCount;
}

uint32 Room::GetPlayerCount() const
{
	LockGuard lock(m_lock);
	return static_cast<uint32>(m_playerIds.size());
}

PlayerId Room::GetHostPlayerId() const
{
	LockGuard lock(m_lock);
	return m_hostPlayerId;
}

std::vector<PlayerId> Room::GetPlayerIds() const
{
	LockGuard lock(m_lock);
	return m_playerIds;
}

bool Room::IsPrivate() const
{
	return m_isPrivate;
}

bool Room::IsEmpty() const
{
	LockGuard lock(m_lock);
	return m_playerIds.empty();
}

bool Room::Contains(PlayerId playerId) const
{
	LockGuard lock(m_lock);
	return std::find(m_playerIds.begin(), m_playerIds.end(), playerId) != m_playerIds.end();
}

Room::SettingResult Room::ValidateRoomTitle(const std::wstring& roomTitle)
{
	if (roomTitle.empty())
		return SettingResult::EmptyRoomTitle;

	if (roomTitle.size() > MaxRoomTitleLength)
		return SettingResult::RoomTitleTooLong;

	for (const wchar_t character : roomTitle)
	{
		const bool isUppercaseEnglish = character >= L'A' && character <= L'Z';
		const bool isLowercaseEnglish = character >= L'a' && character <= L'z';
		const bool isSpace = character == L' ';

		if (isUppercaseEnglish == false &&
			isLowercaseEnglish == false &&
			isSpace == false)
		{
			return SettingResult::InvalidRoomTitleCharacter;
		}
	}

	return SettingResult::Success;
}

Room::SettingResult Room::ValidatePassword(const std::wstring& password)
{
	if (password.empty())
		return SettingResult::PasswordRequired;

	if (password.size() > MaxPasswordLength)
		return SettingResult::PasswordTooLong;

	for (const wchar_t character : password)
	{
		const bool isPrintableAscii = character >= L'!' && character <= L'~';

		if (isPrintableAscii == false)
			return SettingResult::InvalidPasswordCharacter;
	}

	return SettingResult::Success;
}

Room::SettingResult Room::ChangeRoomTitle(const std::wstring& roomTitle)
{
	const SettingResult validationResult = ValidateRoomTitle(roomTitle);
	if (validationResult != SettingResult::Success)
		return validationResult;

	LockGuard lock(m_lock);
	m_roomTitle = roomTitle;

	return SettingResult::Success;
}

Room::SettingResult Room::ChangePassword(const std::wstring& password)
{
	const SettingResult validationResult = ValidatePassword(password);
	if (validationResult != SettingResult::Success)
		return validationResult;

	LockGuard lock(m_lock);
	if (m_isPrivate == false)
		return SettingResult::PublicRoomPasswordNotAllowed;

	m_password = password;

	return SettingResult::Success;
}

Room::JoinResult Room::CanEnter(PlayerId playerId, const std::wstring& password) const
{
	LockGuard lock(m_lock);
	return CanEnterLocked(playerId, password);
}

Room::JoinResult Room::Enter(PlayerId playerId, const std::wstring& password)
{
	LockGuard lock(m_lock);

	const JoinResult validationResult = CanEnterLocked(playerId, password);
	if (validationResult != JoinResult::Success)
		return validationResult;

	m_playerIds.push_back(playerId);
	return JoinResult::Success;
}

Room::LeaveResult Room::Leave(PlayerId playerId)
{
	if (playerId == InvalidPlayerId)
		return LeaveResult::InvalidPlayer;

	LockGuard lock(m_lock);
	const auto player = std::find(m_playerIds.begin(), m_playerIds.end(), playerId);
	if (player == m_playerIds.end())
		return LeaveResult::NotInRoom;

	m_playerIds.erase(player);

	if (m_hostPlayerId == playerId)
		m_hostPlayerId = m_playerIds.empty() ? InvalidPlayerId : m_playerIds.front();

	return LeaveResult::Success;
}

Room::JoinResult Room::CanEnterLocked(PlayerId playerId, const std::wstring& password) const
{
	if (m_isClosing)
		return JoinResult::RoomClosing;

	if (playerId == InvalidPlayerId)
		return JoinResult::InvalidPlayer;

	if (std::find(m_playerIds.begin(), m_playerIds.end(), playerId) != m_playerIds.end())
		return JoinResult::AlreadyJoined;

	if (m_playerIds.size() >= m_maxPlayerCount)
		return JoinResult::RoomFull;

	if (m_isPrivate && m_password != password)
		return JoinResult::PasswordMismatch;

	return JoinResult::Success;
}

bool Room::TryCloseIfEmpty()
{
	LockGuard lock(m_lock);
	if (m_playerIds.empty() == false)
		return false;

	m_isClosing = true;
	return true;
}
