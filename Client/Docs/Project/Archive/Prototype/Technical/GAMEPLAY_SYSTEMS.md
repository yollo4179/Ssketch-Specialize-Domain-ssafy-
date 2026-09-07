> ⚠️ **아카이브 — 프로토타입 기준 문서입니다.**
> 이 파일은 팀 저장소 이전의 단독 프로토타입 워크스페이스
> (`Assets/Scripts/`, `SampleScene.unity`)를 기준으로 작성됐습니다.
> **여기 적힌 파일 경로·클래스 이름은 현재 저장소에 존재하지 않을 수 있습니다.**
> 현재 상태는 `Client/Docs/Project/Dev/CURRENT_STATE.md`, 클라이언트 구조는
> `Client/Docs/`, 서버는 `Server/docs/`를 보십시오.
> 원본 위치: `specialized_project/ProjectDocs/` (2026-09-07 이관)

# Gameplay Systems Reference

## Movement

The player uses Rigidbody velocity control. Horizontal velocity approaches a target
speed using separate ground acceleration, ground deceleration, and air acceleration.
Jump height is shaped by different gravity multipliers for rising, early release,
and falling.

Movement direction is camera-relative. Walking is the default speed; holding Left Shift
runs instead (`PlayerController.IsRunning`). While running and grounded, `RunDustEffect`
spawns small ground dust puffs at the feet. When stunned, horizontal velocity decays and
jump requests are discarded.

## Camera

Third person orbits `thirdPersonOffset` using its own yaw/pitch state, decoupled from
the player's body rotation — turning via WASD never spins the camera. Mouse movement
drives the orbit angle continuously (changed 2026-08-26; previously this only happened
while holding the middle mouse button, with the cursor free the rest of the time for
`WeaponAiming`'s cursor-based aim). First person places the camera at a configured
height and uses mouse delta for yaw/pitch. The cursor is locked and hidden in both view
modes now, since both aim through the screen-centre crosshair (`WeaponAiming`) — there is
no more free-cursor state to hand back and forth.

In first person, `PlayerController` also locks the body's yaw to the camera's yaw every
physics step (added 2026-08-26) instead of turning to face movement direction — the held
weapon is parented to the body, not the camera, so without this, backpedaling while
looking forward could aim the muzzle up to ~24 degrees off the crosshair. Third person is
unaffected: the body still turns to face `moveDir` there, independent of the camera.

## Stun model

`StunnableActor` owns the authoritative stun timer. Calling `ApplyStun` extends the
remaining time only when the new duration is longer. A significant stun also reduces
horizontal velocity.

Blast landing stun is separate from direct weapon stun. It is armed by a rocket
impact, tracks peak height, then calculates the landing duration from fall distance.
Arming a blast fall also lifts the actor's Rigidbody rotation constraints
(`IsPhysicsTumbling`) for the flight, so the impulse torque `RocketProjectile`/
`NukeStrike` already apply genuinely tumbles the body — the same way an unconstrained
crate or `TrainingDummy` always has — instead of it flying through the air stiffly
upright. Constraints are restored on landing, and `StunMotionController` animates the
character back to standing from whatever orientation it landed in.

`ApplyStun` also takes a `StunKind` (`Generic`/`Electric` — only the taser passes
`Electric`). `StunMotionController` reacts to it with a faster, stronger version of its
standing wobble plus periodic spark FX, and separately knocks the character down (a
scripted lean if there was no blast flight, or the stand-up-from-tumble animation above
if there was) for any stun of a second or longer.

## Weapons

| Weapon | Pickup | Primary action | Current effect |
|---|---|---|---|
| Taser | E | Left click | 3-second stun and electric flash |
| Club | E | Left click | 0.1-second stun, push, swing animation |
| Bazooka | E | Left click | Rocket, explosion force, blast-fall stun |

All weapons use `G` to drop. The current implementation supports one occupied ranged
socket or melee socket at a time and checks the other socket to prevent mixed pickup.

## Dummies

- `TrainingDummy` is passive and can be grabbed, pushed, thrown, stunned, and blasted.
- `WanderingCloneDummy` chooses random directions, returns toward its home radius,
  jumps periodically, and pauses while stunned or held.

## Prototype-only elements

- Debug `OnGUI` prompts and stun display.
- Primitive-based characters and weapon visuals.
- String-based scene lookup and hierarchy binding.
- No audio, damage, health, teams, scoring, save data, or game-state controller.
