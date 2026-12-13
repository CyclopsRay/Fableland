# exp-goals — where every map's goals stand (2026-12-13)

Branch `worktree-agent-ab5bcfaaade0436fa`, worktree `.claude/worktrees/agent-ab5bcfaaade0436fa`, on top of `fe95c89`
(v0.22.1). No version bump (the lead's). The owner's words (2026-12-13):

> 4. Check each map, if their goals are set in the reasonable places.

## 0. State

| Step | State |
|---|---|
| Audit of every shipped map a run can be dealt (41 maps, 580 mission points) | done: §3, the tables in §11 |
| Fixes | done: two maps (three points) and the goal draw (§4) |
| The check, `res://Scenes/MapCreation/GoalPlacesCheck.tscn` | done, green: `GoalPlacesCheck: OK (4540 checks, 580 goal points, 28 notes)` |
| Deliberate breaks | done: eight, each failed by name (§7) |
| Pictures (`GoalPlacesShots.tscn`) | done: `Docs/_handoff/exp-goals/` (§6) |
| The rule in `Docs/MapCreation.gdd` §9 | done (§8) |
| The other checks of the brief | done, all green (§9) |
| QA manual entry | text in §12, for the lead to paste into `Docs/Instructions/40-QA.md` |

## 1. What a goal's place is (read from the code)

- A fight's goal objects stand on the map's **Level Goal points**: `CombatMapBuild.LevelGoalsFor(goal)` (tile
  `goal.level` markers serve every goal; a `core.goal` object only the goals its `for` names; a `core.perch` only
  `boss`). `GameManager` keeps them as `LevelGoalPoints`. A point is a 2 m body's centre: its feet are a metre under it.
- **Collection** keeps `CollectionMission.Concurrent` (3) cores out, each for `DespawnTime` (12 s), then moves it;
  a core on a moving part rides its anchor (`PlaceAtLevelGoal`). **Protect** puts one core on one point
  (`RandomLevelGoalPoint`). **Destroy** puts `MissionTable.DestroyObjectives(level)` objectives out (2, 3, 4, 5 at
  LV1, 2, 3, 5); an objective is a `CharacterBody2D` with gravity, centred on its point, so it falls to what is
  under it. **Boss** stands the boss on the perch farthest from the player (`BossArena.FarthestFrom`).
- A Vanilla Kingdom or Kingdom of Horror map is designed with five claim points, one protect point and three
  destroy points (`VanillaKingdomMaps.gdd` §2.1, `KingdomOfHorrorMaps.gdd`); a tile map's 6 to 12 points serve
  every mission.

## 2. The rule (what the check holds every point to)

The thresholds are mine; the owner's to change. Each is a named constant at the top of `GoalPlacesCheck.cs`.

1. **In the map**: the goal's 2 m body inside the map's rectangle (the camera's limits; the sealed walls).
2. **Not in the ground**: what the mission puts there (a core's 60 px box, the protect core, an objective's 88 px
   box, the boss's body) has no solid ground in it.
3. **Standing**: what must stand - the protect core, a destroy objective, a boss on its perch - has ground or a
   one-way at most **0.5 m** under its feet. A wonder core may hover, if a body can touch it (5).
4. **Fair**: its body overlaps no hazard and no **Vine Zone** (a zone whose dealt obstacles could box it in). A
   point in a basin a liquid fills, or in a volume a body swims in, is noted, not failed.
5. **Reached**: from the player's spawn, the least able protagonist touches it (§5). A point reached only by
   walking through a hazard, or only by cutting an obstacle, is noted for the owner; one out of reach even so fails.
   A point on a moving part must be in reach at some moment of every **12 s** (a core's life).
6. **Clear of the spawns**: **2 m** or more from the player's spawn point (a body's width and a core's); a protect
   core or a destroy objective **2 m** or more from every foe nest (`ProtectCore.ContactRange`: a crab born closer
   is already chipping the core).
7. **Enough places, spread**: a collection needs **4** distinct places (3 cores out, one elsewhere for a core that
   moves) spanning **half** the map's width; a destroy needs **5** (LV5 deals five), counting the map's other still
   points it spills onto (§4.1); a boss arena **2** perches. Two points closer than **1 m** are one place.

## 3. The audit

41 shipped maps (`CombatMapCatalog.AllPlayable(false)`), every mission each serves: 580 mission points (a tile
map's point counts once per mission). Before the fixes:

| What was wrong | Where | Kind |
|---|---|---|
| A destroy dealt 4 or 5 objectives onto 3 points (LV3, LV5): two objectives always stood on one point; and every draw (cores, objectives) was free, so they often stacked at any level | 13 maps with 3 destroy points (9 VK, 4 KH); by chance on every map | code: fixed (§4.1) |
| `kh_hollow_yard` o17, claim at the west wall's foot: **1 m** from the player's spawn (a core under the player's feet at the start) | kh_hollow_yard | map: fixed (§4.2) |
| `kh_hollow_yard` o21, protect at the east wall's foot: **1 m** from the east crab nest (every crab born there touches the core) | kh_hollow_yard | map: fixed (§4.2) |
| `starfield_long_horizon` tile (120,14), the summit's goal: **floats 2 m** over the summit (a row over its respawn's cell) - a protect core there is out of every crab's reach, a destroy objective falls 2 m | starfield_long_horizon | map: fixed (§4.3) |

The rest: 576 mission points ok, 28 notes (§6 lists the ones that are the owner's call). The full tables, after the
fixes, are in §11.

## 4. Fixes (before → after)

### 4.1 A collection's cores and a destroy's objectives never share a point (code)

**Why.** `CollectionMission.SpawnCore` and `DestroyMission.Setup` drew every point with replacement
(`RandomLevelGoalPoint`): 3 cores on a map's 5 claim points started with two on one point 52 % of the time (and a
moved core could come back where it was); a destroy's 3 objectives on 3 points stood on distinct points 22 % of the
time; at LV3 (4 objectives) and LV5 (5) on the 13 maps with 3 destroy points two always stacked - one object on the
screen counting as two; on a 6-point tile map 5 objectives stacked 91 % of the time.

**What.** One draw from the same stream as before (the stream advances exactly as it did), from the points nothing
holds:

- `CombatMapBuild.FreeGoalPoint(goal, rng, taken)` (`CombatMapRuntime.cs`): one of the mission's own points no
  core/objective holds; when every one is held, one of the map's other still points (`SpareGoalPoints`); only when
  every point is held does a point take a second. Pure (no arena), so the check draws with it on every map.
- `GameManager.FreeLevelGoalPoint(rng, taken)` delegates to it for the fight's mission. No authored points (the
  legacy arena): the old placement, unchanged.
- `GameManager.PlaceAtLevelGoal(node, rng, taken = null)` returns the point it drew (with `taken`, the free draw); a
  call without `taken` is the old behaviour.
- `CombatMapBuild.SpareGoalPoints(goal)` (`CombatMapRuntime.cs`): the map's goal points that do not serve the goal,
  less every boss perch and every point riding a moving part (an objective has gravity: it cannot ride a sail).
- `CollectionMission`: each core remembers its point; a new core avoids the points the others hold and the one just
  left (moved after 12 s, or picked up: "a replacement spawns elsewhere", and never under the player who just took
  one). `Concurrent` and `DespawnTime` are public now, so the check counts from them.
- `DestroyMission`: each objective takes a point no earlier one holds.

Protect (one core) and Boss (the perches) are unchanged. No other caller (`grep RandomLevelGoalPoint|PlaceAtLevelGoal`);
no check depended on the old draws.

### 4.2 `kh_hollow_yard` (builder `Tools/realm_maps/build_kh_redo.py`, rebuilt with `H1`)

| Point | Before | After | Why |
|---|---|---|---|
| o17, claim "at the west wall's foot" | x 3 m (192 px), h 0 | x 6.25 m (400 px), h 0 | 1 m from the spawn (x 2): now 4.25 m; still at the wall's foot (its walk spans x 0-7.5), clear of the respawn (x 5, 1.25 m) and of the Vine Zones |
| o21, protect "at the east wall's foot" | x 39.5 m (2528 px), h 0 | x 41.25 m (2640 px), h 0 | 1 m from the crab nest (x 38.5): now 2.75 m. The nest stays: west of it is the Vine Zone (x 34-37), where a nest may not stand |

The points are the owner's six collect points (the sketch); only their x on the same floor changed. All five KH maps
rebuilt unchanged first (byte-for-byte), then H1 alone: the diff is these two lines.

### 4.3 `starfield_long_horizon` (builder `Tools/realm_maps/build_maps.py`)

| Point | Before | After | Why |
|---|---|---|---|
| the summit's goal | tile (120,14) [plan (60,7)], feet 2 m over the summit | tile (118,16) [plan (59,8)], feet on the summit | the plan cell under it is the summit's respawn's, so it had been put a row up, floating |

The builder rebuilt every one of its maps: only this line changed in this map - but it also rewrote
`horror_pumpkings_castle.json` wholesale (§10, caveat 1), which was restored from git.

## 5. The check: `res://Scenes/MapCreation/GoalPlacesCheck.tscn`

`Godot --headless --path . res://Scenes/MapCreation/GoalPlacesCheck.tscn [-- --table=/abs/file.md] [-- --dump=MAP_ID]`
(about 30 s: the protagonists and the volumes are measured in real physics at 8x, the maps are built as a run builds
them). Exits 0 when every point holds; each failure is a `FAIL` line naming the map, the mission, the point (its
object id or tile cell), where it is and the reason; `NOTE` lines are the owner's calls. `--table` writes the
tables of §11; `--dump` prints one map's raster as text with what the least able body reached.

- **Bodies.** Each protagonist's run and HELD jump (v0.22.1) measured as `KhMapsCheck` does; the model's body is
  "the least able": the lowest jump, the slowest run, the biggest box, the weakest steering of all five (with the
  reach model's margins: the jump less 0.15 m, the run less 5 %). A point it misses is asked again of each
  protagonist, and fails only if one of them misses it.
- **The map, as built.** `CombatMapRuntime.Build`, then the built colliders are read into a 0.125 m raster: solid
  ground (and the sealed sides), hazards, the volumes a body swims in (still ones; a moving sail is left out), the
  one-way lines (a sloped one cut into level pieces); from the document, the basins, the Vine Zones and the
  obstacles placed by hand (a block, KhMapsCheck's rule). Rule zones are not dealt: what a zone deals (VK clouds,
  vines) is never counted on.
- **Reach.** `KhMapsCheck`'s model on that raster: stands every 0.25 m at every height a box rests at (a slope's box
  on its corner), walks (a 0.13 m step up, 0.19 m down), the eleven ways to leave a stand plus the tap jump and
  three earlier "up, then across", one jump, no sliding up walls, never into a hazard. A volume is entered, swum
  anywhere inside, left out of its bottom or sides by falling, out of its top by a jump that clears it by what was
  **measured** for its tuning (the jump chain: the charge is refilled every tick inside, so a stroke and a second
  press as the cooldown ends - the coyote grace's ground jump just out of it - clear a cloud by 7.1 m, a bamboo by
  9.0 m, the sea by 1.9 m, the swamp by 0.9 m).
- **The arena's draw.** On every map it draws with `CombatMapBuild.FreeGoalPoint` as the missions do: three cores
  and fifteen moves never share a point and a moved core goes elsewhere; five objectives stand on five points (or on
  every place a smaller map has).
- **Proof that it is not too kind.** It found the four wrong points above; §7's breaks each fail by name.

## 6. The owner's calls (not changed)

Pictures (whole map; C claim, P protect, D destroy, B perch, S spawn, R respawn, N nest; a riding point with its
path), from `GoalPlacesShots.tscn`, in `Docs/_handoff/exp-goals/` (full size in the scratch folder
`/private/tmp/claude-501/s/183330868486/scratchpad/agents/goals/shots/`): `kh_hollow_yard_before_goals.jpg` /
`kh_hollow_yard_goals.jpg`, `starfield_long_horizon_before_goals.jpg` / `starfield_long_horizon_goals.jpg` (the two
maps changed), and one per call below: `vk_windmill_hill_goals.jpg`, `vk_fishermens_row_goals.jpg`,
`forgotten_canals_of_the_sun_goals.jpg`, `horror_pumpkings_castle_goals.jpg`, `kh_drowned_path_goals.jpg`,
`kh_hanging_wood_goals.jpg`, `kh_mire_to_gate_goals.jpg`.


| Map | What | Why it is a call |
|---|---|---|
| `vk_windmill_hill` | A destroy has 4 still places (3 destroy points and the hub balcony; the four claim points ride the sails), so at LV5 (zone 6 only) the fifth objective takes a second place | needs a fourth destroy target (a miller's hut roof?): the GDD's destroy list is the owner's. The check notes it (`ByDesign`, "open") |
| `vk_windmill_hill` | The collection's points span 24 m of 56 | by design: "Claim: the four sail tips, the hub balcony" |
| `vk_fishermens_row` | The three destroy points are the three crab nests | by design: "crab pots (the crab nests, and the destroy targets)" |
| `forgotten_canals_of_the_sun` | Five east points (the pit, the east face, the temple's east side) are reached by Cleopastar, Pixolotl and Sifu Pangda (7, 7, 6.5 m/s) only through a hazard (the temple's beams, the obsidian) | by design ("the summit is taken by going over"); the fast two get over unhurt |
| `horror_pumpkings_castle` | Both perches are reached only by cutting the gate's vine | by design (the gatehouse, KingdomOfHorror.gdd §8) |
| `kh_drowned_path` o29 (destroy), `kh_hanging_wood` o28 (protect), `kh_hollow_yard` o17/o21/o23 (the yard's floor), `kh_mire_to_gate` o21 (claim) | In a lava basin: under the liquid when it fills | by design: "in the hollow: go in between pours", "under the furnace: on the floor the lava takes", "on the moat's bed: between turns"; the yard floods 0.6 m |

## 7. Deliberate breaks (each made, run, seen failing by name, restored from git)

| Break | The line it gave |
|---|---|
| `kh_hollow_yard` o17 back to x 3 (on the spawn) | `FAIL  kh_hollow_yard: the claim point o17 at (3, h 5) is 1 m from the player's spawn (it must be 2 m or more)` |
| `kh_hollow_yard` o21 back to x 39.5 (on the crab nest) | `FAIL  kh_hollow_yard: the protect point o21 at (39.5, h 5) is 1 m from a foe nest (it must be 2 m or more)` |
| `kh_hollow_yard` o23 moved into the dais's Vine Zone (x 15) | `FAIL  kh_hollow_yard: the destroy point o23 at (15, h 5) stands in a Vine Zone (dealt obstacles could box it in)` |
| `starfield_long_horizon`'s summit goal back to tile (120,14) | `FAIL  starfield_long_horizon_sl: the protect point tile (120,14) at (121, h 24) floats 2 m over the ground: the protect core must stand where the crabs walk` and `... the destroy point ... has no ground under it: the objective falls 2 m` |
| `vk_harbour_quay` o40 (protect) moved 3 m down into the quay | `FAIL  vk_harbour_quay: the protect point o40 at (16.4, h 3.9) is inside solid ground` (and out of reach) |
| `vk_market_day` o29 (claim) moved to the sky's top | `FAIL  vk_market_day: the claim point o29 at (4.2, h 28.4) is out of reach from the spawn for Pomegraknight, PumpKing, Cleopastar, Pixolotl, Sifu Pangda` (and outside the map) |
| `CombatMapBuild.FreeGoalPoint` ignoring what is held (the old free draw) | 91 lines, e.g. `FAIL  forgotten_high_ground_tf: the arena's draw stood a destroy's 5 objectives on 3 points (the map has 7 places)`, `FAIL  cloud_court_heavens_pl: the arena's draw put two of a collection's cores on one point`, `... put a moved core back where it was, with 10 places free for it` |
| the windmill's open `ByDesign` line taken out | `FAIL  vk_windmill_hill: a destroy deals up to 5 objectives (LV5) - it needs 5 distinct still points (has 3 of its own, 1 more to spill onto)` |

## 8. The rule in the design doc

`Docs/MapCreation.gdd` §9, the bullet "Where a goal may stand (2026-12-13)" after the marker tiles' bullet: the owner's
words, the seven conditions, my thresholds marked "(mine; the owner's to change)", the free draw and the spill, and
the check with its `ByDesign` table.

## 9. Checks run

| Check | Result line |
|---|---|
| GoalPlacesCheck (new) | `GoalPlacesCheck: OK (4540 checks, 580 goal points, 28 notes)` (about 30 s) |
| MapContentCheck | `MapContentCheck: OK (5117 checks, 565 tile kinds)` |
| KhMapsCheck (a KH map changed) | `KhMapsCheck: OK (3391 checks)` |
| ForegroundCheck | `ForegroundCheck: OK (532 checks)` |
| LavaTrapCheck (a KH map changed) | `LavaTrapCheck: OK (71 checks)` |
| LiquidCheck (a KH map changed) | `LiquidCheck: OK (42 checks)` |
| ObstacleCheck (a KH map changed) | `ObstacleCheck: OK (337 checks)` |
| SoulCheck (plays a collection arena; not asked, run for the mission change) | `SoulCheck: OK (72 checks)` |
| RunWalkCheck (enters every shipped map; collections and destroys among them) | `RunWalkCheck: OK (2077 checks, 7 worlds)` (72 s) |
| `dotnet build Fableland.csproj` | 0 warnings, 0 errors |

SeagullCheck not run: no gull nest and no map's bounds changed.

## 10. Caveats worth recording (symptom → rule → why)

1. **`build_maps.py` rewrites `horror_pumpkings_castle.json` wholesale.** Symptom: rebuilding the showcase maps
   to move one goal turned the castle's 24 000-line file into a different map (the greybox before its dress). Rule:
   after any `build_maps.py` run, `git checkout Maps/horror_pumpkings_castle.json` (or run `build_kh_redo.py B1`,
   which dresses it); compare every file. Why: `build_kh_redo.py` re-dresses the castle from that file
   (`BOSS_SOURCE`), so the shipped castle is not `build_maps.py`'s output. (`fableland-maps`, building-maps.)
2. **Goal draws were free.** Symptom: two cores on one point; a destroy's 4th and 5th objective on top of others.
   Rule: a mission that puts out several things draws each from the points nothing holds
   (`GameManager.FreeLevelGoalPoint`). Why: three points and up to five objectives; draws with replacement.
   (`fableland-foes-bosses`, missions.)
3. **A volume is left by a jump chain, not by one stroke.** Symptom: a reach model with the GDD's "a jump clears
   the sea by 2.1 m, a bamboo by 5.1 m" called Cloud Court's upper half unreachable. Rule: measure the exit with a
   second press as the cooldown ends; a cloud gives 7.1 m, a bamboo 9.0 m. Why: inside a volume the jump charge is
   refilled every tick, and just out of it the coyote grace makes the next press a ground jump.
   (`fableland-units-physics`.)
4. **`build_kh_redo.py` with no argument takes over two minutes** (all five maps and the castle's dress): name the
   map (`H1`) when one changed. (`fableland-maps`.)

## 12. A QA-manual entry (for `Docs/Instructions/40-QA.md` §(2); the lead's to paste)

> **Goal places** (`res://Scenes/MapCreation/GoalPlacesCheck.tscn`, about 30 s) — for a map's goal points (`goal.level`,
> `core.goal`, `core.perch`, their `for`), its spawn or nests, a shipped map's terrain, objects or volumes, a map
> builder, or how a mission puts its things on the points (`CollectionMission`, `DestroyMission`,
> `CombatMapBuild.FreeGoalPoint`). It builds every shipped map as a run does and holds every point to
> `MapCreation.gdd` §9 "Where a goal may stand": in the map, not in the ground, standing (what must stand), no hazard
> or Vine Zone, touched from the spawn by the least able protagonist (a reach model on the built colliders, the
> protagonists and the volumes' exits measured in real physics), clear of the spawn and the nests, enough distinct
> places, spread; and it draws with the arena's own draw. Each failure names the map, the mission, the point (object
> id or tile cell), where it is and why. `-- --table=/abs/file.md` writes a table per map; `-- --dump=MAP_ID`
> prints that map as text with what the least able body reached. A map that breaks a rule by design goes in the
> check's `ByDesign` table with the line of its GDD that says so. Pictures: `GoalPlacesShots.tscn` (needs a window).

## 13. Not done, uncertain, not verified

- **The reach model is a model.** It is conservative where it can be (no sliding up walls, margins on the jump and
  the run, the least able body first), and it was proven to fail on unreachable and buried points (§7), but no point
  was walked to by a real protagonist in real physics. Its known simplifications: a goal riding a moving part is
  judged pose by pose against the still map (the moving sails are not swum); a volume's exit is one arc with the
  measured height (the real jump chain is two arcs, longer: the model reaches no further than the game); currents,
  springboards and dealt rule-zone pieces (VK clouds) are never counted on; Cleopastar's second jump never counts.
- **The windmill's fifth objective** (§6) is the owner's: a fourth still destroy place, or not.
- **The thresholds** (§2) are mine. The one most likely to be argued: 2 m from a nest (the core's contact range).
- **The draw change alters which points a seed deals** (the stream advances as before, the points differ): no check
  depended on the old draws; a saved fight never exists (a save never holds a fight), so no save is affected.
- `GoalPlacesShots` frames the whole map with the camera off the spawn, so far backdrop plates sit off their place in
  the pictures; only the markers matter there.
- Not run: SeagullCheck (no gull nest or bounds changed), BossFightCheck (no boss arena or perch changed; the perches
  are unchanged and `BossMission` untouched), the art checks.

## 11. The audit tables (after the fixes)

`h` is metres over the map's bottom edge (not over its main floor). "in a volume" names the built volume.

### cloud_court_heavens_pl — PL high-ground, 112 × 60 m

Spawn (21, h 6); 7 nests. claim 10, protect 10, destroy 10.

| Mission | Point | Where (x, h over the bottom edge, m) | Verdict | Why |
|---|---|---|---|---|
| claim · protect · destroy | tile (28,52) | 29, 6 | ok | stands, reached, clear |
| claim · protect · destroy | tile (82,52) | 83, 6 | ok | stands, reached, clear |
| claim · protect · destroy | tile (52,28) | 53, 30 | ok | stands, reached, clear |
| claim · protect · destroy | tile (58,28) | 59, 30 | ok | stands, reached, clear |
| claim · protect · destroy | tile (20,36) | 21, 22 | ok | stands, reached, clear |
| claim · protect · destroy | tile (92,36) | 93, 22 | ok | stands, reached, clear |
| claim · protect · destroy | tile (26,14) | 27, 44 | ok | stands, reached, clear |
| claim · protect · destroy | tile (84,14) | 85, 44 | ok | stands, reached, clear |
| claim · protect · destroy | tile (56,16) | 57, 42 | ok | stands, reached, clear |
| claim · protect · destroy | tile (30,34) | 31, 24 | ok | stands, reached, clear |

### forgotten_boss_arena_tf — TF *, 96 × 56 m

Spawn (19, h 6); 3 nests. boss 2.

| Mission | Point | Where (x, h over the bottom edge, m) | Verdict | Why |
|---|---|---|---|---|
| boss | tile (78,36) | 79, 18 | ok | stands, reached, clear |
| boss | tile (60,42) | 61, 12 | ok | stands, reached, clear |

### forgotten_canals_of_the_sun_tf — TF *, 112 × 52 m

Spawn (45, h 10); 8 nests. claim 12, protect 12, destroy 12.

| Mission | Point | Where (x, h over the bottom edge, m) | Verdict | Why |
|---|---|---|---|---|
| claim · protect · destroy | tile (4,40) | 5, 10 | ok | stands, reached, clear |
| claim · protect · destroy | tile (28,40) | 29, 10 | ok | stands, reached, clear |
| claim · protect · destroy | tile (50,40) | 51, 10 | ok | stands, reached, clear |
| claim · protect · destroy | tile (102,40) | 103, 10 | ok (note) | reached only through a hazard by Cleopastar, Pixolotl, Sifu Pangda |
| claim · protect · destroy | tile (96,32) | 97, 18 | ok (note) | reached only through a hazard by Cleopastar, Pixolotl, Sifu Pangda |
| claim · protect · destroy | tile (60,24) | 61, 26 | ok | stands, reached, clear |
| claim · protect · destroy | tile (86,24) | 87, 26 | ok (note) | reached only through a hazard by Cleopastar, Pixolotl, Sifu Pangda |
| claim · protect · destroy | tile (70,16) | 71, 34 | ok | stands, reached, clear |
| claim · protect · destroy | tile (80,16) | 81, 34 | ok (note) | reached only through a hazard by Cleopastar, Pixolotl, Sifu Pangda |
| claim · protect · destroy | tile (74,10) | 75, 40 | ok (note) | reached only through a hazard by Cleopastar, Pixolotl, Sifu Pangda |
| claim · protect · destroy | tile (30,28) | 31, 22 | ok | stands, reached, clear |
| claim · protect · destroy | tile (40,22) | 41, 28 | ok | stands, reached, clear |

### forgotten_high_ground_tf — TF high-ground, 96 × 56 m

Spawn (19, h 6); 5 nests. claim 7, protect 7, destroy 7.

| Mission | Point | Where (x, h over the bottom edge, m) | Verdict | Why |
|---|---|---|---|---|
| claim · protect · destroy | tile (14,48) | 15, 6 | ok | stands, reached, clear |
| claim · protect · destroy | tile (78,48) | 79, 6 | ok | stands, reached, clear |
| claim · protect · destroy | tile (36,42) | 37, 12 | ok | stands, reached, clear |
| claim · protect · destroy | tile (68,42) | 69, 12 | ok | stands, reached, clear |
| claim · protect · destroy | tile (60,36) | 61, 18 | ok | stands, reached, clear |
| claim · protect · destroy | tile (48,30) | 49, 24 | ok | stands, reached, clear |
| claim · protect · destroy | tile (54,30) | 55, 24 | ok | stands, reached, clear |

### forgotten_low_ground_tf — TF low-ground, 96 × 56 m

Spawn (19, h 18); 5 nests. claim 6, protect 6, destroy 6.

| Mission | Point | Where (x, h over the bottom edge, m) | Verdict | Why |
|---|---|---|---|---|
| claim · protect · destroy | tile (14,36) | 15, 18 | ok | stands, reached, clear |
| claim · protect · destroy | tile (40,46) | 41, 8 | ok (note) | in a volume (@Area2D@20098) |
| claim · protect · destroy | tile (54,46) | 55, 8 | ok (note) | in a volume (@Area2D@20099) |
| claim · protect · destroy | tile (46,42) | 47, 12 | ok | stands, reached, clear |
| claim · protect · destroy | tile (80,36) | 81, 18 | ok | stands, reached, clear |
| claim · protect · destroy | tile (26,42) | 27, 12 | ok | stands, reached, clear |

### forgotten_sea_level_tf — TF sea-level, 96 × 44 m

Spawn (19, h 6); 5 nests. claim 6, protect 6, destroy 6.

| Mission | Point | Where (x, h over the bottom edge, m) | Verdict | Why |
|---|---|---|---|---|
| claim · protect · destroy | tile (14,36) | 15, 6 | ok | stands, reached, clear |
| claim · protect · destroy | tile (28,30) | 29, 12 | ok | stands, reached, clear |
| claim · protect · destroy | tile (48,24) | 49, 18 | ok | stands, reached, clear |
| claim · protect · destroy | tile (58,36) | 59, 6 | ok | stands, reached, clear |
| claim · protect · destroy | tile (66,30) | 67, 12 | ok | stands, reached, clear |
| claim · protect · destroy | tile (88,36) | 89, 6 | ok | stands, reached, clear |

### ghost_town_boss_arena_td — TD *, 96 × 56 m

Spawn (19, h 6); 3 nests. boss 2.

| Mission | Point | Where (x, h over the bottom edge, m) | Verdict | Why |
|---|---|---|---|---|
| boss | tile (78,36) | 79, 18 | ok | stands, reached, clear |
| boss | tile (60,42) | 61, 12 | ok | stands, reached, clear |

### ghost_town_high_ground_td — TD high-ground, 96 × 56 m

Spawn (19, h 6); 5 nests. claim 7, protect 7, destroy 7.

| Mission | Point | Where (x, h over the bottom edge, m) | Verdict | Why |
|---|---|---|---|---|
| claim · protect · destroy | tile (14,48) | 15, 6 | ok | stands, reached, clear |
| claim · protect · destroy | tile (78,48) | 79, 6 | ok | stands, reached, clear |
| claim · protect · destroy | tile (36,42) | 37, 12 | ok | stands, reached, clear |
| claim · protect · destroy | tile (68,42) | 69, 12 | ok | stands, reached, clear |
| claim · protect · destroy | tile (60,36) | 61, 18 | ok | stands, reached, clear |
| claim · protect · destroy | tile (48,30) | 49, 24 | ok | stands, reached, clear |
| claim · protect · destroy | tile (54,30) | 55, 24 | ok | stands, reached, clear |

### ghost_town_low_ground_td — TD low-ground, 96 × 56 m

Spawn (19, h 18); 5 nests. claim 6, protect 6, destroy 6.

| Mission | Point | Where (x, h over the bottom edge, m) | Verdict | Why |
|---|---|---|---|---|
| claim · protect · destroy | tile (14,36) | 15, 18 | ok | stands, reached, clear |
| claim · protect · destroy | tile (40,48) | 41, 6 | ok | stands, reached, clear |
| claim · protect · destroy | tile (54,48) | 55, 6 | ok | stands, reached, clear |
| claim · protect · destroy | tile (46,42) | 47, 12 | ok | stands, reached, clear |
| claim · protect · destroy | tile (80,36) | 81, 18 | ok | stands, reached, clear |
| claim · protect · destroy | tile (26,42) | 27, 12 | ok | stands, reached, clear |

### ghost_town_main_street_td — TD *, 128 × 36 m

Spawn (9, h 6); 7 nests. claim 8, protect 8, destroy 8.

| Mission | Point | Where (x, h over the bottom edge, m) | Verdict | Why |
|---|---|---|---|---|
| claim · protect · destroy | tile (8,22) | 9, 12 | ok | stands, reached, clear |
| claim · protect · destroy | tile (30,22) | 31, 12 | ok | stands, reached, clear |
| claim · protect · destroy | tile (46,20) | 47, 14 | ok | stands, reached, clear |
| claim · protect · destroy | tile (60,28) | 61, 6 | ok | stands, reached, clear |
| claim · protect · destroy | tile (70,22) | 71, 12 | ok | stands, reached, clear |
| claim · protect · destroy | tile (84,18) | 85, 16 | ok | stands, reached, clear |
| claim · protect · destroy | tile (98,22) | 99, 12 | ok | stands, reached, clear |
| claim · protect · destroy | tile (118,28) | 119, 6 | ok | stands, reached, clear |

### ghost_town_sea_level_td — TD sea-level, 96 × 44 m

Spawn (19, h 6); 5 nests. claim 6, protect 6, destroy 6.

| Mission | Point | Where (x, h over the bottom edge, m) | Verdict | Why |
|---|---|---|---|---|
| claim · protect · destroy | tile (14,36) | 15, 6 | ok | stands, reached, clear |
| claim · protect · destroy | tile (28,30) | 29, 12 | ok | stands, reached, clear |
| claim · protect · destroy | tile (48,24) | 49, 18 | ok | stands, reached, clear |
| claim · protect · destroy | tile (58,36) | 59, 6 | ok | stands, reached, clear |
| claim · protect · destroy | tile (66,30) | 67, 12 | ok | stands, reached, clear |
| claim · protect · destroy | tile (88,36) | 89, 6 | ok | stands, reached, clear |

### horror_pumpkings_castle_kh — KH *, 120 × 84 m

Spawn (15, h 8); 3 nests. boss 2.

| Mission | Point | Where (x, h over the bottom edge, m) | Verdict | Why |
|---|---|---|---|---|
| boss | tile (80,22) | 81, 60 | ok (note) | reached only by cutting an obstacle (and through what hurts) by Pomegraknight, PumpKing, Cleopastar, Pixolotl, Sifu Pangda |
| boss | tile (60,35) | 61, 47 | ok (note) | reached only by cutting an obstacle (and through what hurts) by Pomegraknight, PumpKing, Cleopastar, Pixolotl, Sifu Pangda |

### kh_drowned_path — KH low-ground, 64 × 30 m

Spawn (2.5, h 5); 4 nests. claim 5, protect 1, destroy 3.

| Mission | Point | Where (x, h over the bottom edge, m) | Verdict | Why |
|---|---|---|---|---|
| claim | o22 | 5, 5 | ok | stands, reached, clear |
| claim | o23 | 30.2, 5 | ok | stands, reached, clear |
| claim | o24 | 13.9, 11 | ok | stands, reached, clear |
| claim | o25 | 30.4, 17 | ok | stands, reached, clear |
| claim | o26 | 61, 5 | ok | stands, reached, clear |
| protect | o27 | 55.5, 5 | ok | stands, reached, clear |
| destroy | o28 | 22.5, 14 | ok | stands, reached, clear |
| destroy | o29 | 41, 2 | ok (note) | in the basin hollow (Lava): under its liquid when it fills |
| destroy | o30 | 45.5, 14 | ok | stands, reached, clear |

### kh_hanging_wood — KH sea-level, 68 × 32 m

Spawn (2.2, h 4); 4 nests. claim 5, protect 1, destroy 3.

| Mission | Point | Where (x, h over the bottom edge, m) | Verdict | Why |
|---|---|---|---|---|
| claim | o23 | 9.6, 4 | ok | stands, reached, clear |
| claim | o24 | 27.5, 14 | ok | stands, reached, clear |
| claim | o25 | 32.1, 12.6 | ok | stands, reached, clear |
| claim | o26 | 39.3, 18.5 | ok | stands, reached, clear |
| claim | o27 | 66, 7 | ok (note) | 1.3 m from a respawn point |
| protect | o28 | 40.5, 4 | ok (note) | in the basin furnace_floor (Lava): under its liquid when it fills |
| destroy | o29 | 19.9, 15 | ok | stands, reached, clear |
| destroy | o30 | 44.3, 12.5 | ok | stands, reached, clear |
| destroy | o31 | 55.4, 15 | ok | stands, reached, clear |

### kh_hollow_yard — KH high-ground, 42 × 30 m

Spawn (2, h 5); 4 nests. claim 5, protect 1, destroy 3.

| Mission | Point | Where (x, h over the bottom edge, m) | Verdict | Why |
|---|---|---|---|---|
| claim | o16 | 3.8, 18.4 | ok | stands, reached, clear |
| claim | o17 | 6.3, 5 | ok (note) | in the basin lower_floor (Lava): under its liquid when it fills; 1.3 m from a respawn point |
| claim | o18 | 21.1, 21.1 | ok | stands, reached, clear |
| claim | o19 | 29.6, 20.9 | ok | stands, reached, clear |
| claim | o20 | 38, 18.4 | ok | stands, reached, clear |
| protect | o21 | 41.3, 5 | ok (note) | in the basin lower_floor (Lava): under its liquid when it fills; 0.3 m from a respawn point |
| destroy | o22 | 6.2, 18.4 | ok | stands, reached, clear |
| destroy | o23 | 23, 5 | ok (note) | in the basin lower_floor (Lava): under its liquid when it fills |
| destroy | o24 | 40.5, 18.4 | ok | stands, reached, clear |

### kh_mire_to_gate — KH sea-level, 64 × 34 m

Spawn (2, h 5); 4 nests. claim 5, protect 1, destroy 3.

| Mission | Point | Where (x, h over the bottom edge, m) | Verdict | Why |
|---|---|---|---|---|
| claim | o20 | 7, 5 | ok | stands, reached, clear |
| claim | o21 | 21.5, 1 | ok (note) | in the basin moat (Lava): under its liquid when it fills |
| claim | o22 | 31.7, 17 | ok | stands, reached, clear |
| claim | o23 | 45, 18 | ok | stands, reached, clear |
| claim | o24 | 61.5, 5 | ok (note) | 1 m from a respawn point |
| protect | o25 | 40, 5 | ok | stands, reached, clear |
| destroy | o26 | 11.9, 15.5 | ok | stands, reached, clear |
| destroy | o27 | 59, 5 | ok | stands, reached, clear |
| destroy | o28 | 50.8, 14 | ok | stands, reached, clear |

### loongs_nest_boss_arena_pl — PL *, 96 × 56 m

Spawn (19, h 6); 3 nests. boss 2.

| Mission | Point | Where (x, h over the bottom edge, m) | Verdict | Why |
|---|---|---|---|---|
| boss | tile (78,36) | 79, 18 | ok (note) | in a volume (@Area2D@55781) |
| boss | tile (60,42) | 61, 12 | ok (note) | in a volume (@Area2D@55780) |

### loongs_nest_high_ground_pl — PL high-ground, 96 × 56 m

Spawn (19, h 6); 5 nests. claim 7, protect 7, destroy 7.

| Mission | Point | Where (x, h over the bottom edge, m) | Verdict | Why |
|---|---|---|---|---|
| claim · protect · destroy | tile (14,48) | 15, 6 | ok (note) | in a volume (@Area2D@59520) |
| claim · protect · destroy | tile (78,48) | 79, 6 | ok (note) | in a volume (@Area2D@59524) |
| claim · protect · destroy | tile (36,42) | 37, 12 | ok (note) | in a volume (@Area2D@59516) |
| claim · protect · destroy | tile (68,42) | 69, 12 | ok (note) | in a volume (@Area2D@59518) |
| claim · protect · destroy | tile (60,36) | 61, 18 | ok (note) | in a volume (@Area2D@59517) |
| claim · protect · destroy | tile (48,30) | 49, 24 | ok (note) | in a volume (@Area2D@59511) |
| claim · protect · destroy | tile (54,30) | 55, 24 | ok (note) | in a volume (@Area2D@59511) |

### loongs_nest_low_ground_pl — PL low-ground, 96 × 56 m

Spawn (19, h 18); 5 nests. claim 6, protect 6, destroy 6.

| Mission | Point | Where (x, h over the bottom edge, m) | Verdict | Why |
|---|---|---|---|---|
| claim · protect · destroy | tile (14,36) | 15, 18 | ok (note) | in a volume (@Area2D@63546) |
| claim · protect · destroy | tile (40,48) | 41, 6 | ok (note) | in a volume (@Area2D@63554) |
| claim · protect · destroy | tile (54,48) | 55, 6 | ok (note) | in a volume (@Area2D@63555) |
| claim · protect · destroy | tile (46,42) | 47, 12 | ok (note) | in a volume (@Area2D@63548) |
| claim · protect · destroy | tile (80,36) | 81, 18 | ok (note) | in a volume (@Area2D@63551) |
| claim · protect · destroy | tile (26,42) | 27, 12 | ok (note) | in a volume (@Area2D@63547) |

### loongs_nest_sea_level_pl — PL sea-level, 96 × 44 m

Spawn (19, h 6); 5 nests. claim 6, protect 6, destroy 6.

| Mission | Point | Where (x, h over the bottom edge, m) | Verdict | Why |
|---|---|---|---|---|
| claim · protect · destroy | tile (14,36) | 15, 6 | ok (note) | in a volume (@Area2D@65827) |
| claim · protect · destroy | tile (28,30) | 29, 12 | ok (note) | in a volume (@Area2D@65822) |
| claim · protect · destroy | tile (48,24) | 49, 18 | ok (note) | in a volume (@Area2D@65824) |
| claim · protect · destroy | tile (58,36) | 59, 6 | ok (note) | in a volume (@Area2D@65830) |
| claim · protect · destroy | tile (66,30) | 67, 12 | ok (note) | in a volume (@Area2D@65825) |
| claim · protect · destroy | tile (88,36) | 89, 6 | ok (note) | in a volume (@Area2D@65832) |

### loongs_nest_sunken_court_pl — PL *, 96 × 56 m

Spawn (11, h 18); 8 nests. claim 10, protect 10, destroy 10.

| Mission | Point | Where (x, h over the bottom edge, m) | Verdict | Why |
|---|---|---|---|---|
| claim · protect · destroy | tile (16,36) | 17, 18 | ok (note) | in a volume (@Area2D@69974) |
| claim · protect · destroy | tile (50,32) | 51, 22 | ok (note) | in a volume (@Area2D@69976) |
| claim · protect · destroy | tile (90,40) | 91, 14 | ok (note) | in a volume (@Area2D@69978) |
| claim · protect · destroy | tile (38,22) | 39, 32 | ok (note) | in a volume (@Area2D@69969) |
| claim · protect · destroy | tile (58,22) | 59, 32 | ok (note) | in a volume (@Area2D@69970) |
| claim · protect · destroy | tile (46,12) | 47, 42 | ok (note) | in a volume (@Area2D@69963) |
| claim · protect · destroy | tile (12,26) | 13, 28 | ok (note) | in a volume (@Area2D@69967) |
| claim · protect · destroy | tile (36,48) | 37, 6 | ok (note) | in a volume (@Area2D@69981) |
| claim · protect · destroy | tile (64,30) | 65, 24 | ok (note) | in a volume (@Area2D@69971) |
| claim · protect · destroy | tile (84,22) | 85, 32 | ok (note) | in a volume (@Area2D@69972) |

### starfield_boss_arena_sl — SL *, 96 × 56 m

Spawn (19, h 6); 3 nests. boss 2.

| Mission | Point | Where (x, h over the bottom edge, m) | Verdict | Why |
|---|---|---|---|---|
| boss | tile (78,36) | 79, 18 | ok | stands, reached, clear |
| boss | tile (60,42) | 61, 12 | ok | stands, reached, clear |

### starfield_high_ground_sl — SL high-ground, 96 × 56 m

Spawn (19, h 6); 5 nests. claim 7, protect 7, destroy 7.

| Mission | Point | Where (x, h over the bottom edge, m) | Verdict | Why |
|---|---|---|---|---|
| claim · protect · destroy | tile (14,48) | 15, 6 | ok | stands, reached, clear |
| claim · protect · destroy | tile (78,48) | 79, 6 | ok | stands, reached, clear |
| claim · protect · destroy | tile (36,42) | 37, 12 | ok | stands, reached, clear |
| claim · protect · destroy | tile (68,42) | 69, 12 | ok | stands, reached, clear |
| claim · protect · destroy | tile (60,36) | 61, 18 | ok | stands, reached, clear |
| claim · protect · destroy | tile (48,30) | 49, 24 | ok | stands, reached, clear |
| claim · protect · destroy | tile (54,30) | 55, 24 | ok | stands, reached, clear |

### starfield_long_horizon_sl — SL *, 192 × 40 m

Spawn (21, h 6); 7 nests. claim 7, protect 7, destroy 7.

| Mission | Point | Where (x, h over the bottom edge, m) | Verdict | Why |
|---|---|---|---|---|
| claim · protect · destroy | tile (24,32) | 25, 6 | ok | stands, reached, clear |
| claim · protect · destroy | tile (44,22) | 45, 16 | ok | stands, reached, clear |
| claim · protect · destroy | tile (74,26) | 75, 12 | ok | stands, reached, clear |
| claim · protect · destroy | tile (118,16) | 119, 22 | ok | stands, reached, clear |
| claim · protect · destroy | tile (132,24) | 133, 14 | ok | stands, reached, clear |
| claim · protect · destroy | tile (160,30) | 161, 8 | ok | stands, reached, clear |
| claim · protect · destroy | tile (176,24) | 177, 14 | ok | stands, reached, clear |

### starfield_low_ground_sl — SL low-ground, 96 × 56 m

Spawn (19, h 18); 5 nests. claim 6, protect 6, destroy 6.

| Mission | Point | Where (x, h over the bottom edge, m) | Verdict | Why |
|---|---|---|---|---|
| claim · protect · destroy | tile (14,36) | 15, 18 | ok | stands, reached, clear |
| claim · protect · destroy | tile (40,48) | 41, 6 | ok | stands, reached, clear |
| claim · protect · destroy | tile (54,48) | 55, 6 | ok | stands, reached, clear |
| claim · protect · destroy | tile (46,42) | 47, 12 | ok | stands, reached, clear |
| claim · protect · destroy | tile (80,36) | 81, 18 | ok | stands, reached, clear |
| claim · protect · destroy | tile (26,42) | 27, 12 | ok | stands, reached, clear |

### starfield_sea_level_sl — SL sea-level, 96 × 44 m

Spawn (19, h 6); 5 nests. claim 6, protect 6, destroy 6.

| Mission | Point | Where (x, h over the bottom edge, m) | Verdict | Why |
|---|---|---|---|---|
| claim · protect · destroy | tile (14,36) | 15, 6 | ok | stands, reached, clear |
| claim · protect · destroy | tile (28,30) | 29, 12 | ok | stands, reached, clear |
| claim · protect · destroy | tile (48,24) | 49, 18 | ok | stands, reached, clear |
| claim · protect · destroy | tile (58,36) | 59, 6 | ok | stands, reached, clear |
| claim · protect · destroy | tile (66,30) | 67, 12 | ok | stands, reached, clear |
| claim · protect · destroy | tile (88,36) | 89, 6 | ok | stands, reached, clear |

### vk_arcade_canal — VK high-ground, 60 × 35 m

Spawn (7.6, h 7); 4 nests. claim 5, protect 1, destroy 3.

| Mission | Point | Where (x, h over the bottom edge, m) | Verdict | Why |
|---|---|---|---|---|
| claim | o28 | 20, 12.9 | ok | stands, reached, clear |
| claim | o29 | 10.5, 11.8 | ok (note) | 1.5 m from a respawn point |
| claim | o30 | 43.1, 15.6 | ok | stands, reached, clear |
| claim | o31 | 54.6, 20.9 | ok | stands, reached, clear |
| claim · protect | o32 | 30, 7 | ok | stands, reached, clear |
| destroy | o33 | 4.2, 13.4 | ok (note) | in a volume (pot_1_soft0) |
| destroy | o34 | 14.6, 13.4 | ok (note) | in a volume (pot_2_soft0) |
| destroy | o35 | 39.4, 8.5 | ok (note) | in a volume (pot_3_soft0) |

### vk_bell_terraces — VK high-ground, 56 × 42 m

Spawn (8, h 9); 4 nests. claim 5, protect 1, destroy 3.

| Mission | Point | Where (x, h over the bottom edge, m) | Verdict | Why |
|---|---|---|---|---|
| claim | o28 | 26.6, 25.1 | ok | stands, reached, clear |
| claim | o29 | 28, 31.2 | ok | stands, reached, clear |
| claim | o30 | 10.6, 12.9 | ok | stands, reached, clear |
| claim | o31 | 45.4, 12.9 | ok | stands, reached, clear |
| claim | o32 | 25.7, 18.5 | ok | stands, reached, clear |
| protect | o33 | 31, 15 | ok | stands, reached, clear |
| destroy | o34 | 25.7, 16.4 | ok | stands, reached, clear |
| destroy | o35 | 16, 12 | ok | stands, reached, clear |
| destroy | o36 | 40, 12 | ok | stands, reached, clear |

### vk_castle_sea_wall — VK *, 60 × 30 m

Spawn (13, h 6); 2 nests. boss 2.

| Mission | Point | Where (x, h over the bottom edge, m) | Verdict | Why |
|---|---|---|---|---|
| boss | perch o39 | 51.8, 13.9 | ok | stands, reached, clear |
| boss | perch o40 | 46.5, 12.2 | ok | stands, reached, clear |

### vk_fishermens_row — VK low-ground, 60 × 28 m

Spawn (5.6, h 6); 5 nests. claim 5, protect 1, destroy 3.

| Mission | Point | Where (x, h over the bottom edge, m) | Verdict | Why |
|---|---|---|---|---|
| claim | o33 | 6.5, 11.9 | ok | stands, reached, clear |
| claim | o34 | 29.1, 12.5 | ok | stands, reached, clear |
| claim | o35 | 53, 11.6 | ok | stands, reached, clear |
| claim | o36 | 42.4, 13.4 | ok | stands, reached, clear |
| claim | o37 | 9.2, 7.3 | ok | stands, reached, clear |
| protect | o38 | 29.1, 6 | ok | stands, reached, clear |
| destroy | o39 | 17.8, 6.7 | ok (note) | is 0 m from a foe nest - by design - VanillaKingdomMaps.gdd: "crab pots (the crab nests, and the destroy targets)" |
| destroy | o40 | 33.4, 6.4 | ok (note) | is 0 m from a foe nest - by design - VanillaKingdomMaps.gdd: "crab pots (the crab nests, and the destroy targets)"; 1.3 m from a respawn point |
| destroy | o41 | 57.4, 6.7 | ok (note) | is 0 m from a foe nest - by design - VanillaKingdomMaps.gdd: "crab pots (the crab nests, and the destroy targets)"; 1.9 m from a respawn point |

### vk_harbour_quay — VK sea-level, 64 × 32 m

Spawn (6, h 7); 5 nests. claim 5, protect 1, destroy 3.

| Mission | Point | Where (x, h over the bottom edge, m) | Verdict | Why |
|---|---|---|---|---|
| claim | o35 | 36.2, 17.5 | ok | stands, reached, clear |
| claim | o36 (rides boat_sail) | 50.3, 15.1 | ok (note) | rides a moving part: in reach 100% of the time, out of reach 0 s at most |
| claim | o37 | 59, 15.1 | ok | stands, reached, clear |
| claim | o38 | 5.4, 16.5 | ok | stands, reached, clear |
| claim | o39 (rides boat_fishing) | 34.6, 7.5 | ok (note) | rides a moving part: in reach 100% of the time, out of reach 0 s at most |
| protect | o40 | 16.4, 7 | ok (note) | 0 m from a respawn point |
| destroy | o41 | 13.8, 8.9 | ok | stands, reached, clear |
| destroy | o42 | 22.9, 8.8 | ok | stands, reached, clear |
| destroy | o43 | 29.4, 7.9 | ok | stands, reached, clear |

### vk_market_day — VK low-ground, 56 × 30 m

Spawn (6, h 6); 4 nests. claim 5, protect 1, destroy 3.

| Mission | Point | Where (x, h over the bottom edge, m) | Verdict | Why |
|---|---|---|---|---|
| claim | o25 | 28, 19 | ok (note) | hovers 8 m over the ground; in a volume (fountain_soft0) |
| claim · protect | o26 | 28.1, 11 | ok (note) | in a volume (fountain_soft0) |
| claim | o27 | 4, 11.1 | ok | stands, reached, clear |
| claim | o28 | 52.4, 10.5 | ok | stands, reached, clear |
| claim | o29 | 4.2, 16 | ok | stands, reached, clear |
| destroy | o30 | 18.4, 7.6 | ok | stands, reached, clear |
| destroy | o31 | 37.6, 7.6 | ok | stands, reached, clear |
| destroy | o32 | 3.6, 6 | ok | stands, reached, clear |

### vk_pomegranate_orchard — VK low-ground, 60 × 28 m

Spawn (11, h 6); 5 nests. claim 5, protect 1, destroy 3.

| Mission | Point | Where (x, h over the bottom edge, m) | Verdict | Why |
|---|---|---|---|---|
| claim | o25 | 8.9, 12 | ok (note) | hovers 6 m over the ground; in a volume (tree_1_soft0) |
| claim | o26 | 43.9, 11 | ok (note) | hovers 5 m over the ground; in a volume (tree_3_soft0) |
| claim | o27 | 29.3, 14.5 | ok | stands, reached, clear |
| claim | o28 | 57.7, 9.5 | ok | stands, reached, clear |
| claim | o29 | 48.6, 7.2 | ok (note) | in a volume (tree_3_soft0, tree_4_soft0) |
| protect | o30 | 31, 6 | ok | stands, reached, clear |
| destroy | o31 | 3.6, 7.2 | ok (note) | in a volume (hay_cart_soft0) |
| destroy | o32 | 57.7, 7.4 | ok | stands, reached, clear |
| destroy | o33 | 36.4, 6 | ok | stands, reached, clear |

### vk_royal_garden — VK *, 52 × 34 m

Spawn (49.5, h 12); 2 nests. boss 2.

| Mission | Point | Where (x, h over the bottom edge, m) | Verdict | Why |
|---|---|---|---|---|
| boss | perch o30 | 2.5, 12 | ok (note) | in a volume (o14_soft0) |
| boss | perch o31 | 17, 10.9 | ok | stands, reached, clear |

### vk_sunset_beach — VK sea-level, 72 × 31 m

Spawn (11, h 6); 5 nests. claim 5, protect 1, destroy 3.

| Mission | Point | Where (x, h over the bottom edge, m) | Verdict | Why |
|---|---|---|---|---|
| claim | o45 | 46.3, 16.6 | ok | stands, reached, clear |
| claim | o46 | 14.8, 7.4 | ok | stands, reached, clear |
| claim | o47 | 9.5, 16 | ok (note) | hovers 10 m over the ground |
| claim · destroy | o48 | 35.3, 7.6 | ok | stands, reached, clear |
| claim | o49 | 30, 20 | ok (note) | hovers 2 m over the ground |
| protect | o50 | 46.3, 12 | ok | stands, reached, clear |
| destroy | o51 | 6.2, 7.6 | ok | stands, reached, clear |
| destroy | o53 | 51.5, 6 | ok | stands, reached, clear |

### vk_windmill_hill — VK high-ground, 56 × 44 m

Spawn (7, h 6); 4 nests. claim 5, protect 1, destroy 3.

| Mission | Point | Where (x, h over the bottom edge, m) | Verdict | Why |
|---|---|---|---|---|
| claim | o29 (rides mill) | 36.3, 17.4 | ok (note) | in a volume (mill_sails_soft0, o22_soft0); rides a moving part: in reach 100% of the time, out of reach 0 s at most |
| claim | o30 (rides mill) | 19.3, 17.4 | ok (note) | in a volume (mill_sails_soft1, o21_soft0); rides a moving part: in reach 100% of the time, out of reach 0 s at most |
| claim | o31 (rides mill) | 19.3, 34.4 | ok (note) | in a volume (mill_sails_soft2); rides a moving part: in reach 100% of the time, out of reach 0 s at most |
| claim | o32 (rides mill) | 36.3, 34.4 | ok (note) | in a volume (mill_sails_soft3); rides a moving part: in reach 100% of the time, out of reach 0 s at most |
| claim · protect | o33 | 27.9, 22.3 | ok (note) | in a volume (mill_sails_soft0, mill_sails_soft1) |
| destroy | o34 | 21.6, 13.4 | ok (note) | in a volume (o21_soft0) |
| destroy | o35 | 34.4, 13.4 | ok (note) | in a volume (o22_soft0) |
| destroy | o36 | 51.9, 7.2 | ok (note) | in a volume (cart_soft0) |

### wulin_bamboo_sea_bm — BM *, 88 × 80 m

Spawn (29, h 6); 7 nests. claim 10, protect 10, destroy 10.

| Mission | Point | Where (x, h over the bottom edge, m) | Verdict | Why |
|---|---|---|---|---|
| claim · protect · destroy | tile (24,72) | 25, 6 | ok | stands, reached, clear |
| claim · protect · destroy | tile (64,72) | 65, 6 | ok | stands, reached, clear |
| claim · protect · destroy | tile (46,68) | 47, 10 | ok | stands, reached, clear |
| claim · protect · destroy | tile (32,56) | 33, 22 | ok | stands, reached, clear |
| claim · protect · destroy | tile (52,48) | 53, 30 | ok | stands, reached, clear |
| claim · protect · destroy | tile (18,24) | 19, 54 | ok | stands, reached, clear |
| claim · protect · destroy | tile (62,32) | 63, 46 | ok | stands, reached, clear |
| claim · protect · destroy | tile (12,12) | 13, 66 | ok | stands, reached, clear |
| claim · protect · destroy | tile (72,20) | 73, 58 | ok | stands, reached, clear |
| claim · protect · destroy | tile (40,28) | 41, 50 | ok | stands, reached, clear |

### wulin_boss_arena_bm — BM *, 96 × 56 m

Spawn (19, h 6); 3 nests. boss 2.

| Mission | Point | Where (x, h over the bottom edge, m) | Verdict | Why |
|---|---|---|---|---|
| boss | tile (78,36) | 79, 18 | ok | stands, reached, clear |
| boss | tile (60,42) | 61, 12 | ok | stands, reached, clear |

### wulin_high_ground_bm — BM high-ground, 96 × 56 m

Spawn (19, h 6); 5 nests. claim 7, protect 7, destroy 7.

| Mission | Point | Where (x, h over the bottom edge, m) | Verdict | Why |
|---|---|---|---|---|
| claim · protect · destroy | tile (14,48) | 15, 6 | ok | stands, reached, clear |
| claim · protect · destroy | tile (78,48) | 79, 6 | ok | stands, reached, clear |
| claim · protect · destroy | tile (36,42) | 37, 12 | ok | stands, reached, clear |
| claim · protect · destroy | tile (68,42) | 69, 12 | ok | stands, reached, clear |
| claim · protect · destroy | tile (60,36) | 61, 18 | ok | stands, reached, clear |
| claim · protect · destroy | tile (48,30) | 49, 24 | ok | stands, reached, clear |
| claim · protect · destroy | tile (54,30) | 55, 24 | ok | stands, reached, clear |

### wulin_low_ground_bm — BM low-ground, 96 × 56 m

Spawn (19, h 18); 5 nests. claim 6, protect 6, destroy 6.

| Mission | Point | Where (x, h over the bottom edge, m) | Verdict | Why |
|---|---|---|---|---|
| claim · protect · destroy | tile (14,36) | 15, 18 | ok | stands, reached, clear |
| claim · protect · destroy | tile (40,48) | 41, 6 | ok | stands, reached, clear |
| claim · protect · destroy | tile (54,48) | 55, 6 | ok | stands, reached, clear |
| claim · protect · destroy | tile (46,42) | 47, 12 | ok | stands, reached, clear |
| claim · protect · destroy | tile (80,36) | 81, 18 | ok | stands, reached, clear |
| claim · protect · destroy | tile (26,42) | 27, 12 | ok | stands, reached, clear |

### wulin_sea_level_bm — BM sea-level, 96 × 44 m

Spawn (19, h 6); 5 nests. claim 6, protect 6, destroy 6.

| Mission | Point | Where (x, h over the bottom edge, m) | Verdict | Why |
|---|---|---|---|---|
| claim · protect · destroy | tile (14,36) | 15, 6 | ok | stands, reached, clear |
| claim · protect · destroy | tile (28,30) | 29, 12 | ok | stands, reached, clear |
| claim · protect · destroy | tile (48,24) | 49, 18 | ok | stands, reached, clear |
| claim · protect · destroy | tile (58,36) | 59, 6 | ok | stands, reached, clear |
| claim · protect · destroy | tile (64,30) | 65, 12 | ok | stands, reached, clear |
| claim · protect · destroy | tile (88,36) | 89, 6 | ok | stands, reached, clear |

