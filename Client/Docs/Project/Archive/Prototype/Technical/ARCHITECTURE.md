> ⚠️ **아카이브 — 프로토타입 기준 문서입니다.**
> 이 파일은 팀 저장소 이전의 단독 프로토타입 워크스페이스
> (`Assets/Scripts/`, `SampleScene.unity`)를 기준으로 작성됐습니다.
> **여기 적힌 파일 경로·클래스 이름은 현재 저장소에 존재하지 않을 수 있습니다.**
> 현재 상태는 `Client/Docs/Project/Dev/CURRENT_STATE.md`, 클라이언트 구조는
> `Client/Docs/`, 서버는 `Server/docs/`를 보십시오.
> 원본 위치: `specialized_project/ProjectDocs/` (2026-09-07 이관)

# Technical Architecture

## Runtime component map

| Responsibility | Component | Primary object |
|---|---|---|
| Player movement and jump | `PlayerController` | Player |
| First/third-person camera | `CameraPerspectiveController` | Main Camera |
| Procedural walk swing | `BipedAnimator` | Player, wandering clones |
| Legacy-pivot to skinned-rig binding | `ClayRigDriver` | Player, wandering clones |
| Grab/push/throw dummies | `DummyInteraction` | Player |
| Shared stun state | `StunnableActor` | Player and dummies |
| Procedural stun pose | `StunMotionController` | Player and dummies |
| Wandering behavior | `WanderDummyAI` | Wandering clones |
| Dummy marker component | `PhysicsDummy` | Training/wandering dummies |
| Taser and club behavior | `PickupStunWeapon` | Weapon prefabs |
| Bazooka pickup/fire | `BazookaWeapon` | BazookaPickup |
| Rocket flight/explosion | `RocketProjectile` | Rocket prefab |
| Layered blast visuals | `ExplosionEffect` | ExplosionEffect prefab |
| Single effect element animation | `FxPart` | Effect children (runtime only) |
| Blast camera shake | `CameraShake` | Main Camera |
| Synthesised blast sound | `ExplosionAudio` | static utility, no scene object |
| Camera-based aim point resolution | `WeaponAiming` | static utility, no scene object |
| Editor-time forest backdrop generation | `ForestBackdropBuilder` | Environment/ForestBackdrop |

## Main interaction flows

### Melee or taser hit

1. `PickupStunWeapon` detects input and performs an overlap query in front of the player.
2. The nearest forward-facing `StunnableActor` is selected.
3. Taser applies a long stun; club applies a short stun plus Rigidbody velocity change.
4. `StunMotionController` visualizes the stun using procedural transform offsets.
5. Movement/AI components detect `IsStunned` and suppress active movement.

### Rocket explosion and landing stun

1. `BazookaWeapon` asks `WeaponAiming` for the aim point, then launches from the muzzle
   toward it. The aim ray starts at the camera — through the screen centre in first
   person, through the mouse cursor in third person — because the player body only yaws,
   so a muzzle-forward shot can never aim up or down. Casting from the camera but firing
   from the muzzle is also what makes the shot converge on the crosshair instead of
   travelling parallel beside it.
2. `BazookaWeapon` spawns a rocket and passes launch direction and owner.
3. `RocketProjectile` applies `gravityScale` of `Physics.gravity` each `FixedUpdate` and
   rotates the rocket to follow its velocity, so the shot arcs and noses over.
4. It explodes on collision or lifetime expiry, detaching the smoke trail first so the
   trail fades instead of disappearing with the projectile.
5. Unique Rigidbodies inside the radius receive a shaped impulse plus a torque.
   Direction is measured from an origin sunk by `upwardsModifier`, so a body resting at
   the blast height is lifted rather than driven into the ground. Kinematic bodies are
   skipped, and `FreezeRotation` bodies take the impulse without the spin.
6. Affected `StunnableActor` components arm blast-fall tracking.
7. After becoming airborne and landing, stun duration is derived from fall height.
8. `ExplosionEffect` spawns the cosmetic layers, `CameraShake.ShakeAt` adds distance-scaled
   shake, and `ExplosionAudio` plays a pitch-varied synthesised boom.

### Dummy manipulation

1. `DummyInteraction` finds the closest `PhysicsDummy` in range.
2. Grab makes its Rigidbody kinematic and disables its root collider.
3. `FixedUpdate` moves it toward a player-relative hold point.
4. Drop or throw restores physics and optionally adds launch velocity.

## Current coupling and constraints

- Several systems locate the player by the exact GameObject name `Player`.
- Procedural animation relies on child names such as `Body`, `Head`, `HipL`, and `ShoulderR`.
- `ClayRigDriver` deliberately preserves that legacy contract: it reads those hidden
  pivots after other animation scripts run, then applies their root-space deltas to
  `BodyBone`, `HeadBone`, `ArmL/R_Bone`, and `LegL/R_Bone` under `ClayVisual`.
- The editable character source is `Client/Docs/Project/SourceModels/ClayHumanoid/ClayHumanoid.blend`;
  `create_clay_humanoid.py` builds rounded source forms, voxel-fuses and smooths them,
  then regenerates `Assets/Models/Characters/ClayHumanoid.fbx`.
- Weapon ownership relies on `WeaponSocket` and `MeleeWeaponSocket` hierarchy names.
- Input is read directly from `Keyboard.current` and `Mouse.current`.
- UI prompts use immediate-mode `OnGUI` methods distributed across components.
- `ForestBackdropBuilder` is the only editor-time content generator. It is deliberately
  kept out of the runtime flows: it has no `Awake`/`Update`, strips the collider from
  every shape it creates, explicitly disposes its generated custom meshes during a
  rebuild, and only ever deletes its own `Generated` child, so
  hand-placed objects parented under `ForestBackdrop` survive a rebuild.
- `CameraShake` uses `[DefaultExecutionOrder(200)]` because `CameraPerspectiveController`
  assigns the camera transform outright in its own `LateUpdate`. Shake must be layered
  after that write, never before it.
- `FxPart` is configured after `AddComponent`, so it exposes an explicit `Begin()` instead
  of initialising in `Awake` (which runs too early) or `Start` (which would render one
  frame at default scale). `ExplosionEffect.Play` calls `Begin()` on every part it built.
- Effect colour is written through a `MaterialPropertyBlock`, so the shared FX material
  assets are never instanced or mutated at runtime.
- `WeaponAiming` excludes the shooter's own hierarchy from the aim raycast. The
  third-person ray passes through the player, and a held weapon is parented to them, so
  both share the ignored root. With no hit, the aim point falls back to a far point along
  the ray so the shot still travels in the aimed direction.
- The forest backdrop is collider-free, so it is invisible to the aim raycast; aiming at
  a tree resolves to the far fallback point rather than the tree.

Renaming objects or changing a character hierarchy can therefore break behavior
without producing a compile error. Future rig/model replacements should update the
existing binding layer rather than expanding string-based lookup.

## Recommended evolution

1. Introduce an explicit player/character reference service or serialized bindings.
2. Define an input abstraction backed by the existing Input Actions asset.
3. Separate inventory/weapon ownership from individual weapon scripts.
4. Move prompts and status displays to a single UI presenter.
5. Define combat outcomes: stun-only, damage/health, or both.
6. Add EditMode tests for calculations and PlayMode tests for interaction flows.
