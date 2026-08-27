#include "pch.h"

#ifdef _DEBUG

#include "RoomStressConsole.h"

#include "../Room.h"
#include "../RoomManager.h"
#include "../Utils/UUIDUtils.h"

#include <algorithm>
#include <sstream>

void RoomStressConsole::Start()
{
	std::thread(&RoomStressConsole::Run).detach();
}

bool RoomStressConsole::RunJoinStress(uint32 threadCount)
{
	threadCount = std::clamp<uint32>(threadCount, 2, 256);

	const std::shared_ptr<RoomManager> manager = RoomManager::GetInstance();
	const PlayerId hostPlayerId = UUIDUtils::FetchUUID();
	std::shared_ptr<Room> room = manager->CreateRoom(
		L"Join Stress",
		MaxRoomPlayerCount,
		false,
		L"",
		hostPlayerId);

	if (room == nullptr)
	{
		std::cout << "[STRESS JOIN] FAIL: room create" << std::endl;
		return false;
	}

	Atomic<uint32> successCount = 0;
	Atomic<uint32> fullCount = 0;
	Atomic<uint32> unexpectedCount = 0;
	std::vector<std::thread> workers;
	workers.reserve(threadCount);

	for (uint32 index = 0; index < threadCount; ++index)
	{
		workers.emplace_back([room, &successCount, &fullCount, &unexpectedCount]()
		{
			const Room::JoinResult result = room->Enter(UUIDUtils::FetchUUID(), L"");
			if (result == Room::JoinResult::Success)
				++successCount;
			else if (result == Room::JoinResult::RoomFull)
				++fullCount;
			else
				++unexpectedCount;
		});
	}

	for (std::thread& worker : workers)
		worker.join();

	const uint32 success = successCount.load();
	const uint32 full = fullCount.load();
	const uint32 unexpected = unexpectedCount.load();
	const uint32 nowPlayerCount = room->GetPlayerCount();
	const bool passed =
		nowPlayerCount == MaxRoomPlayerCount &&
		success == MaxRoomPlayerCount - 1 &&
		full == threadCount - success &&
		unexpected == 0;

	std::cout
		<< "[STRESS JOIN] " << (passed ? "PASS" : "FAIL")
		<< " threads=" << threadCount
		<< " success=" << success
		<< " full=" << full
		<< " unexpected=" << unexpected
		<< " now=" << nowPlayerCount
		<< " max=" << MaxRoomPlayerCount
		<< std::endl;

	for (const PlayerId playerId : room->GetPlayerIds())
		room->Leave(playerId);
	manager->RemoveRoomIfEmpty(room->GetRoomId());

	return passed;
}

bool RoomStressConsole::RunLifecycleStress(uint32 repeatCount)
{
	repeatCount = std::clamp<uint32>(repeatCount, 1, 10'000);

	const std::shared_ptr<RoomManager> manager = RoomManager::GetInstance();
	uint32 passedCount = 0;
	uint32 failedCount = 0;

	for (uint32 repeat = 0; repeat < repeatCount; ++repeat)
	{
		const PlayerId hostPlayerId = UUIDUtils::FetchUUID();
		std::shared_ptr<Room> room = manager->CreateRoom(
			L"Lifecycle Stress",
			2,
			false,
			L"",
			hostPlayerId);

		if (room == nullptr || room->Leave(hostPlayerId) != Room::LeaveResult::Success)
		{
			++failedCount;
			continue;
		}

		const RoomId roomId = room->GetRoomId();
		const PlayerId joinPlayerId = UUIDUtils::FetchUUID();
		Atomic<bool> start = false;
		Room::JoinResult joinResult = Room::JoinResult::InvalidPlayer;
		bool removeResult = false;

		std::thread joinWorker([&]()
		{
			while (start.load(std::memory_order_acquire) == false)
				std::this_thread::yield();

			joinResult = room->Enter(joinPlayerId, L"");
		});

		std::thread removeWorker([&]()
		{
			while (start.load(std::memory_order_acquire) == false)
				std::this_thread::yield();

			removeResult = manager->RemoveRoomIfEmpty(roomId);
		});

		start.store(true, std::memory_order_release);
		joinWorker.join();
		removeWorker.join();

		const bool joinWon =
			joinResult == Room::JoinResult::Success &&
			removeResult == false &&
			manager->FindRoom(roomId) == room;

		const bool removeWon =
			joinResult == Room::JoinResult::RoomClosing &&
			removeResult &&
			manager->FindRoom(roomId) == nullptr;

		if (joinWon || removeWon)
			++passedCount;
		else
			++failedCount;

		if (joinWon)
		{
			room->Leave(joinPlayerId);
			manager->RemoveRoomIfEmpty(roomId);
		}
	}

	const bool passed = failedCount == 0;
	std::cout
		<< "[STRESS LIFECYCLE] " << (passed ? "PASS" : "FAIL")
		<< " repeat=" << repeatCount
		<< " passed=" << passedCount
		<< " failed=" << failedCount
		<< std::endl;

	return passed;
}

void RoomStressConsole::Run()
{
	std::cout << std::endl << "[Room Stress Console Started]" << std::endl;
	PrintHelp();

	std::string commandLine;
	while (true)
	{
		std::cout << "room> ";
		if (!std::getline(std::cin, commandLine))
			break;

		if (ExecuteCommand(commandLine) == false)
			break;
	}

	std::cout << "[Room Stress Console Stopped]" << std::endl;
}

bool RoomStressConsole::ExecuteCommand(const std::string& commandLine)
{
	std::istringstream commandStream(commandLine);
	std::string command;
	commandStream >> command;

	if (command.empty())
		return true;

	if (command == "help")
	{
		PrintHelp();
		return true;
	}

	if (command == "rooms")
	{
		std::cout
			<< "[ROOMS] count="
			<< RoomManager::GetInstance()->GetRoomCount()
			<< std::endl;
		return true;
	}

	if (command == "stress_join")
	{
		uint32 threadCount = 32;
		commandStream >> threadCount;
		RunJoinStress(threadCount);
		return true;
	}

	if (command == "stress_lifecycle")
	{
		uint32 repeatCount = 1'000;
		commandStream >> repeatCount;
		RunLifecycleStress(repeatCount);
		return true;
	}

	if (command == "exit")
		return false;

	std::cout << "Unknown command: " << command << std::endl;
	PrintHelp();
	return true;
}

void RoomStressConsole::PrintHelp()
{
	std::cout
		<< "Commands" << std::endl
		<< "  help" << std::endl
		<< "  rooms" << std::endl
		<< "  stress_join [threads]" << std::endl
		<< "  stress_lifecycle [repeat]" << std::endl
		<< "  exit (console only)" << std::endl;
}

#endif
