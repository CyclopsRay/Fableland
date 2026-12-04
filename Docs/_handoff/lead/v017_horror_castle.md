# v0.17 — the horror castle: the owner's brief, what the game has, what was asked and answered

Written by the lead on 2026-12-04. **The owner answered all sixteen questions the same day ("Let's do it I finished the
answers"); the design is `Docs/KingdomOfHorror.gdd` (v0.17.5), whose §13 has every answer word for word.** This file keeps
the brief, what the game had when it was asked (§2, §2a), the questions (§3), and what is running now (§5).

## 1. The brief (the owner, 2026-12-04, word for word)

> 0.17 we focus on one thing: the horror castle where Pumpking live. The feature of this world: obstacles. In lower
> levels, there are always horror vines growing in some low places, that will deal damage on contact. In higher places
> there are flying souls that randomly fly and haunt people. Being haunted will be stunned for 1s. High level vines will
> grow pumpkins if not cleaned in time, and those pumpkin randomly fire to everywhere (reuse what's in Pumpking a Ult
> code). Those vines grow not only verticals but also horizontal. They can also not be vines but also haunted trees.
> High level flying souls will chase after player if within the scope. Souls won't be blocked by anything, not even
> ground. It moves slightly faster than normal protagonist (let's set 9m/s for now) higher level of souls will explode
> on death or very close to player. Higher level of haunted vines shot the pumpkin at the player. Haunted vines are
> major parts of the map, that each have growing speed. Those high growing speed will block the way, so you need to
> eliminate them to get pass. For example, in current final boss fight of Pumpking, the wall of the castle should be
> higher than the player, so either the player can multiple jump, or the only way is to break through the Vines that
> block the front door, to get the inside. Being attacked by the vines will be knocked back and short stun. Same as the
> vanilla kingdom, start from the concept image and create the assets at different layers. You can let image to generate
> multiple components on one page to save tokens. You should be in charge of the art taste, and let opus do the coding
> part. For image generation first use up Tripo then use image 2.5 . The map feature is like (lower ground is swamp,
> forests trees and vines, higher grounds haunted house. Also, we have 2 horrible realms, make them as one. I'd prefer
> that more colorful and carton style, rather that very dark forest one. So you know the art style follow the carton one
> (that also have lava and such) shall you have any questions let's discuss before making anything (make an artifact of
> decisions)

**Their follow-up the same day:** "我们后来又在map editor里面更新了boss fight请检查那个地图并当作起始参考" — we later updated the
boss fight in the map editor again; check that map and take it as the starting reference. §2a is that check.

## 2. What the game has today (checked 2026-12-04)

- **The two realms.** HollowCastle (`HC`, tile set `hc`, "Dungeon": lit realism, lava, spikes, chains, cobwebs; no home
  protagonist, no boss of its own) and the Kingdom of Horror (`KH`, tile set `kh`, "Dark Wood": scratchboard; PumpKing's
  home; boss arena `horror_pumpkings_castle`; the Black Prison's patch `Maps/Realms/kh_black_prison.json` is cut from
  it). Both kits are still code-painted. The owner's picks of 2026-11-28 were **HC-C, dark fairy-tale gouache**
  (`Docs/Art/Realms/HollowCastle/concept/HC-C.jpg`: colourful, lava, a crooked castle under a moon) and **KH-C,
  silhouette shadow theatre** (`Docs/Art/Realms/KingdomOfHorror/concept/KH-C.jpg`: black cut-outs). The lead reads
  "the cartoon one, that also has lava" as HC-C and "the very dark forest one" as KH-C.
- **Ten maps**, five each: `dungeon_{hollow_gaol,sea_level,low_ground,high_ground,boss_arena}` and
  `horror_{hanging_wood,sea_level,low_ground,high_ground,pumpkings_castle}`. Six are the plain band maps.
- **What names the two worlds in code:** `WorldDef.Pool` (`Scripts/Map/MapData.cs`; order is data, a save records its
  pool), `MapRenderModel`, `TileSets.All`, `Scripts/MapCreation/Data/TileSets/`, `CombatMapCatalog`, `BossTable`
  (`boss_pumpking` → `KH`), `RealmTable` (`LawsWorld = "KH"`), `VfxTable` (`realism`, `scratchboard`), `MusicProfiles`
  and `Media*` (a theme each), `SfxTable`, the save book (`WorldPicker`, `BookInk`), `SaveGameService` (two old pool
  lists), the dictionary (`Realms/HollowCastle.json`, `Realms/KingdomOfHorror.json`), the run-map pages
  (`Assets/Sprites/Map/Overworld/{HC,KH}/`), and `IDEAS.md` (Sir Shallot lives in HollowCastle; Tofush and Banshana in
  the Kingdom of Horror).
- **Levels.** `FOES.gdd` §2: foe level 1–8 by day; aggro from 2, improved sight from 3, Skill 1 from 4 (day 31), Skill 2
  from 6 (day 41); zone 6 is 7–8. §5: a foe left alive 25 s evolves one level. Node level (1–6) is the other axis.
- **Foes and hazards.** Only two ambient foes exist (crab, gull), both `BaseFoe` (`CharacterBody2D`). Hazards are
  `Hazard : Area2D` boxes that tick. Map objects have behaviours (`MapObjects.gdd` §8; `breakable` has hp). Rule zones
  deal random objects in a fight since v0.17.0 (`RuleResolver.ForPlay`, the Vanilla Kingdom's Cloud Zone).
  `TBD #25`: destroyable trees were asked for in the Dark Wood brief and never built.
- **PumpKing's ultimate.** `PrisonPumpkin` (`Scripts/Protagonists/PumpKing/`): grows 0.25 s, is shot in a random
  direction at 9–13 m/s under his share of gravity, bursts on the first enemy for 10–25 by size (radius 0.25–0.6 m), no
  shove, bursts on the ground or after 2 s (`PumpKing.gdd`, Q §4).
- **His castle today:** §2a.
- **Who can cross a wall.** One jump rises 8.3 m (measured). `maxJumps`: Cleopastar 2, everyone else 1. PumpKing's Soul
  Form is 4 s of free flight at 10.5 m/s; Sifu Pangda's Crane Flight is a 16 m dash along the aim from the air.
- **Walking speeds** (`Data/Balance/Protagonists`): Pomegraknight 10, PumpKing 8, Cleopastar 7, Pixolotl 7, Sifu Pangda
  6.5 m/s. So a 9 m/s soul outruns four of the five.
- **Art method.** `Docs/Art/RealmRepaintPipeline.md` §10: an approved concept, one run per layer in the concept's
  frame, variant sheets, code cuts. The Vanilla Kingdom took 86 pictures for fourteen maps.
- **Budgets.** Tripo Studio showed **240 credits** on 2026-12-04 (20 a picture: 12 pictures; the pane was signed in).
  OpenAI's API: about $0.07 a 1792×1024 picture at xhigh (`Docs/Art/OpenAIImages.md`). Rika: 62 credits, none planned.
- **Opus for code.** A session started with `model: "claude-opus-5-5"` (the full id) runs on Opus in the desktop app;
  the aliases do not.

## 2a. The boss map — the starting reference (the owner's follow-up)

**Which file.** `Maps/horror_pumpkings_castle.json` (id `horror_pumpkings_castle_kh`, "Dark Wood · PumpKing's Castle",
goal `boss`, level 4), last changed by `7679967` on 2026-12-03 00:04 (v0.15 round 2, the two-tower rebuild). Looked for a
newer one on 2026-12-04 and found none: the file is byte for byte the same in the main checkout and every worktree that
has that commit; no branch and nothing on GitHub touches it later; the in-game editor saves to `user://maps_1m`
(`UserMapStore.Folder`), which holds only `vk_arcade_canal.json` and `vk_market_day_compact.json` (saved 2026-12-03
22:38–22:40) and an old `dungeon_sea_level_hc.json`; Spotlight finds no other copy on the Mac. The page asks the owner
to confirm it is the one they mean (`hc-castle-map`). Pictures: `horror_castle/castle_today.jpg` (the whole map, markers
on) and `horror_castle/castle_proposal.jpg` (the change below, marked), both from `Tools/render_map_preview.py`.

**What it is, measured in the file** (a cell is 1 m; x from the west edge, heights above the arrival floor):

| Part | Where | Size |
|---|---|---|
| The map | | 120 m wide, 84 m tall; a solid west wall (x 0–3) and the keep (x 112–119) to the top |
| Arrival strip | x 4–27, height 0 | 24 m long; the player spawns at x 14; a bramble at x 4–9; respawns at x 18 and 24 |
| The climb | x 28–49 | four terraces: each a ramp block (4 m long, 2 m up), a 4 m step and a 2 m ledge; 24 m up in all |
| The bailey | x 50–111, height 24 | 62 m of level floor |
| Front tower | x 60–69 | 10 m wide, 6 m tall; **perch 1** on its west edge (x 60) |
| The gate and the curtain wall | x 70–111 | **painted behind the fighters** (the gate at x 74–81, 8 × 10 m; battlements 8 m up): no collision |
| Tall tower | x 88–97 | 10 m wide, 28 m tall; a one-way balcony at its top (x 80–87) with **perch 2** at its outer end (x 80); four hoardings on its west face (x 82–87) at 6, 12, 18 and 24 m |
| Foes arrive | x 20 (the wood), x 80 and x 106 (the bailey) | the two that come when he is below half health |

So today nothing stands between the climb and the bailey: the 6 m front tower is one jump, and the gate is a picture.

**The proposal that starts from it** (question `hc-wall`): the front tower becomes the gatehouse. It rises from 6 m to
the wall's height (12 m is the lead's pick); a passage 10 m long and 5 m high runs through its foot, filled by a fast
vine that is grown when the fight opens; perch 1 moves up to its new top; everything else stays (the wood, the four
terraces, the tall tower, its hoardings and balcony, perch 2, the keep, the spawns). West of the gatehouse is the
forecourt at the top of the climb (x 50–59), east of it the inner bailey. For the coder: a higher perch 1 changes his
reach down the climb, so `BossFightCheck`'s castle stage is measured again; the painted gate moves onto the gatehouse.
The lead's smaller call: one slow vine on the second terrace and two souls round the tall tower's hoardings.

## 3. The decisions page

**https://claude.ai/artifact/DrRvGnsdd3Wkr8Kzh2cuBk** — "Horror Castle Decisions", published 2026-12-04 (version 2 the same day: the castle section rebuilt on the
real map). Sixteen questions, each with the lead's pick first, and one free note. Answers are in its database, collection `answers`, one
document per id: `{choice: "a"|"b"|"c", label, note, at}`. Read it with ArtifactData before interpreting a reply.
Source: `v017_horror_decisions.html` beside this file (its four pictures are `HC-C.jpg`, `KH-C.jpg` and the two in
`horror_castle/`).

| id | Question | The lead's pick (a) | Other options |
|---|---|---|---|
| `hc-look` | which two realms, whose look | HC + KH, painted like HC-C | b: HC-C pushed brighter; c: read wrong |
| `hc-name` | the merged world's name | Kingdom of Horror (KH); fights labelled Hollow Castle; 7 worlds in the pool | b: HollowCastle (HC); c: a new name |
| `hc-bands` | where low and high are | across the altitude bands and inside each map (three area concepts) | b: inside each map only |
| `hc-maps` | maps in this version | five: one per band, a showcase, the castle | b: more |
| `hc-level` | what "level" means | the foe level by day: low 1–3, high 4–5, higher 6–8 | b: the node's level; c: day gates at 3 and 5 |
| `hc-count` | are they foes | no: hit, destroyed, charge the ring; not counted, no drops, no cap | b: souls yes, vines no; c: both |
| `hc-vine-regrow` | a vine cut down | grows back after 8 s | b: gone; c: stem cut back, root killed for good |
| `hc-soul-haunt` | after a haunt | the soul is used up | b: it stays, haunts again after 3 s |
| `hc-soul-return` | do souls come back | yes, 10 s later in the same haunt | b: no |
| `hc-soul-speed` | 9 m/s | keep 9 (Pomegraknight outruns it) | b: 11; c: a tenth faster than its target |
| `hc-castle-map` | is this the boss map you mean | (no pick) a: yes, start from this one | b: there is a newer one (its name or place in the note) |
| `hc-wall` | the gatehouse's height (§2a) | 12 m: Cleopastar jumps it, Soul Form and Crane Flight cross, the rest cut the gate's vine | b: 18 m; c: sealed to the top, perch 1 moves inside |
| `hc-numbers` | starting numbers | the page's table (below) | b: change some |
| `hc-budget` | OpenAI spend | up to $10 | b: $5; c: another limit |
| `hc-parallel` | code beside art | yes: Opus builds vines and souls as plain shapes during the concept round | b: art first |
| `hc-calls` | thirteen smaller calls | all fine | b: change something |
| `hc-more` | anything not asked | (a note only) | |

**The starting numbers proposed.** Vine: 60 hp at level 1 (tree 180), scaling as a foe; touch 15 damage, 8 m/s shove,
0.3 s stun, at most once per 0.9 s on a body; growth 0.5 / 1.5 / 4 m/s per vine; length 2–12 m per vine; rest before
growing back 8 s (tree 20 s); pumpkins from the high step: the first after 10 s uncut, ripening 3 s in plain sight, then
one every 6 s, flying as the Black Prison's; from the higher step thrown at the nearest player within 20 m. Soul: 25 hp;
wandering 4.5 m/s, chasing **9 m/s (the owner's)**; scope 12 m; haunt **1 s stun (the owner's)**, no damage; blast from
the higher step: within 1.5 m of a player or on death, swelling 0.5 s, 3 m wide, 30 damage and the 1 s stun; 2 / 3 / 4
souls a map at LV1 / LV2 / LV3 and the boss fight. The gate's vine: fast, grown at the start, in a passage 10 m long and
5 m high.

**The thirteen smaller calls** (`hc-calls`): vines block foes too and hurt only the player's side (PumpKing included when
played); a map may mark a vine as grown; a haunted tree hangs its pumpkins in its branches and closes TBD #25; vine
zones low and soul zones high as rule zones, plus hand-placed vines; swamp water is waded (the Forgotten City's rule)
and harmless, lava stays; bear traps, wisps and spikes leave, lava, the slope, chains, cobwebs and fog stay; souls in
the fighters' house style, vines, trees and pumpkins in the realm's gouache with one hot colour for danger; the wood
keeps KH's waltz and the high-ground maps play HC's theme; the castle fight's own obstacles (§2a); the Black Prison's patch gets the new look; Testing opens the
new maps with an obstacle level; zone 6 borrows the maps with their obstacles at 7–8; the dictionary lists vine, tree
and soul under foes.

## 4. The answers (2026-12-04, read from the page's `answers` collection)

Taken as picked (option a): `hc-look`, `hc-name`, `hc-bands`, `hc-maps`, `hc-level`, `hc-vine-regrow`, `hc-soul-haunt`,
`hc-soul-speed`, `hc-castle-map`, `hc-numbers`, `hc-parallel`, `hc-calls`. **Different from the lead's pick:**
- `hc-count` **b**: "Souls are foes, vines are not".
- `hc-budget` **b**: up to $5 on the OpenAI key.
- `hc-soul-return`, no option: "They are generated like other foes" — the spawner deals souls; no soul zones.
- `hc-wall`, no option: "15m. After that is a platform so the player can also jump back."
- Notes on picks: `hc-look` "actually let's make lower the swamp and forest, higher the lava and castle."; `hc-level`
  "Please refer to VK foes design"; `hc-soul-haunt` "Also deals damage".

**What the lead read into them, told to the owner, theirs to overrule** (GDD §13, last row): chasing is the soul's aggro,
so it starts at level 2 and its two explosions are its skills at 4 and 6; vines evolve after 25 s like any foe; a haunt
deals 15; the Kingdom's maps spawn crab 50, soul 50; two hoardings (5 m, 10 m) inside the gatehouse.

## 5. What is running (2026-12-04)

- **`kh-vines`** — session `local_434a99cc-6551-4c19-ac04-e48a20f07177`, Opus 5.5, branch `claude/kh-vines-fa33e3`: **landed as
  v0.17.8.** Hand-off `Docs/_handoff/kh-vines.md`, pictures `Docs/_handoff/kh-vines/`.
- **`kh-souls`** — session `local_ac1b19f9-ba2b-41ec-a79c-471714426e32`, Opus 5.5, branch `claude/kh-souls-50f6c6`: **landed as
  v0.17.9.** Hand-off `Docs/_handoff/kh-souls.md`, pictures `Docs/_handoff/kh-souls/`. The two merged with no conflict; all
  24 checks pass on the joined build; a soul's mask is 0, so it passes a vine's solid body.
- **Not started: `kh-merge`** (GDD §2), held back for the usage window. Its brief, when it starts (Opus, from the lead
  branch at v0.17.9 or later, so it sees the obstacles and the soul; it also gives the castle district its souls, by
  making the `dungeon_*` maps the Kingdom's):
  - HollowCastle leaves `WorldDef.Pool` (seven worlds) and stays a *retired* world that old saves resolve (name, colour,
    page art; its fights dealt the Kingdom's maps by altitude; PumpKing stands in, nobody recruited). `RunWalkCheck`
    plays seven worlds and wakes a save that holds `HC`; `SaveGameService`'s old pool lists keep working.
  - The `hc` tile set becomes the Kingdom of Horror's castle district, dealt on high ground only (as Cloud Court is for
    the Palace); both sets' realm name is "Hollow Castle". Maps: keep `horror_low_ground`, `horror_sea_level`,
    `horror_hanging_wood`, `horror_pumpkings_castle`; retag `dungeon_high_ground` and `dungeon_hollow_gaol` to the
    Kingdom's high ground; delete `horror_high_ground`, `dungeon_sea_level`, `dungeon_low_ground`, `dungeon_boss_arena`
    through the builders. No orphan map.
  - Tables that name the two worlds (§2 of this file): the save book's picker and ink, the run map's colours, effects
    and sound (a castle-district fight plays the Hollow Castle's theme), the dictionary (one realm entry, the other's
    names as its other names), Testing's world list.
  - Docs that name HollowCastle as a world (`MapGDD.md` §2 and §2.2, `NODES.gdd`, `10-DESIGN.md` TBD #70 and #25, `IDEAS.md`,
    `TestingMode.gdd`, `MainPage.gdd`, the style bible's table): rewritten to the merged world.
- **Art** (the lead): the lock is GDD §10.1; the recipe `Tools/realm_art/kh_concept_prompts.json`; the first sheet
  `KHC-KH-KEYS-A` (four colour keys of one composition, image-to-image from HC-C, on Tripo for 20 credits) goes to the owner
  for their pick; then the pick full size and one concept per district; then layers and piece sheets.

## 6. The order agreed before the answers

1. The design goes into the GDDs (the realm in `MapGDD.md` §2 and the style bible; the obstacles in `FOES.gdd` or a
   GDD of their own; the castle fight in `FOES.gdd` §8.5), with the numbers as files under `Data/Balance/`.
2. Opus sessions for the code, one writer per set of files: the obstacles (vine, tree, soul, the pumpkin reused, their
   checks); the merge (pool, saves, tables, dictionary, audio and effects); later the kit and the maps.
3. The lead paints: one sheet of four concept directions for the owner's pick, the full concept of each area for their
   approval, then layers and piece sheets; Tripo's 12 pictures first, then the API within the limit they set.
4. Each piece lands as its own v0.17.x with the checks.

## 7. The second round (2026-12-04 evening): merge, greyboxes, the painted kit

The owner, after the map-pool document: **"Let's do it. Also apply the art assets to the map"**. The 5-hour usage window
had reset. Started, each an Opus 5.5 session in its own worktree from the lead branch at v0.17.10, unversioned commits:
- **`kh-merge`** — `local_d1517da1-3650-4e48-92b6-34bbc7187e0a`, branch `claude/kh-merge-850228`: §5's brief.
- **`kh-greybox`** — `local_9c8c170c-b706-4e35-8ac8-f9f64390640f`, branch `claude/kh-greybox-a8c61f`: the four maps of
  `Docs/KingdomOfHorrorMaps.gdd` §3 as `Maps/kh_drowned_path.json`, `kh_hanging_wood.json`, `kh_hollow_yard.json`,
  `kh_mire_to_gate.json`, built by a new `Tools/realm_maps/build_kh_maps.py` (geometry per map, an empty dressing step).
- **`kh-kit`** — started after v0.17.11 (the pictures and the recipe had to be on its branch). Its brief, word for word:

> Cut the Kingdom of Horror's paintings into its kit, and later dress its maps with it. The lead directs the look: you write the code that cuts, and you show every result as a picture.
>
> **Read first, and only these:** `CLAUDE.md`; `Docs/Art/RealmRepaintPipeline.md` §10 (the method, all of it) and §7 (looking in the engine); `Docs/KingdomOfHorrorMaps.gdd` §2 and §4 (this realm's rules for maps and art) and §3 (what each map is made of: your parts list); `Docs/Art/RealmStyleBible.md` §2 and §8 (what a tile and a map must obey); the recipe `Tools/realm_art/kh_layers_prompts.json` (every sheet's `layer` and `what`); the worked examples `Tools/realm_art/vk_town.py`, `vk_castle.py`, `vk_areas.py`, `vk_grounds.py`, with `aikit.py` and `backdrop.py`; how a map is laid and dressed: `Tools/realm_maps/backdrops.py`, `build_harbour_map.py`, and only the parts of `build_vk_maps.py` you need; `Docs/MapObjects.gdd` §4 (collider tags); `Docs/Art/OpenAIImages.md` §3 (a free sheet painted through the API comes back transparent: its alpha is the cut-out; the in-place runs are on magenta); in `KNOWLEDGE.md` only the caveats whose headings mention the kit, tiles, backdrops, parallax, WaterFx, the map builder or imports.
>
> **The paintings.** Full size in `/Users/cyclops/fableland/ArtOriginals/` (found by `Tools/art_originals.py`); previews and what each one is in `Docs/Art/Realms/KingdomOfHorror/` (`manifest.json`, `layers/`, `components/`, `concept/`).
> - Three district concepts, each one screen (36 m wide) with two fighters standing on its walking line: `KHC-KH-CASTLE-A`, `KHC-KH-MIRE-A`, `KHC-KH-WOOD-A`.
> - Per district, five in-place runs in the concept's frame, on magenta: `…-FAR`, `…-MIDDLE`, `…-NEAR`, `…-WALK` (what is stood on, with its face), `…-FORE`. The recipe's `kept` says which roll of a sheet is used.
> - One Sky plate for all three districts: `KHC-KH-CASTLE-SKY`.
> - Free sheets: `KHC-KH-CASTLE-PIECES` (a wall block that repeats, a gateway with an open arch, a cone roof, a battlement strip, a tower, a timber hoarding), `KHC-KH-GROUNDS` (mud, earth and rock slabs: the body under every cap), `KHC-KH-LIQUIDS` (swamp water, lava, a lava fall, a splash), `KHC-KH-PLATFORMS` (a long limb, a plank walk, a root step, a stone ledge), `KHC-KH-WILD-PIECES` (trees without faces, a stump, a lantern pole, mushrooms, a gravestone, lily pads).
> - Not yours: `KHC-KH-VINE`, `KHC-KH-TREE`, `KHC-KH-PUMPKIN`, `FOE-KH-SOUL`. They are the game's own sprites and another session wires them.
> - What the lead saw in them: `KHC-KH-CASTLE-NEAR` kept the stone corbel of the left ledge on its tower, and `KHC-KH-CASTLE-WALK` has the same ledge with its banner: keep the tower with its corbel as one Near piece and lay the Walk ledge on it. In `KHC-KH-CASTLE-WALK` the round dais stands on the bridge: part them at the walking line. In `KHC-KH-MIRE-WALK` the fallen trunk is joined to the left bank and the round ledge to the middle bank: each pair is one piece with two tops. The hoarding in the pieces sheet is a free-standing timber platform. `KHC-KH-WOOD-FAR` is not used: take `KHC-KH-WOOD-FAR-B`. The free sheets grew small hot-pink sprigs at the feet of the scenery (trees, stump, lantern pole, gravestone) and of the root step: repaint hot pink in scenery, platforms and terrain to the plum around it (a hue remap, not a hole) and print how many pixels changed per piece.
>
> **Part 1 — the kit. Start now.**
> 1. **A cutter**, `Tools/realm_art/kh_kit.py`: one script, one table per district, by §10.4. Strict magenta key for the in-place runs (the realm's banners are crimson and its stone violet: test that neither is eaten) and alpha for the free sheets; pieces are the painted regions that do not touch; each piece graded back to its concept where the concept shows it; everything resampled from the frame's 49.8 px per metre to 64; canvases in whole metres. Measure each concept's walking line from where its fighters stand.
> 2. **What it must export** (names after the Vanilla Kingdom's precedent; keep the three districts apart so a map can mix them):
>    - the Sky plate; per district a backdrop set of far, middle and near pieces with their parallax (`backdrop.json`, `area`: Castle, Mire, Wood), and its foreground pieces;
>    - ground for each district as a strip atlas: the cap cut from the Walk run's own top band (pale moss, the lightest band; the walking line a straight cut) over a body from the slabs (mud, earth, rock) or the wall block, seamless both ways;
>    - every ledge of the Walk runs as a one-way platform whose sprite is the band it lies on, and the platform sheet's limb and plank walk as modules that repeat to any length, the root step and the stone ledge as pieces;
>    - the castle's modules from the pieces sheet: the wall block (seamless both ways, for walls and towers of any size), the battlement strip (repeats sideways), the gateway arch, the cone roof, the tower, the hoarding; from the Near run: windows, torches, the dragon spout, the cauldron on its chains, the banners;
>    - the liquids: the swamp water strip and the lava strip as surfaces that repeat sideways with a body below, the lava fall as a column that stacks, the splash. Give them the game's live effects where an existing `WaterFx` kind fits (a slow drift on lava and on the fall, the mirror on swamp water); add no new shader.
> 3. **Law for every piece:** every standable top is lighter than what is around it (measure it, as the Vanilla Kingdom's kit does, and print the numbers); nothing in the terrain, the walls or the backdrops is magenta or hot pink (that colour is danger only); only a piece tagged `wall` blocks.
> 4. **Kit maps**, as dev maps: `Maps/Dev/kh_kit_castle.json`, `kh_kit_mire.json`, `kh_kit_wood.json`. Each rebuilds its district's opening screen from the pieces, where the concept put them, and carries on past the frame's edges with modules. Nothing from the old code-painted `kh` and `hc` sets in them.
> 5. **Pictures** in `Docs/_handoff/kh-kit/`: for each district the kit map's opening screen beside its concept at the same size; one capture with the camera moved a screen east (to show the parallax and what repeats); a sheet of every exported piece on a dark ground with its name and size in metres.
>
> End your turn after Part 1 with a report of at most 15 lines. The lead looks at the pictures, shows them to the owner and may ask for changes.
>
> **Part 2 — dress the maps. Do not start it until the lead tells you the greyboxes have landed on the lead branch** (`claude/v0-15-protagonist-perf-737039`); then merge that branch into yours. A sibling session is building four greybox maps (`Maps/kh_*.json`) with `Tools/realm_maps/build_kh_maps.py`, whose dressing step is empty and waits for you. You will fill that step for The Drowned Path (the Mire's kit), The Hanging Wood (the Wood's), The Hollow Yard (the Castle's) and From Mire to Gate (all three, by where the player is), and dress PumpKing's Castle in `Tools/realm_maps/build_maps.py` (the arrival strip and terraces in the Wood's kit; the bailey, gatehouse, towers and keep in the Castle's). Dressing moves no collider and adds none: a greybox's shapes are law.
>
> **Not yours:** the world pool, saves and old maps (session `kh-merge`); the greybox geometry (session `kh-greybox`) until Part 2; the vines, the haunted tree, the pumpkin and the soul; the lead-only files named in the background. No image generation: if a painting cannot give you a piece, say which and why, and the lead paints it.
>
> **Checks to run** (build first with `dotnet build Fableland.csproj`; then headless, one at a time, under a scratch HOME: `HOME=<your scratchpad>/home /Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path . --import` once, then `… --headless --path . res://Scenes/<…>Check.tscn`): `MapCreation/MapContentCheck` (it builds and probes every map in `Maps/Dev/` and compiles every `WaterFx` kind), `MapCreation/ObjectEditorCheck`, `MapCreation/ColliderStudioCheck`, `Run/RunWalkCheck`, `Testing/TestingCheck`.
>
> **Done looks like (Part 1):** commits on your branch with messages starting `kh-kit (unversioned):`; the cutter, the exported kit and the three kit maps; the pictures; a hand-off `Docs/_handoff/kh-kit.md` (how to run the cutter; every piece and where it came from; what the paintings could not give; for each bug you hit a caveat as symptom → rule → why, for the lead to file; what is open); every check above green with its count, or its failure explained.

**The lead painted meanwhile** (v0.17.11): twenty-five pictures, `Docs/KingdomOfHorrorMaps.gdd` §4.2. The soul's pose
sheet was refused by OpenAI's moderation; the reworded retry was stopped by the app's permission check and is the
owner's call.

**Still to start:** a session that wires the vine, tree and pumpkin sprites (`KHC-KH-VINE`, `KHC-KH-TREE`,
`KHC-KH-PUMPKIN`) into `Scripts/Obstacles/` in place of the shapes code draws: stems that stack to any length and
thickness, the tree's three faces by state, the pumpkin by ripeness, the ripe face hot pink.

## 8. The second round's landings (2026-12-04, about 22:30 local) and what runs next

All three sessions reported; their branches merged into the lead branch with no conflict:
- **v0.17.12** `kh-merge` — the pool of seven, HollowCastle retired, the castle district, the naming scheme and seventeen
  fine-grained piece sheets. **The owner typed into that session** after its first report: *"Sure standardize the naming
  scheme and don't need to implement other realms yet. If we have credits try to fine grainedly generate other assets"*.
  That is why it did more than its brief; both are recorded in `KingdomOfHorror.gdd` §2.1, §13 and
  `KingdomOfHorrorMaps.gdd` §4.3.
- **v0.17.13** `kh-greybox` — the four maps and `KhMapsCheck`.
- **v0.17.14** `kh-kit` Part 1 — the cutter, the kit, three kit maps.

**Running:** `kh-kit` Part 2 (told at 22:50 local): merge the lead branch, change three things in the kit (no ruled line
on low caps; a lava fall that pours from a spout and is not a rectangle; the Mire's back water), cut the seventeen new
sheets as variants, follow the naming scheme, make its four sets one realm by data with the castle's medium on the
Castle's set, then dress The Hollow Yard, The Drowned Path, The Hanging Wood, PumpKing's Castle and From Mire to Gate in
that order, **one commit per map**, pictures in `Docs/_handoff/kh-kit/dressed/`. The 5-hour usage window stood at 75 %
(resets 01:50 local), so it may be cut off mid-way: it carries on from its hand-off when next woken.

**Not sent yet (held for the usage window): the sprites follow-up, for `kh-vines`**
(`local_434a99cc-6551-4c19-ac04-e48a20f07177`, which wrote the obstacles). Send it word for word:

> A follow-up on your obstacles: their painted sprites are ready, and the lead asks you to wire them in place of the
> shapes code draws. First merge the lead branch `claude/v0-15-protagonist-perf-737039` into yours: it holds your work as
> landed (v0.17.8), the soul, the world merge, four new maps and the painted kit.
>
> **The sheets** (full size in `/Users/cyclops/fableland/ArtOriginals/`, found by `Tools/art_originals.py`; read there,
> never write there; transparent PNGs, their alpha is the cut-out; what each holds: `Tools/realm_art/kh_layers_prompts.json`
> and `Docs/KingdomOfHorrorMaps.gdd` §4.2):
> - `KHC-KH-VINE`: a slim stem and a thick braided stem, each running top to bottom and cut straight so copies stack; a
>   root clump; a tip with a closed bud; a cut stump; three thorn clusters.
> - `KHC-KH-TREE`: one haunted tree four times: asleep (eyes shut), awake (magenta eyes, a jagged mouth), angry (eyes and
>   mouth wide), cut down (its stump).
> - `KHC-KH-PUMPKIN`: unripe (green), ripening (a faint face), ripe (its face lit hot pink), flying, spinning, smashed.
>
> **Build:**
> 1. A small cutter, `Tools/realm_art/kh_sprites.py`, that cuts the three sheets into sprites under
>    `Assets/Sprites/Obstacles/` (64 px per metre at the size each is drawn in the game; the stems made seamless end to
>    end), and writes a contact sheet.
> 2. The vine drawn from them: the root at its root, the stem repeated along its length and scaled across to its
>    thickness (slim under 2 m, braided from 2 m), the tip at its growing end, the cut stump while it rests; upright,
>    sideways or hanging by rotation. The picture is sized from the same numbers as the body, so it never drifts from
>    the hitbox, and it grows as the body grows.
> 3. The tree: asleep while it grows back or before its fight begins, awake when grown, angry while it carries a
>    ripening or ripe pumpkin or just after it is struck, the stump while it rests; its picture fitted to its trunk's
>    body, the crown above the body as picture.
> 4. The pumpkin on a vine or in a tree: unripe when it appears, ripening through the ripen time, ripe at its end,
>    flying when shot (turned along its path), smashed where it bursts. Decide from the code whether the Black Prison's
>    pumpkins take the same sprites (the owner approved "the Black Prison's patch gets the new look"); if PumpKing's own
>    ult would change in a way a check or a GDD forbids, leave his as they are and say so.
> 5. The realm's colour law: hot magenta-pink is danger only, and these sprites are what wears it. Keep the flash on a
>    hit and the foes' red telegraph where they exist.
> 6. No number moves: bodies, damage, timings and `Data/Balance` files are untouched; the numbers probe before and after
>    must match.
>
> **Pictures** in `Docs/_handoff/kh-vines/sprites/`: a vine upright at 1 m and at 3 m thick, one sideways, one cut; the
> tree in its four states; the pumpkin through its ripening and in flight; one capture in The Hollow Yard
> (`Maps/kh_hollow_yard.json`) with the gate's vine.
>
> **Not yours:** the maps and their builders, the kit (`Tools/realm_art/kh_kit.py`; the `kh-kit` session is dressing the
> maps), the soul (its sheet is not painted), the lead-only files.
>
> **Checks:** build; `Obstacles/ObstacleCheck`, `MapCreation/KhMapsCheck`, `MapCreation/MapContentCheck`,
> `Feedback/VfxCheck`, `Feedback/FeedbackCheck`, `Bosses/BossFightCheck` alone, and the numbers probe before and after.
>
> **Done looks like:** commits `kh-vines (unversioned): …`; your hand-off extended with a section for this; the pictures;
> every check green with its count. Report in at most 15 lines.

**For the owner, open:** whether to retry the soul's pose sheet with milder wording; The Hollow Yard's lava fall as a
toll on the low road; the 9 m gates and the trees' mounds (a jump rises 8.27 m); souls in The Drowned Path nest 2 m over
its top limbs; my readings of their answers (§4); retiring the six old maps once the five are dressed and seen.

