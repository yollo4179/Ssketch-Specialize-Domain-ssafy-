#include "pch.h"

#include "Model/Room/Room.h"

#include <algorithm>

std::shared_ptr<Room> Room::CreateRoom(
	RoomId roomId,
	const std::wstring& roomTitle,
	uint32 maxPlayerCount,
	uint8 gameModeIdentifier,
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
		gameModeIdentifier,
		isPrivate,
		password,
		hostPlayerId));
}

Room::Room(
	RoomId roomId,
	const std::wstring& roomTitle,
	uint32 maxPlayerCount,
	uint8 gameModeIdentifier,
	bool isPrivate,
	const std::wstring& password,
	PlayerId hostPlayerId)
	: m_roomId(roomId),
	  m_roomTitle(roomTitle),
	  m_maxPlayerCount(maxPlayerCount),
	  m_gameModeIdentifier(gameModeIdentifier),
	  m_isPrivate(isPrivate),
	  m_password(password),
	  m_hostPlayerId(hostPlayerId),
	  m_playerIds{ hostPlayerId },
	  m_readyStates{ { hostPlayerId, false } }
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

RoomState Room::GetState() const
{
	LockGuard lock(m_lock);
	return m_state;
}

uint8 Room::GetGameModeIdentifier() const
{
	return m_gameModeIdentifier;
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

std::vector<RoomChatLog> Room::GetChatLogs() const
{
	LockGuard lock(m_lock);
	return { m_chatLogs.begin(), m_chatLogs.end() };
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

bool Room::IsReady(PlayerId playerId) const
{
	LockGuard lock(m_lock);
	const auto readyState = m_readyStates.find(playerId);
	return readyState != m_readyStates.end() && readyState->second;
}

bool Room::SetReady(PlayerId playerId, bool isReady)
{
	LockGuard lock(m_lock);
	const auto readyState = m_readyStates.find(playerId);
	if (readyState == m_readyStates.end() || m_state != RoomState::Waiting)
		return false;

	readyState->second = isReady;
	return true;
}

bool Room::AreAllGuestsReady() const
{
	LockGuard lock(m_lock);
	for (const PlayerId playerId : m_playerIds)
	{
		if (playerId == m_hostPlayerId)
			continue;

		const auto readyState = m_readyStates.find(playerId);
		if (readyState == m_readyStates.end() || readyState->second == false)
			return false;
	}

	return true;
}

bool Room::AppendChatLog(
	PlayerId senderPlayerId,
	const std::wstring& content)
{
	if (senderPlayerId == InvalidPlayerId || content.empty())
		return false;

	LockGuard lock(m_lock);
	if (std::find(
		m_playerIds.begin(),
		m_playerIds.end(),
		senderPlayerId) == m_playerIds.end())
	{
		return false;
	}

	m_chatLogs.push_back({ senderPlayerId, content });
	if (m_chatLogs.size() > MaxChatLogEntries)
		m_chatLogs.pop_front();

	return true;
}

void Room::SetState(RoomState state)
{
	LockGuard lock(m_lock);
	m_state = state;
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
		const bool isNumber = character >= L'0' && character <= L'9';
		const bool isHangulSyllable = character >= L'\uAC00' && character <= L'\uD7A3';
		const bool isHangulJamo =
			(character >= L'\u1100' && character <= L'\u11FF') ||
			(character >= L'\u3130' && character <= L'\u318F');
		const bool isSpace = character == L' ';

		if (isUppercaseEnglish == false &&
			isLowercaseEnglish == false &&
			isNumber == false &&
			isHangulSyllable == false &&
			isHangulJamo == false &&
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
		const bool isUppercaseEnglish = character >= L'A' && character <= L'Z';
		const bool isLowercaseEnglish = character >= L'a' && character <= L'z';
		const bool isNumber = character >= L'0' && character <= L'9';

		if (isUppercaseEnglish == false &&
			isLowercaseEnglish == false &&
			isNumber == false)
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
	m_readyStates.emplace(playerId, false);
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
	m_readyStates.erase(playerId);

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
