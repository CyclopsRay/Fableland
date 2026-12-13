# Hand-off: `overlap` — the overlap rule (2026-12-13/14)

Branch `worktree-agent-ae5b2bcff3909725e` (worktree `.claude/worktrees/agent-ae5b2bcff3909725e`), on top of `ec333ea`
(v0.22.3). No version bump (the lead merges). Scratch: `/private/tmp/claude-501/s/183330868486/scratchpad/agents2/overlap`
(`logs/`, `shots/`, `trace/`, `mut/`, `bin/`).

**Status: done** — every item of the brief: cause measured, rule designed and written down, survey, rule built for
fighters and foes, the check (77 checks, seven mutants killed), the DBG overlay's mark, docs, pictures, every listed check
and RunWalkCheck green on the final code. Open: the owner's word on the windmill's balcony (below) and on my choices.

## The owner's words (2026-12-13)

> 2. The moving soft volumn sometimes may make the player trembling, like when the player is on the platform of the
> windmill and the windmill pass by. We should define the overlap rule that if several block collide with each other
> the one that is shown outside define the rule, and the blocked rule will be omitted during the time. I'm not sure how
> to do it,

## The cause (measured, `OverlapRuleCheck -- --trace=DIR`)

- A fighter standing on the windmill's balcony (`vk.windmill`'s one-way `balcony`, on `vk_windmill_hill` as `mill`) is
  inside a sail's soft volume almost all the time: the sails' four soft polygons reach to 3.3 m from the hub and the
  balcony is 4.6 m under it, so a fighter's box on the balcony's middle is under some sail 100 % of the time (85–99 %
  at its ends; its feet 62–81 %). The sails are drawn over the balcony (a part is drawn after its object's picture).
- Two rules then took the body by turns, one tick each. The floor held it (`IsOnFloor` → vertical intent 0); the sail
  carried it (`SoftVolume.MotionCarry`, ω × r, 1.3 m/s west and up to 1.5 m/s up or down); west of the hub the carry
  lifted it 0.1–0.6 px off the floor; off the floor it swam, and the sail's drop (1 m/s) put it back; on the floor
  again. `IsOnFloor` flipped every tick (95 flips in 5 s under the hub), so the pose flipped between standing and
  falling: the trembling. All the while the carry dragged it west along the floor, until it was lifted off.
- A second fault in the same place: a body in two sails at once (near the hub) was carried by both, at 2.6 m/s instead
  of 1.3 (`SoftVolumeSet.FlowAt` summed every moving volume's carry; the four sails are one rigid frame).

## The rule (`Docs/MapObjects.gdd` §7a)

Where a body meets two of the map's blocks at once — it is inside a soft volume and stands on (or is about to meet) a
one-way — and at least one of the two moves, the block drawn in front decides for this body; the covered block's rule
is left out for it while they meet, and for `graceSec` (0.1 s, `Data/Balance/Shared/Overlap.json`) after.
- volume in front (a sail over the balcony): the one-way is left out (a collision exception between the body and that
  one-way's body); the body is in the volume alone — a fighter swims in it, a foe is carried passively, both go round;
- one-way in front (the grain sacks before a sail's tip, a boat's deck before the sea): the volume is left out while the
  body stands on the one-way (it stays in the body's `SoftVolumeSet`, adds nothing: no medium, no swim, no carry).
"In front" is the map's real drawing order (`MapDrawRank`: z band, layer, tiles < faces < objects, list order, an
object's own picture then its parts depth first), stamped on every one-way body and soft volume the map builds — the
arena (`CombatMapRuntime`), the Playtest (`MapPlaytestController`) and both through `MapObjectPhysics`. Ties (one
picture), unranked blocks (kits, liquids, sub-realms, hidden helpers), solids and volume × volume never take part.
Also: the volumes of one moving frame carry a body once (`SoftVolume.MotionCarrier`).

## What a player notices on the windmill

The balcony's middle no longer holds anyone while the sails turn (a sail is always over it), and nobody trembles: a
fighter who lands there is in the sail, swims in it and goes round with it — west, down about a metre, then up the far
side toward the sail-tip goal points; left alone it floats down through the sail at the drop and falls out. The ends
of the balcony hold between sails. A crab there is carried and falls through. The grain sacks before the mill hold a
body still while a sail's tip sweeps over them. In the harbour a fighter standing on a bobbing boat no longer dips in and
out of the sea with every bob.
**If the owner wants the balcony to hold while the sails turn**, that is not the rule's to change: either the sails'
soft shapes start past the balcony (now 3.3 m from the hub; the balcony is 4.6 m under it), or a collider gets a say
over its draw order (a data override). Neither is built.

## Numbers (`OverlapRuleCheck`, the same stage with the rule switched off and on; 5 s while the sails turn)

| stage | floor flips off → on | height reversals off → on | shake px off → on |
|---|---|---|---|
| fighter under the hub | 95 → 0 | 88 → 1 | 1.04 → 0.02 |
| fighter 2.3 m east | 95 → 0 | 87 → 1 | 1.02 → 0.02 |
| fighter 2.3 m west (lifted off early either way) | 6 → 0 | 5 → 2 | — |
| crab 2.3 m east | 105 → 0 | 100 → 0 | 2.63 → 0.05 |
| crab 2.3 m west | 74 → 0 | 74 → 0 | 2.57 → 0.01 |
| fighter on the fishing boat's deck, 9 s | medium flips 4 → 0; in the sea while standing ≥ 30 ticks → 0 | | |
| a body in two sails | carried 2 × ω·r → at most 1.0 × ω·r | | |

"Shake" = peak to peak of the feet's height about its own 0.15 s moving mean. The switch (`OverlapRule.SwitchedOff`,
the check's only) leaves the carry fix on, so the "off" stages drift at 1.3 m/s, not 2.6. The base commit `ec333ea`
itself (the first trace, the body set down a little differently): 79–95 floor flips per 5 s for a fighter, 76–91 for a
crab. Chart: `shots/windmill_balcony_before_after.png`.

## The survey (`OverlapRuleCheck -- --survey`; 57 maps: `Maps/*.json`, `Maps/Realms`, `Maps/Dev`, every moving thing over 36 s)

88 one-way × soft meetings, 53 soft × soft, 0 moving soft × solid.
- **The rule acts (one of the two moves):** `vk_windmill_hill` mill balcony + cap × `mill/sails` (sails in front: the
  one-way is left out for a body in a sail); `vk_windmill_hill` `sacks_w` (in front) × the sails (a tip is left out for
  a body standing on the sacks); `vk_harbour_quay` `boat_fishing`, `boat_rowing`, `boat_sail`, `crane/net` (moving, in
  front) × `o10` the sea (the sea is left out while a body stands on a deck or the net). Dev maps: the windmills of
  `vk_kit_hill_city` (o14) and `windmill_demo` (o1).
- **Unchanged, neither moves** (a rule over every overlap would have changed these, several for the worse): Loong's
  Nest's shell and eave platforms in its sea (`loongs_nest_*`, five maps: the water would have been left out while
  standing — splash cues on every landing, unresisted jumps); `vk_arcade_canal` colonnades (z20) over orange-pot
  crowns; `vk_bell_terraces` stairs over cypress crowns; `vk_market_day` awning stalls under tub-tree crowns (a body in
  the crown would have fallen through the awning); `vk_royal_garden` rose arches under topiaries (the same);
  `vk_windmill_hill` grain sacks under the cypresses; `wulin_bamboo_sea` a beam in tall bamboo (0.1 m);
  `vk_harbour_quay` the lighthouse in the sea.
- **Ties (one picture; unchanged):** orange pots, cottages, tub trees, the castle tower, the fountain's lift, hay
  carts, topiaries (shipped and dev maps).
- **Volume × volume (unchanged, they add up):** Loong's Nest's kelp, bubbles and currents in its sea; the orchard's
  pomegranate tree × farmhouse crowns (0.3 m); the windmill's sails through the two cypresses (a body in both is
  carried by the sail inside the cypress's medium — the owner may want the front cypress to stop the carry: that would
  extend the rule to volume × volume; not done).

## Pictures (scratch `shots/`)

- `windmill_balcony_before_after.png` — the chart: footing tick by tick (95 flips → 0), the before's half-pixel zig-zag
  magnified, the height over 5 s before and after.
- `windmill_balcony_before_1.5s.png` — the rule off: standing on the balcony (solid green) under a sail, DBG on.
- `windmill_balcony_after_0.1s.png`, `_1.5s.png`, `_3.5s.png` — the rule on: the balcony (and the cap) dashed white,
  "left out for you 1" in the legend; the fighter in the sail, below the balcony line, carried west; then riding up the
  west side, the balcony green again.
- `windmill_sails_polygons.png` — the windmill's art with its sails' soft polygons (green), the balcony (blue) and three
  fighter boxes (red): why the balcony's middle is always under a sail.

## Files

- New: `Scripts/Gameplay/World/OverlapRule.cs` (the rule, one per body), `Scripts/MapCreation/Runtime/MapDrawRank.cs`
  (the order), `Data/Balance/Shared/Overlap.json` + `Scripts/Data/Numbers/Shared/OverlapNumbers.cs` (+ a row in
  `BalanceRegistry`), `Scripts/Gameplay/World/Dev/OverlapRuleCheck.cs` + `.Survey.cs`, `Scenes/Dev/OverlapRuleCheck.tscn`.
- Changed: `SoftVolume.cs` (`DrawRank`, `MotionCarrier`; `SoftVolumeSet.Inside`, `Omit`, one carry per frame),
  `CharacterController.cs` and `BaseFoe.cs` (an `OverlapRule`, ticked after `Prune`, `Admit` in `EnterSoftVolume`, a
  public `Overlap`), `CombatMapRuntime.cs`, `MapPlaytestController.cs`, `MapObjectPhysics.cs` (stamp ranks),
  `MapObjectArt.cs` (`DrawsRoot`, `HasScreen` public), `CollisionOverlay.cs` (dashes what is left out, a legend row).
- Docs: `MapObjects.gdd` §7, §7a (new), §13, decisions log; `Gameplay.gdd` (soft volumes); `Tech/T10` §4a.1;
  `DEBUG_MODE.md` §13.3.

## Checks (result lines)

- `res://Scenes/Dev/OverlapRuleCheck.tscn`: `OverlapRuleCheck: OK (77 checks)` (70 checks four runs in a row; then a
  BOSS on the balcony — BOSS Pomegraknight, its brain asleep: 95 floor flips without the rule, 0 with it — and the
  Playtest's ranks held to the arena's on Loong's Nest and Windmill Hill).
- `CollisionOverlayCheck: OK (96 checks)` · `MoveFeelCheck: OK (146 checks)` · `MapContentCheck: OK (5117 checks, 565 tile
  kinds)` · `GoalPlacesCheck: OK (4540 checks, 580 goal points, 28 notes)` · `ForegroundCheck: OK (532 checks)` ·
  `PlaytestCheck: OK (60 checks)` · `SeagullCheck: OK (209 checks)` · `SoulCheck: OK (72 checks)` · `LiquidCheck: OK (42
  checks)` · `LiquidLabCheck: OK (52 checks)` · `PixolotlKitCheck: OK (75 checks)` · `CleopastarCheck: OK (68 checks)` ·
  `FeedbackCheck: OK (248 checks)` · `FlowCheck: OK (100 checks)` · `BossFightCheck: OK (761 checks, 16 boss(es))` ·
  `BalanceCheck: OK (298 checks, 47 files)` · `DictionaryCheck: … 0 errors, 0 warnings — PASS`.
- `RunWalkCheck: OK (2077 checks, 7 worlds)` (once, at the end, on the final code; every check above was run again
  then too, all green).

## Deliberate breaks (mutation run, `mut/run.sh`; each written back as text, rebuilt; then a clean build and a green run)

Seven one-line mutants, all killed, each by lines that name the rule (the second run, on the final code: 77 checks):
- **M1** a covered one-way is never left out (`body.AddCollisionExceptionWith(platform)` commented out) → 7 FAIL:
  "windmill: with the rule a fighter on the balcony under a turning sail does not tremble (95 floor flips …)", "the sail
  decides — the body is never in the sail and standing on the balcony on the same tick", the crab's, the BOSS's, the
  made-up control's.
- **M2** pairs that stand still decide too (the `Moves(...)` term dropped) → 6 FAIL: "unchanged: where neither moves
  nothing is decided — a still one-way under still water drawn in front holds a fighter", "unchanged: a fighter on the
  sacks inside the cypress's crown stands on them", the sacks' set-downs.
- **M3** the one-way behind decides (the rank comparison flipped) → 10 FAIL: "the sail decides …", "the balcony is left
  out for the body on every tick it is in a sail and meets the balcony (0 of 1 ticks)", "DBG: the collision overlay
  marks the balcony left out …".
- **M4** every volume of a moving frame carries (`MotionCarrier` ignored) → 5 FAIL: "sums: a body in two volumes of one
  moving frame is carried once ((-160, 0))", "windmill: a body in two sails at once is carried as one sail carries it,
  ω·r (… at most 2.00 × ω·r)".
- **M5** a part ties with its object (`MapObjectPhysics` gives parts the root's rank) → 9 FAIL: "ranks: the sails (a
  part, drawn after its windmill's picture) are in front of the windmill's balcony …" and the windmill's tremble lines.
- **M6** a left-out volume still counts (`SoftVolumeSet.Recompute` ignores the omission) → 4 FAIL: "sums: a left-out sea
  adds nothing …", "harbour: with the rule the sea is left out while it stands on the deck (398 ticks in the sea
  standing …)".
- **M7** the DBG overlay marks nothing → 1 FAIL: "DBG: the collision overlay marks the balcony left out for the player
  while it is in a sail (0 of 70 ticks dashed …)".
Clean after the run: `OverlapRuleCheck: OK (77 checks)`; `git status` shows the sources as committed.

## QA-manual entry (for `Docs/Instructions/40-QA.md` §(2) — not edited here; the lead's to paste)

> **The overlap check** — `res://Scenes/Dev/OverlapRuleCheck.tscn`, headless, about 15 s: for the overlap rule
> (`MapObjects.gdd` §7a: `OverlapRule`, `MapDrawRank`, a builder that stamps ranks), a soft volume's carry or what a
> body's `SoftVolumeSet` leaves out, a moving object's colliders, the windmill, the harbour's boats, or the DBG
> overlay's left-out marking. Exit 0 = clean; last line `OverlapRuleCheck: OK (N checks)`. Each windmill and harbour
> promise is held against the same stage with the rule switched off (`OverlapRule.SwitchedOff`), which must show the
> fault. `-- --trace=DIR [--label=L]` writes the balcony's tick-by-tick traces (CSV) instead; `-- --survey` lists every
> place on every map where two blocks meet and what the rule does there (read it after adding a moving object or a
> map); `-- --shots=DIR` takes the pictures (windowed only).

And in `CLAUDE.md`'s check list (the lead's): "for the overlap rule (`OverlapRule`, `MapDrawRank`, a soft volume's
carry, a moving object's colliders) also the overlap check, `res://Scenes/Dev/OverlapRuleCheck.tscn`".

## Caveats (for the topic skills; not edited here — `.claude/skills/` is the lead's)

- **`fableland-units-physics` — Two rules on one body take turns, one tick each: the floor and a moving volume's carry
  made a fighter tremble (2026-12-14, the overlap rule).** *Symptom:* on Windmill Hill's balcony under the turning
  sails `IsOnFloor` flipped every tick, 95 times in 5 s, and the pose with it. *Rule:* where a moving block and another
  meet at a body, one decides — the one drawn in front (`OverlapRule`, `MapObjects.gdd` §7a); never let a floor and a
  carry both act. *Why:* on the floor the vertical intent is zeroed and the carry lifts the body a fraction of a pixel;
  off it, swimming's drop puts it back; each state undoes the other on the next tick.
- **`fableland-units-physics` — A swimmer standing still on a floor has no slide collision: ask the space what it
  stands on.** *Symptom:* the rule never saw a fighter on a bobbing boat's deck as standing on it (the sea stayed). *Rule:*
  `IsOnFloor()` and a shape query in a band under the feet (`OverlapRule.FloorOneWay`), not `GetSlideCollision`. *Why:*
  with no vertical intent the body is held by the floor snap, and a snap adds no slide collision.
- **`fableland-units-physics` — The volumes of one moving frame carry once.** *Symptom:* a body near the windmill's hub,
  in two sails, moved at 2.6 m/s (2 × ω·r). *Rule:* a moving volume's carry counts once per frame
  (`SoftVolume.MotionCarrier`, `SoftVolumeSet.FlowAt`). *Why:* the v0.11.1 identical-carry rule again: four polygons of
  one rigid part are one thing.
- **`fableland-map-editor-objects` — A rule over every overlap is too wide: survey every map before switching one on.**
  *Symptom (the survey, never shipped):* "the front block decides" everywhere would have dropped a body through the
  market's awnings under the tub-tree crowns and the garden's rose arches under topiaries, and made Loong's Nest's
  shells dry ground in its sea. *Rule:* the overlap rule acts only where one of the two blocks moves; read
  `OverlapRuleCheck -- --survey` after adding a moving object. *Why:* what stands still was laid together on purpose.
- **`fableland-map-editor-objects` — A new builder of map colliders stamps their draw rank.** *Rule:*
  `MapDrawRank.Stamp` on every one-way body and soft volume (the arena's and the Playtest's tile passes and
  `MapObjectPhysics` do); an unstamped block takes no part in the overlap rule. *Why:* gameplay reads only the number;
  the map's drawing order is known only where the map is built.
- **`fableland-headless-checks` — An Area's enter event lands after the move: a reader sees the volume before the next
  tick's rule does.** *Symptom:* with the rule on, the probe still read "in the sea" for one sample per bob on the
  boat's deck. *Rule:* decide in `EnterSoftVolume` too (`OverlapRule.Admit`), before the crossing cue. *Why:*
  `body_entered` fires in the physics flush, after `_PhysicsProcess`; the next tick's rule comes too late for anything
  read in between (a frame's feedback state, a cue).
- **`fableland-headless-checks` — A probe that waits for "a moment the balcony is free" may wait for ever: measure the
  geometry first.** *Symptom:* the first probe found no moment when a fighter's box on the balcony was out of every
  sail. *Rule:* compute the share of time a spot is covered before staging around a gap (`FreeBeforeASail` was
  replaced by a stage set down with the rule off). *Why:* the sails cover the balcony's middle all the time.

## My choices (the owner's to change)

- Only where one of the two blocks moves (the survey).
- Solids never take part; two volumes keep adding up; ties and undrawn blocks are left alone.
- The grace: 0.1 s.
- The body as a whole decides: in the volume at all, not "the volume covers its feet".
- No crossing cue (`soft.enter` / `soft.exit`) when the rule leaves a volume out or gives it back.
- No data override of the order (nothing needed one); the windmill's balcony follows the rule (see above).
- The DBG overlay's mark: a dashed white outline and a legend row "left out for you  N" (N blocks, not shapes).

## Not done / not verified

- The windmill's balcony as a calm floor (the owner's call, above).
- The before numbers on `ec333ea` with exactly the check's stage (the switch-off stands in for it; it keeps the carry fix).
- Seen in other checks' logs and not from this work (both are in code this branch does not touch): SeagullCheck's 10
  "Can't change this state while flushing queries" (`PoopProjectile.OnBodyEntered` adds a `PoopHazard` in a physics
  callback, `Scripts/Foes/PoopProjectile.cs:76`), and CleopastarCheck's 85 "Parameter "t" is null"
  (`CleoDuatMirror.KeepEdges` reads a texture headless, `Scripts/Protagonists/Cleopastar/CleoDuatMirror.cs:134`).
