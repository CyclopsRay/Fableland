# Hand-off — `vk-art-kit` (the Vanilla Kingdom's object art for the v0.14 map pool)

Branch `claude/vk-art-kit-aaf05d`, cut from the integrator's v0.14.1 (`fd89f20`). Commits are
unversioned; the integrator applies the version trio, `KNOWLEDGE.md`, `Migration.md`,
`HANDOFF.md` from this file. The task: the catalogue of `Docs/VanillaKingdomMaps.gdd` §4 as keyed
sprites at 64 px/m in `Assets/Objects/VanillaKingdom/<name>.png` with `<name>.art.json` sidecars,
and backdrop layer sets for the new areas. The engine session (`map-objects`) turns the sidecars
into `.object.json` kinds (format note also in the group's shared notes folder,
`vk-art-kit-sidecars.md`).

## Where it stands (2026-11-30, ~07:45 local)

| Step (GDD §6 step 2) | State |
|---|---|
| Area concepts | **approved** by the owner ("Approve all four"): `VKC-VK-BEACH-A`, `-HILL-A`, `-ORCHARD-A`, `-GARDEN-A` |
| 1. Beach (S1) | **done, sent** — 22 objects; backdrop set `Beach` + ground `ground.vk_sand` |
| 2. Windmill hill (H1) | **done, sent** — windmill (+ `sails` part), umbrella pine, cypress, miller's hut, grain sacks; backdrop set `Hill` |
| 3. Lower town (L1, L2) | **done, sent** — 18 objects (3 pitched cottages, 2 flat, 2 two-storey houses, 2 washing lines, upturned boat, net frame, 2 crab pots, 2 awning stalls, 2 market stalls, fountain + `jet` part) |
| 4. Orchard (L3) | **done, sent** — farmhouse, 3 pomegranate trees + the fruit, 2 walls, hay cart, well; backdrop set `Orchard` |
| 5. Upper city (H2, H3) | **done, sent** — bell tower (+ `bell` part, toll trigger), 3-storey and pitched 2-storey houses, colonnade (3 bays + a 1-bay module), pergola, 2 orange pots, canal bridge, 40° stair |
| 6. Harbour (S2) | **done, sent** — harbour house, crates, bollard, barrels, crane (+ `trolley` and `net` parts), rowing / fishing / sail boats (bob), lighthouse on its rock |
| 7. Garden (B2) | **done, sent** — gazebo, 2 hedges, 2 topiaries, rose arch, garden fountain, balustrade; backdrop set `Garden` |

**81 objects** (87 PNGs with the 6 parts, 23 MB) in `Assets/Objects/VanillaKingdom/`. Four backdrop
sets in `Assets/Sprites/Tiles/VanillaKingdom/Backdrop/{Beach,Hill,Orchard,Garden}/` (Sky 0.02,
Far 0.06, Middle 0.2; reflections ripple, the sea moves), registered as
`VanillaKingdom{Beach,Hill,Orchard,Garden}TileSet` in `TileRegistry.cs`. `dotnet build`: 0 warnings,
0 errors. The grass and terrace grounds followed on 2026-12-01 (section below); the `castle` row of §4 was already art (v0.13.2).

**Tools:** `Tools/realm_art/vk_objects.py [kit …] [--sheet DIR]` rebuilds every object from the
originals (deterministic) and writes a cut sheet per kit; `Tools/realm_art/vk_areas.py [area …]
[--export] [--sheet DIR]` builds the four backdrop sets (and the sand). Prompts:
`Tools/realm_art/vk_objects_prompts.json` (`kept` says which sheet is used).

## The sidecar (`<name>.art.json`)

`kind` (catalogue id), `category`, `sprite`, `sizePx`/`sizeM` (the sprite's pixels at 64 px/m),
`pivotPx` (in the sprite, origin top-left: the middle of the base), `frame` (every point below is
**px from the pivot, +x right, +y down**), `colliders` (role `oneway` / `solid` / `soft` / `hazard` /
`screen` / `trigger`; geometry `polyline` / `polygon` / `ellipse` with `centre`+`radii`; `tags`;
`heightM` = metres above the base; `behaviour`: springboard `launchM`, temporary perch, shake →
fruit, toll; `tuning` for soft volumes), `parts` (own `sprite`, `pivotPx`, `at` = the part's pivot
in the kind's frame, `motion`, own `colliders`), `motion` (boats: bob), `sockets` (`goal`,
`protect`, `item`, `destroy`, `nest`, `fruit_n`, `attach:<name>`), `notes` (what code changed and
what to check), `provenance` (sheet, piece, box, scale, input picture, model, time, credits, the
prompt as typed). Colliders are measured on the art by rules (top profiles, roof slopes with
chimneys lifted out, solid heightfields, the first full-width row of a flat roof, railing bands
for balconies, column runs for screens) — a head start for the collider studio
(`MapObjects.gdd` §11), not a final word: the notes say where to look.

## Differences from the GDD's numbers (the builder fits; listed so the design can follow)

Windmill balcony 10.3 m above the tower's foot (16.3 on the 6 m plateau; GDD 19), hub 14.9 m (21 ✓);
lifeguard deck 6.0 ✓, roof 10.6 (GDD 9.5; stilts stretched ×1.24, still above the tsunami line);
lounger seat 1.41 ✓ (legs stretched ×2.16); umbrella 4.25 m wide (GDD 3); sandcastles 1.7–1.8 m
wide (2.5); dune rocks 5.4 m wide; cottages' ridges 5.6 / 5.9 / 6.5 m ✓; fountain dish 4.95 m
(4); bell tower ledge 16.75, eave ring 22.3, dome 27 (18 / 24 / 26.6); 3-storey balconies 4.5 and
8.6 (5 / 9.5); colonnade gallery 4.84 (5.5) and its art is ONE storey with a balustrade on top (the
GDD's roof terrace at 11 m would be a second module on top); sailboat crow's nest 11.8 (9);
lighthouse gallery 14.8 (11); the washing lines came with their own posts.

## The grass and terrace grounds (2026-12-01)

The owner approved them ("make the ground"), asking that they "concatenate and have edge
performance, like tiles in those 2d scroll games". Branch fast-forwarded to v0.14.7 (`3b19a90`) first.

- **Two materials, one sheet each** (GPT Image 2.5, image-to-image): `VKC-VK-GROUND-GRASS` from
  HILL-A (two side-on slabs on magenta: a sunlit grass lip over ochre soil with pale stones) and
  `VKC-VK-GROUND-TERRACE` from TOWN-B (two slabs, returned transparent: a limestone coping over a
  whitewashed wall on a stone footing). Both kept on the first roll.
- **`Tools/realm_art/vk_grounds.py`** cuts each into a `layered_hill_strip` atlas exactly like
  `ground.vk_sand` / `vkt_quay` (`aikit.slab_atlas`: L1 cap · L2 · L3 body · L4 underside, 4 groups ×
  Left/Mid/Right/Peak from one continuous slab, boundary-neutral rows, edges as overlays), checks
  that the cap is the lightest value (grass 0.80 against a body p95 of 0.41; terrace 0.92 against
  0.71; it would lift the cap with `light_cap` if not), and builds a **1:2 slope block** per
  material (§2.3a: two rows of the body, the L1 cap sheared up the ramp, cap and body made periodic
  over the block's 4 m so blocks chain with no joints; footprint 4 × 4 cells, `run 4, rise 2,
  solidRows 2` like `ground.kh_slope`).
- **Tiles:** `ground.vk_grass` "Hill Grass" (`terrain.vk_grass`, body #875B2F),
  `ground.vk_grass_slope`, `ground.vk_terrace` "Terrace Stone" (`terrain.vk_terrace`, #BFA690),
  `ground.vk_terrace_slope` "Terrace Ramp" — in `Assets/Sprites/Tiles/VanillaKingdom/Ground/`, the
  generated class `VanillaKingdomGroundTileSet`, registered in `TileRegistry.cs`.
- **Maps** (`Tools/realm_maps/build_vk_maps.py`, rebuilt): grass for H1, L3, B2 and B2c (was the
  look-B `ground.grass`), terrace for H2 and H2c (was `ground.vkc_walk`). The slope blocks are not
  placed yet: H1's "1:2 slopes up to the plateau" are still steps — a map change for the map session.
- **Checks:** `dotnet build` 0/0; under a scratch HOME after `--import`: `MapContentCheck` OK (3419 checks,
  344 tile kinds), `RunWalkCheck` OK (2163 checks, 8 worlds), `BossFightCheck` OK (298 checks, 13 bosses),
  `ObjectEditorCheck` OK (90 checks).
- **Sent to the owner:** the test strip (both grounds: two-row floor, four-deep step, peak,
  one- and two-row ledges, three slope blocks onto a plateau) and the six rebuilt maps
  (`Tools/render_map_preview.py`, 16 px/m).

## Credit ledger (Tripo Studio web, GPT Image 2.5, 1 image, 20 credits each)

Counter 1080 at the start (2026-11-30 06:15 local) → 80 that night; on 2026-12-01 the account showed
**280** (the monthly plan seems to have refreshed) → **240** after the two grounds. **52 images, 1,040
credits** in all;
44 used, 6 spare or unused. The owner allowed every download of this session's Tripo pictures at
once (2026-11-30).

| time | id | input | aspect | kept |
|---|---|---|---|---|
| 06:16 | VKC-VK-BEACH-A | TOWN-A | 16:9 | yes |
| 06:17 | VKC-VK-HILL-A | TOWN-B | 16:9 | yes |
| 06:18 | VKC-VK-GARDEN-A | CASTLE-A | 16:9 | yes |
| 06:18 | VKC-VK-ORCHARD-A | TOWN-B | 16:9 | yes |
| 06:48 | VKC-VK-BEACH-CLOUDS | BEACH-A | 16:9 | no / spare |
| 06:48 | VKC-VK-BEACH-PALMS | BEACH-A | 16:9 | yes |
| 06:48 | VKC-VK-BEACH-PROPS | BEACH-A | 16:9 | yes |
| 06:48 | VKC-VK-BEACH-TOWER | BEACH-A | 16:9 | no / spare |
| 06:49 | VKC-VK-BEACH-FAR | BEACH-A | 16:9 | no / spare |
| 06:49 | VKC-VK-BEACH-MIDDLE | BEACH-A | 16:9 | yes |
| 06:49 | VKC-VK-BEACH-SAND | BEACH-A | 16:9 | yes |
| 06:49 | VKC-VK-BEACH-SKY | BEACH-A | 16:9 | yes |
| 06:49 | VKC-VK-HILL-MILL | HILL-A | 9:16 | yes |
| 06:50 | VKC-VK-HILL-PROPS | HILL-A | 16:9 | yes |
| 06:50 | VKC-VK-HILL-SAILS | HILL-A | 1:1 | yes |
| 06:52 | VKC-VK-BEACH-CLOUDS-B | BEACH-A | 16:9 | yes |
| 06:52 | VKC-VK-BEACH-PALMS-B | BEACH-A | 16:9 | yes |
| 06:52 | VKC-VK-BEACH-ROCKS | BEACH-A | 16:9 | yes |
| 06:52 | VKC-VK-BEACH-TOWER-B | BEACH-A | 9:16 | yes |
| 06:53 | VKC-VK-BEACH-FAR-B | BEACH-A | 16:9 | yes |
| 06:57 | VKC-VK-BEACH-PALMS-C | HILL-A | 16:9 | no / spare |
| 06:57 | VKC-VK-BEACH-ROCKS-B | HILL-A | 16:9 | no / spare |
| 06:57 | VKC-VK-BEACH-TOWER-C | HILL-A | 9:16 | no / spare |
| 07:08 | VKC-VK-LOW-COTTAGES | TOWN-A | 16:9 | yes |
| 07:17 | VKC-VK-LOW-HOUSES | TOWN-A | 16:9 | yes |
| 07:18 | VKC-VK-CITY-BELL | TOWN-B | 9:16 | yes |
| 07:18 | VKC-VK-LOW-FOUNTAIN | CITY-A | 16:9 | yes |
| 07:18 | VKC-VK-LOW-PROPS | TOWN-A | 16:9 | yes |
| 07:18 | VKC-VK-LOW-STALLS | TOWN-A | 16:9 | yes |
| 07:18 | VKC-VK-ORCH-FARM | ORCHARD-A | 16:9 | yes |
| 07:18 | VKC-VK-ORCH-PROPS | ORCHARD-A | 16:9 | yes |
| 07:18 | VKC-VK-ORCH-TREES | ORCHARD-A | 16:9 | yes |
| 07:19 | VKC-VK-CITY-ARCADE | CITY-A | 16:9 | yes |
| 07:19 | VKC-VK-CITY-HOUSES | CITY-A | 16:9 | yes |
| 07:19 | VKC-VK-CITY-PROPS | CITY-A | 16:9 | yes |
| 07:19 | VKC-VK-HARB-BOATS | TOWN-A | 16:9 | yes |
| 07:19 | VKC-VK-HARB-CRANE | TOWN-A | 16:9 | yes |
| 07:19 | VKC-VK-HARB-HOUSE | TOWN-A | 16:9 | yes |
| 07:20 | VKC-VK-GARD-GAZEBO | GARDEN-A | 1:1 | yes |
| 07:20 | VKC-VK-GARD-PROPS | GARDEN-A | 16:9 | yes |
| 07:20 | VKC-VK-HARB-LIGHT | TOWN-A | 9:16 | yes |
| 07:20 | VKC-VK-HILL-FAR | HILL-A | 16:9 | yes |
| 07:20 | VKC-VK-HILL-MIDDLE | HILL-A | 16:9 | yes |
| 07:20 | VKC-VK-HILL-SKY | HILL-A | 16:9 | yes |
| 07:20 | VKC-VK-ORCH-SKY | ORCHARD-A | 16:9 | yes |
| 07:21 | VKC-VK-GARD-FAR | GARDEN-A | 16:9 | yes |
| 07:21 | VKC-VK-GARD-MIDDLE | GARDEN-A | 16:9 | yes |
| 07:21 | VKC-VK-GARD-SKY | GARDEN-A | 16:9 | yes |
| 07:21 | VKC-VK-ORCH-FAR | ORCHARD-A | 16:9 | yes |
| 07:21 | VKC-VK-ORCH-MIDDLE | ORCHARD-A | 16:9 | yes |
| 10:02 (12-01) | VKC-VK-GROUND-GRASS | HILL-A | 16:9 | yes |
| 10:02 (12-01) | VKC-VK-GROUND-TERRACE | TOWN-B | 16:9 | yes |

## Caveats learnt (for `KNOWLEDGE.md`, symptom → rule → why)

- **"Black with a halo" is a transparent PNG, not a failure (corrects the earlier caveat).**
  Symptom: free sheets looked black with glowing halos in Tripo's page and in the previews and were
  re-rolled — six times here; earlier sessions marked `VKC-VK-CASTLE-TOWER`, `-CASTLE-NEAR`,
  `-CASTLE-NEAR-B`, `-TOWN-FORE`, `-WATERHOUSES` "no" for the same look. Rule: read the original's
  alpha before re-rolling — GPT Image 2.5 often returns RGBA with alpha 0 behind the pieces (paint at
  alpha ~0.98, the halo's colour in alpha 1/255); `vk_objects.sheet` takes that alpha as the matte.
  Why: the page and the JPG preview drop the alpha and show the colour left in clear pixels. The
  five older sheets are RGBA with ~0.6 of their pixels clear: usable. `fetch_tripo_images.py` now
  previews a transparent original on a checkerboard (`preview_rgb`).
- **A background tab of the pane stalls page scripts.** Symptom: scripts that waited with
  `setTimeout` hung for minutes, the history list stopped loading older entries, a batch stalled
  half-submitted. Rule: check `document.visibilityState`; if `hidden`, open the page in a new tab of
  the pane (it came up `visible`) and close the stale one. Why: hidden pages get chained timers
  throttled to once a minute and no rendering, so lazy lists (IntersectionObserver) never load.
- **A promo pop-up blocks Generate.** Symptom: the click did nothing; a "Black Friday" dialog was
  open. Rule: close any `[role=dialog]` "Close" before each submission (`__vkClosePop`).
- **Harvesting free sheets by their first words takes the wrong entry** (they all start with the
  green-key sentence): match a phrase unique to the sheet (`__vkHarvest2([[id, phrase]])`).
- **A sequence of submissions in one JS call times out** (the tool's 45 s): start it detached
  (`(async () => {…})()`) logging to `window.__vkLog…`, return at once, read the log later.
- **Prompts written once:** the page script carries the prompt templates; the recipe is filled from
  the session transcript (the tool call's text / the page's echo, parsed with `raw_decode`), so the
  same text is never typed twice and its length is checked against the recipe.
- **Attaching an input picture twice:** dispatch `change` only, poll for exactly one `blob:`
  thumbnail; to swap, click each thumbnail's close button (`div[class*="i-tripo:close"]`) first.
- **An aspect button toggles:** click only when its `data-state` is not `on`.
- **A history picture fetched once came back as 2.4 KB of XML:** fetch `img.src` with
  `cache: 'no-store'`, check the size. Old input pictures are also in reach as the full-size
  `input.png` of any entry that used them (`/tripo-studio/…/input.png`, 1792×1024).

## Open questions for the owner

- The windmill's balcony sits 4.6 m under the hub (the GDD had 2 m) — keep the art's, or should the
  builder move the claim / wonder point?
- The lounger's legs were lengthened so its seat is crab-safe at 1.4 m — does it read as a lounger?
- The colonnade came back one storey with a balustrade on top: is a second module on top (for the
  11 m roof terrace) fine, or should I paint a true two-storey colonnade (credits: 80 left)?
- H1's slopes: lay the new `ground.vk_grass_slope` blocks for the GDD's 1:2 slopes (now steps)?
