# Hand-off — `vk-kit` (the castle concept separated into a kit; the owner's doubt tested)

Branch `claude/vk-concept-to-game-c45803`, cut from `beach-art`'s tip, art line merged at
v0.12.26 (`4dcb14c`, no conflict). Commits are unversioned; the integrator applies the version
trio, `KNOWLEDGE.md`, `Migration.md`, `HANDOFF.md`, `CLAUDE.md` from this file. `beach-art.md`
still holds for everything it says about the beach plan, the Tripo sign-in and attaching an
input picture; this file adds the castle.

## Where it stands (2026-11-29, stopped by the usage limit)

| Step | State |
|---|---|
| 1. Pick one picture, tell the owner | **done** — `VKC-VK-CASTLE-A` (the castle wall), sent with the reasons |
| 2. Separate it (Tripo, GPT Image 2.5) | **done** — 15 images, 300 credits, ledger below; all fetched to `Docs/Art/Realms/VanillaKingdom/{layers,components}/` + `manifest.json` |
| 3. Standardise | **recipe written, NOT RUN** — `Tools/realm_art/vk_castle.py` (cut, grade, modules, cone, annex, leaves). Export of the ground atlas, platforms and registry class still to add |
| 4. Fight map + capture | not started (plan below) |
| 5. Side-by-side + verdict to the owner | not started |
| 6. Method for all realms | waits for the owner's answer to 5 |

Import exit 0 and build 0/0 after the merge. Nothing in C#, scenes, assets or maps changed yet.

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
- `Tools/realm_maps/backdrops.py`: `load/lay(..., area=)`.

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
