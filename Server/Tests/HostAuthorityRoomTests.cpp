#include "Model/Room/Room.h"
#include "Packets/HostAuthority/HostAuthorityPacket.h"
#include "Threading/JobQueue/JobQueue.h"

#include <array>
#include <cstring>
#include <cstdlib>
#include <iostream>
#include <span>

namespace
{
	void Require(bool condition, const char* message)
	{
		if (condition)
			return;
		std::cerr << "FAIL: " << message << '\n';
		std::exit(EXIT_FAILURE);
	}

	template <std::size_t Size>
	void RequireBytes(
		const BYTE* actual,
		const std::array<BYTE, Size>& expected,
		const char* message)
	{
		Require(std::memcmp(actual, expected.data(), Size) == 0, message);
	}

	void VerifyClientGoldenVectors()
	{
		HostAuthorityPacket::HostObjectSpawnPacket spawn{};
		spawn.Context = { 7, 8, 9 };
		spawn.Record.EntityIdentifier = static_cast<EntityId>(10);
		spawn.Record.PrefabDefinitionIdentifier = 11;
		spawn.Record.SpawnRevision = 12;
		spawn.Record.PositionX = 1.0f;
		spawn.Record.PositionY = 2.0f;
		spawn.Record.PositionZ = 3.0f;
		spawn.Record.RotationW = 1.0f;
		spawn.Record.OwnerEntityIdentifier = static_cast<EntityId>(13);
		constexpr std::array<BYTE, 56> SpawnBody{
			0x07,0x00,0x00,0x00,0x00,0x00,0x00,0x00,
			0x08,0x00,0x00,0x00,0x09,0x00,0x00,0x00,
			0x0A,0x00,0x0B,0x00,0x00,0x00,0x0C,0x00,0x00,0x00,
			0x00,0x00,0x80,0x3F,0x00,0x00,0x00,0x40,
			0x00,0x00,0x40,0x40,0x00,0x00,0x00,0x00,
			0x00,0x00,0x00,0x00,0x00,0x00,0x00,0x00,
			0x00,0x00,0x80,0x3F,0x0D,0x00
		};
		RequireBytes(
			reinterpret_cast<const BYTE*>(&spawn) + sizeof(TCPPacketHeader),
			SpawnBody,
			"client 7020 golden vector");

		HostAuthorityPacket::HostGameLifecyclePacket lifecycle{};
		lifecycle.Context = { 7, 8, 9 };
		lifecycle.Record.LifecycleRevision = 30;
		lifecycle.Record.Phase = HostAuthorityPacket::GamePhase::Playing;
		lifecycle.Record.EffectiveTick = 300;
		lifecycle.Record.RandomSeed = 0x11223344;
		constexpr std::array<BYTE, 29> LifecycleBody{
			0x07,0x00,0x00,0x00,0x00,0x00,0x00,0x00,
			0x08,0x00,0x00,0x00,0x09,0x00,0x00,0x00,
			0x1E,0x00,0x00,0x00,0x03,0x2C,0x01,0x00,0x00,
			0x44,0x33,0x22,0x11
		};
		RequireBytes(
			reinterpret_cast<const BYTE*>(&lifecycle) + sizeof(TCPPacketHeader),
			LifecycleBody,
			"client 7060 golden vector");
	}

	void VerifyBoundedJobQueue()
	{
		JobQueue queue;
		std::size_t accepted = 0;
		std::size_t executed = 0;
		bool overflowRejected = false;
		Require(queue.Push([&]()
		{
			for (std::size_t index = 0;
				index < JobQueue::MaximumPendingJobs;
				++index)
			{
				if (queue.Push([&executed]() { ++executed; }))
					++accepted;
			}
			overflowRejected = queue.Push([]() {}) == false;
		}), "job queue execution start");
		Require(accepted == JobQueue::MaximumPendingJobs,
			"bounded queue capacity");
		Require(executed == JobQueue::MaximumPendingJobs,
			"queued jobs executed");
		Require(overflowRejected, "bounded queue overflow rejection");
		queue.Shutdown();
		Require(queue.Push([]() {}) == false, "queue shutdown rejection");
	}
}

int main()
{
	VerifyClientGoldenVectors();
	VerifyBoundedJobQueue();
	constexpr RoomId RoomIdentifier = 42;
	constexpr PlayerId HostPlayerIdentifier = 100;
	constexpr PlayerId GuestPlayerIdentifier = 200;
	const auto room = Room::CreateRoom(
		RoomIdentifier,
		L"authoritytest",
		4,
		1,
		false,
		L"",
		HostPlayerIdentifier);
	Require(room != nullptr, "room creation");
	Require(
		room->Enter(GuestPlayerIdentifier, L"") == JoinRoomResult::Success,
		"guest enter");
	Require(room->SetReady(GuestPlayerIdentifier, true), "guest ready");

	const EntityId hostEntity = room->GetEntityId(HostPlayerIdentifier);
	const EntityId guestEntity = room->GetEntityId(GuestPlayerIdentifier);
	Require(hostEntity != InvalidEntityId && guestEntity != InvalidEntityId,
		"character entity allocation");

	HostAuthorityWorldContext context{};
	const PlayerId expectedPlayers[] = {
		HostPlayerIdentifier,
		GuestPlayerIdentifier
	};
	Require(room->StartHostAuthority(55, 77, expectedPlayers, context),
		"authority start");
	Require(context.RoomIdentifier == RoomIdentifier &&
		context.WorldEpoch != 0 && context.AuthorityEpoch != 0,
		"authority context");
	Require(room->ValidateHostAuthorityInput(
		context, GuestPlayerIdentifier, guestEntity),
		"guest input ownership");
	Require(room->ValidateHostAuthorityInput(
		context, HostPlayerIdentifier, hostEntity) == false,
		"host input must remain local");

	HostAuthorityWorldContext staleContext = context;
	++staleContext.AuthorityEpoch;
	Require(room->ValidateHostAuthoritySource(
		staleContext, HostPlayerIdentifier, true) == false,
		"stale authority epoch rejection");

	const EntityId snapshotEntities[] = { hostEntity, guestEntity };
	Require(room->AcceptHostSnapshot(
		context,
		HostPlayerIdentifier,
		1,
		10,
		0,
		1,
		std::span<const EntityId>(snapshotEntities)) ==
		HostAuthorityMutationResult::Accepted,
		"snapshot acceptance");
	Require(room->AcceptHostSnapshot(
		context,
		HostPlayerIdentifier,
		1,
		10,
		0,
		1,
		std::span<const EntityId>(snapshotEntities)) ==
		HostAuthorityMutationResult::Duplicate,
		"snapshot duplicate");
	Require(room->AcceptHostSnapshot(
		context,
		HostPlayerIdentifier,
		2,
		9,
		0,
		1,
		std::span<const EntityId>(snapshotEntities)) ==
		HostAuthorityMutationResult::Rejected,
		"stale snapshot");

	const EntityId dynamicEntity = static_cast<EntityId>(DynamicEntityIdBase);
	Require(room->AcceptHostObjectSpawn(
		context, HostPlayerIdentifier, dynamicEntity, hostEntity, 1, 11) ==
		HostAuthorityMutationResult::Accepted,
		"dynamic spawn");
	Require(room->AcceptHostObjectSpawn(
		context, HostPlayerIdentifier, dynamicEntity, hostEntity, 1, 11) ==
		HostAuthorityMutationResult::Duplicate,
		"spawn idempotency");
	Require(room->AcceptHostObjectSpawn(
		context, HostPlayerIdentifier, dynamicEntity, hostEntity, 1, 12) ==
		HostAuthorityMutationResult::Rejected,
		"spawn conflict");
	Require(room->AcceptHostObjectSpawn(
		context,
		HostPlayerIdentifier,
		static_cast<EntityId>(DynamicEntityIdBase - 1),
		hostEntity,
		1,
		13) == HostAuthorityMutationResult::Rejected,
		"reserved character range");

	Require(room->AcceptHostStateEffect(
		context, HostPlayerIdentifier, 1, dynamicEntity, hostEntity, 21) ==
		HostAuthorityMutationResult::Accepted,
		"effect apply");
	Require(room->AcceptHostStateEffectRemoval(
		context, HostPlayerIdentifier, 1, dynamicEntity, 22) ==
		HostAuthorityMutationResult::Accepted,
		"effect removal");
	Require(room->AcceptHostStateEffectRemoval(
		context, HostPlayerIdentifier, 1, dynamicEntity, 22) ==
		HostAuthorityMutationResult::Duplicate,
		"effect removal idempotency");

	bool started = false;
	uint32 randomSeed = 0;
	Require(room->AcceptHostSimulationReady(
		context, HostPlayerIdentifier, 54, started, randomSeed) == false,
		"content hash mismatch");
	Require(room->AcceptHostSimulationReady(
		context, HostPlayerIdentifier, 55, started, randomSeed) && !started,
		"host ready barrier");
	Require(room->AcceptHostSimulationReady(
		context, GuestPlayerIdentifier, 55, started, randomSeed) &&
		started && randomSeed == 77,
		"all-player ready barrier");
	Require(room->AcceptHostSimulationReady(
		context, GuestPlayerIdentifier, 55, started, randomSeed) && !started,
		"ready duplicate");

	const uint64 ingress1 = room->NextHostAuthorityIngressOrder(
		context, GuestPlayerIdentifier);
	const uint64 ingress2 = room->NextHostAuthorityIngressOrder(
		context, GuestPlayerIdentifier);
	Require(ingress1 != 0 && ingress2 == ingress1 + 1, "ingress ordering");

	HostAuthorityEndedInfo ended{};
	Require(room->EndHostAuthority(GuestPlayerIdentifier, ended) == false,
		"non-host cannot end authority");
	Require(room->EndHostAuthority(HostPlayerIdentifier, ended),
		"host authority end");
	Require(room->GetState() == RoomState::Finished &&
		room->IsHostAuthorityActive() == false,
		"finished state");
	Require(room->ValidateHostAuthoritySource(
		context, HostPlayerIdentifier, true) == false,
		"ended epoch fencing");

	const auto stalledRoom = Room::CreateRoom(
		43, L"stalltest", 1, 1, false, L"", HostPlayerIdentifier);
	Require(stalledRoom != nullptr, "stall room creation");
	const PlayerId stalledPlayers[] = { HostPlayerIdentifier };
	HostAuthorityWorldContext stalledContext{};
	Require(stalledRoom->StartHostAuthority(
		55, 77, stalledPlayers, stalledContext), "stall authority start");
	Require(stalledRoom->AcceptHostSimulationReady(
		stalledContext,
		HostPlayerIdentifier,
		55,
		started,
		randomSeed) && started,
		"stall simulation ready");
	const uint32 now = GetTickCount();
	HostAuthorityEndedInfo stalledEnd{};
	Require(stalledRoom->EndHostAuthorityIfStalled(
		now + 9'000, 10'000, stalledEnd) == false,
		"stall grace period");
	Require(stalledRoom->EndHostAuthorityIfStalled(
		now + 11'000, 10'000, stalledEnd),
		"host snapshot stall termination");

	std::cout << "PASS: host authority room state" << '\n';
	return EXIT_SUCCESS;
}
