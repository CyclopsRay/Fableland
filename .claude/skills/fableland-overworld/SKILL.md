---
name: fableland-overworld
description: "Fableland caveats on the overworld map: MapGenerator, MapGraph, DetRandom streams, the Map scene's views (schematic, atlas, torn pages: OverworldPageView, PaperCut), roads and bridges, zone 6 geometry. Use before changing map generation or how the overworld is drawn, or when a seed gives a different world or a page draws wrong."
---

# The overworld map: Fableland caveats

Bugs this project has already hit here, and the rules they taught (symptom, rule, why), moved word
for word from `KNOWLEDGE.md` in v0.18.2, newest first. Read them before you change this area.

- Fableland's own rules (`CLAUDE.md`, the always-read core in `KNOWLEDGE.md`, `Docs/Tech/`) win over
  the general gamedev skills where they differ.
- A citation such as "KNOWLEDGE v0.12.25" elsewhere in the repo names a caveat by its version tag:
  `grep -rn 'v0.12.25' .claude/skills/`.
- After a bug fix in this area, add its caveat here: a `###` section tagged with the version, at the
  top of the matching file (newest first).
- A section whose caveats span topics was split; the line under its title names the skills that
  hold the rest.

## Caveats

### The ship is on the map and not in the pages — and a marker can hide what it marks (v0.22.0, the ship's landing)
- **Symptom (avoided):** the pages view keeps the island's cut model between map scenes and cuts it again when the
  graph's shape changes (`MapControllerPages.ShapeOf`, 150 – 250 ms). The ship's landing adds a node's move and an
  edge: counted as shape, every landing would have cut the island again, in the middle of the ship's drift.
- **Rule:** what a run adds on the sea is not the island's shape. `ShapeOf` skips `IsShip` nodes and `SeaLane` edges,
  the page model makes no pin and no stamp for the ship (`PageModel.Tear`'s pins, `PlaceStamps`), and the view draws
  the ship and its lane from the graph as it stands (`OverworldPageView.DrawShip`, `BuildLane`). `GameStartCheck`
  holds the model's identity across a landing.
- **Symptom (met):** the first picture of the landing showed no boat: the player's tack, stuck in the node the player
  stands on, covered it.
- **Rule:** when the thing the player stands on is itself the marker (aboard the ship), draw no token on it
  (`OverworldPageView.Aboard`: a gold halo instead). Look at the picture of a new pin with the player standing on it.
- **A mooring is geometry, not a draw.** `MapGraph.MooringOf` scores candidate moorings (the lane's length, staying
  on the realm's land, 26 px from every other pin, no road crossed) and takes the best; no random stream, so a save
  that names only the landing city moors the ship where it was. The check walks twenty maps of five homes.
- **A rule written as a penalty is a preference, not a promise: measure it before the doc says "never".**
  - **Symptom:** the docs and the check's summary said every lane was "clear of pins and roads". A mutant with the
    road rule removed left the check green: nothing asserted it, and on the check's twenty maps nothing needed it.
    A scan of 600 maps (`GameStartCheck -- --scan-moorings=120`) then showed the truth: 285 of 4,206 lanes cross a
    road and 9 run over another pin, because some towns have no clean way in from the sea.
  - **Rule:** for a generated layout, say what was measured and over how many seeds; assert in the check only what
    holds on its sample, and for each rule add a seed where the rule changes the answer (the scan names them), so a
    mutant of that rule dies. A hard promise needs a hard rule: "never leaves its land" is the one penalty heavy
    enough to be one (0 of 4,206), and a second penalty of the same weight (tried: 1500 for a lane over a pin) only
    traded one fault for the other.
  - **Why:** twenty maps looked like proof. A generator's rare cases live in the hundreds of seeds.

### A band offset from a line with sharp corners folds over itself — and a frontier cut per cell stops at every cell (v0.11.4, overworld pages)
- **Symptom:** the first charred frontier had a crossed, bow-tie sliver at every corner
  where three city fields meet, and a pale wedge of unburnt page at each of them.
- **Cause:** two things. The scorch and bite bands were offset 5 – 18 px from a polyline
  whose corners are sharp (Voronoi vertices); past the corner's radius an offset curve
  crosses itself and its quads flip. And each field's frontier was drawn as its own run,
  tapered to nothing at both ends — so the burn closed and reopened at every cell.
- **Rule:** before offsetting a band from generated geometry, (1) join the pieces into
  continuous lines (directed segments, living side always on the right, chained end to
  start through a 0.5 px hash — `OverworldPageView.Chain`), (2) round the line over more
  than the largest offset (`PaperCut.Rounded`, a moving average) and take normals from the
  rounded copy, (3) never let the offset edge fall short of the true corner (the fill band
  still starts at the unrounded line). Taper only where a run really ends.
- **Why:** an offset is only a curve while the offset distance is under the radius of
  curvature. Field boundaries have radius zero at every vertex.

### Pieces from polygon clipping do not meet exactly — grow them by a hair (v0.11.4, overworld pages)
- **Symptom:** bright specks of unburnt page inside the char, exactly where three fields meet.
- **Rule:** when adjacent polygons come out of `Geometry2D.IntersectPolygons` (or any
  Clipper call) and must tile without gaps, grow each by ~0.7 px (`OffsetPolygon`, mitre)
  before triangulating, and fall back to the ungrown piece if the grown one will not
  triangulate.
- **Why:** Clipper snaps to a fixed grid, so a vertex shared by three cells comes back as
  three vertices a few thousandths of a pixel apart — enough for one pixel of what is
  underneath at high zoom.

### Reserve mandatory capital approaches before discretionary non-crossing roads (v0.8.1, map fix)
- **Symptom:** after ordinary local roads had been emitted first, the required second LV3→LV4
  approach could have no legal route left once road crossings and overlaps were prohibited.
- **Rule:** reserve both mandatory boss approaches before growing the optional spanning-tree,
  loop, and hub-spoke roads; later routes must route around those fixed approaches.
- **Why:** non-crossing topology is order-sensitive. Treating a mandatory path as an afterthought
  can make an otherwise valid realm impossible to finish without breaking the art constraint.

### World map / rogue-like meta-layer (reference, v0.2.3)
- The overworld map lives in `Scripts/Map/` + `Scenes/Menu.tscn` / `Scenes/Map.tscn`;
  full spec in **`Docs/MapGDD.md`**. `project.godot` `main_scene` now boots **Menu**
  (Arena is still the fighter scene, reachable later).
- **All map randomness goes through `DetRandom`** built from the 8-char run seed — never
  Godot's global RNG or `System.Random` for gameplay, or the seed stops reproducing the map.
  (`DetRandom.NewSeed()` uses `System.Random` *only* to mint a fresh seed for the dice button.)
- **The map has NO `Camera2D` (as of v0.3.3).** `MapController.Project(world)` maps world→screen
  itself (rotate so heading is up → foreshorten/tilt → zoom → pin the focus at an anchor), and
  everything is drawn in screen space through it. This is what lets the tilted view modes rotate
  the map while node markers/labels stay upright (a Camera2D rotates/squashes the icons too).
  So hit-testing compares `InputEventMouseButton.Position` (screen) against **`Project(node.Pos)`**
  — do NOT reintroduce `GetGlobalMousePosition()`/a camera without revisiting this. Wheel = zoom
  (`_zoom`); left-drag pans (`_pan`); right-drag centres the player and rotates around that token.
  UI is a `CanvasLayer`, consumed before `_UnhandledInput`. **An earlier v0.3.2 note here said
  the map used a Camera2D — that was reverted; ignore any stale mention.**
- Generation order matters (v0.8.0): choose worlds and deterministic placement shares → frame
  separate flower-petal coasts → scatter combat nodes → rank level tags by distance to the VOID →
  boss-rooted intra-world tree/loops → local function nodes → distance-selected bridges →
  **zone 6**. Zone 6 retains its previous construction and hidden edges; the new outer-world
  work must never alter its clock or geometry rules.
- Content of nodes (fights, shelter/question-mark effects) is **not implemented** — nodes
  differ by icon only. Difficulty/reward scaling by level is documented, not coded.

### Rendered "atlas" map view (reference, v0.8.0)
- *(Since v0.13.1 the map opens on a third view, the torn pages, `MapGDD.md` §11a; `_rendered`
  picks between the two below while the pages are off.)*
- Two views, toggled by the **View** button (`_rendered`, defaults to atlas): the original
  **schematic** (`MapController._Draw` fall-through) and the **atlas** (`MapControllerAtlas.cs`,
  a partial of `MapController`). Both read the SAME `MapGraph` + live state — the atlas adds no
  gameplay, only a rendered layer.
- `MapRenderModel.Build(graph)` precomputes the atlas (`MapRenderModel.RenderedMap`) after
  `MapGenerator.Generate`: each outer realm is one separate, irregular deterministic petal at
  its allocated centre angle, narrow beside the VOID and broad at its outer cap. Height tint
  patches and contour strokes sample the same saved
  altitude field that classifies nodes as `sea-level`, `low-ground`, or `high-ground`. Roads are
  the only route cue. Zone 6 is still a central **pentagon** with 5 lv5 territories; XX-S
  shelters are isolated sea islets; cross-realm edges are **golden causeways**.
- **`MapGenerator.LayoutScale` (1.8) blows the whole map up uniformly.** A uniform scale preserves
  every crossing/midpoint, so a given seed yields the identical map, just bigger — safe to change.
  `MapGenerator.RimRadius` is the outer playable radius (used to size islands + the schematic wedge).
- No territory/barrier layer exists in outer worlds. Coastlines are decorative limits against open
  sea, not a statement that a route is blocked. Do not revive a disconnected-frontier classifier:
  it conflicts with the gameplay graph and creates false navigation cues.
- Every outer node must reach its local 4-1. The generator uses a spatial spanning tree rooted at
  its two LV3 nodes, adds loops, then places exactly one LV3 → `?` → 4-1 route and one distinct
  LV3 → Shelter → 4-1 route. It additionally places 1–3 Shelters and 1–3 `?` nodes per world;
  the two boss approaches do not count toward those totals.
- **Entering ANY zone-6 node = crossing the singularity** (`MapController.EnterVoid`, v0.3.3):
  `_inVoid` latches, **all `WorldIndex != -1` nodes are devoured at once** (no gradual outer
  devour once inside — it's one-way), and the day readout shows **`???`** (time unknowable). The
  atlas renders devoured land as dim "dead ruins" (not black) so the explored map stays legible.
  Lore + rule in `Docs/MapGDD.md` §7.
- **View modes (v0.3.3)**, cycled by the Cam button: `Flat` (top-down), `BossUp`
  (tilted, map spins so the central VOID/boss is always up, player pinned near the bottom),
  `HeadingUp` (tilted, spins so the last step taken points up — set `_lastMoveDir` in `TryMove`).
  Rotation/tilt are smoothed in `_Process`; tilt is an affine vertical foreshorten (`_tilt`),
  NOT true perspective — true book/trapezoid perspective would need a SubViewport→3D quad.
- `DrawColoredPolygon` assumes **convex** polygons. An irregular outer coast is concave, so submit
  its cached triangulated fill (and its altitude patches) separately; never feed the whole coast
  to that primitive or its fill renders wrong.

### Outer-map geometry must be ranked after scatter and bridged from actual distance (v0.8.0, map fix)
- **Symptom:** pre-assigned radial level bands could leave distant nodes connected by implausibly
  long local roads, while fixed ring bridges no longer matched separated realm islands.
- **Rule:** scatter first, then assign LV4/LV3/2-B/2-A/1-B/1-A by increasing VOID distance. Build
  local roads from a Euclidean spanning tree, and select 7–9 cross-world bridges from globally
  distance-sorted candidates with a two-per-world-pair cap and a connectivity check.
- **Why:** level tags and bridges are topology derived from the generated geometry; deciding them
  before the geometry exists creates both false progression and visibly bad connections.

### Determinism: add a subsystem via `DetRandom.Sub`/a fresh seed-derived stream, never the shared one (v0.5.0)
- **Rule (reinforced):** mission types are rolled in `MapGenerator.RollMissions` from a **dedicated**
  `DetRandom(seed+"M")` stream, mirroring the atlas's `seed+"R"`. Deriving a stream from the seed
  string (`Rng.Sub("tag")` → `new DetRandom(seed+":"+tag)`) instead of consuming from the layout
  `rng` means the new subsystem draws its own numbers and **does not shift** what any other pass
  reads — so a given seed's map geometry stays byte-for-byte identical when you bolt on a new
  roll. If you ever add a mapgen pass, give it its own sub-stream or you will silently reshuffle
  every existing seed's world.
