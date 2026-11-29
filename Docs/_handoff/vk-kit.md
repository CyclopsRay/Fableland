# Hand-off — `vk-kit` (the castle concept separated into a kit; the owner's doubt tested)

Branch `claude/vk-concept-to-game-c45803`, cut from `beach-art`'s tip, art line merged at
v0.12.26 (`4dcb14c`, no conflict). Commits are unversioned; the integrator applies the version
trio, `KNOWLEDGE.md`, `Migration.md`, `HANDOFF.md`, `CLAUDE.md` from this file. `beach-art.md`
still holds for everything it says about the beach plan, the Tripo sign-in and attaching an
input picture; this file adds the castle.

## Where it stands (2026-11-29, evening)

| Step | State |
|---|---|
| 1. Pick one picture, tell the owner | **done** — `VKC-VK-CASTLE-A` (the castle wall), sent with the reasons |
| 2. Separate it (Tripo, GPT Image 2.5) | **done** — 15 images, 300 credits, ledger below; all fetched to `Docs/Art/Realms/VanillaKingdom/{layers,components}/` + `manifest.json` |
| 3. Standardise | **pieces cut, graded, placed** — `Tools/realm_art/vk_castle.py` builds 14 far pieces on 11 layers + 6 kit pieces (20 m parapet module, 28 m arcade module, gatehouse, tub tree, tower with its cone carried on, annex). Not yet written to `Assets/`: the export, the walk's ground atlas, the platforms and the registry class are step 4's first job |
| 4. Fight map + capture | **done, sent** (2026-11-29, night) — the castle sea wall is a boss arena, `Maps/castle_sea_wall.json`, with live water and the realm's sea-thing variants; the harbour town before it (row 8). Section "The castle in the game" |
| 5. Show the owner | **interactive demo sent** (the owner's new first deliverable, 2026-11-29): https://claude.ai/artifact/XitTmR3c7vP9CBqpHggLc3 — the pieces as parallax layers at the game's view, a draggable camera, Pomegraknight for scale, a wipe against the concept; with the side-by-side still and the verdict. **Waiting for their answer.** |
| 6. Method for all realms | **written** — `Docs/Art/RealmRepaintPipeline.md` §10, the owner's per-layer method (2026-11-29: "make each scene with different layers … generate all the items in one layer simultaneously"), refined by both scenes |
| 7. Per-layer test on TOWN-A | **done, sent** — 7 runs + 1 re-roll (the owner's yes to going past 20 images); `Tools/realm_art/vk_town.py`, demo https://claude.ai/artifact/Ak5KhJnX2RfoR2mQ1F739Q. Castle regrouped into the standard layers (same castle link, version 2). **Waiting for the owner's answer.** |
| 8. Live water in the game | **done, sent** (the owner: "Yes, in the game") — `WaterFx` shaders on tiles, the town exported as game tiles, a playable map `Maps/harbour_town.json` (VK, every band), captured in the real renderer. Section below |

**The standard layers (§10.1):** Canvas · Sky (plate: sky, sun, sea) · Far · Middle · Near (often
two runs) · Battlefield · Front · Foreground (free, chroma green). `vk_castle.STANDARD_FAR` holds
the far ones; kit pieces carry `layer` ("Near", "Battlefield", "Front") in `backdrop.json`.

**Town ledger** (GPT Image 2.5, input `VKC-VK-TOWN-A`, 16:9, 20 credits each, 17:14–17:17 local,
counter 1800 → 1640): `VKC-VK-TOWN-SKY` yes · `-FAR` yes (it repeated the sun: masked) ·
`-MIDDLE` yes · `-NEAR` yes · `-PROPS` yes (it also painted the quay under the props: cut above
the paving) · `-QUAY` yes (split at the walking line: far band → Near, cap → Battlefield, face →
Front; periodic 34 m) · `-FORE` **no** (black + halo; green key at the end) · `-FORE-B` yes (green key
first). Session total: **23 images, 460 credits** (2100 → 1640). Prompts: `vk_town_prompts.json`.

**Live water (2026-11-29, the owner: "we are missing a lot of the detail … the reflection of
everything in the water, the dynamic of the water … an easy workaround? reusable?"; then "Sure" to
prototyping it on the town demo first):** built in the page writer (`parallax_demo.py`, `water=` and
`sway_tiles=`): the sea sways, the strip under the quay reflects what is above it, foam breathes
along the waterline (`VKC-VK-TOWN-FOAM`, 17:35, 20 credits, kept). Both demos republished (town v2,
castle v3 — its sea sways). Thin trunks are kept now (`magenta_strict` trims only rose edges).
`RealmRepaintPipeline.md` §10.7 has the method. **Next:** the same three effects in the game — a
`canvas_item` shader reading the screen texture on a water strip at the waterline (the codebase
writes its shaders as C# strings: `VoidTreatment.cs`, `BodyFeedback.cs`), a sway shader on the Sky
plate, foam as tiles the map kit lays along waterlines; then the castle map. Credits: 24 images,
480 credits of mine; the counter went 1640 → 1580 between my runs (60 spent elsewhere), 1560 now.

**The owner's review of the live water (2026-11-29):** "an item appears in the front layers but
is not removed from the back layers … the kayak and the water house have duplicate shadows · the
island … still connected to some water · objects in the far background also should have
reflections … how about just identify the water and make the water region reflect what's above
it? · the sway of the wave is not very natural, when they move they disconnect". Done, no new
image: `dedupe` (Far lost 19k px — the moored boats; Middle 51k — the hut on stilts, house
parts, the pier; Near 16k; Props 2k), `drop_water` (each Far and Middle piece stands on its own
waterline), `reflect` (a reflection piece per thing standing in the sea, in its own layer — the
owner's idea made per waterline, since things at different distances mirror about different
lines), the sea's band slide replaced by a cross-fade drift. Town v3, castle v4. Where a copy was
taken out of a farther layer, that layer now shows the Sky's sea when the nearer thing slides
off it — right for a hut standing in the water; a run that names the other layers' things
(`RealmRepaintPipeline.md` §10.2) avoids the gap.

**The owner's second review (2026-11-29):** "directly calculate the residual makes the edges and
boundaries untrack … a majority of the island is also turned to opacity · the far mountains should
have relatively very small move horizontally, or just go steady". Right on both: the pixel
subtraction (`dedupe`, `drop_water`) is gone. In its place: the scene's layout says what a run
loses (the Far run's boats below the horizon over the harbour), the hut moves into the Middle
layer with its pier and boats (they stand together), `trim_foot` trims water only at a thing's
foot, reflections mirror column by column, far land on the horizon goes with the Sky (both
scenes). Town v4, castle v5. Known compromise: the Middle layer now holds the hillside across the
bay and the harbour things behind the quay at one parallax (0.2); a run per group (the hillside;
the pier, the hut and the boats) would let them move apart — a prompt for the next scene.

**The harbour's own layer (2026-11-29, the owner: "Yes, one image"):** `VKC-VK-TOWN-HARBOUR`
(18:19, 20 credits, kept; counter 1560 → 1540) — the pier, the hut on stilts and the moored boats
in their own run, every other layer's things named and taken away. Middle 1 (the hillside, 0.2)
keeps nothing below its waterline and has the notch the harbour's masts and sails left at its foot
filled from the rock around it; Middle 2 (0.6) holds the harbour; a boat out on the bay (its
waterline high) goes with Middle 1. Keyed strictly (the sails had a magenta rim). Town v5.
**Session total: 25 images, 500 credits.**

**Town verdict:** per-layer runs rebuild the scene as well as the castle's feature sheets did,
in half the images. Lost: the white foam along the quay's waterline (cut away — next time a thin
Front piece of its own), the palms' thin trunks on the lighthouse headland, and the corner details
of the free foreground pieces. The Middle and the props stay one piece each because their things
touch — fine within one layer.

Import exit 0 and build 0/0 after the merge.

**Live water in the game (2026-11-29, night; the owner: "Yes, in the game").** No new image.
- **Engine** (`Scripts/MapCreation/Runtime/WaterFx.cs`, new): four `canvas_item` shaders as C#
  strings — `sea` (the Sky plate below `top`: two copies drift apart and back, cross-faded),
  `ripple` (reflection pieces), `foam` (strips and splashes breathe; the phase comes from where a
  copy lies), `mirror` (the near water mirrors the screen above its line `top`, via
  `hint_screen_texture`). A tile asks by its kind's prop `waterFx` = `name key=value …`
  (`TileProps.WaterFx`; `RealmTiles.Backdrop(..., waterFx)`); `MapVisualBuilder.CreateTileVisual`
  hands every sprite to `WaterFx.Apply`. Every shader passes the sprite's modulate through a
  varying (`tint_in = COLOR` in `vertex()`), so a layer's tint and opacity still apply.
  `MapContentCheck` runs `WaterFx.SelfTest()` (each kind compiles — a failed shader declares no
  uniforms — and every tile's settings are uniforms of its kind).
- **Tools:** `backdrop.py` carries `fx=` on pieces and kit pieces into the registry line and
  `backdrop.json`; `backdrops.lay` puts overlapping pieces of one set layer on further map layers
  at the same parallax (a map layer holds one tile per cell); `vk_town.py --export` writes the town
  (`Backdrop/Town/`, 26 pieces, `VanillaKingdomTownTileSet`, registered in `TileRegistry.cs`), the
  foam kit (3 strips, 3 splashes), the mirror strip (8 × 4 m, `mirror top=0.3438 tint=#6C8B89`) and
  the quay's ground `ground.vkt_quay` (strip atlas from the Quay run's cap over a streaked body in the
  cap's sunlit stone, `#BE865D`); `Tools/realm_maps/build_harbour_map.py` lays it all.
- **The map** `Maps/harbour_town.json` (id `harbour_town_vk`, VK, terrain `*`, the four goals):
  28 × 14 plan (56 × 28 m), the quay one plan row at row 11, a wall each end, spawn plan (10, 11)
  nudged −1 m so the opening screen is the concept's frame; 21 layers (Sky ×2, Far, Middle 1 ×2,
  Middle 2 ×2, Near ×3, field, Quay ×2, Near Water, Foam ×4, Foreground ×2), 100 tiles. **It joins
  the VK pool for every band — runs can now deal it; the owner should know.**
- **Art fixes found in the engine capture** (the same flaws were in demo v5; not republished): the
  Far run had painted sea beside its far land (by the sun's column, at the headland's foot) and
  streaks under it — below the horizon the Far run now keeps only the headland (a layout mask), so
  the far range lies on the horizon and moves with the Sky, as the owner asked; the hillside's
  waterline is measured above the pier's deck (it was 596, the pier's feet; now its own foot), and
  the notch the harbour's sails left is filled with the rock just above it, mirrored down
  (`fill_from_around(grow=True)` exists too: a blur smeared it); a cloud the frame cut fades out.
- **Checks:** import 0; `dotnet build` 0 warnings 0 errors; `MapContentCheck` OK (1218 checks, 226
  tile kinds, the harbour among the maps); `RunWalkCheck` OK (2045 checks, 8 worlds).
- **Captures** (`stage_backdrop.gd --map=harbour_town`, 1920×1080): opening, 15 / 50 / 85 % of
  the map; a 9 s clip of the opening (`harbour_water_live.webp`, 48 frames at ~5 fps): the foam
  breathes, the sea shimmers around the sun's path, the near water wobbles and mirrors the quay.
- **Known limits:** the near water is only 2.6 m deep at the camera's lowest, so the mirror shows
  the quay's face, not the fighters (they stand 3.4 m above it); the sealing walls at both ends are
  plain sandstone columns (dress them with a building's end); a cypress-green streak where the notch
  fill mirrored a tree; the foam line stops 2 m short of the east wall (a strip copy would leave the
  grid); the sky plate is 3.8 MB at 64 px/m (32 px/m would be ~1 MB). Demo v5 does not have the
  art fixes yet — `vk_town.py --demo` and republish to its link if the owner wants it.

**The castle in the game (2026-11-29, night; the owner: "Yes the castle. Remember that each layer
should have their own drawing … when drawing the sea level, there shouldn't have any island or
kayak. When drawing the island … let it draw more for substitution. Water house, lighthouse and
kayak are the same").**
- **New drawings: five images, 100 credits** (counter 1540 → 1440), GPT Image 2.5 with the castle
  concept attached (fetched from the page's history by its id, `19c25be7…`): `VKC-VK-ISLANDS` (6),
  `-LIGHTHOUSES` (4), `-BOATS` (8: sailboats, a two-master, a rowing boat, two kayaks, a fishing boat,
  a barge), `-WATERHOUSES` **no** (black with a halo), `-WATERHOUSES-B` (4, chroma green) — all kept
  bar the first houses. The castle's sea (`VKC-VK-CASTLE-SEA`) already held nothing standing in it.
  **Session total: 30 images, 600 credits.**
- **Variants** (`Tools/realm_art/vk_variants.py`, method `RealmRepaintPipeline.md` §10.6b): 22 tiles
  `deco.vkv_<kind>_<n>` each with a `_refl` (ripple), library pieces of the Castle set.
- **The castle's export** (`vk_castle.py --export`): reflections for everything standing in the
  sea (lighthouse islet, both boats, sea stack, headland), the sea moves (`sea top=0`), the walk's
  ground `ground.vkc_walk` (its pale cap over the big stones; the arcade covers the rest), and
  three one-way platforms that draw nothing, measured on the kit's tops: `platform.vkc_gate_top`
  (8 m, 6 m up), `platform.vkc_annex_top` (2 m, 6 m up), `platform.vkc_balcony` (6 m on the rail,
  9 m up) — `backdrop.json` "ledges". `VanillaKingdomCastleTileSet` (73 kinds) is registered.
- **The map** `Maps/castle_sea_wall.json` (id `castle_sea_wall_vk`, VK, goal `boss`, hardship 4,
  every band): 28 × 14 plan, the walk at row 11, walls at both ends, spawn as the harbour's; perches
  the annex top (first: the boss opens by the tower) then the balcony (3 m up, one hop); a nest on
  the gatehouse; the variants (a white sailboat, the thatched house on stilts, a kayak) on a "Sea
  Things" layer at 0.6 east of the opening frame. The Near layers spill 8 m past the east edge so
  the parapet's third copy is whole (`backdrops.lay_kit(spill_m=)`). **It is a second VK boss arena
  beside the beach's: a run may deal either. The owner was asked and said "Keep it" (2026-11-29).**
- **Checks:** import 0; build 0/0; `MapContentCheck` OK (1306 checks, 299 kinds); `RunWalkCheck`
  OK (2062 checks, 8 worlds). `BossFightCheck` stages PumpKing's own arena (Dark Wood) and is
  untouched by a VK map: not run.
- **Shared tools:** `backdrops.lay_kit`, `sea_layer`, `stand` (the harbour builder uses `lay_kit`
  now; its map is byte-identical); `realm_homes.KINDS` has "variants".
- **Known limits:** the 56 m map gives the far layers little room (at 0.06 the camera reveals
  1.2 m), so the variants show only on the nearer sea layer — a wider map, or another area, is
  where most of the library will be used; the end walls are plain stone columns, as in the harbour.

**For KNOWLEDGE.md (caveats, v-next):**
- A `canvas_item` shader that samples `TEXTURE` itself and writes `COLOR` drops the sprite's
  modulate (a map layer's tint and opacity) → keep the vertex `COLOR` in a varying and multiply
  it in → in `fragment()` `COLOR` already holds texture × modulate, and overwriting it loses it.
- A screen-reading shader (`hint_screen_texture`) sees only what was drawn before it → the
  mirror's layer comes after the structure it mirrors and before what it must not (foam,
  foreground) → Godot copies the screen once, when the first such item draws.
- A map layer holds one tile per cell: two backdrop pieces whose boxes share a cell (a thing and
  its reflection, splashes at neighbouring posts) raise `MapError … overlaps` → stack them on
  further layers at the same parallax, in the set's order (`backdrops.lay` does).
- A waterline measured as a median over columns that include a pier measured the pier's feet
  (596 for ~505) → measure a thing on its own rows and columns, off what another run has.
- A kit module whose last copy would end past the map's edge was left out without a word: the
  castle's parapet stopped at 40 m of 56 → a parallax-1 layer behind the fight may be wider than
  the battlefield (the camera is clamped to it): `lay_kit(spill_m=)` lays the copy whole.
- An image-to-image free sheet of pale things on stilts came back on black with a glow, as dark
  foliage had → re-roll on chroma green named first (`VKC-VK-WATERHOUSES-B`); `vk_castle.green`
  keys it, small green leaves in the subject survive.

**The demo** is rebuilt by `vk_castle.py --demo <dir> --notes <notes.html>` (page writer:
`Tools/realm_art/parallax_demo.py`, any realm's layer set; 32 px/m, 506 KB in all). Republish
it to the same URL with the Artifact tool (`url` = the link above). Its verdict: at the opening
screen the rebuild is almost the concept (framing, light, colours, every feature in place);
lost: the big cloud's clean inside (blotchier), the tower's climbing plant and two palm fronds
(cut away), the near leaves (repainted, right clump smaller); invented past the frame: the
roof tip, the wall east of the tower, the repeats. What separate pieces cannot carry: the
painting's soft overlaps and its glow across things — a glow layer over the sea is the fix if
it ever shows.

**Owner's rules received 2026-11-29 (via the lead):** an interactive demo first; every
standable top lighter than what is around it (house rule, all worlds) — the walk floor, the
gatehouse top and the annex top are the lightest values in their part of this set; a palette
that sets the battlefield apart from decoration and background is a later edition (below).

**Originals moved to their home (the owner's pick):** `/Users/cyclops/fableland/ArtOriginals/`,
git-ignored through the shared `info/exclude` (line `ArtOriginals/`; the main checkout's status
was the same 4 lines before and after). Copied, not moved: 246 files from six worktrees'
`_originals/` (sheik-shark 215, vk-kit 15, mugshots 5, agent-a55a 5, beach-art 4, vk-foes 2),
241 distinct names, every one byte-identical (sha1), 588 MB. `art_originals.py` finds them
there first. **The old folders can go only when the owner says so.**

**Palette for the later edition (the owner's idea, not built):** three value bands for this
realm. Battlefield tops: cream to pale sand (`#FCE8C2`–`#F2DDB4`), the lightest thing on
screen bar the sun. Battlefield structure (walls behind the fight, piers): plaster and stone in
a mid band (about `#D8C3A0` lit, `#8F8278` shade), warm and low in chroma. Background: the
sky's pinks and the sea's turquoise keep their colour but stay inside a narrower value range
near the horizon, so they never out-shout the tops; near leaves stay dark navy silhouettes.
A grade per layer (the recipe already grades every piece) is where such a palette would act.

**Caveats found while cutting (for KNOWLEDGE.md):** a sheet that is mostly picture (the sea)
cannot be keyed by its border colour — cut it at its edge instead; the chroma matte read the
clouds' own rose shading as background (holes) — key pink subjects by distance to pure magenta
and clamp their blue to their green; the row where a sheet blends its subject into the key
(the sea's top) prints as a magenta line — start one or two rows under it; pieces that touch on
an in-place sheet (a range running into an islet) are split by where they are, not by
connectivity.

## What was learned (the evidence for the verdict)

- **In-place separation works.** Asking "keep only X, same frame, same place, everything else
  magenta, paint in what was hidden" kept registration to a few pixels on the plate, the wall
  walk, the gatehouse and the props sheet. The wall walk came back almost identical to the
  concept (battlements, floor, stone course, arches). So the layers can be put back exactly
  where the concept painted them.
- **Free sheets drift.** The tower painted alone has a flatter cone and its balcony sits
  higher: a piece painted whole does not match the concept's proportions. Use in-place cuts
  for what the opening screen shows; free sheets only for what the frame cut off.
- **One hop of drift in colour.** Far pieces made from the plate drifted: the sky more orange,
  the sea bluer. The recipe grades every piece back to the concept where the concept shows it.
- **Prompt traps (caveats for KNOWLEDGE.md):** "the same soft painted glow" in a free sheet
  gave black backgrounds with glowing halos (tower, leaves). Dark foliage was painted on black
  even when magenta was demanded twice; **chroma green (#00FF00)** worked first time. The
  props sheet kept the buildings the props stood on (useful: it gave the tower in place).
- **Scale of the concept:** the fighters are 80 px in the 1600 px preview, so the frame is
  painted at 49.78 px/m (1792 px = 36 m = one screen). Walking line = frame row 720 (the
  concept's feet), 6 m above the map's bottom edge. Battlements repeat about every 2.3 m
  (9 bays = 20.37 m, made a 20 m module); arches every ~9.2 m (3 arches = 27.55 m, a 28 m
  module); gatehouse top 6.1 m above the walk (ledge at 6 m); balcony rail 9.18 m (ledge 9 m).

## Image ledger (GPT Image 2.5, Tripo Studio, 20 credits each; counter 2100 → 1800)

| id | time | input | aspect | kept |
|---|---|---|---|---|
| VKC-VK-CASTLE-PLATE | 09:11 | CASTLE-A | 16:9 | yes — input of the far sheets |
| VKC-VK-CASTLE-WALK | 09:11 | CASTLE-A | 16:9 | yes — parapet, arcade, walk ground |
| VKC-VK-CASTLE-GATE | 09:12 | CASTLE-A | 16:9 | yes — gatehouse |
| VKC-VK-CASTLE-PROPS | 09:13 | CASTLE-A | 16:9 | yes — tower + stair + tub tree in place, the left tub tree |
| VKC-VK-CASTLE-TOWER | 09:13 | CASTLE-A | 9:16 | no — black ground, halo, kept stair/tree/flag |
| VKC-VK-CASTLE-NEAR | 09:13 | CASTLE-A | 16:9 | no — black ground, halo |
| VKC-VK-CASTLE-SKY | 09:14 | PLATE | 16:9 | yes — graded row by row; sun lifted out by code |
| VKC-VK-CASTLE-CLOUDS | 09:14 | PLATE | 16:9 | yes |
| VKC-VK-CASTLE-FAR | 09:15 | PLATE | 16:9 | yes — ranges, islet, boats, stack |
| VKC-VK-CASTLE-HEADLAND | 09:15 | PLATE | 16:9 | yes |
| VKC-VK-CASTLE-SEA | 09:15 | PLATE | 16:9 | yes — graded |
| VKC-VK-CASTLE-ROCKS | 09:15 | PLATE | 16:9 | yes — made periodic (34 m) |
| VKC-VK-CASTLE-TOWER-B | 09:22 | CASTLE-A | 9:16 | partly — only the low wall beside the tower (the "annex") |
| VKC-VK-CASTLE-NEAR-B | 09:23 | CASTLE-A | 16:9 | no — black again |
| VKC-VK-CASTLE-NEAR-C | 09:32 | CASTLE-A | 16:9 | yes — green key |

15 of the 20 allowed. Prompts as typed: `Tools/realm_art/vk_castle_prompts.json`. Originals
are in this worktree's git-ignored `Docs/Art/StyleExploration/_originals/` (do not remove the
worktree before they have a durable home); the concept itself is read from `beach-art`'s.

## Changed tools

- `Tools/realm_art/backdrop.py`: `area=` (one layer set per concept: `Backdrop/<Area>/`, its
  own registry class), `kit_piece()` (parallax-1 structure placed by the map builder, listed
  under "kit" in `backdrop.json` with `copiesAt`/`periodMeters`), `extra_defs` (registry lines
  for the ground and platforms), previews with the kit. Defaults unchanged; nobody else used it.
- `Tools/realm_maps/backdrops.py`: `load/lay(..., area=)`; overlapping pieces of one set layer
  go to further map layers at the same parallax (named "<layer> 2", "<layer> 3").
- `backdrop.py`: `piece/kit_piece(..., fx=)` → the registry line's `waterFx` and `backdrop.json`.
- `vk_castle.fill_from_around(..., grow=True)`: fills a hole wider than the blur, ring by ring.
- New: `vk_town.py --export`, `Tools/realm_maps/build_harbour_map.py`.

## Next, in order

1. Run `vk_castle.py` (it only builds and prints measurements so far) and fix what it finds.
   Then add the export: `bd.export(brief, keep=...)`, `bd.previews(walk_m=WALK_M)`; the walk
   ground `ground.vkc_walk` (strip atlas: `aikit.slab_atlas` on the walk band, frame rows
   720–800, reach 25, body = streaked stone; group `terrain.vkc_walk`); platforms cut from the
   same sheets at the shifted places — gatehouse top 8×2 m, annex top 4–6×2 m, balcony 4×2 m,
   stair top; their `RealmTiles.Ground/Platform` lines into `bd.extra_defs`; add
   `VanillaKingdomCastleTileSet.Defs()` to `TileRegistry.cs`.
2. Map `Tools/realm_maps/build_castle_wall.py` → `Maps/vk_castle_sea_wall.json`: 28 × 14 plan
   (56 × 28 m), goals boss, hardship 4, world VK; walk = plan row 11 (map row 22); west and
   east walls full height (plan cols 0 and 27); spawn plan (10, 11) nudge (-2, 0) so the
   anchor is (20 m, 21 m) and the opening screen is the concept's frame (frame x0 = map 2 m);
   far layers `backdrops.lay(m, "VanillaKingdom", area="Castle")`; farview (1,1) layers for
   parapet copies (0/20/40 m), buildings (tower, gatehouse), props (tub tree, annex); the
   arcade as a closeview (1,1) from the walking line down (copies 0/28 m); then
   `lay(front=True)` for the leaves. Perches: annex top (first), balcony. Note: a second VK
   boss arena — the run picks either; the owner should know.
3. Import, build, `MapContentCheck`, `RunWalkCheck`, `BossFightCheck` under a scratch HOME.
4. Capture with `Docs/Art/Realms/stage_backdrop.gd --map=vk_castle_sea_wall --resolution 1600x900`
   (opening + stops 0.2/0.5/0.8), side by side with the concept, and send the owner the verdict.
