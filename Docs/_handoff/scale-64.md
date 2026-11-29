# scale-64 — hand-off

Session `scale-64`, branch `claude/scale-64px-1m-grid-fdcc93`, cut from `127f3b0` (v0.12.22).
The job: the game moves from 32 px per metre on a 2 m map grid to **64 px per metre on a
1 m grid**, playing the same in metres and seconds. Unversioned commits; the integrator lands
them and owns `VERSION`, `GameVersion.cs`, the HUD label, `KNOWLEDGE.md`, `Migration.md`,
`HANDOFF.md`, `CLAUDE.md` (and `AGENTS.md`, its twin) — their new text is in §7.

## 1. Where it stands (2026-11-29)

**Done.** The game is on 64 px/m and the 1 m grid, playable as a whole, and proven two ways:

- **Ten check suites, all exit 0** (this machine, under a scratch `HOME`):

  | suite | before (`127f3b0`) | now | why it differs |
  |---|---|---|---|
  | content | 1172 | 1173 | + the grid-upgrade self-test (which also compares the game's upgrade with the tool's, on a fixture) |
  | boss | 297 | 297 | |
  | run | 2039 | 2039 | |
  | realm | 36 | 36 | |
  | flow | 88 | 88 | |
  | recruit-and-shelter | 418 | 418 | |
  | feedback | 251 | 251 | |
  | VFX | 1298 | 1301 | + 3 for the effects' world scale |
  | zone 6 | 115 | 115 | |
  | audio | 1108 | 1108 | |

  No expectation in metres was changed. The checks' own stages were laid out in typed
  pixels; those numbers now read `3000f * Dp` (one design pixel, 1/32 m), so each scenario
  is the same scenario in metres.
- **Before/after captures from the real renderer, 1152 × 648, compared pixel by pixel:**
  all **180 map pictures** (46 maps, four camera positions, parallax) are identical; the
  PumpKing boss fight and the arena differ by 0.1 % (drifting particles); the shelter by
  0.5–0.8 % (text smoothing: its labels are drawn at twice the font size and seen at half).
  The effects gallery's sheets are unchanged, and its staged fights — Pomegraknight against
  crabs on three maps — match within 0.5 % on the quiet frames (standing, the tornado, the
  seeds, a landing) and within a few per cent where a flash or a burst is mid-air.
  Four pairs are in `Docs/_handoff/scale-64/` and were sent to the owner. The offline
  preview (`Tools/render_map_preview.py`) is pixel-identical on four maps as well.

**"Sharper" — said plainly.** The picture is the same, not sharper, at any window size:
Godot's `canvas_items` stretch already drew at the window's resolution, so art drawn at
64 px/m was already shown at full detail on a large window. What changed is where that art
sits — 1:1 on the world's own pixel grid instead of behind a 0.5 scale — and that every
position, collision shape and tile is on a grid twice as fine.

## 2. What changed (the paragraph for `Migration.md` §0)

**The world is 64 px per metre on a 1 m grid (the owner's house rule for all nine worlds,
2026-11-28).** `Units.PixelsPerMeter` is 64; the world camera rests at `Units.ViewZoom`
(0.5), so one screen is still 36 m × 20.25 m and the HUD and menus keep their size.
Three kinds of pixel number exist now: metres (`Units.Px`), design pixels for the eye
(`Units.ViewPx`: a stroke, a shake, a label), and plain HUD numbers. A map cell is 1 m
(`MapGrid`): map format 3, with `MapGridUpgrade` bringing a format 1/2 document over as it
loads — each 2 m cell becomes 2 × 2 cells; ground, fills and rule zones split into four
tiles, every other tile keeps one anchor at twice the coordinates. Tile footprints doubled
(markers are 2 × 2, the box of a body); ground atlases painted on the 2 m cell keep their
look through `autotileSpan` 2 (a map cell draws a quarter of an atlas cell; four that make
a whole are drawn as one piece). Rule zones place on the lattice of their spawn table, so
the cloud zones deal the clouds they always dealt. Typed pixel numbers in world code became
metres; labels and the drawn Māra figure are laid out in design pixels and scaled; the
effects layer is drawn in design pixels and meets the world in one place
(`VfxDirector.WorldScale`). The map editor opens at the game's view and its grid limits
doubled. `user://` is shared by every checkout, so this build saves maps to
`user://maps_1m` and painted effect areas to `user://tile_effects_1m.json`, and only reads
the older `user://maps` and `user://tile_effects.json`. `Tools/scale64/` holds the
conversion as tools (maps, sidecars, scenes, typed numbers) with the recipe for landing a
branch cut before the change. `Scenes/Dev/SceneShots.tscn` captures any scene at given
physics ticks.

Commits, oldest first: `4c89a00` the code; `b7ec0bc` the mechanical data conversion and
nothing else (46 maps, 181 sidecars, 51 scenes, the fixture pair); `a2fb898` typed numbers
and the content check; `6c509cc` the boss check; `cfb20d5` flow, zone 6, realm; `f09c720`
feedback, run-walk; `dd6df67` the effects' scale; `830e6c8` the editor and the user-map
store; `2a0561e` the docs and the landing recipe; then this file. 101 `.cs` files changed.

## 3. Decisions (put to the owner 2026-11-28; no objection)

1. 64 px per metre everywhere; nothing changes in metres or seconds.
2. A map cell is 1 m on every layer. Each old cell became 2 × 2. New maps may use 1 m steps
   for ground and ledges too. (Ground art for a 1 m step does not exist yet — §6.)
3. Same view: the camera rests at zoom 0.5; the HUD and menus are untouched.
4. Art drawn at 64 px/m is shown 1:1; art drawn at 32 px/m is enlarged 2× until repainted (§5).
5. **Open, not answered by the owner, left as they were:** the light edge on every walkable
   top; "nothing hangs down into the fighting space".
- User maps are upgraded when opened; nothing on disk changes until one is saved, and then
  the copy goes to `user://maps_1m`. Saves hold no positions and needed nothing.
  Tried on a copy of the owner's `user://`: 15 maps and 6 painted effect areas carry over;
  the 4 files there that were not maps before (`111.json`, `Test1.json`, `test.json`,
  `_index.json`) are still not maps; one map still names a tile that no longer exists
  (`deco.bm_sun` in `wulin_bamboo_sea_bm.json`, as before the change).

## 4. Landing a branch cut before this one

The recipe is `Tools/scale64/README.md` §2. In one line: merge, take THEIR version of any
conflicting map / sidecar / scene, then
`/opt/homebrew/bin/python3 Tools/scale64/scale64.py incoming 127f3b0 <branch>`; code is
read by hand. What each sibling brings (as their branches stood on 2026-11-29):

- **vk-foes** — 2 scenes, 5 `.cs`, 2 `.py`. Take its foe scenes and run
  `Tools/foe_art/build_foes.py --scenes` (it reads `Units.PixelsPerMeter`; the line's shape
  in `Units.cs` is kept for its regex). `BossCrab.cs` there keeps `ContactKnockback = 380f`
  → `Units.Px(11.875f)`. Its `BossCrab.cs`, `SeagullFoe.cs`, `PoopProjectile.cs` and
  `Hazard.cs` edits will meet the lines converted here; both sides' intent survives (its
  logic, these units).
- **beach-art** — 4 `.cs`, 9 `.py`, no maps or sidecars yet. Its `RealmTiles.Backdrop` takes
  METRES and divides by `MapGrid.MetersPerCell`: it needs nothing. It edits
  `TileRegistry.cs`, `RealmTiles.cs` and `TileManifestLoader.cs`, which changed here too
  (footprints, `autotileSpan`, the `Slope` helper's `rise`): keep both. Sidecars its tools
  write go through `Tools/realm_art/common.py` `write_manifest`, which now takes modules
  (2 m) and writes 1 m cells — a tool of its own that writes a sidecar by hand must call
  `metre_grid.upgrade_sidecar`, or count 1 m cells and write `"cellMeters": 1`.
- **mugshots**, **rika** — nothing in units.

## 5. Art that is now enlarged (waiting for a repaint)

Measured, not guessed (texture pixels per world pixel):

- **Tile kits: none.** All 181 kinds with sidecars and the beach props without them are at
  64 px per metre or finer (the nine kits were always painted at 128 px per 2 m cell).
  One exception by design: `deco.vk_sky`, the beach's far sky strip, is 32 px/m.
- **Enlarged 2× (drawn at 32 px/m):** the seagull, its poop, the boss crab's old sprite,
  the destroy objective, the pomegranate seed, the wonder-core pickup, the soft volume's
  placeholder tree (legacy arena only), the legacy `Player` / `Demo` scenes; the protect
  core is enlarged 5× and the legacy arena's platforms are a stretched placeholder.
- **Effects' generated textures** (16 of them, 64 px or under) are design-pixel art: 2×.
- **Finer than shown (nothing to do):** the fighters (scale 0.5–0.56; Pixolotl 0.21), the
  zone-6 bosses (0.625), the crab (0.56).
- Drawn by code, so any size: the shelter, Māra's figure, the Styx tide, range rings.

## 6. Not done, and what to know

- **Ground on a 1 m step with the existing atlases.** They were painted for a 2 m cell
  (`autotileSpan` 2). Terrain on the 2 m lattice — every shipped map — draws exactly as
  before. Terrain off it (a 1 m step) draws, with its cap and flanks measured from its own
  edges, but a seam can show where an edge meets the fill, and a ledge 1 m thick shows the
  top half of the cap only. A ground atlas painted for the 1 m grid (span 1: one 64 px
  atlas cell per map cell) removes that; it is art work.
- **The map kit composes on the 2 m plan** (`Tools/realm_maps/mapkit.py`): every build
  script's numbers are plan cells and the kit writes the 1 m grid. It regenerates all 41 of
  its maps byte for byte. A map that needs 1 m steps is not expressible on the plan; the
  kit needs a `plan=1` mode when the first one is wanted.
- **`Tools/foe_art/build_foes.py`** was left alone (it is vk-foes's, and it rewrote itself
  to read the unit): on this branch it would write a 32 px/m scene. Land vk-foes's version.
- **The map browser and the editor were opened once, not driven.** In a real window, on a
  scratch copy of the owner's `user://`: the browser lists the built-in maps and the
  owner's older copies with their thumbnails (`scale-64/after-map-browser.png`); the editor
  opens at 50 % with "Cell = 64 px = 1 m" (`scale-64/after-map-editor.png`). Painting,
  the effect painter's larger grids, saving into `user://maps_1m` and the playtest were
  not exercised by hand — code and self-tests only. (Headless, the browser prints
  `Parameter "t" is null` per thumbnail: the dummy renderer has no viewport texture; it is
  not from this change.)
- **A 2× window was not captured.** The claim in §1 ("the same, not sharper") rests on the
  identical 1× captures and on how the stretch mode works, not on a second capture set.
- **Old builds and this build side by side:** by design neither reads the other's saved
  maps after the first save here. A map edited in an older build after that is not seen
  here (this build's copy stands in for it by id).

## 7. Text for the files the integrator owns

### `CLAUDE.md` and `AGENTS.md` — Conventions, the Units line

> - **Units:** 64 px/m, shown at 32: the world camera rests at zoom 0.5 (`Units.ViewZoom`),
>   so a screen is 36 m × 20.25 m. Player 2 m, jump 8 m, 1 s ground jump ⇒ g = 4096 px/s²,
>   jump 2048 px/s. A map cell is 1 m (64 px). Derive from `Scripts/Foundation/Units.cs`:
>   `Units.Px(metres)` for a size, a speed or a range; `Units.ViewPx(designPixels)` for a
>   stroke, a shake or a label in the world; never a typed pixel number in world code.

and under "Don'ts":

> - Don't type a pixel number in world code or in a world scene by hand-scaling it; and
>   don't run `Tools/scale64/scale64.py scenes` over the whole tree — it is for scenes from
>   before the 64 px/m change (`Tools/scale64/README.md`).

### `KNOWLEDGE.md` — Conventions (replace lines 14–16)

> - Scale is **64 px/m** (32 until v0.12.22). A player is **2 m** (128 px) tall; jump height
>   **8 m**; a ground jump takes **1 s** (0.5 s up / down). ⇒ gravity **64 m/s² = 4096 px/s²**,
>   launch speed **32 m/s = 2048 px/s**. The VIEW shows a metre as 32 design pixels: the
>   world camera rests at zoom 0.5 (`Units.ViewZoom`), the HUD is in design pixels.
> - A map cell is **1 m = 64 px** on every layer. The first nine tile kits were drawn on the
>   old 2 m cell — the 2 m module (`MapGrid.ModulePx`): their footprints are even, their
>   ground atlases carry `autotileSpan` 2.

Also: line 2557, "Derive every distance/speed from `Units` (32 px/m)" → "(64 px/m)"; the
caveat at 1906 says `footprint × 128 px` → `footprint × 64 px` (128 px per 2 m module).

### `KNOWLEDGE.md` — caveats (symptom → rule → why)

**A typed pixel number is a unit bug waiting for the next change of scale (scale-64).**
- *Symptom:* after `PixelsPerMeter` went from 32 to 64, a fighter ran at half speed, foes
  reached half as far, the tornado's box was a quarter of its area, a boss check's fighters
  stood half a metre into the floor — everywhere a number had been typed (`MoveSpeed = 320f`,
  `new Vector2(0f, -28f)`, `FloorY - 32f`) instead of derived.
- *Rule:* in world code write metres (`Units.Px(10f)`) or, for something sized for the eye,
  design pixels (`Units.ViewPx(3f)`). In a check's stage write `3000f * Dp`
  (`Dp = Units.WorldPerViewPixel`) or metres. `Tools/scale64/px_literals.py` rewrites a list
  of file:line numbers exactly (the value in metres is what it was).
- *Why:* about 290 numbers in world code and 490 in six checks' stages had to be found by
  sweep, by failing checks and by comparing captures. The checks found the ones that play; only the captures found the ones
  that are merely drawn.

**"Same picture" has a cheap proof: capture before, capture after, compare the pixels (scale-64).**
- *Symptom:* a change that must not move anything (units, the grid, a refactor of the map
  builder) cannot be reviewed by reading 300 files.
- *Rule:* run `MapScreenshot` (every map, four views), `SceneShots` on a fight, the
  shelter's `--shots` and the effects gallery before the change and after it, at the same
  resolution, and diff. All 180 map pictures were identical to the pixel; the effects'
  strokes at half width showed at once.
- *Why:* the check suites assert what plays, not what is seen.

**A node's scale does not reach particles that live in the world (scale-64).**
- *Symptom:* scaling a `CpuParticles2D` with `LocalCoords = false` moves where its particles
  are born and scales their launch velocity, but not their size, their gravity or their
  damping.
- *Rule:* scale a world-space burst's numbers (`ScaleAmount*`, `Gravity`, `Damping*`,
  `InitialVelocity*`, the emission radius) explicitly — `VfxDirector.Bits` does; scale a
  drawn node (`_Draw`) by its `Scale`.
- *Why:* the engine rebuilds each particle's basis from its own rotation and scale every
  frame and draws it through the inverse of the emitter's transform.

**A camera's zoom makes "the viewport's size" the wrong number in the world (scale-64).**
- *Symptom:* with the camera at zoom 0.5 a room's camera limits left half the room out, the
  effects' off-screen cull and ambient box covered a quarter of the screen.
- *Rule:* world code that needs "one screen" asks `Units.ViewSize(viewportSize)` (or
  inverts the canvas transform, as `VfxDirector.ViewRect` does); `Camera2D.Offset` and
  limits are world pixels; a HUD on a canvas layer never sees any of it.
- *Why:* `GetViewportRect()` is in design pixels; the world is seen through the zoom.

**A rule that says "nothing fits here, stop" must not stop the whole zone (scale-64).**
- *Symptom:* on the 1 m grid the cloud zones dealt no clouds for 10 seeds in 16: the first
  shuffled cell where the smallest cloud (2 × 2) did not fit ended the zone.
- *Rule:* a rule zone places on the lattice of its spawn table (the largest step dividing
  every footprint in it) and names its random stream by that lattice; a candidate where
  nothing fits is skipped, not fatal.
- *Why:* on the 2 m grid every cell fitted the 1 × 1 cloud, so the early exit had never
  fired; with the lattice a converted zone deals exactly the tiles it dealt before.

**`user://` is shared by every checkout: a new file format needs a file of its own (scale-64).**
- *Symptom (avoided):* a build from before the 1 m grid would read a format-3 map as 2 m
  cells, and saving it there would write those numbers back as format 2 — doubled again on
  the next load here.
- *Rule:* this build saves maps to `user://maps_1m` and effect areas to
  `user://tile_effects_1m.json`, and only reads the older ones (`UserMapStore`,
  `TileEffectStore.LoadFromFolder`).
- *Why:* the owner runs older worktrees, and five sessions were running at once.

**A converter must leave a mark, and must never be run over the whole tree twice (scale-64).**
- *Rule:* a map has its `Version`, a sidecar `"cellMeters": 1`, a scene
  `metadata/pixels_per_meter = 64` on its root; `scale64.py incoming <base> <branch>`
  converts exactly what a branch brought. A scene made after the change has no mark and
  needs none.
- *Why:* a scene has no version, and doubling one twice is silent.

### `HANDOFF.md`

- §0: `scale-64` is done on `claude/scale-64px-1m-grid-fdcc93`; land it first or last, the
  recipe for the other four is `Tools/scale64/README.md` §2 and §4 above.
- §3 / §4: answer 5 is built; the two house rules still open are the light cap and "nothing
  hangs into the fighting band".
- §5 "How to work here": after any change of units or grid, the capture comparison (the
  caveat above); never type a pixel number in world code.

## 8. Files worth knowing

- `Scripts/Foundation/Units.cs` — the unit, the view, `Px` / `ViewPx` / `ViewSize`.
- `Scripts/MapCreation/Data/MapGrid.cs`, `MapGridUpgrade.cs`, `UserMapStore.cs`.
- `Scripts/MapCreation/Data/HillAutotile.cs` (`ClassifyStrip` with a span),
  `TileVisualResolver.cs` (`TileVisual.Region`), `Runtime/MapVisualBuilder.cs` (whole blocks).
- `Scripts/Presentation/Vfx/VfxDirector.cs` — `WorldScale`.
- `Tools/scale64/` — `README.md`, `grid.py`, `scale64.py`, `px_literals.py`, `fixtures/`.
- `Scenes/Dev/SceneShots.tscn` — a frame of any scene at given physics ticks.
