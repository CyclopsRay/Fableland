# kh-greybox — the Kingdom of Horror's four new maps as greyboxes (hand-off to the lead)

Branch `claude/kh-greybox-a8c61f`, unversioned commits `kh-greybox (unversioned): …` on top of v0.17.10 `ade1271`.
Nothing pushed. No lead-only file touched (`VERSION`, `GameVersion.cs`, the HUD `VersionLabel`, `KNOWLEDGE.md`,
`Migration.md`, `HANDOFF.md`, `CLAUDE.md`), and nothing of `kh-merge`'s (`MapData.cs`, `Maps/horror_*`,
`Maps/dungeon_*`, `build_maps.py`, `build_band_maps.py`). Design: `Docs/KingdomOfHorrorMaps.gdd` §2, §3, §5.

## 1. What was built, and where

| Piece | Where |
|---|---|
| **The builder**: one geometry function per map (`geometry_L1` … `geometry_X1`: every collider, obstacle, marker and Vine Zone cell) and an empty dressing step (`dress`); `KhMap` (world KH, every ordinary goal, every hardship level, sealed, no foe weights: the world's crab 50 · soul 50) | `Tools/realm_maps/build_kh_maps.py` |
| **The four maps** (run maps: dealt in the Kingdom of Horror by their band, listed in Testing) | `Maps/kh_drowned_path.json` (L1, low-ground, 64 × 26 m) · `Maps/kh_hanging_wood.json` (S1, sea-level, 68 × 30 m) · `Maps/kh_hollow_yard.json` (H1, high-ground, 60 × 34 m) · `Maps/kh_mire_to_gate.json` (X1, sea-level, 72 × 40 m) |
| **The reach check** (new): each protagonist's jump and run measured in real physics; then, on each map as built, every goal point reached from the spawn with one jump by all five (standing, and with eight seeds' dealt vines), the high road passed without cutting, the low road closed both ways while its obstacles stand and walked once they are cut, soul nests 8 m or more over the low road, the frame and the markers | `Scenes/MapCreation/KhMapsCheck.tscn`, `Scripts/MapCreation/Dev/KhMapsCheck.cs` |
| **The pictures** (new windowed dev scene): each map built as a fight builds it, the clock run 8 s, a whole-map shot and a play-zoom shot | `Scenes/MapCreation/KhMapShots.tscn`, `Scripts/MapCreation/Dev/KhMapShots.cs` → `Docs/_handoff/kh-greybox/` |
| Two fixes the first shipped Vine Zones needed: the content check's zone probe sizes a dealt obstacle by its body (it has no art box); the map kit's tile table knows `rule.kh_vineZone` | `Scripts/MapCreation/Dev/MapContentCheckObjects.cs` (`CheckRuleZones`), `Tools/render_map_preview.py` (`LEGACY`, one line) |

**What a greybox here is made of** (kinds that exist; rule 3 of the brief):

| Thing | Kind |
|---|---|
| Ground of the mire and the wood | `ground.kh_earth` tiles (its light top band is the "moss cap") |
| Castle stone (H1 entire; X1's rock and wall) | `ground.kh_stone` tiles — **the `kh` set's castle stone, not `hc`'s**: see §4 |
| Roots, limbs (`ledge`); planks, hoardings, the wall-walk (`deck`) | one-way lines (`core.grey_oneway`), drawn light green — lighter than the night round them |
| Swamp water | `core.grey_water` with the Forgotten City's wading medium `softvolume.tf_water` (40 % speed, 60 % gravity; harmless, slow), on a bed of ground |
| Lava | `core.grey_hazard` with `res://Scenes/LavaHazard.tscn` (burn stacks, no shove), tagged `fire` |
| Vine Zones | `rule.kh_vineZone` cells |
| Vines, trees by hand | `kh.haunted_vine` (props as `vine_props`), `kh.haunted_tree` |
| Markers | `core.spawn` · `core.respawn` × 2 · `core.nest` (`foe: crab` on the ground, `foe: soul` in the air) · `core.goal` (`for: claim` × 5, `protect` × 1, `destroy` × 3) |

## 2. Each map as built, against its line in §3

Coordinates as §3: `x` metres from the west edge, `h` metres over the main floor. "§3 →" marks every move.

### L1 · The Drowned Path (low-ground, 64 × 26 m, bottom h −5)
- **Ground** as §3: banks at h 0 on x 0–10, 14–22, 26–34, 38–46, 50–64; four 4 m gaps of swamp water flush with them, 3 m deep.
- **Low road**: bank to bank. **The gate's vine** at x 33 on the middle bank, up, medium, a sprout at the start — **§3 → 9 m, not 8**: a jump's feet rise 8.27 m (measured), so an 8 m vine can be landed on.
- **High road**: root steps h 3 (x 7–10, 50–53); limbs h 6 (x 11–21, **25–31**, 39–49); limbs h 12 (**18–32**, 36–46).
  §3 → the middle h 6 limb ends at **x 31, not 35** (the gate at x 33 would have grown through it and shut the high road);
  §3 → the west h 12 limb reaches **x 32, not 28** (28 → 36 was an 8 m gap; the high road now crosses over the gate at h 12).
- **Vine Zones** over each gap from the bed — §3 → **tops h 2, 5, 9, 2** (not 9 everywhere): a dealt vine grows through a
  one-way limb and is solid, so each zone stops a metre under the high road above it (h 2 under the root steps' jumps, h 5
  under the h 6 limbs, h 9 only in the gap the high road crosses at h 12). §3 → **no zone on the middle bank**: its claim,
  protect point and crab nest stand there.
- **Nests, goals** as §3: crabs x 30, x 60; souls (23, 14), (41, 14); claim x 8, x 30 (+ protect), x 60, (30, 6), (41, 12);
  destroy x 18, x 42, (23, 12); spawn x 5. Respawns (mine; §3 names none): x 2, x 61.

### S1 · The Hanging Wood (sea-level, 68 × 30 m, bottom h −4)
- **Ground** as §3: flats h 0 (x 0–22), h 3 (22–44), h 6 (44–68).
- **Low road**: trees at x 12, 33, 55 — §3 → **each on a root mound 1 m high and as wide as its trunk**, so its top is
  **9 m over the path**: an 8 m trunk on the floor can be landed on (feet rise 8.27 m) and so hopped.
- **High road**: root h 5 (x 3–7); limbs §3 → **h 10 (x 8–18), h 13 (22–36), h 16 (40–60)** — each 1 m higher than §3 to stay a
  metre over its tree's top; plank h 10 (x 62–66).
- **Vine Zones** as §3 (x 14–30, 36–52), 6 m deep over each flat, kept clear of every marker's body.
- **Nests, goals**: crabs x 18, x 48; souls (20, 16), (45, 20); claim x 6, x 28, x 62, §3 → **(30, 13)** and **(50, 16)** (on
  the raised limbs); protect x 40; destroy x 20, x 52, §3 → **(13, 10)**; spawn x 3. Respawns: x 9, x 65.

### H1 · The Hollow Yard (high-ground, 60 × 34 m, bottom h −4)
- **Ground** as §3: paved yard h 0 (x 0–22, 38–60); a lava channel x 22–38, surface h −1 on rock; a stone bridge h 0 (x 26–34),
  4 m of lava at each end.
- **Towers** = the castle's gatehouse as built (brief rule 4) — §3 → **15 m, not 14**, with **a passage 5 m high through each
  foot** (without one the spawn, west of the west tower, could not leave), hoardings at h 5 and h 10 on the inner faces
  (x 12–15, 45–48); the wall-walk §3 → **h 15** (x 12–48), one-way, so the hoardings under it are climbed through it.
- **Low road** over the bridge: **the bridge's vine** = the gatehouse's gate vine (3 m thick, fast, grown at the start), 9 m,
  at x 30 (x 28.5–31.5). The lava fall: x 36.5–37.5 from h −1 to h 14, hanging from under the wall-walk ("a spout on the east
  tower" reads oddly 11 m from the tower; the fall is where §3 puts it) — whoever crosses the east gap on the low road is burnt.
- **Vine Zones** §3 → **x 19–22 and x 38–41** (not 12–22, 38–46): the hoarding corners stay clear for the climb; markers too.
- **Goals**: §3 → the bridge's claim at **x 27** and the protect point at **x 33** (the vine stands on x 28.5–31.5, so (30, 0) is
  inside it); the wall-walk's claims §3 → **(14, 15), (46, 15)** and destroy **(30, 15)**; claim x 3, x 57; destroy x 18, x 42.
  Nests as §3: crabs x 16, x 44; souls (20, 20), (40, 20). Spawn x 2; respawns x 4, x 56.

### X1 · From Mire to Gate (sea-level showcase, 72 × 40 m, bottom h −4)
- **The mire** — §3 → **a west shore x 0–4** for the spawn (§3 has water there), water x 4–7 and 12–16 (2 m deep), banks
  §3 → **x 7–12** and x 16–22.
- **The wood** as §3: earth h 0 (x 22–34), h 4 (34–46); the tree at x 30 **on its mound** (top h 9); limbs §3 → **h 10**
  (x 24–36, a metre over the tree) and h 12 (x 38–48); §3 → **a root step h 5 (x 22–26)** up to the first limb (h 0 → 10 is
  beyond a jump).
- **The castle's outer wall** as §3 and the gatehouse as built: rock h 8 (x 46–72); the wall x 58–64 rising 15 m (top h 23)
  over a passage 5 m high; **the gate's vine** in it (x 61, 3 m thick, 5 m, fast, grown); the court x 64–72; hoardings inside
  at h 13 and h 18 (x 64–67).
- **High road**: limbs → §3 → **the plank at h 17, not 16** (x 50–56; the wall's top is a ledge 6 m up, not 7) → the wall's top.
- **Vine Zones** §3 → **two small zones in the middle of the mire's two gaps (x 5–6, 13–15), up to h 2**: the mire has no high
  road, so its vines must never close the way out of the spawn — a zone over the whole mire to h 6 did so in three seeds of
  eight; to h 2 over the banks too, vines on both sides of a gap still left a 6.5 m/s runner no room to take off or land.
- **Goals**: claim x 9, §3 → **x 27** (a body at 28 stood against the tree's mound), x 52, the court x 68, the wall's top
  (61, 23); protect x 40; destroy x 19, x 44, §3 → **(53, 17)** (on the plank). Nests as §3: crabs x 26, x 68; souls (44, 20),
  (60, 28). Spawn x 3; respawns x 1.5, x 50.

## 3. Proved (`KhMapsCheck`, every map, all five protagonists)

Measured in real physics (each on a flat floor): every protagonist's feet rise **8.27 m** in one jump; runs Pomegraknight
10.0, PumpKing 8.0, Cleopastar 7.0, Pixolotl 7.0, Sifu Pangda 6.5 m/s; every box 1.50 × 2.00 m.

| Claim | How | L1 | S1 | H1 | X1 |
|---|---|---|---|---|---|
| Every claim point (and protect, destroy) reachable from the spawn with one jump | reach model: the measured jump less 0.15 m, the run less 5 %, eleven ways to leave a top, no sliding up walls, 0.15 m from every obstacle, never into lava; obstacles standing, then each of 8 seeds' dealt vines at full length | 8/8 | 9/9 | 9/9 | 9/9 |
| The low road cannot be passed without cutting | a flood allowing more than a body can (the measured jump + 0.25 m, any steering, through water, lava and one-ways), standing only on the low road's floors: the far end out of reach, **both ways** | closed | closed | closed | closed |
| …and it is a road once its obstacles are cut | the reach model on the low road's floors, lava allowed | walked | walked | walked | walked |
| The high road can be passed without cutting | the reach model, spawn → far end, obstacles standing, and with each seed's vines | yes | yes | yes | yes |
| Every soul nest 8 m or more over the low road | the nest's h less the low road's floor (ground or water's surface) under it | 14, 14 | 16, 14 | 20, 20 | 16, 20 |

Cleopastar's second jump is never counted (one jump for all). It does hop every gate (two jumps reach 16.5 m) — as the owner
meant ("either the player can multiple jump, or … break through the Vines").

## 4. Decisions where the brief or §3 left room

1. **Castle stone is `ground.kh_stone`, not the `hc` set's** (brief rule 3). A map holds one realm's tiles (MapContentCheck:
   "mixes realm tile sets"), H1's yard and X1's mire both paint the `kh` set's Vine Zone, and today an `hc`-built map tagged KH
   also fails "built from the Dungeon set (world HC) but tagged for KH". Swamp water and lava are greybox objects for the same
   reason (objects are not counted). The dressing pass can give the castle any look without moving a collider.
2. **Limbs are one-way lines, not platform tiles**: the `kh` platform tiles are 6 and 8 m wide; §3's limbs are 3–36 m.
3. **Vine Zones are painted, not drawn**: `vine_zone` paints a rectangle's free cells, skipping every box in `keep_clear` —
   1 m under and 2 m over every one-way top, 1.5 m each side of every marker's body, a metre round a placed obstacle.
   A dealt vine's body lies inside its zone, so what the zone keeps clear stays clear.
4. **No foe weights** in the maps (`FoeCompositions: []`): the arena then spawns the world's row of `Shared/FoeMix.json`.
5. Respawns were placed by me (§3 names none).

## 5. How to rebuild

```bash
python3 Tools/realm_maps/build_kh_maps.py            # all four (about 30 s: the kit rereads its tile table per tile)
python3 Tools/realm_maps/build_kh_maps.py L1 X1      # some
```

Then `KhMapsCheck` (§7) and the content check. Pictures (needs a window):

```bash
HOME=/scratch/home Godot --path . --resolution 1280x720 res://Scenes/MapCreation/KhMapShots.tscn -- --out=/abs/Docs/_handoff/kh-greybox
```

## 6. What the dressing step will need

`dress(m, key)` runs after `geometry_*` and may only add pictures. For each map it will need from the art pass
(`KingdomOfHorrorMaps.gdd` §4): the district's sky, far and middle layers inserted **before** `m.battlefield` in `m.layers`;
the structure's art (banks, paths, limbs, the bridge, towers, the wall) as objects or tiles on layers **without collision**,
fitted over the greybox shapes; a foreground (`m.closeview`); `draw: none` on the greybox one-ways, water and lava it paints
over (`MapObjectArt.DrawProp`); and, for ground, a kit ground kind it may swap in cell for cell. The vine, the tree, the
pumpkin and the soul are the game's own sprites (not the map's). It must not add, move or remove a collider, an obstacle, a
marker or a Vine Zone cell — `KhMapsCheck` holds the geometry, so run it after dressing.

## 7. Checks

Built with `dotnet build Fableland.csproj` (0 warnings, 0 errors), imported once, then each headless check alone under a
scratch `HOME`:

| Check | Result |
|---|---|
| `MapCreation/KhMapsCheck` (new) | OK, 3179 checks |
| `MapCreation/MapContentCheck` | OK, 4410 checks, 346 tile kinds (coverage KH 39/39, own maps for 3/3 bands; 54 shipped maps all dealt; zones: L1 4–6, S1 2–5, H1 2–2, X1 2–2 pieces a fight) |
| `Obstacles/ObstacleCheck` | OK, 304 checks |
| `Foes/SoulCheck` | OK, 72 checks |
| `Run/RunWalkCheck` | OK, 2187 checks, 8 worlds |
| `Run/FlowCheck` | OK, 100 checks |
| `Run/Zone6Check` | OK, 115 checks |
| `Run/RealmCheck` | OK, 44 checks |
| `Testing/TestingCheck` | OK, 90 checks (Testing lists every shipped map, so the four appear as "<name> · KH · claim/protect/destroy/slaughter") |
| `Bosses/BossFightCheck` (alone) | OK, 500 checks, 13 bosses |

No check held a count these maps change, so none was edited for one. The content check ran green on the commit that
added the maps (`ff09ac5`); the rest ran on the same tree.

## 7a. Pictures

`Docs/_handoff/kh-greybox/`, from `Scenes/MapCreation/KhMapShots.tscn` in a 1280 × 720 window: each map built as a fight
builds it (its Vine Zones dealt at node level 3, its obstacles at foe level 3, the clock run 8 s so the sprouts have grown),
Pomegraknight frozen at the spawn for scale. `<map>_whole.jpg` is the whole map; `<map>_play.jpg` one screen at play zoom on
its idea — L1 the gate's vine under the limbs, S1 the middle tree under its limb, H1 the bridge's vine and the lava fall,
X1 the wall, its gate's vine and the plank to its top. Greybox colours: ground is the set's tiles (light top band),
one-ways light green, water blue, lava orange, vines green with magenta thorns, trees brown with magenta eyes.

## 8. Bugs hit — caveats for `KNOWLEDGE.md` (symptom → rule → why)

- **The content check's zone probe sized dealt pieces by their art (v0.17, the first shipped Vine Zones).** Symptom:
  MapContentCheck: "a dealt kh.haunted_vine at (36,23) does not resolve or leaves its 64x26 layer", once per vine.
  Rule: a dealt obstacle is sized by its body — its greybox geometry from its root (`CheckRuleZones`). Why: the probe was
  written for the Vanilla Kingdom's clouds (an art box each); an obstacle has no art and the dealer lays it by its root.
- **The map kit did not know the Vine Zone tile.** Symptom: `rule_zone`/`put` raised "unknown tile 'rule.kh_vineZone'".
  Rule: a rule tile goes in `render_map_preview.LEGACY` (as the Cloud Zones do). Why: the kit's tile table is read from art
  sidecars, and a rule tile has none.
- **A Vine Zone under a one-way limb closes the high road.** Symptom (designed against; §3's L1 zones "from the bed to h 9"
  lay under limbs at h 6): a dealt vine grows through a one-way (it stops only at solid ground) and its body is solid.
  Rule: keep zone cells a metre under and two over every one-way top, and off every marker's body; prove it by dealing
  seeds. Why: the dealer's room counts only the zone's cells and the terrain — one-ways and markers are objects it does not see.
- **An 8 m haunted tree, or an 8 m vine, on a floor can be landed on.** Symptom (designed against): a jump's feet rise
  8.27 m, not 8, so §3's "8 m tall, so it cannot be hopped" is false by 0.27 m. Rule: an obstacle meant to be cut stands
  9 m or more over every floor it can be approached from (a tree: on a 1 m root mound as wide as its trunk). Why: the jump
  is integrated at 60 ticks a second and overshoots the continuous 8 m.
- **Two dealt vines can box a marker in.** Symptom: KhMapsCheck: S1's claim (28, 3) and protect (40, 3) unreachable in two
  seeds: vines either side left a 1.7 m pocket a 1.5 m body could not land in clear of their touch. Rule: zones keep 1.5 m
  clear each side of a marker's point. Why: the dealer keeps two cells between its own vines, not between a vine and a marker.
- **A zone where a map has no high road can shut the spawn in.** Symptom: KhMapsCheck: in X1 nothing past the mire was
  reachable in three seeds (a zone over the mire to h 6), then for every runner slower than 10 m/s (to h 2 over the banks).
  Rule: where there is no high road, a zone lies mid-gap and low, so its vines are always hopped from bank to bank. Why: a
  dealt vine takes take-off and landing room as well as height.
- **The pool probe cannot take a 3 m pool.** Symptom: listing L1's gap in `ShippedPools` failed "a fighter holding Up must
  rise from the canal's bottom — it rose 1.0 m" while the same run said "jumps out onto the bank: yes". Rule: list a pool
  only if it is deeper than 3 m (the probe starts its swimmer a module above the bed and wants more than a metre of rise).
  Why: it was written for the Forgotten City's 4 m canals. L1 is not listed (its water is an object, which the probe does
  not ask for); its way out is the run above.

## 9. Open

- **Castle stone**: `kh_stone`, not `hc` (§4.1). If the castle district must be the `hc` set, the merge has to let one map hold
  two realm sets (or give the castle a Vine Zone of its own) — `kh-merge`'s call with the lead.
- **H1's lava fall** burns everyone who crosses the east gap on the low road (§3's "burning curtain beside the east gap"):
  confirm it is meant to be a toll on the low road, not a sidestep.
- **Mounds and raised limbs** (S1, X1) and the 9 m gate vines: the owner should see why (a jump rises 8.27 m).
- **A vine's top**: the proofs treat it as no place to stand (its touch shoves 8 m/s every 0.9 s); a dealt vine next to a
  tree could still be used as a painful step.
- **Souls in L1** nest 2 m over the h 12 limbs (§3's (23, 14), (41, 14)): they spawn on the high road's back.
- No director rows for the new maps' look; the castle district's music (`KingdomOfHorror.gdd` §2.5) keys on what the merge
  decides.
