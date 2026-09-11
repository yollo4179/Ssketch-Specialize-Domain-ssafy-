#pragma once

#include "pch.h"

#include <condition_variable>
#include <mutex>

#include "Types.h"
#include "Model/Room/Types/RoomTypes.h"


class ClientTestContext
{
private:
	enum class Result
	{
		Pending,
		Success,
		Failed
	};

public:

	/*-----------------------------
			Connect
	-----------------------------*/

	void SetConnectResult(
		bool success,
		PlayerId playerId)
	{
		{
			std::lock_guard<std::mutex> lock(_mutex);

			_connectResult =
				success
				? Result::Success
				: Result::Failed;

			_playerId = playerId;
		}

		_conditionVariable.notify_all();
	}

	bool WaitConnect()
	{
		std::unique_lock<std::mutex> lock(_mutex);

		_conditionVariable.wait(
			lock,
			[this]()
			{
				return
					_connectResult != Result::Pending ||
					_disconnected;
			});

		return
			_connectResult == Result::Success;
	}


	/*-----------------------------
			Room Create
	-----------------------------*/

	void SetRoomCreateResult(
		bool success,
		RoomId roomId)
	{
		{
			std::lock_guard<std::mutex> lock(_mutex);

			_roomCreateResult =
				success
				? Result::Success
				: Result::Failed;

			_roomId =
				success
				? roomId
				: InvalidRoomId;
		}

		_conditionVariable.notify_all();
	}

	bool WaitRoomCreate()
	{
		std::unique_lock<std::mutex> lock(_mutex);

		_conditionVariable.wait(
			lock,
			[this]()
			{
				return
					_roomCreateResult != Result::Pending ||
					_disconnected;
			});

		return
			_roomCreateResult == Result::Success;
	}


	/*-----------------------------
			Room Join
	-----------------------------*/

	void SetRoomJoinResult(
		bool success,
		RoomId roomId)
	{
		{
			std::lock_guard<std::mutex> lock(_mutex);

			_roomJoinResult =
				success
				? Result::Success
				: Result::Failed;

			_roomId =
				success
				? roomId
				: InvalidRoomId;
		}

		_conditionVariable.notify_all();
	}

	bool WaitRoomJoin()
	{
		std::unique_lock<std::mutex> lock(_mutex);

		_conditionVariable.wait(
			lock,
			[this]()
			{
				return
					_roomJoinResult != Result::Pending ||
					_disconnected;
			});

		return
			_roomJoinResult == Result::Success;
	}


	/*-----------------------------
			Room List
	-----------------------------*/

	void SetRoomListResult(bool success)
	{
		{
			std::lock_guard<std::mutex> lock(_mutex);

			_roomListResult =
				success
				? Result::Success
				: Result::Failed;
		}

		_conditionVariable.notify_all();
	}

	bool WaitRoomList()
	{
		std::unique_lock<std::mutex> lock(_mutex);

		_conditionVariable.wait(
			lock,
			[this]()
			{
				return
					_roomListResult != Result::Pending ||
					_disconnected;
			});

		return
			_roomListResult == Result::Success;
	}

	/*-----------------------------
		Room Find By Code
-----------------------------*/

	void SetRoomFindByCodeResult(
		bool success,
		RoomId roomId)
	{
		{
			std::lock_guard<std::mutex> lock(_mutex);

			_roomFindByCodeResult =
				success
				? Result::Success
				: Result::Failed;

			_roomId =
				success
				? roomId
				: InvalidRoomId;
		}

		_conditionVariable.notify_all();
	}

	bool WaitRoomFindByCode()
	{
		std::unique_lock<std::mutex> lock(_mutex);

		_conditionVariable.wait(
			lock,
			[this]()
			{
				return
					_roomFindByCodeResult != Result::Pending ||
					_disconnected;
			});

		return
			_roomFindByCodeResult == Result::Success;
	}
	/*-----------------------------
			Disconnected
	-----------------------------*/

	void SetDisconnected()
	{
		{
			std::lock_guard<std::mutex> lock(_mutex);

			_disconnected = true;
		}

		_conditionVariable.notify_all();
	}


	/*-----------------------------
			Getter
	-----------------------------*/

	PlayerId GetPlayerId() const
	{
		std::lock_guard<std::mutex> lock(_mutex);

		return _playerId;
	}

	RoomId GetRoomId() const
	{
		std::lock_guard<std::mutex> lock(_mutex);

		return _roomId;
	}


private:
	mutable std::mutex _mutex;

	std::condition_variable _conditionVariable;

	Result _connectResult = Result::Pending;
	Result _roomCreateResult = Result::Pending;

	// 추가
	Result _roomJoinResult = Result::Pending;

	Result _roomListResult = Result::Pending;

	bool _disconnected = false;

	PlayerId _playerId = InvalidPlayerId;
	RoomId _roomId = InvalidRoomId;
	Result _roomFindByCodeResult = Result::Pending;
};
