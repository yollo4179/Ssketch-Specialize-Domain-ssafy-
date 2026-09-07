> ⚠️ **아카이브 — 프로토타입 기준 문서입니다.**
> 이 파일은 팀 저장소 이전의 단독 프로토타입 워크스페이스
> (`Assets/Scripts/`, `SampleScene.unity`)를 기준으로 작성됐습니다.
> **여기 적힌 파일 경로·클래스 이름은 현재 저장소에 존재하지 않을 수 있습니다.**
> 현재 상태는 `Client/Docs/Project/Dev/CURRENT_STATE.md`, 클라이언트 구조는
> `Client/Docs/`, 서버는 `Server/docs/`를 보십시오.
> 원본 위치: `specialized_project/ProjectDocs/` (2026-09-07 이관)

# Project Overview

## Product vision

The target product is a four-player, third-person social party game about creating,
sabotaging, defending, and stealing paintings. Its working concept is **The Great
Painting Thief**: players draw during the day, act anonymously during a chaotic night,
and evaluate the resulting anonymous paintings in the morning.

The present Unity build is a physics-combat sandbox used to validate movement, carrying,
stun, knockback, weapons, explosions, and an arena environment. It is not yet a playable
version of the full social drawing game. The target rules live in
`Client/Docs/Project/Design/GAMEPLAY_SPEC.md` (sourced from the complete design document,
[SSketch 게임 기획서 (완전판)](Design/%5B%EC%99%84%EC%A0%84%ED%8C%90%5D%20SSketch%20%E2%80%94%20%EA%B2%8C%EC%9E%84%20%EA%B8%B0%ED%9A%8D%EC%84%9C.md),
2026-08-26); implemented facts live in `Client/Docs/Project/Dev/CURRENT_STATE.md`. That same
document's "Recommended build order" section is the current answer to "what should get
built next."

## Target game loop

1. **Day - drawing:** four players create paintings from a shared generated prompt and
   may view one another's work.
2. **Night - mayhem:** identities are hidden while players sabotage, defend, reinforce,
   or steal paintings using drafted items.
3. **Morning - peer review:** paintings are evaluated anonymously with a score and
   one-line review; the house holding a painting determines its owner and score recipient.

The three phases repeat, but match length and victory conditions are not yet defined.

## Technology baseline

| Area | Current repository | Target direction |
|---|---|---|
| Engine | Unity `6000.3.22f1` | Downgraded from `6000.5.4f1` on 2026-08-24, matching the meeting note |
| Render pipeline | Universal Render Pipeline 17.5 | Retain unless a deliberate migration is approved |
| Input package | Unity Input System 1.19 | Multiplayer input and rebinding design still open |
| Physics | Unity 3D Rigidbody/Collider physics | Client prediction with server validation is proposed |
| Networking | Not implemented | Unity raycast/collision prediction plus a validating C++ server |
| Main scene | `Assets/Scenes/SampleScene.unity` | Production scene and lobby structure are undefined |
| Game scripts | `Assets/Scripts/` | C++ server code has not been created in this repository |
| Reusable objects | `Assets/Prefabs/` | Painting, house, phase, and network prefabs remain future work |

The checked-in Unity version (`6000.3.22f1`) is authoritative for the current project as of
2026-08-24.

## Current prototype space

`SampleScene` is an implementation test arena containing:

- one controllable player and several physics dummy variants;
- taser, club, bazooka, rockets, blast crates, and a large-scale blast test button;
- a generated cartoon forest, four cottages, ground, camera, lighting, and post-processing;
- procedural stun, knockback, explosion effects, and synthesized explosion audio.

These elements are candidate foundations for the night phase, not a finished game loop.

## Immediate product questions

The 2026-08-21 planning meeting resolved the high-level player count, camera direction,
and three-phase fantasy; the 2026-08-26 완전판 document resolved most of the mechanical
detail (round count, phase timing ratio, item roster, penalty roster/odds, theft
detection window, self-scoring definition). What that document still leaves open (see
`GAMEPLAY_SPEC.md`'s "Open production decisions" for the full list):

1. What decides match length (3 vs 5 rounds), and is the deathmatch tiebreaker in scope
   for the first playable version or replaced by a simpler substitute?
2. What is the minimum supported player count, and what happens on disconnect/AFK/host
   migration? (Explicitly unwritten in the source document.)
3. Several theft/detection edge cases the source document itself flags as undecided —
   does a report require an actual stun or also knockback/stagger; does a stunned
   carrier drop their painting unconditionally or by chance; where does a dropped
   painting land.
4. Map/level design — house layout, village travel distances, hiding spots — flagged by
   the source document as its own single highest-priority missing section, since it
   gates the theft speed penalty and the mount item's viability.
5. Will the game support voice chat, text chat, or both, and what safety tools are needed?
6. What lobby, currency, customization, unlock, and persistence systems are in scope?
7. What platform, input, performance, accessibility, and content-moderation targets apply
   (particularly for the colour-blind/mirrored-control/vision-block penalties)?
8. What visual, sound, and adaptive music direction distinguishes the three phases?

## Source locations

- Code: `Assets/Scripts/`
- Scenes: `Assets/Scenes/`
- Prefabs: `Assets/Prefabs/`
- Runtime materials: `Assets/Materials/`
- Existing test captures: `Assets/Screenshots/`
- Target gameplay specification: `Client/Docs/Project/Design/GAMEPLAY_SPEC.md`
- Primary source document: [SSketch 게임 기획서 (완전판)](Design/%5B%EC%99%84%EC%A0%84%ED%8C%90%5D%20SSketch%20%E2%80%94%20%EA%B2%8C%EC%9E%84%20%EA%B8%B0%ED%9A%8D%EC%84%9C.md) (2026-08-26)
- Historical source: [2026-08-21 planning record](Design/%EA%B8%B0%ED%9A%8D%EC%95%88.docx)
- External references: `Client/Docs/Project/References/Photos/` and `Client/Docs/Project/References/Videos/`
- Cross-agent implementation status: `Client/Docs/Project/Dev/`
