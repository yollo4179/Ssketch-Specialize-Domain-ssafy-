#include "pch.h"

#include "Model/Player/Player.h"

#include <cwctype>

/*std::shared_ptr<Player> Player::Create(PlayerId playerId)
{
	if (playerId == InvalidPlayerId)
		return nullptr;

	return std::shared_ptr<Player>(new Player(playerId));
}*/

Player::Player(PlayerId playerId)
	: m_playerId(playerId)
{
}

Player::~Player() = default;

PlayerId Player::GetPlayerId() const
{
	return m_playerId;
}

std::wstring Player::GetNickname() const
{
	LockGuard lock(m_lock);
	return m_nickname;
}

uint32 Player::GetSkinIdentifier() const
{
	LockGuard lock(m_lock);
	return m_skinIdentifier;
}

RoomId Player::GetNowRoomId() const
{
	LockGuard lock(m_lock);
	return m_nowRoomId;
}

bool Player::IsInRoom() const
{
	LockGuard lock(m_lock);
	return m_nowRoomId != InvalidRoomId;
}

bool Player::SetNickname(const std::wstring& nickname)
{
	if (nickname.empty() || nickname.size() > MaxNicknameLength)
		return false;

	for (const wchar_t character : nickname)
	{
		if (std::iswcntrl(character) != 0)
			return false;
	}

	LockGuard lock(m_lock);
	m_nickname = nickname;
	return true;
}

void Player::ChangeSkin(uint32 skinIdentifier)
{
	LockGuard lock(m_lock);
	m_skinIdentifier = skinIdentifier;
}

PlayerRoomResult Player::EnterRoom(RoomId roomId)
{
	if (roomId == InvalidRoomId)
		return PlayerRoomResult::InvalidRoom;

	LockGuard lock(m_lock);
	if (m_nowRoomId != InvalidRoomId)
		return PlayerRoomResult::AlreadyInRoom;

	m_nowRoomId = roomId;
	return PlayerRoomResult::Success;
}

PlayerRoomResult Player::LeaveRoom(RoomId roomId)
{
	if (roomId == InvalidRoomId)
		return PlayerRoomResult::InvalidRoom;

	LockGuard lock(m_lock);
	if (m_nowRoomId == InvalidRoomId)
		return PlayerRoomResult::NotInRoom;

	if (m_nowRoomId != roomId)
		return PlayerRoomResult::RoomMismatch;

	m_nowRoomId = InvalidRoomId;
	return PlayerRoomResult::Success;
}
