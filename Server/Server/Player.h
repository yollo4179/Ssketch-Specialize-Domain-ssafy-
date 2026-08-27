#pragma once

#include "pch.h"
#include "RoomTypes.h"

class Player
{
public:
	static std::shared_ptr<Player> Create(PlayerId playerId);

	~Player();

	PlayerId GetPlayerId() const;
	RoomId GetNowRoomId() const;
	bool IsInRoom() const;

	PlayerRoomResult EnterRoom(RoomId roomId);
	PlayerRoomResult LeaveRoom(RoomId roomId);

private:
	explicit Player(PlayerId playerId);

	Player(const Player&) = delete;
	Player& operator=(const Player&) = delete;

	const PlayerId m_playerId = InvalidPlayerId;
	RoomId m_nowRoomId = InvalidRoomId;
	mutable Mutex m_lock;
};
