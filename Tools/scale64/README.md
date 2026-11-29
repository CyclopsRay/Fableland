# scale64 — 32 px per metre on a 2 m grid → 64 px per metre on a 1 m grid

On 2026-11-28 the owner set the house rule for all nine worlds: **one metre is 64 pixels,
and the map grid is 1 m, decoration too.** The game moved over without changing anything it
means in metres or seconds. This folder holds the rules of that move as tools, because
branches cut before it (the commit `127f3b0`, v0.12.22) keep arriving in the old units.

| File | What it is |
|---|---|
| `grid.py` | The rules, as pure functions: a map document, a tile sidecar, a scene's numbers. |
| `scale64.py` | The command line: `status`, `incoming`, `maps`, `sidecars`, `scenes`, `fixture`. |
| `px_literals.py` | Rewrites typed pixel numbers in C# as metres, from a list of file:line. |
| `fixtures/` | One small map on the 2 m grid and the same map on the 1 m grid. The game's own upgrade (`MapGridUpgrade.cs`) must turn the first into the second; the content check proves it. |

Python: `/opt/homebrew/bin/python3` (the `python3` on the PATH is an x86 build).

## 1. The rules

**The world.** `Units.PixelsPerMeter` is 64. The camera rests at zoom 0.5
(`Units.ViewZoom`), so one screen is still 36 m × 20.25 m and the HUD and menus, which are
on canvas layers, keep their size. Three kinds of pixel number exist:

- a physical size, speed or range → metres: `Units.Px(10f)`;
- a size meant for the eye (a stroke, a shake, a label's offset) → design pixels, the
  32-per-metre the view shows: `Units.ViewPx(3f)`;
- a HUD or menu size → a plain number.

**A map** (format 2 → 3). Every 2 m cell becomes 2 × 2 cells:

- a layer's `GridW/GridH` double; `SwayAmplitudePx` and `AutoScrollX/Y` double (pixels);
  parallax stays (a ratio);
- a tile of a kind painted cell by cell — ground, an autotiled fill (lava), a rule zone —
  becomes four tiles; any other tile keeps one anchor at twice the coordinates;
- a nudge counted quarters of a 2 m cell; it becomes whole cells plus quarters of a 1 m cell;
- `FoeSpawnRules`: "up to row r" → "up to row 2r + 1", "from row r" → "from row 2r".

**A tile kind.** A one-cell terrain kind stays one cell. Every other footprint doubles
(a marker is 2 × 2). Effect areas are written against `MapGrid.ModulePx` (2 m). A strip
atlas painted on the 2 m cell carries `autotileSpan` 2: one atlas cell covers 2 × 2 map
cells. A sidecar says `"cellMeters": 1` once its footprint counts 1 m cells.

**A scene.** Collision shapes double in the shape resource; a node's `position` doubles; a
`Sprite2D`'s `scale` doubles (2 where it had none); camera limits double; exported pixel
properties double (`BoxSize`, `SpawnPosition` — add a new one to `PIXEL_EXPORTS` in
`grid.py`). A converted scene's root carries `metadata/pixels_per_meter = 64`. A scene whose
root is a `Control` or a `CanvasLayer` is interface and is left alone.

Each kind of file says by itself whether it is converted (a map's `Version`, a sidecar's
`cellMeters`, a scene's mark), so every command can be run twice.

## 2. Landing a branch cut before the change

For a branch `B` cut from `127f3b0` and written in the old units, onto a line that has this
work:

```bash
git merge --no-commit B
```

1. **Conflicts in data** — a map, a sidecar, a scene that both sides changed: take THEIR
   version whole (`git checkout --theirs -- <file>`). It is entirely in the old units, and
   the tool converts it whole. Never hand-merge the two.
2. **Convert what the branch brought:**

   ```bash
   /opt/homebrew/bin/python3 Tools/scale64/scale64.py incoming 127f3b0 B
   ```

   It converts the maps, sidecars and scenes that differ between `127f3b0` and `B`, prints a
   note for anything a rule does not cover (an animated position, a particle node, an
   exported number it does not know), and lists the code files the branch touched.
3. **Code** — not converted by a tool; read the branch's diff (`git diff 127f3b0 B -- '*.cs'`):
   - a new tile kind in `TileRegistry.cs` or a realm set: double `FootprintW/H` (write
     `2, 2` where none is written, unless it is ground, a fill or a rule zone), write effect
     areas against `MapGrid.ModulePx`, and give a new strip atlas `autotileSpan` 2 (the
     `RealmTiles` helpers do) if it was painted on the 2 m cell;
   - a typed pixel number in the world (`= 320f`, `new Vector2(0f, -28f)`, a stroke width):
     list it in a spec file and run `px_literals.py spec.txt` — the header of that file
     shows the format;
   - a check scene that lays its stage out in typed pixels: multiply by a local
     `const float Dp = Units.WorldPerViewPixel;` (see `BossFightCheck.cs`).
4. **Python tools the branch changed** — the map kit, the offline preview and the art
   sidecar writer already write the new units (`Tools/realm_maps/mapkit.py` composes on the
   2 m plan and writes the 1 m grid; `Tools/realm_art/common.py` counts 2 m modules and
   writes 1 m cells). A branch that edited them: keep both edits; the three hooks are the
   `metre_grid` import and the calls to `upgrade_map` / `upgrade_sidecar`.
5. **Prove it:**

   ```bash
   /opt/homebrew/bin/python3 Tools/scale64/scale64.py status      # nothing left in old units
   dotnet build Fableland.csproj
   # then the check scenes of Docs/Instructions/40-QA.md, under a scratch HOME
   ```

   The content check names a sidecar that is not marked, a registry footprint that disagrees
   with its sidecar, and a shipped map still on the 2 m grid.

`status` also lists scenes without the mark. A scene MADE AFTER the change has no mark and
needs none — never run `scenes` over the whole tree again; name files, or use `incoming`.

### The five sessions of 2026-11-28

- **vk-foes** (`claude/vk-foes-crab-redesign-…`): its foe scenes are written by
  `Tools/foe_art/build_foes.py`, which reads `Units.PixelsPerMeter` and keeps sizes in
  metres. Take ITS versions of `CrabFoe.tscn`, `BossCrab.tscn`, `SeagullFoe.tscn`,
  `Poop.tscn` and run `/opt/homebrew/bin/python3 Tools/foe_art/build_foes.py --scenes`
  instead of the scene converter. `BossCrab.cs` there keeps one typed pixel number,
  `ContactKnockback = 380f` → `Units.Px(11.875f)`. The pixel numbers of `BaseFoe.cs`,
  `CrabFoe.cs`, `SeagullFoe.cs`, `PoopProjectile.cs` were converted here; that branch's
  edits are on other lines.
- **beach-art** (`claude/beach-look-c-art-pipeline-…`): its sizes are whole even metres, so
  its tiles land on either grid; run step 2 for its sidecars and maps and step 3 for the
  kinds it registers.
- **mugshots**, **rika**: HUD art and a 256 × 256 sprite sheet — nothing in units, unless a
  fighter's scene was touched (step 2 covers it).
