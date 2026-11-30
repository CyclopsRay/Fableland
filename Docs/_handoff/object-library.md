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
