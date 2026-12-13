---
name: fableland-liquids-shaders
description: "Fableland caveats on liquids and shaders: LiquidWorld particles, pools, basins and sources (the Lava Dragon's pour), WaterFx, canvas_item and screen-reading shaders, shader compile checks, the VOID look, ViewportTexture readback. Use before changing a liquid, a basin, a source or any shader, or when a liquid leaks, a pool will not form or a shader draws wrong."
---

# Liquids and shaders: Fableland caveats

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

### A drawn outline that is a hitbox must not move — a caveat (v0.22.7, the `tsunami` agent of the `game-start` session: `WaterFx`'s `surge`)

- **A drawn outline that is a hitbox must not move.** The wave's water flows by sampling
  displaced copies for colour only; the alpha is the undisplaced sample's, so what is drawn is what is hit. And a
  float texture is not filterable on every GPU: sample it with `texelFetch` and mix by hand.

### What stands in a floor that floods — a caveat (v0.22.6, the `yard` agent of the `game-start` session; `Docs/Liquids.gdd` §4.2, the Hollow Yard)

- **`fableland-liquids-shaders` / `fableland-maps`: what stands in a floor that floods is an object's body, never
  ground cells.** Symptom: on the Hollow Yard the spill humped over a block under the tree and piled up behind it, and
  with the lower floor at its cap the block stood dry in the pool ("地上似乎有什么东西会挡住岩浆的流动"). It was the tree's
  root mound, two ground cells a metre high in a pool 0.6 m deep. Rule: a thing a liquid must be HELD by (a bank, a
  bed, a wall) is ground cells; a thing that only stands in it (a tree's foot, a plinth) is an object with its own
  collider, and the pool is drawn before it. Why: a liquid's terrain is the ground cells alone
  (`MapLiquids.TerrainOf`), and a floor seen from the side has depth: lava runs round a tree. v0.17.30's
  `LiquidWorld.Climbs` had treated the symptom (the spill climbs a one-cell step); the cause was the map's.

### The open sea — four caveats (v0.21.1, the `dynamic-water` session: a beach that goes down into its sea)

> The map side of these is in `fableland-maps` (`references/runtime-and-visuals.md`, v0.21.1).

- **A node whose picture is only its effect's input must show nothing when its material is swapped.** Found by
  reading, before any zone-6 run: `MapVisualBuilder.Restyle` (the VOID) puts one material on every `Sprite2D` and
  `Polygon2D` of a map. The sea's sheet is a polygon of the strand's SAND strip in front of the fighters, so a
  zone-6 beach would have laid a slab of drained sand over its swimmers. Rule: such a node carries `SelfModulate`
  alpha 0 and its own effect takes the tint's colour only (`COLOR = vec4(col * tint_in.rgb, alpha)`); whatever
  replaces the material then multiplies the picture by nothing. Looked at with `MapScreenshot -- --drain`. The
  liquid passes get there another way (their texture is one clear pixel) — which is also why a map's still water is
  not drawn at all under a whole-map look.

- **One sea across two polygons is one shader, one strip and one rule for the UV.** The sheet over the sunken sand is
  a duplicate of the strand's material with one flag (`over`), the same texture, and each point's UV is its own place
  plus the strip's (`point + (X0 + Shift)·cell`). The strokes are computed from metres along the beach and under the
  walking line, so they are the same on both sides of the sand's line. A second shader, or a UV that starts at the
  sheet's own corner, draws a seam along the sand.
- **A sheet in front of the fighters hides by its strokes, not evenly.** The pale strokes hide most (`sea_hide`), the
  gaps between them least, and the sheet thins to nothing over 0.14 m at the sea's level: a swimmer reads through
  it, and the pool's own moving surface line (a few px of wave and rings) never shows a gap over the sheet's
  straight top.
- **A body that is not drawn is a uniform, not a second look.** `veil` in the shared surface scales how much of a
  pool's body is drawn; at 0 what is never seen through stays (the surface line, plates, the net of light, bubbles,
  glints). The pool, its watch on the physics and its rings are untouched: only `StillLiquid.Open` knows.

### The strand: painted foam on a computed edge — three caveats (v0.21.0, the `dynamic-water` session)

- **Lay a painted strip along a computed line by where its paint lies in its picture.** Symptom: the foam floated a
  metre up the sand from the water's edge. The foam strip's paint is in the top quarter of its 2 m canvas (its base a
  quarter down), and it was mapped as if centred. Rule: measure the strip (rows with paint, the base row) and map
  that base to the line; mask the texture rows outside the paint, or a repeating sampler lays a second copy.
- **A wave's phase along the shore must change slowly.** With strong noise in the phase one stretch of beach was
  running up while its neighbour ran back, and the edge drew sharp triangles. A fifth of a cycle over twenty metres
  reads as one wave arriving a little later along the beach.
- **A face's effect draws in metres from the strip's size (`tex_m`), not from the sprite's.** A stretch is a region
  of a repeating strip, so UV runs along the STRIP: `UV * tex_m` is metres along the map and under the walking
  line, and the picture is one sheet whatever stretches it is drawn in.

### The generated sea and the shared liquid surface — eight caveats (v0.20.1, the `dynamic-water` session)

- **A local named like a uniform does not compile, and adding a uniform is an edit like any other.** Symptom: all six
  Vanilla Kingdom maps were captured with the sea shader dead (`SHADER ERROR: Redefinition of 'path'`): the last
  thing added was a setting called `path`, and `fragment()` already had a `vec3 path`. The look had been judged in a
  harness before those settings were added. Rule: after ANY edit to a shader's text, run what compiles it: the content
  check (`WaterFx.SelfTest`), the lab check (`LiquidSurface.SelfTest`) or the harness. Why: a shader that fails draws
  the plain sprite and fails nothing else (v0.11.3's caveat); only the compile test says so.
- **Work a shader's look out from a text file, outside the build.** A `SceneTree` script outside the project that
  loads the shader's text from a path, shows it on the real plate at the game's framing and saves a few frames under
  `--fixed-fps 60` turns a look around in 15 s; a C# string costs a build each time. Move the text into C# when it is
  settled. Size the picture by `root.get_visible_rect().size`, never `root.size`: under the project's stretch the
  second is the window's pixels, and the first try drew the plate 1.67 times too big (v0.17.30's caveat again).
- **A painted look is quantised by the stroke, not by the pixel.** Symptom: posterised value noise gave smooth
  lava-lamp blobs, nothing like the plate's gouache. Rule: lay brush strokes as cells (rows of lenses that lock
  together), give each stroke ONE tone, and ask every slow field (the big light and dark reaches, the sun's column) at
  the stroke's middle, not at the pixel, so no boundary cuts a stroke; warp the lookup for wandering rows and ragged
  edges. Rows thinner than a pixel melt into their mean (`fwidth`), or the horizon shimmers.
- **A pool in a quarter-size picture cannot move; hand pools to the shader as boxes.** Until v0.20 a pool was a block
  drawn into the particles' picture: blurred walls, a surface 11 px over its level, no waves. Now each pass gets the
  liquid's pools as numbers (`uniform float pools[48]`: walls, level, bed) and its rings (`ripples[32]`). A `float[]`
  from C# sets such a uniform; send it only when it changes (each call allocates), the clock every frame.
- **One look key used for two things breaks the second liquid.** `edgeColor` is a stream's rim and was also the
  colour of a pool's streaks. For lava both are its red; for water the rim is pale foam, so every pool's depth turned
  grey. Rule: when a second identity reuses a file's keys, look at each key's every use; here a clear liquid's
  streaks take its body colour.
- **"Spill only while the next basin has room" stops a fall the moment its pool is full.** A tank that runs over
  into a full pool must go on running. Rule (Liquids.gdd §5.2): a basin spills toward its `spill` basin whatever
  that one holds; what the full one cannot take goes on by its own rule. The Hollow Yard measures the same
  (LiquidCheck): its channels are under a cover, which takes the overflow first.
- **A pool a map starts wet needs its own floor under the drain.** The drain empties every pool while nothing pours:
  a lab's lava and acid pools would be gone in seconds. `fill` sets the start and `Basin.Hold` keeps it.
- **A status's cap can be out of reach of its only source.** Acid gives 2 Toxic stacks every 0.25 s (8 a second);
  over 10 stacks, a tenth of the stack rounded up leaves every 0.2 s (10 a second). In the pool alone the stack hovers
  near 10 to 12 and never sees 16. Rule: work out where gain meets loss before writing "it reaches the cap" in a
  check or a document; the lab check measures the cap under the stream and the pool together.

### Liquids — six caveats (v0.17.30, the `liquids` session: the Hollow Yard's lava as particles and pools)

> Part of a mixed section: the rest of its caveats are in `fableland-dev-tooling`, `fableland-godot-csharp`, `fableland-maps`.

- **A particle carries a fixed amount of liquid; a source's flow sets how many it sends.** Symptom: the first cut gave
  every source 60 particles a second and divided the flow among them, so a stream a tenth as thick had as many
  particles as a full one and burned a body just as hard ("in proportion to the particles on it" meant nothing).
  Rule: a liquid's `sim.particleAreaM2` is what one particle holds; a source sends `flow / particleAreaM2` a second, a
  spill the same. Why: everything that counts particles (a body's share of a stream, the cap, the look's density)
  stands for volume only if every particle is the same amount.
- **A particle liquid's rest spacing comes from the particle's area, not from the neighbour radius.** Symptom: the
  dragon's stream sprayed into a band 5.5 m wide, and a fighter under a full stream burned at 28 stacks a second instead
  of 120. Neighbours pushed apart below half the neighbour radius (0.35 m), but a stream of 60 particles a second
  falling at 15 m/s spaces them 0.25 m apart, so the column was always "crowded", and every push became speed (the step
  takes a particle's speed from how far it moved). Rule: particles rest √`particleAreaM2` apart (0.22 m for lava): a
  falling stream is sparser than that and cohesion holds it as a column; `LiquidNumbers` refuses an area whose spacing
  is not well inside the neighbour radius. Why: in a position-based step, a too-wide rest distance pumps energy in
  every tick.
- **A spill running along a floor climbs a step one cell high; a particle set on a step or out of the ground is not
  launched.** Symptom: the haunted tree's root mound (one cell high on the Hollow Yard's dais) dammed the spill: 260
  particles piled behind it, none reached the west channel, and the particle cap bit (11 m² went straight to a pool).
  Rule: `LiquidWorld.Climbs` sets a running particle on top of a one-cell wall in its way, and a particle the terrain
  lifts keeps no upward speed from the lift. A particle at rest outside every pool goes to the nearest basin on its way
  (a spill's, ahead of it), never back to the basin that spilled it. Why: a true dam would flood the whole east half to
  h 1 before topping the mound, against the owner's sequence and cap; the push of the lava behind carries it over a
  low step. And the speed is taken from the move, so a one-tick lift of 64 px would otherwise fire it up at the speed
  clamp.

### Cleopastar's round 3 — two caveats (v0.15.15, the `cleo` session, landed; the owner's review answers)
- **A delayed effect needs only what it shows of the past.** The Duat's stripes show a view's edge
  0.1–2.1 s back, so keep the four edge lines of each past frame (a 21-row ring texture, read back at
  10 Hz), not 21 frames. 21 frames of a 346 × 194 view would be ~5.6 MB of GPU memory and 21 viewports;
  the edges are 90 KB and one readback.
- **A `ViewportTexture` read back with `GetImage()` is the last rendered frame, after a GPU sync.**
  Keep it small (render the view at its drawn size) and infrequent (10 Hz here).

### A shader that samples `TEXTURE` and writes `COLOR` drops the sprite's modulate — carry the vertex colour in a varying (v0.13.2, vk-kit, live water)
- **Symptom:** a map layer's tint and opacity reach its sprites as their modulate. A
  `canvas_item` shader that reads `TEXTURE` at a UV of its own and assigns `COLOR` (the sea's
  drift, a reflection's ripple) draws the piece at full strength, whatever its layer says.
- **Rule:** keep the vertex colour in a varying and multiply it in:
  `varying vec4 tint_in; void vertex() { tint_in = COLOR; }`, then
  `COLOR = texture(TEXTURE, uv) * tint_in;`. Every kind in `WaterFx.cs` does.
- **Why:** in `fragment()`, `COLOR` arrives already holding texture × modulate. A fresh sample
  written over it throws the modulate away.

### A screen-reading shader mirrors only what was drawn before it — put its layer between what it shows and what it must not (v0.13.2, vk-kit, live water)
- **Symptom (designed around):** the near water's `mirror` (`hint_screen_texture`) reflects the
  screen above its line. A layer drawn after it is missing from the reflection; one drawn
  before it is mirrored, so foam or a foreground leaf drawn earlier would show in the water.
- **Rule:** the mirror's map layer comes after the structure it reflects and before what it
  must not show. `harbour_town.json` draws the Quay layers, then Near Water, then Foam and
  Foreground.
- **Why:** Godot copies the screen once, when the first item that reads it draws; nothing
  drawn later is in that copy.

### A shader that does not compile fails no node count — and the headless renderer does parse shaders (v0.11.3, VOID treatment; found by a mutation that survived)
- **Symptom:** the zone-6 walk asserted that the backdrop and every piece of map art carry
  the VOID material and nothing else does. With the shader's body replaced by nonsense the
  run check stayed green, 1327 of 1327. The log had `ERROR: Shader compilation failed.` (from
  `servers/rendering/dummy/storage/material_storage.cpp`) six times; no exit code reads a log.
- **Rule:** "which nodes carry the material" and "the material draws" are two facts — check
  both. The headless (dummy) renderer runs the shader compiler, and a shader that fails
  declares no uniforms, so `Shader.GetShaderUniformList()` is a compile test a headless check
  can run: `VoidTreatment.ShaderCompiles()`. Give a code-built shader at least one uniform for
  that reason. How it *looks* still needs a real window: a GDScript `SceneTree` script outside
  the project, `open -g -n -W -a Godot_mono.app --env HOME=<scratch> --env
  FABLELAND_SAVE_DIR=<scratch> --args --path "$PWD" -s /abs/script.gd`, starting a run and
  calling `RunState.BeginAdventure` (C# autoload methods are callable from GDScript by their
  C# names). Have the script refuse to run unless `OS.get_user_data_dir()` is under the
  scratch folder.
- **Why:** I assumed a headless run could not see a shader at all and wrote that into the QA
  doc; the mutation's log said otherwise. v0.10.11's rule again — a mutation that survives
  is information — and v0.11.0's: a claim is one a run printed.

### A tint cannot drain, and the arena's backdrop colour and world tint already have an owner (v0.11.3, VOID treatment; designed around)
- **Hazard (avoided):** the obvious way to restyle a whole map is `World.Modulate` plus a new
  `Background.Color`. `Modulate` only multiplies: it darkens and tints, it cannot take colour
  out. And both properties belong to `ArenaEnvironmentController`, which lerps them during a
  storm and afterwards restores the values it captured in its own `_Ready` — which runs
  *before* `GameManager._Ready` builds the map (children are ready first), so its "normal"
  backdrop is the legacy scene's colour, not the authored map's canvas.
- **Rule:** a whole-map look is a shared material on the art, put on by
  `MapVisualBuilder.Restyle` (it skips hazard art — group `HazardArtGroup`, added before a
  looping layer duplicates the node) and on the backdrop rect; `VoidTreatment` is the one
  user. Read `COLOR` in the shader, never re-sample `TEXTURE`: region rects, the
  filter-clip flag, flips and layer tints are already in it.
- **Latent, not fixed here:** if a tsunami is ever wired to an authored map in the arena (no
  shipped map has a trigger, and `CombatMapRuntime` wires none), the storm will "restore"
  the backdrop to the legacy colour. Capture the normal presentation after the map is built.
