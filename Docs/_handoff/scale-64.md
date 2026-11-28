# scale-64 — hand-off

Session `scale-64`, branch `claude/scale-64px-1m-grid-fdcc93`, cut from `127f3b0` (v0.12.22).
The job: the game moves from 32 px per metre on a 2 m map grid to **64 px per metre on a
1 m grid**, playing the same in metres and seconds. Unversioned commits; the integrator lands
them and owns `VERSION`, `GameVersion.cs`, the HUD label, `KNOWLEDGE.md`, `Migration.md`,
`HANDOFF.md` and `CLAUDE.md` (their new text is at the end of this file once the work is done).

## Where this session is (updated at every commit)

**2026-11-29, checkpoint 1 — the code is on 64 px/m and the 1 m grid; the data is not converted yet.**
The tree builds. It is NOT playable as a whole at this commit: scenes still hold 32 px/m
numbers (fighters half size) and tile sidecars still count 2 m cells (the content check's
audit fails on every one). Maps are fine either way — an old map is upgraded when loaded.

Done, in this commit:
- `Units.cs`: 64 px/m; `ViewZoom` 0.5, `ViewPx`, `ViewSize`; `FloorSnapPx` in metres.
- `ShakeCamera2D` multiplies its zoom by `Units.ViewZoom` in `_Ready`; its shake, kick and
  offset numbers are design-view pixels, turned into world pixels where applied.
- `MapGrid`: a cell is 1 m (64 px); `ModulePx` = 2 m, the cell the first kits were drawn on.
- Map format 3 (`MapGridUpgrade.cs`): `MapJson.Load` upgrades a format 1/2 document in memory.
- Ground atlases painted on the 2 m cell keep their look: `autotileSpan` 2
  (`HillAutotile.ClassifyStrip` with a span, `TileVisual.Region`, `MapVisualBuilder` draws a
  whole atlas cell where four cells make one).
- Tile registry and the nine realm tile sets: footprints doubled (ground, fills and rule
  zones stay one cell; markers are 2 × 2), effect areas written against `MapGrid.ModulePx`.
- `TileEffectStore`: format 3 in its own file, `user://tile_effects_1m.json`; the old file
  is read once and carried over.
- Realm window, shelter camera, effect view rect, feel's view share: use the world's view size.
- Tools: `Tools/scale64/grid.py` + `scale64.py` (maps, sidecars, scenes, `status`,
  `incoming`, `fixture`); `render_map_preview.py`, `realm_maps/mapkit.py` and
  `realm_art/common.py` write through them. `Scenes/Dev/SceneShots.tscn` (capture tool).

Next, in order:
1. Run the tool: `scale64.py sidecars`, `maps`, `scenes`, `fixture`; commit that as the
   mechanical conversion, on its own.
2. Wire `MapGridUpgrade.SelfTest` into `MapContentCheck`; make the content check clean.
3. World-space pixel literals in C# (foes, bosses, hazards, missions, shelter, VFX, feel,
   arena fallback) — find them with the check suites and by comparing captures with the
   "before" set; fix by `Units.Px` (a physical size) or `Units.ViewPx` (a size for the eye).
4. The map editor: default zoom, grid-size limits, default new-map size.
5. All ten check suites clean; before/after captures to the owner.
6. Docs, and the integrator's texts in this file.

Baseline at `127f3b0` (this machine, 2026-11-28): content 1172, boss 297, run 2039, realm 36,
flow 88, recruit-and-shelter 418, feedback 251, VFX 1298, zone 6 115, audio 1108 — all exit 0.

## Decisions (put to the owner 2026-11-28; no objection so far)

1. 64 px per metre everywhere; nothing changes in metres or seconds.
2. A map cell is 1 m on every layer. Each old cell becomes 2 × 2 cells. New maps may use 1 m
   steps for ground and ledges too.
3. The view shows the same 36 m × 20.25 m: the world camera rests at zoom 0.5; the HUD and
   menus are untouched (they are on canvas layers).
4. Art drawn at 64 px/m is shown 1:1; art drawn at 32 px/m is enlarged 2× until repainted.
5. Not answered by the owner, left as they are: the light edge on every walkable top;
   "nothing hangs down into the fighting space".
- User maps (`user://maps`) are upgraded when opened; the file changes only when saved.
- Saves hold no positions and need nothing.

## For whoever lands another branch after this one

The full recipe is being written in `Tools/scale64/README.md`. In short, for a branch cut
from `127f3b0`: merge it, take THEIR version of any map, sidecar or scene that conflicts,
then `/opt/homebrew/bin/python3 Tools/scale64/scale64.py incoming 127f3b0 <branch>`.
- `vk-foes`: take its foe scenes and run `Tools/foe_art/build_foes.py --scenes` instead
  (its tool reads `Units.PixelsPerMeter`; the line's shape in `Units.cs` is kept for it).
  Its pixel literals in `CrabFoe.cs`, `SeagullFoe.cs`, `PoopProjectile.cs`, `BaseFoe.cs` are
  converted here; `BossCrab.cs`'s `ContactKnockback = 380f` is px/s and needs doubling
  (or `Units.Px`) when that branch lands.
- New tile kinds in C# from such a branch: double `FootprintW/H` (2 × 2 where none is
  written, unless ground / fill / rule), write effect areas against `MapGrid.ModulePx`.
  The content check's audit compares every kind with its converted sidecar and names the
  ones still to do.
