# scale-64 — hand-off

Session `scale-64`, branch `claude/scale-64px-1m-grid-fdcc93`, cut from `127f3b0` (v0.12.22).
The job: the game moves from 32 px per metre on a 2 m map grid to **64 px per metre on a
1 m grid**, playing the same in metres and seconds. Unversioned commits; the integrator lands
them and owns `VERSION`, `GameVersion.cs`, the HUD label, `KNOWLEDGE.md`, `Migration.md`,
`HANDOFF.md` and `CLAUDE.md` (their new text is at the end of this file once the work is done).

## Where this session is (updated at every commit)

**2026-11-29, checkpoint 2 — the game is on 64 px/m and the 1 m grid, and every check suite passes.**
Playable as a whole. Done since checkpoint 1:
- Data converted by `Tools/scale64/scale64.py` (its own commit): 46 maps to format 3, 181
  sidecars, 51 scenes.
- Typed pixel numbers in world code are metres (`Units.Px`) or design pixels (`Units.ViewPx`):
  fighters, foes, bosses, hazards, missions, shelter, items, the fallback arena.
- Effects: drawn in design pixels, scaled in one place (`VfxDirector.WorldScale`).
- Rule zones (the cloud zone) deal the same tiles on the finer grid.
- The check scenes' own stages are the same stages in metres (`* Dp`).
- Ten suites, this machine: content 1173 (1172 + the grid-upgrade self-test), boss 297, run
  2039, realm 36, flow 88, recruit-and-shelter 418, feedback 251, VFX 1301 (1298 + 3 for the
  effects' scale), zone 6 115, audio 1108 — all exit 0.
- Before/after captures (1152 × 648, real renderer): all 180 map pictures are identical pixel
  for pixel; boss fight and arena differ by 0.1 % (drifting particles); the shelter by 0.5 %
  (text smoothing). Three pairs are in `Docs/_handoff/scale-64/` and were sent to the owner.

Next, in order:
1. The map editor: default zoom, grid-size limits, new-map size; where a user map is saved.
2. The Python tools: prove the map kit regenerates the converted maps byte for byte.
3. Docs that state sizes; `Tools/scale64/README.md`; the integrator's texts below.
4. A last full run of the ten suites and of the captures.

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
