# Combat maps: Map data and selection

Part of the `fableland-maps` skill: caveats moved word for word from `KNOWLEDGE.md` in v0.18.2, newest first. A new caveat goes at the top, under this line.

### `user://` is shared by every checkout: a new file format needs a file of its own (v0.12.23, scale-64)
- **Symptom (avoided):** a build from before the 1 m grid would read a format-3 map as 2 m
  cells, and saving it there would write those numbers back as format 2 — doubled again on
  the next load here.
- **Rule:** this build saves maps to `user://maps_1m` and effect areas to
  `user://tile_effects_1m.json`, and only reads the older ones (`UserMapStore`,
  `TileEffectStore.LoadFromFolder`).
- **Why:** the owner runs older worktrees, and five sessions were running at once.

### The beach's two ground sidecars are test fixtures, by file name (v0.12.16, reference)
- `TileManifestLoader.SelfTestFixtures` loads `ground_sand_seamless.tile.json` and
  `ground_grass_seamless.tile.json` by name and wants their id, group, `fillFootprint`, a
  `prompt` and `edges.top`. Changing the beach's ground to strip atlases kept both stems (the
  atlas is `<stem>_atlas.png`) and writes `edges` into the sidecar; a rename would have failed
  `MapContentCheck` with "fixture missing".
- `Tools/render_map_preview.py` carried the beach's grounds in its `LEGACY` table and skipped
  their sidecars; they left the table, or the offline preview and `mapkit` would still have
  drawn the old seamless fills.

### Coverage has two directions — every node had a map, and two maps had no node (v0.11.3, no-orphan check)
- **Symptom:** `MapContentCheck` has asked since v0.10.7 whether every kind of combat node is
  served by a shipped map. Nothing asked the reverse. Cloud Court's map was tagged for a
  world code no world owned (`CC`) from v0.10.9: the check printed a `note:` and exited 0, and
  no run could open a finished, tested, screenshotted map. A second one nobody had noticed:
  Crownwave Colosseum (`seashore_5`) is tagged LV4 without the `boss` goal; every outer LV4
  node is a boss fight, a Boss mission prefers `boss` maps, and v0.11.0 gave VanillaKindom a
  boss arena — which quietly took every node the Colosseum had.
- **Rule:** selection is checked both ways, with the run's own rules
  (`CombatMapCatalog.CandidatesFor` / `VoidCandidatesFor`): every node finds a map, and every
  shipped map is found by some node a run can produce (`CheckEveryMapIsDealt`, the `reach`
  line). A map that cannot be dealt **fails**; a note is not a check. When you add a better
  candidate for a kind of node, look at what it displaces.
- **Why:** filters are conjunctive and candidates compete, so a map becomes unreachable
  without any line of its own changing — by a tag nothing rolls, or by a newcomer that is
  always preferred. Only the reverse walk sees it.

### A world got a second realm, and "the world's tile set" would have answered with the first (v0.11.3, Cloud Court; caught before it shipped)
- **Symptom (never shipped):** retagging Cloud Court's map `CC` → `PL` made two tile sets
  share one world. `TileSets.ForWorldAbbr("PL")` returns the first — Loong's Nest — so the
  map browser would have filed the Cloud Court map under Loong's Nest (chips reading 6 and
  0, the wrong badge), the editor would have opened it on the wrong palette, and the palette
  would have shown two groups both titled "PL · Ground". Nothing fails: each still shows
  *something*.
- **Rule:** a world may have several realm sets. Order in `TileSets.All` is data: the first
  set of a world is its primary realm (`ForWorldAbbr`), what a new empty map opens on. Which
  realm a **map** belongs to is `MapRealm.Of(doc, worldAbbr)` — what it is built from, then
  its canvas colour, then the primary — never a lookup by world. To go the other way, ask
  the set for its world (`Info.WorldAbbr`); the content check does
  (`CheckRealmBelongsToItsWorld`). `MapRealm.SelfTest` pins the Palace's two.
- **Why:** a table that happened to be one-to-one was being read in both directions. Adding
  a row made one direction ambiguous, and an ambiguous lookup returns an answer, not an error.

### A local Edit Copy keeps the tags it was made with — the dev Mac deals its own Cloud Court (v0.11.3, hand-off)
- **Symptom (found by reading the folder; no check can hit it — they turn user maps off):**
  this Mac's `user://maps` holds finished copies of nine shipped maps, among them
  `cloud_court_heavens_pl.json` from 15 November, tagged `PL` / terrain `*`. A finished copy
  with a shipped map's id replaces it (MapCreation.gdd §9), so on this machine Cloud Court is
  dealt on **every** band of the Palace — and was while the shipped file said `CC` — and the
  other eight copies hide whatever those shipped maps have become since.
- **Rule:** when a shipped map's selection tags or content change, the hand-off says so and
  names any copy in `user://maps` with the same id. To see what ships: delete the copy (the
  map browser's Delete), or run against a scratch `HOME` (v0.10.7).
- **Why:** v0.10.7's worktree caveat in another place — what the owner runs is the
  repository *plus* a folder no commit touches.

### Where a placed tile sits is one function; "cell × cell size" in a builder is a second opinion (v0.10.8, sub-cell nudge)
- **Symptom (caught while adding the nudge, before it shipped):** tiles gained a quarter-cell
  offset (`PlacedTile.SubX/SubY`, GDD §2.3). The *art* already had one builder
  (`MapVisualBuilder`), but the collider origin was `tile.X * PixelsPerCell` in **two** places
  — `CombatMapRuntime` and the Playtest's own physics pass — hazards had a third, and the
  marker point (`(X + 0.5) * cell, (Y + 1) * cell − 1 m`) was typed out in the arena, the
  Playtest and the map-card renderer, plus two Python tools. Miss any one and a nudged bench
  is drawn in one place and stood on in another, in one view only.
- **Rule:** nobody multiplies a cell by the cell size to place a tile. Ask
  `TilePlacement.Origin` (footprint corner) or `.Marker` (a marker's point); the Python
  mirrors are `render_map_preview.nudge` / `grid_locked`. Terrain (ground, autotiled fills,
  rule zones) is grid-locked there, so no caller needs its own "is this nudgeable" test.
  `MapContentCheck.CheckNudgedPlacement` builds a fully nudged map through the arena AND the
  Playtest and compares art, colliders, hazards and markers — keep it passing, and add a
  probe when a new category gains geometry.
- **Why:** v0.10.6 unified *what* a tile looks like (`TileVisualResolver`) and *how* a map is
  built; *where* a tile is was still copy-pasted arithmetic, because without an offset every
  copy gave the same answer. A new per-tile field is exactly when copies diverge. The checks
  were mutation-tested: breaking each site in turn fails the content check by name.

### Copy a placed tile with `TilePlacement.CopyAt`, never field by field (v0.10.8, sub-cell nudge)
- **Symptom (caught before it shipped):** the editor clipboard stored
  `(DefId, Dx, Dy, FlipX)` and paste rebuilt a tile from those four values. It had already
  been dropping per-tile `Props` without anyone noticing, and would have dropped the new nudge
  the same way — a pasted bench snapping back onto the grid.
- **Rule:** the clipboard keeps a detached copy of the tile (`TilePlacement.CopyAt`), and
  paste copies that. Anything that duplicates a `PlacedTile` goes through `CopyAt`; anything
  that repositions one edits it in place (`MoveCommand`, `NudgeCommand`). A new `PlacedTile`
  field then needs one line in `CopyAt` and one in `MapJson.CompareDoc`, nowhere else.
- **Why:** a list of "the fields worth copying" is a second schema, and it only ever shrinks
  relative to the real one.

### A run must never be dealt a map its author has not finished (v0.10.7, combat-map selection)
- **Symptom:** fights opened on empty or half-built maps, and in the new realms the realm map
  was rarely the one chosen. `CombatMapCatalog` treated every readable file in `user://maps`
  as a candidate, and a new map answers to every world and every level (goal `claim`,
  terrain `sea-level`) until its author narrows it — so each abandoned draft competed for
  every sea-level Collection node in every world, usually outnumbering the real map.
- **Rule:** selection only deals maps that pass `MapReadiness` — the same test behind the
  browser's "Unfinished" badge and the content check. An unfinished map is skipped *without*
  claiming its id, so a half-edited copy of a built-in map falls back to the built-in. Any
  new reader of map files asks `MapReadiness`; nobody invents a second notion of "valid".
  `CombatMapCatalog.SelfTest` pins this against scratch folders.
- **Why:** "everything in the folder" is the editor's view of the store, not the game's. The
  defaults that make a new map easy to try (it answers to everything) are exactly what made
  it eligible for everything.

### One default narrowed five maps to a third of their nodes; a dialog that cannot show a value destroys it (v0.10.7)
- **Symptom:** the realm maps were written with the map kit's default terrain, `sea-level` —
  the editor's own default. Nodes get low / sea-level / high ground from altitude and
  selection wants an exact match, so two combat nodes in three in those worlds opened the
  legacy arena: "the map did not load". Separately, the editor's Map info dialog had no entry
  for `*`: such a map opened showing "Sea-level", and Apply wrote that back.
- **Rule:** a realm with one map tags it `*` (the map kit's default now); give maps exact
  bands only when a realm has one per band. `MapContentCheck` walks every kind of combat node
  per world and fails one that no shipped map serves. A dialog must be able to display every
  value its field can hold — otherwise opening it and pressing Apply is a silent edit.
- **Why:** selection filters are conjunctive, so each "sensible default" multiplies down what
  a map can serve, and the fallback is silent and looks like a loading failure.

### A registry that throws in its static constructor takes every map with it (v0.10.6, realm tile sets)
- **Symptom (avoided):** `TileRegistry` built its id lookup with `ToDictionary`, which throws on
  a duplicate id — inside a static constructor, i.e. a `TypeInitializationException` the first
  time *anything* touches a tile, in the middle of a run.
- **Rule:** registries built at type-init time must not throw on bad content: first
  registration wins, the duplicate is recorded, and `Validate()` reports it at boot (T00 rule
  4: fail loudly in debug, degrade gracefully in release). With one file per realm, two files
  minting the same id is now a realistic slip.
- **Why:** a static-constructor failure is permanent for the process and surfaces far from its
  cause. Content errors belong in the validation report, not in the type loader.

### Boss placement must come from the selected authored arena (v0.10.4, Seashore V fix)
- **Symptom:** the LV4 boss used the fixed legacy-Arena centre, placing it in the wrong part of a
  larger authored battlefield such as the 60×40 Crownwave Colosseum.
- **Rule:** a mission entity whose stage matters must request an authored marker through
  `GameManager`; only the no-map path may use legacy Arena placement fallback.
- **Why:** combat-map dimensions and origin are content data. Hard-coded scene coordinates silently
  couple a mission to one arena and make every other valid arena layout unreliable.

### `PlacedTile.FlipX` must mirror effect geometry across the full footprint (v0.6.17, Map Creation bug fix)
- **Symptom:** using **Flip H** mirrored a tile sprite but left its orange effect-area overlay
  and playtest collider at the unflipped coordinates. An asymmetric hazard or platform therefore
  looked safe on one side while still affecting the other.
- **Rule:** treat `FlipX` as a placed-instance geometry transform, never as a sprite-only flag.
  Before drawing or constructing collision, reflect rect offsets, circle centers, and polygon
  points inside the full tile width; reverse mirrored polygon point order to preserve winding.
  For sub-cell masks, reverse both the footprint-cell order and each 4×4 row's columns. Keep this
  logic in `EffectAreaTransform` so editor overlays and runtime collision call the same transform.
- **Why:** `TileDef` and its effect shape are shared immutable content, while `FlipX` belongs to a
  saved placed instance. Mutating the definition would flip every instance; transforming only the
  sprite desynchronizes presentation from deterministic gameplay.

### File identity must be minted (GUID), never derived from a user-editable name (v0.6.7, MapCreation rework)
- **Symptom (v0.5.x map browser):** two maps named "Untitled" collapsed into one file — the
  save path was derived from the map's display name, so same-name maps silently overwrote each
  other, and renaming a map orphaned its old file.
- **Rule:** a persisted object's file identity is a GUID minted once at creation
  (`MapDocument.Id` → `user://maps/<guid>.json`); renames are metadata-only edits that never
  move the file; duplicates mint a fresh GUID. And no `_index.json`-style sidecar registry —
  list by directory scan reading each file's own meta; an index that doesn't exist can't
  desync. A load-time guard rejects id-less JSON as "not a map file" rather than showing a
  default-valued phantom card (System.Text.Json happily deserializes any object shape).
- **Why:** names are UX, identity is plumbing; the moment the two are coupled, every UX
  affordance (rename, duplicate, "Untitled" defaults) becomes a data-loss path.

### `MapDocument.CreateNew`'s layer count is load-bearing — find the battlefield by role, not index (v0.6.17)
- **Symptom:** giving new maps a full default layer stack (farview×4 / battlefield / closeview)
  instead of one battlefield broke `MapJson.RoundTripSelfTest`, which did `doc.Layers[0]` assuming
  index 0 was the battlefield.
- **Rule:** the battlefield is the *distinguished* layer (`Role == RoleBattlefield`), not a fixed
  index. Any code that wants it must scan by role (as `MapBrowser.BattlefieldDims` and
  `MapEditor.DefaultLayerIndex` already did). Never index `Layers[0]` for "the battlefield."
- **Why:** list order is draw order (back-to-front); the battlefield sits in the *middle* of a
  real stack, so its index depends on how many farview sublayers precede it.
