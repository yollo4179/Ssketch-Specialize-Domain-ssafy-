# Project Overview

Last reviewed: 2026-09-07

## Product vision

**SSketch — 위대한 그림 도둑** ("The Great Painting Thief"). A four-player, third-person
social party game about creating, sabotaging, defending, and stealing paintings. Players
draw during the day, act anonymously during a chaotic night, and evaluate the resulting
anonymous paintings in the morning.

The target rules live in `Client/Docs/Project/Design/GAMEPLAY_SPEC.md`, derived from the complete
design document `Client/Docs/Project/Design/[완전판] SSketch — 게임 기획서.md` (2026-08-26).
Implemented facts live in `Client/Docs/Project/Dev/CURRENT_STATE.md` — a feature described in the
design documents must never be reported as built unless `CURRENT_STATE.md` confirms it.

## Target game loop

1. **Day — drawing (점심):** four players create paintings from a shared generated prompt
   and may view one another's work.
2. **Night — mayhem (저녁):** identities are hidden while players sabotage, defend,
   reinforce, or steal paintings using drafted items.
3. **Morning — peer review (아침):** paintings are evaluated anonymously with a score and
   a one-line review; the house holding a painting determines its owner and score recipient.

The three phases repeat. Match length and victory conditions are still open — see
"Open production decisions" in `GAMEPLAY_SPEC.md`.

## Repository shape

This is a monorepo. Both halves of the product ship from here.

```text
S15P21D204/
├─ AGENTS.md            cross-agent entry point (read first)
├─ CLAUDE.md            thin pointer to AGENTS.md
├─ PACKET_SPEC.md       wire contract — outranks both codebases
├─ Client/              Unity client
│  ├─ Assets/Game/      all first-party game content
│  ├─ Assets/ThirdParty/ purchased/imported packs (not committed)
│  └─ Docs/             client architecture and rules
├─ Server/              C++ game server
│  ├─ Server/           server sources
│  ├─ DummyClient(2)/   protocol test harnesses
│  ├─ AGENTS.md         server documentation rule
│  └─ docs/             server design/plan/result documents
├─ Client/Docs/Project/         product design + cross-agent development status
└─ .gitlab/             CI scripts, MR template
```

### `Client/Assets/Game/` layout

| Folder | Role |
|---|---|
| `App/` | Entry points, bootstrap, flow, session, profile, scenes, catalog assets |
| `Core/` | Contracts (interfaces), events, IDs (`eSceneId` etc.), lifecycle, state machines |
| `Features/` | One folder per gameplay feature, each with `Runtime/`, `Config/`, `Prefabs/`, … |
| `Infrastructure/` | Network (TCP/UDP/protocol/payloads), backend, asset management, pooling, audio, scene loading, AI |
| `Shared/` | Cross-feature fonts, materials, shaders, prefabs, audio, animations |
| `UI/` | UI runtime framework, views, derived screens, atlases, debug UI |
| `Tools/` | Editor tooling and sandbox scenes |
| `Tests/` | `EditMode/`, `PlayMode/`, `Editor/` |

Current feature folders: `Authentication`, `Combat`, `Drawing`, `Environment`, `InGame`,
`Lobby`, `Map`, `Match`, `Player`, `PlayerMovement`, `Room`, `VoiceChat`.

## Technology baseline

Verified from `Client/ProjectSettings/ProjectVersion.txt` and `Client/Packages/manifest.json`
on 2026-09-07.

| Area | Current | Notes |
|---|---|---|
| Engine | Unity `6000.3.22f1` | Authoritative. (A `6000.5.4f1` → `6000.3.22f1` downgrade is recorded in the prototype-era documents; this repository's history does not confirm it, so treat the current value as the only fact.) |
| Render pipeline | URP `17.3.0` + Shader Graph `17.3.0` | Toon Shader `0.13.0-preview` also present |
| Input | Input System `1.20.0` | |
| Navigation | AI Navigation `2.0.14` | |
| Camera | Cinemachine `2.10.7` | Added 2026-09-07; not yet referenced by `Assets/Game` code |
| Voice | Unity Vivox `16.11.0` + Authentication `2.0.0` | `Features/VoiceChat/Runtime/`; server issues the access token |
| Serialization | Newtonsoft JSON `3.2.2` | |
| Jobs/math | Burst `1.8.30`, Mathematics `1.3.3` | Pulled in as dependencies |
| Dev tooling | `com.unity.feature.development`, Profile Analyzer `1.4.0`, Code Coverage `1.3.0` | |
| Client transport | Hand-written TCP + UDP clients | `Infrastructure/Network/{TCP,UDP}` |
| Server | C++, CMake / MSVC | `Server/Server/`; handlers for Connect, Room, Chat, Voice, Heartbeat |
| Wire format | ⚠️ **spec와 코드가 어긋나 있음** — 아래 참고 | `PACKET_SPEC.md`가 규범이지만 현재 코드와 다름 |
| Editor automation | `com.coplaydev.unity-mcp` (git dependency) | MCP bridge to the Unity Editor |

### ⚠️ `PACKET_SPEC.md`와 코드의 헤더 규격이 다릅니다 (2026-09-07 확인)

`PACKET_SPEC.md` §1.1은 **8바이트 단일 헤더**(`size` u16 + `packetId` u16 + `sequence` u32)를
규정하고 "`size < 8`이면 프로토콜 오류"라고 적고 있습니다. 그러나 코드
(`Infrastructure/Network/Protocol/PacketModels.cs`)는 **헤더를 둘로 나눠** 두고 있습니다:

| | 헤더 크기 | 구성 |
|---|---:|---|
| **TCP** (`PacketHeader`) | **4바이트** | `size` u16 + `packetId` u16 — `sequence` 없음 |
| **UDP** (`UdpPacketHeader`) | 8바이트 | `size` u16 + `packetId` u16 + `sequence` u32 |

코드 주석은 근거로 `CLIENT_ROOM_DATA_CONTRACT_2026-08-28.md`를 인용하는데, 그 문서는
`PACKET_SPEC.md`가 **명시적으로 폐기 처리한** 문서입니다. 즉 서로가 서로를 낡았다고
가리키는 상태입니다.

EditMode 테스트도 절반만 옮겨져 있습니다. 골든 벡터 테스트는 4바이트 헤더로 갱신됐지만
(`Golden_RoomListRequest` → `"04 00 EA 03"`), `PacketDecoderTests.size가_헤더보다_작으면_
프로토콜_위반이다`는 여전히 8바이트를 가정해 **실패합니다**.

**결정 필요:** 4바이트 TCP + 8바이트 UDP 분리가 의도한 최종안이라면 `PACKET_SPEC.md`를
고쳐 합의하고 낡은 테스트를 갱신해야 합니다. 서버 담당자와 함께 정할 사안입니다.

**Photon Fusion is not in use.** `Client/Assets/ThirdParty/Photon/` exists (and is one of
the packs deliberately kept committed), but no game code imports a Photon namespace.
`Infrastructure/Network/Fusion/` holds six classes — `FusionSessionManager`,
`FusionRoomSession`, `FusionCallbacksAdapter`, `NetworkRunnerFactory`,
`NetworkPlayerRegistry`, `ReconnectFlow` — and **every one is a three-line empty class**.
`Infrastructure/SceneLoading/FusionSceneLoader.cs` is real code but only forwards to
`UnitySceneLoader`. Fusion is not a dependency in `manifest.json`. Do not describe the
project as using Fusion until that changes.

## Scenes

Registered in `Core/IDs/eSceneId.cs`, mapped to scene names by
`Infrastructure/SceneLoading/SceneCatalog.cs`, and listed in
`ProjectSettings/EditorBuildSettings.asset`. The entry-point column below was verified by
resolving each scene's script GUIDs against `App/Runtime/EntryPoints/*.cs.meta`.

| `eSceneId` | Scene | Entry point | In build settings |
|---|---|---|---|
| `Start` | `StartScene.unity` | `MainMenuEntryPoint` | ✅ enabled |
| `Loading` | `LoadingScene.unity` | `LoadingSceneEntryPoint` | ✅ enabled |
| `Lobby` | `LobbyScene.unity` | `LobbyEntryPoint` | ✅ enabled |
| `WaitingRoom` | `WaitingRoomScene.unity` | `WaitingRoomEntryPoint` | ✅ enabled |
| `InGame` | `InGameScene.unity` | `InGameEntryPoint` | ✅ enabled |
| `Ending` | `EndingScene.unity` | `EndingEntryPoint` | ✅ enabled |
| — | `NetworkTest.unity` | `NetworkTestEntryPoint` (development only) | ❌ not registered |

Adding a scene means updating **three** places together: `eSceneId`, `SceneCatalog`, and
`EditorBuildSettings.asset`. `SceneCatalog.GetSceneName` throws on an unregistered id.

Sandbox scenes for isolated feature work live in `Assets/Game/Tools/Scenes/`
(`DrawingSandbox.unity`, `InGameSandbox.unity`) and are not part of the product flow.
`MyWorldEntryPoint` exists without a matching `eSceneId` entry.

## Where documentation lives

| Need | Go to |
|---|---|
| Packet / wire format | `PACKET_SPEC.md` |
| Client architecture and rules | `Client/Docs/` |
| Client networking how-to | `Client/Docs/Network/` |
| Server design and results | `Server/docs/` (rule: `Server/AGENTS.md`) |
| Game rules and design intent | `Client/Docs/Project/Design/` |
| Asset/prefab classification | `Client/Docs/Project/Technical/ASSET_분류기준문서.md` |
| What is actually built | `Client/Docs/Project/Dev/CURRENT_STATE.md` |
| Latest agent handoff | `Client/Docs/Project/Dev/HANDOFF.md` |
| Change history | `Client/Docs/Project/Dev/DEV_LOG.md` |
| Prototype-era documents | `Client/Docs/Project/Archive/Prototype/` — **stale paths, reference only** |

## Open production decisions

Carried over from the 완전판 기획서; see `GAMEPLAY_SPEC.md` for the full list.

1. What decides match length (3 vs 5 rounds), and is the deathmatch tiebreaker in scope
   for the first playable version?
2. Minimum supported player count, and behaviour on disconnect / AFK / host migration.
3. Theft and detection edge cases the source document itself flags as undecided.
4. Map and level design — house layout, village travel distances, hiding spots. The
   source document calls this its own highest-priority missing section.
5. Voice chat is now technically present (Vivox); text chat scope and safety tooling are
   still undecided.
6. Lobby, currency, customization, unlock, and persistence systems.
7. Platform, input, performance, accessibility, and content-moderation targets.
8. Visual, sound, and adaptive music direction distinguishing the three phases.
