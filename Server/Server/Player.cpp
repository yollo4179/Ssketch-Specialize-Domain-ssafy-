#include "pch.h"

#include "Player.h"

std::shared_ptr<Player> Player::Create(PlayerId playerId)
{
	if (playerId == InvalidPlayerId)
		return nullptr;

	return std::shared_ptr<Player>(new Player(playerId));
}

Player::Player(PlayerId playerId)
	: m_playerId(playerId)
{
}

Player::~Player() = default;

PlayerId Player::GetPlayerId() const
{
	return m_playerId;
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
