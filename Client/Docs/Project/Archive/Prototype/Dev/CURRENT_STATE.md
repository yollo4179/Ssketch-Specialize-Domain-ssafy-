> ⚠️ **아카이브 — 프로토타입 기준 문서입니다.**
> 이 파일은 팀 저장소 이전의 단독 프로토타입 워크스페이스
> (`Assets/Scripts/`, `SampleScene.unity`)를 기준으로 작성됐습니다.
> **여기 적힌 파일 경로·클래스 이름은 현재 저장소에 존재하지 않을 수 있습니다.**
> 현재 상태는 `Client/Docs/Project/Dev/CURRENT_STATE.md`, 클라이언트 구조는
> `Client/Docs/`, 서버는 `Server/docs/`를 보십시오.
> 원본 위치: `specialized_project/ProjectDocs/` (2026-09-07 이관)

# Current Implementation State

Last reviewed: 2026-08-21

## Confirmed working structure

- Unity project opens with `SampleScene` as the only enabled build scene.
- The live scene contains one player, one training dummy, three V1 clay wandering dummies,
  two V2 clay wandering dummies, one anime-girl dummy, one grey mannequin dummy,
  two tasers, two clubs, one bazooka, and three blast crates.
- `Assets/Scripts/` holds twenty-two scripts: twelve gameplay scripts at the root,
  `Environment/ForestBackdropBuilder`, eight under `Combat/`, and the editor-only
  `Editor/CottageBuilder`. All are referenced by a scene object, a prefab, or another script.
- The live Unity Console has no current game-code errors.

## Characters in the scene

Four character models coexist, all driven by the same `ClayRigDriver` seven-bone contract
and all carrying an identical component set, so every one of them wanders, stuns, can be
grabbed, and takes blast knockback.

| Model | FBX | Verts | Used by |
|---|---|---|---|
| Clay V1 | `ClayHumanoid.fbx` | 16,812 | Player, `WanderingCloneDummy` ×3 |
| Clay V2 | `ClayHumanoidV2.fbx` | 12,376 | `ClayDummyV2_1`, `ClayDummyV2_2` |
| Anime girl | `AnimeGirl.fbx` | 95,240 | `AnimeGirlDummy` |
| Grey mannequin | `HumanBase.fbx` | 18,057 | `HumanBaseDummy` |

- All four are interchangeable: their rigs share the same seven bone names and hierarchy,
  so swapping a character means replacing its `ClayVisual` subtree and nothing else.
- `TrainingDummy` is still the original primitive construction and uses none of them.
- Editable sources live under `Client/Docs/Project/SourceModels/`. The clay models each have their
  own generator script; the two downloaded models share
  `Client/Docs/Project/SourceModels/rig_humanoid.py`, which rigs any unrigged humanoid to the
  contract by measuring its geometry.
- The anime girl uses six URP materials under `Assets/Materials/Characters/`, built from
  BaseColor plus normal maps capped at 2048. The glTF roughness maps are deliberately
  unused: URP expects smoothness in an alpha channel, not a packed green channel.

## Movement — first-person body yaw locks to the camera

- **`PlayerController` no longer rotates the body toward movement direction while in
  first person.** Fixed 2026-08-26 after the user reported bazooka shots going wildly
  left while running backward in first person. Root cause: the body-rotation code ran
  unconditionally in both view modes, turning the body to face `moveDir` (camera-relative
  movement direction) — correct for third person, but in first person the held weapon
  (muzzle) is rigidly parented to this same body, while the *camera* yaws independently
  from mouse look alone. Backpedaling (S while looking forward) spun the body up to 180°
  away from where the camera looked, swinging the muzzle out to the side. Quantified live
  in Play Mode at a 4m target: up to **24° off**, consistently to one side for the whole
  turn (matches "always left" — depends on which way the 0→180° slerp happens to travel).
- Fix: while `CameraPerspectiveController.IsFirstPerson` is true, the body's yaw is set
  directly to the camera's own yaw every `FixedUpdate` (`rb.MoveRotation(Quaternion.Euler(0,
  cameraYaw, 0))`), moving or not — not just while there's movement input, so mouse-look
  alone (no WASD) also keeps the body/weapon facing the camera correctly. Third person is
  completely unchanged (still the original moveDir-slerp turning, unaffected by this).
- **Live-verified with real elapsed gameplay time**, not a single-frame check: queued a
  real held-S key event, let real seconds pass (player ran backward ~19m), then confirmed
  the body's yaw had stayed at exactly the camera's yaw (0°) the whole time — before this
  fix it would have drifted to ~180°. Fired a shot from that post-run state: landed within
  0.9° of the camera's forward direction. Re-checked third person separately with the same
  held-S test: body correctly turned to face the movement direction (180°) as before,
  confirming that path is untouched.

## Movement

- `PlayerController` now has separate `walkSpeed` (4.2) and `runSpeed` (9), replacing the
  single `moveSpeed`. Walking is the default; holding **Left Shift** switches to running
  (`IsRunning` property). Values are derived from the scene's previously tuned
  `moveSpeed: 6` (not the script's old default of 5): walk = 6 * 0.7, run = 6 * 1.5.
- The old `moveSpeed` field was removed. `Player`'s serialized `moveSpeed: 6` line in
  `SampleScene.unity` is now an orphaned entry Unity ignores on load — harmless, but the
  next Editor session that saves the scene will drop it from the YAML.
- `WanderDummyAI.moveSpeed` (4.2 on all four dummy prefabs, unchanged) already equals the
  new player walk speed; wandering dummies are assumed to be carrying a drawing and were
  intentionally left walk-paced rather than given a run mode.
- While running, grounded, and actually moving, `PlayerController` triggers
  `RunDustEffect.Spawn` at the ground contact point every `runDustInterval` (0.15s). Each
  call launches a 4-puff burst kicked backward (opposite `moveDir`), sideways-scattered,
  and upward with a fast initial velocity that heavy drag bleeds off quickly — a snap-out-
  and-fade kick, not puffs that appear in place and drift (that read as footprints, not
  motion). Built the same way as `ExplosionEffect` — primitive spheres driven by
  `FxPart` — with the material created at runtime in code (`Shader.Find("Universal
  Render Pipeline/Lit")`, alpha-blended, tinted tan) rather than an authored `.mat`
  asset, so it needed no Inspector wiring. No dust while walking, jumping, airborne, or
  standing still.

## Camera

- `CameraPerspectiveController` third person orbits `thirdPersonOffset` around the
  player using its own `thirdPersonYaw`/`thirdPersonPitch` state (initialised from the
  player's starting facing). **This orbit angle is intentionally never derived from the
  player's body rotation** — turning via WASD (which rotates the player body to face
  `moveDir`, per `PlayerController`) does not move the camera at all.
- **`thirdPersonYaw`/`thirdPersonPitch` now follow raw mouse movement every frame**
  (changed 2026-08-26, at the user's request — "마우스가 움직이는대로 조준하고 화면 전환이
  되는건 힘들어?"). Previously this only changed while holding the **middle mouse
  button**; that gate is gone, so third person now behaves like first person's look —
  the cursor is locked and hidden continuously in both view modes (`SetFirstPerson` sets
  `Cursor.lockState = Locked` regardless of which mode it's switching to; `Awake` also
  locks it immediately at startup, since the scene starts in third person and
  `SetFirstPerson` is never called until V/C is first pressed). Pitch is still clamped to
  `thirdPersonMinPitch`/`Max` (-85/85, wider than first person's -75/75 — capped short of
  +/-90 because `Quaternion.LookRotation` degenerates when the camera-to-target direction
  is parallel to `Vector3.up`).
- WASD movement direction is unaffected by any of this — `PlayerController` still reads
  `Camera.main.transform.forward`, so it simply moves relative to wherever the camera
  currently happens to be pointed.
- Mouse wheel zooms in third person as before: scales `thirdPersonOffset`'s whole length
  (height and back-distance together) by a `zoomMultiplier` clamped to
  `minZoomMultiplier`/`maxZoomMultiplier` (0.5-2.2), `zoomSensitivity` (0.0012) applied per
  raw wheel-delta unit. No smoothing/lerp on the multiplier itself — the existing position
  blend (`followSharpness`) is what makes the zoom feel eased rather than snapping.
- First person is unchanged: mouse delta drives yaw/pitch directly, cursor always locked.
- **`WeaponAiming` no longer distinguishes first/third person at all** — both aim through
  the screen-centre crosshair now (`WeaponAiming.GetAimScreenPoint()` takes no
  parameters). The old cursor-position-based third-person aim, and the yellow
  cursor-crosshair `BazookaWeapon` used to draw for it, are both gone;
  `CameraPerspectiveController`'s centred "+" reticle is now shown in both modes instead
  of just first person. `TryResolveAimPoint`/`ResolveLaunchDirection` (see "Weapon
  aiming" below) are otherwise unchanged — the third-person camera-to-muzzle parallax
  fallback still applies the same way, since it was never about cursor vs. centre, only
  about the camera's position relative to the muzzle.
- Live-verified 2026-08-26: cursor confirmed `Locked`/hidden in third person immediately
  at Play Mode start (no button held); `GetAimScreenPoint()` confirmed to return exact
  screen centre; a bazooka shot fired via the live aim/launch pipeline landed within
  0.00° of `Camera.main.transform.forward` when measured atomically (Screen.width/height
  were observed to fluctuate between separate calls in this live-edited Editor session —
  an environmental artifact of the window being resized during testing, not a bug — so
  this measurement was taken reading everything within a single call to avoid that).
  Mouse-delta-driven continuous camera rotation itself could not be puppeted through MCP's
  `execute_code` (queued input deltas get consumed before the next real frame reads them
  from outside the normal player loop) — verified structurally by reading the compiled
  `Update()` logic instead, consistent with the confirmed-working first-person path it now
  mirrors.

## Day/night and painting-station ownership

- `DayNightController` (singleton via `Instance`) holds a single `IsNight` bool — pure
  state, no lighting/skybox change yet, no automatic timer. Toggled only by
  `DayNightButton.Press()`.
- `PaintingEasel.CanInteract` is `isOwnedByPlayer || (DayNightController.Instance != null
  && DayNightController.Instance.IsNight)` — during the day, a station only responds to E
  if it's the one marked `isOwnedByPlayer`; at night, any station does. This is a
  single-player-prototype stand-in for real per-player ownership: exactly one of the four
  `KeyArtVillageStagingBuilder`-placed stations (`PaintingStation_1`) has
  `isOwnedByPlayer = true`; the other three are locked out until night.
- If `DayNightController.Instance` is null (no controller in the scene, or it hasn't run
  `Awake` yet), `CanInteract` falls back to "day" behaviour (only the owned station
  works) — a missing controller fails toward the more restrictive state, not the more
  permissive one.
- **`DayNightController` now actually changes the environment, not just internal state.**
  User asked directly ("버튼 눌러도 배경이 안바뀌는데?") after finding the button toggled
  state/ownership but the world looked untouched. `Toggle()` now sets a 0→1
  `transitionTarget`; `Update()` moves `transitionT` toward it over `transitionDuration`
  (3s default) via `Mathf.MoveTowards`, applying the lerped values every frame
  (`ApplyLighting`) rather than snapping instantly. Two things are driven: the skybox
  (`_SkyTint`/`_GroundColor`/`_Exposure`/`_AtmosphereThickness` on a **runtime clone** of
  whatever `RenderSettings.skybox` was at `Awake` — never the shared `Skybox_ForestSky.mat`
  asset on disk) and the directional sun light's color/intensity
  (white/2.0 by day → dim blue/0.12 by night). Day defaults are the asset's own authored
  values, so `t=0` matches the pre-existing look exactly, no snap at startup.
  `DynamicGI.UpdateEnvironment()` is called periodically while transitioning (throttled to
  ~10/sec, plus once on completion) so skybox-sourced ambient light
  (`RenderSettings.ambientMode == Skybox`) actually follows along instead of staying baked
  at the initial probe.
- **Live-verified in Play Mode (2026-08-26)**, in real gameplay time (not a manual
  single-frame call): toggling to night and waiting past `transitionDuration` landed
  exactly on the night target values (`_SkyTint (0.04,0.06,0.14)`, `_Exposure 0.2`), and
  toggling back landed exactly back on the original day values, both via the real
  `Update()` loop. Also confirmed directly at `t=0/0.5/1` that the lerp math is correct
  and that the original `.mat` asset on disk is untouched by any of this (the clone-first
  approach works). Not yet seen with human eyes — numeric/state confirmation only.
- This exists as pure C# logic regardless of whether the arena layout tool has been run;
  the actual stations/button placement is still gated on running
  `Tools > Environment > Stage Key Art Village` (see the note at the top of
  `KeyArtVillageStagingBuilder.cs`).
- **Painting-station facing and the drawing pipeline are now confirmed live in Play Mode**
  (2026-08-26, via a working Unity MCP connection — see `HANDOFF.md`), not just read from
  code: all four canvases' `transform.forward` point outward (`dot = 1.00` against their
  own radial direction) after the `KeyArtVillageStagingBuilder.cs:205` sign fix, and
  `PaintingEasel`/`CanvasPainter`'s core loop was driven directly in a live Play session —
  entering/exiting the painting state (locks/unlocks `PlayerController`, toggles
  `AnyPaintingActive`), selecting a palette color, and stamping — all produced the
  expected result (correctly colored, correctly placed `PaintStamp` children on the
  canvas). Confirmed with the camera aimed via first person (deterministic screen-centre
  aim); third-person's cursor-based aim (`WeaponAiming.GetAimScreenPoint(false)`) was
  **not** exercised this way — simulating a real mouse-cursor position through Unity's
  Input System from a headless MCP call did not take effect, so that path is still
  code-reasoned only, not live-verified.
- **Drawing is now a real click-and-drag stroke, not single-click stamping.**
  `CanvasPainter` tracks the mouse-aim's canvas-local hit point frame to frame while the
  left button is held (`hasStrokeAnchor`/`lastStrokeLocalPos`); a single click still
  leaves one dot, but holding and dragging fills the path between the previous and
  current aim point with stamps every `strokeSpacing` (0.025 local units) apart via
  `StampAlongPath`, so a fast drag between two `Update` frames doesn't leave a gap. The
  raycast/bounds-check logic that used to be inline in a single-shot `TryStamp()` is now
  `TryGetCanvasHit(out Vector3 localHit)`, reused by both the tap and drag paths.
  Live-verified in Play Mode (2026-08-26): a simulated drag from local `(-0.3,-0.2)` to
  `(0.3,0.25)` produced exactly 30 stamps at a uniform 0.025 gap, endpoints matching the
  requested path; a single tap produced exactly one stamp.
- **The canvas starts blank now — the old placeholder "painting" is gone.**
  `BuildEaselPrefab()` used to also call `BuildPainting(canvasPivot)`, which built a
  pre-painted sky/hill/sun (`PaintSky`/`PaintHill`/`PaintSun`) at local z=0.045 — *in
  front of* the actual paintable `Canvas` (z=0.03), left over from before
  `CanvasPainter` existed (2026-08-24 key-art mockup pass). Once real player drawing was
  added, this opaque placeholder sat between the camera and the real canvas surface and
  visually blocked it. User reported it directly ("이상한 그림이 앞을 가려서 그림을 제대로
  그릴 수가 없어"). Removed the call and the now-dead `BuildPainting` method entirely;
  `CanvasPivot` now only has `CanvasFrame`/`Canvas` children. Live-verified in Play Mode
  (2026-08-26) on all four stations.
- **`AutoStageOnScriptReload`'s corruption bug (fixed 2026-08-26) — was NOT fully
  reliable, reproduced three separate times same day**: after a script recompile, the
  scene's `PaintingStations` group would sometimes hold four `PainterEasel`-named objects
  all sitting at the exact origin `(0,0,0)` instead of the expected named/positioned
  `PaintingStation_1..4` ring — i.e. `PlaceFourPaintingStations`'s loop instantiated all 4
  prefab copies but none of the post-instantiation customization (rename, reposition,
  rotate, ownership) took effect on any of them. Calling
  `KeyArtVillageStagingBuilder.Stage()` directly (outside the `[DidReloadScripts]`
  callback) always fixed it immediately, pointing at the callback's timing itself.
  Suspected cause: `BuildEaselPrefab()` re-saves the same prefab asset
  (`PainterEasel.prefab`) on every call, and instantiating from a prefab it just rewrote,
  from inside `[DidReloadScripts]` specifically, seems to race with Unity's own reimport
  of that asset. **Fix**: `AutoStageOnScriptReload` now only queues
  `EditorApplication.delayCall += RunDeferredAutoStage`, so the actual `Stage()` call runs
  on the next editor tick after the reload has fully settled, instead of inline inside the
  callback. Live-verified working automatically (no manual re-run needed) after this fix.
  If this class of bug ever recurs even with the delay, the next thing to try is caching/
  reusing the prefab asset instead of rebuilding it on every `Stage()` call.

## Theft, alarm, and thief detection (SSketch build order milestone 3)

- **Design judgment calls made with the user before building this** (완전판 §7.1 flags
  both as genuinely undecided in the source document): (1) a report/catch counts on
  **stun OR blast-knockback/tumbling** disrupting the carrier, not stun alone — otherwise
  the rank-inverted "worse rank → better item" odds hand weaker players items (pistol
  stagger, RPG/mount knockback) that literally cannot trigger a catch, fighting the
  catch-up design; (2) a disrupted carrier **always** drops the painting (not the source
  doc's own probability-based suggestion) — simpler and more predictable, and this
  applies to carrying *any* painting, not just a stolen one.
- **Stealing**: `DummyInteraction`'s existing F-to-grab now branches — grabbing a
  `Painting` whose `ownerLabel` isn't `"Player"` requires **holding** F for
  `stealHoldDuration` (1s) instead of a single tap; the prompt counts down
  ("Hold F : Steal … (Ns)"). Completing the hold calls the same `TryGrab()` every other
  `Carryable` already used and raises a break-in `AlarmToast`
  ("Break-in! Someone is stealing from &lt;owner&gt;'s house."). Grabbing your own
  painting, or a dummy, is still an instant tap as before.
- **Carrying effects**: `DummyInteraction.IsCarryingPainting` (static, true while the held
  `Carryable` is any `Painting`) drives two things elsewhere: `PlayerController` applies a
  `paintingCarrySpeedMultiplier` (0.9 — 완전판 §7.3's own 10%-slower placeholder) to
  walk/run speed, and `BazookaWeapon`/`HitscanGun`/`PickupStunWeapon` all refuse to
  fire/attack while it's true (alongside the existing `PaintingEasel.AnyPaintingActive`
  check) — "소지한 아이템을 사용할 수 없습니다."
- **Detection**: `Painting.StolenHoldSeconds` accumulates every frame it's held by
  anyone other than its owner (reset only when it's actually delivered back to its own
  owner's house — see `Painting.SetHouse`). `DummyInteraction.CheckCarryDisruption` runs
  every frame: the instant the carrier's own `StunnableActor.IsStunned` or
  `IsPhysicsTumbling` edge-triggers true while carrying a painting, it drops
  unconditionally, and if `StolenHoldSeconds >= theftDetectionSeconds` (2s) and the
  painting wasn't the player's own, raises a "Caught!" `AlarmToast` — this is the
  "catch the thief" flow, auto-firing rather than needing a separate report button since
  there's no second player in this single-player prototype to actually press one.
- **New `Assets/Scripts/Environment/AlarmToast.cs`**: a brief on-screen banner
  (self-initializing singleton, same pattern as `InteractionPromptManager`) for both
  notifications above. In real multiplayer these would target the specific
  affected/reporting player; here they just show on the current player's own screen —
  representing what the real recipient would see, not a finished multiplayer target.
- **Test fixture, since there was no "someone else's painting" to test against**:
  `KeyArtVillageStagingBuilder.PlaceTestPaintings` (new `Stage()` step) drops one
  pre-painted `Painting` directly into each of the three unowned houses via
  `House.ReceivePainting`, named/owned after the cottage (e.g. `"Cottage_North"`) so
  `DummyInteraction` treats picking them up as theft. Deliberately does **not** change the
  house's own `ownerLabel` (stays empty, preserving the grey "unowned" flag from
  milestone 1) — these are test fixtures standing in for a future real player, not a real
  assignment. Idempotent (destroys and rebuilds by name on every `Stage()` re-run).
- **Two real bugs found and fixed while wiring this up, not just the theft feature
  itself**:
  1. `House.ReceivePainting` crashed (`UnassignedReferenceException` on `displaySlot`)
     when called from `PlaceTestPaintings` — an Edit-mode editor-tool context where
     `House.Awake()` had never run (the same Edit-mode-`AddComponent`-doesn't-call-`Awake`
     quirk from milestone 1, now with a concrete failure, not just a "don't expect to see
     it" caveat). Fixed by extracting `Awake`'s body into an idempotent
     `EnsureInitialized()` called from every public `House` entry point
     (`ReceivePainting`, `SetOwner`), not just `Awake`. Idempotency itself needed a second
     fix: checking a plain `bool` field doesn't survive a script recompile (not
     serialized), which would have silently added a second trigger collider and a second
     flag on every future auto-stage re-run — switched the guard to checking whether the
     `SphereCollider` it adds already exists (real, persistent state), and separately
     re-links the cached `flagRenderer` on every call so color updates (`SetOwner`) keep
     working after a recompile even on the fast path.
  2. `BazookaWeapon.PickUp` was the one pickup script that never gained the
     "don't set velocity on an already-kinematic body" guard `PickupStunWeapon`/
     `HitscanGun` already had (from earlier this session) — caught live via a real
     "Setting linear velocity of a kinematic body is not supported" console warning
     during testing, not by inspection. Fixed to match the other two.
- **A new testing-methodology finding**: a sustained multi-frame key **hold** (as opposed
  to a single tap) cannot be reliably simulated via MCP `execute_code` across separate
  tool calls — `Keyboard.current.fKey.isPressed` reverted to `false` almost immediately
  after being queued in every careful, isolated retry, even though real frames were
  confirmed still advancing (`Time.frameCount` jumped by hundreds during the same wait).
  Worked around by driving the real private `DummyInteraction.HandleNotHolding(bool, bool)`
  method directly via reflection in a tight loop within one `execute_code` call — still
  the actual production method, not a reimplementation — which correctly reproduced the
  exact threshold behavior (170 iterations × ~0.0053s `Time.deltaTime` ≈ the 1s
  `stealHoldDuration`) and triggered the grab + alarm exactly as designed.
- **Live-verified in Play Mode, full cycle, more than once**: stole a test painting
  (hold-timer method driven directly, confirmed break-in alarm), then stunned the player
  while carrying — confirmed unconditional drop and the "Caught!" alarm, with
  `StolenHoldSeconds` well past the 2s threshold at disrupt time. Repeated the full
  steal→disrupt→caught cycle a second time on a different test painting with a
  completely clean console throughout (zero errors or warnings) after the two bug fixes
  above. The specific "disrupted under the 2s threshold → drops silently, no 'caught'"
  branch was **not** empirically isolated (the harness's round-trip overhead kept pushing
  `StolenHoldSeconds` well past 2s before a disrupt could be applied) — verified by
  reading the simple, unambiguous conditional instead.

## Day/night/morning phase cycle (SSketch build order milestone 2)

- **New `Assets/Scripts/Environment/PhaseController.cs`** replaces
  `DayNightController`'s manual bool toggle with a real, ticking phase cycle: Day
  (점심/drawing) → Night (저녁/mayhem) → Morning (아침/review) → Day again, each phase's
  length `ratio * baseSecondsPerRatioUnit` (완전판 §7.3's own formula; ratio 2:3:1, base
  60s — both the ratio and the 60s base are the design doc's own current placeholder
  values, not something decided here). Self-initializing singleton (creates its own
  GameObject on first `Instance` access, same pattern as `InteractionPromptManager`) —
  deliberately **not** placed by the editor staging tool, since it needs to be ticking
  from scene start regardless of whether that tool has run this session (see the
  `autostage-hook-unreliable` project memory for why that tool's timing isn't trusted
  blindly).
- **`PaintingEasel.CanInteract` now also requires the Day phase** — drawing is day-only;
  the existing day/night ownership relaxation (day: owned station only, night: any
  station) still exists underneath this for a future sabotage verb on someone else's
  canvas at night, but currently nothing can be started at a station outside Day at all.
- **완전판's automatic day-end rule is implemented, not just the manual milestone-1
  trigger**: when Day ends (timer hits zero, or `PhaseController.AdvancePhase()` is
  called early — see below), `PhaseController.EndDayPhase` force-finishes any
  still-open painting session (`PaintingEasel.ForceFinishIfPainting`) and then sweeps
  *every* `Painting` in the scene straight to its owner's `House`
  (`House.ReceivePainting`, matched by `Painting.ownerLabel` via the new
  `House.FindByOwner`) — regardless of whether the player ever carried it there
  themselves. A painting already manually delivered during the day is a no-op (already
  matches `CurrentHouse`). This bypasses the physical trigger-zone delivery entirely
  (teleports directly), which is correct here — 완전판 says the transfer is automatic,
  not something requiring the painting to physically reach the door.
- **`DayNightController` is now driven by `PhaseController`, not pressed directly**:
  `PhaseController.SyncDayNightController` calls `Toggle()` whenever `IsNight` should
  change to match the current phase (`true` only during Night; Morning uses the same
  lighting as Day). `DayNightController`'s own `OnGUI` display was removed (superseded
  by `PhaseController`'s richer one — see below); its lighting-lerp logic is unchanged.
- **`DayNightButton`'s E-prompt now means "skip to next phase"**, not "toggle day/night"
  — `Press()` calls `PhaseController.Instance.AdvancePhase()` directly. Its prompt label
  names the actual upcoming phase (`PhaseController.PeekNextPhaseLabel()`) rather than a
  hardcoded "Night"/"Day", since the target now cycles through three phases, not two.
  This remains a manual override/testing tool sitting on top of the real timer, not the
  primary way phases advance.
- **Visible progress**: a persistent top-centre HUD (`PhaseController.OnGUI`) shows
  `Round N · <Phase> (<what it means>) · MM:SS`, colour-coded per phase (warm yellow
  day, cool blue night, soft pink morning). Morning's label explicitly says "not
  implemented yet" — there's no scoring/review UI behind it, that's milestone 4.
- **Live-verified in Play Mode, the actual transition logic not just the timer math**:
  confirmed Day starts at round 1 with 120s remaining and drawing enabled; started a
  painting session and left it open; called `AdvancePhase()` to simulate the Day timer
  expiring — confirmed the open session was force-finished, exactly one `Painting` was
  created, and it was immediately delivered to the player's house at the exact display
  slot position, all before the phase itself finished flipping to Night (180s, lighting
  synced to night, drawing now blocked even at the owned station). Advanced twice more
  (→ Morning, 60s, lighting back to day; → Day, round incremented to 2, drawing enabled
  again) and confirmed `DayNightButton.Press()` correctly triggers the same skip with the
  correct next-phase label. Console clean throughout, no new errors or warnings.

## Paintings and houses (SSketch build order milestone 1)

- **A finished painting is now a real, physical, carryable object.** New
  `Assets/Scripts/Environment/Painting.cs`. When the player leaves painting mode
  (`PaintingEasel.StopPainting`), `CanvasPainter.FinishPainting` lifts the easel's current
  `CanvasFrame`/`Canvas` (with whatever's stamped on it — a blank canvas is a valid
  Painting, matching the design doc's "백지 전략" allowance) into a standalone
  `Painting (<owner>)` GameObject with its own `Rigidbody`/`BoxCollider`/`Carryable`, gives
  it a small pop-off-the-easel impulse, and **rebuilds a fresh blank canvas** in the
  easel's `CanvasPivot` so the station is immediately paintable again (`CanvasPainter`'s
  `canvas` field is repointed to the new one). This is an **interim trigger** — the design
  doc's real rule is paintings move home automatically when the day phase ends, which
  needs the phase-timer milestone (build order item 2) that doesn't exist yet.
- **`PhysicsDummy` renamed to `Carryable`** (`Assets/Scripts/Carryable.cs`, file+class
  renamed together with its `.meta` so existing dummy prefabs keep resolving the same
  component by GUID) and gained one field, `IsHeld`, set by `DummyInteraction` while
  grabbed. `DummyInteraction` (grab/carry/push/throw on F/Q/R) now finds/holds *any*
  `Carryable`, not just the wandering dummies it originally targeted — a `Painting` is
  grabbed, carried, and thrown through the exact same code path, which is also what the
  night-phase theft interaction (build order item 3) will reuse rather than getting its
  own carry system.
- **Houses**: new `Assets/Scripts/Environment/House.cs`, attached to each of the four
  arena cottages by `KeyArtVillageStagingBuilder.AssignHouses` (part of `Stage()`,
  idempotent — reuses an existing `House` if already present rather than adding a
  second). Whichever cottage sits in the same direction from the arena centre as
  `PaintingStation_1` (the player's owned station) is marked the player's house
  (`ownerLabel = "Player"`); the other three stay unowned, ready for real player slots
  once multiplayer exists. Each house builds its own dedicated `SphereCollider` trigger
  zone (radius 4, centred just outside the door) at runtime — **deliberately never the
  cottage's existing solid wall `BoxCollider`**, since reusing that and flipping it to a
  trigger would silently make the walls non-solid — plus a small coloured flag (green =
  owned, grey = unowned) built the same runtime-material way `CanvasPainter`'s stamps are.
  A non-carried `Painting` resting in the zone snaps to a `displaySlot` just outside the
  door and is marked delivered (`Painting.CurrentHouse`); picking it back up (any
  `Carryable` grab) clears that the moment a real frame runs, ready to be delivered
  somewhere else — the reusable "deliver a painting" mechanic milestone 3 (theft) will
  drive, not a separate system.
- **A real Unity engine quirk caught live, not guessed**: `House.Awake()` (which builds
  the trigger collider and the flag) does **not** run when `AddComponent<House>()` is
  called from an Edit-mode editor script — confirmed by adding a throwaway test
  GameObject and finding zero children/extra components immediately after `AddComponent`.
  It **does** run normally the moment Play Mode starts (Unity's own domain reload/Awake
  pass covers every active component in the scene, including ones added in Edit mode).
  Practical effect: none for actual gameplay, but don't expect to see a `House`'s flag/
  trigger by inspecting the scene in Edit mode right after running the staging tool —
  check in Play Mode, or after actually saving and reloading the scene.
- **Live-verified in Play Mode, full loop**: painted two stamps at `PaintingStation_1`,
  stopped painting (produced exactly one `Painting`, easel's canvas swapped to a fresh
  empty one), grabbed the painting, carried it to the player's house
  (`Cottage_East`), dropped it, and confirmed it snapped exactly onto `displaySlot` and
  `CurrentHouse` was set. Re-grabbed the now-delivered (kinematic) painting to confirm
  theft-readiness — this surfaced and fixed two real bugs: (1) `House.Deliver` set the
  transform position but the still-non-kinematic Rigidbody let gravity pull it straight
  back off the slot the next physics step — fixed by making a delivered painting
  kinematic (matches the "on display" state; `DummyInteraction.TryGrab` already sets
  `isKinematic` itself regardless of prior state, so a later grab is unaffected); (2)
  grabbing an already-kinematic (displayed) painting logged a Unity warning from setting
  velocity on a kinematic body — fixed by only clearing velocity when not already
  kinematic, matching the guard `PickupStunWeapon.Start()` already uses. Final pass:
  clean console, zero warnings.
- **Not yet done**: `HouseDoor` is not wired to the cottages (their `Door` child is a
  static decorative box, not a hinge-pivoted swinging panel — wiring it properly needs a
  `CottageBuilder`-level change, out of scope for this milestone); the pop-off-the-easel
  impulse's exact landing spot hasn't been tuned/checked against the easel's own physical
  legs (it settled without incident in testing but wasn't specifically checked for
  clipping); non-player houses have no in-game way to receive a painting yet since
  there's no second player to draw one.

## Weapon pickup swapping

- **Picking up a weapon while already holding another now swaps instead of silently
  doing nothing** (changed 2026-08-26, at the user's request). Previously
  `BazookaWeapon.PickUp`/`HitscanGun.PickUp`/`PickupStunWeapon.TryPickUp` each returned
  early if either `WeaponSocket` (main hand: bazooka/rifle) or
  `ShoulderR/MeleeWeaponSocket` (taser/club) was already occupied — standing over a
  second weapon and pressing E did nothing, with no feedback.
- New `Assets/Scripts/HeldItemUtility.cs`: an `IHeldItem` interface (`void Drop()`,
  implemented by all three pickup scripts — their existing `Drop()`/equivalent methods
  were just made `public`) plus a static `HeldItemUtility.DropCurrentlyHeld(player)` that
  checks both sockets and calls `Drop()` on whatever `IHeldItem` occupies either one. Each
  pickup method calls this once, unconditionally, before occupying its own socket —
  replacing the old early-return guards entirely.
- Works across all combinations: main-to-main (bazooka → rifle), main-to-melee
  (rifle → taser), and melee-to-melee (taser → club) all correctly drop the old item and
  equip the new one. Live-verified in Play Mode via the real `PickUp`/`TryPickUp` methods
  (not just reading code): chained bazooka → rifle → taser → club, confirming after each
  step that the previous item's `held` flag went false and it was unparented (dropped),
  while the new item's `held` went true. Console clean.

## Interaction prompts

- **`InteractionPromptManager`** (new 2026-08-26, self-initializing singleton — no scene
  placement needed) is now the single place that draws the "E : do X" proximity-invite
  prompt. Every interactable that used to draw its own such box
  (`BazookaWeapon`/`HitscanGun`/`PickupStunWeapon`'s "Pick up ...", `PaintingEasel`'s
  "Start Painting"/"Not your painting", `DayNightButton`, `NukeButton`, `HouseDoor`,
  `DummyInteraction`'s "Grab .../Push") instead calls
  `InteractionPromptManager.Instance.Offer(label, distanceToPlayer, optionalColor)` once
  per frame from its own `Update()` while in range. Only the smallest-distance offer of
  the frame is actually drawn, so standing where two or more interaction ranges overlap
  shows exactly one prompt — whichever is genuinely closest — instead of stacking boxes.
  `Offer()`/`OnGUI()` key off `Time.frameCount` rather than needing an explicit
  clear/reset step, so a frame nothing offers anything correctly shows nothing.
- Labels always name the specific item/target now (added for `DummyInteraction`, which
  previously just said "F : Grab" with no indication of which dummy — now
  `"F : Grab " + dummy.gameObject.name`). The others already named their item
  ("Pick up Bazooka", "Switch to Night", "Open Door", etc.).
- Scripts keep drawing their own OnGUI independently only for **active-state** control
  bars that aren't proximity-triggered — a held weapon's "Aim : Mouse | Fire | Drop",
  painting's "1-5 : Color | Click : Paint | E : Stop", a held dummy's "Drop | Throw".
  Those aren't in the "which nearby thing gets a prompt" competition the manager solves.
- Color is preserved per-offer where it mattered before: `PaintingEasel`'s "Not your
  painting" reason still shows in the same red-orange tint, `NukeButton`'s "LAUNCH NUKE"
  (ready) still highlights differently from "RECHARGING" (not ready). Everything else
  defaults to white.
- **Live-verified in Play Mode**, not just read from code: positioned the player where
  multiple real interactables' ranges genuinely overlapped (confirmed via measured
  distances, not assumed) and read the manager's internal state after a real frame ran.
  Three separate real overlaps all resolved correctly to the closest one: two adjacent
  painting stations (2.3m vs 2.6m apart) picked the closer one; a weapon pickup
  (0.45m away) correctly beat both painting stations (2.3m/2.6m); `TrainingDummy` (2.15m)
  correctly beat a painting station (2.27m) once the weapon was moved out of the test.
  Console clean throughout; player/weapon positions restored afterward (Play Mode changes
  don't persist regardless).

## Weapon aiming

- `WeaponAiming` resolves the shot target by casting from the camera, not the muzzle,
  through the screen centre — the same in both view modes now (see "Camera" above; third
  person used to cast through the mouse cursor before it had continuous mouse-look).
- `BazookaWeapon` (and `HitscanGun`) launch from the muzzle toward that point, so shots
  converge on the crosshair rather than running parallel to it — **except at short range
  in third person**, where `WeaponAiming.ResolveLaunchDirection` falls back to a
  camera-parallel shot instead of converging. Fixed 2026-08-26 after the user reported
  bazooka shots frequently not going where the third-person crosshair pointed: the
  third-person camera sits ~14m from the muzzle (`thirdPersonOffset` (0,7,-12) rotated to
  facing), so converging muzzle-to-aimpoint at anything the crosshair pointed at within
  roughly 10-15m produced a launch direction that could be **170°+ off** from the
  camera's own view direction — effectively firing backward. Quantified live in Play Mode
  before the fix (aim point at distance D from camera, screen-centre aim): D=5m → 175.6°
  off, D=10m → 170.0°, D=15m → 30.1°, D=20m → 6.3°, D=30m → 2.4°. `ResolveLaunchDirection`
  now falls back to firing parallel to the camera's aim ray whenever the naive converging
  direction would deviate more than 35° from it — verified live afterward: D=5m/10m now
  0.0° off (falls back correctly), D=15m+ unchanged (still converges, within threshold).
  First person is unaffected (camera sits at the player's head, a few cm from the muzzle,
  so this rarely engages there).
- Third person shows a yellow crosshair at the cursor while the bazooka is held.
- Camera behaviour, movement, and all other controls are unchanged.
- The rocket arcs: `gravityScale` 0.35 of `Physics.gravity`, applied in `FixedUpdate`,
  with the rocket rotated to follow its velocity. Drop is ~0.3 m at 10 m and ~1.2 m at
  20 m, well inside the 4.5 m blast radius, so no manual lead is needed in the arena.
  There is no ballistic compensation; raising `gravityScale` would require aiming high.
- The rocket carries a `TrailRenderer` smoke trail that is detached on detonation.

## Combat effects

- `RocketProjectile` applies its own blast impulse instead of `Rigidbody.AddExplosionForce`:
  a `falloffPower`-shaped falloff, a direction measured from an origin sunk by
  `upwardsModifier`, and an impulse torque so unconstrained bodies tumble. Player and
  wandering clones set `FreezeRotation`, so they receive the impulse but no spin.
- Detonation spawns `Assets/Prefabs/FX/ExplosionEffect.prefab`, which builds a layered
  blast from primitives: core flash, fireball puffs, embers, rising smoke, a ground
  shockwave ring, tumbling debris, a fading scorch mark, and a short point light.
- Effect parts are animated by `FxPart` and are purely cosmetic: no colliders, no
  Rigidbodies, no shadow casting. They never appear in physics queries.
- `CameraShake` on the Main Camera adds decaying positional/rotational shake with
  distance falloff. It runs at execution order 200 so it layers on top of the camera
  position that `CameraPerspectiveController` writes in its own `LateUpdate`.
- The blast sound is synthesised at runtime by `ExplosionAudio`; the project ships no
  audio asset. Keep the point light near its default intensity — much higher values
  blow out the whole arena.

## Stun tuning

- `StunnableActor.maxLandingStun` is **2 s** (was 5 s). `stunSecondsPerMeter` is 0.8 and
  `minimumFallHeight` 0.5, so landing stun is
  `min(2, fallHeight * 0.8)` — proportional under a 2.5 m fall, capped above it.
- `StunnableActor.ApplyStun(duration, kind)` now also takes a `StunKind` (`Generic` or
  `Electric`), stored as `CurrentStunKind` whenever that call is the one actually setting
  `stunRemaining` (i.e. `duration >= stunRemaining` at the time). Only the taser passes
  `StunKind.Electric`; the club, the rifle, and blast landing stun all stay `Generic`.
- **Blast knockdown is now real physics, not a fake tilt.** `StunnableActor.RegisterBlastImpact`
  (called by `RocketProjectile`/`NukeStrike` before applying their impulse) lifts the
  actor's Rigidbody rotation constraints for the flight (`IsPhysicsTumbling = true`), the
  same way `TrainingDummy` and blast crates were always unconstrained — so the existing
  impulse torque (already gated on `body.freezeRotation` in both weapons, unchanged)
  genuinely spins the player/dummy through the air instead of them flying through the
  air still upright. Constraints are restored the moment `StunnableActor` detects landing
  (or after a 0.25s grace period if the blast turned out too weak/distant to actually
  launch them, or a 10s safety timeout if they never land — e.g. flew off the
  boundaryless arena). `PlayerController`/`WanderDummyAI` both also skip their
  `MoveRotation` turning call while `IsPhysicsTumbling`, not just while `IsStunned` —
  `MoveRotation` ignores rotation constraints, so without that check holding a movement
  key mid-flight would snap the body back upright every physics step and cancel the
  tumble.
- Landing is `StunnableActor`'s existing simple check — grounded again after having been
  airborne, with a 0.15s grace — **not** a velocity-settle wait; an earlier pass added a
  "wait until velocity is low for 0.25s" gate and it was reverted at the user's request
  as not worth the added complexity/lag.
- `StunMotionController` picks up from there via `ConsumeJustLandedFromBlast()`
  (one-shot), and the get-up is now a **two-part** animation, not a single rise from
  wherever physics happened to leave the body:
  1. **Settle** (`blastSettleDuration`, 0.2 s): the root blends from the actual tumbled
     landing rotation into a canonical **face-down prone pose**
     (`Quaternion.Euler(proneFacePitch, yaw, 0)`, yaw preserved from however it landed) —
     so the character always ends up lying face-down before standing, rather than rising
     straight up from an arbitrary/awkward tumble angle.
  2. **Rise** (at least `blastRiseMinDuration`, 1.2 s, or the landing stun's own duration
     if longer): from that prone pose back to standing, with the ground-reach arm push
     described below.
  Both parts are tremor-free (`suppressWobbleForBlastRecovery`, set the instant landing
  is detected and held through both the settle and the rise) — a blast sends someone
  flying, they land, settle face-down, and slowly stand back up, with no
  stunned-trembling phase anywhere in that sequence.
  - **`proneFacePitch` (88°) sign is unverified** — same caveat as before: if the
    character ends up on their back (supine) instead of face-down (prone) once someone
    sees it, negate this value.
  - For a stun with **no** blast flight (taser at melee range, no launch) the fall/rise
    is unchanged from before: lean the root to a fixed ~80° over `knockdownFallDuration`
    (0.3 s), hold for the rest of the stun **with** the standing wobble playing, then
    rise over `knockdownRiseDuration` (0.45 s). Both paths now share the same
    `Falling`/`Down`/`Rising` state machine and interpolation code
    (`knockdownFallStartRotation` is the generalised "start of the fall/settle"
    reference for either path), branching on a `risingIsBlastRecovery` flag rather than
    being two separate code paths.
  Either path only works because `ClayRigDriver` measures every bone pivot (`Body`/
  `Head`/`Hip*`/`Shoulder*`) relative to that same root, so tipping/rotating the root
  carries the whole rig over as one rigid piece without the wobble pivots or
  `ClayRigDriver` needing any changes. Stuns under `knockdownThreshold` (1 s, e.g. the
  club's 0.1 s) skip all of this and keep only the standing wobble.
- While `CurrentStunKind` is `Electric` (the taser) the existing standing-wobble shake
  runs faster and stronger (`electricFrequencyMultiplier` 2.2x, `electricAmplitudeMultiplier`
  1.6x) and a small cyan spark (primitive sphere + point light, ~0.12 s) spawns near the
  character every `electricSparkInterval` (0.18 s) — this stacks with the knockdown lean
  above, so a tased target looks like it's convulsing on the ground.
- During any `Rising` animation (blast get-up or the in-place fake-fall get-up),
  `StunMotionController.ComputeGroundReachRotation` aims the right arm at an **actual
  ground point found by `Physics.Raycast`** beside the character (offset by
  `armReachSideOffset`/`armReachForwardOffset` from `knockdownStandingRotation`, not the
  root's current mid-tumble rotation, so the target stays sensible through the whole
  rise) rather than a fixed made-up angle. The same world point is re-aimed at every
  frame through the root's *current* rotation, so as the body rotates upright the arm
  keeps adjusting to keep pointing at that one spot — like a planted hand staying put
  while the body rotates up around it. The torso also leans forward (`armPushBodyLean`,
  22°). Both are weighted by `Sin(risingProgress * pi)` (zero at both ends of the rise,
  peak mid-way).
  - **Still an approximation, not real IK**: the rig has no elbow, so the "hand" is
    always exactly `RightHandRestOffset`'s length (0.66, taken from
    `PickupStunWeapon`'s measured `MeleeWeaponSocket` offset) from the shoulder — it
    points at the ground point but only touches it if the true distance happens to
    match. No visual confirmation yet that the raycast/offset numbers put the arm
    somewhere that reads correctly at this rig's proportions.
- **The knockdown/prone system moves the root's Y position, not just its rotation.**
  Caught during a numeric review (no live Editor to actually see it): the root pivot sits
  ~1.1m above the ground while standing (matches `StunnableActor.groundCheckDistance`).
  Rotation alone would leave a "prone" character floating at that same 1.1m height
  instead of touching the ground. `CacheLyingHeights()` (called once at the start of any
  `Falling` phase) raycasts down to find the actual ground and records both the current
  (standing) Y and a target `groundY + proneGroundClearance` (0.2, a rough estimate) Y;
  `UpdateKnockdown` blends the root's height between them on the same timeline as the
  rotation, for both knockdown paths (blast-prone and the in-place fake-fall).
  `proneGroundClearance` has not been tuned against how this rig's proportions actually
  look lying down.
- The in-place fall (`StunMotionController`) is triggered by `StunnableActor.ConsumeJustAppliedStun`,
  **not** the stunned/not-stunned transition. That distinction matters: it's the call to
  `ApplyStun` that actually becomes the dominant (longest remaining) stun that triggers a
  fall, regardless of whether the actor was already stunned by something shorter — e.g. a
  club hit (0.1s, below `knockdownThreshold`) followed shortly by a taser shot (3s) still
  falls, because the taser's own `ApplyStun` call is what's checked, not whether `IsStunned`
  flipped from false to true. Gated on `knockdownPhase == None` so a second qualifying stun
  while already down just extends the hold instead of re-triggering the fall from a lying
  pose.
- `RocketProjectile`/`NukeStrike` both check `body.isKinematic` **before** calling
  `StunnableActor.RegisterBlastImpact` — a kinematic body (e.g. a dummy currently grabbed
  via `DummyInteraction`) is skipped entirely rather than having its rotation constraints
  unfrozen and fall-tracking armed with nothing to ever clear it. `DummyInteraction.TryGrab`
  also calls the new `StunnableActor.CancelBlastTracking()` on pickup, for the same reason
  in the other direction (grabbing something already mid-tumble).
- `WanderDummyAI.FixedUpdate` returns immediately while `StunnableActor.IsPhysicsTumbling`
  is true, same as it already does while `IsStunned` — the AI's own steering doesn't fight
  a blast's launch velocity/rotation. `PlayerController` intentionally still allows some
  air-control velocity influence while tumbling (only its rotation call is skipped); that
  asymmetry (player keeps input influence, AI does not) is deliberate.
- Rigidbody `Interpolate` is off for `Player` and all four wandering-clone variants, so
  `StunMotionController`'s direct `transform.rotation` writes have no interpolation to
  fight. `TrainingDummy` is the one exception (`Interpolate` on) — unverified whether this
  causes any visible jitter during its knockdown/rise sequence.
- Known edge case, not specially handled: a fresh qualifying stun landing exactly during
  the knockdown's brief "rising" animation (`knockdownPhase == Rising`, not `None`) won't
  trigger a new fall — the character just stands there stunned with no lean until the next
  qualifying hit after `Rising` completes. Rare window (~0.45s), low consequence.
- The value is serialised on every prefab and on the `Player` scene object. Changing the
  script default alone does not affect existing objects; all six have to be updated.

## Rifle

- `RiflePickup_1` / `RiflePickup_2` carry `HitscanGun`. Picked up with `E`, dropped with
  `G`, fired by holding left mouse on a 0.14 s cooldown, 120 m range.
- **Hitscan by design: no bullet drop and no travel time.** Verified to 0.000000 m of
  vertical deviation over 26.8 m. Unlike the bazooka there is nothing to lead.
- Aiming goes through `WeaponAiming`, the same path the bazooka uses.
- Per hit: 1.8 m/s knockback as a velocity change, plus a 0.45 s stun. The knockback is
  deliberately small because it stacks — at 6.5 m/s a burst threw a dummy off the map.
- The ray excludes the shooter's own hierarchy and the held weapon; without that the
  muzzle sits inside the player capsule and every shot self-hits.

## Nuke strike

- `Environment/NukeButton` at (22, 0, 22) is a solid, pressable console. Walk within
  3.5 m and press `E`. Twenty-second cooldown, shown by the cap staying depressed.
- `Environment/NukeStrike` is the single controller. `NukeButton.Press()` asks it to
  `Launch()`, which drops a `FallingNuke` from 150 m; on impact the bomb calls back into
  `NukeStrike.Detonate()`.
- Blast: 65 m radius, applied as `ForceMode.VelocityChange` so mass is irrelevant, with
  `falloffPower` 0.55 so the arena edge still gets thrown. Affected `StunnableActor`s arm
  the normal blast-fall tracking, so landing stun applies as usual.
- The mushroom cloud, fireball, shockwave, debris, and scorch are all cosmetic — no
  colliders, no Rigidbodies, no shadow casting — built from `FxPart` and the shared
  `Assets/Materials/FX/` set.
- Retuning: `blastSpeed` decides how far bodies fly, `cloudHeight` and `capRadius` shape
  the cloud, and `riseSeconds` sets how long the cap takes to bloom after the stem.

## Scene environment

- `Environment/ForestBackdrop` holds a generated cartoon-forest backdrop
  (`ForestBackdropBuilder`, seed `20260821`): rounded terraced cliff ring, two tree rings
  with curved trunks and organic canopies, shrubs, overhead rim canopy, and flat ground
  tone patches.
- The backdrop is decorative only. Every generated shape is collider-free
  and shadow casting disabled, so it never enters physics queries, explosion overlaps,
  or the `WanderDummyAI` obstacle raycasts. Generation starts at radius 34.56, outside the
  reach of `WanderDummyAI.roamRadius`.
- Arena layout, widened twice by 20 percent on 2026-08-21: `clearRadius` 34.56, `cliffRadius` 44.64,
  `outerTreeRadius` 69.12. The clear floor radius is about 25 m once inner canopies are
  accounted for. Counts are tuned to that circumference — scaling the radii without also
  scaling `cliffSegments` opens visible gaps in the cliff wall.
- The inner tree ring is driven by `clearRadius + 1`; there is no separate field for it.
- `Environment/Cottages` holds four `Cottage.prefab` instances at radius 30 on the
  cardinal points, each turned so its door faces the arena centre. Rebuild the prefab from
  **Tools > Environment > Build Cottage Prefab** (`Assets/Scripts/Editor/CottageBuilder.cs`).
- **The cottages have colliders; the backdrop does not.** They sit inside the playable
  area, so a player walking through one would read as a bug. Each has one box collider on
  the root covering the walls only — the roof overhang is intentionally non-solid.
  Wandering dummies path around them and rockets detonate against them.
- The cottage gable is a five-vertex mesh asset at
  `Assets/Models/Environment/CottageGable.asset`. It must exist on disk: a mesh created in
  memory is not serialised into a prefab and the reference comes back null.
- `Ground` is scaled to 18 (180 x 180 m). It was widened from 15 when the arena grew,
  because the outer tree line had reached the old 75 m edge. It carries a MeshCollider, so
  this is also the walkable floor.
- `Ground` now uses `Assets/Materials/Environment/Env_GroundGrass.mat` instead of the
  built-in URP default `Lit` material.
- The scene skybox is `Assets/Materials/Environment/Skybox_ForestSky.mat`
  (`Skybox/Procedural`), replacing `Default-Skybox`.
- Style reference for the above: `Client/Docs/Project/References/Photos/forestview.png`.

## Most recently developed area

The latest completed work added the nuke button, the air-dropped bomb, and the mushroom
cloud. Before that, the arena was widened twice by 20 percent, the ground plane was
widened to match, and four cottages were placed on the cardinal points. Before that, two downloaded
human models were rigged onto the seven-bone contract and added as dummies.

Before that, the rocket detonation was rebuilt as described under "Combat effects":
shaped blast impulse plus torque, a layered primitive effect, camera shake, and a
synthesised blast sound.

The preceding pass polished the custom skinned clay humanoid against approved
reference `REF-0001`, replacing the lumpy metaball silhouette with a voxel-fused smooth mesh:

1. one smooth 16,812-vertex body surface with a round head, rounded-block torso,
   slim arms, and softly separated legs;
2. a seven-bone rig exported from the editable Blender source;
3. `ClayRigDriver`, which maps the existing procedural pivots onto the new bones;
4. the same model installed on the Player and `WanderingCloneDummy` prefab;
5. legacy body objects retained invisibly so colliders, animation, stun motion, and
   weapon sockets continue to work.

The preceding pass added the generated forest backdrop described above, styled
from reference `REF-0002`.

Earlier work focused on:

1. taser and club pickup/held poses;
2. a right-shoulder melee weapon socket;
3. attack swing animation and hit effects;
4. shared stun motion for player and dummies;
5. wandering clone behavior and recovery after physics manipulation.

## Known technical debt and risks

- No version-control repository is currently present at the project root.
- The input action asset exists, but runtime scripts poll keyboard/mouse devices directly.
- Runtime prompts are spread across multiple `OnGUI` implementations.
- Player and body-part discovery depend on exact GameObject names.
- There are no project-specific automated tests.
- The scene's `BazookaPickup` currently exposes `BoxCollider` and `BazookaWeapon`
  components but no Rigidbody in the live hierarchy; dropping it therefore does not
  guarantee normal physics behavior.
- The custom clay mesh has hand-authored procedural weights and has not been polished
  in a production sculpting/retopology pass. Extreme poses may still need weight tuning.
- The arena has no boundary. Because the forest backdrop is collider-free, the player
  and dummies can walk straight through it and off the visible play space. A deliberate
  arena-bounds decision is still required.
- The backdrop adds roughly 1,107 renderers. Its custom meshes are still unbatched and
  untested for performance on the mobile render pipeline asset.
- `AnimeGirlDummy` is 126,768 triangles, roughly four times a clay character, and carries
  six textured materials. Only one instance is in the scene and it has not been profiled.
- Both downloaded models are rigged with only seven bones and no elbow or knee joints, so
  limbs swing rigidly. Acceptable for the existing procedural animation, but it reads
  stiff on an anatomically detailed body.
- The anime girl and the grey mannequin are visually at odds with the flat untextured
  clay characters and cartoon backdrop around them.
- `REF-0003` and `REF-0004` have no recorded source or license.
- One explosion spawns roughly 45 short-lived GameObjects. That has not been profiled,
  and several simultaneous blasts have not been stress-tested.
- Blast tuning is unchanged in magnitude (`explosionForce` 35) but the falloff is now
  shaped rather than linear, so near-centre hits are stronger than before. A 2 kg crate
  can still travel well past the arena and land inside the forest backdrop.
- The Global Volume's exposure adaptation visibly washes the image out for a second
  after entering Play Mode. This predates the effect work and is unrelated to the
  explosion light.

## Visual rollback assets

- `Assets/Prefabs/Backups/Player_PreClayRebuild_20260821.prefab`
- `Assets/Prefabs/Backups/WanderingCloneDummy_PreClayRebuild_20260821.prefab`
- `Assets/Prefabs/Backups/Player_PreSeamlessRig_20260821.prefab`
- `Assets/Prefabs/Backups/WanderingCloneDummy_PreSeamlessRig_20260821.prefab`
- `Client/Docs/Project/SourceModels/ClayHumanoid/Backups/ClayHumanoid_PreSmooth_20260821.blend`
- `Client/Docs/Project/SourceModels/ClayHumanoid/Backups/ClayHumanoid_PreSmooth_20260821.fbx`
- `Assets/Scenes/Backups/SampleScene_PreOrganicBackdrop_20260821.unity` — the whole scene
  as it stood before the backdrop was rebuilt with organic curved meshes

## Next recommended milestone

Superseded 2026-08-26 by `Client/Docs/Project/Design/GAMEPLAY_SPEC.md`'s "Recommended build
order", written after the complete SSketch design document (완전판) arrived. The three
items below from this list are already done as of today (weapon pickup now swaps instead
of refusing — `HeldItemUtility`; a centralized prompt layer exists —
`InteractionPromptManager`; stun-only combat has been the de facto model all along, no
health/damage system was ever added). What's still open and not covered by the new
roadmap: **establish version control** (still no git repo at the project root) and a
basic PlayMode smoke-test suite. Everything else — the actual next feature milestone — is
now "turn a painting-station canvas into a real, carryable, house-owned object," per
`GAMEPLAY_SPEC.md` milestone 1.

## Update rule

Any AI making a material gameplay, scene, prefab, package, or architecture change
must update this file. Remove obsolete statements rather than accumulating a history;
history belongs in `HANDOFF.md` or version control.
