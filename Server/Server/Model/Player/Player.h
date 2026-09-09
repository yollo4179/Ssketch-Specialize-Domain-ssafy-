#pragma once

#include "pch.h"
#include "Model/Room/Types/RoomTypes.h"

class PlayerManager;

class Player
{
public:
	static constexpr uint32 MaxNicknameLength = 20;

	static std::shared_ptr<Player> Create(PlayerId playerId);

	~Player();

	PlayerId GetPlayerId() const;
	std::wstring GetNickname() const;
	uint32 GetSkinIdentifier() const;
	RoomId GetNowRoomId() const;
	bool IsInRoom() const;

	bool SetNickname(const std::wstring& nickname);
	void ChangeSkin(uint32 skinIdentifier);

	PlayerRoomResult EnterRoom(RoomId roomId);
	PlayerRoomResult LeaveRoom(RoomId roomId);

private:
	friend class PlayerManager;

	explicit Player(PlayerId playerId);

	Player(const Player&) = delete;
	Player& operator=(const Player&) = delete;

private:
	const PlayerId m_playerId = InvalidPlayerId;

	std::wstring m_nickname;
	uint32 m_skinIdentifier = 0;

	RoomId m_nowRoomId = InvalidRoomId;

	mutable Mutex m_lock;
};
