# Handler/service dependency separation

## Dependency direction

`HostAuthorityHandler` creates a per-room `GameLoopNetworkEvents` adapter when simulation readiness starts the game. `Room::StartGameLoop` accepts the domain interface `IGameLoopEventSink`; Room and GameLoopService no longer receive or include SessionManager.

GameLoopService publishes a `GameLoopEvent` variant containing domain snapshots. The application adapter translates each alternative to the existing game-loop/evaluation broadcasts or match-completion flow. No Model header/source includes Handler, Session, Application, or Packets. Shared state/enums live in `Model/Room/Types/GameLoopTypes.h`; packet definitions no longer include the service implementation's header.

Events cover game/round/phase start and end, transition/ready, finalized evaluation results, and normal match completion. The adapter uses an exhaustive visitor, so adding an event requires adding a transport mapping at compile time.

## Behavior and lifetime

- Events are dispatched synchronously on the existing room queue, after releasing the service state mutex. This preserves the previous notification order and phase-side-effect ordering.
- Events hold values, not references into mutable service state. A consumer retaining an event copies it.
- The service owns its sink. The network sink holds a weak room reference, avoiding a Room -> Service -> Sink -> Room ownership cycle.
- Duplicate starts do not replace the active match's sink. A new match installs its own sink; starting without a sink is supported for domain tests. Destruction still suppresses end notifications.
- The adapter preserves the existing SessionManager application lifetime assumption. It resolves the current connected host for match-completion handling, as before.
- Existing packet builders and packet layouts are unchanged. This change isolates service dependencies; it does not yet move all outgoing helpers out of Handler classes or remove Room's dependency on the scheduler.

## Validation

Built Server/ServerCore with Visual Studio 2026 v145, Debug x64, using installed vcpkg dependencies in an isolated working copy.

The lifecycle test project now compiles only the relevant Model sources plus ServerCore. It deliberately excludes Handler, Session, Application and UDP implementations. Successful linking is an additional check that the model no longer needs those implementations.

Six test groups passed: the original five lifecycle groups, plus event order/value snapshots/sink replacement/lifetime. The phase-transition test also verifies phase-end -> transition -> ready -> next-phase-start events and ready counts after a guest leaves. A recording sink reads service state during delivery to verify that the state mutex is not held.

Run from the Server root in Developer PowerShell:

```powershell
python Tests/CheckModelDependencies.py
$serverRoot = (Get-Location).Path + '\'
msbuild Tests/ServerLifecycleTests.vcxproj /m /p:Configuration=Debug /p:Platform=x64 "/p:SolutionDir=$serverRoot"
& .\Binary\Tests\ServerLifecycleTests.exe
```

The static dependency check passed. It rejects direct Model includes of Handler, Session, Application and Packets. It is not a general C++ dependency graph analyzer.

Unity/socket integration and a full automatic multi-round match were not run. Existing DrawingState.cpp encoding warnings are outside this change.
