# Combat maps: Building and dressing maps

Part of the `fableland-maps` skill: caveats moved word for word from `KNOWLEDGE.md` in v0.18.2, newest first. A new caveat goes at the top, under this line.

### A crossing is measured between the facing tops, not the houses (v0.22.15, 望月楼)

- **Symptom** — With every white gable turned west, the east houses' roofs began 5–7 m behind their walls. With the
  willow between the river and the houses, the nearest top across lay 17 m from the west bank's, beyond the slowest
  fighter's two jumps. **Rule** — Put the far house's white cap (a `ledge`) at the river, about level with the near top
  and 11–13 m from it. Keep trees out of the gap: scenery at the map's end, with their own air. Run
  `WangyueCrossingCheck` after any change to the map, its pieces or a fighter's jump. It also runs off every higher top
  and spends one press at any moment of the fall. **Why** — Under Qinggong one jump carries Pomegraknight about 10.7 m
  between equal heights, with the coyote grace. Two carry Sifu, the slowest, about 12.5 m. A gable-west house offers
  only its white cap at the river.

### Show water in front of both banks (v0.22.15, 望月楼)

A pool alone reflected only the arch. A terrain bed left a stripe of dry rock across
the bottom of the water. Join open quay faces to the pool, run mirrors across the
whole foreground and use a hidden solid bed inside the channel. Keep the water
box down to the frame edge. Terrain columns would cut the water picture at their tops.

### Share live water while keeping the bed local (v0.22.15, 望月楼)

Using VK quay terrain under an otherwise BM river failed the realm check. Keep
`ground.bm_rock` under the channel. Borrow the liquid and the mirror object alone.
The content check assigns a realm to the terrain cells even when water covers them.

### Start a bridge with a level run on each bank (v0.22.15, 望月楼)

Walkers could miss the bridge and end up in the river when starting inside the painted
foot. Give the first and last 1.5 m a level top at bank height. Probe from clear ground
on both sides. A character already below a rising one-way surface passes under it.

### A high roof can bypass a double jump (v0.22.15, 望月楼 study)

- **Symptom** — The facing eaves required two jumps, yet Pomegraknight could run off the 30 m roof
  and spend a single air jump partway down to reach the opposite gallery. **Rule** — Set the upper
  eaves back. Test delayed jumps at every height and stop counting when the feet first touch any
  support, including the bridge. **Why** — Horizontal travel continues during the descent. Qinggong
  still leaves an air jump after the grace period, and touching a lower surface begins another trip.

### A thing that only stands in a pool is an object, not ground cells — a caveat (v0.22.6, the `yard` agent of the `game-start` session; the Hollow Yard)

- **See `fableland-liquids-shaders`, v0.22.6:** a bank, a bed or a wall that must HOLD a liquid is ground cells; a tree's
  foot or a plinth that only stands in it is an object with its own collider. The Hollow Yard's tree stood on two ground
  cells a metre high in a pool 0.6 m deep: the spill humped over them and they stood dry in the flood. KhMapsCheck's
  reach model takes an object's own body that fills whole cells as ground (the tree's root bed) and refuses any other
  solid collider of an object by name; a map whose spec says `Rooted` has its trees' painted roots measured.

### Where a goal may stand — caveats from auditing every map's goal places (v0.22.3, the `goals` agent of the `game-start` session; `Docs/MapCreation.gdd` §9)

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


### Giving a shipped hill its slopes — five caveats (v0.21.2, the `dynamic-water` session: Windmill Hill)

- **A `sed` over a builder that builds ten maps changes every line that matches.** Symptom: trying spawn places for
  the hill with `sed -i 's/area="Hill", spawn=(…, 0))/…/'` also rewrote Arcade & Canal's spawn (7.6 → 8.0); the
  builder's own diff showed it before any map was written. Rule: change a builder by its exact, unique lines; after
  ANY change to it rebuild all ten maps and compare every file with the committed one (`md5 -q Maps/vk_*.json`):
  only the map you meant may differ. Why: the builder is one file for ten shipped maps, and their lines look alike.
- **"composed N m east of the start screen's frame" is a refusal for a shipped map.** The Hill set's far plate
  needs the spawn at least 6.9 m in: with the spawn at x 5 the whole Far layer moved 1.72 m. The spawn stands at
  the west slope's foot (x 7).
- **Things are drawn before the ground's face: a foot on a slope shows.** A trunk or a hut on a slope has one
  corner in the air and the other in the grass. Rule: stand things where the ground is level, and measure the
  ART's foot, not its collider — the umbrella pine's roots are 2.9 m wide under a trunk of 1.2 m (its collider is
  only the crown). On a 7 m foot the pine stands where the slope starts and the hut before its outer roots (placed
  after it, so drawn over them). ForegroundCheck holds every thing on the hill to level ground and every marker
  to the ground's own line.
- **A thing with a top to stand on is never turned: tilted, a one-way is a WALL.** Symptom: the hay cart was
  parked on the east slope, turned 26.57° with it, and looked right. A fighter walking UP that slope from its foot
  stopped dead at the cart (`IsOnWall`, velocity 0); walking down it passed. The cart's one-way bed turns with its
  copy, and the engine takes any contact within 45° of a one-way's own axis for a landing: the bed's low end, at
  chest height, takes a climber's chest for a body landing on it. No picture shows it, and the still hero of
  `MapScreenshot` proves nothing: the check's walk BACK found it. Rule: `ObjectMap.place` refuses `rot` on a kind
  with a one-way collider; such a thing stands level, on level ground (the cart: at the slope's foot, before the
  hut). A thing without one may turn (`Rot` is clockwise on the screen, applied after the mirror; a socket's
  offset turns with it: `(dx·cos + dh·sin, dh·cos − dx·sin)` from the pivot, h up).
- **A slope given to `ground()` as a sloped line lays its own cells and its own hidden solid** (the cells that fit
  wholly under the line, a metre a step; the solid from a metre under the line's lowest point). Its turns go on
  whole metres, as a beach's. Markers on it take their height from the line (`hill(x)` in the builder), never a
  typed number: the crab nests kept their old (x, h) only because the slope happens to pass through them.

### Sloping a shipped beach into its sea — four caveats (v0.21.1, the `dynamic-water` session)

- **A slope's turns go on whole metres.** Symptom: a shore at x 65.5 was drawn 5 px off the ground bodies walk on.
  The game reads a slope's line at every column boundary and draws straight between them; the collision is the exact
  polygon. Rule: `DIP, SHORE, DEEP` are whole metres (62, 65, 69).
- **The cells under a slope fit wholly under its line, and its hidden solid is a real polygon.** A cell's top lies at
  or under the line's lowest point in its column (a metre a step). The solid (`slope`, tagged `ground`, not drawn)
  needs an inside everywhere: one whose bottom edge touched its top along a stretch "crosses itself", is refused when
  the map loads, and then there is no slope at all — give it depth, down into its cells.
- **Sand that goes down under the line is where bodies walk.** The figures' no-go stretch (`m.tanks`) starts where
  the dip starts, not at the water: the reef moved 0.9 m west. What stood on the old flat end moves too (a dune
  grass, the crab nest).
- **What was laid for the tank goes with the tank.** The near water's mirror over the old sea box mirrored the shore
  onto a slab; an open sea is the strand's strokes. A kit piece made for a look that was then dropped is removed from
  the art tool as well, or the set keeps a tile kind no map places.

### Laying a foreground on shipped maps — five caveats (v0.21.0, the `dynamic-water` session: ten Vanilla Kingdom maps)

- **Anything placed in mid-function moves every later object's id, and a named id counts too.** Symptom: giving the
  harbour eight mirror pieces where it had four turned o28 into o32 for every marker after them (`_new_id` numbers
  from how many ids exist, named ones included). Rule: what is added to a shipped map is recorded and laid when the
  map is DONE (`water_front`, `figure` → `lay_figures`), after everything it already held; then compare every
  object's id, kind and layer with the committed file before believing the build.
- **A map's bottom edge is the camera's floor; grow a map downwards, never shift it.** The six maps that stood 2 m
  over their bottom got four more rows at the bottom (`h + 4`, `bottom - 4`): the top edge keeps its height, so no
  row index, object or far layer moves; only the walking line rises on the screen (to the concepts' 70 %).
- **A figure on a layer that slides (parallax 1.2) can fall west of its layer.** Symptom: "pivot outside the layer"
  for the Royal Garden's west rose bush: its place is `x + 0.2 x (camera - spawn)` and the spawn is at the east end.
  Rule: the builder stands such a figure on the parallax-1 layer and says so.
- **A foam strip is 6 m and a mirror 8 m: the last piece of a run can reach over water a body swims in.** The harbour's
  quay foam ended 3 m into the harbour; `ForegroundCheck` caught it, and the builder now refuses it. Mirrors beside a
  pool end where the pool's own begin (`align="east"`), or the overlap is mirrored twice.
- **A map that uses a faced ground kind grows a front by itself.** The Liquid Lab stands on quay stone and would have
  shown the harbour's water before its test pits: a map that wants none says so (`m.front = {"Apron": "none", …}`).

### The lava machines and the trap maps — six caveats (v0.18.3, the `kh-traps` session: five maps, each around a lava machine)

> Part of a mixed section: the rest of its caveats are in `fableland-map-editor-objects`.

- **A goal point on an object's ledge stands at the ledge's exact top.** Symptom: in S1 every body "failed to reach" the
  destroy point on the furnace's east limb although the high road passed over it: the point was written at 8.46 m, the
  limb's top is 8.456 m. Rule: read a ledge's height from the kind's collider (`build_kh_redo.py` reads the furnace's two
  limbs) and never round it. Why: KhMapsCheck stands a body on the exact top and matches a goal point within its Eps.
- **A realm's retired maps go to `Maps/Retired/`.** Rule: the combat map catalog reads only the top level of `Maps/`, so a
  map moved there leaves the pool and stays loadable by path for a dev tool (PumpKingShots, VfxGallery); the old writers
  (`build_maps.py`, `build_band_maps.py`) write the retired stems there, or building them again would put them back in
  the pool. Why: v0.18.3 retired the realm's five first maps so that it deals exactly its five designed ones.

### Liquids — six caveats (v0.17.30, the `liquids` session: the Hollow Yard's lava as particles and pools)

> Part of a mixed section: the rest of its caveats are in `fableland-dev-tooling`, `fableland-godot-csharp`, `fableland-liquids-shaders`.

- **Building a map: a new object goes at the end of its function.** Symptom: placing the yard's three basins in the
  middle of `hollow_yard` renumbered the auto-ids of every object placed after them (o25 became o28 …): a map diff of
  dozens of lines for three markers. Rule: in `build_kh_redo.py` (or any builder whose `m.place` numbers objects in
  order), add new objects after the existing ones, or give them an `oid`. Why: an object's id is how the editor, the
  checks and the run's saves name it.

### The Hollow Yard to the owner's sketch — six caveats (v0.17.27, the `kh-art` session: plants as platforms, the mechanism dragon)

> Part of a mixed section: the rest of its caveats are in `fableland-godot-csharp`, `fableland-headless-checks`, `fableland-map-editor-objects`, `fableland-realm-art`.

- **A map builder's `top_of` answers from the kind's pivot, not from the map's edge.** Symptom: the cage meant to hang
  under the west wall's broken end hung 5 m west of it, in front of the pier, and every check was green (it was still
  reachable). Rule: a place on the map comes from what `put_top` RETURNS (the top's west and east ends on the map) or
  from `placed west end + (east − west)`; `top_of` alone gives lengths and heights. Why: a wrong place that is still
  walkable passes the reach check; only the picture shows it. Look at the picture before calling a map done.
- **The realm's reach check refuses a collider it has no word for, on purpose.** Symptom: "dragon is a trigger
  collider - a greybox here lays ground as tiles". Rule: a new kind of collider on a Kingdom of Horror map is named in
  `KhMapsCheck.Read` with what a body does about it (a mechanism's trigger: nothing). It fails closed so that a solid
  object never slips into a map whose ground the check reads as tiles.

### Maps built from objects, walked by the reach check — four caveats (v0.17.25, the `kh-art` session: the five maps replaced)

- **A hazard on the only ground path, under a ceiling, is a wall to the reach model.** Symptom: `KhMapsCheck`: four of
  five fighters reached 1 goal of 9 in the Hollow Yard, "even standing"; PumpKing reached all. A brazier (its flame a
  hazard from 1.1 to 2.2 m up) stood 1.6 m past the tower's passage; the reach model never touches a hazard, a body
  cannot jump inside a 5 m passage, and whether its sampled jump cleared the flame depended on the fighter's speed.
  Rule: nothing that hurts stands on a road's only path within a jump's run of a ceiling; a hazard on a road has open
  sky over the run-up, or a way round. Why: the reach model is the realm's proof that every goal can be reached without
  being hurt.
- **A top to stand on beside a gate lowers the gate.** Symptom: "cannot pass the low road west to east without cutting"
  failed: the low road was OPEN. A column 2.2 m high stood two jumps from the 9 m gate vine: feet rise 8.27 m, so from
  2.2 m they clear 10.5. Rule: within a jump's reach of a vine or a tree that must be cut, no top stands higher than
  the obstacle's height less 8.5 m; scenery there is picture (`kh.stone_column`), stepping stones are low (h 0.5).
- **Under a one-way bridge the channel's bed is a road.** Symptom: the same failure, still, after the columns: the low
  road's flood walked the lava channel's bed, under the bridge and its vine, and climbed out the far side. Rule: a
  bridge that carries a gate has a solid body from the bed up (ground cells under the bridge's picture); a one-way
  deck over an open channel closes nothing. Why: the flood (and a fighter willing to burn) passes under a one-way.
- **A marker inside a Vine Zone leaves the zone no room.** Symptom: MapContentCheck: "a fight dealt only 1 pieces from
  its rule zones", "eight seeds dealt the same sky"; and `KhMapsCheck`: a destroy point between two dealt vines "not
  reached with one jump" in 7 seeds of 8. Rule: goals stand outside every zone; a zone is one clear run of floor; a
  ground swap names the grounds it swaps and returns None for every other cell (a swap that answered for every cell
  turned zone cells into stone: "0 Vine Zone cells" in the builder's own count). Also here: the reach check asks every
  one-way to be level and every wall to be ground cells, so the kit's tops are level lines (`kh_objects.py` `top`) and
  the Grinning Gate is picture over cells.

### The Kingdom of Horror's object kit — four caveats (v0.17.22, the `kh-art` session: 105 kinds, the first map edited again)

> Part of a mixed section: the rest of its caveats are in `fableland-map-editor-objects`, `fableland-realm-art`.

- **A map saved in `Maps/` is in the pool at once.** Symptom: avoided: a second high-ground map of the realm would have
  been dealt in real runs, and `RunWalkCheck` would have played it, the moment its draft was written. Rule: a map that
  is not accepted yet goes to `Maps/Drafts/` (or `Maps/Realms/` for a realm's patch): the catalogue reads the top folder
  only; `KhMapShots -- --map=Drafts/<id>:bottomH:x:h` shoots it from there. Why: `CombatMapCatalog.LoadDirectory` takes
  every `*.json` of `Maps/` with `SearchOption.TopDirectoryOnly` and filters by world, band and goal alone.

### The Kingdom of Horror's greybox maps — seven caveats (v0.17.13, the `kh-greybox` session, landed; the first shipped Vine Zones)

- **A jump's feet rise 8.27 m, not 8** (designed against). Symptom it would have had: an 8 m haunted tree or an 8 m vine
  on a floor can be landed on, so the map's "cut it or climb" gate is hopped. Rule: an obstacle meant to be cut stands
  9 m or more over every floor it can be approached from (a tree: on a 1 m root mound as wide as its trunk); a limb
  that crosses over it lies a metre higher still. Why: the jump is integrated at 60 ticks a second and overshoots the
  continuous 8 m. `KhMapsCheck` measures every protagonist's jump and run in real physics before it judges a map.
- **A Vine Zone under a one-way limb closes the high road** (designed against). Symptom: a dealt vine grows through a
  one-way (it stops only at solid ground) and its body is solid. Rule: keep zone cells a metre under and two over every
  one-way top, and off every marker's body (`vine_zone(..., keep_clear)`); prove it by dealing seeds. Why: the dealer's
  room counts only the zone's cells and the terrain; one-ways and markers are objects it does not see.
- **Two dealt vines can box a marker in.** Symptom: KhMapsCheck: The Hanging Wood's claim (28, 3) and protect (40, 3)
  unreachable in two seeds: vines either side left a 1.7 m pocket a 1.5 m body could not land in clear of their touch.
  Rule: zones keep 1.5 m clear each side of a marker's point. Why: the dealer keeps two cells between its own vines,
  not between a vine and a marker.
- **A zone where a map has no high road can shut the spawn in.** Symptom: KhMapsCheck: in From Mire to Gate nothing past
  the mire was reachable in three seeds of eight (a zone over the mire to h 6), then for every runner slower than 10 m/s
  (a zone to h 2 over the banks too). Rule: where there is no high road, a zone lies mid-gap and low, so its vines are
  always hopped from bank to bank. Why: a dealt vine takes take-off and landing room as well as height.
- **The content check's zone probe sized dealt pieces by their art.** Symptom: MapContentCheck: "a dealt kh.haunted_vine
  at (36,23) does not resolve or leaves its 64x26 layer", once per vine. Rule: a dealt obstacle is sized by its body, its
  greybox geometry from its root (`CheckRuleZones`). Why: the probe was written for the Vanilla Kingdom's clouds (an art
  box each); an obstacle has no art and the dealer lays it by its root.
- **The map kit did not know the Vine Zone tile.** Symptom: `rule_zone`/`put` raised "unknown tile 'rule.kh_vineZone'".
  Rule: a rule tile goes in `render_map_preview.LEGACY`, as the Cloud Zones do. Why: the kit's tile table is read from
  art sidecars, and a rule tile has none.
- **The pool probe cannot take a 3 m pool.** Symptom: listing The Drowned Path's gap in `ShippedPools` failed "a fighter
  holding Up must rise from the canal's bottom — it rose 1.0 m" while the same run said "jumps out onto the bank: yes".
  Rule: list a pool only if it is deeper than 3 m (the probe starts its swimmer a module above the bed and wants more
  than a metre of rise). Why: it was written for the Forgotten City's 4 m canals.

### Building the ten VK maps with art, and a tidy editor — five caveats (v0.14.6, the `vk-maps` and `object-library` sessions, landed)
> Part of a mixed section: the rest of its caveats are in `fableland-headless-checks`, `fableland-hud-ui`, `fableland-map-editor-objects`.

- **A backdrop laid as tiles is pushed east when the spawn is near the west edge:** S1's sky and sea
  filled only the east two-thirds of the screen. Lay backdrop pieces as objects
  (`build_vk_maps.lay_backdrop`), or keep the spawn at least half a screen plus the plate's margin
  (~19.5 m) from the west edge. Why: a plate is authored where it lands on the start screen, left of
  the layer's origin for a spawn near the edge; `backdrops.lay` clamps a negative column to 0, and at
  parallax 0.02 the error never scrolls away.
- **A nearer backdrop plate shows its cut edge if moved:** B2's headland (parallax 0.2) moved 4.9 m to
  keep its pivot in the layer, and its painted-off left edge stood in the start screen. Give the map
  its spawn far enough in (the builder prints any move): a plate is painted to be cut by the screen.

### Map objects (format 4) — six caveats from building phase 1 (v0.14.2, the `map-objects` session's branch, landed)
> Part of a mixed section: the rest of its caveats are in `fableland-godot-csharp`, `fableland-units-physics`.

- **Format-3 byte-safety.** Rule: a new map-level list is `[JsonIgnore(WhenWritingNull)]` and
  `MapJson.Save` turns an emptied list back into null; the version moves 3↔4 with what the map
  uses. Why: System.Text.Json writes `[]` for an empty list, which would rewrite every map an editor
  opened.
- **`MapDocument.CreateNew` builds the checks' probe maps.** Making it sealed would add walls to
  every physics probe: defaults for new maps belong to the editor and the kit, not the constructor.

### Water drawn down to the map's bottom edge has no bed (v0.14.2, greyboxing the VK blueprints)
- **Symptom:** the Harbour Quay's harbour and the Arcade's canal were drawn as water reaching the
  map's bottom edge, with no ground under them: a fighter who sank would have left the map — there
  is no kill plane — and the content check had nothing to complain about (water is a soft volume).
- **Rule:** every pool sits on ground inside the map: give the blueprint's ground line a bed under
  the water (the harbour's seabed at −6 m, the canal's bed at −6 m with the map's bottom at −7 m).
- **Why:** sealed bounds close a map's west and east sides only; its bottom is what the author
  drew.

### A map layer holds one tile per cell — overlapping backdrop pieces go on further layers at the same parallax (v0.13.2, vk-kit, map tools)
- **Symptom:** two backdrop pieces whose boxes share a cell (a thing and its reflection,
  splashes at neighbouring posts) stopped the map builder with `MapError … overlaps`
  (`Tools/realm_maps/mapkit.py`).
- **Rule:** stack them on further map layers at the same parallax, in the set's order.
  `backdrops.lay` and `lay_kit` do it ("Near 2", "Near 3"); the harbour has three Near layers
  and four Foam layers for this reason.
- **Why:** a layer of a map document is a grid with one tile per cell. A backdrop piece covers
  many cells, so pieces that only touch in the art still meet on the grid.

### A kit module whose last copy would end past the map's edge was left out without a word (v0.13.2, vk-kit, map tools)
- **Symptom:** the castle's parapet stopped at 40 m of the 56 m map: its third 20 m copy
  would have ended past the east edge, and `lay_kit` dropped it silently.
- **Rule:** a parallax-1 layer behind the fight may be wider than the battlefield.
  `backdrops.lay_kit(spill_m=)` lays such a copy whole, up to that far past the east edge (the
  castle's Near layers spill 8 m).
- **Why:** the camera is clamped to the battlefield, so the part past the edge is never on
  screen, while a copy left out leaves the last 16 m of the wall without its parapet.

### Each line kept its own promise and broke the other's — a canal authored for the old water had banks no surface jump clears (v0.11.1, merge; fixed)
- **Symptom:** v0.11.0's Forgotten City low-ground map lays a canal across its pit with the
  banks one row (2 m) above the water — fine for v0.11.0's water, left by "a second jump".
  The swimming work's rule is that a pool is left the way a player tries first: swim up to
  the bank, jump — and a jump at the surface of swamp water clears it by 1.0 m. Merged, a
  fighter at that bank comes up a metre short and falls back in. (Not a pit: tapping Jump
  twice still got out in 0.75 s, measured, because the second launch starts half out of
  the water.) Neither line's checks saw it: the swimming probe swam the one canal that
  existed when it was written, and v0.11.0's checks never ask a body to leave a pool.
- **Rule:** the canal is flush with its banks now (`build_band_maps.py`: that pit is one
  row shallower), and the probe's pools are data — `ShippedPools` — **with a shipped map
  that holds swamp water and is not listed failing by name**, so the next pool cannot ship
  unswum. When two lines meet, run each side's checks against the other side's *content*:
  find the list a check walks and extend it before believing its green.
- **Why:** a check written against "the shipped map" checks one map; content added on
  another branch is outside it by construction. And a rule written into a GDD binds the
  maps that were authored before anyone had written it.

### Generating a map for eight kits at once: what the kit catches, and what it cannot (v0.11.0, band maps, reference)
- **Every realm's pieces have their own footprints** (a 3 × 4 palm, a 2 × 6 kelp, a 4-wide
  roof, a 1 × 2 cactus). A shared layout that says "a soft volume here" overlaps something in
  some realm. Reserve the marker cells in the layout and fit each realm's furniture round
  them; `mapkit` refuses an overlap, which found each of the five on the first build.
- **A marker cannot stand in a soft volume's cell** (one tile per cell per layer). Water wide
  enough to fight in goes on its own colliding Farview layer, added before the battlefield
  (style bible §8, "a sea is a layer") — the Forgotten City's canal, like Loong's Nest's sea.
- **The kit does not know a boss's reach.** The first boss arenas had their two perches 28 m
  apart; a Soul Form flight covers about 20 m with the climb. The run check now measures it.
- **Five beach tiles have no art** and draw as flat coloured squares in the game:
  `deco.rock`, `deco.flower`, `deco.column`, `softvolume.bush1x1`, `ground.stone`. Nothing
  fails; only a rendered frame shows it. `preview.load_tiles()[id].get("sprite")` tells.

### Laying a slope with the map kit: order and layers (v0.10.11, reference)
- `f.slope(...)` first, the floor `fill` after: the lowest block's solid row is part of the
  floor, and `fill` skips taken cells while `put` refuses them.
- Trees, lanterns, the gate and the windows cannot share a layer where they overlap (one tile
  per cell per layer): the castle map uses "Wood" for trunks and "Lights" for everything that
  glows, both at parallax 1.
- On a 1:2 slope the middle of an odd column is a quarter cell above a row line:
  `stand(tile, x, 32 - x // 2, nudge=(0, 1))` for a slope whose foot is at column 14, row 26.
