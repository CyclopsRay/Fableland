# Vanilla Kingdom Combat-Map Tile Set — the Beach

Production catalog for the Vanilla Kingdom's combat-map assets (`vk`), used by
`Docs/MapCreation.gdd`. One map cell is 64 px / 1 m (since 2026-11-28; this kit was drawn on the old 2 m cell — the 2 m module, 128 px — so its footprints are even numbers of cells). The footprint is authoring occupancy;
the effect area is the runtime collider/trigger and may be smaller than the visible art.

> **The Vanilla Kingdom is being repainted in its picked direction, VK-B — a mid-century
> gouache picture book** (`StyleExploration/PICKS.md`). It is the pilot world: the other eight
> follow the same pipeline, **`Docs/Art/RealmRepaintPipeline.md`**.
>
> **v0.12.16 is the reference slice**, for the owner to approve before the rest: both grounds
> (strip atlases, in play), two platforms, the bonfire, the sun and three clouds, a far sky
> and sea — the pieces one beach map needs. **Still the shipped watercolour until phase 2:**
> the palm tree, the lifeguard tower, the sand castle, the caution sign and the tsunami. A
> beach map therefore shows both hands at once today; that is the state of a branch waiting
> for a yes, not the intended look.
>
> The kingdom has **three areas** (the owner, 2026-11-28): the beach side, its towns, and
> Vanilla City, whose **Vanilla Castle** is where the kingdom's boss is fought. Only the beach
> exists as a kit. The style lock below already binds town and castle pieces (§6); none is
> drawn yet — the map plan is still being decided.
>
> **Maps only.** The crab, the seagull and its poop are characters: they are drawn in the
> fighters' house style in every world (the owner, 2026-11-28; `50-ART-AUDIO.md` §3,
> `Tools/foe_art/`), never in this medium.

## Style lock — VK-B, a mid-century gouache picture book

The picture is the picked concept (`Realms/VanillaKingdom/concept/VK-B.jpg`) with the two faults the
review named taken out — the airbrushed glow and the naturalistic rendering — so that what is
left is flat: a beach at golden hour, a vanilla-pink sky over a level turquoise sea, pale sand
on dark rock. Every rule below is written so that it can be checked on a sprite.

### 1. What a mark is

- A mark is **one flat shape of opaque, chalky paint whose edge runs dry.** Inside the shape
  the paint is one colour; along one side the brush runs out and what is underneath shows
  through in streaks.
- **A form is two or three such shapes** — a light one, a mid one, one shadow shape — and
  never more than four tones. Shapes overlap like cut paper; overlapping is how a new colour
  is made.
- Where something must end softly it ends in **dry-brush streaks**, never in a blend.
- **Light comes from straight above:** tops are light, undersides are navy, and there is no
  left or right. Every piece can therefore be mirrored (`PlacedTile.FlipX`) and no baked
  shadow can point the wrong way (KNOWLEDGE v0.11.4).
- **Shapes are big.** The smallest shape that matters is a quarter of a metre (8 px in game).
  Everything is drawn as if seen from across the beach.

### 2. Forbidden

- **Outlines** — no ink, no key line, no dark edge. (The watercolour kit had them. In this
  game an outline now means *actor*: fighters and foes have one, the world does not.)
- **Gradients, airbrush, glow, bloom, gloss.** No soft shadow under a prop, no cast shadow.
- Wet blooms and paper stains; photographic texture; **pure black and pure white**.
- Lettering, pictograms that need reading, frames, borders, a white sticker edge.
- **Saturated red in scenery**, and pomegranates anywhere near the fight (§5).
- **Anything that hangs into the fighting band:** rags, bunting, banners, lanterns on strings.
- **Heavy dark paint.** A piece that is more than half navy belongs to the Kingdom of Horror's
  castle (HollowCastle's until v0.17), whose pick (HC-C) is also gouache: the castle is thick, dark and indoors; the Vanilla Kingdom is
  sunlit, flat and open to the sky. The one dark mass here is the rock under the ground.

### 3. Palette

Sampled from the concept and from the sheets that were kept. Code paints with the names in
`Tools/realm_art/beach.py`; prompts name the colours in words.

| Swatch | Hex | Where |
|---|---|---|
| Vanilla pink | `#F4A89F` | the sky's top band — **the realm's canvas colour** |
| Blush · Peach · Melon | `#F7AE9C` · `#FAB59A` · `#FBC3A0` | the sky's middle bands |
| Apricot | `#FBD2AA` | the glow along the horizon; glints on the water |
| Cream | `#FCE8C2` | the sun, clouds, foam, a mattress, **every light cap** |
| Cloud shade | `#F6B256` | the underside of a cloud |
| Sand | `#F6D3C3` over `#F3BE99` | the beach's cap, lightest at the walking line |
| Ochre | `#BB772F` | the rim under the sand |
| Turf | `#BFCAAA` over `#779159` | the grassy bank's cap; dark earth `#3E352E` under it |
| Driftwood | `#D6AD74`, pale `#EBD8BB`, dark `#96704E` | timber, frames, stilts, decks |
| Thatch | `#E9A969` | the roofs of huts |
| Coral | `#EB6141`; chalky `#C76D5F` on anything larger than a platform | stripes, awnings, tiled roofs, flowers |
| Mauve | `#B9A3B6` | far land, the sea's far edge |
| Lagoon · Turquoise · Tide | `#83B5B5` · `#739FB4` · `#628DA6` | the sea, far to near |
| Stone | `#344059`, `#5F6E6C`, `#715D4E` | the course of rock under a cap |
| Slate | `#3A4960` | the deep body of every cliff, wall and terrace |
| Navy | `#1E3141` | **the one shadow colour**; openings; never black |

Nothing in the scenery is more saturated than the coral, and the bright coral is never bigger
than a platform. The only fully saturated things on screen are actors, hazards and effects.

### 4. A light cap on every walkable top

Wherever a fighter can stand, the standing surface is **the lightest thing in its wall**,
laid as a band along the top: pale sand on the beach, a paler edge on turf, cream on a
mattress, a bleached plank on a deck, a cream ridge on a roof.

- On ground the cap is the top quarter of the 2 m module (0.5 m — half of the top cell) and sits exactly on the collider's
  top; the rim under it (ochre, dark earth) is the second read.
- On a platform the cap is the canvas's top row (`RealmStyleBible` §2.2). `aikit.light_cap`
  lays a thin cream line along a deck's top whatever the sheet painted there, so no generated
  piece can break the rule.
- Nothing that cannot be stood on is as light as a cap, except the sky.

### 5. A fighter reads first

- The band the fighters stand against is **flat**: the sea is three level bands, its glints
  stop well above the ground line, and far land is a single mauve.
- **The world has no outline; the actors do.** That is the first separation, and it is why
  foes are not painted in this medium.
- The second is saturation (§3). Pomegraknight is this kingdom's hero and she is pomegranate
  red: no red fruit, red flower or red roof stands in the fighting band, and the kingdom's own
  plant — the pomegranate tree — is a far or near-layer piece only.
- Detail lives below the walking line and at the frame's edges (a near layer of dark leaves
  is the concept's own device), never at fighter height.
- A hazard is the exception on purpose: a fire is apricot, coral and cream at full strength,
  because its sprite is its warning.

### 6. Buildings — the towns and Vanilla Castle

Not drawn yet; bound already. A building is a stack of flat shapes like everything else.

- **A wall is one light shape and one shade shape.** The lit face is vanilla plaster
  (`#FBE9C8`) or driftwood; the shade — a side that turns away, the band under an eave — is
  mauve-peach (`#D9A79A`) on plaster and dark driftwood on timber. Its lower third may carry
  a dry-brushed drift of ochre dust. Masonry is **never drawn stone by stone**: three to five
  short dry dashes say "courses", and nothing lines up into a grid.
- **An opening is one navy shape** — door, window, arch — with at most a cream sill. No
  frames, no glazing bars, no light inside (lit windows are the Dark Wood's).
- **A roof is one flat shape** — thatch on a hut, coral tile in a town, a coral cone on a
  castle tower — with a darker band under its eave. Tiles are two rows of scallop dashes at
  most. **A roof that can be stood on carries a cream ridge**, flat along its canvas top; a
  roof that cannot is steeper and has none.
- **A wall behind the fight is quiet:** one pale tone, few marks, no openings at fighter
  height. A façade may be busy only above the fighting band.
- **Timber** — piers, stilts, gantries, balconies — is driftwood with navy undersides; a deck
  is a platform and takes the cap.
- **Vanilla Castle** is the overworld's seat symbol made large: cream towers, coral cones,
  crenellations as flat notches, arcades open to the pink sky. It is the *sunlit* castle —
  a castle room with no sky in it has become the Dungeon's. Inside, walls drop to the shade
  tones (mauve, peach) so that floors and ledges stay the lightest things in the room.
- **Awnings and parasols** are coral and cream stripes, as the lounger is; flags and bunting
  are far-layer pieces only.

## Tile catalog

| Registry id | Role | Footprint | Art | Hand | Notes |
|---|---|---:|---|---|---|
| `ground.sand` | Ground | 1x1 | `Ground/ground_sand_seamless_atlas.png` (swatch `ground_sand_seamless.png`) | **VK-B** | Strip atlas, in play since v0.12.16: pale sand over an ochre rim and a course of stone, on slate. |
| `ground.grass` | Ground | 1x1 | `Ground/ground_grass_seamless_atlas.png` (swatch `ground_grass_seamless.png`) | **VK-B** | Strip atlas: turf over dark earth and the same stone. Cliffs, terraces and the arena's walls. |
| `platform.sun_lounger` | Platform | 3x1 | `Platform/platform_sun_lounger.png` | **VK-B** | Lies flat; the mattress top is the walking line, on the canvas's top row. |
| `platform.bench` | Platform | 2x1 | `Platform/platform_bench.png` | **VK-B** | One thick plank on two legs. |
| `platform.lifeguard_tower` | Platform | 4x8 | `Platform/platform_lifeguard_tower.png` | watercolour | Phase 2. |
| `softvolume.palm_tree` | SoftVolume | 3x4 | `SoftVolume/softvolume_palm_tree_v2.png` | watercolour | Phase 2. |
| `softvolume.cloud1x1` / `2x1` / `3x2` | SoftVolume | 1x1 / 2x1 / 3x2 | `SoftVolume/softvolume_cloud_small` / `_medium` / `_large.png` | **VK-B** | Cream over an apricot underside; the whole footprint is enterable. |
| `hazard.bonfire` | Hazard | 2x1 | `Hazard/hazard_bonfire_flat.png` | **VK-B** | Only the central 0.35 m-radius circle is hazardous. |
| `hazard.tsunami_trigger` | Hazard | 1x1 | editor-colour marker | — | The wave itself (`hazard_tsunami_sheet_2x2.png`) is watercolour; phase 2. |
| `deco.sun` | Decoration | 2x2 | `Decoration/deco_sun_chibi.png` | **VK-B** | A plain cream disc (the file keeps its old name). |
| `deco.vk_sky` | Decoration | 16x14 | `Decoration/deco_vk_sky.png` | **VK-B**, code | New in v0.12.16. The far sky and sea, one looping strip; its horizon is laid on start-screen row 5.3. |
| `deco.sand_castle` | Decoration | 2x2 | `Decoration/deco_sand_castle.png` | watercolour | Phase 2. |
| `deco.caution_sign` | Decoration | 1x2 | `Decoration/deco_caution_monkey.png` | watercolour | Phase 2. |

Paths are relative to `Assets/Sprites/Tiles/VanillaKingdom/`. Every VK-B piece keeps its old
file name and footprint, is pinned to its footprint canvas (`RealmStyleBible` §2.1) and has a
`.tile.json` beside it carrying the prompt it was generated from, the sheet it was cut out of
and the tool that cut it. The old watercolour ground — `terrain_beach_atlas.png`,
`terrain_beach_source.png`, `terrain_sand_hill_atlas.png`, the three `…_combined` sheets, the
seam preview, `Guides/` and `SandHillSource/`, 26 MB — was deleted on the owner's word
(2026-11-28): nothing loaded it. It is in git history up to v0.12.22.

## The watercolour kit — what phase 2 replaces

*Everything from here down describes the shipped watercolour kit and its tools. It is kept
because five pieces still use it; the VK-B pipeline is `RealmRepaintPipeline.md`.*

Its style lock was: storybook watercolour-and-ink sprites with bold dark-brown outlines; warm
sand, sun-bleached wood, teal accents, coral-orange highlights and coastal greens; transparent
backgrounds, no white sticker border, no baked floor or cast shadow; orthographic side-view
silhouettes that stay legible at their footprint; decorative overhang allowed, collision
always from the tile effect area.

## Source audit and decisions

The Unity beach folder contained several collage sheets rather than individual game
assets. `MainArena.unity` also stretched one sand image across multiple widths, which
created visible repeats and inconsistent texel density. Those sheets remain outside
this repository; only standalone, useful cutouts were transferred.

Generated replacements are non-destructive and live under `Generated/`. Unity-derived
cutouts live under `Legacy/` so provenance and replacement priority remain obvious.
Grass currently uses a seamless fill texture so adjacent cells have no transparent gutters.
Beach Sand uses the layered hill atlas in the map creator. The earlier terrain atlas remains
a source for the later Godot TileSet terrain pass, which must define edge/corner atlas
coordinates and peering bits once, in data.

## Sprite placement and transforms

The editor derives the visible alpha bounds of prop sprites, aspect-fits them inside
their footprint, and anchors those bounds bottom-center. Transparent export padding
therefore cannot make an object float above its footprint floor. Seamless ground uses
the separate fill-footprint mode. Each `PlacedTile` serializes `FlipX`; select one or
more tiles and press `H` (or use **Flip H**) to mirror them, with undo/redo support.
A prop need not sit on a whole cell: `Alt` + arrow keys slide the selection a quarter cell
(`SubX` / `SubY`, MapCreation.gdd §2.3). Art, effect area and collision move together;
sand, grass and other terrain stay on the grid.

## Generation prompt lock

Use the following invariant block for any replacement:

> Hand-painted storybook game sprite, watercolor-and-ink feel, bold dark-brown outlines,
> limited cheerful beach palette, orthographic side view, crisp at game scale, no white
> sticker border, no baked floor, no cast shadow, and no text unless the asset spec says so.

The new terrain, bench, tower, palm, clouds, caution sign, sun, lounger, and bonfire
were generated with the built-in image tool using flat chroma-key backgrounds, then
converted to alpha PNGs. The sign and sun were reference-guided directly from the old
Unity sheet. The reference-edit endpoint was intermittent for the second sheet, so the
lounger and bonfire prompts were written from a direct visual audit of their originals.

## Manifest sidecars (v0.6.12+)

New ground/terrain assets should ship a `<name>.tile.json` sidecar next to the PNG,
following `Docs/MapCreation.gdd` §2.5's `TileManifest` schema — see
`ground_sand_seamless.tile.json` / `ground_grass_seamless.tile.json` in `Generated/` for
worked examples. The sidecar carries the exact prompt used (so a replacement is a
one-file diff, not archaeology) plus the registry fields `TileManifestLoader` needs to
build a `TileDef` without hand-transcription: role, footprint, fill-vs-prop anchoring,
`autotileGroup`, and `edges` (per-side neighbor tags, currently descriptive metadata
only — no runtime code consults them yet). Props/decoration assets that stay
hand-anchored (bottom-center, per "Sprite placement and transforms" above) can adopt the
same sidecar convention later; it isn't required until a loader path actually reads them.

## Tsunami animation production order

The tsunami is a runtime moving hazard, not a paintable static tile. Its art box and
collision target are **16 m × 8 m: 16x8 map cells, 1024x512 px**. The authored source is a 2x2 sheet:

| Field | Contract |
|---|---|
| Asset | `Assets/Sprites/Tiles/VanillaKingdom/Hazard/hazard_tsunami_sheet_2x2.png` |
| Source sheet | 1402x1122 px RGBA; 2 columns x 2 rows |
| Source frame region | 701x561 px |
| Runtime display per frame | 1024x512 px (16x8 map cells, 16 m × 8 m) |
| Frame order | reading order: swell, curl rising, full crest, crashing crest |
| Playback | 6 fps, looping while the hazard travels |
| Direction | curl/impact faces left; the hazard moves left |
| Baseline | identical bottom baseline in every frame; runtime baseline is local y=0 |
| Collision | triangular gameplay polygon remains data-driven from `Width`/`Height`; art never owns collision |

### Stroke and rendering standard

- This sprite is roughly eight times taller than a character and must not inherit a
  small prop's heavy outline. Outer contour target: thin blue-gray ink, visually about
  **one third of the beach-prop outline weight** at final display size.
- Internal water lines are finer and lower contrast than the silhouette. Use watercolor
  value changes, not more strokes, to describe mass.
- Foam is pale cream-white with cool blue shadow, never a detached white sticker halo.
- Palette: deep base blue, turquoise midwater, pale cyan wash, cream foam, restrained
  blue-gray ink. Avoid pure black.
- Each frame preserves baseline, footprint, visual center, and similar total mass so the
  animation does not jitter. Foam and curl motion change; placement does not.
- No face, boat, character, land, sky, text, frame labels, dividers, or cast shadow.

### Reference picture

Repository reference: `Docs/Art/References/unity_beach_design_sheet.png`. The lower-center
curling blue wave is the approved design ancestor. Preserve its friendly storybook curl,
watercolor layering, foam language, and blue palette; remove its white sticker outline.

### Reproduction prompt

> Redraw the curling blue wave in the supplied Unity beach reference as four animation
> frames arranged in a strict 2-column by 2-row sprite sheet. Reading order: swell,
> curl rising, full crest, crest crashing forward. Every frame keeps the same ground
> baseline, 2:1 wide-to-high silhouette, visual center, and similar mass; only foam and
> curl motion change. Intended display per frame is 16x8 map cells (16 m × 8 m), 1024x512 px. Preserve
> the hand-painted storybook watercolor style, pale foam, turquoise midwater, deep-blue
> base, and restrained thin blue-gray ink. Because the wave is enormous, the outer
> contour is one third the apparent weight of small beach-prop outlines, with finer
> internal lines. Use a perfectly flat #ff00ff chroma-key background in all cells and
> gutters. No heavy black outline, white sticker halo, text, labels, dividers, characters,
> boats, land, sky, cast shadow, reflection, or watermark.

### Build/import checklist

1. Generate or paint the 2x2 source against the repository reference and prompt above.
2. Inspect at the **final 1024x512 frame display size** (512x256 on a 1152 × 648 screen), not only at source resolution.
3. Confirm equal frame regions, common baseline, no cell-boundary spill, and no magenta
   inside the wave; convert the chroma key to alpha with soft matte + despill.
4. Import without lossy compression. Keep filtering enabled for watercolor art; do not
   enable pixel-art nearest-neighbor filtering.
5. Slice by exact 2x2 regions in reading order and preview at 6 fps. Reject visible
   position/scale jitter or a contour that becomes heavier than nearby tower linework.
6. Keep `TsunamiHazard.Width/Height` derived from `Units` at 16x8 cells and preserve the
   triangle hitbox; any future art-size change must update this table and code together.

## Layered ground-hill autotile — base template (v0.6.15)

> **Historical.** The sand hill this section produced was the watercolour ground; its atlas,
> sources and guides were deleted with it (2026-11-28, git history has them up to v0.12.22),
> and no tile uses the 13-tile `layered_hill` sheet today — both beach grounds are strip
> atlases made by `Tools/realm_art/aikit.py`. The classifier (`HillAutotile.cs`) and the three
> tools (`generate_hill_guide.py`, `slice_hill_grid.py`, `compose_hill_atlas.py`) remain; the
> tools recreate their output folders if they are ever run again.

**Read this before writing a prompt for any new built-up ground material** (sand, grass,
rock, snow, …). It's the reusable rule set; each material is a short instantiation below
that only needs to fill in a materials table, not re-derive any of this. A second, richer
autotile system than the original flat `ground.sand`/`ground.grass` seamless fills — for
*built-up* terrain (mounds/hills/cliffs). Classification is per-cell, driven by two
independent axes, identical for every material:

- **Layer** (vertical depth): **1** = surface cap (this cell's top neighbor is air) · **2** =
  the cell directly below a Layer-1 cell · **4** = base (this cell's bottom neighbor is air) ·
  **3** = everything else. Precedence when a cell qualifies for more than one (only possible
  for a 1-cell-thick floating ledge, top *and* bottom both air): **Layer 1 wins.**
- **Position** (horizontal): **Left** if the left neighbor is air, **Right** if the right
  neighbor is air, **Peak** if *both* (Layer 1 only — no other layer has a dedicated
  both-open variant; that case falls back to **Mid**), else **Mid**.

**Geometry rule that keeps this tractable, for every material:** the *only* two tiles with a
non-rectangular silhouette are **Layer 1's top** (Left/Right slope only toward their open
outer edge; Mid is mechanically flat and repeat-safe; Peak alone is a symmetric dome — the
surface material still fills ~70-85% of the cell's height even at an open edge) and
**Layer 4's bottom** (a jagged/irregular exposed silhouette hanging into open air — what it's
*made of* is the one thing that's genuinely material-specific; see each instantiation's Layer
4 entry). Every other edge — L1's bottom, L2/L3's top and bottom, L4's top, and every
Left/Right side at every layer — is a flat, full-height cut, differentiated from its neighbor
only by color/texture, never by shape. This is what guarantees any two tiles at any layer can
sit side by side (or stack) with no gaps, and it's why 13 tiles cover every case instead of a
full corner/edge blob set.

**13 tiles per material, with geometry seeded from a deterministic coded guide, then
composited by `Tools/compose_hill_atlas.py`.** The preferred first pass generates the 12
non-Peak tiles as one guide-conditioned 3x4 image, slices it, and generates Peak separately.
Targeted per-tile regeneration remains the fallback for any cell that drifts. Naming
convention: `terrain_<material>_hill_L<1-4>_<left|mid|right>.png`, plus one
`terrain_<material>_hill_L1_peak.png`, saved under `Generated/<Material>HillSource/`.

Shared prompt scaffold (every instantiation below fills in the bracketed parts):
> Hand-painted storybook game texture, watercolor-and-ink feel, bold dark-brown outlines,
> limited cheerful beach palette (per this doc's Style Lock). Orthographic side view, flat
> lighting, no baked directional shadow. This single square image is exactly ONE tile of a
> larger [material] hill cross-section system — do not draw a grid, multiple tiles, or
> repeat the motif within the canvas. No white sticker border, no text.
>
> [Tile-specific: Layer N, POSITION. Material/texture/palette description. Which edges are
> open-to-air vs. flat-cut-against-a-neighbor, per the geometry rule above.]
>
> Keep every one of the 13 [material]-hill tile images at the exact same pixel width and
> height as each other (any resolution is fine as long as all 13 match) so they can be
> composited into a uniform grid afterward.

**Why code owns the grid, not the image model:** the existing `terrain_beach_atlas.png`
(1536×1024, sliced 7×6 per `AutotileAtlas.cs`) doesn't even divide evenly — 1536/7 and
1024/6 are both non-integers — which is almost certainly why the last hand-drawn attempt at
an atlas came out unequally divided. Diffusion models do not reliably infer mechanical cell
boundaries from prose. `Tools/generate_hill_guide.py` creates an exact 3:4 guide with square
cells, fixed row boundaries, repeat-safe surface geometry, and guide-only cyan construction
lines. The image model paints against that seed; `slice_hill_grid.py` then rejects any source
that is not still an exact 3:4 sheet of square cells. `compose_hill_atlas.py` remains the
deterministic final compositor.

**Pipeline for a new material:** generate the coded guide, use it as the geometry reference
for a 12-cell image-generation pass, validate/slice into `Generated/<Material>HillSource/`,
generate the one Peak tile, then run
`python3 Tools/compose_hill_atlas.py --material <material>` to produce
`Generated/terrain_<material>_hill_atlas.png` (a guaranteed-uniform 4-row × 4-col sheet — row
= Layer 1-4, col = Left/Mid/Right/Peak; the 3 cells at rows 2-4 col 4 are intentionally left
blank/transparent, since only Layer 1 has a Peak variant). `HillAutotile.cs`
(`Scripts/MapCreation/Data/`) is the pure-C# classifier + atlas-cell lookup — it's already
material-agnostic (works on any `AutotileGroup` whose neighbors it's asked to probe), so a
new material needs no code changes there. Wiring a material into `GridView`'s renderer
(mirroring how `AutotileAtlas` is wired today) and registering its `TileRegistry` entry are
left for once that material's reference atlas exists to check the result against — see
`HillAutotile.cs`'s header comment for the exact next step.

**Second disclosed autotiling exception (see `Docs/MapCreation.gdd` §2.5):** like the
existing 2-state ground lookup, this is editor/authoring-time only, not a runtime bitmask
autotiler — it's a side-view vertical-stratification model, not generic Wang/blob corner
autotiling, so it doesn't compete with the eventual Godot `TileSet` Terrain runtime path.
Applies to every material instantiated below, not just the first one.

### Sand hill (instantiation, v0.6.13, spec locked — 13-tile atlas/editor wiring landed v0.6.16)

Follows the base template above exactly (13 tiles, same classification/geometry rules).
Materials table — the only thing this instantiation adds:

| Layer | Material / palette | Left/Right side treatment |
|---|---|---|
| 1 (surface) | Fine pale-gold soft sand (#E8C878-ish), faint grain texture | Slopes down toward the open edge (sand still fills ~70-85% of cell height at the lowest point); Peak domes symmetrically on both open sides |
| 2 (upper-mid) | Coarser, denser tan sand — visible larger grains, a few tiny embedded pebbles, slightly darker ochre shading | Flat vertical cut (no slope), textured as a natural rough exposed sand face |
| 3 (core) | Denser, coarser, greyer-tan sand — more visibly embedded stones/pebbles, craggier texture | Flat vertical cut, rough natural exposed-rock-in-sand face |
| 4 (base) | Dense grey-brown rock/stone, angular and sharper-edged than Layer 3; bottom silhouette is jagged sharp rock points hanging into open air (roughly 60-80% coverage, transparent gaps between points) | Flat vertical cut (same no-slope convention), rough rocky exposed face |

#### Generation strategy: coded geometry guide first

Text alone is not the source of truth for atlas geometry. Generate the deterministic guide:

```bash
python3 Tools/generate_hill_guide.py --material sand --cell-size 384
```

This writes `Generated/Guides/terrain_sand_hill_guide.png`: a 1152x1536 exact 3:4
canvas containing twelve 384x384 cells, plus the square
`terrain_sand_hill_L1_peak_guide.png`. Cyan lines are construction overlays only. Feed this
guide to the image model as the **geometry reference**, and feed
`Docs/Art/References/sand_tile_pixel_style_reference.png` only as a **style/material
reference**. The style reference's 274x444 proportions are invalid and must never influence
the output geometry. The guide's solid fills and scratch marks communicate the intended
surface, grain, pebble, core, and rock regions; the model replaces them with finished art.

> Image 1 is the binding geometry guide. Preserve its exact 3-column x 4-row structure,
> exact 3:4 canvas, square cell proportions, surface silhouettes, and layer locations.
> The cyan grid is construction markup only: remove it completely from the finished art.
> Image 2 is style/material reference only. Borrow its compact 2D-platformer watercolor
> texture, warm sand palette, small grains, embedded rounded stones, and dark-brown ink;
> ignore its layout, spacing, number of tiles, and incorrect aspect ratio.
>
> Columns (left to right): LEFT edge variant · MID (interior) variant · RIGHT
> edge variant. Rows (top to bottom): Layer 1 surface (fine pale-gold soft sand,
> #E8C878-ish, faint grain) · Layer 2 upper-mid (coarser denser tan sand, larger
> grains, a few pebbles, darker ochre) · Layer 3 core (denser, coarser, greyer-tan
> sand, more visible stones, craggier) · Layer 4 base (dense grey-brown rock,
> angular, sharper-edged than Layer 3).
>
> In Layer 1, LEFT slopes only toward its open left edge and reaches MID at MID's fixed
> top height. MID's top is mechanically flat from its first pixel column to its last;
> repeating MID side by side must form one level platform with no wave, dome, rise, or dip.
> RIGHT mirrors LEFT. Rows 2-4 have full-height flat vertical outer cuts. MID is fully
> interior. Preserve all guide edge heights exactly.
>
> Every layer change lands exactly on a guide row boundary. Blend color and texture
> naturally across that boundary after removing the cyan line, but never move or curve the
> boundary. The only non-rectangular silhouettes are Layer 1 Left/Right's outer slopes and
> Layer 4's guide-defined jagged bottom. There is no broad dome across the sheet.
>
> Hand-painted storybook watercolor-and-ink style, bold dark-brown outlines,
> limited cheerful beach palette, orthographic side view, flat lighting, no
> baked directional shadow, no white sticker border, no text. Use a flat
> `#ff00ff` chroma-key background only where the art calls for open air (above
> Layer 1's sloped top, between Layer 4's jagged rock points) — everywhere else
> is fully opaque material.

If the model borrows dark horizontal ledges from the style reference, run one constrained
edit with the painted sheet as the edit target and the coded guide still attached:

> Change only the three internal row-to-row transitions: remove every dark-brown ridge,
> ledge, lip, and outline there. Make each transition a flat seamless watercolor material
> blend at the exact square-cell boundary. Preserve the 3:4 canvas, twelve square cells,
> repeat-safe flat Layer-1 Mid, outer slopes, textures, side faces, and jagged bottom.

Save non-destructively with a revision suffix (the current accepted candidate is
`terrain_sand_hill_combined_v3.png`), then validate and slice:

```
python3 Tools/slice_hill_grid.py terrain_sand_hill_combined_v3.png --material sand
python3 Tools/compose_hill_atlas.py --material sand --preview
```

Before production composition, remove the flat `#ff00ff` key from the accepted combined sheet
and Peak render with the image-generation skill's chroma-key helper (soft matte + despill).
Slice the resulting RGBA combined sheet, resize the RGBA Peak to the same cell size, and save
all 13 files under `Generated/SandHillSource/`.

`slice_hill_grid.py` refuses an imperfect aspect ratio or non-square cells instead of
silently cropping them, then writes the 12 individually-named non-Peak files. The separately
generated Peak completes the source set. `compose_hill_atlas.py`
leaves Peak blank only during an explicitly incomplete 12-tile test. Open the `--preview`
output and look at every zero-gap boundary.

**Fallback if the combined image doesn't hold together:** you don't have to
redo all 12. Crop the specific tile that's wrong out of the sliced result (or
out of the combined image directly) and hand it back to the AI as a reference
image with a targeted instruction — "redo this one tile, keep the same
material/color as the reference, fix: <what's wrong>" — rather than a blind
independent regeneration. The per-tile prompt table below is exactly the
per-tile spec to pair with that reference-guided redo (or to fall back to
fully individual generation for all 13, Peak included, if the combined-image
approach doesn't pan out at all).

Full per-tile prompts (prefix + tile-specific + suffix, per the base template scaffold),
filenames under `Generated/SandHillSource/`:

| # | Filename | Layer / Position | Tile-specific prompt |
|---|---|---|---|
| 1 | `terrain_sand_hill_L1_left.png` | 1 / Left | Layer 1, LEFT edge. Fine pale-gold soft sand (#E8C878-ish), faint grain texture. The surface slopes gently down toward the LEFT edge, which is open to air; sand still fills ~70-85% of the cell's height at the lowest point. The RIGHT edge is a flat vertical cut at near-full sand height (butts against a Mid tile). Bottom edge is a flat horizontal cut (sits on Layer 2). |
| 2 | `terrain_sand_hill_L1_mid.png` | 1 / Mid | Layer 1, MID. Same soft pale-gold sand. Top surface is nearly flat with only very subtle undulation for texture — no directional slope. Both LEFT and RIGHT edges are flat vertical cuts at the same near-full sand height as tile 1's un-sloped edge, so it tiles seamlessly against Left/Right/Mid neighbors. Bottom edge flat (sits on Layer 2). |
| 3 | `terrain_sand_hill_L1_right.png` | 1 / Right | Layer 1, RIGHT edge. Mirror of tile 1: slopes down toward the RIGHT edge (open to air), LEFT edge flat vertical cut at full sand height. Bottom edge flat. |
| 4 | `terrain_sand_hill_L1_peak.png` | 1 / Peak | Layer 1, PEAK (isolated single-width mound tip). Soft pale-gold sand domes up in the middle and slopes down symmetrically to BOTH the left and right edges, both open to air; sand still fills ~70-85% of height at each edge (same minimum as tiles 1/3). Bottom edge flat (sits on Layer 2). |
| 5 | `terrain_sand_hill_L2_left.png` | 2 / Left | Layer 2, LEFT edge. Coarser, denser tan sand than Layer 1 — visible larger grains, a few tiny embedded pebbles, slightly darker ochre shading. LEFT edge is a flat vertical cut (no slope) down to open air, but textured as a natural rough exposed sand face (subtle unevenness/darker shading), not a smooth plane. RIGHT edge flat, full width (butts a Mid tile). Top edge flat, colour-blends into Layer 1's flat bottom (no seam). Bottom edge flat (sits on Layer 3). |
| 6 | `terrain_sand_hill_L2_mid.png` | 2 / Mid | Layer 2, MID. Same coarse tan sand. Both LEFT and RIGHT edges are flat vertical cuts at full width, no exposed-face texture needed (fully surrounded by more Layer 2). Top/bottom edges flat, matching tiles 5/7's top/bottom. |
| 7 | `terrain_sand_hill_L2_right.png` | 2 / Right | Layer 2, RIGHT edge. Mirror of tile 5. |
| 8 | `terrain_sand_hill_L3_left.png` | 3 / Left | Layer 3, LEFT edge. Denser, coarser, greyer-tan sand than Layer 2 — more visibly embedded stones/pebbles, craggier texture. LEFT edge flat vertical cut (no slope), rough natural exposed-rock-in-sand face. RIGHT edge flat, full width. Top edge flat, blends into Layer 2's bottom. Bottom edge flat (sits on Layer 4). |
| 9 | `terrain_sand_hill_L3_mid.png` | 3 / Mid | Layer 3, MID. Same dense/coarse material. Both sides flat full-width cuts, no exposed texture. |
| 10 | `terrain_sand_hill_L3_right.png` | 3 / Right | Layer 3, RIGHT edge. Mirror of tile 8. |
| 11 | `terrain_sand_hill_L4_left.png` | 4 / Left | Layer 4, LEFT edge. Dense grey-brown rock/stone, angular and sharper-edged than Layer 3. Top edge flat, blends into Layer 3's bottom (no seam). LEFT edge flat vertical cut (no slope, same convention as L2/L3), rough rocky exposed face. RIGHT edge flat, full width. BOTTOM: jagged sharp rock points/protrusions hang down into open air — irregular, craggy silhouette filling roughly 60-80% of the bottom band, NOT a flat cut, with transparent gaps between the points. |
| 12 | `terrain_sand_hill_L4_mid.png` | 4 / Mid | Layer 4, MID. Same rock material. Both LEFT and RIGHT edges flat full-width cuts (fully surrounded). Top flat, blends into Layer 3. BOTTOM: same jagged exposed-rock silhouette as tile 11. |
| 13 | `terrain_sand_hill_L4_right.png` | 4 / Right | Layer 4, RIGHT edge. Mirror of tile 11. |

### Adding a new material (e.g. grass hill)

1. Copy the materials table above, replace each layer's description (a grass-capped hill
   would plausibly reuse Layer 4 = rock unchanged, Layer 2/3 = soil/dirt, Layer 1 = grass —
   but that's a design call for whoever authors it, not dictated by this template).
2. Write the 13 tile-specific prompt cells the same way: geometry phrase from the base
   template's per-position rule (which edges are open/flat-cut) + this material's texture.
3. Generate its coded guide with `generate_hill_guide.py`, use that as the binding geometry
   reference, save validated slices under `Generated/<Material>HillSource/`, then run
   `compose_hill_atlas.py --material <material>`.
4. `HillAutotile.cs` needs no changes; wiring `GridView`/`TileRegistry` is the same
   next-step as Sand's, per that file's header comment.
