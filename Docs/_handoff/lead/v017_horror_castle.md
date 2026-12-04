# v0.17 — the horror castle: the owner's brief, what the game has, what was asked

Written by the lead on 2026-12-04 at v0.17.2. **Nothing is designed, generated or built yet**: the owner asked to
discuss first. This file is where the next step starts; it is replaced by the GDD sections once the answers are in.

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
- **His castle today** (`FOES.gdd` §8.5, rebuilt v0.15 round 2): a wood strip, four terraces 24 m up, the bailey with a
  painted gate and a curtain wall, a 6 m front tower and a 28 m back tower, the keep. Picture:
  `Docs/_handoff/pumpking/r2/castle_map.png`.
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

## 3. The decisions page

**https://claude.ai/artifact/DrRvGnsdd3Wkr8Kzh2cuBk** — "Horror Castle Decisions", published 2026-12-04. Fifteen
questions, each with the lead's pick first, and one free note. Answers are in its database, collection `answers`, one
document per id: `{choice: "a"|"b"|"c", label, note, at}`. Read it with ArtifactData before interpreting a reply.
Source: `v017_horror_decisions.html` beside this file (its three pictures are `HC-C.jpg`, `KH-C.jpg` and
`castle_map.png`, named above).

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
| `hc-wall` | the castle wall | 12 m: Cleopastar jumps it, Soul Form and Crane Flight cross, the rest cut the gate's vine | b: 18 m; c: sealed to the top |
| `hc-numbers` | starting numbers | the page's table (below) | b: change some |
| `hc-budget` | OpenAI spend | up to $10 | b: $5; c: another limit |
| `hc-parallel` | code beside art | yes: Opus builds vines and souls as plain shapes during the concept round | b: art first |
| `hc-calls` | twelve smaller calls | all fine | b: change something |
| `hc-more` | anything not asked | (a note only) | |

**The starting numbers proposed.** Vine: 60 hp at level 1 (tree 180), scaling as a foe; touch 15 damage, 8 m/s shove,
0.3 s stun, at most once per 0.9 s on a body; growth 0.5 / 1.5 / 4 m/s per vine; length 2–12 m per vine; rest before
growing back 8 s (tree 20 s); pumpkins from the high step: the first after 10 s uncut, ripening 3 s in plain sight, then
one every 6 s, flying as the Black Prison's; from the higher step thrown at the nearest player within 20 m. Soul: 25 hp;
wandering 4.5 m/s, chasing **9 m/s (the owner's)**; scope 12 m; haunt **1 s stun (the owner's)**, no damage; blast from
the higher step: within 1.5 m of a player or on death, swelling 0.5 s, 3 m wide, 30 damage and the 1 s stun; 2 / 3 / 4
souls a map at LV1 / LV2 / LV3 and the boss fight. The gate's vine: fast, grown at the start.

**The twelve smaller calls** (`hc-calls`): vines block foes too and hurt only the player's side (PumpKing included when
played); a map may mark a vine as grown; a haunted tree hangs its pumpkins in its branches and closes TBD #25; vine
zones low and soul zones high as rule zones, plus hand-placed vines; swamp water is waded (the Forgotten City's rule)
and harmless, lava stays; bear traps, wisps and spikes leave, lava, the slope, chains, cobwebs and fog stay; souls in
the fighters' house style, vines, trees and pumpkins in the realm's gouache with one hot colour for danger; the wood
keeps KH's waltz and the high-ground maps play HC's theme; the Black Prison's patch gets the new look; Testing opens the
new maps with an obstacle level; zone 6 borrows the maps with their obstacles at 7–8; the dictionary lists vine, tree
and soul under foes.

## 4. After the answers

1. The design goes into the GDDs (the realm in `MapGDD.md` §2 and the style bible; the obstacles in `FOES.gdd` or a
   GDD of their own; the castle fight in `FOES.gdd` §8.5), with the numbers as files under `Data/Balance/`.
2. Opus sessions for the code, one writer per set of files: the obstacles (vine, tree, soul, the pumpkin reused, their
   checks); the merge (pool, saves, tables, dictionary, audio and effects); later the kit and the maps.
3. The lead paints: one sheet of four concept directions for the owner's pick, the full concept of each area for their
   approval, then layers and piece sheets; Tripo's 12 pictures first, then the API within the limit they set.
4. Each piece lands as its own v0.17.x with the checks.
