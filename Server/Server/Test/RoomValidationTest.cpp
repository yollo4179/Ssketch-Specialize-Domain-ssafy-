#include "../pch.h"
#include "../Player.h"
#include "../Room.h"
#include "../RoomManager.h"
#include "../Utils/UUIDUtils.h"
#include "RoomStressConsole.h"

#include <algorithm>

int main()
{
#ifdef _DEBUG
	using Result = Room::SettingResult;

	if (Room::ValidateRoomTitle(L"English Room") != Result::Success)
		return 1;
	if (Room::ValidateRoomTitle(std::wstring(20, L'A')) != Result::Success)
		return 2;
	if (Room::ValidateRoomTitle(std::wstring(21, L'A')) != Result::RoomTitleTooLong)
		return 3;
	if (Room::ValidateRoomTitle(L"") != Result::EmptyRoomTitle)
		return 4;
	if (Room::ValidateRoomTitle(L"Room1") != Result::InvalidRoomTitleCharacter)
		return 5;
	if (Room::ValidateRoomTitle(L"한글방") != Result::InvalidRoomTitleCharacter)
		return 6;

	if (Room::ValidatePassword(L"Password123!") != Result::Success)
		return 7;
	if (Room::ValidatePassword(std::wstring(20, L'A')) != Result::Success)
		return 8;
	if (Room::ValidatePassword(std::wstring(21, L'A')) != Result::PasswordTooLong)
		return 9;
	if (Room::ValidatePassword(L"") != Result::PasswordRequired)
		return 10;
	if (Room::ValidatePassword(L"Has Space") != Result::InvalidPasswordCharacter)
		return 11;
	if (Room::ValidatePassword(L"비밀번호") != Result::InvalidPasswordCharacter)
		return 12;

	const uint64 firstUuid = UUIDUtils::FetchUUID();
	const uint64 secondUuid = UUIDUtils::FetchUUID();
	if (firstUuid == 0 || secondUuid == 0 || secondUuid == firstUuid)
		return 13;

	std::shared_ptr<Room> room = Room::CreateRoom(1, L"Private Room", 2, true, L"Password1!", 100);
	if (room == nullptr || room->GetRoomId() != 1 || room->GetPlayerCount() != 1)
		return 14;
	if (room->GetHostPlayerId() != 100 || room->Contains(100) == false)
		return 15;
	if (room->ChangeRoomTitle(L"Room1") != Result::InvalidRoomTitleCharacter ||
		room->GetRoomTitle() != L"Private Room")
	{
		return 16;
	}
	if (room->ChangeRoomTitle(L"Changed Room") != Result::Success ||
		room->GetRoomTitle() != L"Changed Room")
	{
		return 17;
	}
	if (room->ChangePassword(L"Changed Password") != Result::InvalidPasswordCharacter)
		return 18;
	if (room->ChangePassword(L"Changed1!") != Result::Success)
		return 19;
	if (room->Enter(200, L"WrongPassword") != Room::JoinResult::PasswordMismatch)
		return 20;
	if (room->Enter(200, L"Changed1!") != Room::JoinResult::Success)
		return 21;
	if (room->Enter(300, L"Changed1!") != Room::JoinResult::RoomFull)
		return 22;
	if (room->Leave(100) != Room::LeaveResult::Success || room->GetHostPlayerId() != 200)
		return 23;
	if (room->Leave(200) != Room::LeaveResult::Success || room->IsEmpty() == false)
		return 24;

	std::shared_ptr<RoomManager> manager = RoomManager::GetInstance();
	if (FAILED(manager->Initialize()))
		return 25;

	const uint64 uuidBeforeInvalidCreate = UUIDUtils::FetchUUID();
	if (manager->CreateRoom(L"Invalid1", 2, false, L"", 400) != nullptr)
		return 43;
	const uint64 uuidAfterInvalidCreate = UUIDUtils::FetchUUID();
	if (uuidAfterInvalidCreate != uuidBeforeInvalidCreate + 1)
		return 44;

	std::shared_ptr<Room> managedRoom = manager->CreateRoom(L"Managed Room", 2, false, L"", 400);
	if (managedRoom == nullptr || manager->GetRoomCount() != 1)
		return 26;
	if (managedRoom.use_count() != 2)
		return 27;

	std::weak_ptr<Room> managedRoomObserver = managedRoom;
	if (FAILED(manager->OnDestroy()) || manager->GetRoomCount() != 0)
		return 28;
	if (managedRoom.use_count() != 1 || managedRoomObserver.expired())
		return 29;

	managedRoom.reset();
	if (managedRoomObserver.expired() == false)
		return 30;

	manager.reset();
	RoomManager::DestroyInstance();

	constexpr uint32 ThreadCount = 8;
	constexpr uint32 IdCountPerThread = 1'000;
	std::vector<uint64> concurrentUuids(ThreadCount * IdCountPerThread);
	std::vector<std::thread> workers;
	workers.reserve(ThreadCount);

	for (uint32 threadIndex = 0; threadIndex < ThreadCount; ++threadIndex)
	{
		workers.emplace_back([threadIndex, &concurrentUuids]()
		{
			const uint32 beginIndex = threadIndex * IdCountPerThread;
			const uint32 endIndex = beginIndex + IdCountPerThread;

			for (uint32 index = beginIndex; index < endIndex; ++index)
				concurrentUuids[index] = UUIDUtils::FetchUUID();
		});
	}

	for (std::thread& worker : workers)
		worker.join();

	std::sort(concurrentUuids.begin(), concurrentUuids.end());
	if (concurrentUuids.front() == 0 ||
		std::adjacent_find(concurrentUuids.begin(), concurrentUuids.end()) != concurrentUuids.end())
	{
		return 31;
	}

	if (Room::CreateRoom(2, L"Invalid Room", 0, false, L"", 500) != nullptr)
		return 32;
	if (Room::CreateRoom(3, L"Invalid Room", MaxRoomPlayerCount + 1, false, L"", 500) != nullptr)
		return 33;

	if (Player::Create(InvalidPlayerId) != nullptr)
		return 34;

	std::shared_ptr<Player> player = Player::Create(600);
	if (player == nullptr || player->IsInRoom() || player->GetNowRoomId() != InvalidRoomId)
		return 35;
	if (player->EnterRoom(10) != PlayerRoomResult::Success || player->GetNowRoomId() != 10)
		return 36;
	if (player->EnterRoom(11) != PlayerRoomResult::AlreadyInRoom)
		return 37;
	if (player->LeaveRoom(11) != PlayerRoomResult::RoomMismatch || player->GetNowRoomId() != 10)
		return 38;
	if (player->LeaveRoom(10) != PlayerRoomResult::Success || player->IsInRoom())
		return 39;

	manager = RoomManager::GetInstance();
	manager->Initialize();
	std::shared_ptr<Room> closingRoom = manager->CreateRoom(L"Closing Room", 2, false, L"", 700);
	if (closingRoom == nullptr || closingRoom->Leave(700) != Room::LeaveResult::Success)
		return 40;

	const RoomId closingRoomId = closingRoom->GetRoomId();
	if (manager->RemoveRoomIfEmpty(closingRoomId) == false || manager->FindRoom(closingRoomId) != nullptr)
		return 41;
	if (closingRoom->Enter(701, L"") != Room::JoinResult::RoomClosing)
		return 42;

	manager.reset();
	RoomManager::DestroyInstance();

	if (RoomStressConsole::RunJoinStress(64) == false)
		return 45;
	if (RoomStressConsole::RunLifecycleStress(1'000) == false)
		return 46;
	if (RoomManager::GetInstance()->GetRoomCount() != 0)
		return 47;

	RoomManager::DestroyInstance();
#endif

	return 0;
}
