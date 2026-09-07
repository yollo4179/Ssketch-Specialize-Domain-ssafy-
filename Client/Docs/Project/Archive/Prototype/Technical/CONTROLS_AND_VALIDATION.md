> ⚠️ **아카이브 — 프로토타입 기준 문서입니다.**
> 이 파일은 팀 저장소 이전의 단독 프로토타입 워크스페이스
> (`Assets/Scripts/`, `SampleScene.unity`)를 기준으로 작성됐습니다.
> **여기 적힌 파일 경로·클래스 이름은 현재 저장소에 존재하지 않을 수 있습니다.**
> 현재 상태는 `Client/Docs/Project/Dev/CURRENT_STATE.md`, 클라이언트 구조는
> `Client/Docs/`, 서버는 `Server/docs/`를 보십시오.
> 원본 위치: `specialized_project/ProjectDocs/` (2026-09-07 이관)

# Controls and Validation

## Current controls

| Action | Input |
|---|---|
| Move (walk, default) | W/A/S/D or arrow keys |
| Run | Hold Left Shift while moving |
| Jump | Space |
| Toggle first/third person | V (single toggle key) |
| Aim / look around (both view modes) | Mouse movement (screen-centre crosshair) |
| Zoom in third person | Mouse wheel |
| Pick up nearby weapon | E |
| Attack or fire | Left mouse button |
| Fire the rifle | Hold left mouse button |
| Launch the nuke | E, standing at the corner console |
| Drop weapon | G |
| Grab/drop nearby dummy | F |
| Push nearby dummy | Q |
| Throw held dummy | R |
| Start/stop painting at a painting station | E (only exists after `Tools > Environment > Stage Key Art Village` is run) |
| Pick a paint color while painting | 1-5 |
| Stamp the selected color on the canvas | Left click, while painting |
| Toggle day/night | E, at the day/night console (only exists after `Tools > Environment > Stage Key Art Village` is run) |

## Minimum smoke test

Run in `Assets/Scenes/SampleScene.unity`:

1. Move, turn, jump, and land without unstable Rigidbody behavior.
1a. Confirm the player walks by default and holding Left Shift speeds it up to a run,
   with no speed change while airborne input differs.
1b. Hold Left Shift and move: confirm small tan dust puffs appear at the feet while
   grounded, and stop immediately on release, on landing from a jump, or when standing
   still.
2. Toggle both camera modes and confirm the body visibility toggles correctly and the
   cursor stays locked/hidden in both (mouse movement should turn the view immediately
   in either mode — no key/button needs to be held).
3. Pick up and drop each weapon; verify only one weapon can be held. Walk onto a
   different weapon while already holding one and press E: confirm the held one drops
   and the new one is picked up instead (2026-08-26) — try all three combinations (main
   weapon → main weapon, main → melee, melee → melee).
4. Hit a dummy with the taser and confirm a visible multi-second stun: it should knock
   down (root tips over, ~80 degrees) within a fraction of a second, convulse faster and
   stronger than a normal stun wobble with cyan sparks popping near it, then rise back
   upright as the stun ends. Watch closely for any jitter/snapping in the lean — that
   would mean Rigidbody interpolation is fighting the manual rotation (see DEV_LOG
   2026-08-25).
5. Hit a dummy with the club and confirm swing, flash, and knockback.
6. Fire the bazooka at crates and dummies; confirm one explosion per rocket.
7. In third person, move the mouse to aim above and below the horizon (no button needs
   to be held) and confirm the rocket leaves the muzzle toward the screen-centre "+"
   reticle, not horizontally. Confirm mouse movement turns the camera immediately in
   every direction, and that WASD movement does not also spin the camera on its own
   (only mouse does).
8. In first person, fire at a distant dummy and confirm the rocket converges on the
   screen-centre crosshair rather than drifting beside it. Also back away from something
   close (hold S) while firing and confirm the shot still lands near the crosshair —
   this used to swing wildly to one side (fixed 2026-08-26, see DEV_LOG part 9).
9. Confirm the rocket arcs slightly and its nose follows the flight path, and that the
   smoke trail lingers and fades after detonation instead of vanishing.
10. Blast a character airborne and confirm it now genuinely tumbles in flight like
    `TrainingDummy`/a crate always did (not stiff-upright until landing), then confirm it
    animates back to standing from wherever it landed, and that landing stun is still
    applied. Also confirm a character standing near — but not thrown by — the blast does
    NOT stay wobbly/unconstrained; it should recover almost immediately.
11. Grab, drop, push, and throw both stationary and wandering dummies.
12. Confirm wandering dummies resume movement after stun or manipulation.
13. Walk to where two interaction ranges overlap (e.g. two adjacent painting stations, or
    a weapon near a dummy) and confirm exactly one prompt shows — the closer thing — not
    both stacked. Confirm the prompt names the specific item (which dummy, which weapon).
14. Check the Unity Console for new errors or unexpected warnings.

## Current validation status

As of 2026-08-21, the live Unity Console contained no game-code errors. One package
warning reported that the editor was not launched in automated mode. Historical log
entries include a previously fixed variable-shadowing compile error in `WanderDummyAI`.

This statement is a point-in-time observation, not a substitute for rerunning the
smoke test after changes.
