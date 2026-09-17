# Server lifecycle improvements (2026-09-16)

## Changes

- Normal completion, host departure, and host stall now share `Room::FinalizeMatchState` after authority validation/fencing. It stops the game loop, cancels scheduled tasks, clears drawing/ready/movement state, clears aborted evaluation state, and returns the room to Waiting. Duplicate or unauthorized termination does not repeat cleanup. Normal completion retains final evaluation results.
- Host departure passes `HostLeft`; the stall path passes `HostStalled` and restores waiting-room authority after the simulation-ended notification and UDP cleanup. Departure restores authority after membership/host reassignment through the existing room handler.
- Game-loop timers capture a weak room instead of a raw service pointer. On expiry they retain the room and enqueue a control job; game-loop generation/revision/transition checks run inside the room queue. Destructors cancel tasks without broadcasting from a partially destroyed room.
- Transition-ready requests and periodic host-stall checks now join the room queue. Stall checks validate the captured world context and use execution time so a queued check cannot treat a newer snapshot as an unsigned timestamp wraparound.
- Phase start, evaluation setup/finalization, round cleanup and normal completion execute synchronously within that queue. The former nested queue jobs are removed, eliminating the gap between a phase state change and its side effects.
- The unused legacy `Room::StartPhase`/`NextPhase` timer and mutable legacy phase fields are removed. Legacy phase queries derive from `GameLoopState`. Drawing/undo/clear require Playing + Running and an allowed phase; drawing/undo model mutations also enforce the gate. Evaluation submissions require current membership and the active Dawn round.
- The ready barrier checks the remaining member IDs, not only a count that can include departed players. Invalid ready booleans and large round counts that would truncate to 3/5 are rejected.
- `JobQueue::PushControl` preserves FIFO and bypasses ordinary input capacity only for internal lifecycle work. Disconnect cleanup and game-loop timers use this path; explicit client leave requests retain the normal queue limit. Queue rejection is logged centrally, and drawing/evaluation handlers propagate enqueue failure.
- Room queue entry retains its owner until execution returns, including when the final outside owner disappears during a callback. Game-loop broadcasting no longer holds the state mutex while calling session/network code.

Packet layouts and identifiers are unchanged. Behavior changes: drawing is rejected in the waiting room and during Transition; abnormal match termination now resets the room for another match.

## Validation

The modified source was built in an isolated copy with Visual Studio 2026/v145, Debug x64 and the repository's installed vcpkg libraries. Server and ServerCore compile/link succeeded.

`Tests/ServerLifecycleTests.vcxproj` compiles the real server implementation (excluding its network-listening main) and links ServerCore. All five executable test groups passed:

1. Queue saturation: ordinary work rejected, control cleanup retained, FIFO preserved, shutdown rejects work.
2. Host/normal/stall termination, unauthorized and duplicate termination, restart generation, phase gates, round validation.
3. Blocked room with a full input queue: timer remains serialized and its old generation cannot advance a restarted match.
4. Timer expiry under a full input queue; Transition rejects drawing/undo/clear; departed ready members do not satisfy the barrier; duplicate ready does not advance twice.
5. Destruction of 100 rooms with pending timers and release of the last outside room owner inside a queue callback.

Run from the repository's Server root in a Visual Studio Developer PowerShell:

```powershell
$serverRoot = (Get-Location).Path + '\'
msbuild Tests/ServerLifecycleTests.vcxproj /m /p:Configuration=Debug /p:Platform=x64 "/p:SolutionDir=$serverRoot"
& .\Binary\Tests\ServerLifecycleTests.exe
```

The timer tests take about 21 seconds. They open no listening sockets and require no Unity client or voice credentials.

## Scope and remaining work

- This is a lifecycle/concurrency correction, not a complete server architecture rewrite. GameLoopService still depends on packet handlers; domain events and a separate broadcaster remain a future refactor.
- Room mutation APIs rely on callers using the room queue; this change routes the identified runtime game-loop/stall entry points through it. UDP mirror fields retain their existing room-lock protection.
- The internal control lane is not for arbitrary client traffic. Ordinary request rejection is logged; comprehensive client-facing busy responses/rate limiting remain separate work.
- The queue still drains on the calling thread. Dedicated execution/fairness and exception recovery are not addressed.
- Existing DrawingState.cpp encoding warnings remain. No Unity end-to-end session, real socket overload, full automatic multi-round match, or production load test was run.
- The pre-existing deletion of docs/SERVER_SERVERCORE_ARCHITECTURE.md is preserved.
