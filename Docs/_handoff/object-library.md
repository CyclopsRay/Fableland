# Object library — hand-off for the integrator

Branch `claude/object-library-f50efd` (base v0.14.4, `11103e7`) reworks the map editor's object
palette so every map object is classified and quick to find (`Docs/MapObjects.gdd` §10a, its
Decisions log, §16). Commits are unversioned; the integrator bumps the version trio and copies the
caveats below into `KNOWLEDGE.md`.

## What landed

- **The classification, in data.** One catalogue per realm:
  `Assets/Objects/VanillaKingdom/vk.catalogue.json` (areas shore, harbour, lower town, orchard,
  hill, city, garden, castle — `VanillaKingdomMaps.gdd` §4's kits, hill = H1/H2, city = H3) and
  `Assets/Objects/Core/core.catalogue.json` (markers, greybox — shown in every realm). An area lists
  its families in display order; `families` gives palette names and variant order (cloud S → L B,
  cottages S/M/L, pomegranate young/base/tall, colonnade bay/3 bays). Everything else is derived:
  category and `family` from the kind file (`ObjectKind.Family`, now a typed property — written
  where objectkit already puts it), size from the art with its parts at rest (the windmill is
  26.1 × 27.9 m with its sails), what it does from colliders, parts and behaviours
  (`ObjectFacts`: standable, solid, soft, water, screen, sky cover, moving, interactive, hazard,
  marker, greybox, art only).
- **Code.** `Data/Objects/ObjectCatalogue.cs` (catalogue files, families, variant labels and
  roles base/size/alternate, sizes, validation), `ObjectFacts.cs`, `ObjectLibrary.cs` (browse,
  search, filters; `ObjectLibraryPrefs` = favourites, recent, chosen variants, dock height, last
  place in `user://object_library.json`). `ObjectKindRegistry` gained `Generation` (derived caches
  key on it), `Root`, `ProjectRootProvider`/`ResolveRes` (set by `ObjectKindCatalog`), public
  `IsKindId`.
- **The palette** (`Editor/ObjectPalettePanel.cs`, rewritten; `Editor/ObjectKindPicture.cs` draws a
  kind — art + parts at rest, greybox colliders, marker ring, tile sprite — with optional colliders,
  sockets, pivot, 1 m bar, fact dots). Realm → places (★ Favourites, ⟲ Recent, All, each area, the
  shared Markers/Greybox, ▦ Tile kinds with a tile-set picker) → tiles by area and category. A
  family is one tile with ▾N / right-click for a variant strip (size and role per variant). Search
  across names, ids, labels, families, categories, areas and tags; eleven quick filters (AND). The
  hover preview is tall, opaque, colliders drawn, and sits on the dock's far side from the tile.
  Snap, ⚙ studio, ▶ motion preview kept. Placing is unchanged (arm, click, Shift drops).
- **The dock** (`MapEditor.LayoutPaletteDock`): in the Objects mode it sits between the rail and the
  right panel (both now run to the status bar, so the inspector keeps its height), is opaque, opens
  300 px tall and ⇕ (top-left of the palette) drags it 150 px … window − 220 px. Other tools: as before.
- **Checks.** The content check validates the catalogue (`objects  catalogue: 2 realms, 10 areas,
  104 kinds in 78 families (16 with variants) · 85 sized from their art`) and fails a kind of a
  catalogued realm that no area names. `ObjectEditorCheck` 25 → 72 checks (classification, dock,
  browse, search, filters, variants, recent, favourites + their file, preview, tile kinds) and prints
  a `library` line per kind — the whole classification table. `40-QA.md` updated.

**Filing a new kind:** add its id (or its family's) to an area's `kinds` in its realm's catalogue.
Until then it shows under "Unsorted" and the content check names it.

## Checks (all headless under a scratch HOME)

`dotnet build` 0 warnings · content `OK (2932 checks, 340 tile kinds)` (+2: the catalogue) ·
editor `ObjectEditorCheck: OK (72 checks)` (was 25; headless and in a window with `--shots`) ·
studio `OK (19)` · run `RunWalkCheck: OK (2134 checks, 8 worlds)`. Boss and testing checks were
not run (nothing they cover changed).

## KNOWLEDGE caveats learnt (symptom → rule → why)

- *A one-letter search word matches everything.* Symptom: "lean r" listed all six palms — "r" is
  in "shore", the palms' area. Rule: match a query word at the start of a word, and anywhere only
  from three letters ("oof" still finds "rooftop"). Why: a substring search over one long text makes
  short words meaningless.
- *This project's panel style is see-through.* Symptom: the hover preview and the variant strip
  were unreadable over the map. Rule: a panel that floats over the canvas gets its own opaque
  `StyleBoxFlat` (`ObjectPalettePanel.Opaque()`). Why: the theme's `PanelContainer` style is
  translucent by design for the docked strips.
- *A `TopLevel` control is the way to float a panel from inside a container:* containers skip it
  when laying out, it still hides with its parent; size it with `ResetSize()` +
  `GetCombinedMinimumSize()`, then set `GlobalPosition`.
- *`timeout` does not exist on macOS.* Symptom: `timeout 280 Godot --import` printed nothing
  useful and the new scripts got no `.cs.uid`. Rule: run Godot without it here (background the
  command instead) and read the exit code. Why: GNU coreutils are not installed.
- *A new script's `.cs.uid` is written by `--import`, not by running a scene* (the windowed check
  ran the new classes, no uid appeared). Run `Godot --headless --path . --import` before committing
  a new script.
- *Derived caches key on `ObjectKindRegistry.Generation`* (facts, catalogue, search text): a studio
  Save reloads the kinds and everything is derived again; a cache keyed on the kind's id would keep
  the old answer.

## Open questions

- **Only the windmill moves.** Eight art sidecars carry motion (crane net `path`, the three boats
  `bob`, the bell's swing, the campfire flame, the fountain jet, the windmill) but `objectkit
  from-art` carried the rotate only, so the kinds of the other seven have none and the Moves
  filter shows the windmill alone. Carrying `path`/`bob`/`pendulum` (and deciding what `flicker`
  and `swing` become) belongs to the map-objects / map-building work.
- **Area choices to confirm:** the bell tower, pergola and stair are filed under *hill* (H2 is a
  hill map); the potted pomegranate (`vk.castle_tub_tree`) under *lower town* and *castle*; the
  pomegranate fruit under *orchard*. One line each to move.
- **Labels come from display names:** "Colonnade 3Bay"/"Bay", a plain base shows as "base". Nicer
  display names in the kinds (or a label per variant in the catalogue, not built) would read better.
- **Tile kinds with a transparent sprite** (the castle's invisible ledges, `Gatehouse Top` …) show
  empty thumbnails; the rigged castle kinds replace them anyway.
- Not built: dragging a tile onto the canvas (placing stays arm-then-click), a keyboard shortcut to
  focus the search.

## Round 2 — the owner's review (2026-12-01)

The owner looked at the palette and asked five things; all built, each committed and checked:

1. **Solid vs one-way, and buildings.** Answer: one-way lands from above, passes from the sides and
   below, S + Space drops through it; solid blocks every side (and shots) and holds you only on its
   flat top — no drop-through. "Standable" in the palette means either. The owner chose *buildings
   pass through* (`MapObjects.gdd` Decisions): windmill tower body and crane post dropped; windmill
   cap, bell tower / lighthouse / gazebo domes, chimneys and the dovecote one-way tops (commit
   `5946a4d`). The gazebo's plinth, the fountain's pillar and rims, the lighthouse's rock, the
   castle and every prop stay solid — say if any should change.
2. **Tools like Photoshop.** A six-icon rail (Objects, Move, Select = Marquee/Lasso, Paint =
   Brush/Rectangle/Bucket, Eraser, Eyedropper); groups show the tool in use and a right-click lists
   the rest; shortcuts unchanged; names after a 2 s hover (`Editor/EditorIcons.cs`: SVG icons drawn
   at runtime + `HoverName`). **Drag a library tile onto the map** to place it — the map shows the
   kind at real size under the cursor while dragging (`GridView._CanDropData/_DropData`,
   `ObjectTool.PlaceKind` shared with the click).
3. **The palette condensed.** It moved to the right column's Library tab: realm and place
   dropdowns, search + snap + studio, play/scrub, a row of filter dots, 4 small tiles a row; the
   preview opens left of the column. In the Objects mode the bottom dock is gone (full-height map).
4. **The right part simplified.** Library | Layers tabs; the selected object's bar (title, X/Y/turn,
   eight icon actions incl. "edit its collision") only while something is selected.
5. **Collision tools.** In the studio: Ellipse (E; Shift = circle), Rectangle (R; Shift = square),
   Polygon (P; click corners, Enter or the ringed first point closes, Backspace undoes a point,
   Esc drops it), a rubber band to the cursor; tools are an icon grid with a hint under it
   (commit `bba34a2`). The studio also opens from the object bar's collision icon.

**Checks:** build 0 warnings · content `OK (2932)` · editor `ObjectEditorCheck: OK (85 checks)` ·
studio `OK (27)` · run `OK (2134 checks, 8 worlds)` — all headless under a scratch HOME; the editor
check also in a window with `--shots`.

**KNOWLEDGE caveats learnt (round 2)**
- *Godot's tooltip delay is one project-wide setting* (`gui/timers/tooltip_delay_sec`), read for
  the whole game's UI. Rule: an editor-only "name after 2 s" is our own label (`HoverName`), and a
  control that uses it sets no `TooltipText` (or Godot's tooltip shows first, at 0.5 s).
- *A plain Button can be a drag source:* `SetDragForwarding(Callable.From<Vector2, Variant>(…),
  new Callable(), new Callable())` — no subclass; the drop target overrides `_CanDropData` /
  `_DropData`, and `NotificationDragEnd` is where a drag ghost is cleared.
- *Icons without imported files:* `Image.LoadSvgFromString(svg, 2f)` → `ImageTexture` renders an SVG
  at runtime (ThorVG: dashes, fill-opacity work); rasterise at 2× and cap the drawn size with the
  button's `icon_max_width` so it stays sharp at the window's stretch.
- *Place a `PopupMenu` beside a control with `GetScreenTransform()`*, which includes the window's
  stretch; `GlobalPosition` does not, and the menu lands off by the stretch factor.

**Open (round 2)**
- `LayerPanel`'s own contents (the layer list and each layer's properties form) are unchanged —
  only moved behind the Layers tab. Folding each layer's properties behind a ⚙ is the next step if
  the owner wants it smaller still.
- The tile palette for the terrain tools is still the bottom dock (as before); moving it into the
  right column too would make every mode the same.
- `objectkit.py from-art` does not apply the pass-through rule yet: regenerating a building from
  its sidecar would make it solid again. To add once the motion session's objectkit change lands.

## Round 3 — "clean the current map editor" (2026-12-01, on v0.14.5 `798b952`)

The owner: "Yes, and clean the current map editor. VK needs a tag." This branch was fast-forwarded
onto v0.14.5 (which holds rounds 1–2 and both motion branches), then:

- **No bottom dock in any mode.** The tile palette (`PalettePanel`) moved into the right column: its
  first tab is **Tiles** in the terrain tools and **Library** in the Objects mode, beside **Layers**;
  each mode remembers which tab was open. The palette is a column now — the realm on top, each
  (tile set, category) group under the other, chips wrapping, names in two small lines. The dock's
  builder, its fold, its height and its offsets are gone from `MapEditor`.
- **Layer settings fold behind a ⚙** on each row (and on the canvas row): the Layers tab opens with
  the list alone; the ⚙ shows that layer's settings under it, a second click folds them away
  (`LayerPanel.ToggleSettings`; a folded panel skips its in-place refresh, its controls are freed).
- **The top bar is icons too** (names after 2 s): map info, play, save · grid, effect areas ·
  preview generation (the seed shows beside the dice), stamp generation, flip the tile selection ·
  "50% · 1 m = 64 px" · back. The old "Realm" label and "Palette" header are gone.
- **VK's tag:** the top bar shows the map's realm beside its name ("· Vanilla Kingdom", from its
  worlds); the tile palette's groups read "VK · Ground" and its realm picker "Vanilla Kingdom"
  (the v0.14.5 `TileSets` names). No other bare "Beach" is left in the editor.
- **objectkit `from-art` applies "buildings pass through"** (`pass_through`): on a structure, a solid
  tagged tower/post is dropped, one tagged dome/cap/chimney/dovecote becomes a one-way (a box → its
  top edge). Regenerating every sidecar now gives the colliders of 80 of the 81 kinds exactly (the
  ten buildings included); `miller_hut` differs as before — it was rigged by trace and the studio,
  not from its sidecar.

**Checks:** build 0 warnings · content `OK (3192 checks, 340 tile kinds)` (v0.14.5's base) · editor
`ObjectEditorCheck: OK (90 checks)` · studio `OK (27)` · run `OK (2134 checks, 8 worlds)` — headless
under a scratch HOME (the editor check also in a window with `--shots`).

**KNOWLEDGE caveat (round 3)** — *a `Label` with `ClipText` and no width flag shrinks to nothing in
an `HBoxContainer`.* Symptom: the top bar's map name vanished when it got `ClipText`. Rule: a label
that must show gets its text's width (no `ClipText`) or an expand flag / minimum width. Why: with
clipping on, a label's minimum width is 0, and a box gives it only its minimum.
