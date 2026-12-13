# Combat maps: The map at runtime

Part of the `fableland-maps` skill: caveats moved word for word from `KNOWLEDGE.md` in v0.18.2, newest first. A new caveat goes at the top, under this line.

### The tsunami floated over the beach, and its trigger tile worked only in the Playtest — two caveats (v0.22.7, the `tsunami` agent of the `game-start` session; `Docs/Gameplay.gdd` §A.6.1)

- **A node placed by guessing its origin floats.** Symptom: on Sunset Beach the tsunami's base was
  5 m over the sand; nobody on the beach was ever hit. The runner placed it at `safeY + waveH/2`, as if it were a
  centred `Hazard`, after a probe for a `Hazard` (it is not one) fell back to a literal 8 m. Rule: a moving region
  takes a course and places itself; a check asserts its box against the rule (top on the safe line, foot on the
  floor). Why: a probe that falls back silently hides the mismatch it was written to avoid.
- **A tile kind built in two places is built by one helper.** Symptom: the 1 × 1 tsunami trigger
  worked under the editor's ▶ Play and did nothing in a run (`CombatMapRuntime` logged "not a stationary Hazard;
  skipped"). Rule: the run and the Playtest share the builder (`TsunamiTriggers.ForTile`), and a check builds the map
  the run's way. Why: v0.10.9's lesson again (far soft volumes built only by the Playtest).


### Ground that climbs: one mass, its crest and its root — six caveats (v0.21.2, the `dynamic-water` session: Windmill Hill's real slopes)

- **The first tier over the line showed the apron's own stones.** Symptom (shipped in v0.21.1, seen only when the
  hill was looked at again): on Windmill Hill the same boulders stood twice, one row over the other, across the
  walking line; the Royal Garden's wall did the same. A tier's strip is the top of its apron's picture, and band 0
  started at the same place along it as the apron. Rule: a band of tiers starts `(band + 1) · TierStep` along the
  strip — the first band over the line is already another stretch than what is under it. Why: "tier over tier is
  not the same stones twice" was counted from the first tier, and the apron is the tier under that one.
- **Raised ground is read from the ground's exact line, not from its cells.** A slope over the line has cells a
  metre a step under a hidden `ground` solid; read from the cells it is eleven little terraces with a heap of
  boulders at every step (the check's mutant K1 shows it). Rule: a column is raised where its exact top stands
  over the line, and columns whose tops meet within 2 px are ONE stretch (`FaceRun.TopPx`); a level top that is
  not on a row's line (a terrace half a metre up) is cut along its own line too, never hung from a row.
- **A cut along a slope shows the middle of the picture.** The strip must stay where it is (drawn out along the
  slope, a boulder leans and a flower is an ellipse), so the slope's top edge is whatever the strip holds there: a
  sliced boulder against the sky. Rule: the face's `Crest` lies along the ground's line — the strip's own sunlit
  top, each column upright (a point shows the row as far down as it lies under the line), the apron's stretch of
  the strip, never under the walking line, laid over everything else of the face.
- **A bright top inside a mass is a walking line nobody walks.** Symptom: under the whole hill the apron's sunlit
  top ran on at the foot's level, with the foot strip's neat row of pebbles on it: a kerb, and a promise of ground
  where there is none. Rule: where the apron under a raised stretch is the face's own picture, its `Root` lies
  across the walking line (over the seam, in place of the foot strip, and over the apron's top light), its edges
  ragged above and below, never over the ground's own line. Where the stretch's top comes down to the line it
  fades in as the ground rises a metre, so the foot's walking line runs INTO the slope; at a wall it starts whole.
  A wall on a meadow keeps the meadow's top: that line is true.
- **A ribbon's rows stop half a texel inside its picture.** (Designed around.) The strips repeat, so a sample on a
  ribbon's first or last row takes in the row from the other edge: a clear hairline on the ground's line, or a
  bright one under the crest. The crest and the root map their height to the rows from the middle of the first to
  the middle of the last but one; ForegroundCheck holds the crest's rows inside that.
- **Points in a line along an outline may be dropped with their shade.** (Designed around.) The root carries a
  shade at every column's edge, all of them on two straight lines; a `Polygon2D` given only the outline hands it to
  a triangulator. It is given its four-sided pieces (`Polygons`), one per column.

### Ground faces: slopes, ends and the open sea — six caveats (v0.21.1, the `dynamic-water` session: the owner's review of the first foreground)

- **The cells under a slope are steps nobody sees: they are not a walking line.** Symptom: on made-up ground a beach
  whose slope's first step was four columns wide lost its walking line to that step, one row down, and the whole
  beach became a "terrace" over it. The shipped beach escaped by luck: its first step is three columns. Rule: a
  column whose ground slopes over its cells (a hidden `ground` solid whose upper edge is not the cell's top) counts
  for no level (`GroundFacePlan.FindLine(…, sloped)`). Why: the rule reads levels from cells, and a slope's cells
  are the staircase a builder lays under the slope's line.
- **A liquid's slab over a slope reads as a tank however its bed is shaped.** Symptom: the pool's picture was shaped
  to the sloping sand and still stood before the foreground's sea as a wedge of darker glass with a ruled top and a
  diagonal bottom. Rule: where a strand goes under a pool the STRAND draws the sea (its own strokes over the sunken
  sand, in front of the swimmers: `GroundFace.SeaSheet`, `over` in the shore effect) and the pool keeps only its
  surface (`StillLiquid.Open`). Why: the cut and the front view are two languages of water; side by side the eye
  reads their border as a pane of glass.
- **One waterline is one only if both halves end at the same point.** Symptom: the wave's edge was eased to the
  walking line at the shore, but the sand there has already dropped to the sea's level: the foam reached the sand's
  top 1.6 m west of the shore and 0.6 m over the sea. Rule: the edge's mean runs to the SEA'S level
  (`sea_m + (line − sea_m)·keep`), so it lands on the sand's line where the pool's surface begins.
- **An end piece is one tier tall and stands at the foot of the open end.** Scaled to the whole open height, a 6 m
  end was a heap twice as wide with boulders twice the tier's size. A taller end rises straight behind its piece, as
  a wall behind its buttress.
- **A band of tiers takes its stretch of the strip from its height over the line**, not from its place in its own
  terrace. Counted per terrace, the single tier of a low terrace and the lower tier of the high one beside it showed
  different stones, and the join between terraces showed as a vertical cut in the rock. One band, one stretch: the
  stones run on behind the higher terrace.
- **What stands on a sea bed stands where the bed is flat.** Objects draw in front of faces: the breakwater's west
  boulder stood where the slope had not reached the bed, and its foot showed as a dark wedge under the sand's line.
  The slope now ends before it (x 69; the breakwater spans 68.5..72.9).

### Ground faces — five caveats (v0.21.0, the `dynamic-water` session: the foreground under the walking line)

- **Behind a face lies whatever is behind the map: a face has no clear pixel.** Symptom: a turquoise strip a third of
  a metre deep under the cottages' feet on Fishermen's Row (the fighters stood on a slice of sea), and a hairline under
  the feet on four other faces. The quay's kit face starts a third of a metre under the walking line (its light cap is
  a piece of its own), and every cut's top edge is a row of half-clear pixels; the ground's own art is not drawn under
  a face. Rule: a face starts AT the walking line and is solid (`vk_front.solid`; an open face in its top rows);
  `ForegroundCheck` counts the clear pixels of every strip. Why: a tile hides its neighbour's holes, a face replaces
  the tile.
- **A step under an open face is a hole.** Symptom: under the canal's two steps the "ground" showed the sea through
  the bridge's arch. Rule: dry ground that starts lower than the walking line shows the face's `Steps`, a solid face,
  from its own surface (`GroundFaceDef.Steps`); an open face must name one.
- **One body of liquid is one picture.** Symptom: a hairline where the water before the quay met the harbour's, and
  another at the landing step: three `StillLiquid`s side by side, each fading its own wall over a pixel. Rule: boxes
  of one body go into ONE picture (`StillLiquid.Also`: the pass takes the strongest box at each pixel), overlapping
  by a few pixels; the pool's picture takes in the sheets beside it (`GroundFace.Join`). And a still liquid's waves
  run in the map's space (`GlobalPosition` when it is made ready), or two bodies at one level are out of step.
- **A face that hides part of an atlas block breaks the block's one-piece drawing.** A ground atlas cell spans 2 x 2
  map cells and its first cell draws all four; if a face hides that first cell the other three draw nothing. Rule:
  a block a face cuts into is drawn cell by cell (`MapVisualBuilder.AnyHidden`).
- **Where the walking line is cannot be read from the ground alone.** The lowest wide level of the harbour is its sea
  bed. Rule: the line is the lowest level four DRY columns share (no liquid over it); a map may name it (`Front.Line`).

### The arena builds hazards under their own root (after v0.14.4)
- **Symptom:** a parity check walking the arena's `world` and the Playtest found 16 and 17 pieces:
  the campfire's fire was missing from the arena's count.
- **Rule:** `CombatMapRuntime.Build(doc, world, hazards)` puts hazards under `hazards`, the Playtest
  under its own `Hazards` child; walk both roots on the arena's side.
- **Why:** the run keeps hazards in one layer of its own (they are hit by fighters, not stood on).

### The arena ignored a Farview layer's Collision switch; ▶ Play honoured it (v0.10.9, soft volumes)
- **Symptom (found while laying a sea on a Farview layer):** MapCreation.gdd §3 lets a
  non-looping Farview layer with Collision on build real SoftVolumes at its tiles' cells. The
  editor Playtest had done so since the policy was written. `CombatMapRuntime` — what a run
  uses — read only the battlefield, so a cloud or a sea authored that way could be entered
  under ▶ Play and was pure scenery in a real fight. Nobody had shipped a map that used it.
- **Rule:** each builder also carried its own copy of "instantiate the SoftVolume scene and
  apply the tile's tuning"; both now call `MapCollision.CreateSoftVolume`, so a new tuning
  field cannot reach one builder and miss the other, and the arena builds Farview volumes the
  way the Playtest does. `MapContentCheck.CheckSoftVolumeParity` builds one map both ways
  (a sea on a Farview layer, a flipped current, bubbles, a looping layer and a non-colliding
  layer that must *not* build) and compares every volume's position and tuning.
- **Why:** third instance of the v0.10.6 caveat below ("two builders for one map drift"). A
  difference between ▶ Play and a real run is invisible to the author of the map, who only
  ever presses ▶ Play. Anything built per tile needs one function and a both-ways check.

### Far layers again: two things that overlap need two layers, and a pin left of the spawn's screen is off the grid (v0.10.9, realm maps, reference)
- **Symptom:** composing the Wulin scroll, a village placed in front of the hero peak was
  refused ("cell occupied") although both are far decorations; and light shafts pinned to
  start-screen column 0 were refused as off-grid on a map whose spawn is near the west wall.
- **Rule:** far layers obey one-tile-per-cell like any other, and far tiles are large, so
  anything meant to be seen *in front of* another far thing gets its own layer with the same
  parallax (Wulin has "The Peak" and "Valley" at 0.14/0.17). And `layer.pin(tile, col, row)`
  converts a start-screen column to a layer cell through the spawn anchor: with the spawn a
  few cells from the wall, screen columns left of about 2.5 map to negative cells. Keep the
  spawn 9+ cells from the edge, or pin further right.
- **Why:** same arithmetic as the v0.10.6 far-layer caveat — a far layer's cells are not
  where they appear, even on the first frame.

### A doc can say a renderer is wired when the code is not — and "the editor shows it" is not "the game shows it" (v0.10.6, realm tile sets)
- **Symptom:** `BeachTileSet.md`, `MapCreation.gdd` and `HillAutotile.cs`'s own header all said
  the layered-hill atlas was "WIRED" into `GridView` through `Props["autotileKind"]`; the
  shipped `GridView` only ever called the older two-state `AutotileAtlas`, so the dispatch was
  dead (lost between machines, with the docs kept). Separately, *nothing* outside the editor
  canvas consulted any atlas: the Playtest and the arena each had a private `CreateTileVisual`
  that stretched `SpriteSlot` over the cell, so built-up terrain would have drawn in play as
  one repeated swatch with no surface, sides or underside.
- **Rule:** which art a tile shows is decided by one pure function, `TileVisualResolver`, and
  every view — editor canvas, Playtest, arena — calls it. Any intended difference between views
  is a row in that class's table, not a second implementation. When a doc claims a code path
  exists, grep for the call before building on it.
- **Why:** three copies of "draw a tile" drift silently because each still draws *something*.
  One resolver makes "what the editor shows", "what Play shows" and "what a run shows" the
  same question, and a `SelfTest` can pin every branch.

### Two builders for one map drift: real runs had no parallax, and the foreground drew behind the fighters (v0.10.6, realm tile sets)
- **Symptom:** the editor Playtest and the combat arena built a map with separate, nearly
  identical code. Only the Playtest's had a parallax layer class, so in a real run every far
  layer sat rigidly behind the battlefield at its authored cells. In both, all map layers were
  parented under the world node while characters were added elsewhere, so a Closeview layer —
  documented as the foreground you hide behind — drew *behind* the player.
- **Rule:** anything that plays a map builds it from the shared parts in
  `Scripts/MapCreation/Runtime/` (`MapVisualBuilder`, `MapParallaxLayer`, `MapCollision`,
  `MapHazardFactory`). Closeview layers are lifted over actors with `CloseviewZIndex`; parallax
  layers read the viewport's current camera each frame instead of holding one, so a body swap
  needs no rebinding. A fix made in a builder's private copy is a bug waiting in the other.
- **Why:** "the Play button looked right" was the only test either path ever got, and it only
  exercised one of them. Draw order that depends on which node happens to be added later is
  not a layer order.

### The arena's backdrop rect is the legacy arena's size, not the map's (v0.10.6, realm tile sets)
- **Symptom:** `Arena.tscn`'s `Background` ColorRect spans x −400…2400, y −400…1000. An
  authored map takes the canvas colour from it, but a map wider than ~37 cells or taller than
  ~15 ran past the rect: beyond it the screen showed the engine's clear colour.
- **Rule:** when a scene node is reused as an authored map's canvas, size it from the map
  (`GameManager.TryBuildSelectedMap` now stretches it over the battlefield plus a margin), the
  same way camera limits are overwritten from the map rather than trusted from the scene.
- **Why:** scene-authored extents are defaults for the scene's own content. Every one of them
  — camera limits (v0.6.17), now the backdrop — has to be re-derived when a map replaces that
  content, and a small test map never shows the ones that were missed.

### Touching hazard tiles each tick a body; a hazard painted as an area must be one hazard (v0.10.6, realm tile sets)
- **Symptom:** every hazard tile became its own `Hazard` Area2D with its own per-body timer. A
  pool painted from 1×1 lava tiles would tick a fighter once per tile they overlapped — double
  damage for standing across a grid line, with no visible reason.
- **Rule:** a hazard kind that is painted as a contiguous area declares
  `Props["mergeAdjacent"] = "true"`; `MapHazardFactory.Plan` fuses touching tiles of that kind
  into one hazard with many shapes. Hazards also name their runtime scene in `Props["scene"]` —
  the builders no longer `switch` on tile ids, so a new hazard is a registry entry plus a scene.
- **Why:** the grid is an authoring unit, not a gameplay unit (GDD §2.4). Anything whose effect
  depends on where the cell boundaries fall is leaking the grid into combat.

### A prop sprite's canvas and its footprint must agree — pin the canvas, or the editor and the game place it differently (v0.10.6, realm tile sets)
- **Symptom:** the editor trims a prop to its used rect, aspect-fits that into the footprint
  and anchors it bottom-centre; the Playtest and arena fitted the *whole texture* instead. Any
  sprite with transparent padding therefore sat smaller and higher in play than in the editor
  (a tower floating above its floor), and a platform whose paint stopped short of its canvas
  top left the player hovering above it.
- **Rule:** play now uses the same used-rect fit as the editor (`MapVisualBuilder`). Painted
  realm sprites go further: the canvas *is* the footprint (`footprint × 64 px` since v0.12.23, when a footprint began to count 1 m cells; `× 128 px` on the old 2 m cell) with the four
  corner pixels at alpha 1/255 so the used rect is the whole canvas, and platforms put their
  walking line on the top row. `TileSetAudit` fails a painted sprite whose canvas is not its
  footprint's shape, and `save_sprite(walk_top=…)` refuses a platform painted too low.
- **Why:** "fit whatever bounds the art happens to have" makes placement a property of the
  export, not of the design. A pinned canvas makes what you paint in footprint coordinates
  exactly what appears, in every view, and lets multi-cell pieces register against each other.

### Far layers: anchored at the spawn, not the opening camera; they sink as you climb; never mirror a loop (v0.10.6, realm maps)
- **Symptom:** first previews of the realm maps showed (a) sky pieces a couple of rows away
  from where they were authored on the very first frame, (b) a dark band under the horizon and
  under the dunes once the camera rose, (c) "butterfly" twins in every looping range, (d) a
  hairline seam every 16 cells in one looping range.
- **Rule:** the layer offset is `(camera − anchor) × (1 − parallax)` and the anchor is the
  **spawn marker point** — the opening camera is clamped inside the map, so the two differ and
  a far layer is displaced from frame one. Compose far layers in start-screen rows
  (`mapkit.Layer.srow` / `pin` / `seen_from`). A far layer moves *down* the screen by
  `parallaxY ×` the camera's climb, so land-like far sprites carry flat colour to the bottom of
  their canvas. A looping layer takes one sprite per 16-cell period — never a sprite beside its
  own flip. Anything that shifts a tiling sprite's paint (a print's off-register nudge) must
  wrap around in x, not leave a bare strip. Keep the spawn ≥ 9 cells from the left edge when a
  screen-pinned layer needs its left side (authored columns cannot be negative).
- **Why:** parallax is authored in a space that is not the screen and not the map. Until the
  arithmetic lives in one helper, every far layer is placed by trial and error — and far
  layers also obey one-tile-per-cell, so at parallax *p* a tile *W* wide uses *W/p* cells of
  travel and only two or three silhouettes fit per layer.

### There is no kill plane: an authored map must be sealed (v0.10.6, realm maps)
- **Symptom (found by reading, before it shipped):** nothing ends a fall. A character that
  leaves the bottom of an authored battlefield, or walks off its side above the wall, falls or
  runs forever outside the camera limits.
- **Rule:** every battlefield has solid floor edge to edge, solid walls to the top row on both
  sides, and solid rock under any pool of a fill hazard (lava is a hazard, not ground). The map
  kit cannot check this; the map author must.
- **Why:** the legacy arena was a closed box, so the question never arose. Open maps make it a
  content rule until the game has an out-of-bounds rule of its own.

### Farview collision is a fixed-world SoftVolume opt-in, not a parallax gate (v0.6.17, Map Playtest bug fix)
- **Symptom:** the Farview Collision checkbox was disabled for every parallax other than 1.0,
  yet Farview SoftVolumes ignored it and always built colliders. At the same time their art was
  deliberately excluded from loop copies, making sparse cloud layers appear missing.
- **Rule:** on a non-looping Farview, Collision is available at every parallax and controls only
  the one fixed-world SoftVolume collider at each authored tile. Looping Farviews are decorative:
  they repeat all artwork but build no physics. Keep this policy in the layer panel, playtest
  builder, and GDD together. New looping layers use a 16-cell strip; old 64-cell loops retain
  their authored width and may intentionally have wide gaps.
- **Why:** a collider must never move with a camera transform, but authors still need an explicit
  deterministic choice. Separating the one real collider from repeated visuals makes the choice
  clear and keeps a looping sky from silently creating duplicate collision.

### Map playtest must overwrite character-scene camera limits from its Battlefield bounds (v0.6.17, Map Playtest bug fix)
- **Symptom:** Pomegraknight's reusable scene carried the prototype Arena camera limits
  (`right = 2000`, `bottom = 720`). Once Map Creation cells grew to 64 px, a 64×36 map was
  4096×2304 px, but its camera still stopped at the old arena edge and could not reach lower
  authored tiles.
- **Rule:** after instantiating the playtest character, set `Camera2D.LimitLeft/Top/Right/Bottom`
  from the Battlefield rectangle (`0, 0, gridW × MapGrid.PixelsPerCell, gridH ×
  MapGrid.PixelsPerCell`). Do this in the map orchestrator; do not alter the reusable character
  scene's Arena-specific defaults. Add no arbitrary camera margin unless the map contract names one.
- **Why:** a character scene is reused by the fixed Arena and custom maps, whose extents differ.
  Scene-authored camera limits are therefore defaults, not map ownership; the runtime map must
  supply its own bounds to keep the camera frame inside the current authored battlefield.

### Runtime parallax follows the active camera center, anchored at the authored spawn (v0.6.17, Map Playtest bug fix)
- **Symptom:** farview tiles were offset from the player body's position. Camera smoothing and
  shake therefore made their apparent motion disagree with the camera, and all farview art was
  shifted from its authored coordinates when the playtest began away from world origin.
- **Rule:** read `Camera2D.GetScreenCenterPosition()` for parallax, never a character body's
  `GlobalPosition`. Store an explicit world anchor (the playtest character spawn) and use
  `tileVisual = authoredTile + (cameraCenter - anchor) × (1 - parallax)`; use the corresponding
  anchored parallax-space value when selecting loop copies.
- **Why:** the camera is the rendered view transform; a player body is only one possible target
  and can diverge from it. Anchoring makes `cameraCenter == anchor` render every tile at its saved
  absolute position, while still allowing intentional parallax afterwards.

### Atlas source regions must survive fill-footprint drawing, and generated air must become alpha (v0.6.16)
- **Symptom:** placing `Beach Sand` in the map creator did not use the new layered hill art.
  The registry still pointed at the old atlas, `HillAutotile` had no renderer dispatch, the
  generated source cells still carried opaque magenta, and—most critically—even the existing
  atlas lookup's selected `SourceRect` was discarded because `DrawTileQuad` replaced it with
  the whole texture whenever `SpriteFillFootprint` was true.
- **Rule:** `SpriteFillFootprint` controls only the destination rectangle; always draw the
  `SpriteTexture.SourceRect`. Select classifier families through tile data
  (`Props["autotileKind"]`), not a content-id switch. Chroma-key generated open air to RGBA
  before atlas composition, and require all 13 equal-size sources (including Layer-1 Peak)
  before wiring the atlas into a palette tile.
- **Why:** an atlas is useful only if the renderer preserves its selected cell, and an opaque
  key color is not transparency. Keeping classifier choice in `TileDef` also lets later hill
  materials reuse the renderer without another hard-coded branch.

### Ground autotiling is a side-view 2-state (interior/top-edge) lookup, not a 16-tile bitmask blob set (v0.6.9, best-effort — needs visual confirmation in Godot)
- **Context:** `Docs/Art/BeachTileSet.md`'s `terrain_beach_atlas.png` backs `ground.sand`/
  `ground.grass` (`AutotileGroup = "terrain.beach_sand"`/`"terrain.coastal_grass"`). The atlas
  is a hand-arranged grid, not a formulaic Wang/blob set, and the doc explicitly left the
  atlas-coordinate mapping undefined. This dev environment has no Godot/dotnet toolchain, so the
  mapping below was authored by reading the atlas image, not by opening it in the engine.
- **Rule:** `Scripts/MapCreation/Data/AutotileAtlas.cs` counts the atlas as a 7-col × 6-row grid
  (sand block = row 0, grass block = row 3) and exposes exactly two cells per terrain: `col 0`
  = interior/full (every orthogonal neighbor same `AutotileGroup`), `col 1` = top-edge cap (north
  neighbor NOT same-group). `GridView.NeighborSharesGroup`/`DrawLayerTiles` pick between them by
  testing only the north neighbor via the layer's `LayerOccupancy` — left/right/bottom edges fall
  back to the interior cell rather than guessing at a specific corner region.
- **Why so coarse:** Fableland is a 2.5D SIDE-VIEW arena fighter, so "is there open air above
  this cell" is the visually dominant case, unlike a top-down game's full 8-neighbor blob set.
  Coordinates are computed from `AutotileAtlas.Cols`/`Rows`, not hand-typed pixel rects, so if the
  real grid count turns out to be wrong once someone opens the atlas in Godot, it's a one-constant
  fix here, not a re-type of every region.
- **Do NOT extend this into a full bitmask autotiler inside `GridView`** without revisiting GDD
  §2.5's decision log first — the recorded plan is a real Godot `TileSet` Terrain resource as the
  RUNTIME render path precisely so nobody hand-rolls bitmask autotiling; this GridView lookup is a
  deliberate, disclosed, editor-only exception for authoring-time visual feedback only.
- **v0.6.13 update:** the decision log above WAS revisited to add a second such exception —
  `Scripts/MapCreation/Data/HillAutotile.cs`, a 4-layer × 4-position classifier for built-up sand
  hills (`Docs/Art/BeachTileSet.md`'s "Sand hill layered autotile" section has the full rule set
  and generation prompts). It's the same kind of disclosed, editor-only, non-Wang/blob exception as
  this one — not yet wired into `GridView` or `TileRegistry` pending the reference atlas existing.

### Map sprites need alpha-bound bottom anchoring, not full-canvas stretching (v0.6.7)
- **Symptom:** exported props with transparent padding appear to float above the ground and
  change proportions when the editor stretches the whole PNG canvas into a tile footprint.
- **Rule:** for non-terrain map sprites, derive the visible alpha bounds once, aspect-fit that
  region, and anchor it bottom-center inside the footprint. Only seamless terrain textures use
  fill-footprint rendering.
- **Why:** an image canvas is an export container, not a physical placement contract; collision
  and visual grounding must come from the tile footprint/effect-area data.
