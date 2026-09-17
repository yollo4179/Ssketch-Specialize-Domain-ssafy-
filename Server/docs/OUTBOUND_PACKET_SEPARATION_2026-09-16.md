# Outgoing packet separation

## Responsibilities

- GameLoopHandler and EvaluationHandler now handle inbound requests only. Their notification construction and broadcast loops moved to Network/Notifications/GameLoopBroadcaster and EvaluationBroadcaster.
- Game-loop packet construction has explicit Build functions used by the actual broadcast path and byte-level compatibility tests. The fixed broadcast buffer is assembled once per broadcast rather than once per recipient; per-session SendBuffer ownership remains unchanged.
- HostAuthorityBroadcaster owns authority-context, simulation-start/end and membership notifications, plus object/attack/world commit delivery and its audience filtering. Relay helpers still require payloads validated by the incoming handler.
- HostAuthorityRoomLifecycle coordinates waiting-room authority setup, normal completion, host departure/stall and membership departure. It remains on the room queue and delegates packet delivery to HostAuthorityBroadcaster.
- GameLoopNetworkEvents routes domain events to broadcasters and HostAuthorityRoomLifecycle. Neither Application nor the new outgoing Network components includes or calls a Handler.
- PacketUtils implementation moved to Network/Packet. Its historical Handler/Utils header forwards to the new header for existing includes (including DummyClient). The historical .cpp is an empty compatibility file excluded from compilation to avoid duplicate object names.

The resulting game-loop path is:

`incoming Handler -> Room/Service -> domain event -> Application adapter -> Network broadcaster -> session`

The lifecycle path is:

`room queue -> HostAuthorityRoomLifecycle -> Room state mutation + HostAuthorityBroadcaster`

## Preserved behavior and scope

Packet identifiers, layouts, state fields, recipient exclusions/capability checks, commit-audience filtering, evaluation comment filtering and notification order are retained. This is a structural change, not a protocol revision.

This change addresses the game-loop/evaluation outbound path and host-authority lifecycle/relay helpers. Other features' handlers (for example chat, drawing, voice, and room request/response handling) still build their own replies or notifications. They use the shared Network implementation through the compatibility include. No broad rewrite of those features was performed.

## Validation

- Debug x64 Server/ServerCore build succeeded using VS2026/v145 and existing vcpkg dependencies in the isolated working copy.
- Existing six lifecycle/domain-event regression groups passed with no Handler or Session implementations linked into those tests.
- PacketNotificationTests passed fixed wire-byte fixtures for all eight game-loop notifications, and evaluation encoding/filtering/120-byte boundary/empty/oversized-result cases.
- CheckModelDependencies and CheckOutboundDependencies passed.
- Actual socket delivery, Unity integration, and host-commit payload fuzzing were not exercised. Existing DrawingState.cpp encoding warnings remain outside this change.

From the Server root in Developer PowerShell:

```powershell
python Tests/CheckModelDependencies.py
python Tests/CheckOutboundDependencies.py
$serverRoot = (Get-Location).Path + '\'
msbuild Tests/PacketNotificationTests.vcxproj /m /p:Configuration=Debug /p:Platform=x64 "/p:SolutionDir=$serverRoot"
& .\Binary\PacketTests\PacketNotificationTests.exe
msbuild Tests/ServerLifecycleTests.vcxproj /m /p:Configuration=Debug /p:Platform=x64 "/p:SolutionDir=$serverRoot"
& .\Binary\Tests\ServerLifecycleTests.exe
```
