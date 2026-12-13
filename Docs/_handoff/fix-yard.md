# fix-yard — the Hollow Yard, the owner's four points (2026-12-14)

The `yard` agent of the lead session, on top of `9b89455` (v0.22.4). One map: `kh_hollow_yard`.
No version bump (the lead's). Branch `worktree-agent-a53a8da9898b6cba8`.

The owner (2026-12-13):
> 4. The 龙庭院地图 中间的树没有在地上，然后地上似乎有什么东西会挡住岩浆的流动（当岩浆很高的时候）。另外中间的石柱比旁边的矮。旁边的下面也应该像中间的一样是机关。

## 1. The four points: cause and fix

### 1.1 The tree is not on the ground
- **Cause.** `build_kh_maps.tree` stands a haunted tree on a mound of two ground cells, 2 m wide and 1 m high (the
  metre makes its 8 m trunk 9 m, too tall to hop: a jump's feet rise 8.27 m). The tree's painted roots are 5.9 m wide
  at its root line (the still, slimmed 0.83 across to its 2 m trunk): 1.9 m of root either side of the mound hung in the
  air, a metre over the dais. Nothing was wrong with the kind's pivot or with where the builder put it.
- **Fix.** The tree stands on a bed of its own roots, `kh.tree_root_bed` (painted, `KHI-KH-ROOTS`), 7 m wide and 1.6 m
  tall, laid on the dais between the feet of the two piers; the tree is placed on its socket `attach:top`, a metre up.
  The bed's top carries the tree's roots; its tips lie on the paving; the tree's outer roots lie on the piers' lowest
  steps, which are a metre high too. The picture and the body agree: of the bed only the 2 m by 1 m under the trunk is
  a body (what the mound was), so nobody passes under the tree and nobody stands beside the trunk a metre up.
- **Held by** KhMapsCheck, on a map its spec marks `Rooted`: across the whole spread of the tree's painted roots,
  ground or an object's paint is drawn within 0.3 m under its root line (`0.00 m` of 5.9 m in the air now).

### 1.2 Something on the floor holds the lava back when it is high
- **Reproduced** on `9b89455` with `LiquidCheck -- --shots` (pictures in §5): while the east channel spills west, the
  sheet humps over a block under the tree and piles up east of it; with the lower floor at its cap, the same block
  stands out of the sheet, dry, in the middle of the pool.
- **Cause.** The tree's root mound: two GROUND CELLS (x 18–20, h 0–1). A liquid's terrain is the map's ground cells
  (`MapLiquids.TerrainOf`), and the mound is a metre high in a pool 0.6 m deep. v0.17.30 had already met it as a dam
  and taught the spill to climb a one-cell step (`LiquidWorld.Climbs`): that is the hump. No collider a liquid should
  not meet, no basin's edge or cap, and not the dais's rim.
- **Fix.** The mound is gone. The tree's foot is the body of an OBJECT (the root bed's collider, tags `wall`, `trunk`),
  which a liquid's terrain does not hold: lava runs round a tree's foot, before it and behind it. Nothing was changed
  in the liquids' engine (`Climbs` stays: it is what a spill does at a real step). The rule is written in
  `Liquids.gdd` §4.2: what a liquid must be held by is ground cells; what only stands in it is an object.
- **Held by** LiquidCheck's yard section: no ground cell stands in the lower floor's pool between its banks; the
  spill's sheet is lifted by no step on the dais (0.02 m over it at most; on the mound, a metre); at the cap the pool a
  body wades in is one box the map's whole width, 0.6 m deep.

### 1.3 The middle pillar is shorter than the side ones
- **Cause.** The three walls are one painting, `kh.dragon_viaduct` (16 m by 14.8 m, its walk 13.4 m up). The side
  walls are its halves, whole in height. The middle one was `kh.viaduct_mid`: the same painting with the lowest 1.8 m of
  its feet cut away, because the whole viaduct's feet are 15.5 m wide and the dais was 12 m.
- **Fix.** The dais is 16 m (x 11–27) and the dragon's wall is the WHOLE viaduct: every walk at h 13.41, no step. The
  dais is a new painting (`KHI-KH-DAIS`: the first dais painted again a third longer, four arches). The banks are 8 m
  each (the west one was 9). The dragon, its saddle goal and the level jump from the west wall rose 1.8 m with the
  wall; the cage on its hook stays at h 15.9 (its hook's plate is the map's top), now 2.8 m under the dragon's neck.
  `kh.viaduct_mid` is still in the kit; no map uses it.
- **Held by** KhMapsCheck: the walks of a map's background walls of one family are one height; and its roads: every
  goal point reached by all five with one jump, the high road passed, the low road closed both ways and walked once cut.

### 1.4 Machinery under the side ones too
- **Fix.** The two half walls stand on `kh.yard_base_west` and `kh.yard_base_east`: the halves of a second block the
  dais's size (`KHI-KH-BASES`), cut down its middle as the viaduct is; each stands with its cut on the map's edge. A
  great flywheel runs off the edge, an arch of pistons and chains faces the yard. Pictures over the banks' ground
  cells, as the dais is over its own.

## 2. The lava, as measured (LiquidCheck, 3 m²/s)

| | Now | Until 2026-12-14 |
|---|---|---|
| `east_channel` | x 27–34, 28 m² | x 25–34, 36 m² |
| `west_channel` | x 8–11, 12 m² | x 9–13, 16 m² |
| `lower_floor` | x 0–42, 0.6 m, 25.2 m² | the same |
| East full · west full · floor at its cap | 10.5 · 17.2 · 22.9 s | 13.1 · 20.4 · 26.8 s |
| Floor dry · all dry, after the pour stops | 17.9 · 44.5 s | 17.8 · 52.4 s |
| The spill's sheet over the dais, at most | 0.02 m | a metre, on the mound |

The yard starts dry. `Liquids.gdd` §4.2, §8, §10, §11 are current.

## 3. Pictures made (GPT Image 2.5 Sunburst, high, transparent; `Tools/realm_art/khi_yard_prompts.json`)

One call each, each accepted on its first roll, each looked at before it was used. Every one was painted with the
yard's settled pictures attached, never from words alone.

| Sheet | Attached | Cost | Cut into |
|---|---|---|---|
| `KHI-KH-DAIS` | `KHF-KH-DAIS` (the first dais), `KHF-KH-VIADUCT` | $0.0636 | `kh.dragon_dais` (17.1 × 4.3 m, its top 16.0 m) |
| `KHI-KH-BASES` | `KHI-KH-DAIS`, `KHF-KH-VIADUCT` | $0.0641 | `kh.yard_base_west`, `kh.yard_base_east` (8.5 × 4.3 m, tops 8.0 m) |
| `KHI-KH-ROOTS` | `KHF-KH-TREE-STAGES`, `KHF-KH-VIADUCT` | $0.0630 | `kh.tree_root_bed` (7.0 × 1.6 m) |

**Spent: $0.1907 of the $0.50 allowed (three calls, none refused, none repeated). No Rika credit.** The ledger's three new lines are in
`Tools/openai_image/ledger.jsonl`; the originals are in the main checkout's `ArtOriginals/` (ignored by git), the
previews and manifest rows in `Docs/Art/Realms/KingdomOfHorror/`.

Cut by `Tools/realm_art/kh_objects.py yard` (a new kit; the dais moved to it from `castle`). A block is fitted to the
cells it covers by its top's length at ONE scale; what that leaves it taller than the ground is deep (0.23 to 0.28 m)
lies under the floor's line at its foot.

## 4. Files

- Art: `Assets/Objects/KingdomOfHorror/{dragon_dais,yard_base_west,yard_base_east,tree_root_bed}.{png,art.json,object.json}`,
  `kh.catalogue.json` (a new area, The Hollow Yard), `Docs/Art/Realms/…` (three previews, the manifest, the pages).
- Tools: `Tools/realm_art/kh_objects.py`, `Tools/realm_art/khi_yard_prompts.json`, `Tools/realm_maps/build_kh_redo.py`
  (`hollow_yard`, and the helpers `socket`, `block`), `Tools/openai_image/ledger.jsonl`.
- Map: `Maps/kh_hollow_yard.json`.
- Checks: `Scripts/MapCreation/Dev/LiquidCheck.cs`, `Scripts/MapCreation/Dev/KhMapsCheck.cs`.
- Docs: `Docs/Liquids.gdd`, `Docs/KingdomOfHorrorMaps.gdd`, `Docs/KingdomOfHorror.gdd`, this file.
- Not touched: the liquids' engine, the plants, every other map, `SoftVolume`, the bosses, the tsunami, the files the
  lead named.

## 5. Pictures (in the scratch folder; before = `9b89455`, after = this branch; one framing each)

`S = /private/tmp/claude-501/s/183330868486/scratchpad/agents2/yard/shots`. Made by
`LiquidCheck.tscn -- --shots=DIR [--dbg]` in a 1152 × 648 window, the fight played at twice its speed.
`S/pairs/` holds each before with its after as one JPG; seven of them, made smaller, are kept beside this file in
`Docs/_handoff/fix-yard/` (the scratch folder does not outlive the machine's cleanup), with the yard's goal places
as they stand now (`kh_hollow_yard_goals.jpg`, by `GoalPlacesShots`; the one in `exp-goals/` is the old yard's).

| What | Before | After |
|---|---|---|
| The whole map, dry (7.5 s) | `before/0_dry.png` | `after/0_dry.png` |
| The tree's foot | `before/0_tree_foot.png` | `after/0_tree_foot.png` |
| The lava at its cap, the whole map | `before/4_flooded.png` | `after/4_flooded.png` |
| The lava at its cap, the dais | `before/4_flooded_dais.png` | `after/4_flooded_dais.png` |
| The spill on the dais (what held it back) | `before/3_spill_close.png` | `after/3_spill_close.png` |
| A side base (west, east) | `before/0_west_base.png`, `0_east_base.png` | `after/0_west_base.png`, `0_east_base.png` |
| The same with DBG's collision boxes | `before_dbg/…` | `after_dbg/…` |

In `before_dbg/3_spill_close.png` the mound is two of the dais's grey ground cells under the tree's box, and the sheet
is humped over them. In `after_dbg/4_flooded_dais.png` the tree's box stands on the bed's own box (2 m by 1 m) inside
the pool's blue box, which runs the map's whole width.

## 6. Checks (headless, one after another, on this branch's head)

| Check | Result line |
|---|---|
| KhMapsCheck | `KhMapsCheck: OK (3550 checks)` |
| MapContentCheck | `MapContentCheck: OK (5128 checks, 565 tile kinds)` |
| GoalPlacesCheck | `GoalPlacesCheck: OK (4540 checks, 580 goal points, 28 notes)` |
| LiquidCheck | `LiquidCheck: OK (46 checks)` (four assertions more than before) |
| LavaTrapCheck | `LavaTrapCheck: OK (71 checks)` |
| LiquidLabCheck | `LiquidLabCheck: OK (52 checks)` |
| ObstacleCheck | `ObstacleCheck: OK (595 checks)` |
| CollisionOverlayCheck | `CollisionOverlayCheck: OK (96 checks)` |
| RunWalkCheck (once, at the end) | `RunWalkCheck: OK (2077 checks, 7 worlds)`; it plays `high-ground kh_hollow_yard as HC` |
| DictionaryCheck (not asked; new object kinds) | `DictionaryCheck: 60 entries (5 protagonists, 16 bosses, 14 foes, 14 items, 11 realms); 3073 checks, 0 errors, 0 warnings — PASS` |

BossFightCheck was not run: no boss can be dealt the yard (it has no perch and serves no boss mission; the realm's boss
map is `horror_pumpkings_castle`). `dotnet build`: 0 warnings, 0 errors.

KhMapsCheck's lines for the yard:
```
  map    H1 kh_hollow_yard: high-ground 42x30 m · 5 claim, 1 protect, 3 destroy · 2 crab + 2 soul nests (souls 25.0 m, 25.0 m over the low road) · 1 placed obstacles · 45 zone cells deal 21 in 8 seeds
  reach  H1 kh_hollow_yard: goal points reached with one jump, the worst of standing and 8 seeds: Pomegraknight 9/9 · PumpKing 9/9 · Cleopastar 9/9 · Pixolotl 9/9 · Sifu Pangda 9/9; the high road passed by all
  low    H1 kh_hollow_yard: Pomegraknight closed eastward (feet ≤ 8.5 m), closed westward · … all five; cut, it is walked by all
  look   H1 kh_hollow_yard: 3 walks of kh.dragon_viaduct at h 13.41 m · the tree arch_tree's roots (5.9 m) lie on ground or paint, 0.00 m in the air
```
LiquidCheck's:
```
LiquidCheck: yard at 3.00 m²/s — east full 10.5 s, west 17.2 s, lower floor capped 22.9 s; the spill's sheet at most 0.02 m over the dais; peak 282 particles (cap 320), 0.00 m² past the cap; a step 88 µs (slowest 393 µs); 0 bytes made in 1192 steps
LiquidCheck: drained at 1.5 m²/s — the lower floor dry in 17.9 s, all dry in 44.5 s
```

## 7. Deliberate breaks (one line each, rebuilt, seen to fail by name, restored)

| Break | The check said |
|---|---|
| The mound back as ground cells under the tree (`B.ground(m, wall_x - 1, wall_x + 1, 1, S, down_to=0)`) | LiquidCheck, 2 of 46: `yard: no ground stands in the lower floor's pool: at its cap it is one sheet from bank to bank (2 dry cells, at x 18, 19 m)` and `yard: the spill runs level across the dais, held back by nothing: no step lifts it (its sheet rests 1.02 m over the floor at most)` |
| The lower floor's basin 4 m short (`0, W - 4`) | LiquidCheck, 1 of 46: `yard: at the cap the lower floor's pool is one body the map's whole width, 0.6 m deep (38.00 m by 0.60 m)` |
| The last hash at 25 s again (`HashSteps` … 1500) | LiquidCheck, 2 of 46: `yard: every hash was taken before the floor was capped (2 of 3: the last at 25 s, capped at 22.9 s)`, and the same-seed line |
| The dragon's wall 1.8 m lower (`WALK - 1.8`) | KhMapsCheck, 2 of 3550: `H1 kh_hollow_yard: the walks of its 3 walls of kh.dragon_viaduct are one height (o1 13.41 m, o2 13.41 m, o3 11.61 m)`, and the tree's roots line (0.63 m in the air: its outer roots lie on the piers' steps, which went down with the wall) |
| No root bed under the tree (`pass` for its `m.place`) | KhMapsCheck, 1 of 3550: `H1 kh_hollow_yard: the haunted tree arch_tree's roots are on the ground — 3.75 m of their 5.9 m hang over nothing (no ground and no paint within 0.3 m under its root line)` |

## 8. Choices made without asking (each also marked "mine; the owner's to change" in the GDD)

1. **The dais was made longer; the viaduct was not cut narrower.** The whole viaduct is the painting the two side
   walls are halves of, so the three are one make and one height to the pixel. It costs the yard its proportions a
   little: the dais is 16 m of 42 (it was 12), the west channel 3 m (4), the east one 7 m (9).
2. **The flood comes at 22.9 s, not 26.8 s.** The channels hold 40 m² where they held 52. The dragon's flow (3 m²/s) and
   the cap (0.6 m) are the owner's and were not moved. `pour.flowM2PerSec` 2.5 would give about 27 s again.
3. **The side bases are a painting of their own** (a flywheel and pistons), not the dais's two halves: the walls
   already repeat one painting three times.
4. **The tree keeps its metre of lift.** Rooted on the dais itself it would be 8 m, which a jump clears (8.27 m), and
   the low road would no longer be closed (`KingdomOfHorrorMaps.gdd` §2: "9 m or more"; KhMapsCheck's flood). So it
   stands on a bed of its own roots a metre high, and reads as rooted because the bed and the piers' steps carry its
   roots.
5. **The cage on its hook stays at h 15.9** (its hook's plate is the map's top): it was a metre under the dragon's
   neck and is now 2.8 m under it; from the neck one drops onto it.
6. **The west bank is 8 m** (it was 9): its crab nest moved from x 7.5 to 7.0 and the claim point at the wall's foot
   from 6.25 to 5.75.
7. **`kh.viaduct_mid` stays in the kit**, used by no map.
8. **The other three maps' trees were not touched** (not asked, and theirs to others): each still stands on a mound
   two cells wide with 1.9 m of root in the air either side, the look the owner corrected here. `kh.tree_root_bed` is a
   kind any map can lay; KhMapsCheck's `Rooted` would then hold it there too.

## 9. For the QA manual (`Docs/Instructions/40-QA.md`; the lead's to paste: I do not edit that file)

Under **The liquids check**, after "one seed, one run":
```
- the yard's floor in one sheet (2026-12-14): no ground cell stands in the lower floor's pool between its banks, the
  spill's sheet is lifted by no step on the dais, and at the cap the pool a body wades in is one box the map's whole
  width, 0.6 m deep. What stands in a floor that floods is an object's body, never ground cells (`Liquids.gdd` §4.2).
```
and to its `--shots` sentence: "…and the yard from close by, dry and flooded, at framings that never change (two runs
are a before and an after); `--dbg` lays DBG's collision boxes over every picture."

Under **the Kingdom of Horror's reach check** (KhMapsCheck):
```
- the look a map must keep (2026-12-14): the walks of its background walls of one family are one height (the Hollow
  Yard's three lengths of viaduct); and, on a map whose spec says `Rooted` (the Hollow Yard), a haunted tree's painted
  roots lie on ground or on an object's paint across their whole spread, within 0.3 m under its root line. An object's
  own body that fills whole cells is ground to the reach model (the tree's root bed); any other solid collider of an
  object is refused by name.
```

## 10. Caveats (symptom, rule, why) — for the topic skills (the lead's to file: I do not edit `.claude/skills/`)

- **`fableland-liquids-shaders` / `fableland-maps`: what stands in a floor that floods is an object's body, never
  ground cells.** Symptom: on the Hollow Yard the spill humped over a block under the tree and piled up behind it, and
  with the lower floor at its cap the block stood dry in the pool ("地上似乎有什么东西会挡住岩浆的流动"). It was the tree's
  root mound, two ground cells a metre high in a pool 0.6 m deep. Rule: a thing a liquid must be HELD by (a bank, a
  bed, a wall) is ground cells; a thing that only stands in it (a tree's foot, a plinth) is an object with its own
  collider, and the pool is drawn before it. Why: a liquid's terrain is the ground cells alone
  (`MapLiquids.TerrainOf`), and a floor seen from the side has depth: lava runs round a tree. v0.17.30's
  `LiquidWorld.Climbs` had treated the symptom (the spill climbs a one-cell step); the cause was the map's.
- **`fableland-realm-art` (art rules): a plant's picture is wider than its body, so its floor must be as wide as its
  roots.** Symptom: the haunted tree "is not on the ground": its trunk is 2 m and stood on a mound 2 m wide, its
  painted roots are 5.9 m wide at the root line. Rule: read the spread from the still as the game draws it
  (`tree_stages.json`: root, `body_share`, `column_share`; slimmed across to the trunk) and lay something as wide
  under it: a painted bed, a painted step. KhMapsCheck measures it on a map marked `Rooted`. Why: a body's box says
  nothing of where its picture ends.
- **`fableland-realm-art` (cutting): fit a painted block to its cells by its top's length, at one scale.** Symptom:
  asked for "a little more than four times as wide as tall", the long dais came 15.03 m long at 4 m tall where 16 was
  wanted; fitting both measures would have stretched it 6 %. Rule: the top's length is the collision's (the cells
  under it), so fit that, to the pixel; let the block be as tall as the painter made it and its foot lie under the
  floor's line (0.23 to 0.28 m here). Why: a model does not hit a ratio; a stretched painting is forbidden, a sunk
  plinth is a plinth.
- **`fableland-realm-art` (generation): "the same thing again, longer" wants the thing itself attached.** The dais,
  its neighbour and the root bed each came right on the first roll with the settled picture attached FIRST and what
  it stands under second, and the prompt saying what differs in counts ("FOUR recesses instead of three"). $0.064 each.
- **`fableland-dev-tooling`: a cutter nobody runs rots.** Symptom: `kh_objects.py castle` died with `NameError:
  BACKGROUND`: v0.17.28 moved the dragon's numbers out of the script and took the constant with them; the kit was not
  cut again for two weeks. Rule: after editing a cutter, run it, and a re-cut of an unchanged sheet must leave `git
  status` clean (it does: the castle kit's 36 objects came out byte for byte).
- **`fableland-headless-checks`: a sample taken inside a loop is a premise; assert that it was taken.** Symptom:
  LiquidCheck hashed the yard's state at 5, 15 and 25 s inside the loop that ends when the floor is capped. The
  rebuilt yard caps at 22.9 s, so the third hash was never taken, and a 0 was compared with a real hash: the check said
  "the same seed does not run the same twice", which was false. Rule: count the samples and assert the count, and put
  the instants inside the phase they measure. Why: a check that compares what it did not measure reports the wrong
  fault.

## 11. Not done, not verified

- **The owner has not seen it.** The pictures in §5 are for them.
- **The other three maps' trees** (§8.8).
- **Not played by hand**: every claim here is a check's line or a captured picture; nobody held a controller.
- **After the merge** run `--import` once (three new PNGs and a changed one; `.import` files are not in git).
- The yard's row in `Docs/_handoff/exp-goals/` (its goal picture) is of the old yard; `GoalPlacesShots` makes it anew.
