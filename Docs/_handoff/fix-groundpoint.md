# Hand-off: `groundpoint` — a body is in a soft volume by its ground point (2026-12-14)

Branch `worktree-agent-adcc448e699c1569f` (worktree `.claude/worktrees/agent-adcc448e699c1569f`), on top of `8acecdfd`
(v0.22.8). No version bump (the lead merges). Scratch: `/private/tmp/claude-501/s/183330868486/scratchpad/agents3/groundpoint`
(`logs/`, `shots/`, `rhythm/`, `mut/`, `viz/`; the "before" numbers and pictures came from a detached worktree of
`8acecdfd` in `base/`, removed again).

**Status: done** except what "Not done" lists. Every check green on the final code (see "Checks").

## The owner's words (2026-12-14)

> Thats a good idea and I think all softvolumn should be like that, only check the ground point rather than any parts
> of the protagonist

(Answering the proposal to decide the windmill's balcony by the spot under the fighter's feet. Earlier the same day, on
a tag that would make the balcony always win: "right now the player can be visible in front of the sail, and if sail
pass but the player "seems" standing on the balcony when the balcony is actually unable to see, that looks strange
too, asif the player is floating in the middle of the air and the sail doesn't work on it". What is seen decides.)

## The rule and the ground point

**A body is in a soft volume while its ground point is inside the volume's shape, and not otherwise.** Every soft
volume (map tiles and objects, liquid pools, kit volumes), every body that joins one: fighters (the player, BOSSes),
foes, PumpKing's soul flight. Everything that follows from being in follows the new membership: swimming, the drop,
the resistance, a current, a moving volume's carry, the jump refresh, the jump cut's exemption, `Submerged` (and the
audio mix and VFX that read it), the cues `soft.enter` / `soft.exit`, the overlap rule.

**The ground point** (`GroundPointRule`, `Scripts/Gameplay/World/SoftVolume.cs`) — one definition for every kind of
body: the middle of the lowest edge of the body's collision box, in the world — a walker's soles, the spot a flyer
would land on (the seagull: the bottom of its 80 × 56 box), the lowest point of a round body — lifted into the body by
`insetM` = **0.05 m**; a member stays in until the point is `edgeMarginM` = **0.05 m** outside the shape
(`Data/Balance/Shared/SoftVolume.json`, typed `SoftVolumeNumbers`, a row in `BalanceRegistry`). A fighter's is
`Feet` − 0.05 m; a foe's is read off its box (a seagull's `Feet` is not its box's bottom: its `FootOffset` is the
crab's). A body drawn larger (a BOSS's `BodyScale`, a foe's variety) has a larger box, read as it stands.

## How membership is computed, and why

- The engine's overlap (`Area2D.BodyEntered` / `BodyExited`: the whole box) only names the volumes a body is **near**:
  `SoftVolumeSet.Approach` / `Leave`, from `CharacterController.EnterSoftVolume` / `ExitSoftVolume` (the same on
  `BaseFoe`). `Leave` also ends membership (a box out of a volume cannot have its point in it; a kit's teardown calls it).
- Each physics tick, first thing — before hit-stop and a kit's lock, and in PumpKing's soul flight, which skips the
  base tick — the body calls `SoftVolumeSet.Refresh(GroundPoint, EdgeMarginPx)`: of the near volumes it is in those
  whose shapes contain the point (`SoftVolume.Covers`, exact for rectangles, circles, convex polygons and capsules,
  through each shape's current global transform), and a member stays while the exact distance to the shape is within
  the margin (`SoftVolume.Holds`). Newcomers go to `OverlapRule.Admit`, then one crossing cue if "in a medium at all"
  changed (`RefreshSoftVolumes`, both bodies).
- A moving volume carries a body by its own velocity **at the ground point** (`FlowAt(GroundPoint)`; it was the body's
  centre), so the point stays put in a turning sail instead of sliding through its edge.
- Why (mine; the owner's to change): **exact for turning and moving volumes** (the shapes are read where the motion
  posed them this tick; `MapObjectMotion` runs at physics priority −100, before any body); **free near no volume** (no
  candidate, no test, no physics query); **no layer or scene change** (soft volumes stay on collision layer 0, where a
  point query could not find them; a foot probe would need an extra Area per body whose events again land after the
  move). A volume's shapes are listed once (`SoftVolume._shapes`, again when its children change, a convex polygon's
  points read once), so a tick allocates nothing.
- **No flicker at an edge:** the 0.05 m margin (equal to the inset: a body leaves a volume through its top exactly when
  its soles cross the surface). The check finds no crossing undone within 3 ticks anywhere it looks.
- **The head is not the ground point.** "Up pushes only while the head is under" (`SoftVolumeSet.Covers`) asks every
  medium in `Near`: in a sea laid as tiles a swimmer's feet are in one tile and its head in the one above (see
  Caveats — this was the first failure).

## Survey (code, maps, kit volumes)

### Code that reads membership (all now read the ground point's)

| Where | What it reads | Change |
|---|---|---|
| `CharacterController` | swimming (`Swims`), the drop, `SwimVertical`/`Swim`, `Resist`, gravity share, `FlowAt` carry, external damping, jump refresh, `Covers(Crown)` for Up, `Submerged`, crossing cues, a platform drop cancelled on entry | membership by the point; carry at the point; Up asks the near media; `GroundPoint`, `InSoftVolume`, `SoftVolumesInside`, `SoftVolumesNear` |
| `CharacterController.MoveFeel` | `InMedium`: a stroke is never cut | follows |
| `BaseFoe` | `Resist`, gravity share, carry, damping, `Submerged`, cues | as a fighter's |
| `OverlapRule` | `Inside`; `Admit` on entries | unchanged code, reads the new membership |
| `PumpKing` soul flight | (skips the base tick) | refreshes membership in its own tick |
| `Pixolotl` | `Swimming` (clips, hover) | follows |
| `CleoStar.TryConsumeForExhaustedJump` | was the star volume's own box overlap (`_insideStarVolume`) | asks `cleo.InSoftVolume(star volume)`; `_insideStarVolume` kept for the teardown only |
| `CleoBlackhole` | `_inVoid` (box) for the teardown | unchanged (teardown only) |
| `AudioDirector`, `VfxTable`, `SfxTable` | the player's `soft.enter`/`exit`, `Submerged` | follow (the underwater mix starts with the feet) |
| `LiquidWorld` | pools are soft volumes (the medium); its burns (`still`, `flood`) are its own box tests | the medium by the point; burns unchanged (the brief) |
| `CollisionOverlay` (DBG) | left-out volumes | + each body's ground point, a diamond filled while in a volume |
| checks | MapContentCheckPhysics (a model's set via `Enter`; real bodies), GoalPlacesCheck and KhMapsCheck (reach models), SeagullCheck (skips submerged samples), FeedbackCheck, AudioCheck, FlowCheck, BossFightCheck, MoveFeelCheck, PixolotlAnimCheck, OverlapRuleCheck | reach models moved to the point; FlowCheck and OverlapRuleCheck restated (below) |

### Places on the maps (`OverlapRuleCheck -- --groundsurvey`, `logs/groundsurvey2.txt`)

57 maps (`Maps`, `Maps/Realms`, `Maps/Dev`), 309 soft volumes; a fighter's 1.5 × 2 m box standing on every floor every
0.25 m (and every quarter second of 18 s where something moves); the old test (the box touches) against the rule.
26 400 stand samples are in a volume by both; no soft volume has a line or concave shape (nobody could be in one).

- **"Side" — 92 places, 183 m of floor:** the half body width at both sides of every volume laid on a floor (reeds,
  tumbleweeds, kelp, bamboo, mist, bubbles, stardust, brambles, every sea's and canal's edge, the boats' decks in the
  harbour's sea): a body walking in goes in when its middle crosses the edge, 0.75 m later than its box did, and out
  likewise. Joints between tiles of one medium are not changes (the point is in the next tile).
- **"Over" — 92 places, 296 m of floor:** a volume over the upper body alone; walking or standing there a body is no
  longer in it (no slowing, no swimming, Up does nothing); it gets in by jumping its feet in:

| Map | Volume (object kind) | floor | it begins over the soles | on |
|---|---|---|---|---|
| vk_windmill_hill | the windmill's sails | 42.0 m | 0.27–1.95 m | the balcony, the cap, the sacks, the ground |
| vk_windmill_hill | cypress crowns | 7.8 m | 0.27–1.89 m | ground, grain sacks |
| vk_windmill_hill | hay cart's hay | 3.8 m | 1.08 m | ground |
| vk_kit_hill_city / windmill_demo (dev) | the windmill's sails | 37.8 m each | 0.27–1.95 m | the windmill, ground |
| vk_market_day | tub-tree crowns | 15.0 m | 0.27–1.89 m | ground, awning stalls, the tubs |
| vk_arcade_canal | orange-pot crowns | 19.0 m | 0.27–1.95 m | ground, colonnades, the pots |
| vk_royal_garden | topiaries | 16.5 m | 0.27–1.89 m | ground, gazebo, rose arches, planters |
| vk_castle_sea_wall | tub-tree crowns; the tower's crown | 14.5 m; 3.3 m | 0.39–1.89 m; 0.33–1.58 m | ground, tubs; the tower top |
| vk_pomegranate_orchard | pomegranate trees, farmhouse, hay cart | 10.8 + 2.8 + 4.0 m | 0.27–1.95 m | ground, the well |
| vk_bell_terraces | cypresses, small orange pot, cottage roofs | 7.3 + 4.5 + 1.5 m | 0.27–1.89 m | ground, stairs, roofs |
| vk_fishermens_row | net frames; cottage | 8.5 m; 0.8 m | 0.39 m; 0.27–0.52 m | ground; roof |
| vk_kit_* (dev kits), objects_demo, behaviours_demo | the same kinds | | | |

**No map was changed.** No road and no goal place depended on a volume catching a body by its head or side:
GoalPlacesCheck (`OK (4540 checks, 580 goal points, 28 notes)`, the same verdicts and notes as with the old model) and
KhMapsCheck (`OK (3550 checks)`) are green with their models moved to the rule; MapContentCheck's canal exits (swim up,
jump out onto the bank) pass with a real fighter. Visible changes worth the owner's eye: the **fishing nets** on their
frames (`vk.net_frame`, "soft (slows)" in `VanillaKingdomMaps.gdd`) hang from 0.39 m up, so a walker under them is no
longer slowed — only a body that jumps into them; the **hay carts'** hay and the crowns likewise. If the nets should
slow walkers, their polygon would reach the ground (`net_frame.object.json`) — not done, the rule is the owner's and
the picture shows the net hanging over the feet.

### Kit volumes and the rest

| Volume | What it is | Before → after |
|---|---|---|
| **Cleopastar's star jump volume** (`CleoStarSoftVolume`, only she is in it) | the exhausted-jump support + a passive slow | **before** (radius 0.5 m, her box): the star within 0.5 m of any part of her 1.5 × 2 m box — 2.5 m × 3 m (7.3 m²); by her ground point at 0.5 m it would be a 1 m disc; **now radius 1.5 m** (the follow-up): a 3 m disc round her ground point (7.1 m²). Against a flyer: nothing (it affects only her). No exception switch. FlowCheck holds both sides |
| **Cleopastar's black hole, the Duat void** (`CleoBlackhole`) | one volume over the whole sub-realm, walls at its view | unchanged: the walls keep every body's point inside it (fighters, foes, flyers) |
| **Liquid pools** (`LiquidWorld`) | the medium of a basin, as deep as its level | a body on the bed is in once the level passes 0.05 m (was: any overlap); a body at the rim with its box in the liquid but its feet out is not slowed — **its burn is LiquidWorld's own box test and still lands** (unchanged, as the brief says) |
| Pixolotl's bubble, Pomegraknight's seed, PumpKing's head, Cleopastar's flying stars | projectiles, not bodies | their own tests; soft volumes are Areas they pass through — unchanged |
| PumpKing | soul flight | refreshes its membership in its own tick (it skips the base tick) |
| Sifu Pangda | Heli "in air and in SoftVolumes" | reads `IsOnFloor` only — unchanged |

No kit volume is a hit test (a field that must touch a body to work), so **no exception** was needed.

## The windmill, by the rule (measured: `OverlapRuleCheck`, `-- --rhythm=DIR`, `rhythm2/*.csv`)

The overlap rule is unchanged. With membership by the ground point and **sails that carry whoever they take**
(follow-up, below): the balcony holds a fighter while no sail covers the spot under its feet; a sail whose cloth reaches
that spot takes it and carries it round; **no trembling at any moment** (one change of footing per sail, never in a
sail and standing at once). The spot under the feet, over a turn (18 s, four sails), and a real fighter set down in each
gap and watched 20 s:

| Where | free (stands) per sail | under a sail per sail | per turn: free / under | a real fighter |
|---|---|---|---|---|
| middle | 1.70 s (1.58–1.80; the four sails differ a little) | 2.79 s | 6.8 / 11.2 s | stood 1.42–1.63 s (within 0.02 s of the gap); taken, still in that sail 20 s later (7 passages) |
| west end | 2.26 s | 2.21 s | 9.0 / 9.0 s | stood 2.00–2.18 s; still in that sail 20 s later (4) |
| east end | 2.32 s | 2.17 s | 9.3 / 8.7 s | stood 2.05–2.23 s; still in that sail 20 s later (4) |

(The lead's 1.6 s standing in 4.5 s was close: 1.70 s.) A crab and BOSS Pomegraknight the same. Before the follow-up,
with the sails' foliage drop (1 m/s), a fighter taken at the middle or the east end slid out of the leading edge in
0.10–0.20 s and fell under the balcony (west of the hub it rode 5–6 s). Let go over the balcony while a sail's cloth is
in the air above it, a body is in the sail on the way down. Without the overlap rule a body taken east of the hub is
dragged along the balcony, in the sail and standing at once (132 ticks, 4 m); with it, never. The harbour's boats hold
as v0.22.7's check said (with the overlap rule off a fighter on the deck is in the sea 364 ticks of 9 s; with it, 0).

## Follow-up (the lead, 2026-12-14): the sails carry; the star keeps its reach

- **The sails** (`a7f1af93`): their soft settings `stagnationIndex` 0.3 (as before), **`gravityIndex` 0** (no drop: a
  swimmer left alone settles where it is in the cloth) and **`gravityScale` 0** (no gravity inside: a foe, carried
  passively, otherwise sinks at its cap — 0.3 × its top speed — and slides out as the fighter did). Why both: the drop
  alone holds a fighter, not a crab. The soft tuning had no way to say "no drop" (GravityIndex was the scene's 0.1 for
  every map volume), so it gained `gravityIndex` (`SoftVolumeTuning`, `SoftTuningData`, `ObjectKindRegistry.TuningOf`,
  `MapCollision.ApplyTuning`, validated 0..1, unset = 0.1; `MapCreation.gdd` §2.2a). Set in the art builder
  (`Tools/realm_art/vk_objects.py`: the sails' colliders; its motion's sign brought to the shipped sidecar's, which it
  had drifted from — regenerated as it stood it would have turned the sails the other way) and carried by
  `Tools/map_objects/objectkit.py from-art`, which now keeps a sidecar's own soft settings; `windmill.art.json` and
  `windmill.object.json` regenerated — only the soft settings differ. The dev maps' windmills are the same kind.
  A fighter riding to a sail-tip goal point: within 0.08 m of it (in a sail 51 ticks); GoalPlacesCheck green (its model
  does not swim moving volumes).
- **The star** (`620ac9d6`): `shots.star.jumpVolume.radiusM` 0.5 → **1.5** (Cleopastar.json; BOSS Cleopastar inherits
  it). Region where her feet may be: before (0.5 m touching her box) 2.5 m wide × 3 m tall, 7.3 m², from 2.45 m under the
  star to 0.55 m over it; by the ground point at 0.5 m, a 1 m disc; now a 3 m disc, 7.1 m², centred on the star. Marked
  "(mine; the owner's to change)" in `Cleopastar.gdd`. FlowCheck: her feet 0.5 m beyond the reach under the star with her
  head in its circle spend nothing; her middle at the star (the original line) spends it.

### The follow-up's checks (one after another, on `48d3390c`)

`OverlapRuleCheck: OK (262 checks)` · `GoalPlacesCheck: OK (4540 checks, 580 goal points, 28 notes)` · `MapContentCheck: OK
(5128 checks, 565 tile kinds)` · `ForegroundCheck: OK (532 checks)` · `PlaytestCheck: OK (60 checks)` · `CleopastarCheck: OK
(68 checks)` · `FlowCheck: OK (101 checks)` · `BossFightCheck: OK (763 checks, 16 boss(es))` (run by itself; see below) ·
`BalanceCheck: OK (332 checks, 53 files)` · `DictionaryCheck: … 3073 checks, 0 errors, 0 warnings — PASS` · `RunWalkCheck: OK
(2077 checks, 7 worlds)` (last). In the sequence BossFightCheck failed again on "her fight on The Royal Garden: in the fight
she must slash, blush and spin (slash 0, blush 1, tornado 1)", with another session's checks running beside it both
times: BOSS Pomegraknight's fight there goes one of two ways (a seed at 6.5 s, or a tornado at 9.5 s that leads to all
three moves), and the seed way came only under that load. Run by itself it took the tornado way and passed (twice in
all). Nothing of the sails or the star is on that map (the Royal Garden has no windmill and no Cleopastar).

## Files

- New: `Data/Balance/Shared/SoftVolume.json`, `Scripts/Data/Numbers/Shared/SoftVolumeNumbers.cs` (+ `.uid`),
  `Scripts/Gameplay/World/Dev/OverlapRuleCheck.GroundPoint.cs` (+ `.uid`; the made-up-ground probes, `--rhythm`),
  `Scripts/Gameplay/World/Dev/OverlapRuleCheck.GroundSurvey.cs` (+ `.uid`; `--groundsurvey`),
  `Scripts/Gameplay/World/Dev/GroundPointShots.cs` (+ `.uid`) and `Scenes/Dev/GroundPointShots.tscn` (the pictures).
- Changed: `SoftVolume.cs` (`GroundPointRule`; `Covers`/`Holds` exact, capsules, lines hold nothing; the shapes cached;
  `SoftVolumeSet.Near`, `Approach`, `Leave`, `Refresh`, `Contains`; `Covers` asks the near media),
  `CharacterController.cs`, `BaseFoe.cs` (membership step, `GroundPoint`, the carry at it, read-only accessors),
  `PumpKing.cs` (soul flight refreshes), `CleoStar.cs` (the support asks her membership), `CollisionOverlay.cs` (the
  ground point diamond, a legend row), `BalanceRegistry.cs`, `GoalPlacesCheck.cs` and `KhMapsCheck.cs` (reach models),
  `OverlapRuleCheck.cs` (the windmill restated; crabs held from their first tick), `FlowCheck.cs` (the star).
- Docs: `Gameplay.gdd` (soft volumes: the rule, the owner's words, what a player notices; the sea's leap; the overlap
  paragraph), `MapObjects.gdd` §7, §7a (the rule on the windmill, its table), §13, the decisions log (the balcony entry
  updated, a new entry), `MapCreation.gdd` §2.2a (membership; measured leaps), `Tech/T10` §4a.1 (the body's contract),
  `Cleopastar.gdd` (the star's support, reach before/after), `DEBUG_MODE.md` §13.3 (the diamond).

## Checks changed (old line → new line)

- `OverlapRuleCheck` (77 → 234 checks). Restated by the rule:
  - "windmill: … and its height does not shake (… at most 0.5)" → dropped for the stage "a sail over its feet":
    footing flips ≤ 1, medium flips ≤ 1, never in and standing at once (the shake measure read the drop off the
    balcony as shake).
  - "the balcony is left out … on every tick it is in a sail and meets the balcony (≥ 30 ticks)" → the same at a
    moment a sail covers the feet, ≥ 10 ticks.
  - "… the sail carries it round (≥ 0.8 m west in the first second)" → the same, set down under a sail over the feet.
  - "a body in two sails at once is carried as one sail carries it, ω·r" → "nowhere on the balcony is the spot under
    the feet under two sails at once" (geometry) + "a body in a sail is carried by the cloth's velocity at its ground
    point, ω·r there (within 10 %)"; the two-carriers sum stays in `ProbeSums`.
  - "DBG: the overlay marks the balcony left out … (≥ 90 % of ticks from 20 on)" → "on the ticks the rule leaves it out
    (≥ 30 ticks, ≥ 90 %)" + the diamond filled in a sail, hollow standing between sails.
  - "a fighter let go over the balcony under the sails never stands on it and floats in the sail (150 of 180)" → let go
    where a sail covers it (≥ 45 of 90 ticks in it, never standing) + let go between sails: it lands and stands until
    the next sail.
  - "a fighter in a sail swims to a sail-tip goal point (… ≥ 60 ticks in a sail)" → ≥ 30 ticks (in a sail is by the
    feet now; it still comes within 0.05 m of the tip).
  - "premise — without the rule a sail's tip drags a body on the sacks" and "with the rule the sacks hold a body still
    while the tip passes … the sail left out" → "a sail's tip passing over a fighter on the grain sacks reaches its
    upper body only — it stands, not in the sail, not carried" (the tip never reaches the feet there).
  - "unchanged: a fighter on the sacks inside the cypress's crown stands on them, in the crown" → "… with the
    cypress's crown over its head stands on them and is not in the crown — the crown begins over its feet".
  - The crab's and BOSS's tremble premises kept, staged at a moment a sail covers the feet (`OnMap` now holds a crab
    from its first tick: left alone while it landed it walked off the stage's spot).
  - New: the ground point probes (3 bodies × 8 stages, each tick against the rule, cues, flicker), the rhythm and the
    passages (middle × 4, each end × 2, a crab, a BOSS), the diamond.
- `FlowCheck` (100 → 101): "star: a jump with no charges left inside her stationary star must spend it" placed her
  **middle** at the star → now her middle at the star spends nothing (new line, "not in it — the ground point rule"),
  and her **feet** at the star spend it (the old line, restated).

## Deliberate breaks (`mut/run_mutants.py`: one line each, built, the check run, the file written back from git, a clean build at the end)

Seven, all killed, each by lines that name the rule:
- **M1** membership by the whole box (`Refresh` enters every near volume, the point not asked) → OverlapRuleCheck 69 FAIL:
  "ground point: fighter: a still volume over its upper body … — on every tick the body is in the volume exactly while
  its ground point is (39 of 40 ticks off the rule)", "… a volume over the upper body alone does nothing … (40 ticks
  touching its box, 39 in)", the same for the BOSS and the crab, "from the side it goes in when its ground point crosses
  the edge, not when its box does (in at −0.42 m past the edge …)".
- **M2** no edge margin (`Holds` → `Covers` for a member) → **survived the first run** (no stage visited the band: the
  stages' round numbers put an edge exactly on the point or a whole step past it); stage I added ("a volume's edge moved
  just past its ground point and held") → 6 FAIL: "once in, it stays in while its ground point is within the edge margin
  (0.05 m) outside, and is out past it (in on 0 of 36 ticks held 0.030 m out)", for the three bodies.
- **M3** the ground point at the body's middle → 24 FAIL: "its ground point is the middle of its box's bottom, 0.05 m up",
  "jumping up into a volume, it is in once its feet are, not once its head is", the windmill's passages ("stood 8.43 s; the
  spot was free 1.43 s more").
- **M4** the carry at the body's middle → 1 FAIL: "a body in a sail is carried by the cloth's own velocity at its ground
  point, ω·r there (180 ticks carried; off by at most 21 %)".
- **M5** the head asks only the volumes the body is in → MapContentCheck 4 FAIL: "holding Up in the sea must rise at
  swimming speed minus the sink — measured −0.23, expected −2.50", "swimming up a bubble column must add the swim to the
  lift — measured −4.00, expected −9.50".
- **M6** Cleopastar's star support by her box → FlowCheck 1 FAIL: "star: with the star at her middle and her feet under it
  she is not in it — a jump with no charges left spends nothing".
- **M7** a foe never asks its ground point → 14 FAIL: the crab's lines ("… on every tick … (22 of 75 ticks off the rule)",
  "a volume sweeping over its feet takes hold once and lets go once (0 in …)").
After the run: "restoring the clean build: ok"; the sources as committed; the final check run below is on that build.

## Checks (result lines, final code `2c3c5051`, one after another, `logs/summary_final.txt`)

`OverlapRuleCheck: OK (249 checks)` · `MoveFeelCheck: OK (151 checks)` · `MapContentCheck: OK (5128 checks, 565 tile kinds)` ·
`GoalPlacesCheck: OK (4540 checks, 580 goal points, 28 notes)` · `KhMapsCheck: OK (3550 checks)` · `ForegroundCheck: OK (532
checks)` · `PlaytestCheck: OK (60 checks)` · `BossFightCheck: OK (763 checks, 16 boss(es))` (see below) ·
`BossAggressionCheck: OK (98 checks, 16 boss(es))` · `SeagullCheck: OK (209 checks)` · `SoulCheck: OK (72 checks)` ·
`FoeVarietyCheck: OK (66 checks)` · `LiquidCheck: OK (46 checks)` · `LiquidLabCheck: OK (52 checks)` · `LavaTrapCheck: OK
(71 checks)` · `TsunamiCheck: OK (73 checks)` · `CollisionOverlayCheck: OK (96 checks)` · `PixolotlKitCheck: OK (75
checks)` · `PixolotlAnimCheck: OK (264 checks)` · `CleopastarCheck: OK (68 checks)` · `PomeCheck: OK (27 checks)` ·
`FeedbackCheck: OK (248 checks)` · `VfxCheck: OK (1879 checks)` · `AudioCheck: OK (1283 checks)` · `FlowCheck: OK (101
checks)` · `RealmCheck: OK (44 checks)` · `StatusCheck: OK (98 checks)` · `ObstacleCheck: OK (595 checks)` · `BalanceCheck:
OK (332 checks, 53 files)` · `DictionaryCheck: 60 entries …; 3073 checks, 0 errors, 0 warnings — PASS` · `GameStartCheck:
OK (858 checks)` · `TestingCheck: OK (467 checks)` · `HudCheck: OK (360 checks)` · `RunWalkCheck: OK (2077 checks, 7
worlds)` (last).

BossFightCheck failed once in the full run, "her fight on The Royal Garden: in the fight she must slash, blush and spin
(slash 0, blush 1, tornado 1)" — another session's checks were running on the machine at the time, and her fight went
another way (first hurt at 6.5 s with a seed instead of 9.5 s with a tornado). Run alone it passed, with the course of
every earlier run (9.6 s, slash 1, blush 2, tornado 2). FlowCheck and OverlapRuleCheck (the new timing probes) were run
twice more each: green. The content check's physics lines differ from the base commit only in the three leaps (sea 2.1 →
2.6 m, swamp 1.1 → 1.5 m, bamboo 5.1 → 5.3 m; `logs/base_physics.txt` against `logs/new_physics.txt`).

## Pictures (scratch `shots/`; DBG's overlay on; "before" taken on `8acecdfd` with the same tool, same moments)

- `windmill_1_gap_before.png` / `_after.png` — the balcony's middle while no sail covers the spot under the fighter's
  feet (a sail is over its upper body): before, it cannot stand (in the sail by its box, under the balcony, the balcony
  dashed); after, it stands (the diamond at its feet hollow).
- `windmill_2_sail_over_feet_before.png` / `_after.png` — a moment after a sail's cloth reaches the spot under its
  feet: after, the sail takes it (in a soft volume, not standing, the balcony dashed, the diamond filled); before, as in
  the gap.
- `windmill_3_carried_after.png` — 2.5 s later: the sail carries it round, up the west side (after the follow-up; the
  three windmill "after" pictures were taken again then).
- `crown_1_under_before.png` / `_after.png` — a fighter on the ground under the market's tub tree, the crown over its
  head: before "in a soft volume: YES", after "no".
- `crown_2_holding_up_before.png` / `_after.png` — the same after holding Up for a second: before it swam up into the
  crown by its head; after it stands on the ground.
- `windmill_balcony_rhythm.png` — the chart: the spot under the feet at the middle and both ends over two turns (stands /
  under a sail), and a real fighter in every gap, watched 20 s (stood, then in the sail to the end). Drawn by `viz/rhythm_chart.py`
  (Pillow; palette checked with the dataviz validator: two slots pass, the orange under 3:1 so every bar is labelled).

## My choices (the owner's to change)

- The ground point: the middle of the bottom of the box, **0.05 m** up; the edge margin **0.05 m**, equal on purpose.
- One definition for every body: a flyer's ground point is the bottom of its box too (the seagull), not its middle.
- Membership decided at the top of each body's tick from its own position (the engine's overlap only as candidates).
- A moving volume carries by its velocity at the ground point.
- Up asks every medium the box touches ("the head is under the water", whichever tile).
- The windmill's sails: no drop, no gravity inside (the follow-up): whoever they take goes round until it swims, jumps
  or is knocked out — for ever if left alone. The fishing nets keep their shape (walkers under them are not slowed).
- The DBG diamond (7 screen px, filled while in a volume) and its legend row.
- Cleopastar's star: radius 1.5 m (the follow-up), the same room as before, centred on the star.

## QA-manual entry (for `Docs/Instructions/40-QA.md` §(2) — the lead's to paste; replaces v0.22.7's overlap entry)

> **The overlap and ground point check** — `res://Scenes/Dev/OverlapRuleCheck.tscn`, headless, about 30 s: for the
> ground point rule (a body is in a soft volume while its ground point is inside: `SoftVolumeSet.Refresh`,
> `GroundPointRule`, `Data/Balance/Shared/SoftVolume.json`), anything that reads soft-volume membership, a soft
> volume's carry, the overlap rule (`MapObjects.gdd` §7a: `OverlapRule`, `MapDrawRank`), a moving object's colliders,
> the windmill, the harbour's boats, or the DBG overlay's left-out marks and ground point diamonds. Exit 0 = clean;
> last line `OverlapRuleCheck: OK (N checks)`. On made-up ground a fighter, a BOSS and a crab are in a volume exactly
> while their ground point is, tick by tick; the windmill's rhythm and passages are measured; each overlap promise is
> held against the same stage with the rule switched off. `-- --groundsurvey[=FILE]` lists every place on every map
> where the ground point and the whole-box test differ for a standing body (read it after adding a soft volume or a
> map); `-- --survey` lists where two blocks meet; `-- --rhythm=DIR` writes the balcony's rhythm (CSV);
> `-- --trace=DIR`, `-- --shots=DIR` as before. The pictures: `res://Scenes/Dev/GroundPointShots.tscn -- --out=DIR
> --tag=after` in a window (it compiles on an older checkout too, for the "before" half).

And in `CLAUDE.md`'s check list (the lead's): "for soft-volume membership (the ground point: `SoftVolumeSet`,
`GroundPointRule`, `Shared/SoftVolume.json`), the overlap rule … also the overlap check,
`res://Scenes/Dev/OverlapRuleCheck.tscn`". `KNOWLEDGE.md`'s soft-volume convention (and the units-physics caveat "A body
is 'in' a volume while any part overlaps") should say: in while its ground point is inside (the lead's to edit).

## Caveats (for the topic skills — the lead's to add)

- **`fableland-units-physics` — A body's head is not its ground point (2026-12-14).** *Symptom:* with membership by the
  ground point, holding Up in the sea rose 0.2 m/s instead of 2.5, and a bubble column swum up at 4.0 m/s instead of
  9.5 (MapContentCheck). *Rule:* "is the head under?" (`SoftVolumeSet.Covers`) asks every medium the body's box touches
  (`Near`), not only the ones it is in. *Why:* a sea is laid as tiles; the feet are in one, the head in the next, and
  the body is in only the tile its point is in.
- **`fableland-units-physics` — The engine's area overlap left a body in the water a tick after its soles had left it.**
  *Symptom:* deciding membership from the body's own position, a jump out of the sea at its surface cleared 2.6 m
  instead of 2.1 (swamp 1.5 instead of 1.1, bamboo 5.3 instead of 5.1): the old build still braked the body on the
  tick after its soles crossed the surface (traced tick by tick in both builds, same speeds until then). *Rule:* a
  number that turns on one tick at the edge of a strong medium is fragile — measure it in both builds before calling a
  change a regression, and write the new one down. *Why:* at the sea's drag one tick of brake is 2.6 m/s of launch.
- **`fableland-units-physics` — Taken is not carried: measure the ride.** *Symptom:* on the windmill a fighter taken by a
  sail at the middle was let go after 0.15 s and fell; at the west end it rode 5.5 s. *Rule:* a body taken at a moving
  volume's leading edge leaves at once if its own drop points out of the volume there; a check measures how long a
  body stays, not only that it went in. *Why:* in the cloth's frame the body moves only by its own swimming and drop.
- **`fableland-headless-checks` — A rule decided at the top of a body's tick can be predicted tick by tick.** Record,
  right after the `physics_frame` signal (before any node processes), the body's ground point, the volume where it is
  put, and whether the engine already names it near (`SoftVolumesNear`); compare with what the body decided after the
  tick. The engine's own overlap arrives a tick after a move or a teleport.
- **`fableland-headless-checks` — A crab left alone while a probe sets it down walks off its spot.** *Symptom:* the
  crab "stood 0.77 s" of a 1.43 s gap; it had walked 1 m while landing. *Rule:* hold a probe's foe from its first tick
  (`ApplyTrapped` in the set-down too), and assert where it came to rest.
- **`fableland-headless-checks` — A margin no stage visits is not held.** *Symptom:* the mutant "no edge margin" left
  the ground point probes green: every stage moved an edge by round numbers, so on every tick the point was exactly on
  the edge or a whole step past the margin. *Rule:* a tolerance gets a stage that parks the point inside it (a volume's
  edge moved 0.6 × the margin past the point and held), and the mutant that removes it is run.
- **`fableland-headless-checks` — A moving volume leaves the air over a floor later than the floor.** *Symptom:* a body
  let go 0.5 m over the balcony "between sails" fell through a sail's trailing edge still in the air above, was in the
  sail and floated down through the balcony. *Rule:* pick the moment from the whole path's geometry, not the spot on
  the floor.

## Not done / not verified

- The owner's word on: the sails carrying for ever whoever does not swim out; the fishing nets no longer slowing
  walkers; the star's 1.5 m; the numbers.
- `KNOWLEDGE.md`, `CLAUDE.md`, `40-QA.md` and the skills are the lead's (texts above).
- The ground point on a slope: a body's box rests on a corner there and its middle hangs up to 0.375 m over the
  ground (`SlopeStance`); a volume laid along a slope would hold a body there only if it reaches that high. No shipped
  volume lies on a slope (the survey found none of the kind); noted, not handled.
