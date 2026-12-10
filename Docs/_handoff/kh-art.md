# kh-art — the Kingdom of Horror's art, redone the Vanilla Kingdom's way

Branch `claude/kh-art-f1bd9c`, cut from `main` at v0.17.17 (`5799063`). One session (Fable), started 2026-12-09 by the
lead on the owner's review of the dressed maps. This note is the record: the review, each decision the owner takes, what
was spent, what was built. Pictures are in `Docs/_handoff/kh-art/`.

## The owner's request (2026-12-09), word for word

> 开一个fable做美术检查。我们似乎并没有遵守之前做vanilla kingdom的美术规范，首先生成概念图，然后从中抽取assets单独生成，然后用assets重组地图。现在的地图非常丑陋。然后关于闹鬼藤蔓和闹鬼树，我们可以先分别做一种。然后每种东西都要有三个阶段，不同的生长阶段，之后使用rika来生成链接三个阶段的精灵图。（两两分别生成，最高帧率）然后可以apply到地图中。现在的美术背景图也不好看，重复的城堡太多，没有艺术的主体。尝试用不同的模型生成concept图，我们看看哪个效果更好点。

## Where it stands

| Step | State |
|---|---|
| 1. Art review, nothing spent | **done, sent** (2026-12-09, v0.17.18): §1, four side-by-side pictures in `kh-art/review/` |
| 2. The concept | **accepted as good enough to make the assets from** (the owner, 2026-12-09 night: "这次还可以… 但是这不妨碍我们生成assets", with three complaints the assets and the maps answer: less detail than the settled concept, odd sizes, no challenge; §7). Three rounds: §2 (one main subject each, GPT Image 2.6, off-style), §6 (the same compositions in the settled look, the ChatGPT app) |
| 3. Assets one by one from the concepts, the kit, the five maps | **done** (§7): the kit, 106 object kinds with their own colliders (v0.17.22; 112 at v0.17.27); the five maps edited again from it, shown as drafts (v0.17.22, v0.17.24) and, on the owner's "可以，替换", **in the old maps' places since v0.17.25**, the reach check written for them and green. The first kit's `deco.*` tiles and its dressing code are still in the project (the boss map's walls, the lava, the water and the sky use some): retiring the rest waits for the owner's word |
| 4. The vine and the tree | **done in the game, in the settled look** (v0.17.23, §7): three growth stages each painted again by GPT Image 2.5 Sunburst from the first round's vine and tree sheets (the shapes of the first stage sheets kept), the four Rika clips made again and joined, both drawn from them in every map that has one; pictures sent. The first making (v0.17.20, §4) was in the second round's flat look |
| 5. Checks, docs, push on the owner's word | checks green at v0.17.27 (§8a); docs written; **v0.17.18 to v0.17.26 pushed** as the branch `claude/kh-art-f1bd9c` on the owner's "可以push" (2026-12-10); **v0.17.27 is committed and not pushed**: a push waits for the owner's word; `main` is still v0.17.17 |
| 6. The Hollow Yard to the owner's pen sketch; plants as platforms; the mechanism dragon | **built, v0.17.27** (§8, §8a), pictures sent; the lava's rise waits for the owner's liquids plan |

**Spent on the redo** (the owner's limit: $4 in all, and Rika as needed for the test):

| When | What | Cost |
|---|---|---|
| 2026-12-09 | `KHD-KH-REALM-A`, `-2`: the key concept, two takes (GPT Image 2.6 Sunburst, high, text only) | $0.08 |
| 2026-12-09 | `KHD-KH-VINE-STAGES`, `KHD-KH-TREE-STAGES`: three growth stages each (2.6, high, transparent, the key concept attached) | $0.10 |
| 2026-12-09 | `KHD-KH-L1-A`, `-S1-A`, `-H1-A`, `-X1-A`, `-B1-A`: one concept per map (2.6, high, the key concept attached) | $0.26 |
| 2026-12-09 | Rika: `hauntedvine` and `hauntedtree`, `grow12` and `grow23`, one take each, 32 frames | 32 credits (1062 → 1030) |
| 2026-12-09 | `KHE-KH-REALM-A`, `-L1-A`, `-S1-A`, `-H1-A`, `-X1-A`, `-B1-A`: the six concepts again in the settled style, in the ChatGPT app (the owner's subscription; GPT-6.2, thinking effort Medium) | no dollars |
| 2026-12-09 | The API asked for its model list, to look for "astra" (`gpt-6.2-astra` and `gpt-6-astra` are there); no picture was painted through it | free |
| 2026-12-09 | `KHF-KH-DRAGON` twice, the same brief and input on GPT Image 2.5 Sunburst and 2.6 Sunburst (transparent, high) | $0.11 |
| 2026-12-09 | `KHF-KH-GATE`, `-KEEP`, `-GIANT`, `-LANTERN`, `-SWING`, `-TRAPS` (2.5 Sunburst, transparent, high, a settled district concept attached) | $0.40 |
| 2026-12-10 | `KHF-KH-VINE-STAGES`, `KHF-KH-TREE-STAGES`: the three growth stages again in the settled look (2.5 Sunburst, transparent, two inputs each) | $0.13 |
| 2026-12-10 | Rika: the four growth clips again from the new stills (`--force`), 32 frames each | 32 credits (1030 → 998) |
| 2026-12-10 | `KHF-KH-VIADUCT`: the dragon's viaduct as one building (2.5 Sunburst, transparent) | $0.06 |
| 2026-12-10 | `KHF-KH-DRAGON-PARTS` (the dragon in two pieces: body, tail, a hub on each) and `KHF-KH-DAIS` (the clockwork dais), 2.5 Sunburst, transparent | $0.10 |
| | **Total: $1.24 of $4.00; $2.76 left** | |

## 1. The review: what the Vanilla Kingdom did that the Kingdom of Horror skipped

The owner is right on every count. Sources: `RealmRepaintPipeline.md` §10, `VanillaKingdomMaps.gdd` §4 and §6 and its
decisions log, the hand-offs `vk-kit.md`, `vk-art-kit.md`, `vk-maps.md`, `kh-kit.md`, the maps' own JSON and git history.

| | The Vanilla Kingdom (v0.13–v0.14) | The Kingdom of Horror (v0.17.6–v0.17.16) |
|---|---|---|
| **The concept** | One concept per area, each built round one landmark (the windmill, the bell tower, the lighthouse, the gazebo). The owner saw them and said "Approve all four" | The owner picked a colour key from a sheet of four ("b"). The realm picture and the three district concepts were never put to them: the manifest still says "for review", the docs say "treated as approved". None has a main subject: a dozen spires, ghosts, a cauldron, lava, banners and thorns at one contrast |
| **The prompt** | Says what the picture is of | Block `place` of `kh_concept_prompts.json` lists a swamp, a forest, vines, a castle, towers and lava and says nothing about composition or empty space |
| **Assets** | Each thing painted again on its own sheet with the concept attached: 27 object sheets became 81 objects; the windmill, its sails, the bell tower, the lighthouse and the gazebo each had a sheet to themselves; whole from top to foot, at near scale | 15 of the first 25 pictures are the three concepts cut apart in place, layer by layer: a tower the frame cut in half, a wall with no top (they fade out). Free sheets hold six or seven pieces each. The 17 later fine-grained sheets are whole pieces but are used as decoration only |
| **What an asset is in the game** | An object kind with colliders measured on its own art (`Assets/Objects/VanillaKingdom/`, 81 kinds): a roof is its slope, the sails turn and carry | A Decoration tile with no collider. `Assets/Objects/KingdomOfHorror/` holds two kinds, the vine and the tree, both drawn by code |
| **How a map is made** | From the objects: "the maps follow the art, not the art the maps" (decision of 2026-12-01). A measured height moved the map: the bell tower is 27 m, so Bell Terraces grew to 42 m | Greyboxes from numbers first, then the art laid over them "with no collider moved": the ground swapped cell for cell, pictures drawn on grey one-ways |
| **Backdrops** | A set per area from that area's concept: a calm sky with its sun, a far layer of a few things (four clouds, a range, a sail), nothing laid twice | One sky and one moon shared by all three districts; every district's far layer is a castle; the Castle's is a row of a dozen spires laid 3 to 5 times across a map; the middle layer likewise |
| **Showing the owner** | Every picture as it was made; each map accepted on its own; variants kept for the owner to choose | First concept to five dressed maps in seven hours of one evening (2026-12-04, 16:26 to 23:20) by sessions working in parallel; the owner looked on 2026-12-09 |

**Counted in the shipped maps** (objects with their own colliders that are painted art · grey helpers · the same backdrop
piece laid more than once):

| Map | Painted objects with colliders | Grey helpers | Repeats |
|---|---:|---:|---|
| The Vanilla Kingdom's fourteen (`vk_*`) | 5 to 24 each | 0 or 1 | none in any far layer |
| `kh_hollow_yard` | 0 | 8 | far ×3, middle ×3, one bridge section ×5, one balcony ×4 |
| `kh_drowned_path` | 0 | 11 | far ×3, middle ×3, back water ×3, one limb piece ×10 |
| `kh_hanging_wood` | 0 | 5 | far ×3, middle ×3, one limb piece ×9 |
| `kh_mire_to_gate` | 0 | 8 | far ×4, middle ×4 |
| `horror_pumpkings_castle` | 0 | 0 (ground cells, seven old plank tiles) | far ×5, middle ×5, one wall block ×26; the bailey is 60 × 24 m of one masonry |

**Why the maps read badly, in the order it matters:**
1. **No subject anywhere.** Not in the concepts, so not in the maps. Windmill Hill is a windmill; The Hollow Yard is a
   list of castle parts.
2. **Castles as wallpaper.** A castle is in every district's backdrop, the Castle's far layer is a wall of spires, and the
   builders laid each band several times. With one shared sky and moon, five maps have one background.
3. **The art is a skin.** What a player stands on is a grey rectangle; the painting on it is a repeated texture (masonry,
   cobble) or a straight bar (the limbs). `RealmRepaintPipeline.md` §4 warned of exactly this: a detailed body "becomes
   wallpaper".
4. **Background and battlefield at one contrast.** The far layers are as dark, saturated and detailed as the ground, so
   neither the fighter nor the platforms read first. The Vanilla Kingdom's backdrops are pale and far.
5. **The realm's own feature is still grey.** Vines are green bars with pink triangles and haunted trees brown
   rectangles: the ugliest things on screen are the ones the realm is about.
6. **Smaller faults:** the sky plate's margins are mirrored copies of itself (its top 3.4 m is an exact reflection), so
   its clouds read as a symmetric pattern in an overview; each free piece was fitted to a size "the maps want" (a scale
   per piece, where the Vanilla Kingdom kept one scale per sheet so things stay in proportion).

What was done by the method and is worth keeping: the lock (gouache, key B, magenta for danger only, light tops), the
obstacles' and the soul's code, the five maps' play geometry and their reach check, the cutting tools, and some whole
pieces of the fine-grained sheets (the keep, the trees) as references.

**Pictures** (`kh-art/review/`, sent to the owner): `01_concept.jpg` (Windmill Hill's concept beside the Castle's),
`02_assets.jpg` (the windmill on its own sheet beside the Castle's in-place Near run), `03_backdrop.jpg` (the two far
layers), `04_ingame.jpg` (Windmill Hill beside PumpKing's Castle and The Hollow Yard, numbered).

## 2. The concepts (GPT Image 2.6, 2026-12-09)

The five-model bake-off was planned (one brief on GPT Image 2.5 and 2.6 through the API, Nano Banana Pro, Nano Banana 2
and Midjourney v8.2 in Tripo, 100 Tripo credits and about $0.18) and not run: Tripo is at 0 credits and the owner chose
"就用image2.6吧". Recipe: `Tools/realm_art/khd_concept_prompts.json`; ids start `KHD` (the redo). Model id
`gpt-image-2.6-sunburst` (the account also lists `gpt-image-2.6-flare`); quality high; $0.04 a text-only picture, $0.052
with the key concept attached.

**What changed in the brief** (the lock stays: dark fairy-tale gouache, key B, magenta only for danger, pale moss on
every top a fighter stands on):
- it names ONE MAIN SUBJECT and where it stands;
- it says what must stay empty ("at least a third of the picture is open, empty sky… no second castle, no skyline of
  spires, no viaduct, no crowd of ghosts") and keeps the far distance to two or three misty layers;
- it puts the moon behind the subject as a halo, so the picture has one focus, not two;
- it ends on composition ("the strongest contrast, the brightest light and the finest detail are on the subject").

2.6 kept every one of these on the first roll, in all seven pictures. Its hand is softer than 2.5's: less pixel
dither, bigger flat shapes.

**The owner judged this round off-style** ("两种艺术风格有点不搭边"), and the softness was mostly this brief's doing, not the
model's: the key picture was painted from words alone and the words asked for flat paint. §6 has the finding and the
third round.

| Picture | Its main subject | For |
|---|---|---|
| `KHD-KH-REALM-A`, `-2` | **The Hollow Castle**: the only building, its keep carved like a jack-o'-lantern lit from inside (a vain pumpkin king's house in the shape of his own head), the green moon behind it as a halo | the realm's anchor: every other picture is painted with it attached |
| `KHD-KH-L1-A` | **The Hollow Giant**: one colossal dead tree in the swamp with an archway through its trunk; the path of mud banks runs through the arch, the gate's vine stands in it, four level mossy boughs are the high road | L1 The Drowned Path (banks, the gate's vine at x 33, limbs at h 6 and h 12) |
| `KHD-KH-S1-A` | **The Great Lantern**: one giant carved pumpkin lantern on chains, the one warm light in the wood; plank walkways hung on ropes, each higher than the last | S1 The Hanging Wood (the three limbs at h 10, 13, 16 become hanging walkways; haunted trees on the path) |
| `KHD-KH-H1-A` | **The Lava Dragon**: one stone dragon asleep along the wall-walk, its head hanging down to pour the fall of lava | H1 The Hollow Yard (the wall-walk at h 15, the fall at x 37, the two towers and their hoardings, the bridge and its vine) |
| `KHD-KH-X1-A` | **The Grinning Gate**: the gate tower carved as a tall stone head of the pumpkin king; its mouth is the gateway and the gate's vine its tongue | X1 From Mire to Gate (the wall at x 58–64, the passage, the plank at h 17) |
| `KHD-KH-B1-A` | **The Pumpkin Keep, close**: its face fills the back of the inner bailey behind the gatehouse and the tall tower | B1 PumpKing's Castle (the bailey x 50–111, the gatehouse x 60–69, the tall tower x 88–97) |

All in `Docs/Art/Realms/KingdomOfHorror/concept/` (full size in `ArtOriginals/`), all sent to the owner. A thing to
settle when the objects are painted: the Hollow Giant came back with magenta eyes, and eyes mean "an obstacle you can
cut" in this realm; its object sheet should close them.

## 4. The haunted vine and the haunted tree: three stages and the growth between them

*The owner: "先分别做一种。然后每种东西都要有三个阶段，不同的生长阶段，之后使用rika来生成链接三个阶段的精灵图。（两两分别生成，最高帧率）".*

| Step | Tool | What it gives |
|---|---|---|
| Paint each plant once at three ages, side by side at one scale, from the key concept | `Tools/realm_art/khd_obstacles_prompts.json` (GPT Image 2.6, transparent) | `KHD-KH-VINE-STAGES` (sprout, young, grown: 0.20, 0.51, 1 of the full height), `KHD-KH-TREE-STAGES` (stump asleep, young with eyes half open, grown with eyes wide: 0.20, 0.54, 1) |
| Cut the stages; one canvas and one root point for all three | `Tools/realm_art/khd_stages.py` | the game's stills `Assets/Sprites/Obstacles/<Plant>/<stem>_stage{1,2,3}.png` (64 px per metre: the vine drawn for 12 m, the tree for 10.5 m) and Rika's 256 px frames in `_stages/` |
| Rika joins stage 1 to 2 and stage 2 to 3: its own clip each, 32 frames | `Tools/rika/jobs/hauntedvine.json`, `hauntedtree.json` | four raw sheets, each beside its request and record in `<stem>_grow12/_rika/`, `<stem>_grow23/_rika/` |
| Key, keep the frames that grow, grade to the stills, mend the rim, join | `Tools/rika/sheet.py build`, then `Tools/realm_art/khd_growth.py --show Docs/_handoff/kh-art/rika` | `<stem>_grow.png` + `<stem>_grow.json` (every frame in order, the frame each stage rests on, the plant's height in each frame) and the previews in `kh-art/rika/` |

What Rika did, clip by clip, and every rule the tools took from it: `Docs/Art/RikaAnimation.md` §12.

**Measured on the stills** (for whoever wires them in): the tree at 10.5 m has a trunk 2.4 to 2.9 m wide from 2 m to
5 m up, its first branches at 6 m, trunk mass to about 8.5 m and claws to 10.2 m, so its 2 m by 8 m collider lies inside
the painted trunk. The vine at 12 m has a column about 2 m wide (thorn tips 1.6 m either side of its middle) up to
9.3 m, then the hook curls over to 12 m with the bud hanging 2.4 m to the right of its roots: its natural thickness is
about a fifth of its length.

**In the game (v0.17.20).** `Scripts/Obstacles/ObstacleArt.cs` reads the two sidecars and the pictures;
`HauntedVine._Draw` and `HauntedTree._Draw` draw from it (the old shapes stay as `DrawPlain`, used only when the art is
not in the project). Nothing a body does changed: `ObstacleCheck` 304, as before.
- **What is shown when.** At rest a plant is a painted still: the sprout before it grows (dulled while it rests cut
  down), the grown stage when it stands; the tree cut down is its stump, asleep. While it grows it shows the frame of
  the growth whose height matches its body's length (`ObstacleArt.FrameFor`), so picture and body rise together; as it
  comes to rest its last frame fades over the still for a quarter of a second.
- **One painted shape, any length and thickness.** A vine's picture is sized by how far this growth can go
  (`HauntedObstacle.ReachPx`: its full length, or less under a ceiling, felt once as the growth begins) and turned for
  its direction. Its width is slimmed or widened toward the body's thickness (0.75 to 1.6 of the painted width; 0.6 to 1.6 since v0.17.23's stouter vine); a body
  more than 2.1 times the painted stem is two stems side by side, the second turned over and a little behind (the gate's
  vine, 3 m by 5 m). One vine in two is turned over by where it stands. The tree's picture stands taller than its trunk
  by its crown (`body_share`).
- **A flash** multiplies the picture brighter than white toward the flash's colour (`FlashModulate`); the rectangle
  laid over the old shapes would show the body's box.
- **In play a self-drawn kind shows no greybox** (`MapObjectArt.DrawsItself`): the kinds' greybox shape is their body at
  full length, for the editor; until now it stood behind every vine in a fight as a flat yellow box.
- **Pictures:** `kh-art/ingame/plants_*.jpg` (the gate's vine closed and cut, the terrace vine and the wood's tree with
  a pumpkin, The Hanging Wood and The Hollow Yard as a fight builds them). The maps round them are still the old kit.
- **Left as it was:** where a pumpkin grows (`PumpkinSpot`), every number, the editor's drawing of the two kinds (their
  body at full length), the Python map preview.

## 5. The first plan for the maps (2026-12-09 morning; replaced by §7, which is what was built)

The Vanilla Kingdom's order (`vk-art-kit.md`, `vk-maps.md`): each thing painted again on its own with its map's concept
attached, cut to an object with its own colliders, the map built from the objects; the play geometry of §3 of
`KingdomOfHorrorMaps.gdd` stays (the subjects were chosen to fit it) and `KhMapsCheck` proves reach again.

| Map | Its subject, as an object | Other pictures | Fits |
|---|---|---|---|
| L1 The Drowned Path | the Hollow Giant's trunk with its arch (tall sheet; eyes shut: eyes mean "cut me") · its boughs, low and high (the one-way limbs) | sky with the moon where the trunk stands · mud bank ground · reeds, lily pads, a lantern pole | banks x 0–10, 14–22, 26–34, 38–46, 50–64; the gate's vine x 33 in the arch; limbs h 6 (x 11–21, 25–31, 39–49) and h 12 (x 18–32, 36–46) |
| S1 The Hanging Wood | the Great Lantern on its chains · a plank walkway on ropes (a module that repeats) | sky · the wood's earth ground · huge plain trunks for the edges, small scenery | flats h 0, 3, 6; walkways h 10 (x 8–18), 13 (22–36), 16 (40–60); the three haunted trees are the game's |
| H1 The Hollow Yard | the Lava Dragon along the wall-walk (wide: two sheets if one is too coarse), its head over x 37 · a tower with two hoardings (mirrored for the east one) | sky · paving and bridge ground · the wall-walk's battlement module · lava as it is | towers x 6–12, 48–54 (15 m); walk h 15 (x 12–48); bridge x 26–34; the fall x 36.5–37.5 |
| X1 From Mire to Gate | the Grinning Gate tower (6 m by 15 m, its mouth the 5 m passage) | sky · the rock ledge's ground · the mire's and the wood's from L1 and S1 | the wall x 58–64 from h 8 to h 23; the plank h 17 (x 50–56); the court x 64–72 |
| B1 PumpKing's Castle | the Pumpkin Keep's face, large, behind the inner bailey · the gatehouse (10 m by 15 m) · the tall tower with four hoardings and its balcony | sky · castle ground, a curtain wall module | bailey x 50–111 at h 24; gatehouse x 60–69; tall tower x 88–97 (28 m) |

About 26 pictures (five skies, fourteen subjects and structures, two grounds, two scenery, three middle distances), about
$1.5, with room for re-rolls inside the $3.56 left. Tools to write: a cutter after `Tools/realm_art/vk_objects.py`
(objects with `.art.json` sidecars, colliders measured on the art), the kinds, and the dressing of
`Tools/realm_maps/build_kh_maps.py` replaced by placing objects.

## 6. The third round: the settled style, fed in (2026-12-09, evening; v0.17.21)

**The owner on the second round's pictures:** "我感觉这个两种艺术风格有点不搭边呀。你在画新的概念图的时候有没有把之前的喂进去？那是我们讨论过的，
确定的艺术风格，但是似乎并没有严肃执行。"

**They were right, and the answer to the question is no.** The ledger says so: `KHD-KH-REALM-A` has `"refs": []`
(text only), and every other picture of the second round, the plants' stage sheets included, was painted from it. The
settled look lives in two pictures: `HC-C` (the owner: "Yes, like picture 1") and the witch-green key B painted full
size (`KHC-KH-REALM-B`, from the owner's "b"). Neither was attached to anything in the redo. The lock went in as words
("dark fairy-tale gouache…"), and the words added for composition pulled the paint the other way: "big flat shapes of
colour", "large areas of rest", "low contrast and little detail", "no fine pen detail". Side by side
(`kh-art/repaint/01_realm_compare.jpg`): the settled pictures are thick impasto, deep darks, saturated glow and painted
texture on every surface; the second round is flat, pastel, mid-value, a storybook. "Quiet" was meant for the
composition (few things) and came out as the handling (flat paint).

**What was done.** Each picture of the second round is painted again with the two settled pictures attached beside
it. The second-round picture gives the composition (its one main subject, the quiet backdrop, the play field where the
map has it); the two old pictures give the way it is painted. Six pictures, ids `KHE-…`;
`Tools/realm_art/khe_concept_prompts.json` holds the six messages as they were sent.

| Picture | Composition from | Style from |
|---|---|---|
| `KHE-KH-REALM-A` | `KHD-KH-REALM-A` (the Hollow Castle) | `HC-C`, `KHC-KH-REALM-B` |
| `KHE-KH-L1-A` | `KHD-KH-L1-A` (the Hollow Giant) | the same two |
| `KHE-KH-S1-A` | `KHD-KH-S1-A` (the Great Lantern) | the same two |
| `KHE-KH-H1-A` | `KHD-KH-H1-A` (the Lava Dragon) | the same two |
| `KHE-KH-X1-A` | `KHD-KH-X1-A` (the Grinning Gate) | the same two |
| `KHE-KH-B1-A` | `KHD-KH-B1-A` (the Pumpkin Keep, close) | the same two |

**How they were made: the ChatGPT app, not the API.** The owner asked for "astra模型（thinking median）", then: "I have
another chatgpt subscription and I used to set up the CLI way. You can call it in this way, no?" and "you should open
chatgpt instead of codex. I already opened it." So: the ChatGPT desktop app, Chat mode (Work mode is Codex), model
GPT-6.2 with the thinking-effort slider at Medium, one conversation ("Repaint Castle Scene"), three pictures attached
to every message, each result saved from the app's image viewer (PNG, 1672 × 941) and filed with the new
`openai_image.py file` (free; `Docs/Art/OpenAIImages.md` §8). No dollars. Two things the owner was told:
- the Chat picker lists GPT-6.2, GPT-6 and GPT-5.6 and shows no "Astra" (the API has `gpt-6.2-astra`; Work mode's list
  has GPT-6 Astra), so what ran is "GPT-6.2 at Medium";
- the pictures are 1672 × 941, a little under the API's 1792 × 1024.

**The result:** every composition kept, every picture in the settled handling; all six sent, with
`kh-art/repaint/02_before_after_all.jpg` (the six, before and after). Waiting for the owner's word.

**What follows from it.**
- **The vine and the tree are in the second round's look.** Their stage sheets were painted from the flat key picture,
  and beside the third round they read as another game (flat pastel plants on thick dark paint). Once the owner accepts
  the look: the two stage sheets again, from `KHE-KH-REALM-A` with the two settled pictures and the old stage sheet
  attached (the shapes, the three ages and the scale stay, so the cut and the root point stay); the four Rika clips
  again (32 credits); `khd_stages.py`, `khd_growth.py` and the game code as they are. Not done: the look is the owner's
  to accept first.
- **Step 3's object sheets are painted from the third round**, with the same two settled pictures attached to each.
  Where they are painted is open: the app (no dollars, one message at a time by hand, the screen taken while it runs)
  or the API with the pictures attached (about $0.06 a sheet, in parallel, no screen).
- **The rule, for every realm** (KNOWLEDGE v0.17.21; `RealmRepaintPipeline.md` §10): a picture for a realm whose look
  is settled is painted with the settled pictures attached. The words say what is in the picture; the pictures say how
  it is painted.

**Driving the app, for the next session.** Computer use on `com.openai.codex` (the ChatGPT app's bundle id). The
window sat on another Space and every background click was refused until `File → New Window` brought the app's Space
forward (the extra window failed to load, "Something went wrong…", and was closed). `File → New Chat` works from the
menu bar. The Chat/Work switch took a background click; the model picker and the message box did not while the app was
frontmost, so the owner approved full-screen control for the run, and it was given back at the end. In the Open panel
Cmd+Shift+G takes a typed folder; in the Save sheet that key is not allowed and the sheet opens in the last folder
used, so each picture was saved beside its three inputs and moved by the shell. A picture takes 60 to 90 seconds.
The `codex` command on this Mac (npm, 0.128.0, May 2026) dies at once (exit 137); it was not used.

## 7. The assets, designed again, and the first map edited again (2026-12-09, night; v0.17.22)

**The owner on the third round:** "这次还可以。虽然和概念图还是有很多偏移，在细节上少了很多，然后也有很多大小非常奇怪，比如那个熔岩巨龙，就太扁了，
而且这样的地图也没有什么挑战性。但是这不妨碍我们生成assets。我们需要重新设计很多assets，然后重新编辑地图。"

Three complaints, and what answers each:

| The owner | The answer |
|---|---|
| less detail than the settled concept ("在细节上少了很多") | Every asset is painted alone and large, from a first-round district concept (the settled look itself: `KHC-KH-CASTLE-A`, `-MIRE-A`, `-WOOD-A`), by the model that painted that look, **GPT Image 2.5 Sunburst**. And the first round's 27 free sheets, which are that look already and full of detail, become objects: until now they were `deco.*` tiles that collided with nothing |
| odd sizes; the dragon "太扁了" | Each asset has a size chosen against a 2 m fighter and its own natural build. The dragon is a dragon: crouched, deep-chested, wings up, 14.7 m long and 9 m tall, not a strip along a wall |
| "这样的地图也没有什么挑战性" | The kit holds things that make a road harder, using motions and behaviours the engine already has: a walkway and a cage that swing (pendulum; riders are carried), a plank bridge and lily pads that give way (`temporary`), a toadstool that throws you up (`springboard`), spikes, brambles, braziers and a lava cauldron that hurt. The maps are edited again with them |

**The painter.** The dragon was painted twice from one brief and one input, on 2.5 Sunburst and 2.6 Sunburst
(`KHF-KH-DRAGON`, `KHF-KH-DRAGON-26`; both sent). Both are detailed and well built with the settled concept attached;
2.5 is darker slate and is the hand of the first round's sheets, so the kit is one painter's. The kit is 2.5.
`--background transparent` gives a clean alpha; no key colour is needed.

**The new sheets** (`Tools/realm_art/khf_objects_prompts.json`, ids `KHF-…`, seven pictures, $0.51):

| Sheet | What | In the game |
|---|---|---|
| `KHF-KH-DRAGON` | the Lava Dragon, designed again | `kh.lava_dragon` 14.7 × 9 m; its mossy saddle and its neck are stood on; a socket at its jaws for the lava fall |
| `KHF-KH-GATE` | the Grinning Gate | `kh.grinning_gate` 9.3 × 14 m: a wall over a passage 5.7 m high |
| `KHF-KH-KEEP` | the Pumpkin Keep | `kh.pumpkin_keep` 26 × 23 m, picture |
| `KHF-KH-GIANT` | the Hollow Giant, eyes shut, its arch open | `kh.hollow_giant` 15.6 × 20 m, picture (the gate's vine stands in the arch) |
| `KHF-KH-LANTERN` | the Great Lantern on its chains | `kh.great_lantern` 7 × 9.2 m; it hangs and sways; its mossy top is stood on |
| `KHF-KH-SWING` | a plank walkway on two ropes | `kh.hanging_walkway`: it swings 13° either way |
| `KHF-KH-TRAPS` | spikes, a cage on a chain, a magenta bramble, a rotten plank bridge | `kh.iron_spikes`, `kh.thorn_bramble` (hazards), `kh.hanging_cage` (swings), `kh.rotten_bridge` (gives way after 0.6 s, back after 4 s) |

**The kit: 105 object kinds** (`Assets/Objects/KingdomOfHorror/`, `kh.catalogue.json`; cut and measured by
`Tools/realm_art/kh_objects.py`, which borrows the Vanilla Kingdom's cutter `vk_objects.py`). Contact sheets with
every collider drawn beside a 2 m fighter: `kh-art/objects/kh_<kit>_objects.jpg` (all sent).

| Area in the library | Kinds | What they are |
|---|---:|---|
| Main subjects | 5 | the five above |
| Roads and traps | 9 | the walkway, the cage, spikes, bramble, rotten bridge; the first round's mossy limb, plank walk, root arch, stone ledge |
| Castle | 31 | seven wall blocks (the only solid walls), a low gate, the stone bridge, a column whose top holds, a balcony, a hoarding; towers, a keep, roofs and battlements as picture; the dragon spouts; a lava cauldron and a brazier that burn; banners, torches, a chain, five windows |
| Wood | 35 | eleven trees without eyes, stumps, a fallen log, twelve gravestones, five lanterns, mushrooms, lily pads that sink |
| Mire | 25 | nine trees, eight mossy stones to step on, reeds, a toadstool that springs, lily pads, hanging moss |

Rules the cutter keeps: only a wall is solid (the realm's and the game's rule: `objectkit.walls_only`); a thing that
hangs has its pivot at the top middle, the point it hangs from, so a map places the hook and a pendulum swings it
about that point; the one sheet painted on magenta (`KHC-KH-CASTLE-PIECES`) takes the first kit's strict key, because
the Vanilla Kingdom's magenta key reads this realm's violet stone as key colour and leaves holes; a kind's pivot is
the middle of its lowest paint, not of its box, so a map places a platform by its collider's ends
(`build_kh_redo.put_top`). `objectkit` learnt one motion: a pendulum that never rests, in the engine's own names.
ObjectEditorCheck reads all of them (standable, solid, moving, interactive, hazard as meant). Colliders are tagged with
the game's own words (`ColliderTags.Known`; it learnt `spikes` and `thorn`): MapContentCheck refused 25 with the
cutter's first words. Checks at v0.17.22: build clean; ObjectEditorCheck 111, MapContentCheck 5559, KhMapsCheck 3178,
DictionaryCheck 2357, ObstacleCheck 304, RunWalkCheck 2142.

**The first map edited again: H1 The Hollow Yard, "Cross the lava or ride the dragon"** (a draft:
`Maps/Drafts/kh_hollow_yard_redo.json`, 64 × 36 m, built by `Tools/realm_maps/build_kh_redo.py`; pictures
`kh-art/maps/H1_*.jpg`, taken in the engine with `KhMapShots`).
- **One subject:** the dragon, asleep on a length of the wall-walk over the lava, pouring its fall off the wall's
  east end. **A quiet backdrop:** the sky and its moon and nothing else (no far band, no middle band: the first
  kit's repeated castles are gone).
- **The high road** (open, souls above it): up the west tower's hoardings (h 5, h 10) to the wall-walk (h 15); a row
  of spikes; a rotten bridge that gives way; the dragon's wall; onto its saddle (h 19.5, a claim point) and its
  neck (h 20.4), and a jump from the neck clears the lava it pours; or a cage swinging on its chain beside the fall.
- **The low road** (short, and it costs): a hop onto a column standing in the lava; the low bridge with the gate's
  vine on it (9 m, 3 m thick, fast, grown: cut it); a rotten plank bridge; through the fall's curtain to a second
  column; the east yard. A brazier burns in each yard.
- **A third way:** the columns under the dragon's wall, their tops 5 m apart, up to the walk from below.
- Every gap is 4 m or less and every step 6 m or less (the realm's jump budget); markers as the old map has them
  (one spawn, two respawns, two crab nests, two soul nests 23 m up, five claims, one protect, three destroys); two
  Vine Zones in the yard's corners by the channel.
- **A draft, on purpose.** The catalogue deals every map in `Maps/` itself; `Maps/Drafts/` is read by nothing, so
  the pool, `KhMapsCheck` and `RunWalkCheck` stay as they are until the owner accepts the map and it takes
  `kh_hollow_yard`'s place (then `KhMapsCheck`'s lines for H1 are written again from the new geometry).
- The outlines round the spikes and the braziers are the game's own telegraph for a hazard a map lays
  (`Hazard._Draw`), not a mistake of this map.
- The vines in those first pictures wear the second round's flat look; they were painted again the same night (below).

**The plants in the settled look (v0.17.23).** The vine's and the tree's stage sheets were painted from the flat key
picture and looked like another game beside the kit. Painted again (`KHF-KH-VINE-STAGES`, `KHF-KH-TREE-STAGES`, 2.5
Sunburst, transparent): two inputs each, the first round's own sheet of the plant (`KHC-KH-VINE`, `KHC-KH-TREE`: the
settled look) for the paint and the old stage sheet for the three shapes, their sizes and their places. Everything
after the picture ran as it was written: `khd_stages.py` (it now also separates stages whose branches reach over each
other's columns, by pieces that do not touch), `sheet.py refs`, the four Rika jobs again with `--force` (the same
prompts and seeds; 32 credits), `sheet.py build`, `khd_growth.py`. The game changed by one number: the vine's picture may be
slimmed to 0.6 of its width (`HauntedVine.SlimmestAcross`, 0.75 before), because the new vine is stouter for its
height (its stem is 0.19 of its height across, not 0.14); `ObstacleArt` reads every other measure from the two JSON
files. A thick gate vine (3 m by 9 m) is now one stout stem, not two side by side.
- The vine: 58 of 63 frames kept (28 + 30), stage 2 on frame 27, 59 px to 134 to 236.
- The tree: 61 of 64 frames kept (32 + 29), stage 2 on frame 31, 58 px to 147 to 233.
- Pictures: `kh-art/rika/` (the steps beside Pomegraknight, the GIFs, the frames) and `kh-art/ingame/plants2_*.jpg`
  (in the engine); `kh-art/maps/H1_redo_*.jpg` were taken again with the new vine.

**The other four maps (v0.17.24).** The owner on the pilot: "对，做其余四张". Each is a draft in `Maps/Drafts/` built by
`build_kh_redo.py` (`L1`, `S1`, `X1`, `B1`), each has one subject and the sky and its moon behind it, and each road is
harder than it was. Pictures: `kh-art/maps/<map>_play.jpg`, `_whole.jpg` (taken again at v0.17.25). All five build
and draw in the engine with nothing in its log (`KhMapShots`, its output kept).

| Map | Subject | What is harder | Draft |
|---|---|---|---|
| L1 The Drowned Path, "Through the Giant" (64 × 30 m) | the Hollow Giant on the middle bank; the path runs through its arch, the gate's vine stands in it (9 m) | the water is 18 m wide either side (it was four 4 m gaps): wade among dealt vines, or step on mossy stones and lily pads that sink, 2.6 to 3 m apart; the high road goes by a walkway swinging on its ropes up to two boughs that cross over the gate at h 12; a toadstool comes up from the east shore | `kh_drowned_path_redo.json` |
| S1 The Hanging Wood, "Under the Great Lantern" (68 × 32 m) | the Great Lantern hung from a bough over the middle flat; its mossy top is the middle of the high road | three haunted trees on the path as before, and a thorn bramble on two flats; the high road never stands still: a toadstool, three walkways that swing, the lantern's top (it sways), a plank bridge that gives way | `kh_hanging_wood_redo.json` |
| X1 From Mire to Gate, "The whole climb" (72 × 42 m) | the Grinning Gate on the rock, the gate's vine in its mouth; its crown (h 20.8) is the wall's top | the mire is 18 m of water crossed on lily pads that sink and stones; a bramble on the upper flat; the last of the climb is a cage swinging in a tree and a plank bridge that gives way, then one jump onto the crown | `kh_mire_to_gate_redo.json` |
| B1 PumpKing's Castle (120 × 84 m, the boss) | the Pumpkin Keep, behind the inner bailey's wall between the gatehouse and the tall tower | nothing: the fight's ground, planks, vines and markers are the Battlefield layer, copied untouched; only the backdrop changes (the far and middle bands of repeated castles are dropped) | `horror_pumpkings_castle_redo.json` |

What was moved after the first pictures: the Hanging Wood's middle tree stood in front of the lantern's face (it now
stands east of it and the protect point is under the lantern); the keep stood behind the bailey wall up to its eyes
(its foot is now 6.5 m up, behind the battlements, and its whole face shows); a turret behind the gate map's plank
bridge is a bare tree the cage hangs in. In X1 the ground swap had turned its Vine Zone cells into stone (a swap must
name the grounds it swaps and leave every other cell alone): found in the builder's own count ("0 Vine Zone cells").

Not proved yet: the reach checks. `KhMapsCheck` holds the pool's four maps by their old geometry; the drafts keep the
jump budget by construction (`lay` sets every gap; steps of 6 m or less) but no check has walked them. When they take
the old maps' places, `KhMapsCheck`'s table is written again from the new geometry and run, with `RunWalkCheck`, and
`BossFightCheck` for B1 (its Battlefield is unchanged, so it should pass as it does now: 500).

**The drafts take the old maps' places (v0.17.25).** The owner: "可以，替换". `build_kh_redo.py` now writes
`Maps/kh_drowned_path.json`, `kh_hanging_wood.json`, `kh_hollow_yard.json`, `kh_mire_to_gate.json` under their old ids
and edits `horror_pumpkings_castle.json` in place (run again, it changes nothing); `Maps/Drafts/` is gone;
`build_kh_maps.py` keeps its helpers and its record of the first maps, and its `main` refuses to write.
`KhMapsCheck`'s table holds the new maps (far ends at x 56, 60, 45, 66) and it walks them: **OK, 3421 checks**. What
the checks made me change, all of it real:
- **Platform tops are level.** The kit's tops followed the paint (bumps of moss); the reach check asks "the one-way is
  level" and feet want it too. `kh_objects.py`'s `top` is now one level line at the paint's median height.
- **A wall is ground cells.** The Grinning Gate's solid collider was refused ("a greybox here lays ground as tiles"):
  the gate is picture now and its wall is cells behind it, 6 m wide over a passage 6 m high, its top at h 21.
- **H1, four mistakes of mine.** (1) A brazier stood on the only ground path just past the tower's passage: the reach
  model, which never touches a hazard, could not get four of the five fighters past it. Both braziers are gone from
  the path. (2) The stepping column in the lava was 2.2 m high beside the gate's vine: from there a jump's feet reach
  10.5 m and clear a 9 m vine. The stepping stones are low blocks now (top h 0.5) and the tall columns under the
  dragon's wall are picture (`kh.stone_column`); the "third way up" is dropped. (3) The low bridge was a one-way over
  an open channel: the low road's flood walked the channel's bed under the gate. The bridge's body is solid cells from
  the bed up. (4) Destroy points stood inside the Vine Zones, which left the zones no room: "a fight dealt only 1
  pieces" (MapContentCheck). They stand on the towers' hoardings now and the zones are 6 m high, so a dealt vine is
  hopped.
- **X1:** a destroy point between two dealt vines could not be reached with one jump in 7 seeds of 8: it stands on the
  rock now, outside every zone; the zones are the upper flat and the ground before the gate.
- **What the reach check does not know:** it walks every one-way where it rests. A walkway or a cage that swings is
  up to 0.9 m off that place (the gaps beside one are 1.0 to 2.6 m, so 3.5 m at worst, inside the 4 m budget); a
  bridge or a lily pad that gives way is walked as if it held; a toadstool's throw is not counted (nothing needs it:
  every road has a way without). So "green" proves the roads as built at rest, not the timing on them.
- Checks at v0.17.25: build 0 warnings 0 errors; KhMapsCheck 3421; MapContentCheck 5446; RunWalkCheck 2142 (7 worlds); BossFightCheck 500 (13 bosses); ObstacleCheck 304; ObjectEditorCheck 111; DictionaryCheck 2357; SoulCheck 72.
- Pictures of the maps as they are in the pool: `kh-art/maps/<H1|L1|S1|X1|B1>_play.jpg`, `_whole.jpg` (H1 also `_play_low`).

**The owner's three points on the replaced maps (2026-12-10; v0.17.26).** "可以push。但在此之前，我有一些询问":
1. *"不是有树吗，那么大的藤蔓为什么不换成树？"* The Hollow Yard's gate on the low bridge was the first map's "gate's
   vine" (3 m thick, 9 m) carried over, drawn as one vine picture stretched wide. **It is a haunted tree now**
   (`B.tree`, 9 m over the deck on its mound, cut to pass). Kept as vines, and why: the Drowned Path's gate in the
   Giant's arch is slim (1 m); the gate's vine in the Grinning Gate's mouth stands in a 6 m passage where a tree
   cannot; the boss map's gate vines are the fight's.
2. *"部件之间的链接仍然不是很流畅… 完全没有构成一个有机整体，就像是直接把积木铺起来而已"* (the yard's columns and what
   stands on them). They were right: the dragon's wall was two copies of one bridge section on six copies of one
   column, each column piece with its own mossy cap. **It is one painted building now**: `KHF-KH-VIADUCT` (2.5
   Sunburst, $0.06) → `kh.dragon_viaduct`, 16 × 14.8 m: two piers each one shaft, a whole arch between them and a
   broken half-arch outside each, the wall-walk along the top; picture but for its walk. Its walk is at h 12, 3 m under
   the wall-walk's two ends, so the dragon's ruin is a place of its own (the cage is at h 13.5 between them). The rule
   that comes of it (KNOWLEDGE v0.17.26): a structure bigger than one piece is painted whole, as the Vanilla Kingdom's
   windmill and lighthouse were; modules are for walls that repeat, not for a landmark. Still built of modules and the
   next to go the same way if the owner wants: the two towers with their hoardings and wall-walk ends.
3. *Liquids, the next task* (the owner's, their plan to come): lava and water are to be made again: a POURING liquid
   (the lava fall) fitted with particles, which also makes its effect easy to compute; a FLOWING or STILL liquid drawn
   with noise computed live, visual only. Today the lava and the mire's water are the first kit's painted tiles
   (`deco.khc_lava`, `deco.khc_lavafall*`, `deco.khm_water`) over hazard and water boxes; the Vanilla Kingdom's live
   water is the `WaterFx` shader (`RealmRepaintPipeline.md` §10.7). Nothing is started: it waits for the owner's plan.
- Checks at v0.17.26: build 0 warnings 0 errors; KhMapsCheck 3420; MapContentCheck 5439; RunWalkCheck 2142;
  BossFightCheck 500; ObstacleCheck 304; ObjectEditorCheck 111; DictionaryCheck 2357. Pushed on the owner's word.

**Next, in this order** (each shown before it is called done):
1. ~~The owner's word on the pilot.~~ Given: "对，做其余四张" (2026-12-10).
2. ~~The vine's and the tree's three stages again in the settled look, the four Rika clips again.~~ Done (v0.17.23, above).
3. ~~The other four maps as drafts.~~ Done (v0.17.24, above).
4. ~~Accepted drafts take the old maps' places; `KhMapsCheck` is written again for them.~~ Done (v0.17.25, above).
5. Open, the owner's: retiring the first kit's `deco.*` tiles and dressing code that nothing uses any more; a push.

## 8. The Hollow Yard as the owner drew it, and the mechanism dragon (2026-12-10; v0.17.27)

**The owner, with a pen sketch (`kh-art/owner_sketch_hollow_yard.jpg`), word for word:**
"庭院这个地图就改成三个这样的背景墙吧，左右分别是半个。然后中间需要想想给个什么台子。这个背景只有上面是可以踩人的，中间不会挡人。然后 树和藤蔓
都改成只要没有长到最大就可以成为一个platform，这样就可以让玩家跳上去。我给你一个这个地图最终的样子。收集点在那几个位置。然后这个龙我希望变成可交互内容，
需要单独实现。一开始的时候它不会吐岩浆，这个尾巴会慢慢调回来（顺时针），直到现在图上的位置（大概每1s动一次？如果打到最左边，就会停止10s再动，在最右边
的时候就会开始吐岩浆）然后尾巴回来的时候开始吐岩浆，岩浆会慢慢涨起来，直到末过下面一层地板。这个岩浆的功能先不管，先把机关龙实现就好。这个尾巴从左边打
会往右转一格，从右打会向左转一格。评价下我的设计？然后实现"

**What the sketch shows** (one frame, west to east):
- **Three backdrop walls of the viaduct's kind** (two piers, an arch, a flat top): a HALF one against the west edge, a
  WHOLE one in the middle, a HALF one against the east edge. Only their tops are stood on; their bodies block nobody.
- **The middle wall stands on a plinth** (a wide raised block; "需要想想给个什么台子": its design is mine to propose).
  Under its arch, on the plinth, stands the haunted **tree** (written "tree").
- **The dragon lies on the middle wall's top**, head to the east, tail curled up at the west end. From its mouth the
  lava pours down the wall's east side into a channel between the plinth and the east ground (hatched).
- **A box hangs** by a rope from the west half-wall's top (no marker); **a second box hangs from a hook** in the sky
  between the middle wall and the east half-wall, with a marker on it.
- **Six collect (claim) points**, the triangles: on the west half-wall's top; on a low step at the west wall's foot; on
  the dragon's back; on the hanging box east of the middle; on the east half-wall's top; on the ground at the east
  wall's foot.

**The mechanism dragon** (to be its own implementation; the lava's own function is for later, with the liquids task):
- At the start it pours nothing. Its tail turns by steps, clockwise, about one step a second, toward the drawn pose
  (its "rightmost" place). At the rightmost place the dragon starts to pour, and the lava slowly rises until it covers
  the lower floor (the rising is for later: "这个岩浆的功能先不管").
- A hit on the tail from its left turns it one step right (clockwise); from its right, one step left.
- Hit all the way to its leftmost place, it stops for 10 s before it moves again.
- **Trees and vines:** while not grown to their full size they are a platform a player can jump onto.

**Open points I chose defaults for (numbers in a data file, to tune):** how many steps the tail has (the owner gave the
time of a step, not the count); whether the pour stops when the tail is hit back from the rightmost place (default:
yes, it is a lever); whether foes' hits move the tail (default: only the player's side).

### 8a. What was built (v0.17.27; the work stopped once on the usage limit and went on at the owner's "ok")

**My answer to "评价下我的设计？"** (told to the owner). Good: the tree is the gate AND the lift (cut it, ride it as it
rises, get off before it is grown); the tail is a chore that pulls a fighter up to the dragon, where a collect point
is; the three walls read as one viaduct broken in two places. Risks: the tail is cheap to hold (10 s of rest and 8 s
of steps: one visit every 18 s keeps the lava off for ever), so the rest or the steps may want tuning; the sketch has
no way up on the east (I laid a Vine Zone under the east wall; a second low cage would be the sure fix); six drawn
points against the frame's five claim, one protect, three destroy (the east foot is the protect point).

**Plants are platforms while they grow** (`KingdomOfHorror.gdd` §5.2). `HauntedObstacle`: `IsPlatform` (growing),
`Touch` strikes only once it has come to rest, `Grow` strikes nobody and lifts a fighter of the player's side standing
over the tip of a plant that grows upward (`Rides`, `Carries`; a ceiling over the rider holds the plant; a foe in the
way holds it as before). The tree the same when it rises again. The vine's numeric notes and both dictionary entries
say so.

**The mechanism dragon** (`KingdomOfHorror.gdd` §5.7). `LavaDragonBehaviour` (behaviour `lavaDragon`): 8 steps of 13°,
a step a second on the map's clock, a blow turns it a step away from the striker (left or right of its hub), 10 s of
rest when struck to its leftmost, the pour at its rightmost: the first kit's fall as a picture, tile by tile from the
jaws to the ground, and the game's lava hazard over that column. `PourChanged` is there for the liquids. The tail is
the kind's part `tail`; the hub is a trigger that carries the numbers; what is struck is the hub and three stretches
of tail (`DragonTailTarget`, a target of the map like a vine's cells). Art: `KHF-KH-DRAGON-PARTS`, one sheet, the
dragon without its tail and the tail, a toothed hub on each, cut at one scale (`kh_objects.mechanism_dragon`).

**The map** (`KingdomOfHorrorMaps.gdd` §3b; `build_kh_redo.hollow_yard`), 42 × 30 m, bottom h −5:
- Three walls from the viaduct's own picture (`kh_objects.viaduct_cuts`): `kh.viaduct_west` and `kh.viaduct_east`,
  the picture cut at the crown of its arch, the cut on the map's edge (walks h 13.4); `kh.viaduct_mid`, the whole
  picture without the two widest steps of its feet, on the dais (walk h 11.6). All tagged `background`: a Vine Zone
  deals in front of them (`ObjectKind.BackgroundTag`, `RuleResolver.BuildRealOccupancy`).
- "中间需要想想给个什么台子": `kh.dragon_dais` (`KHF-KH-DAIS`), the house of the clockwork the tail winds: cogwheels and
  chains in three arches, claws on its buttresses, 13.4 × 4 m, a picture over twelve cells of ground. The two banks
  are the yard's own stone.
- The channel either side of the dais is dry, 4 m deep, with a wall behind it (the sky is not painted under the
  floor's line). The pour falls past the dais's east end into it.
- The cages: `kh.hanging_cage_long` (the cage with 2.5 m more of its own chain) under the west wall's broken end, top
  h 6.8; the cage on the hook, top h 15.9, its hook's plate at the map's top.
- The points: claim on the west wall, at its foot, on the dragon's saddle, on the hook's cage, on the east wall;
  protect at the east wall's foot; destroy on the west wall, on the dais east of the tree, on the east wall.
- Vine Zones: the dais west of the tree (a lift to the tail), the east bank (a lift to the east wall).
- Pictures: `kh-art/maps/H1_whole.jpg`, `H1_play.jpg` (the fight's start), `H1_play_turning.jpg`,
  `H1_whole_pouring.jpg`, `H1_play_pouring.jpg`. `KhMapShots` takes `--at=SECONDS`.
  (`H1_play_low.jpg` and `H1_play_dragon.jpg` show the yard of v0.17.26, before the sketch.)

**Found on the way** (KNOWLEDGE v0.17.27): a draw call does not repeat a texture past its edge; a zone deals nothing
under an object's picture; `top_of` answers from the pivot (the west cage hung 5 m off, and every check was green);
a body laid in a solid the frame it is switched off is pushed aside; the reach check refuses a collider it has no
word for.

**Open, the owner's:** the three choices of mine above (the step count, the pour stopping when the tail is struck off
its rightmost, only the player's side moving it); a blow on the tail has no sound or number yet; the lava's rise and
what it does (their liquids plan).

**v0.17.28, on the owner's "ok push，add to dict, and merge"** (2026-12-10): v0.17.27 pushed on the branch. The dragon
is in the dictionary (`Data/Dictionary/Foes/LavaDragon.json`, among the foes as the vine and the tree are;
`DictionaryRegistry.Mechanisms`), and because an entry's numbers come from a numeric file, how the mechanism runs moved
out of the kind into `Data/Balance/Obstacles/LavaDragon.json` (`LavaDragonNumbers`; `BalanceRegistry.Obstacles`); the
kind keeps the measures of its art. The cutter writes the entry's picture, the whole dragon with its tail raised. Then
the branch was merged into `main` (see HANDOFF §0 for where `main` and origin stand).
- Checks at v0.17.27: build 0 warnings 0 errors; KhMapsCheck 3352; MapContentCheck 5422; ObstacleCheck 331 (27 new: the ride, the dragon); ObjectEditorCheck 111; RunWalkCheck 2142; BossFightCheck 500; DictionaryCheck 2357; BalanceCheck 193; SoulCheck 72; TestingCheck 90; HudCheck 35.

## 9. Liquids: the owner's question and my proposal (2026-12-10; a talk, nothing built)

**The owner, word for word:** "Then let's talk about water. Suppose that we want 2 kinds of liquids, one is flooding
liquids, one is static liquids. Static liquids can be regarded as soft volumn, yet flooding liquids usually add buff
(or a delta v, damage, or both) on contact. Also their visual effects are also different. Take this map as an example,
how do you think we can realize it? After this, we'll push the version to 0.18". Earlier the same day: "倾泻液体我希望用
粒子来拟合，这样也方便计算效果；流动或者静止的液体就只是视觉上用噪声拟合即可".

**What the game already has:** `SoftVolume` (a medium a fighter swims in: stagnation, sink speed, drag, the share of
gravity kept, a `Flow` that carries, `MotionCarry`); `Hazard` and `FireHazard` (ticks of damage, a shove, fire
stacks: the lava today); `TsunamiHazard` (one moving wave, one blow each); `WaterFx` (shaders that move a PAINTED
water sprite); the budget of 512 particles alive (T40).

**What I proposed** (picture: `kh-art/liquids_plan_hollow_yard.jpg`):
1. **One liquid, two states, its numbers in one file** (`Data/Balance/Liquids/Lava.json`, later `Water`, `MireWater`):
   `still` (the soft volume's tuning, and what it lays on a body each second it is in it) and `flood` (what a moving
   liquid does on contact: stacks, damage, how hard it carries a body along), plus its look.
2. **Static = a pool:** a basin the map draws (a rect, a bed, a rim); gameplay is a `SoftVolume` sized to its level,
   with the liquid's status per second; its look is one quad with a live-noise shader that moves the realm's PAINTED
   lava or water (the painter's colours, code only moves them) and a noisy surface line at the level.
3. **Flooding = a stream:** a few dozen gameplay particles from a source (the dragon's spout while it pours), moved on
   the physics tick, stopped by ground cells; a body they touch gets the liquid's `flood` effects in proportion to how
   much of the stream hits it, and a delta-v toward the particles' velocity. Drawn as one ribbon along their path with
   the painted fall's texture, not as dots; splashes are the existing pooled bursts.
4. **They are joined by volume:** a particle that lands in a basin gives it its share of the flow, the level rises;
   over the rim the basin spills (a second stream along the floor) into the next. The Hollow Yard: the east channel
   fills (36 m²), spills west over the dais into the west channel (16 m²), then the level rises over the whole lower
   floor to a cap. With the pour stopped, a drain lets it fall again.
5. **Open, the owner's:** does the lava drain when the tail is struck back; is a lava pool waded in (a medium that
   burns) or only a burn; how fast the yard floods (I suggested about 25 s from the first pour); whether water
   (the Mire) moves to the same system in v0.18 or lava first.

## 3. Decisions (the owner's, as they come)

| Date | Decision | Source |
|---|---|---|
| 2026-12-09 | The lead's unsent "sprites follow-up" for `kh-vines` is replaced by this task and is not sent | the lead's brief |
| 2026-12-09 | **The painter is GPT Image 2.6**; the five-model bake-off is not run (no Tripo top-up) | the owner, on the bake-off's plan: "就用image2.6吧，我们似乎还没有试过？" |
| 2026-12-09 | **Rika: run it, as a test**, without asking again (four clips, 32 credits) | the owner: "然后rika的部分你直接跑了就行，测试一下。" |
| 2026-12-09 | **The redo's limit is $4 in all** from this day (read as: the allowance left is raised from $2.88 to $4.00; told to the owner) | the owner: "额度我们增加到4 usd一共。" |
| 2026-12-09 | **Each map's main subject is this session's to invent; every map must have one** (one, a pair, or a symmetric one) | the owner: "剩下的，你发挥自己的想象力，至于每张地图主体是什么，都可以，但是一定要有主体。可以是一个，两个，或者对称等等。" |
| 2026-12-09 | **The second round is off-style: the settled pictures are to be fed in.** The settled style is the one discussed and decided (HC-C, key B) | the owner: "我感觉这个两种艺术风格有点不搭边呀。你在画新的概念图的时候有没有把之前的喂进去？那是我们讨论过的，确定的艺术风格，但是似乎并没有严肃执行。" |
| 2026-12-09 | **Repaint with an "astra" model at thinking medium, through the owner's ChatGPT subscription, in the ChatGPT app** (not the API, not the `codex` command) | the owner: "你开一个astra模型（thinking median）让它重新画，然后再看看。"; "I have another chatgpt subscription and I used to set up the CLI way. You can call it in this way, no?"; "you should open chatgpt instead of codex. I already opened it." |
| 2026-12-09 | **The third round's look will do for making assets; many assets are designed again, then the maps are edited again.** Complaints to answer: less detail than the settled concept, odd sizes (the dragon too flat), maps without challenge | the owner: "这次还可以。虽然和概念图还是有很多偏移，在细节上少了很多，然后也有很多大小非常奇怪，比如那个熔岩巨龙，就太扁了，而且这样的地图也没有什么挑战性。但是这不妨碍我们生成assets。我们需要重新设计很多assets，然后重新编辑地图。" |
| 2026-12-10 | **The pilot map's difficulty and direction are right; the other four maps are edited again the same way** | the owner, on H1's draft: "对，做其余四张" |
| 2026-12-10 | **The five drafts take the old maps' places** (the first kit's retirement was not asked and stays open) | the owner: "可以，替换" |
| 2026-12-10 | **Push allowed**, after three points: the big vine becomes a tree; the yard's columns and wall must be one whole, not blocks; liquids are the next task (particles for a pouring liquid, live noise for a flowing or still one), the owner's plan to come | the owner: "可以push。但在此之前，我有一些询问：1. 不是有树吗，那么大的藤蔓为什么不换成树？ 2. 部件之间的链接仍然不是很流畅。你自己看庭院的这些柱子和顶上，完全没有构成一个有机整体，就像是直接把积木铺起来而已。 3. 还有岩浆，这个流体我们之后需要重新制作，我希望我们能使用粒子来拟合液体，或者有噪声实时计算液体… 倾泻液体我希望用粒子来拟合，这样也方便计算效果；流动或者静止的液体就只是视觉上用噪声拟合即可，这一步一会我给方案。" |
| 2026-12-10 | **The Hollow Yard to a pen sketch; plants are platforms while they grow; the dragon is a mechanism** (§8) | the owner, with `kh-art/owner_sketch_hollow_yard.jpg`: "庭院这个地图就改成三个这样的背景墙吧，左右分别是半个。然后中间需要想想给个什么台子。这个背景只有上面是可以踩人的，中间不会挡人。然后 树和藤蔓都改成只要没有长到最大就可以成为一个platform… 这个龙我希望变成可交互内容，需要单独实现… 这个岩浆的功能先不管，先把机关龙实现就好… 评价下我的设计？然后实现"; after the stop on the usage limit: "ok" |
