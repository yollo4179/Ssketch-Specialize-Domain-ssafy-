#pragma once
#include "Model/Room/Types/RoomTypes.h"
#include <memory>
class ClientSession;
class Room;

// Entry points run on the room queue; transport is delegated to HostAuthorityBroadcaster.
class HostAuthorityRoomLifecycle final
{
public:
    static void HandleAuthorityHostDeparture(
	ClientSession& sourceSession,
	const std::shared_ptr<Room>& room,
	PlayerId departingPlayerId);
    static bool HandleAuthorityHostStall(
	ClientSession& sourceSession,
	const std::shared_ptr<Room>& room,
	uint32 serverTick);
	static bool HandleWaitingRoomMigrationTimeout(
		ClientSession& sourceSession,
		const std::shared_ptr<Room>& room,
		uint32 serverTick);
    static bool ConfigureWaitingRoomAuthority(
	ClientSession& sourceSession,
	const std::shared_ptr<Room>& room,
	bool forceNewContext);
    static bool HandleMatchCompleted(
	ClientSession& sourceSession,
	const std::shared_ptr<Room>& room,
	const HostAuthorityEndedInfo& endedInfo
);
    static void SendMembershipDeparture(
	ClientSession& sourceSession,
	const std::shared_ptr<Room>& room,
	PlayerId departingPlayerId);
private:
    HostAuthorityRoomLifecycle() = delete;
};
