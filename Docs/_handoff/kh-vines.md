# kh-vines — the Kingdom of Horror's obstacles (hand-off to the lead)

Branch `claude/kh-vines-fa33e3`, unversioned commits `kh-vines (unversioned): …` on top of v0.17.5 `d161070`.
Nothing pushed. No lead-only file touched (`VERSION`, `GameVersion.cs`, the HUD `VersionLabel`, `KNOWLEDGE.md`,
`Migration.md`, `HANDOFF.md`, `CLAUDE.md`). Design: `Docs/KingdomOfHorror.gdd` §3, §5–§9, §12, followed to the
number; where it left room, §2 below says what I chose.

## 1. What was built, and where

| Piece | Where |
|---|---|
| **The obstacle** — one class does everything (§5.1–§5.5): growth, the solid body, the touch, one health pool, cut → stump → rest → grows again, the fight's foe level with `FoeStats`' multipliers, evolution at 25 s, Fruit, Aim, cues | `Scripts/Obstacles/HauntedObstacle.cs` |
| Its parts: `ObstacleCell` (radius targets laid along the grown body, in the `enemy` group) and `ObstacleSolid` (a `StaticBody2D` on **Ground + Foes**, itself a target for shots that find targets by touch) | `Scripts/Obstacles/ObstacleParts.cs` |
| The vine (the map's length/thickness/speed/grown; thorny stem, dark green, hot magenta thorns) and the tree (2 × 8 m trunk, stands up, rises over 5 s; two magenta eyes, a crown that is only picture) | `Scripts/Obstacles/HauntedVine.cs`, `HauntedTree.cs` |
| Numbers: `Obstacles/HauntedVine.json`, `Obstacles/HauntedTree.json` (`basedOn` the vine); typed `HauntedVineNumbers`, `HauntedTreeNumbers : HauntedVineNumbers`; `BalanceRegistry.Obstacles` (kind `obstacle`) | `Data/Balance/Obstacles/`, `Scripts/Data/Numbers/Obstacles/`, `Scripts/Data/BalanceRegistry.cs` |
| The map's settings for one obstacle (direction, length, thickness, speed, grown) as props, pure C# | `Scripts/Data/ObstacleSpec.cs` |
| **Not a foe, found like one:** `IObstacleTarget` marks an obstacle; `CombatTargets.AimAssist` is the aim assist's one rule (an obstacle only while no foe or boss is in range). No kit has an aim assist today, so nothing else calls it yet; the vine's Aim does | `Scripts/Gameplay/Combat/CombatTarget.cs` |
| **The pumpkin shared, not copied** (§6): `PrisonPumpkin` gains three optional hooks the Black Prison never sets — `AimOnRipe`, `IgnoreSolids`, `Wither()` — so his ultimate plays as before (BossFightCheck's prison stages green, untouched) | `Scripts/Protagonists/PumpKing/PrisonPumpkin.cs` |
| **On the map:** kinds `kh.haunted_vine`, `kh.haunted_tree` (greybox, a trigger rect each) in a new KH catalogue; behaviours `hauntedVine`, `hauntedTree` lay the obstacle at the copy's pivot (its root) with its props, the fight's foe level and a stream (`MapFight`, handed over by `CombatMapRuntime.Build`), on the map's clock (they wait for the countdown) | `Assets/Objects/KingdomOfHorror/`, `Scripts/MapCreation/Runtime/Objects/HauntedBehaviour.cs`, `MapBehaviours.cs`, `MapObjectPhysics.cs`, `CombatMapRuntime.cs` |
| The arena passes `MapFight(FoeLevel, _rng.Sub("obstacles"))` and the node level to `RuleResolver.ForPlay` — two lines in `TryBuildSelectedMap`, nowhere near the spawner | `Scripts/Orchestration/Arena/GameManager.cs` |
| **The editor's ⚙** on the vine's library tile: its settings (not a collision) — for the selected copies (one undo step), else for the next copy placed (`EditorState.KindSettings`); a copy carries a greybox geometry of its full body, so the editor draws it as it will grow | `Scripts/MapCreation/Editor/ObstacleSettingsDialog.cs`, `ObjectPalettePanel.cs`, `MapEditor.cs`, `Tools/ObjectTool.cs`, `Scripts/MapCreation/Data/Objects/ObstacleSettings.cs` |
| **The Vine Zone** `rule.kh_vineZone` (Horror tile set): a dealer socket in `RuleResolver` (`RuleProps.Dealer`, `MoreFromLevel`, `Options`; `ResolvedSpawn.Object`), and the obstacle dealer: 1–3 a fight (+1 from node level 3), roots with whole ground behind and room in the zone, length from the file's range cut to the room, speeds slow 5 · medium 3 · fast 1, vines 3 : trees 1, 2 cells clear round each. The content check validates a dealer's table by what it can deal | `Scripts/MapCreation/Data/RuleResolver.Obstacles.cs`, `RuleResolver.cs`, `TileDef.cs`, `TileRegistry.cs`, `TileSets/HorrorTileSet.cs` |
| **The castle** (§8), rebuilt by its builder: gatehouse 15 m, the passage 5 m high, the gate's vine (floor-rooted, 3 m thick, 5 m, fast, grown), hoardings at 5 m and 10 m on its east face, his low perch on its top's west edge, a slow 4 m vine on the second terrace's ledge, the painted gate seen through the passage. The map kit gained 1 m edits (`Map.metres`) and vine objects; the map is format 4. Everything else is unchanged tile for tile | `Tools/realm_maps/build_maps.py`, `mapkit.py`, `Maps/horror_pumpkings_castle.json` |
| Dictionary: `haunted_vine`, `haunted_tree` (kind foe, status prototype), listed by `DictionaryRegistry.Obstacles` | `Data/Dictionary/Foes/HauntedVine.json`, `HauntedTree.json` |
| **Checks:** `ObstacleCheck` (304 checks); BalanceCheck asks each obstacle class for its file and lints `Scripts/Obstacles`; DictionaryCheck asks each obstacle class for its id; ObjectEditorCheck opens the vine's ⚙; BossFightCheck's castle stage finds the ground his throw reaches | `Scenes/Obstacles/ObstacleCheck.tscn`, `Scripts/Obstacles/Dev/ObstacleCheck.cs`, … |
| Pictures: a windowed dev scene that builds the castle at foe level 6 and photographs it | `Scenes/Obstacles/ObstacleShots.tscn`, `Scripts/Obstacles/Dev/ObstacleShots.cs` |

## 2. Decisions where the GDD left room

1. **A long body is a row of circles.** Every attack in the game tests targets as circles (`HitRadius`), so a vine
   is laid with `ObstacleCell`s along its grown length (spacing half its thickness, at least 0.5 m; each circle
   covers its slab) plus its solid body, a target for shots that hit by touch (a seed, a bubble, a head).
2. **One attack counts once:** all parts share the obstacle's `TargetId` (a wave that remembers whom it hit
   remembers the whole vine), and within one physics frame a hit naming the same attacker, attack and stage as
   one already taken deals nothing (a swing loops over its targets in one frame). Edge: two shots of one attack
   landing in the same frame count once.
3. **Solid = Ground layer, plus Foes.** Nobody walks through, shots stop, and the soul passes with no shared code
   **if its mask holds neither Ground nor Foes** (the crab's and the gull's masks hold neither Foes). The body is
   on Foes too so a shot that looks for foes by touch hurts the vine.
4. **"A body in its way"** is a `CharacterBody2D` the ground holds (its mask has Ground): a soul hovering at the
   tip never stops a vine. Only the player's side is struck; a foe in the way just makes it wait.
5. **The touch** is a shape query a hair (0.12 m) beyond the body against the Player layer, each tick; the shove
   is away from the body's nearest point (out to the side for a body on its axis, along the growth when it is in
   the vine's way).
6. **The stump** is harmless: no body, no target — a cut gate is open. It is drawn as a short stub.
7. **A grown vine takes its place on the first tick, before the countdown** (it blocks from the start); a sprout
   waits; nothing else (growth, age, touch, Fruit, rest) runs until the map's clock starts.
8. **SPD scales growth** (and the tree's rise): "stats scale by the same table" — a level-3 medium vine grows
   1.8 m/s. HP and ATK as the GDD says.
9. **Fruit's clock is the growth's**: "stood uncut for 10 s" counts from the start of the growth (the fight's
   opening for a vine grown at the start). Cadence: one pumpkin **every 6 s from the last one's growing**
   (grow 10 s, fire 13 s, grow 16 s…). A level-3 vine evolving at 25 s grows its first pumpkin at once.
10. **Aim's arc:** the gentlest throw that lands on the target, v² = g·(rise + distance). At g = 64 m/s² the
    pumpkin's own 9–13 m/s carries at most 2.6 m on level ground, so Aim at 20 m needs up to ~36 m/s; the speed
    of an aimed throw is the arc's. A random Fruit pumpkin keeps his 9–13 m/s and so splashes within ~2.6 m of the
    vine. **Flag for the owner** (§5 below).
11. **Burn** hurts it at the crab's 14 a second (`body.burnDamagePerSec`): "like any enemy"; the GDD names no
    number. Trapped, shoves, slows and blinding do nothing to it; silence stops new pumpkins; a sight limit caps
    Aim's range.
12. **Feedback:** cues `spawn` (tag `grown`/`sprout`), `evolve`, `death` (cut down), `skill1.fruit`,
    `skill2.aim`, its touch as the hit's action `touch`, its pumpkin's `ult.pumpkin` hit and splat — owner
    `haunted_vine` / `haunted_tree`, class `foe`, so until the directors get rows they fall back to a foe's.
13. **The tree ignores the map's vine settings** (it always stands up, 2 × 8 m).
14. **Placement:** an obstacle does not ride a moving parent object. The ⚙ applies to the selection when copies of
    the kind are selected, else to the next copies placed.
15. **Vine Zone:** the direction is the root's (every free zone cell with whole ground behind it, in each of four
    directions, shuffled); a dealt vine is 1 m thick, a sprout, its length drawn from the file's 2–12 m and cut to
    the free run inside the zone (at least 2 m); a tree needs a 2 m floor and all 8 m. "More at higher node
    levels": **one more from node level 3, capped at 3** — the lead's number to confirm.
16. **The castle:** the gate's vine stands in the middle of the passage (x 63.5–66.5); the terrace vine on the
    right half of the second terrace's ledge (x 39–40, flush with the third ramp), so it is a 4 m hop like a riser
    and not a riser plus a vine; the gate picture moved to x 61 behind the passage; the gatehouse's window moved up
    onto solid wall. The curtain wall stays 8 m (paint).

## 3. Measured

**BossFightCheck, castle stage, old (v0.17.5) → new** (run alone; both OK, 492 checks, 13 bosses):

| Line | Before (6 m front tower) | After (15 m gatehouse) |
|---|---|---|
| where the probe stands the player | 38 m out on the climb (assumed; the new probe on the old map finds 15 m across, 22 m down) | the nearest ground his throw reaches: the gatehouse's top, 11 m across, 13 m down |
| his aim | throws at 28°, bursts 3.7 m from them | throws at -34°, bursts 0.0 m from them |
| volley from the tall tower | at (38.0, -38.1) m: 38.3 m apart over 1.78 s | at (11.0, -13.0) m: 15.1 m apart over 0.92 s |
| volley from the low perch | at (18.0, -16.1) m: 2.4 m apart over 0.18 s | at (-9.0, 0.0) m: 1.7 m apart over 0.22 s |
| **his reach** (new line: ground west of a perch his middle head bursts within 2 m of; the old column is the new probe run once on the old map) | tall tower **14–62 m** (the forecourt, the climb, the wood from x 19 m) · low perch **4–11 m** (the forecourt) | tall tower **11–20 m** (only the gatehouse's top) · low perch **11–48 m** (the forecourt, the climb, the wood from x 13 m) |
| the climb | 28.2 m up 22.0 m of terraces in 4.8 s, 4 hops | 28.2 m in 4.8 s, 4 hops (the terrace vine is hopped like a riser) |
| soul form between the perches | 29.5 m | 23.4 m |
| the fight | 2 heads in the time it took to land one; head flew 59.1 m out, 52.2 m down; first hit 30 HP | 1 head; flew 13.7 m out, 11.3 m down; first hit 48 HP |

**ObstacleCheck** (304 checks): medium 6 m in 4.00 s · fast 6 m in 1.50 s · slow 4.50 m after 9 s · level 3 3.60 m
after 2 s · under a 3 m ceiling it stops at 2.96 m · a walker stops at its face · touch: 4 strikes in 3 s, ≥ 0.92 s
apart, 15 damage, shove 8.00 m/s, stun 0.30 s (22.5 at level 3; a crab never struck) · one blow over 12 cells and
the body counts once, charges the ring once · cut at 0, rests 7.97 s, grows again at its fight level · level 3 → 4
at 25 s, 60 → 116/120 HP, first pumpkin at once · Fruit at 10 s, ripe at 13 s, next at 16 s; cut while ripening,
it never fires · Aim hits a player 12 m off for 24.9; nobody in 20 m, at random · a foe's shot bursts on its face,
the player's hurts it · a body the ground does not hold passes and never stops its growth; a crab on its root
holds it · aim assist picks the crab over a nearer vine, the vine with no foe · tree 2 × 8 m from the start, 180
HP, rests 20 s, rises over 5 s · Vine Zone: 24 fights deal 62 (6 trees), all four directions, 38 slow · 5 fast,
the same seed the same · a placed vine is built at the fight's level and waits for the map's clock.

## 4. Bugs hit — caveats for `KNOWLEDGE.md` (symptom → rule → why)

- **A taller building in front hides what a perch saw (v0.17, the gatehouse).** Symptom: BossFightCheck failed "a
  player standing still within his reach was never hurt by a head": with the front tower raised to 15 m, every head
  from the tall tower burst on the gatehouse and the probe's player, 38 m out on the climb, was never touched.
  Rule: a probe that stands a body "within his reach" finds that spot from his own aim (`PredictBurst`), never from
  a fixed distance; `NearestReached` and the new "his reach" line do. Why: a head bursts on the first ground it
  touches and falls in a cone ~43–60° below him, so any change to the skyline between a perch and its target moves
  his reach (the 2026-12-03 rebuild met the same thing with two towers of one height).
- **A rule zone that deals objects without art failed the content check.** Symptom: MapContentCheck: "rule.kh_vineZone:
  spawnTable references unknown def 'kh.haunted_vine' (neither a tile kind nor an object kind with art)". Rule: a zone
  with a named dealer is validated by its dealer (`RuleResolver.Deals`); the footprint test belongs to the default,
  footprint dealer. Why: the Cloud Zone's dealing needs a footprint (an art box); an obstacle has no art and the
  Vine Zone lays it by its root and its room, not by a box.
- **A long body hit by every attack's circle test is hit once per circle.** Symptom (designed against, ObstacleCheck
  holds it): a vine laid with twelve hit circles took a blow twelve times. Rule: the parts of one body share its
  `TargetId` and its owner drops a second hit of the same attacker, attack and stage in one physics frame. Why: a
  swing loops over every target it overlaps in one call; a wave's "already hit" set is keyed by `TargetId`.
- **A status read the tick after the hit is already bitten, under a check's speed-up.** Symptom: ObstacleCheck read a
  fighter's stun as 0.24 s after a 0.3 s touch. Rule: read a timer a hit sets inside `CueBus.HitLanded`, as the hit
  lands. Why: with `TimeScale` 8 a process frame's delta is eight ticks' worth, and the stun runs down before the
  probe's next look.
- **A shot that burst is freed a quarter second later.** Symptom: ObstacleCheck threw `ObjectDisposedException`
  reading a `PrisonPumpkin` one second after it burst. Rule: poll a shot every tick and keep what you need while
  `IsInstanceValid`. Why: it fades for 0.25 s after it bursts, then `QueueFree`s.

## 5. Open

- **From the tall tower he now reaches only the gatehouse's top** (11–20 m west of that perch); the climb and the
  wood are reached only from the low perch on the gatehouse (11–48 m). Before, the tall tower reached the upper
  climb over the 6 m front tower (the owner's v0.15 "he can still reach the far"). Worth showing the owner.
- **Aim's speed:** the pumpkin's 9–13 m/s cannot carry 20 m at our gravity (2.6 m at most on level ground), so an
  aimed throw takes the arc's speed (up to ~36 m/s at 20 m) and a random one lands within ~2.6 m of its vine. If the
  owner wants Aim to keep his speeds, it reaches only a few metres. (§2.10)
- **The soul and the vine's body:** the soul passes only if its mask holds neither Ground nor Foes (§2.3; told to
  `kh-souls` in the shared notes).
- Numbers not in the GDD, mine to confirm: burn 14 a second; a Vine Zone deals one more from node level 3; speed
  weights 5 · 3 · 1; vines 3 : trees 1; 2 cells clear; dealt vines 1 m thick.
- No director rows yet for the obstacles' cues (they fall back to a foe's; the lead owns the look).
- No shipped map paints a Vine Zone yet (the five KH maps are later work); the zone is checked on a map of its own.
- Pixolotl's rewind does not wind obstacles back (they are not on the field's tape).
- An obstacle does not ride a moving parent object.
- Merge: `kh-souls` will add rows beside mine in `BalanceRegistry.cs` and `DictionaryRegistry.cs`; my
  `GameManager.cs` change is two lines in `TryBuildSelectedMap`.

## 6. Checks

Built with `dotnet build Fableland.csproj` (0 warnings, 0 errors), imported once, then each headless check alone
under a scratch `HOME`, on `6f428df` (the commit after it only changes how the vine is drawn and adds the pictures
tool; ObstacleCheck ran again on it, green):

| Check | Result |
|---|---|
| `Obstacles/ObstacleCheck` (new) | OK, 304 checks |
| `Bosses/BossFightCheck` (alone) | OK, 492 checks, 13 bosses (castle stage: §3) |
| `Data/BalanceCheck` | OK, 181 checks, 25 files (the lint lists `HauntedObstacle.cs`' five engineering constants: margins, a flash) |
| `Data/DictionaryCheck` | PASS, 49 entries, 2305 checks, 0 errors, 0 warnings |
| `MapCreation/MapContentCheck` | OK, 4109 checks, 346 tile kinds |
| `MapCreation/ObjectEditorCheck` | OK, 111 checks |
| `Run/RunWalkCheck` | OK, 2163 checks, 8 worlds |
| `Testing/TestingCheck` | OK, 90 checks |
| `Feedback/FeedbackCheck` | OK, 246 checks |
| `Feedback/VfxCheck` | OK, 1750 checks |
| `Feedback/AudioCheck` | OK, 1206 checks |

Pictures (`Docs/_handoff/kh-vines/`, from `Scenes/Obstacles/ObstacleShots.tscn` in a window, the castle at foe
level 6): `gate_vine_closed_and_cut.jpg` (the gate's vine as the fight opens, and its stump just after it is cut),
`vine_pumpkin.jpg` (the terrace vine, a pumpkin a second into ripening), `tree.jpg` (a tree the tool adds in the wood
— the map has none — with a pumpkin in its crown), `castle.jpg` (the whole castle some 12 s in: the gate's vine has
grown back, as it does). Behind the open passage the painted gate (paint, no collision) still reads as shut doors —
the lead's call whether it should.
