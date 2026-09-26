#include <future>
#include <stdexcept>
#include "pch.h"
#include "Model/Room/Room.h"
#include "Threading/Scheduler/Scheduler.h"

using namespace std::chrono_literals;

void Check(bool condition, const char* message)
{
    if (!condition) throw std::runtime_error(message);
}

template<class F> void InRoom(const std::shared_ptr<Room>& room, F function)
{
    auto result = std::make_shared<std::promise<void>>();
    auto ready = result->get_future();
    Check(room->PushControlJob([result, function]() {
        try { function(); result->set_value(); }
        catch (...) { result->set_exception(std::current_exception()); }
    }), "room rejected test command");
    Check(ready.wait_for(5s) == std::future_status::ready, "room command timed out");
    ready.get();
}

std::shared_ptr<Room> Create(Scheduler& scheduler)
{
    auto room = Room::CreateRoom(1, 123456, L"regression", 6, 3, false, L"", 1, scheduler);
    Check(room != nullptr, "room creation failed");
    return room;
}

class RecordingEvents final : public IGameLoopEventSink
{
public:
    std::weak_ptr<Room> Owner;
    std::vector<GameLoopEvent> Events;
    std::function<void(const GameLoopEvent&)> AfterPublished;

    void Publish(const GameLoopEvent& event) override
    {
        // A synchronous state read would deadlock if Publish held the service mutex.
        if (const auto room = Owner.lock())
            (void)room->GetGameLoopState();
        Events.push_back(event);
        if (AfterPublished) AfterPublished(event);
    }
};

void Start(const std::shared_ptr<Room>& room, std::shared_ptr<IGameLoopEventSink> events = {})
{
    InRoom(room, [&]() {
        const auto ids = room->GetPlayerIds();
        for (auto id : ids) if (id != 1) room->SetReady(id, true);
        HostAuthorityWorldContext context{};
        Check(room->StartHostAuthority({.ContentHash = 42, .RandomSeed = 1,
            .ExpectedPlayerIds = ids, .Context = context}), "authority start failed");
        bool started = false;
        uint32 seed = 0;
        for (auto id : ids)
            Check(room->AcceptHostSimulationReady({.Context = context, .PlayerIdentifier = id,
                .ContentHash = 42, .SimulationStarted = started, .RandomSeed = seed}), "ready failed");
        Check(started, "simulation did not start");
        room->SetState(RoomState::Playing);
        room->StartGameLoop(events);
        Check(room->IsGameLoopRunning(), "game loop did not start");
    });
}

void QueueCapacityAndFifo()
{
    JobQueue queue;
    std::promise<void> entered, release;
    auto released = release.get_future().share();
    std::thread worker([&]() { queue.Push([&]() { entered.set_value(); released.wait(); }); });
    entered.get_future().wait();
    int executed = 0;
    bool ordered = true;
    for (size_t i = 0; i < JobQueue::MaximumPendingJobs; ++i)
        Check(queue.Push([&, i]() { ordered &= executed++ == static_cast<int>(i); }), "ordinary capacity wrong");
    const bool rejected = !queue.Push([]() {});
    bool cleanup = false;
    const bool accepted = queue.PushControl([&]() { cleanup = true; ordered &= executed == 1024; });
    release.set_value();
    worker.join();
    Check(rejected && accepted && cleanup && ordered, "control work lost or reordered at capacity");
    queue.Shutdown();
    Check(!queue.PushControl([]() {}), "shutdown accepted control work");
}

void WaitingRoomGuestMembershipPreservesAuthorityTimeline()
{
    Scheduler scheduler;
    auto room = Create(scheduler);
    InRoom(room, [&]() {
        const auto initialPlayers = room->GetPlayerIds();
        HostAuthorityWorldContext initialContext{};
        Check(room->ConfigureWaitingRoomAuthority({
            .ContentHash = 42,
            .RandomSeed = 1,
            .ExpectedPlayerIds = initialPlayers,
            .ForceNewContext = false,
            .Context = initialContext
        }), "initial waiting authority failed");

        const EntityId hostEntity = room->GetEntityId(1);
        const std::vector<EntityId> initialActors{hostEntity};
        Check(room->AcceptHostSnapshot({
            .Context = initialContext,
            .HostPlayerId = 1,
            .SnapshotId = 10,
            .HostTick = 240,
            .PartIndex = 0,
            .PartCount = 1,
            .CharacterEntityIds = initialActors
        }) == HostAuthorityMutationResult::Accepted,
            "initial waiting snapshot failed");

        Check(room->Enter(2, L"") == JoinRoomResult::Success,
            "waiting guest join failed");
        const auto expandedPlayers = room->GetPlayerIds();
        HostAuthorityWorldContext retainedContext{};
        Check(room->ConfigureWaitingRoomAuthority({
            .ContentHash = 42,
            .RandomSeed = 1,
            .ExpectedPlayerIds = expandedPlayers,
            .ForceNewContext = false,
            .Context = retainedContext
        }), "waiting authority membership update failed");

        Check(retainedContext == initialContext,
            "waiting join replaced authority context");
        Check(room->GetHostAuthorityLatestHostTick() == 240,
            "waiting join reset host tick");

        const EntityId guestEntity = room->GetEntityId(2);
        Check(room->ValidateHostAuthorityInput({
            .Context = retainedContext,
            .PlayerIdentifier = 2,
            .ActorEntityIdentifier = guestEntity
        }), "new waiting guest was not added to authority validation");

        const std::vector<EntityId> expandedActors{hostEntity, guestEntity};
        Check(room->AcceptHostSnapshot({
            .Context = retainedContext,
            .HostPlayerId = 1,
            .SnapshotId = 11,
            .HostTick = 241,
            .PartIndex = 0,
            .PartCount = 1,
            .CharacterEntityIds = expandedActors
        }) == HostAuthorityMutationResult::Accepted,
            "waiting authority rejected snapshot after guest join");

        Check(room->Leave(2) == LeaveRoomResult::Success,
            "waiting guest leave failed");
        const auto reducedPlayers = room->GetPlayerIds();
        HostAuthorityWorldContext departureContext{};
        Check(room->ConfigureWaitingRoomAuthority({
            .ContentHash = 42,
            .RandomSeed = 1,
            .ExpectedPlayerIds = reducedPlayers,
            .ForceNewContext = false,
            .Context = departureContext
        }), "waiting authority departure update failed");

        Check(departureContext == initialContext,
            "waiting guest leave replaced authority context");
        Check(room->GetHostAuthorityLatestHostTick() == 241,
            "waiting guest leave reset host tick");
        Check(room->ValidateHostAuthorityInput({
            .Context = departureContext,
            .PlayerIdentifier = 2,
            .ActorEntityIdentifier = guestEntity
        }) == false, "departed waiting guest remained authority-valid");

        const std::vector<EntityId> reducedActors{hostEntity};
        Check(room->AcceptHostSnapshot({
            .Context = departureContext,
            .HostPlayerId = 1,
            .SnapshotId = 12,
            .HostTick = 242,
            .PartIndex = 0,
            .PartCount = 1,
            .CharacterEntityIds = reducedActors
        }) == HostAuthorityMutationResult::Accepted,
            "waiting authority rejected snapshot after guest leave");

        Check(room->Enter(3, L"") == JoinRoomResult::Success,
            "replacement waiting guest join failed");
        const auto replacementPlayers = room->GetPlayerIds();
        HostAuthorityWorldContext replacementContext{};
        Check(room->ConfigureWaitingRoomAuthority({
            .ContentHash = 42,
            .RandomSeed = 1,
            .ExpectedPlayerIds = replacementPlayers,
            .ForceNewContext = false,
            .Context = replacementContext
        }), "replacement waiting authority update failed");
        Check(replacementContext == initialContext,
            "replacement guest join changed authority context");

		const EntityId replacementEntity = room->GetEntityId(3);
		const std::vector<EntityId> migrationActors{hostEntity, replacementEntity};
		const std::vector<HostAuthorityCharacterMigrationSeed> migrationSeeds{
			{hostEntity, 1.0f, 2.0f, 3.0f, 15.0f},
			{replacementEntity, 10.0f, 20.0f, 30.0f, 120.0f}
		};
		Check(room->AcceptHostSnapshot({
			.Context = replacementContext,
			.HostPlayerId = 1,
			.SnapshotId = 13,
			.HostTick = 243,
			.PartIndex = 0,
			.PartCount = 1,
			.CharacterEntityIds = migrationActors,
			.CharacterSeeds = migrationSeeds
		}) == HostAuthorityMutationResult::Accepted,
			"waiting authority rejected complete migration snapshot");

		const std::vector<EntityId> incompleteActors{hostEntity};
		const std::vector<HostAuthorityCharacterMigrationSeed> incompleteSeeds{
			{hostEntity, 999.0f, 999.0f, 999.0f, 300.0f}
		};
		Check(room->AcceptHostSnapshot({
			.Context = replacementContext,
			.HostPlayerId = 1,
			.SnapshotId = 14,
			.HostTick = 244,
			.PartIndex = 0,
			.PartCount = 2,
			.CharacterEntityIds = incompleteActors,
			.CharacterSeeds = incompleteSeeds
		}) == HostAuthorityMutationResult::Accepted,
			"waiting authority rejected partial newer snapshot");

        Check(room->Leave(1) == LeaveRoomResult::Success,
            "waiting host leave failed");
        const auto migratedPlayers = room->GetPlayerIds();
        HostAuthorityWorldContext migratedContext{};
        Check(room->ConfigureWaitingRoomAuthority({
            .ContentHash = 42,
            .RandomSeed = 1,
            .ExpectedPlayerIds = migratedPlayers,
            .ForceNewContext = false,
            .Context = migratedContext
        }), "waiting host migration failed");
        Check(migratedContext != initialContext,
            "waiting host change reused previous authority context");
        Check(room->GetHostAuthorityLatestHostTick() == 0,
            "waiting host change retained previous host tick");

		HostAuthorityMigrationInfo migration{};
		Check(room->TryGetHostAuthorityMigrationInfo(migration),
			"waiting host change did not enter migration barrier");
		Check(migration.Context == migratedContext &&
			migration.HostPlayerIdentifier == 3 &&
			migration.MigrationIdentifier != 0,
			"migration identity did not match the new host context");
		Check(migration.CharacterSeeds.size() == 1 &&
			migration.CharacterSeeds[0].EntityIdentifier == replacementEntity &&
			migration.CharacterSeeds[0].PositionX == 10.0f &&
			migration.CharacterSeeds[0].VisualYaw == 120.0f,
			"migration did not retain the remaining player's confirmed state");
		Check(room->ValidateHostAuthorityInput({
			.Context = migratedContext,
			.PlayerIdentifier = 3,
			.ActorEntityIdentifier = replacementEntity
		}) == false, "migration barrier allowed input before restore");

		bool migrationStarted = false;
		uint32 migrationSeed = 0;
		Check(room->AcceptHostMigrationReady({
			.Context = migratedContext,
			.MigrationIdentifier = migration.MigrationIdentifier + 1,
			.PlayerIdentifier = 3,
			.Disposition = HostAuthorityMigrationRestoreDisposition::SeedApplied,
			.SimulationStarted = migrationStarted,
			.RandomSeed = migrationSeed
		}) == false, "wrong migration id passed restore barrier");
		Check(room->AcceptHostMigrationReady({
			.Context = migratedContext,
			.MigrationIdentifier = migration.MigrationIdentifier,
			.PlayerIdentifier = 3,
			.Disposition = HostAuthorityMigrationRestoreDisposition::SpawnFallback,
			.SimulationStarted = migrationStarted,
			.RandomSeed = migrationSeed
		}) == false, "seed migration accepted spawn fallback acknowledgement");
		Check(room->AcceptHostMigrationReady({
			.Context = migratedContext,
			.MigrationIdentifier = migration.MigrationIdentifier,
			.PlayerIdentifier = 3,
			.Disposition = HostAuthorityMigrationRestoreDisposition::SeedApplied,
			.SimulationStarted = migrationStarted,
			.RandomSeed = migrationSeed
		}), "valid migration restore acknowledgement failed");
		Check(migrationStarted && migrationSeed == 1,
			"valid migration restore did not release simulation");
		Check(room->ValidateHostAuthorityInput({
			.Context = migratedContext,
			.PlayerIdentifier = 3,
			.ActorEntityIdentifier = replacementEntity
		}), "restored host input remained blocked");
    });
}

void WaitingRoomHostMigrationUsesExplicitSpawnFallbackWithoutSeed()
{
	Scheduler scheduler;
	auto room = Create(scheduler);
	InRoom(room, [&]() {
		Check(room->Enter(2, L"") == JoinRoomResult::Success,
			"fallback guest join failed");
		HostAuthorityWorldContext initial{};
		const auto initialPlayers = room->GetPlayerIds();
		Check(room->ConfigureWaitingRoomAuthority({
			.ContentHash = 42,
			.RandomSeed = 7,
			.ExpectedPlayerIds = initialPlayers,
			.Context = initial
		}), "fallback initial authority failed");

		Check(room->Leave(1) == LeaveRoomResult::Success,
			"fallback host leave failed");
		HostAuthorityWorldContext migrated{};
		const auto remainingPlayers = room->GetPlayerIds();
		Check(room->ConfigureWaitingRoomAuthority({
			.ContentHash = 42,
			.RandomSeed = 7,
			.ExpectedPlayerIds = remainingPlayers,
			.Context = migrated
		}), "fallback migration configure failed");

		HostAuthorityMigrationInfo migration{};
		Check(room->TryGetHostAuthorityMigrationInfo(migration) &&
			migration.CharacterSeeds.empty(),
			"missing complete snapshot was not represented as seedless migration");
		bool started = false;
		uint32 seed = 0;
		Check(room->AcceptHostMigrationReady({
			.Context = migrated,
			.MigrationIdentifier = migration.MigrationIdentifier,
			.PlayerIdentifier = 2,
			.Disposition = HostAuthorityMigrationRestoreDisposition::SeedApplied,
			.SimulationStarted = started,
			.RandomSeed = seed
		}) == false, "seedless migration accepted seed-applied acknowledgement");
		Check(room->AcceptHostMigrationReady({
			.Context = migrated,
			.MigrationIdentifier = migration.MigrationIdentifier,
			.PlayerIdentifier = 2,
			.Disposition = HostAuthorityMigrationRestoreDisposition::SpawnFallback,
			.SimulationStarted = started,
			.RandomSeed = seed
		}), "explicit spawn fallback acknowledgement failed");
		Check(started && seed == 7, "spawn fallback did not release simulation");
	});
}

void WaitingRoomMigrationSeedSurvivesImmediateSecondHostDeparture()
{
	Scheduler scheduler;
	auto room = Create(scheduler);
	InRoom(room, [&]() {
		Check(room->Enter(2, L"") == JoinRoomResult::Success,
			"second migration first guest join failed");
		Check(room->Enter(3, L"") == JoinRoomResult::Success,
			"second migration second guest join failed");
		const auto players = room->GetPlayerIds();
		HostAuthorityWorldContext initial{};
		Check(room->ConfigureWaitingRoomAuthority({
			.ContentHash = 42,
			.RandomSeed = 5,
			.ExpectedPlayerIds = players,
			.Context = initial
		}), "second migration initial authority failed");

		const EntityId entity1 = room->GetEntityId(1);
		const EntityId entity2 = room->GetEntityId(2);
		const EntityId entity3 = room->GetEntityId(3);
		const std::vector<EntityId> actors{entity1, entity2, entity3};
		const std::vector<HostAuthorityCharacterMigrationSeed> seeds{
			{entity1, 1.0f, 0.0f, 0.0f, 10.0f},
			{entity2, 2.0f, 0.0f, 0.0f, 20.0f},
			{entity3, 3.0f, 0.0f, 0.0f, 30.0f}
		};
		Check(room->AcceptHostSnapshot({
			.Context = initial,
			.HostPlayerId = 1,
			.SnapshotId = 1,
			.HostTick = 10,
			.PartIndex = 0,
			.PartCount = 1,
			.CharacterEntityIds = actors,
			.CharacterSeeds = seeds
		}) == HostAuthorityMutationResult::Accepted,
			"second migration complete snapshot failed");

		Check(room->Leave(1) == LeaveRoomResult::Success,
			"first host departure failed");
		HostAuthorityWorldContext firstMigrationContext{};
		const auto afterFirstDeparture = room->GetPlayerIds();
		Check(room->ConfigureWaitingRoomAuthority({
			.ContentHash = 42,
			.RandomSeed = 5,
			.ExpectedPlayerIds = afterFirstDeparture,
			.Context = firstMigrationContext
		}), "first migration configure failed");
		HostAuthorityMigrationInfo firstMigration{};
		Check(room->TryGetHostAuthorityMigrationInfo(firstMigration) &&
			firstMigration.HostPlayerIdentifier == 2 &&
			firstMigration.CharacterSeeds.size() == 2,
			"first migration seed was incomplete");
		bool started = false;
		uint32 randomSeed = 0;
		Check(room->AcceptHostMigrationReady({
			.Context = firstMigrationContext,
			.MigrationIdentifier = firstMigration.MigrationIdentifier,
			.PlayerIdentifier = 2,
			.Disposition = HostAuthorityMigrationRestoreDisposition::SeedApplied,
			.SimulationStarted = started,
			.RandomSeed = randomSeed
		}), "first migration ready failed");

		// 새 호스트가 새 snapshot을 하나도 만들기 전에 바로 나갑니다.
		Check(room->Leave(2) == LeaveRoomResult::Success,
			"second host departure failed");
		HostAuthorityWorldContext secondMigrationContext{};
		const auto afterSecondDeparture = room->GetPlayerIds();
		Check(room->ConfigureWaitingRoomAuthority({
			.ContentHash = 42,
			.RandomSeed = 5,
			.ExpectedPlayerIds = afterSecondDeparture,
			.Context = secondMigrationContext
		}), "second migration configure failed");
		HostAuthorityMigrationInfo secondMigration{};
		Check(room->TryGetHostAuthorityMigrationInfo(secondMigration) &&
			secondMigration.HostPlayerIdentifier == 3 &&
			secondMigration.CharacterSeeds.size() == 1 &&
			secondMigration.CharacterSeeds[0].EntityIdentifier == entity3 &&
			secondMigration.CharacterSeeds[0].PositionX == 3.0f,
			"applied seed was discarded before the next complete snapshot");
	});
}

void WaitingRoomMigrationTimeoutNeverAssumesRestoreCompletion()
{
	Scheduler scheduler;
	auto room = Create(scheduler);
	InRoom(room, [&]() {
		Check(room->Enter(2, L"") == JoinRoomResult::Success,
			"timeout guest join failed");
		HostAuthorityWorldContext initial{};
		const auto initialPlayers = room->GetPlayerIds();
		Check(room->ConfigureWaitingRoomAuthority({
			.ContentHash = 42,
			.RandomSeed = 1,
			.ExpectedPlayerIds = initialPlayers,
			.Context = initial
		}), "timeout initial authority failed");
		Check(room->Leave(1) == LeaveRoomResult::Success,
			"timeout host leave failed");

		HostAuthorityWorldContext migrated{};
		const auto remaining = room->GetPlayerIds();
		Check(room->ConfigureWaitingRoomAuthority({
			.ContentHash = 42,
			.RandomSeed = 1,
			.ExpectedPlayerIds = remaining,
			.Context = migrated
		}), "timeout migration configure failed");
		HostAuthorityMigrationInfo migration{};
		Check(room->TryGetHostAuthorityMigrationInfo(migration),
			"timeout migration barrier missing");

		HostAuthorityEndedInfo ended{};
		Check(room->EndHostAuthorityMigrationIfTimedOut({
			.ServerTick = GetTickCount(),
			.TimeoutMilliseconds = 10'000,
			.EndedInfo = ended
		}) == false, "migration timed out before its deadline");
		Check(room->EndHostAuthorityMigrationIfTimedOut({
			.ServerTick = GetTickCount() + 10'001,
			.TimeoutMilliseconds = 10'000,
			.EndedInfo = ended
		}), "migration without restore acknowledgement did not time out");
		Check(ended.Context == migrated &&
			room->IsHostAuthorityActive() == false &&
			room->GetState() == RoomState::Waiting,
			"migration timeout assumed restore completion or left a partial authority");
	});
}

void MatchTerminationAndRestart()
{
    Scheduler scheduler;
    auto room = Create(scheduler);
    Check(!room->CanDraw(1, 1), "waiting room accepted drawing");
    Check(!room->SetGameLoopTotalRound(259), "round count truncated before validation");
    Start(room);
    auto firstId = room->GetGameLoopState().GameLoopId;
    InRoom(room, [&]() {
        Check(room->CanDraw(1, 1), "daytime owner cannot draw");
        Check(!room->CanDraw(1, 99), "unknown drawing target accepted");
        Check(room->AppendDrawChunk(1, 1, 1, 0, true, true, 0, 1, {{1, 2}}), "draw append failed");
        HostAuthorityEndedInfo ended{};
        Check(!room->EndHostAuthority(99, ended, GameLoopEndReason::HostLeft), "non-host ended match");
        Check(room->IsGameLoopRunning(), "invalid end stopped loop");
        Check(room->EndHostAuthority(1, ended, GameLoopEndReason::HostLeft), "host departure failed");
        Check(!room->IsGameLoopRunning() && !room->IsHostAuthorityActive(), "match partially stopped");
        Check(room->GetState() == RoomState::Waiting && !room->CanDraw(1, 1), "room not reset");
        Check(!room->EndHostAuthority(1, ended), "duplicate termination applied twice");
    });
    Start(room);
    Check(room->GetGameLoopState().GameLoopId != firstId, "restart reused loop generation");
    InRoom(room, [&]() {
        HostAuthorityEndedInfo ended{};
        Check(room->CompleteMatch(ended), "normal completion failed");
        Check(room->GetState() == RoomState::Waiting && !room->IsGameLoopRunning(), "normal completion partial");
    });
    Start(room);
    InRoom(room, [&]() {
        HostAuthorityEndedInfo ended{};
        Check(room->EndHostAuthorityIfStalled({.ServerTick = GetTickCount() + 10001,
            .TimeoutMilliseconds = 10000, .EndedInfo = ended}), "host stall not detected");
        Check(!room->IsGameLoopRunning() && room->GetState() == RoomState::Waiting, "stall left running loop");
    });
}

void ObjectStateAcrossMatchRestart()
{
    Scheduler scheduler;
    auto room = Create(scheduler);
    Start(room);
    InRoom(room, [&]() {
        const auto first = room->GetHostAuthorityContext();
        const auto actor = room->GetEntityId(1);
        const auto object = static_cast<EntityId>(1028);
        EntityId resolvedActor = InvalidEntityId;
        uint64 ingress = 0;
        const auto interact = [&](HostAuthorityWorldContext context) {
            return room->AcceptObjectInteractionRequest({.Context = context,
                .PlayerIdentifier = 1, .RequestIdentifier = 123, .Fingerprint = 456,
                .ActorEntityIdentifier = resolvedActor, .IngressOrder = ingress});
        };
        const auto spawn = [&](HostAuthorityWorldContext context) {
            return room->AcceptHostObjectSpawn({.Context = context, .HostPlayerId = 1,
                .EntityIdentifier = object, .Revision = 1, .Fingerprint = 789});
        };
        HostAuthorityObjectStateCommitRequest commit{.Context = first,
            .HostPlayerIdentifier = 1, .ActorEntityIdentifier = actor,
            .RequestIdentifier = 123, .CommittedSequence = 12,
            .ObjectEntityIdentifier = object, .ObjectRevision = 8, .Fingerprint = 111};
        Check(spawn(first) == HostAuthorityMutationResult::Accepted, "first object spawn failed");
        Check(interact(first) == HostAuthorityMutationResult::Accepted, "first interaction failed");
        Check(room->AcceptHostObjectStateCommit(commit) == HostAuthorityMutationResult::Accepted,
            "first object commit failed");
        HostAuthorityEndedInfo ended{};
        Check(room->CompleteMatch(ended), "completion failed");
        const auto ids = room->GetPlayerIds();
        HostAuthorityWorldContext waiting{}, second{};
        Check(room->ConfigureWaitingRoomAuthority({.ContentHash = 42,
            .ExpectedPlayerIds = ids, .Context = waiting}), "waiting authority failed");
        Check(room->AcceptHostObjectStateCommit(commit) == HostAuthorityMutationResult::Rejected,
            "waiting room accepted previous match commit");
        Check(spawn(waiting) == HostAuthorityMutationResult::Accepted, "waiting spawn failed");
        Check(interact(waiting) == HostAuthorityMutationResult::Accepted, "waiting interaction failed");
        commit.Context = waiting;
        Check(room->AcceptHostObjectStateCommit(commit) == HostAuthorityMutationResult::Accepted,
            "waiting commit failed");
        Check(room->StartHostAuthority({.ContentHash = 42,
            .ExpectedPlayerIds = ids, .Context = second}), "second authority failed");
        Check(second != first && second != waiting, "restart reused world context");
        Check(room->AcceptHostObjectStateCommit(commit) == HostAuthorityMutationResult::Rejected,
            "new match accepted waiting world commit");
        commit.Context = second;
        commit.CommittedSequence = 1;
        commit.ObjectRevision = 1;
        commit.Fingerprint = 222;
        Check(room->AcceptHostObjectStateCommit(commit) == HostAuthorityMutationResult::Rejected,
            "new match retained previous object registration");
        Check(spawn(second) == HostAuthorityMutationResult::Accepted, "second spawn retained old mirror");
        Check(room->AcceptHostObjectStateCommit(commit) == HostAuthorityMutationResult::Rejected,
            "new match retained previous interaction");
        Check(interact(second) == HostAuthorityMutationResult::Accepted, "second interaction retained old request");
        Check(ingress == 1 && resolvedActor == actor, "ingress or actor incorrect after restart");
        Check(room->AcceptHostObjectStateCommit(commit) == HostAuthorityMutationResult::Accepted,
            "new match retained old revision or sequence");
        Check(room->AcceptHostObjectStateCommit(commit) == HostAuthorityMutationResult::Duplicate,
            "identical retry not idempotent");
        commit.Fingerprint = 333;
        Check(room->AcceptHostObjectStateCommit(commit) == HostAuthorityMutationResult::Rejected,
            "conflicting revision accepted");
        commit.ObjectRevision = 2;
        Check(room->AcceptHostObjectStateCommit(commit) == HostAuthorityMutationResult::Accepted,
            "newer revision rejected");
        commit.ObjectRevision = 1;
        Check(room->AcceptHostObjectStateCommit(commit) == HostAuthorityMutationResult::Rejected,
            "stale revision accepted");
    });
}

void TimerQueueAndStaleGeneration()
{
    Scheduler scheduler;
    auto room = Create(scheduler);
    Start(room);
    scheduler.Start();
    std::promise<void> entered, release;
    auto released = release.get_future().share();
    std::thread worker([&]() { (void)room->PushControlJob([&]() { entered.set_value(); released.wait(); }); });
    entered.get_future().wait();
    const auto oldState = room->GetGameLoopState();
    // Restart is queued before the old timer expires, but both execute after it expires.
    bool restarted = false;
    Check(room->PushControlJob([&]() {
        HostAuthorityEndedInfo ended{};
        restarted = room->CompleteMatch(ended);
        // Start directly here: this callback already owns the room queue.
        auto ids = room->GetPlayerIds();
        HostAuthorityWorldContext context{};
        restarted &= room->StartHostAuthority({.ContentHash=42, .ExpectedPlayerIds=ids, .Context=context});
        room->SetState(RoomState::Playing);
        room->StartGameLoop();
    }), "restart enqueue failed");
    for (size_t i = 0; i < JobQueue::MaximumPendingJobs; ++i)
        (void)room->PushJob([]() {});
    // A scheduler sentinel confirms the phase timer has already attempted its dispatch.
    std::promise<void> timerDispatched;
    scheduler.ScheduleAfter(10200ms, [&]() { timerDispatched.set_value(); });
    const bool timerRan = timerDispatched.get_future().wait_for(15s) == std::future_status::ready;
    const bool stayedSerialized = room->GetGameLoopState().Status == GameLoopStatus::Running &&
        room->GetGameLoopState().Revision == oldState.Revision;
    release.set_value();
    worker.join();
    Check(timerRan && stayedSerialized, "scheduler mutated room outside its queue");
    Check(restarted, "queued restart failed");
    Check(room->GetGameLoopState().GameLoopId != oldState.GameLoopId &&
        room->GetGameLoopState().Status == GameLoopStatus::Running, "old timer advanced new match");
    scheduler.Stop();
}

void TransitionPermissionsAndDuplicateReady()
{
    Scheduler scheduler;
    auto room = Create(scheduler);
    Check(room->Enter(2, L"") == JoinRoomResult::Success, "guest join failed");
    Check(room->Enter(3, L"") == JoinRoomResult::Success, "second guest join failed");
    auto events = std::make_shared<RecordingEvents>();
    events->Owner = room;
    Start(room, events);
    scheduler.Start();
    std::promise<void> entered, release;
    auto released = release.get_future().share();
    std::thread worker([&]() { (void)room->PushControlJob([&]() { entered.set_value(); released.wait(); }); });
    entered.get_future().wait();
    for (size_t i = 0; i < JobQueue::MaximumPendingJobs; ++i)
        Check(room->PushJob([]() {}), "could not fill room input queue");
    std::promise<void> phaseExpired;
    scheduler.ScheduleAfter(10200ms, [&]() { phaseExpired.set_value(); });
    const bool timerRan = phaseExpired.get_future().wait_for(15s) == std::future_status::ready;
    release.set_value();
    worker.join();
    Check(timerRan, "phase did not expire");
    InRoom(room, [&]() {
        const auto state = room->GetGameLoopState();
        Check(state.Status == GameLoopStatus::Transition, "phase end missing");
        Check(events->Events.size() == 5 && std::holds_alternative<GamePhaseEnded>(events->Events[3]) &&
            std::holds_alternative<GamePhaseTransitionStarted>(events->Events[4]), "transition event order changed");
        const auto& transition = std::get<GamePhaseTransitionStarted>(events->Events[4]);
        Check(transition.State.Revision == state.Revision && transition.TransitionId == 1 &&
            transition.NextPhase == GameLoopPhase::Night, "transition payload changed");
        Check(!room->CanDraw(1, 1) && !room->CanUndo(1, 1) && !room->CanClear(1, 1), "transition accepted input");
        Check(!room->AppendDrawChunk(1, 1, 1, 0, true, true, 0, 1, {{1, 2}}), "model bypassed phase gate");
        Check(room->AcceptGameLoopTransitionReady(2, state.GameLoopId, 1, state.Revision, true), "guest ready failed");
        Check(room->Leave(2) == LeaveRoomResult::Success, "ready guest leave failed");
        Check(room->AcceptGameLoopTransitionReady(1, state.GameLoopId, 1, state.Revision, true), "ready failed");
        Check(room->GetGameLoopState().Status == GameLoopStatus::Transition, "departed guest counted as ready");
        Check(room->AcceptGameLoopTransitionReady(3, state.GameLoopId, 1, state.Revision, true), "remaining guest ready failed");
        Check(!room->AcceptGameLoopTransitionReady(1, state.GameLoopId, 1, state.Revision, true), "duplicate advanced twice");
        Check(room->GetGameLoopState().Phase == GameLoopPhase::Night && room->CanDraw(1, 1), "next phase not committed");
        Check(events->Events.size() == 11, "duplicate ready emitted an extra event");
        Check(std::get<GamePhaseTransitionReady>(events->Events[6]).ReadyPlayerCount == 1 &&
            std::get<GamePhaseTransitionReady>(events->Events[7]).ReadyPlayerCount == 2,
            "ready event contains departed players");
        Check(std::holds_alternative<ArtworkOwnershipPublished>(events->Events[8]),
            "night artwork initialization not published");
        Check(std::get<GamePhaseStarted>(events->Events[9]).State.Phase == GameLoopPhase::Night,
            "phase start event missing after ready barrier");
        const auto& grants = std::get<NightItemsGranted>(events->Events[10]).Grants;
        const auto stored = room->GetNightItemGrants();
        Check(grants.size() == 2 && stored.size() == 2, "night must grant once to remaining players");
        for (size_t i = 0; i < grants.size(); ++i) {
            Check(grants[i].PlayerIdentifier == (i == 0 ? 1 : 3), "departed player received item");
            Check(grants[i].GameLoopId == state.GameLoopId && grants[i].Round == 1 &&
                grants[i].ItemDefinitionId >= 1 && grants[i].ItemDefinitionId <= 11,
                "invalid grant identity or range");
            Check(stored[i].ItemDefinitionId == grants[i].ItemDefinitionId &&
                stored[i].PlayerIdentifier == grants[i].PlayerIdentifier, "published grant differs from stored decision");
        }
    });
    scheduler.Stop();
}

void DestroyRoomsWithTimers()
{
    Scheduler scheduler;
    scheduler.Start();
    for (int i = 0; i < 100; ++i)
    {
        auto room = Create(scheduler);
        Start(room);
        const std::weak_ptr<Room> weak = room;
        room.reset();
        Check(weak.expired(), "timer retained deleted room");
    }
    auto room = Create(scheduler);
    const std::weak_ptr<Room> weak = room;
    // Last outside owner can disappear while a queued job is executing.
    Check(room->PushJob([&room]() { room.reset(); }), "last-owner job rejected");
    Check(weak.expired(), "queue owner leaked");
    scheduler.Stop();
}

void EventSinkOrderSnapshotsAndLifetime()
{
    Scheduler scheduler;
    auto room = Create(scheduler);
    auto events = std::make_shared<RecordingEvents>();
    events->Owner = room;
    Start(room, events);
    Check(events->Events.size() == 3 && std::holds_alternative<GameLoopStarted>(events->Events[0]) &&
        std::holds_alternative<GameRoundStarted>(events->Events[1]) &&
        std::holds_alternative<GamePhaseStarted>(events->Events[2]), "start event order changed");
    const auto initial = std::get<GameLoopStarted>(events->Events[0]).State;
    auto replacement = std::make_shared<RecordingEvents>();
    InRoom(room, [&]() {
        room->StartGameLoop(replacement); // Duplicate start must not steal this match's sink.
        HostAuthorityEndedInfo ended{};
        Check(room->EndHostAuthority(1, ended, GameLoopEndReason::HostLeft), "event test termination failed");
        Check(!room->EndHostAuthority(1, ended), "duplicate termination succeeded");
    });
    Check(replacement->Events.empty() && events->Events.size() == 4, "sink replaced or end duplicated");
    const auto& ended = std::get<GameLoopEnded>(events->Events.back());
    Check(ended.Reason == GameLoopEndReason::HostLeft && ended.State.Status == GameLoopStatus::Finished,
        "end event payload changed");
    Check(std::get<GameLoopStarted>(events->Events[0]).State.Status == GameLoopStatus::Running &&
        initial.Revision < ended.State.Revision, "events alias mutable state");
    Start(room, replacement);
    Check(events->Events.size() == 4 && replacement->Events.size() == 3, "restart kept previous sink");
    const std::weak_ptr<Room> weakRoom = room;
    room.reset();
    Check(weakRoom.expired() && replacement->Events.size() == 3, "sink owns room or destructor broadcasts");
}

// AI 는 평가자 한 명으로 평균에 들어갑니다. 점수는 0.5점 단위(10 = 5점)입니다.
void EvaluationWithAiJudge(const std::vector<PlayerId>& players,
    const std::vector<ArtworkSnapshot>& artworks)
{
    EvaluationService evaluation;
    evaluation.StartGame(players);
    Check(!evaluation.SubmitAiScores(1, 1, {{2, 6}}), "AI score accepted before round start");
    evaluation.StartRound(1, 1, artworks);

    // 사람: 그림 2 에 5점, 3점(사람 평균 4.0) / 그림 1 에 5점.
    Check(evaluation.Submit(1, 1, 1, {{2, 5, ""}}), "human evaluation 1 failed");
    Check(evaluation.Submit(2, 1, 1, {{2, 3, ""}}), "human evaluation 2 failed");
    Check(evaluation.Submit(3, 1, 1, {{1, 5, ""}}), "human evaluation 3 failed");

    // 잘못된 AI 묶음은 통째로 거부하고 아무것도 남기지 않습니다. 멀쩡한 항목은 그림 3 에
    // 두고, 끝에서 그림 3 에 AI 점수가 없는지로 "일부만 반영되지 않았음"을 확인합니다.
    Check(!evaluation.SubmitAiScores(1, 1, {{3, 6}, {99, 6}}), "AI score for unknown artwork accepted");
    Check(!evaluation.SubmitAiScores(1, 1, {{3, 6}, {2, 11}}), "AI score above 5 points accepted");
    Check(!evaluation.SubmitAiScores(1, 1, {{3, 6}, {3, 8}}), "duplicate AI artwork accepted");
    Check(!evaluation.SubmitAiScores(1, 2, {{3, 6}}), "AI score for another round accepted");
    Check(!evaluation.SubmitAiScores(1, 1, {}), "empty AI batch accepted");

    // 같은 그림이 다시 오면 나중 것이 이깁니다. 그림 4 는 사람 평가 없이 AI 만 있습니다.
    Check(evaluation.SubmitAiScores(1, 1, {{2, 10}, {4, 5}}), "AI scores rejected");
    Check(evaluation.SubmitAiScores(1, 1, {{2, 2}}), "AI rescore rejected");

    const auto result = evaluation.FinalizeRound();
    Check(!evaluation.SubmitAiScores(1, 1, {{2, 10}}), "AI score accepted after finalize");

    for (const auto& artwork : result.ArtworkResults)
    {
        switch (artwork.ArtworkIdentifier)
        {
        case 1: // 사람 5점, AI 없음 -> 사람 평균만
            Check(!artwork.HasAiScore && artwork.AverageScore == 5.0f, "missing AI changed human average");
            break;
        case 2: // (5 + 3 + AI 1.0) / 3 = 3.0. AI 를 빼면 4.0, AI 를 두 번 세면 2.5 입니다.
            Check(artwork.HasAiScore && artwork.AiScore == 1.0f && artwork.EvaluationCount == 2 &&
                artwork.AverageScore == 3.0f, "AI not counted as one evaluator");
            break;
        case 3: // 아무도 평가하지 않음. 거부된 묶음의 AI 점수도 남지 않아야 합니다.
            Check(!artwork.HasAiScore && artwork.AverageScore == 0.0f,
                "rejected AI batch was partially applied or unevaluated artwork scored");
            break;
        case 4: // AI 2.5 점만
            Check(artwork.HasAiScore && artwork.EvaluationCount == 0 && artwork.AverageScore == 2.5f,
                "AI-only artwork not averaged");
            break;
        default:
            Check(false, "unexpected artwork in AI result");
        }
    }

    for (const auto& player : result.TotalPlayerScores)
    {
        const float expected = player.PlayerIdentifier == 1 ? 5.0f
            : player.PlayerIdentifier == 2 ? 3.0f : player.PlayerIdentifier == 4 ? 2.5f : 0.0f;
        Check(player.TotalScore == expected, "AI-inclusive average not credited to owner");
    }

    const auto best = evaluation.GetBestArtwork();
    Check(best && best->Artwork.ArtworkIdentifier == 1, "best artwork ignored AI-inclusive averages");
}

void EvaluateUntouchedAndEmptyArtworks()
{
    DrawingState drawings;
    const std::vector<PlayerId> players{1, 2, 3, 4};
    // Player 1 never sends a drawing packet. Player 2 draws, player 3 clears,
    // and player 4 has only an unfinished stroke.
    Check(drawings.AppendChunk(2, 2, 1, 0, true, true, 0, 1, {{1, 2}}), "draw failed");
    Check(drawings.AppendChunk(3, 3, 1, 0, true, true, 0, 1, {{1, 2}}), "erasable draw failed");
    Check(drawings.ClearBoard(3), "clear failed");
    Check(drawings.ChangeArtworkOwner(3, 2), "blank artwork owner change failed");
    Check(drawings.AppendChunk(4, 4, 1, 0, true, false, 0, 1, {{1, 2}}), "unfinished draw failed");
    const auto artworks = drawings.CreateArtworkSnapshots(players);
    Check(artworks.size() == 4, "empty or untouched artwork omitted");
    for (const auto& artwork : artworks)
    {
        Check(artwork.Strokes.size() == (artwork.ArtworkIdentifier == 2 ? 1 : 0),
            "snapshot included unfinished strokes or lost finished drawing");
        if (artwork.ArtworkIdentifier == 3)
            Check(artwork.CurrentOwnerPlayerIdentifier == 2, "blank artwork lost ownership");
    }
    EvaluationService evaluation;
    evaluation.StartGame(players);
    evaluation.StartRound(1, 1, artworks);
    Check(evaluation.Submit(2, 1, 1, {{2, 6, "drawn"}}), "initial evaluation failed");
    Check(evaluation.Submit(2, 1, 1, {{2, 7, "updated"}, {1, 10, "untouched"},
        {3, 8, "erased"}, {4, 9, "unfinished"}}), "mixed evaluation rejected");
    Check(!evaluation.Submit(2, 1, 1, {{99, 10, "unknown"}}), "unknown artwork accepted");
    const auto result = evaluation.FinalizeRound();
    Check(result.ArtworkResults.size() == 4, "result lost blank artwork");
    for (const auto& artwork : result.ArtworkResults)
    {
        const float expected = artwork.ArtworkIdentifier == 1 ? 10.0f
            : static_cast<float>(artwork.ArtworkIdentifier + 5);
        Check(artwork.EvaluationCount == 1 && artwork.AverageScore == expected,
            "mixed submission score not reflected");
    }
    for (const auto& player : result.TotalPlayerScores)
    {
        const float expected = player.PlayerIdentifier == 1 ? 10.0f
            : player.PlayerIdentifier == 2 ? 15.0f : player.PlayerIdentifier == 4 ? 9.0f : 0.0f;
        Check(player.TotalScore == expected, "blank artwork score credited incorrectly");
    }
    const auto best = evaluation.GetBestArtwork();
    Check(best && best->Artwork.ArtworkIdentifier == 1 && best->Artwork.Strokes.empty(),
        "untouched artwork cannot win evaluation");

    EvaluationWithAiJudge(players, artworks);

    // Exercise the room wiring too: no drawing packets from either participant.
    Scheduler scheduler;
    auto room = Create(scheduler);
    Check(room->Enter(2, L"") == JoinRoomResult::Success, "guest join failed");
    Start(room);
    InRoom(room, [&]() {
        room->StartEvaluationRound(room->GetGameLoopState().GameLoopId, 1);
        Check(room->FinalizeEvaluationRound().ArtworkResults.size() == 2,
            "room did not register untouched participant artworks");
    });
}

void MatchRankingAndDeathmatch()
{
    EvaluationService scores;
    const std::vector<PlayerId> players{1, 2, 3, 4, 5, 6};
    const auto artworks = DrawingState{}.CreateArtworkSnapshots(players);
    scores.StartGame(players);
    Check(scores.SealMatchRanking().Status == MatchRankingStatus::None, "unfinalized match ranked");
    scores.StartRound(9, 1, artworks);
    Check(scores.Submit(1, 9, 1, {{1,10,""},{2,10,""},{3,10,""},{4,5,""},{5,5,""},{6,2,""}}),
        "ranking scores failed");
    scores.FinalizeRound();
    auto ranking = scores.SealMatchRanking();
    Check(ranking.Status == MatchRankingStatus::AwaitingDeathmatch &&
        ranking.DeathmatchPlayers == std::vector<PlayerId>({1,2,3}), "wrong top tie group");
    Check(ranking.Entries[3].Rank == 4 && ranking.Entries[4].Rank == 4 && ranking.Entries[5].Rank == 6,
        "lower competition ranks incorrect");
    Check(!scores.CompleteDeathmatch(9, {3,2,1}), "early result accepted");
    Check(!scores.BeginDeathmatch(8) && scores.BeginDeathmatch(9), "deathmatch generation ignored");
    Check(!scores.CompleteDeathmatch(8, {3,2,1}), "stale result accepted");
    Check(!scores.CompleteDeathmatch(9, {3,2}), "missing participant accepted");
    Check(!scores.CompleteDeathmatch(9, {3,3,1}), "duplicate participant accepted");
    Check(!scores.CompleteDeathmatch(9, {3,2,4}), "lower ranked player accepted");
    Check(scores.CompleteDeathmatch(9, {3,1,2}), "valid finishing order rejected");
    ranking = scores.GetMatchRanking();
    Check(ranking.Status == MatchRankingStatus::Final && ranking.Entries[0].PlayerIdentifier == 3 &&
        ranking.Entries[1].PlayerIdentifier == 1 && ranking.Entries[2].PlayerIdentifier == 2,
        "finishing order not applied");
    for (size_t i = 0; i < 3; ++i)
        Check(ranking.Entries[i].Rank == i + 1 && ranking.Entries[i].TotalScore == 10,
            "deathmatch altered scores or missed ranks");
    Check(ranking.Entries[3].Rank == 4 && ranking.Entries[4].Rank == 4,
        "deathmatch changed lower ties");
    Check(!scores.CompleteDeathmatch(9, {1,2,3}), "final result overwritten");
    scores.StartGame(players);
    Check(scores.GetMatchRanking().Status == MatchRankingStatus::None, "restart retained standings");
    scores.StartRound(10, 1, artworks);
    Check(scores.Submit(1, 10, 1, {{1,10,""},{2,5,""},{3,5,""}}), "unique winner scores failed");
    scores.FinalizeRound();
    ranking = scores.SealMatchRanking();
    Check(ranking.Status == MatchRankingStatus::Final && ranking.DeathmatchPlayers.empty() &&
        ranking.Entries[0].PlayerIdentifier == 1 && ranking.Entries[1].Rank == 2 &&
        ranking.Entries[2].Rank == 2, "lower tie incorrectly triggered deathmatch");
    scores.Reset();
    Check(scores.GetMatchRanking().Status == MatchRankingStatus::None, "abort retained standings");
}

void DeathmatchLifecycle()
{
    Scheduler scheduler;
    auto room = Create(scheduler);
    Check(room->Enter(2, L"") == JoinRoomResult::Success, "guest join failed");
    auto events = std::make_shared<RecordingEvents>();
    events->Owner = room;
    std::promise<void> finished;
    auto done = finished.get_future();
    const std::weak_ptr<Room> weak = room;
    events->AfterPublished = [weak, &finished](const GameLoopEvent& event) {
        const auto room = weak.lock();
        if (const auto* transition = std::get_if<GamePhaseTransitionStarted>(&event))
        {
            const auto copy = *transition;
            room->PushControlJob([room, copy]() {
                for (auto player : room->GetPlayerIds())
                    room->AcceptGameLoopTransitionReady(player, copy.State.GameLoopId,
                        copy.TransitionId, copy.State.Revision, true);
            });
        }
        if (const auto* phase = std::get_if<GamePhaseStarted>(&event);
            phase && phase->State.Phase == GameLoopPhase::Deathmatch)
        {
            const auto loop = phase->State.GameLoopId;
            room->PushControlJob([room, loop, &finished]() {
                try {
                    Check(room->IsHostAuthorityActive() && room->IsGameLoopRunning(),
                        "authority ended before deathmatch");
                    Check(!room->SubmitDeathmatchResult(2, loop, {2,1}), "non-host submitted result");
                    Check(!room->SubmitDeathmatchResult(1, loop + 1, {2,1}), "stale loop accepted");
                    Check(!room->SubmitDeathmatchResult(1, loop, {1,1}), "duplicate result roster accepted");
                    Check(room->SubmitDeathmatchResult(1, loop, {2,1}), "host finishing order failed");
                    Check(!room->SubmitDeathmatchResult(1, loop, {1,2}), "completed result replay accepted");
                    Check(!room->IsGameLoopRunning() && room->GetState() == RoomState::Waiting,
                        "deathmatch did not terminate match");
                    finished.set_value();
                } catch (...) { finished.set_exception(std::current_exception()); }
            });
        }
    };
    scheduler.Start();
    Start(room, events);
    const auto ready = done.wait_for(190s);
    scheduler.Stop();
    Check(ready == std::future_status::ready, "deathmatch lifecycle timed out");
    done.get();
    size_t lastEvaluation = 0, pending = 0, active = 0, final = 0, end = 0;
    for (size_t i = 0; i < events->Events.size(); ++i)
    {
        const auto& event = events->Events[i];
        if (std::holds_alternative<EvaluationRoundFinalized>(event)) lastEvaluation = i;
        if (const auto* rank = std::get_if<MatchRankingPublished>(&event))
        {
            if (rank->Result.Status == MatchRankingStatus::AwaitingDeathmatch) pending = i;
            if (rank->Result.Status == MatchRankingStatus::Deathmatch) active = i;
            if (rank->Result.Status == MatchRankingStatus::Final) {
                final = i;
                Check(rank->Result.Entries[0].PlayerIdentifier == 2, "wrong final winner");
            }
        }
        if (std::holds_alternative<GameLoopEnded>(event)) end = i;
    }
    Check(lastEvaluation < pending && pending < active && active < final && final < end,
        "evaluation/deathmatch/final ranking/end event ordering incorrect");
}

void PaintingTheftLifecycle()
{
    Scheduler scheduler;
    auto room = Create(scheduler);
    Check(room->Enter(2, L"") == JoinRoomResult::Success, "B join failed");
    Check(room->Enter(3, L"") == JoinRoomResult::Success, "C join failed");
    auto events = std::make_shared<RecordingEvents>();
    events->Owner = room;
    std::promise<void> night, dawn;
    auto nightReady = night.get_future();
    auto dawnReady = dawn.get_future();
    const std::weak_ptr<Room> weak = room;
    events->AfterPublished = [weak, &night, &dawn](const GameLoopEvent& event) {
        const auto owner = weak.lock();
        if (const auto* transition = std::get_if<GamePhaseTransitionStarted>(&event)) {
            const auto copy = *transition;
            (void)owner->PushControlJob([owner, copy]() {
                for (auto player : owner->GetPlayerIds())
                    owner->AcceptGameLoopTransitionReady(player, copy.State.GameLoopId,
                        copy.TransitionId, copy.State.Revision, true);
            });
        }
        if (const auto* phase = std::get_if<GamePhaseStarted>(&event)) {
            if (phase->State.Phase == GameLoopPhase::Night) night.set_value();
            if (phase->State.Phase == GameLoopPhase::Dawn) dawn.set_value();
        }
    };
    scheduler.Start();
    Start(room, events);
    Check(nightReady.wait_for(20s) == std::future_status::ready, "night not reached");
    InRoom(room, [&]() {
        const auto loop = room->GetGameLoopState();
        const auto context = room->GetHostAuthorityContext();
        const auto artB = static_cast<EntityId>(1124);
        const auto artA = static_cast<EntityId>(1125);
        for (const auto pair : {std::pair{artB, PlayerId{2}}, std::pair{artA, PlayerId{1}}})
            Check(room->AcceptHostObjectSpawn({.Context=context, .HostPlayerId=1,
                .EntityIdentifier=pair.first, .OwnerEntityIdentifier=room->GetEntityId(pair.second),
                .Revision=1, .Fingerprint=123, .IsPainting=true}) == HostAuthorityMutationResult::Accepted,
                "painting spawn failed");
        auto commit = [&](EntityId object, PlayerId player, bool carried, uint32 revision, uint64 id) {
            EntityId actor = InvalidEntityId;
            uint64 ingress = 0;
            Check(room->AcceptObjectInteractionRequest({.Context=context, .PlayerIdentifier=player,
                .RequestIdentifier=id, .Fingerprint=id, .ActorEntityIdentifier=actor, .IngressOrder=ingress})
                == HostAuthorityMutationResult::Accepted, "interaction registration failed");
            return room->AcceptHostObjectStateCommit({.Context=context, .HostPlayerIdentifier=1,
                .ActorEntityIdentifier=actor, .RequestIdentifier=id, .CommittedSequence=static_cast<uint32>(id),
                .ObjectEntityIdentifier=object, .ObjectRevision=revision, .Fingerprint=id,
                .IsPainting=true, .IsCarried=carried});
        };
        auto stateOf = [&](ArtworkId id) {
            for (const auto state : room->GetArtworkOwnershipStates())
                if (state.ArtworkIdentifier == id) return state;
            throw std::runtime_error("missing artwork state");
        };
        Check(stateOf(2).CurrentOwner == 2 && stateOf(2).Carrier == 0, "initial house incorrect");
        Check(commit(artB, 1, true, 2, 100) == HostAuthorityMutationResult::Accepted, "A cannot carry B");
        Check(stateOf(2).OriginalOwner == 2 && stateOf(2).CurrentOwner == 2 && stateOf(2).Carrier == 1,
            "pickup changed ownership");
        Check(commit(artA, 1, true, 2, 101) == HostAuthorityMutationResult::Rejected, "two paintings carried");
        Check(commit(artB, 3, true, 3, 102) == HostAuthorityMutationResult::Rejected, "two carriers accepted");
        Check(!room->AcceptArtworkHouseEntry(2, context, loop.GameLoopId, 1, artB, 3, 1), "guest changed owner");
        Check(!room->AcceptArtworkHouseEntry(1, context, loop.GameLoopId, 2, artB, 3, 1), "stale round accepted");
        Check(!room->AcceptArtworkHouseEntry(1, context, loop.GameLoopId, 1, artB, 99, 1), "unknown house accepted");
        auto stale = context; ++stale.WorldEpoch;
        Check(!room->AcceptArtworkHouseEntry(1, stale, loop.GameLoopId, 1, artB, 3, 1), "stale world accepted");
        Check(room->AcceptArtworkHouseEntry(1, context, loop.GameLoopId, 1, artB, 3, 1), "C house rejected");
        Check(!room->AcceptArtworkHouseEntry(1, context, loop.GameLoopId, 1, artB, 2, 1), "replay changed owner");
        Check(stateOf(2).CurrentOwner == 3 && stateOf(2).Carrier == 1, "house entry changed carrier");
        Check(stateOf(2).CurrentHouseOwner == 3, "inside house state missing");
        Check(room->AcceptArtworkHouseEntry(1, context, loop.GameLoopId, 1, artB, 0, 2), "house exit rejected");
        Check(stateOf(2).CurrentHouseOwner == 0 && stateOf(2).CurrentOwner == 3 && stateOf(2).Carrier == 1,
            "exit changed ownership or carrier");
        Check(!room->AcceptArtworkHouseEntry(1, context, loop.GameLoopId, 1, artB, 3, 1),
            "stale entry switched off outside marker");
        Check(room->AcceptArtworkHouseEntry(1, context, loop.GameLoopId, 1, artB, 3, 3), "reentry rejected");
        Check(stateOf(2).CurrentHouseOwner == 3, "reentry did not clear outside marker");
        Check(room->AcceptArtworkHouseEntry(1, context, loop.GameLoopId, 1, artB, 0, 4), "second exit rejected");
        Check(commit(artB, 1, false, 3, 103) == HostAuthorityMutationResult::Accepted, "drop failed");
        Check(stateOf(2).CurrentOwner == 3 && stateOf(2).Carrier == 0, "drop changed ownership");
        Check(stateOf(2).CurrentHouseOwner == 0, "outdoor drop cleared outside marker");
        Check(commit(artA, 1, true, 2, 104) == HostAuthorityMutationResult::Accepted, "self pickup rejected");
        Check(room->AcceptArtworkHouseEntry(1, context, loop.GameLoopId, 1, artA, 1, 1), "self house rejected");
        Check(commit(artA, 1, false, 3, 105) == HostAuthorityMutationResult::Accepted, "self drop rejected");
        Check(commit(artB, 1, true, 4, 106) == HostAuthorityMutationResult::Accepted, "repick failed");
        Check(commit(artA, 2, true, 4, 107) == HostAuthorityMutationResult::Accepted, "guest carry failed");
        Check(room->Leave(2) == LeaveRoomResult::Success, "carrier disconnect failed");
        Check(stateOf(1).Carrier == 0 && stateOf(1).CurrentOwner == 1,
            "carrier disconnect changed ownership or left carry state");
    });
    Check(dawnReady.wait_for(20s) == std::future_status::ready, "night did not end");
    scheduler.Stop();
    InRoom(room, [&]() {
        for (const auto state : room->GetArtworkOwnershipStates()) {
            Check(state.Carrier == 0, "night end left a carrier");
            if (state.ArtworkIdentifier == 2)
                Check(state.OriginalOwner == 2 && state.CurrentOwner == 3, "night end changed owner");
        }
        const auto loop = room->GetGameLoopState();
        Check(!room->AcceptArtworkHouseEntry(1, room->GetHostAuthorityContext(), loop.GameLoopId, 1,
            static_cast<EntityId>(1124), 2, 2), "house entry after night accepted");
        Check(room->SubmitEvaluation(1, loop.GameLoopId, 1, {{2,10,"stolen"}, {1,4,"own"}}), "evaluation failed");
        // 인공지능 평가자를 끈 방은 호스트가 보내도 AI 판정을 받지 않습니다(1000 roomOptions).
        // 켠 뒤에는 받습니다. 그림 1 에 사람 4점과 같은 AI 4.0(0.5점 단위 8)을 넣어
        // 아래 합계 확인이 그대로 성립하게 합니다.
        Check(!room->IsAiEvaluatorEnabled(), "AI evaluator enabled by default");
        Check(!room->SubmitAiEvaluation(1, loop.GameLoopId, 1, {{1, 8}}),
            "AI verdict accepted in a room created without the AI evaluator");
        room->SetAiEvaluatorEnabled(true);
        Check(room->SubmitAiEvaluation(1, loop.GameLoopId, 1, {{1, 8}}),
            "AI verdict rejected in a room with the AI evaluator");
        const auto result = room->FinalizeEvaluationRound();
        for (const auto& player : result.TotalPlayerScores)
            Check(player.TotalScore == (player.PlayerIdentifier == 3 ? 10 : player.PlayerIdentifier == 1 ? 4 : 0),
                "evaluation not credited to current owner");
    });
}

void NightItemLifecycle()
{
    Scheduler scheduler;
    auto room = Create(scheduler);
    Check(room->Enter(2, L"") == JoinRoomResult::Success, "item guest join failed");
    auto events = std::make_shared<RecordingEvents>();
    events->Owner = room;
    std::promise<void> secondNight;
    const std::weak_ptr<Room> weak = room;
    events->AfterPublished = [weak, &secondNight](const GameLoopEvent& event) {
        const auto owner = weak.lock();
        if (!owner) return;
        if (const auto* transition = std::get_if<GamePhaseTransitionStarted>(&event)) {
            const auto copy = *transition;
            Check(owner->PushControlJob([owner, copy]() {
                for (const auto player : owner->GetPlayerIds())
                    Check(owner->AcceptGameLoopTransitionReady(player, copy.State.GameLoopId,
                        copy.TransitionId, copy.State.Revision, true), "item transition ready failed");
            }), "item transition job rejected");
        }
        if (const auto* phase = std::get_if<GamePhaseStarted>(&event);
            phase && phase->State.Phase == GameLoopPhase::Daytime)
            Check(owner->GetNightItemGrants().empty(), "items carried into next round");
        if (const auto* ended = std::get_if<GameRoundEnded>(&event))
            Check(owner->GetNightItemGrants().empty(), "round end retained grants");
        if (const auto* grants = std::get_if<NightItemsGranted>(&event)) {
            Check(grants->Grants.size() == 2, "missing player grant");
            const auto state = owner->GetGameLoopState();
            const auto stored = owner->GetNightItemGrants();
            Check(stored.size() == 2 && state.Phase == GameLoopPhase::Night, "grant outside night");
            for (size_t i = 0; i < stored.size(); ++i)
                Check(stored[i].Round == state.CurrentRound && stored[i].GameLoopId == state.GameLoopId &&
                    stored[i].PlayerIdentifier == i + 1 &&
                    stored[i].ItemDefinitionId >= 1 && stored[i].ItemDefinitionId <= 11 &&
                    stored[i].ItemDefinitionId == grants->Grants[i].ItemDefinitionId, "incorrect stored grant");
            if (state.CurrentRound == 2) secondNight.set_value();
        }
    };
    Start(room, events);
    Check(room->GetNightItemGrants().empty(), "daytime granted an item");
    scheduler.Start();
    const bool reached = secondNight.get_future().wait_for(80s) == std::future_status::ready;
    scheduler.Stop();
    Check(reached, "second night did not grant items");
    InRoom(room, [&]() {
        size_t grants = 0;
        for (const auto& event : events->Events)
            if (std::holds_alternative<NightItemsGranted>(event)) ++grants;
        Check(grants == 2, "night granted more than once per round");
        HostAuthorityEndedInfo ended{};
        Check(room->EndHostAuthority(1, ended, GameLoopEndReason::HostLeft), "item match end failed");
        Check(room->GetNightItemGrants().empty(), "match end retained grants");
    });
    const auto previousLoop = room->GetGameLoopState().GameLoopId;
    Start(room);
    Check(room->GetGameLoopState().GameLoopId != previousLoop && room->GetNightItemGrants().empty(),
        "restarted match retained grants");
}

int main(int argc, char** argv)
{
    try
    {
        if (argc > 1 && std::string(argv[1]) == "--night-items") {
            NightItemLifecycle(); std::cout << "PASS night item grants, round cleanup and restart\n";
            return 0;
        }
        if (argc > 1 && std::string(argv[1]) == "--painting-flow") {
            PaintingTheftLifecycle(); std::cout << "PASS painting theft lifecycle, ownership and scoring\n";
            return 0;
        }
        if (argc > 1 && std::string(argv[1]) == "--deathmatch-flow") {
            DeathmatchLifecycle(); std::cout << "PASS full deathmatch lifecycle and event order\n";
            return 0;
        }
        QueueCapacityAndFifo(); std::cout << "PASS queue capacity and FIFO\n";
        WaitingRoomGuestMembershipPreservesAuthorityTimeline();
        std::cout << "PASS waiting-room membership and seeded host migration\n";
        WaitingRoomHostMigrationUsesExplicitSpawnFallbackWithoutSeed();
        std::cout << "PASS waiting-room host migration spawn fallback barrier\n";
        WaitingRoomMigrationSeedSurvivesImmediateSecondHostDeparture();
        std::cout << "PASS waiting-room migration seed survives immediate re-election\n";
        WaitingRoomMigrationTimeoutNeverAssumesRestoreCompletion();
        std::cout << "PASS waiting-room migration timeout never assumes restore completion\n";
        MatchRankingAndDeathmatch(); std::cout << "PASS ranking and top-tie deathmatch validation\n";
        EvaluateUntouchedAndEmptyArtworks(); std::cout << "PASS untouched and empty artwork evaluation, AI judge averaging\n";
        MatchTerminationAndRestart(); std::cout << "PASS termination, restart, authority validation\n";
        ObjectStateAcrossMatchRestart(); std::cout << "PASS object state reset across match, waiting room, restart\n";
        TimerQueueAndStaleGeneration(); std::cout << "PASS timer serialization and stale generation\n";
        TransitionPermissionsAndDuplicateReady(); std::cout << "PASS transition permissions and duplicate ready\n";
        DestroyRoomsWithTimers(); std::cout << "PASS pending timer and queue owner lifetime\n";
        EventSinkOrderSnapshotsAndLifetime(); std::cout << "PASS domain events: ordering, snapshots, sink lifetime\n";
        return 0;
    }
    catch (const std::exception& error)
    {
        std::cerr << "FAIL " << error.what() << '\n';
        return 1;
    }
}
