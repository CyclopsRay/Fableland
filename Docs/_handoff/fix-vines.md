# fix-vines — the haunted vine is a family of four plants by height (2026-12-13)

Branch `worktree-agent-ae450d4e80313461b`, on top of `ec333ea` (v0.22.3). No version bump: the lead's.
Design: `Docs/KingdomOfHorror.gdd` §5.2a (and §5.6, §7.2, §13). Art record: `Docs/Art/Realms/KingdomOfHorror/`
(the three sheets, their prompts, model and inputs in `manifest.json`) and `Docs/Art/RikaAnimation.md` §12 (the clips).

## The owner's words (2026-12-13)

> 5. 生成几种高矮不同的haunted vine，以及对应的动画，不要用一个翻来覆去的做。小的可以是haunted bush，等等，不同规格各的

Several haunted vines of different heights, each with its own animation; not everything made out of one, turned this
way and that; the small one can be a haunted bush, and so on; each with its own specifications.

## 1. What was there, and what is there now

Until now ONE painted vine was drawn at every length from 2 to 12 m: turned for its direction, one in two mirrored by
where it stood, a thick one drawn as itself beside its own mirror image. Now:

| | **Haunted Bush** | **Haunted Briar** | **Haunted Vine** (as it was) | **Great Haunted Vine** |
|---|---|---|---|---|
| A vine this long is this plant | 1–2 m | over 2, up to 4 m | over 4, up to 7 m | over 7, up to 12 m |
| Its look | a squat dome of curled shoots round a bud | a leaning stem forking into three clawed branches | two braided stems, a hooked tip with a bud | a straight pillar of three twisted stems, a bud in a ring of thorns |
| To a fighter (a jump is 8 m) | stepped or hopped over | an easy hop | a full jump | at the edge of a jump or past it: cut it |
| Health (level 1) | 30 | 45 | 60 | 100 |
| Touch: damage · shove · stun | 8 · 5 m/s · 0.2 s | 12 · 6.5 m/s · 0.25 s | 15 · 8 m/s · 0.3 s | 20 · 10 m/s · 0.4 s |
| Growth: slow · medium · fast | 0.25 · 0.75 · 2 m/s | 0.4 · 1.2 · 3 m/s | 0.5 · 1.5 · 4 m/s | 0.6 · 1.8 · 4.5 m/s |
| Growth time, middle of its span, medium (measured) | 1.5 m in 2.00 s | 3 m in 2.50 s | 5.5 m in 3.67 s | 9.5 m in 5.28 s |
| Rest before growing back | 5 s | 6 s | 8 s | 12 s |
| Numeric file, `Data/Balance/Obstacles/` | `HauntedBush.json` | `HauntedBriar.json` | `HauntedVine.json` | `HauntedGreatVine.json` |
| Body class, `Scripts/Obstacles/` | `HauntedBush` | `HauntedBriar` | `HauntedVine` | `HauntedGreatVine` |
| Dictionary entry, `Data/Dictionary/Foes/` | `haunted_bush` | `haunted_briar` | `haunted_vine` | `haunted_great_vine` |
| Kind in the library (its starting length) | `kh.haunted_bush` (1.5 m) | `kh.haunted_briar` (3 m) | `kh.haunted_vine` (5 m) | `kh.haunted_great_vine` (9 m) |
| Pictures, `Assets/Sprites/Obstacles/` | `HauntedBush/bush_*` | `HauntedBriar/briar_*` | `HauntedVine/vine_*` (unchanged) | `HauntedGreatVine/greatvine_*` |
| Stills drawn for | 2 m | 4 m | 12 m | 12 m |
| Growth frames (of Rika's 64) | 57 | 45 | 58 | 57 |

Everything not in the table is the vine's, the same for all four (the three new files are `basedOn` the vine's and list
only what differs): thickness 1–3 m, the touch's 0.9 s, burning 14 a second, Fruit and Aim, a platform while it grows,
a stump that grows back. The haunted vine's own numbers did not move.

**Why four, and why these.** The owner asked for several heights and named the smallest. A jump is 8 m, so height is
what a vine is to a fighter: something stepped over, an easy hop, a full jump, a wall to cut. Four plants give each of
those a face. The lead's example (a bush about 1.5 m, a short vine about 3 m, today's vine, a tall one about 7 m)
became four spans that tile 1 to 12 m, so that every length a map already asks for has a plant and no shipped map had
to change: the gates' vines (5 and 6 m) stay the vine with its numbers; the tall one begins just over 7 m.

## 2. How it works

- **The length decides the plant.** `Scripts/Data/Numbers/Obstacles/HauntedVineFamily.cs` (pure data): the four plants,
  smallest first; `For(lengthM)` is the smallest plant whose file's `body.maxLengthM` holds the length; the spans are
  each file's `body.minLengthM`/`maxLengthM` and must tile (`Validate`, held by BalanceCheck and ObstacleCheck). On the
  line between two a vine is the smaller plant (4 m is a briar).
- **The bodies.** `Scripts/Obstacles/HauntedVines.cs`: `HauntedVines.For(spec)` gives the body of the plant a map's
  settings make. `HauntedBush`, `HauntedBriar`, `HauntedGreatVine` subclass `HauntedVine` and only name their plant
  (`Plant`), from which the vine reads its file (`NumbersPath`) and its pictures (`Art`).
- **The map.** `HauntedBehaviour.Vine` lays `HauntedVines.For(the copy's settings)`: a placed vine and a Vine Zone's
  vine are the plant their length makes, whichever kind they were placed as. The four kinds are four starting lengths
  in the library. The editor's ⚙ takes 1 to 12 m and says which plant the length is.
- **The Vine Zone** (`RuleResolver.Obstacles.cs`, `HorrorTileSet`): its table names the four plants by their kinds and
  the tree (weights 3, 3, 4, 2 and 4). At each root only the kinds whose least length has room are in the draw; the
  length is then drawn from that plant's whole metres and cut to the room. Draw order unchanged: the count, one
  shuffle of the roots, then per attempt the kind, the length, the speed. A root where nothing fits takes no draw.
- **The look** (`HauntedVine._Draw`, `Looks`, `Shown`): each plant is drawn only over its own span, sized by its
  length, widened or slimmed toward its thickness within 0.75 to 1.35 (it was 0.6 to 1.6 for the one vine), turned for
  its direction and **never mirrored**. A body too thick for one plant (over 2.1 of its own stem at full length: the
  gates, 3 m) is two different plants side by side: the plant, and behind it the next smaller of the family (the
  bush: a second bush, 0.86 the size).
- **The art tools.** `khd_stages.py` and `khd_growth.py` know the three new plants. New in `khd_stages.py`: a plant
  wider than it is tall is set smaller in Rika's frame (`RIKA_SIDE`), and a leaning stem's thickness is read with its
  thorns (`column: "reach"`, the briar). Running them on the vine and the tree gives the same bytes as before.

## 3. Every picture's provenance

**Stills** — one sheet per plant, three ages at one scale. Service: OpenAI's API through `Tools/openai_image/openai_image.py`
(`run Tools/realm_art/khh_vines_prompts.json --all --realm KH --background transparent`), model `gpt-image-2.5-sunburst`,
quality high, 1792 × 1024. Attached to every one, as the look: `KHF-KH-VINE-STAGES` (the vine's own stage sheet),
`KHC-KH-VINE` (the first round's vine pieces), `KHC-KH-REALM-B` (the realm's key picture B). One roll each; all three
accepted on the first roll (the settled paint, transparent ground, nothing cut off).

| Picture | Prompt | Cost | Cut into (`khd_stages.py`) |
|---|---|---|---|
| `KHH-KH-BUSH-STAGES` | `khh_vines_prompts.json`, that id | $0.0754 | `HauntedBush/bush_stage{1,2,3}.png`, `bush_stages.json`, `_stages/stage{1,2,3}_256.png` |
| `KHH-KH-BRIAR-STAGES` | same file | $0.0756 | `HauntedBriar/briar_…` |
| `KHH-KH-GREATVINE-STAGES` | same file | $0.0756 | `HauntedGreatVine/greatvine_…` |

Originals (full size): `/Users/cyclops/fableland/ArtOriginals/KHH-KH-*.png` (the durable folder, not in git). Previews
and manifest rows: `Docs/Art/Realms/KingdomOfHorror/components/`, `manifest.json`. Ledger: `Tools/openai_image/ledger.jsonl`.

**Growth** — Rika (`api.rika-ai.com`, `generate-v2`, 256 px, 32 frames, the end picture pinned, green key) through
`Tools/rika/rika.py`; each clip's start and end are that plant's own stage frames. 8 credits a clip.

| Clip | Job file, job | Take, gen id | Frames kept | What came back |
|---|---|---|---|---|
| bush 1→2 | `hauntedbush.json`, `grow12` | first, `abfe6b2f` | 32 of 32 | rose a little past its end picture (144 px against 135), settled back |
| bush 2→3 | `grow23` | first, `ee5684b5` | 25 of 32 | steady; the bud rises at its heart |
| briar 1→2 | `hauntedbriar.json`, `grow12` | first, `caceb103` | not used | the spike rose to 229 px against 138 and forked only as it sank back |
| briar 1→2 | `grow12`, take `b` | `23195af2` | 15 of 32, **used** | the same overshoot (230 px) although asked not to; one more frame at the join |
| briar 2→3 | `grow23` | first, `960f6b7a` | 30 of 32 | steady; two prongs become three clawed branches |
| great vine 1→2 | `hauntedgreatvine.json`, `grow12` | first, `ef9017eb` | 32 of 32 | steady, sank 20 px into its end pose |
| great vine 2→3 | `grow23` | first, `d1ea8b76` | 25 of 32 | steady; the crowned bud forms last |

Raw sheets, the pictures sent and each call's record: `Assets/Sprites/Obstacles/<Plant>/<stem>_grow{12,23}/_rika/`.
Joined, graded to the stills and measured: `<stem>_grow.png`, `<stem>_grow.json` (`khd_growth.py`).
Ledger: `Tools/rika/ledger.jsonl`. No last frame was a ghost (looked at each beside its end picture).

Thrown away: nothing painted; one Rika take not used (the briar's first `grow12`, kept in the job file as the fallback).

## 4. What was spent

| Service | Cap | Spent |
|---|---|---|
| OpenAI API (GPT Image 2.5 Sunburst) | $0.70 | **$0.2266**, three pictures |
| Rika | 160 credits | **56 credits**, seven clips (998 → 942) |

No other paid service, no browser, no desktop control.

## 5. Files

- **New data:** `Data/Balance/Obstacles/HauntedBush.json`, `HauntedBriar.json`, `HauntedGreatVine.json`;
  `Data/Dictionary/Foes/HauntedBush.json`, `HauntedBriar.json`, `HauntedGreatVine.json`;
  `Assets/Objects/KingdomOfHorror/haunted_bush.object.json`, `haunted_briar.object.json`, `haunted_great_vine.object.json`.
- **Changed data:** `HauntedVine.json` (its span is 4 to 7 m; it was the limits 2 to 12 of every vine);
  `haunted_vine.object.json` (starts at 5 m, not 4, so the library's vine is a vine); `kh.catalogue.json`;
  the vine's and the tree's dictionary entries (related plants; the vine says it is one of four).
- **New code:** `Scripts/Data/Numbers/Obstacles/HauntedVineFamily.cs`; `Scripts/Obstacles/HauntedVines.cs`,
  `HauntedBush.cs`, `HauntedBriar.cs`, `HauntedGreatVine.cs`; `Scripts/Obstacles/Dev/ObstacleCheck.Family.cs`
  (and their six `.cs.uid`).
- **Changed code:** `HauntedVine.cs` (the plant, the look), `HauntedObstacle.cs` (`Numbers`), `ObstacleArt.cs` (paths,
  `FullM`), `HauntedBehaviour.cs`, `ObstacleSettings.cs`, `RuleResolver.Obstacles.cs`, `HorrorTileSet.cs`,
  `ObstacleSettingsDialog.cs`, `BalanceRegistry.cs`, `DictionaryRegistry.cs`; checks `ObstacleCheck.cs`,
  `BalanceCheck.cs`, `KhMapsCheck.cs`, `ObjectEditorCheck.cs`; dev `ObstacleShots.cs`.
- **Art:** `Assets/Sprites/Obstacles/HauntedBush/`, `HauntedBriar/`, `HauntedGreatVine/`;
  `Tools/realm_art/khh_vines_prompts.json`, `khh_family_sheet.py`, `khd_stages.py`, `khd_growth.py`;
  `Tools/rika/jobs/hauntedbush.json`, `hauntedbriar.json`, `hauntedgreatvine.json`; both ledgers; the realm's manifest.
- **Docs:** `Docs/KingdomOfHorror.gdd`, `Docs/Tech/T60-DATA-FILES.md`, `Docs/Art/RikaAnimation.md`, this file and its pictures.
- **Not touched:** every map file (`Maps/`), `kh_hollow_yard` and its builder, `project.godot`, the version files,
  `Migration.md`, `HANDOFF.md`, `CLAUDE.md`, `KNOWLEDGE.md`, `Docs/Instructions/`, `.claude/skills/`.

## 6. Checks (2026-12-13, all twelve run one after another on `e6a54e5`, the last commit that changes code or data; `dotnet build` 0 errors, 0 warnings)

| Check | Result line |
|---|---|
| `Scenes/Obstacles/ObstacleCheck.tscn` | `ObstacleCheck: OK (595 checks)` (337 before) |
| `Scenes/MapCreation/KhMapsCheck.tscn` | `KhMapsCheck: OK (3547 checks)` |
| `Scenes/MapCreation/MapContentCheck.tscn` | `MapContentCheck: OK (5124 checks, 565 tile kinds)` |
| `Scenes/MapCreation/GoalPlacesCheck.tscn` | `GoalPlacesCheck: OK (4540 checks, 580 goal points, 28 notes)` |
| `Scenes/Liquids/LavaTrapCheck.tscn` | `LavaTrapCheck: OK (71 checks)` |
| `Scenes/Data/BalanceCheck.tscn` | `BalanceCheck: OK (312 checks, 49 files)` |
| `Scenes/Data/DictionaryCheck.tscn` | `DictionaryCheck: 60 entries (5 protagonists, 16 bosses, 14 foes, 14 items, 11 realms); 3066 checks, 0 errors, 0 warnings — PASS` |
| `Scenes/Dev/CollisionOverlayCheck.tscn` | `CollisionOverlayCheck: OK (96 checks)` |
| `Scenes/Run/RunWalkCheck.tscn` | `RunWalkCheck: OK (2077 checks, 7 worlds)` |
| also: `Scenes/MapCreation/ObjectEditorCheck.tscn` | `ObjectEditorCheck: OK (117 checks)` (the ⚙ and the library's four kinds) |
| also: `Scenes/Foes/SoulCheck.tscn` | `SoulCheck: OK (72 checks)` (it plays a fight on `kh_hanging_wood`) |
| also: `Scenes/Bosses/BossFightCheck.tscn` | `BossFightCheck: OK (761 checks, 16 boss(es))` (the castle's terrace vine is a briar now) |

ObstacleCheck's own lines for the family:

```
obstacle family        4 plants: Haunted Bush 1–2 m, 30 HP, touch 8, rest 5 s · Haunted Briar 2–4 m, 45 HP, touch 12, rest 6 s · Haunted Vine 4–7 m, 60 HP, touch 15, rest 8 s · Great Haunted Vine 7–12 m, 100 HP, touch 20, rest 12 s · no two stills alike (closest 0.70: briar/greatvine stage 1)
obstacle family grows  bush 1.5 m in 2.00 s · briar 3 m in 2.50 s · vine 5.5 m in 3.67 s · greatvine 9.5 m in 5.28 s · touch bush 8 · briar 12 · vine 15 · greatvine 20 · rest bush 5.0 s · briar 6.0 s · vine 8.0 s · greatvine 12.0 s, then each grows back · a 3 m thick vine is briar + vine
obstacle family zone   24 fights with room for all: 52 vines (11 bush, 8 briar, 16 vine, 17 greatvine) · 2 m high: 22, none over the bush · 4 m high: 11, none over the briar · 7 m high: 19, none over the vine · the same seed deals the same
obstacle family map    11 of 11 copies are the plant their length makes: each kind as dropped, the old kind at every plant's length, a bush's kind lengthened, the line between two
```

What the family's part of the check holds (`ObstacleCheck.Family.cs`): the spans tile and the length decides, to the
top of each span, on the line between two, and outside the family's span · each plant has its own class, identity,
file and specifications · its three stills and its growth are in its own folder, no file is two plants', its stills
are drawn for its longest, its growth only rises, starts on its sprout and passes its young stage · no still is
another plant's, as painted or turned over (outlines compared from the picture files) · each builds from a map's
settings, is its sprout before the fight, grows in its file's time showing its own frames in order, rests on its
grown still, strikes with its file's damage, shove and stun, is cut down to its sprout, rests its file's time and
grows back whole · a thick body is two different plants · the zone's table names every plant by a kind that is that
plant, deals every plant where all have room, each at a whole length of its own span, nothing taller than fits a low
zone, and the same for the same seed · a map's copy is the plant its length makes, whichever kind it was placed as.

## 7. Deliberate breaks (each rebuilt, run, seen to fail by name, restored; the check is green again after)

| # | The rule broken | How | The check said |
|---|---|---|---|
| 1 | The length decides the plant | `HauntedVineFamily.For` returns the vine for every length | 65 problems: `family: a vine 1.5 m or 2 m long is the Haunted Bush (it is HauntedVine and HauntedVine)`, `family: the body of a 1.5 m vine is a HauntedBush (it is a HauntedVine …)`, … |
| 2 | No plant is another's picture turned over | the briar's grown still replaced by the vine's, mirrored (the file itself) | 1 problem: `family: the Haunted Briar's stage 3 is the Haunted Vine's picture (0.57 alike as painted, 0.99 turned over; a different plant is under 0.9)` |
| 3 | Each plant reads its own numbers | `HauntedVine.NumbersPath` names the vine's file for every plant | 25 problems: `family: the Haunted Bush's body reads its own file (Obstacles/HauntedBush)`, `… is 4.00 m with 60 health; its length is 1.5 m and its file says 30`, `… grows 1.5 m in 2.67 s; its file's 0.75 m/s takes 2.00`, … |
| 4 | A Vine Zone deals only what fits a root | the dealer's fit test loosened to "one cell is enough" | 3 problems: `vine zone: a zone 2 m high deals only what fits it, nothing taller than the Haunted Bush (19 of 22 did not fit)`, and the same at 4 m and 7 m |
| 5 | The same seed deals the same | the dealt length drawn from `System.Random.Shared` | 40 problems: `vine zone: seed 0 deals the same twice (the same kinds on the same roots with the same settings)`, … |
| 6 | A thick body is two different plants | `Companion` returns the plant itself, at full size | 2 problems: `family: a vine 3 m thick is two different plants side by side (HauntedVine + HauntedVine)`, `family: the smallest plant, too thick for one, is two of its own, one smaller (…)` |

## 8. Pictures

For the owner, in the scratch folder `/private/tmp/claude-501/s/183330868486/scratchpad/agents2/vines/shots/`
(small copies of the in-map ones are in the repo, `Docs/_handoff/fix-vines/ingame/`):

- `family_stills.jpg` — every plant's three stills side by side at one scale beside a 2 m fighter, with its span and
  numbers (`Tools/realm_art/khh_family_sheet.py`; also `Docs/_handoff/fix-vines/family_stills.jpg`).
- `family_growth.jpg` — a strip of each plant's two growth clips. `growth/<stem>_grow_frames.png` — every frame;
  `growth/<stem>_grow.gif`, `<stem>_grow_steps.jpg` — the growth at the game's size beside a fighter.
- `row_castle/family_{sprouts,growing,grown,cut}.png` — the four standing in a row in the wood of PumpKing's Castle, in
  the game's window (`ObstacleShots --family --map=horror_pumpkings_castle --lineup=12,76 --apart=4.5`).
- `castle/gate_closed.png`, `castle/vine_pumpkin.png` — the castle's gate (the vine with a briar beside it) and its
  terrace vine, now a briar, with a pumpkin on it.
- `lava_wheel/`, `pumpkin_furnace/`, `witchs_cauldron/` — three maps as a fight builds them (their Vine Zones dealt):
  the whole map and a look at the game's zoom.

## 9. My choices, for the owner (each marked "(mine; the owner's to change)" in the GDD)

1. **Four plants, and their names**: Haunted Bush, Haunted Briar, Haunted Vine, Great Haunted Vine (闹鬼灌木、闹鬼荆棘、
   闹鬼藤蔓、闹鬼巨藤).
2. **The spans**: 1–2 m, to 4 m, to 7 m, to 12 m. A vine may now be 1 m long (it was 2 m at least).
3. **Every number of the three new plants** (the table in §1): health, touch, speeds, rest. The vine's own are untouched.
4. **All four Fruit and Aim** like the vine (a level-4 bush grows a pumpkin too).
5. **The length decides the plant**, and the four kinds are only starting lengths: a "Haunted Bush" lengthened to 9 m
   plays as a great vine. The other way would be a plant pinned to its kind.
6. **A thick body is two different plants** (the plant and the next smaller), where it was a vine and its mirror image.
7. **The Vine Zone's mix** where everything fits: 3 bushes, 3 briars, 4 vines, 2 great vines to 4 trees.
8. **Without any map changed**: the castle's terrace vine (4 m) is a briar (45 health, a touch of 12, 0.4 m/s where the
   vine was 60, 15, 0.5); the two gates are the vine with a briar beside it.
9. **No plant placed by hand**: the brief allowed it; the zones already deal the family on every map, and a placed
   vine changes a map's roads. A great vine needs 8 m of room: today only a zone that gives it that much deals one
   (the Pumpkin Furnace's west flat is 9 m high), and no map places one by hand.

## 10. A QA-manual entry (for `Docs/Instructions/40-QA.md`, which this branch may not edit)

> **The haunted vine's family (2026-12-13)** — run the obstacle check after touching `Scripts/Obstacles`, a
> `Data/Balance/Obstacles/Haunted*.json`, the Vine Zone's dealer or its table (`RuleResolver.Obstacles.cs`,
> `HorrorTileSet.cs`), a `kh.haunted_*` kind, or a plant's pictures (`Assets/Sprites/Obstacles/Haunted*/`,
> `Tools/realm_art/khd_stages.py`, `khd_growth.py`):
>
> ```bash
> Godot --headless --path . res://Scenes/Obstacles/ObstacleCheck.tscn      # exit 0 = clean (595 checks)
> Godot --path . --resolution 1152x648 res://Scenes/Obstacles/ObstacleShots.tscn -- --out=/abs/dir --family --map=horror_pumpkings_castle --lineup=12,76 --apart=4.5
> /opt/homebrew/bin/python3 Tools/realm_art/khh_family_sheet.py /abs/dir   # every still at one scale, a strip of each clip
> ```
>
> The check holds, for the four plants (bush, briar, vine, great vine): the spans of lengths tile and a vine's plant
> follows its length; each has its own numeric file, class, dictionary identity and pictures, and no still is
> another's, straight or mirrored; each grows through its own frames in its file's time, strikes with its file's
> touch, is cut, rests and grows back; a body too thick for one plant is two different plants; a Vine Zone deals only
> the plants that fit a root, and the same for the same seed; a map's copy is the plant its length makes.
> By eye, in the shots: four different plants at their sizes beside the fighter; none mirrored; each growing from its
> own sprout; the castle's gate a vine with a briar beside it.
> After changing a span (`body.minLengthM`/`maxLengthM`) also run BalanceCheck (the spans must tile), KhMapsCheck and
> MapContentCheck (what the zones deal moves with the spans), and draw the plant's stills again if its longest grew
> (`khd_stages.py`: a still is never scaled up).

## 11. Caveats (symptom, rule, why) — for the topic skills, which this branch may not edit

**`fableland-map-editor-objects`**

- **A body chosen by a number has one door.** Symptom (caught in the check, before any map): `ObstacleCheck` laid its
  vines with `new HauntedVine()` at 4 m and went on passing with the vine's numbers, while the game lays a briar at
  4 m. Rule: whoever makes a vine from a map's settings asks `HauntedVines.For(spec)` and never names a class; a check
  that holds a vine to the vine's own file lays it 5 or 6 m long. Why: the class is the plant and the length picks
  the class before the body exists; `new HauntedVine()` only clamps a length into the vine's own span.
- **When a file's limit becomes one plant's span, move every reader.** Symptom (avoided): `HauntedVine.json`'s
  `minLengthM`/`maxLengthM` were "what a map may ask of a vine" and had four readers (the editor's ⚙, its clamp, the
  Vine Zone's dealer, the art tool's comment). Rule: what a map may ask is the family's span
  (`HauntedVineFamily.MinLengthM`/`MaxLengthM`, `Clamp`); a file's own pair is the lengths that ARE that plant. The
  tree inherits the vine's pair through `basedOn` and does not read it. Why: a number whose meaning narrows keeps its
  name, so nothing fails to compile.
- **A dealer puts only what fits in its draw** (the v0.6.17 rule, for the obstacle dealer). Symptom (avoided): with
  the kind drawn before the room was known, a great vine drawn on a 6 m root wasted the attempt, and a zone dealt
  fewer pieces than its count (MapContentCheck wants two a fight). Rule: per root, measure each kind's room first;
  only the kinds whose least length fits are in the weighted pick; a root where nothing fits takes no draw. Why:
  fitting is a rule, not an outcome. Changing the table or the order of draws re-deals every seed: run KhMapsCheck and
  MapContentCheck after.
- **A kind that is only a starting length says so.** A copy of `kh.haunted_bush` lengthened to 9 m plays as a great
  vine. KhMapsCheck knew a placed obstacle by two kind ids and would have left a placed bush out of its reach model
  (its trigger shape reads as "a mechanism's own"); it now asks the kind's behaviour.
- **One plant or two is decided at the full length, not at the reach.** Symptom (avoided): a great vine under a 3 m
  ceiling is sized for 3 m; measured there its stem is 0.44 m in a 1 m body, over the "two plants" threshold, and it
  would have been drawn as two. Rule: size a picture by the reach, decide the pair by the body's full length.

**`fableland-realm-art`**

- **A leaning stem has no column over its root.** Symptom (caught on the first measure): the briar's bare stem is
  0.13 of its height; at 3 m in a 1 m body the game would have widened it past its limit and drawn two briars for
  every one. Rule: for a plant whose stem leans, the cutter reads the body as what covers the stem with its thorns
  either side of the root (`khd_stages.py`, `column: "reach"`). Why: the game's body is centred on the root.
- **A plant wider than it is tall is set smaller in Rika's frame**, 8 px clear at each side, and the sidecar records
  the height it stands at (`rika.full_px`).
- **Words do not hold a height between two pinned pictures.** The briar's first clip overshot to 229 px against 138;
  a second take asked not to grow taller overshot to 230. Read by height; the next thing to try is a middle picture.
- **A growth read by height never shows the frames that settle back**, the young stage's own frame among them (all
  four plants, the vine included). A check that compares the young frame with the young still allows for the
  overshoot (a tenth of the height).

**`fableland-headless-checks`**

- **Twenty-four seeds are not a distribution.** Symptom: the family's zone probe dealt 17 great vines of 66 pieces
  against a weight of 2 in 16, and looked like a biased dealer. 4000 seeds gave 2059 : 2041 : 2668 : 1367 : 2559, the
  weights. Rule: before chasing a bias seen in a check's line, tally a few thousand seeds in a scratch run; a check
  asserts what must hold in every seed (it fits, it is in its span, the same seed deals the same) and that each kind
  appears, never a mix.
- **Do not rebuild while a check runs.** The assembly on disk changes under a run that is still starting scenes. (A
  dev-only rebuild overlapped one RunWalkCheck here; every check was run again afterwards, with nothing built meanwhile.)

## 12. Not done, not verified

- **Not looked at in a window:** the dictionary viewer's three new pages (DictionaryCheck passes: 60 entries), the
  editor's ⚙ with its new line (ObjectEditorCheck passes headless), a real fight played by hand.
- **The briar's growth pops once**: from its spike to its forked stem in one frame (two takes, §3).
- **A thick body's second plant is drawn above its own span** (a briar 5 or 6 m tall beside a gate's vine: its 4 m
  still scaled up by half). It reads well at the game's zoom (`ingame/castle_gate.jpg`); a gate could have a picture of its own.
- **Cues and sound** for the three new identities fall back to a foe's, as the vine's still do.
- **The Python map preview** draws no plant (as before). **Pixolotl's rewind** does not wind an obstacle back (as before).
- **`kh_hollow_yard` was not touched**; its Vine Zones deal the family like every map's, by the rule.
- **The manifest** lists the three sheets as "for review": the owner's word on the look is open.
