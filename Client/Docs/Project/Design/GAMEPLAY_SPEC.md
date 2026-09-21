# Gameplay Specification

## Document scope

This document describes the target game direction. The primary source is the complete
design document
[SSketch 게임 기획서 (완전판)](%5B%EC%99%84%EC%A0%84%ED%8C%90%5D%20SSketch%20%E2%80%94%20%EA%B2%8C%EC%9E%84%20%EA%B8%B0%ED%9A%8D%EC%84%9C.md)
(2026-08-26), which supersedes the earlier 2026-08-21 planning record. The two `.docx`
originals (`기획안.docx`, `[완전판] SSketch — 게임 기획서.docx`) were **not** migrated into this
repository; they remain in the prototype workspace `specialized_project/ProjectDocs/Design/`.
Where the Markdown and the older record disagree, the 완전판 document wins.

This document describes the **target**, not what is built. A feature described below must
not be reported as implemented unless `Client/Docs/Project/Dev/CURRENT_STATE.md` confirms it.

## Product fantasy

Four players meet as artists in a third-person social party game. During the day (점심,
"lunch") they paint from a shared random prompt. At night (저녁, "evening") they go
anonymous and sabotage, defend, reinforce, or steal each other's paintings. In the
morning (아침) everyone peer-reviews the resulting anonymous works; a house's owner keeps
whatever painting ended the night there, stolen or not.

Working title: **SSketch — 위대한 그림 도둑** ("The Great Painting Thief").
Catchphrase: **스케치? 슥 캐칭!**

Reference: *Passpartout* (drawing tool set), *Party Animals* (spectator-interference
tiebreaker), Super Smash Bros. (ring-out deathmatch).

## Target gameplay pillars

1. **Creative expression:** each round starts with player-made drawings rather than a
   fixed combat objective.
2. **Social suspicion:** the night phase hides player identities and turns observation,
   bluffing, and attribution into play — the same silhouette + mask for everyone at
   night, deliberately still trackable by movement/paint trails as an *intended* soft
   tell, not a bug.
3. **Risk versus reward:** stealing transfers a painting's full score to the thief, but
   the alarm, a movement-speed penalty while carrying, and a next-round penalty if caught
   make theft dangerous.
4. **Catch-up, not snowball:** item quality at night is rank-inverted (lower current
   score → better item odds), explicitly to paint a target on the leader.
5. **Visible consequences:** sabotage, reinforcement, theft, and thief penalties must
   remain legible when players evaluate the paintings the next morning.

## Session loop

3 rounds by default (5 optional). Each round is 점심 (drawing) → 저녁 (mayhem) → 아침
(peer review), time-budgeted 2 : 3 : 1 (not yet absolute — 60s/phase is the current
placeholder for a full pass, see 완전판 §7.3). A round's paintings are removed from the
game the instant that round's morning review ends; nothing carries forward except score.

### 1. Day (점심) — drawing

- All 4 players draw at one shared prompt (random prefix + suffix; word pool TBD) and can
  walk around to see each other's canvases while drawing.
- Ends on a timer or once every player readies up.
- On transition to night, each player and their painting move to that player's house.
- **Drawing tool spec** (완전판 §2.1): 3 brushes (normal / spray / "steady pen" — a
  Passpartout-style cursor-lag assist tool, doubles as the hand-shake penalty's
  implementation vector), scroll-adjustable stroke width applied only at stroke end,
  fixed limited color palette (no picker, for network cost), an eraser (needed because
  sabotage is deface-by-overpainting, not literally destructive), per-stroke-ownership
  Undo (only your own strokes; sabotage strokes are excluded from Undo), fixed
  no-zoom canvas, **strokes stored as a vector list, not a raster** — this single
  decision is load-bearing for sync, Undo filtering, sabotage detection, and reconnect
  recovery. No full-canvas clear, no fill tool (either would trivialize the challenge).

### 2. Night (저녁) — mayhem

- Everyone goes anonymous: identical costume + mask. Movement/paint-trail-based
  attribution guessing is intended, not a leak to patch.
- At night start, each player is offered 1-of-3 items, drawn from a pool whose *rarity
  odds* are inverted by current cumulative rank (worse rank → better odds) — a
  catch-up mechanic, not a hard rank→item mapping. Example skew (완전판's own example, not
  a fixed table): 1st more likely 자물쇠(lock), 4th more likely RPG.
- Players freely mix sabotage, defence, and reinforcement on their own or others' work.

**Sabotage — two tiers:**
  - **A. Defacement** (no alarm): paint over someone else's canvas to drag its score down.
  - **B. Theft** (alarm): interact with a painting to start carrying it; hold a key ~1s
    at the painting to begin. Succeeds only once it physically reaches the thief's own
    house. Carrying **slows movement** — currently **30%** (`_carrySpeedMultiplier: 0.7`).
    완전판 §7.3 still prints 10%; that figure is stale, having been raised because 10%
    was not noticeable in play. Not final either: the rate is meant to be keyed to
    inter-house distance, which needs map/level design first. Carrying also **blocks
    item use**.
  - Theft's alarm is a **toast only** ("someone broke in") to the house owner — no
    location ping on the thief or the painting.

**Thief detection:** stunning a target who has held someone else's painting for a
**cumulative 2+ seconds** lets *anyone* (not just the victim) report them as the thief.
Wrongly stunning an innocent has **no counter-penalty** — trolling is accepted as part of
the game, but an innocent target cannot itself be reported.

**Caught-thief consequence:** a random penalty (완전판 §5) applies starting the *next*
round's drawing phase; probability is inverted with severity (rarer = harsher). A "cure"
item (약, medicine) appears in a later night's item offer to undo it — skipping it leaves
the penalty (and any visible mark) uncured.

### 3. Morning (아침) — peer review

- Any caught-thief appearance penalty (prison suit or a thief mark — still an open pick
  between the two) is applied before review starts.
- Paintings are shown **without revealing the original artist**. Ownership for scoring
  purposes is whoever's house the painting was in when the night ended — a stolen
  painting's score goes **100% to the thief** (explicit design intent; only dial this
  back if playtesting shows a balance problem).
- Everyone scores every painting **0-5** with a one-line comment, **including their own**
  (완전판 explicitly resolves this to "whichever painting you currently own," not "which
  you personally drew" — so a stolen painting can legitimately get full marks from its
  thief). Multiple reviewers are **averaged**, not summed, so one painting's human score
  stays within 0-5 however many people vote (team decision d4; non-submitters are excluded
  from the divisor). Changed 2026-09-21 from the 완전판's original 0-10.
- A caught thief's *identity* stays anonymous through morning too — only "someone was
  caught" is announced, never who, and never what they were carrying, unless players
  out it themselves via 저녁-phase observation. That inference chain (movement watching →
  guessing who's who → guessing what they stole) is the intended social deduction loop,
  not a leak.
- All of that round's paintings are deleted the moment review ends.

## Scoring and win condition

- Cumulative score across every round's morning review; no cross-round carryover of the
  paintings themselves.
- Rank after each round feeds directly back into next round's item-rarity odds (see
  above) — the whole point is anti-snowball.
- **Final ties → a deathmatch**: tied players fight (no HP; ring-out via knockback wins,
  á la Smash), everyone else spectates and *may interfere* to help/hinder (á la Party
  Animals). 완전판 §7.2 flags this as scope-risky for MVP (needs its own map, physics
  tuning, and spectator-interference tooling for a genuinely rare case) and suggests a
  simple tiebreaker (last round's score, then theft count) as an MVP substitute, with the
  full deathmatch as later scope.

## Items (완전판 §4)

One-of-three offer at every night start; picked item is single-round only (no carryover);
unlimited uses per round, cooldown varies by item grade; **cannot be used while carrying
a painting**. Grade axis: ranged > melee, wide-area > narrow.

| Category | Item | Grade | Notes |
|---|---|---|---|
| Attack | 전기 충격기 (taser) | B | Melee stun. |
| Attack | 스턴건 (stun gun) | A | Ranged stun. |
| Defence | 자물쇠 (lock) | C | Quiet QTE entry; fails restart the QTE; can be forced open (loud, alarms owner). |
| Defence | 도어락 (keypad) | B | Same shape, harder QTE than the lock. |
| Neutral | 약 (medicine) | B | Cures a caught-thief penalty; caught-thief-only offer. |
| Neutral | 야구방망이 (bat) | C | Longer melee reach than bare hands. |
| Neutral | 권총 (pistol) | B | Ranged, staggers on hit. |
| Neutral | 로켓런처 (RPG) | A | AoE knockback at impact point; can catch the user too. |
| Neutral | 이동수단 (mount) | A | Toggle mount/dismount on the item key; hitting someone with it launches them; only worth including once the map is large enough to reward it. |
| Neutral | 연막탄 (smoke) | C | Drops a smoke cloud at the impact point; clears itself after a while. |
| Neutral | 섬광탄 (flash) | C | Narrows or whites out nearby players' vision; recovers after a while. |
| Neutral | 함정 (trap) | B | Placed, max 2 live at once (only the placer sees/can see the placement — sic, deliberate), auto-recovered once triggered; effect varies by trap type (완전판 lists 시야제한형/사출형/속박형 as candidates, unpicked). |

Existing sandbox weapons already map reasonably well: `PickupStunWeapon` (taser/club) →
전기충격기/야구방망이, `BazookaWeapon` → 로켓런처, `HitscanGun` → a plausible 권총/스턴건
stand-in. `WeaponCatalog.asset` now carries all twelve roster entries with grades;
연막탄/섬광탄 also have working vision-obstruction behaviour. Still missing:
the one-of-three draft flow, rank-inverted odds, single-round item lifetime, and
cooldown-by-grade tuning.

### Rank-inverted offer odds — deferred, owned by the server

**Decided 2026-09-07: the odds table and the draw itself belong to the C++ server,
and both are deferred.** No client or design work is blocked by this.

- The server owns ITM-002 (rank-inverted odds), ITM-003 (offer expiry / duplicate
  rejection), ITM-004 (single-round lifetime) and RES-005 (rank → next-night grade
  mapping). It also owns the **numbers**, not just the code — 완전판 §7.3 still lists
  "순위별 아이템 등급 출현 확률" as TBD, and the requirement sheet's ITM-016 owner column
  should move from 기획 to 서버 to match.
- **The client does not need the odds.** What it needs is the `ItemOfferChange` field
  shape — `recipientEntityId` · `offerId` · `expiresAtTick` · `definition0~2`. Given
  those, the draft UI can be built and the server is free to change the distribution
  behind it at any time.
- Round 1 has no prior rank (everyone at 0) and is already resolved to equal odds for
  that one night.

Things to settle when the table is actually written — recorded here so they aren't
rediscovered later:

- **약 (medicine) is a caught-thief-only offer** (완전판 §5.1), so it must be excluded
  from the ordinary pool. That leaves B at four entries in practice, not five.
- **함정 (trap) is not in the current 완전판 §4.2 roster.** It survives in this document
  from an earlier revision and exists in `WeaponCatalog.asset` at grade B; §7.3 only
  carries "함정 종류 및 효과 TBD". Confirm whether it is still a shipping item before
  weighting it.
- **Defence items (자물쇠 C, 도어락 B) are not comparable to attack items** on a single
  "good item" axis. Decide whether grade means combat power or overall advantage.
- **Tie-breaking between equal cumulative scores** has to produce a stable rank order
  before rank-inverted odds mean anything.

Current roster distribution in `WeaponCatalog.asset`: A 3 (스턴건 · 로켓런처 · 이동수단),
B 5 (전기 충격기 · 권총 · 함정 · 도어락 · 약), C 4 (야구방망이 · 연막탄 · 섬광탄 · 자물쇠).

## Caught-thief penalties (완전판 §5)

Applied from the drawing phase of the *round after* being caught; probability is inverse
to severity (rarest = harshest); all but 구치소행 are cured by choosing 약 at a later
night.

| Grade | Penalty | Curable | Odds |
|---|---|---|---|
| Extreme | 구치소행 (jail — skip the entire next round) | — | 2% |
| High | 행동 불능 (lose control) | Yes | 9% |
| High | 좌우 반전 (mirrored controls) | Yes | 9% |
| Mid | 좌/우 시야 차단 (one-side vision block) | Yes | 16% |
| Mid | 신체 결손 (missing body part, visible) | Yes | 16% |
| Low | 색맹 (colour-blind) | Yes | 24% |
| Low | 손 떨림 (hand shake — feeds back into the drawing tool's steady-pen assist) | Yes | 24% |

Synced with 완전판 §5.1 on 2026-09-07. The previous revision of this table carried
0.1% / 8.325% / … from an earlier draft and noted that jail at 0.1% would be
effectively untestable — 완전판 has since taken that suggestion and raised it to 2%.
Sabotage-failure penalties draw from the same table (완전판 §7.3, "5.1과 동일").

Jailed players skip drawing and mayhem entirely for one round (0 points that round; no
separate rank handling needed since scoring is cumulative), watch in free third-person
spectator cam, and can attempt a high-difficulty QTE escape during that round's night —
if caught again while out on an escape, next round's jail is locked in regardless of
whether they actually stole anything that night.

## Open items the 완전판 document itself still flags (완전판 §7)

Design judgment calls, not implementation questions — resolve before building the
matching system:

1. **✅ Resolved with the user, 2026-08-26** (build order milestone 3): stun *or*
   knockback/tumbling both count toward a report — chosen specifically because the
   rank-inverted "worse rank → better item" odds would otherwise hand weak players items
   that can't trigger one, fighting the catch-up design. Implemented in
   `DummyInteraction.CheckCarryDisruption` via `StunnableActor.IsStunned || IsPhysicsTumbling`.
2. **✅ Resolved with the user, 2026-08-26**: a disrupted carrier always drops the
   painting unconditionally (not the source doc's own probability-based suggestion).
   Where a dropped painting lands (wherever physics puts it — no special-case landing
   logic) and who owns it if night ends before anyone retrieves it (nobody — it just
   isn't in a house, so no one's `Painting.CurrentHouse` claims it) are both handled by
   the existing systems as a natural consequence, not extra rules.
3. Confirmed: "your own painting" for self-scoring means *currently owned*, not
   *originally drawn* (already resolved in the doc's own margin note).
5. Trap cap is 2 *placed at once*, not 2 uses total — the "unlimited uses" item rule and
   the trap cap don't actually conflict once read this way, but the doc calls it out as
   worth stating explicitly.
6. Escaping jail mid-round would put a painting into the world that didn't exist at that
   round's drawing phase — needs a ruling before jail/escape is built.
8. Morning's time budget (currently the shortest phase, ratio 1) has to fit scoring +
   commenting on 4 paintings per player — the doc's own fallback if a 60s-per-phase pass
   proves too tight is to bump the ratio to 2, with an unscored painting defaulting to a
   blank comment (default *score* still undecided).
9. Round 1's night has no prior rank to invert (everyone's at 0) — resolved to equal
   odds for everyone that one time.
10. What does a caught thief do for the rest of the *same* night they were caught —
    keep playing mayhem, or spectate until morning? Unresolved.

## Recommended build order

Multiplayer networking is the single largest gap between this document and the current
single-player sandbox, but it is also the wrong place to start: nothing else here is fun
or testable yet, and networking a loop that hasn't been proven fun first is how a
prototype stalls. The recommendation is to build the **whole day → night → morning loop
single-player first** — playable and iterable by one person against the existing
wandering-dummy/physics infrastructure — and treat actual netcode as a later, separate
initiative once the loop itself is worth networking.

In dependency order (each milestone is buildable and testable on its own — check
`CURRENT_STATE.md` for exactly what's actually landed versus still planned here):

1. **✅ Done (2026-08-26).** Paintings as real, ownable, carryable objects, and houses as
   owned property. `PaintingEasel`/`CanvasPainter` finishing a canvas now detaches it into
   a standalone `Painting` object (`Assets/Scripts/Environment/Painting.cs`), assignable
   to one of the 4 existing cottages via the new `House` component
   (`Assets/Scripts/Environment/House.cs`) as that player's house. `DummyInteraction`'s
   grab/carry pattern was generalized (the renamed `Carryable` marker, formerly
   `PhysicsDummy`) rather than duplicated, so paintings are grabbed/carried/thrown through
   the same code the wandering dummies already used. See `CURRENT_STATE.md`'s "Paintings
   and houses" section for the full detail, live-verification notes, and what's still
   missing from this slice (no movement-speed penalty while carrying yet — that's
   specifically the *theft* interaction in milestone 3, not the general carry mechanic;
   `HouseDoor` isn't wired to the cottages yet since their door is static decoration, not
   a hinge-pivoted panel). This is also where the still-open map/travel-distance numbers
   (완전판 §7.3: theft speed penalty, inter-house distance) will get decided once milestone
   3 needs them, by measuring the cottage layout that already exists.
   the sandbox already has and measuring it.
2. **✅ Done (2026-08-26).** A real timed day/night/morning phase controller
   (`Assets/Scripts/Environment/PhaseController.cs`), replacing `DayNightController`'s
   manual bool toggle with an actual auto-transitioning state machine on the 2:3:1 ratio
   (완전판 §7.3's own placeholder formula), phase-gating drawing to Day only, and
   implementing 완전판's automatic "paintings move home when day ends" rule for real
   (not just milestone 1's manual-carry interim). Night currently has nothing to *do* yet
   — that's milestone 3 below — and Morning is a real timed phase with a visible "not
   implemented yet" placeholder, not fake. See `CURRENT_STATE.md`'s "Day/night/morning
   phase cycle" section for full detail and live-verification notes.
3. **✅ Done (2026-08-26).** Theft, alarm, and thief detection: the hold-to-steal
   interaction (`DummyInteraction`), a toast alarm on break-in and on catching the thief
   (`AlarmToast`), and the cumulative-2s-possession-plus-disruption report flow
   (`Painting.StolenHoldSeconds`). Two judgment calls the source document itself left
   open were resolved with the user first: a catch counts on stun *or*
   knockback/tumbling (not stun alone, so the rank-inverted item odds don't hand weak
   players an uncatchable theft), and a disrupted carrier always drops the painting
   (not the source doc's own probability-based suggestion). Also added
   `KeyArtVillageStagingBuilder.PlaceTestPaintings`, a testing fixture that drops a
   pre-painted, non-owned painting into each unowned house, since there is still no
   second player to actually create one. See `CURRENT_STATE.md`'s "Theft, alarm, and
   thief detection" section for full detail, the two real bugs this surfaced, and a new
   testing-methodology limitation worth knowing (sustained key-holds can't be simulated
   via MCP across separate tool calls, unlike a single tap).
   **✅ 매치 골격 done (2026-08-27), in `S15P21D204/Client`** — not one of the numbered
   milestones, but the scaffolding milestone 4 plugs into, and worth recording here since
   it makes the loop a real match instead of an endless phase cycle. New
   `Features/Match/Runtime/MatchParticipant.cs` + `MatchDirector.cs`: a 4-participant
   roster, cumulative scoring, per-round resolution, a 3-round limit, match end, and
   winner determination. Implements this document's ownership rule for real — a round's
   score goes to whoever's house each painting sat in when night ended, 100% to the thief
   when stolen, and to nobody when the painting ended the night outside any house (§7.2's
   own resolution). Paintings are destroyed when morning ends, per §3. Ties use §7.2's
   MVP substitute (last round's score, then theft count); the deathmatch stays milestone 6.
   Required giving all four houses real owners — three were previously unowned, so
   paintings sitting in them resolved to nobody and no match could be scored.
   Morning's actual peer-review input does not exist yet: a placeholder auto-score
   (paint-stamp count → 0-10) stands in so the full 3-round loop is playable end to end,
   and the HUD is still `OnGUI` prototype UI.

4. **Morning peer review**: a UI pass to walk every painting anonymously, take a 0-5
   score plus a one-line comment per painting, and resolve final ownership/score.
   The scoring/ownership plumbing this needs already exists (see 매치 골격 above) — what's
   missing is the actual per-painting review UI and replacing the placeholder auto-score.
5. **Item drafting and night anonymity**: the rank-inverted 3-choice offer (mapping
   existing weapons where they already fit, see the item table above) and the
   identical-costume-plus-mask night disguise.
6. **Caught-thief penalties, QTE locks, and the deathmatch tiebreaker** — deliberately
   last: 완전판 itself flags the jail probability and full deathmatch as MVP-scope
   questions, and the penalty effects (colour-blind, mirrored controls, etc.) are
   self-contained enough to bolt on once the loop above already works.
7. **Multiplayer networking** — a separate, later initiative. Prototype it once (1)-(6)
   are proven fun single-player, not before.

Explicitly not blocking any of the above: the animal-cast art style replacement
(REF-0005/0006 — still direction-only, no asset work started) and platform/tablet/
controller support. Both are swappable later without touching the systems above.

## Network direction

**Decided 2026-09-07: C++ relay with Unity host authority.** One Unity client acts as
the authoritative host and settles physics, hits, item transactions and painting
ownership; the C++ IOCP server handles sessions, rooms, permissions, relaying and
confirmed-event caching, and does **not** compute final physics positions.

This supersedes both earlier statements in this document and 완전판 §1.4/§8, which still
print "P2P (host leaves → session ends)". The host-leaves-ends-the-session rule itself is
unchanged; only the transport path differs, and 완전판 should be updated to match.

Unlike the previous revision of this section, a networking layer **does** exist now: the
C++ IOCP server carries login, rooms and UDP character sync, and two in-flight branches
(`feature/client-host`, `feature/drawing-connection`) are building the host-authority
path on top of it.

Host adjudication runs inside Unity, which makes fixed-tick world stepping, motor
capture/restore, attack authority and local reconciliation **client-side work**
(GME-016/017, CHS-026/027, CLI-032, NET-008~012 are all owner=client in the requirement
sheet). Ownership within the client team is still being settled — see
`Docs/Project/Dev/CURRENT_STATE.md`.

## Current prototype foundation

The current sandbox already explores several mechanics that may support the target loop:

- third-person and first-person movement and camera, both aiming/looking via continuous
  mouse input;
- grabbing, carrying, pushing, and throwing physics actors (`DummyInteraction`) — the
  direct precedent for painting-carrying in milestone 1 above;
- taser, club, bazooka, rifle, stun, knockback, explosion, and recovery behavior — direct
  candidates for the 완전판 §4 item roster;
- a working stamp-based painting tool (`CanvasPainter`, click-and-drag strokes) at 4
  ring-arranged painting stations (`PaintingEasel`), with day/night ownership gating
  already wired to `DayNightController`, that now produces a real, carryable
  `Painting` object when a player stops painting (milestone 1, done);
- a day/night lighting transition (`DayNightController`), now driven by a real timed
  phase cycle (`PhaseController`, milestone 2, done) instead of a manual toggle;
- four cottages at a settled radius/spacing, each now a `House` with an owner and a
  painting-delivery zone (milestone 1, done) — their `Door` child is still just static
  decoration, not a working swinging door (`HouseDoor` exists as a script but isn't wired
  to them; their geometry would need a hinge-pivot restructure first, a `CottageBuilder`
  change);
- a unified closest-wins interaction-prompt system (`InteractionPromptManager`) and a
  weapon-swap-on-pickup system (`HeldItemUtility`), both general-purpose infrastructure
  any new interactable (a paintable, a lock QTE, a jail cell) can plug into without
  reinventing prompt/ownership handling;
- wandering targets for interaction testing;
- a forest arena with houses that could prototype player home spaces.

It does not yet implement multiplayer, scoring, peer review, item drafting, anonymity,
thief penalties, match victory, working house doors, or production UI.

## Confirmed direction

- Four-player target session, 3 rounds default (5 optional).
- Third-person presentation (first person also exists in the current sandbox as a
  secondary mode; the 완전판 document does not call for removing it).
- Day (점심) drawing, night (저녁) mayhem, and morning (아침) peer-review phase order,
  time-budgeted 2:3:1.
- Anonymous, identical-silhouette identities during the night phase; attribution via
  observed movement/paintwork is an intended part of play, not a leak.
- Sabotage (defacement, no alarm, vs. theft, alarm), defence, and reinforcement as night
  actions.
- Painting ownership and full score transfer based on the house holding the work at
  night's end, even when stolen.
- Rank-inverted item-offer odds (worse current rank → better item odds), explicitly
  anti-snowball.
- Hybrid client prediction and server validation as the intended eventual networking
  direction — deliberately not the near-term build target (see "Recommended build order").
- Visual identity direction: the animal-cast key art registered as REF-0005/REF-0006 in
  `Client/Docs/Project/Archive/Prototype/References/REFERENCE_INDEX.md` (the image files themselves
  stay in the prototype workspace at `specialized_project/ProjectDocs/References/Photos/`)
  is the target style and is intended to **replace** the current clay-humanoid prototype
  cast, not run alongside it. Registered as a style/direction reference only — no house,
  environment, or character asset has been built from it, and the current sandbox is
  unchanged. Day and night are one scene with a lighting transition, matching the
  day/night session loop above, not two separate scenes.

## Open production decisions

Resolved by 완전판 and removed from this list since the previous revision: round count,
phase time ratio, item roster (draft), penalty roster and odds, theft detection window
(2s), self-scoring definition, first-round item-odds tie case.

Resolved 2026-09-07 and removed: QTE input scheme (완전판 §7.3 settles it as sequence
entry — ten characters drawn from `q w e r a s d f`, typed in order inside the limit;
자물쇠 5s, 도어락 3s, 탈옥 3s × 3 consecutive); network path (C++ relay with Unity host
authority); forced lock entry (자물쇠 1s, 도어락 2s of holding, alarms the owner — no
broken-door state); stun trigger (accumulating gauge rather than one-hit). Item offer
odds are **deferred and owned by the server** — see "Items" above. Still open:

- match length in rounds (3 vs 5, and what decides which), final tiebreak scope
  (deathmatch vs. MVP substitute — see "Scoring and win condition");
- the seven numbered design judgment calls in "Open items the 완전판 document itself
  still flags" above;
- minimum player count and behavior when a player disconnects;
- exact prompt-word pool, canvas resolution, and content moderation;
- map/level design: house layout, village travel distances, hiding spots — flagged in
  완전판 §8 as the single highest-priority missing design section, since it gates the
  theft speed-penalty and item-viability (mount) numbers;
- AFK/disconnect and reconnect/host-migration handling — both explicitly unwritten in
  완전판 §6;
- lobby format, currency, customization, character unlocks, and persistence;
- target platform, input devices, performance budget, and accessibility requirements
  (particularly for the colour-blind/mirrored-control/vision-block penalties);
- audio direction and music system.

## Definition of a new gameplay feature

A feature is ready for review when it has:

- a clear player-facing purpose in one or more target phases;
- documented controls, authority, ownership, and feedback;
- serialized tuning values with reasonable defaults;
- defined interaction with stun, Rigidbody physics, and multiplayer state;
- a reproducible test case in a scene;
- no new Unity Console errors.
