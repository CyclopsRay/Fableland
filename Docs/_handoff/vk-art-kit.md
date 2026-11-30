# Hand-off — `vk-art-kit` (the Vanilla Kingdom's object art for the v0.14 map pool)

Branch `claude/vk-art-kit-aaf05d`, cut from the integrator's v0.14.1 (`fd89f20`). Commits are
unversioned; the integrator applies the version trio, `KNOWLEDGE.md`, `Migration.md`,
`HANDOFF.md` from this file. The task: the catalogue of `Docs/VanillaKingdomMaps.gdd` §4 (rows
*new* / *cut from …*) as keyed sprites at 64 px/m in `Assets/Objects/VanillaKingdom/<kind>.png`
with `<kind>.art.json` sidecars; backdrop layer sets for the new areas. The engine session
(`map-objects`) turns the sidecars into `.object.json` kinds.

## Where it stands

| Step (GDD §6 step 2) | State |
|---|---|
| Area concepts | **approved by the owner** (2026-11-30, "Approve all four"): `VKC-VK-BEACH-A`, `-HILL-A`, `-ORCHARD-A`, `-GARDEN-A` |
| 1. Beach kit (S1) | **objects cut, measured, sent** — 22 objects (below). Layer runs made (`-SKY`, `-FAR-B`, `-MIDDLE`, `-SAND`), **not yet exported** as a backdrop set / `ground.vk_sand` |
| 2. Windmill (H1) | **objects cut, measured, sent** — windmill (tower + cap + hub balcony + the sails part), umbrella pine, cypress, miller's hut, grain sacks. Hill backdrop runs not made yet |
| 3. Cottages, washing lines, stalls, fountain | not started |
| 4. Orchard (L3) | concept approved; objects not started |
| 5. City houses, colonnade, bell tower, terraces | not started |
| 6. Harbour at near scale (S2) | not started |
| 7. Garden (B2) | concept approved; objects not started |

**Tool:** `Tools/realm_art/vk_objects.py [beach] [hill] [--sheet DIR]` rebuilds every object from
the originals (deterministic) and writes a cut sheet per kit (colliders drawn on). Prompts:
`Tools/realm_art/vk_objects_prompts.json` (`kept` says which sheet is used).

## The sidecar (`<name>.art.json`) — for the engine session

`kind` (catalogue id), `category`, `sprite`, `sizePx`/`sizeM` (the sprite's pixels at 64 px/m),
`pivotPx` (in the sprite, origin top-left: the middle of the base), `frame` (every point below is
**px from the pivot, +x right, +y down** — the `.object.json` frame), `colliders` (role `oneway` /
`solid` / `soft` / `hazard`, geometry `polyline` / `polygon` / `ellipse` (`centre`, `radii`),
`tags`, sometimes `heightM` (metres above the base, for checking reaches) and `behaviour`),
`parts` (own `sprite`, `pivotPx`, `at` = the part's pivot in the kind's frame, `motion`, own
`colliders` in the part's frame), `sockets` (`goal`, `protect`, `item`, `destroy`, `attach:<name>`;
an attach socket on a part is `{"part": …, "at": …}`), `notes` (what code changed: stretched legs,
stilts), `provenance` (sheet, piece, box in the sheet, scale, input picture, model, time, credits,
the prompt as typed).

## What was made (measured on the art)

| Object | Size (m) | Colliders (heights above the base) | Note |
|---|---|---|---|
| `sun_lounger` | 3.5 × 2.2 | one-way seat 1.41 `crabSafe`, backrest | legs stretched ×2.16 to lift the seat to the catalogue's 1.4 m |
| `beach_umbrella` | 4.25 × 3.2 | one-way canopy (the dome's profile) top 3.2 | wider than the catalogue's 3 m (fitted to the height) |
| `log_bench` | 2.0 × 0.66 | one-way seat | |
| `campfire` + part `flame` | 2.5 × 1.1 (+ flame 1.3) | hazard box (logs + flame) `FireHazard` | flame part: `flicker` |
| `sandcastle`, `sandcastle_big` | 1.7 / 1.8 × 1.6 | solid heightfield | destroy socket |
| `lifeguard_tower` | 5.3 × 10.6 | one-way deck 6.0 (the floor boards), one-way roof (ridge 10.58) | stilts stretched ×1.24 so the deck is 6 m; the roof is above the tsunami line (h 9) |
| `rocks_shore`, `breakwater` | 5.4 × 3.0 · 4.4 × 6.5 | solid heightfield (grass blades smoothed out) | |
| `beach_grass` | 1.9 × 1.4 | — | decoration |
| `palm_coconut` (+ `_lean_l`, `_lean_r`, and three `_b` variants) | ~5.4 × 10 | soft crown ellipse, ~6.0–10 m | pivot at the trunk's foot |
| `cloud_s/_m/_l` (+ `_b` each) | 4 / 5 / 6 × 1–1.6 | one-way top (smoothed arc), `behaviour: temporary 1.5 s / 4 s` | drift is the map's |
| `windmill` + part `sails` | 11.2 × 20 (sails 26 × 26) | one-way balcony 10.27, solid tower under it, solid cap (round); sails: 4 soft quads `sail, carry` | hub 14.9 m up (the map's 15); claim sockets on the sails 12 m out; rotate −20°/s |
| `umbrella_pine` | 10.75 × 14 | soft crown 9.8–14 | |
| `cypress` | 3.3 × 15 | soft crown 1.3–15 | |
| `miller_hut` | 5.2 × 4.5 | one-way roof (the roof's own columns), ridge 4.48 | |
| `grain_sacks` | 2.4 × 1.4 | solid heightfield | destroy socket |

**Differences from the GDD's numbers** (the builder fits; listed so the design can follow):
the windmill's balcony is 10.3 m above the tower's foot (16.3 m above the floor on the 6 m
plateau; the GDD has 19 m, the hub stays at 21 m); umbrella 4.25 m wide; sandcastles 1.7–1.8 m
wide; the dune rocks 5.4 m wide; the lifeguard roof 10.6 m (deck 6 m).

## Credit ledger (Tripo Studio web, GPT Image 2.5, 1 image, 20 credits each)

Counter 1080 at the start (2026-11-30 06:15 local).

| id | time | input | aspect | kept |
|---|---|---|---|---|
| VKC-VK-BEACH-A | 06:16 | TOWN-A | 16:9 | yes (approved) |
| VKC-VK-HILL-A | 06:17 | TOWN-B | 16:9 | yes (approved) |
| VKC-VK-ORCHARD-A | 06:18 | TOWN-B | 16:9 | yes (approved) |
| VKC-VK-GARDEN-A | 06:18 | CASTLE-A | 16:9 | yes (approved) |
| VKC-VK-BEACH-PROPS | 06:48 | BEACH-A | 16:9 | yes |
| VKC-VK-BEACH-TOWER | 06:48 | BEACH-A | 16:9 | spare (transparent; read as black at first) |
| VKC-VK-BEACH-PALMS | 06:48 | BEACH-A | 16:9 | yes — the `_b` palms (transparent) |
| VKC-VK-BEACH-CLOUDS | 06:48 | BEACH-A | 16:9 | spare (transparent) |
| VKC-VK-BEACH-SKY | 06:49 | BEACH-A | 16:9 | yes — the plate |
| VKC-VK-BEACH-FAR | 06:49 | BEACH-A | 16:9 | no — kept the sky itself |
| VKC-VK-BEACH-MIDDLE | 06:49 | BEACH-A | 16:9 | yes |
| VKC-VK-BEACH-SAND | 06:49 | BEACH-A | 16:9 | yes |
| VKC-VK-HILL-MILL | 06:49 | HILL-A | 9:16 | yes |
| VKC-VK-HILL-SAILS | 06:50 | HILL-A | 1:1 | yes |
| VKC-VK-HILL-PROPS | 06:50 | HILL-A | 16:9 | yes |
| VKC-VK-BEACH-TOWER-B | 06:52 | BEACH-A | 9:16 | yes (transparent) |
| VKC-VK-BEACH-ROCKS | 06:52 | BEACH-A | 16:9 | yes (transparent) |
| VKC-VK-BEACH-PALMS-B | 06:52 | BEACH-A | 16:9 | yes (transparent) |
| VKC-VK-BEACH-CLOUDS-B | 06:52 | BEACH-A | 16:9 | yes (green) |
| VKC-VK-BEACH-FAR-B | 06:53 | BEACH-A | 16:9 | yes — the sky named as taken away |
| VKC-VK-BEACH-TOWER-C | 06:57 | HILL-A | 9:16 | spare (transparent; a more rendered look) |
| VKC-VK-BEACH-ROCKS-B | 06:57 | HILL-A | 16:9 | spare (transparent) |
| VKC-VK-BEACH-PALMS-C | 06:57 | HILL-A | 16:9 | spare (transparent; olive fronds) |

Session total so far: **23 images, 460 credits** (counter 1080 → 620). Six of them (the `-B`/`-C`
re-rolls of the tower, rocks and palms) were spent before the transparency was understood; they
are spares now. The owner allowed every download of this session's Tripo pictures at once.

## Caveats learnt (for `KNOWLEDGE.md`, symptom → rule → why)

- **"Black with a halo" is a transparent PNG, not a failure (corrects the earlier caveat).**
  Symptom: free sheets came back looking black with glowing halos in Tripo's page and in the
  previews, and were re-rolled — six times this session, and in earlier sessions
  `VKC-VK-CASTLE-TOWER`, `-CASTLE-NEAR`, `-CASTLE-NEAR-B`, `-TOWN-FORE`, `-WATERHOUSES` were marked
  "no". Rule: open the original and read its alpha before re-rolling — GPT Image 2.5 often returns
  RGBA with alpha 0 behind the pieces (the paint is alpha ~0.98; the halo's colour sits in alpha
  1/255); `vk_objects.sheet` uses that alpha as the matte (`(a − 0.02) / 0.95`). Why: the page and
  the JPG preview drop the alpha and show the colour left in the clear pixels. All five older
  sheets above are RGBA with ~0.6 of their pixels clear: they are usable. `fetch_tripo_images.py`
  now previews a transparent original on a checkerboard (`preview_rgb`).
- **Harvesting free sheets by their first words takes the wrong entry.** Symptom: every free sheet
  begins with the same green-key sentence, so `tripo_harvest.js`'s 60-character prefix matches the
  newest of them for all. Rule: match a phrase unique to the sheet (the page helper
  `__vkHarvest2(WANT)` takes `[id, phrase]` and tests `includes`). Why: the harvest finds an entry
  by `startsWith`.
- **A sequence of submissions in one JS call times out** (45 s for the tool): start it as a
  detached `(async () => {…})()` that logs to `window.__vkLog`, return at once, read the log later.
- **Attaching an input picture twice.** Symptom: after `change` and `input` were both dispatched on
  the file input, the prompt box held two thumbnails. Rule: dispatch `change` only, poll until
  exactly one `blob:` thumbnail shows; to swap pictures click each thumbnail's close button
  (`div[class*="i-tripo:close"]`) first. Why: the uploader adds a picture on each event.
- **An aspect button toggles.** Clicking "16:9" when it is on turns every aspect off: click only
  when its `data-state` is not `on`.
- **A history picture fetched once came back as 2.4 KB of XML.** Fetch `img.src` with
  `cache: 'no-store'` and check the size before attaching.
- The page helpers (`__vkRun`, `__vkAttach`, `__vkHarvest2`, …) and the input pictures
  (`window.__vkIn`) live in the page; they survive between turns while the tab stays open, and are
  set up again after a reload.

## Open questions for the owner

- The windmill's balcony sits 4.6 m under the hub (the GDD had 2 m) — keep the art's, or should
  the builder move the claim/wonder point?
- The lounger's legs were lengthened to make the seat crab-safe at 1.4 m — does it read as a
  lounger?
