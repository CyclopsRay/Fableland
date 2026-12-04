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

- **`kh-vines`** — session `local_434a99cc-6551-4c19-ac04-e48a20f07177`, Opus 5.5, branch `claude/kh-vines-fa33e3`
  (worktree `kh-vines-fa33e3`): the vine, the tree, the pumpkin shared with the Black Prison, the Vine Zone, the castle's
  gatehouse, the obstacle check. Hand-off: `Docs/_handoff/kh-vines.md` on its branch.
- **`kh-souls`** — session `local_ac1b19f9-ba2b-41ec-a79c-471714426e32`, Opus 5.5, branch `claude/kh-souls-50f6c6`: the soul,
  the spawner's third kind, the soul check. Hand-off: `Docs/_handoff/kh-souls.md` on its branch.
- Both commit unversioned work; the lead lands each `--no-ff` with a version bump. They both add rows to
  `BalanceRegistry` and `DictionaryRegistry` and move DictionaryCheck's counts: expect to join those by hand. The vine's
  solid part sits on the Ground layer and the soul does not collide with it; check that the two agree when both are in.
- **Not started: `kh-merge`** (GDD §2), held back for the usage window. Its brief, when it starts (Opus, from the lead
  branch after the first two land, so it sees their rows):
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
