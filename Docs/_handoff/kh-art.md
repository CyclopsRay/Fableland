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
| 2. The concept | **painted and sent, waiting for the owner's word on the look** (v0.17.19). The owner chose the painter (GPT Image 2.6) and left the subjects to this session: the realm's key concept in two takes and one concept per map, each with one main subject (§2) |
| 3. Assets one by one from the concepts, the kit, the five maps | not started: it follows the owner's yes to the look |
| 4. The vine and the tree | **done in the game** (v0.17.20, §4): three growth stages each, four Rika clips joined, both drawn from them in every map that has one; pictures sent. On the maps' new art they will stand as they are |
| 5. Checks, docs, push on the owner's word | not started |

**Spent on the redo** (the owner's limit: $4 in all, and Rika as needed for the test):

| When | What | Cost |
|---|---|---|
| 2026-12-09 | `KHD-KH-REALM-A`, `-2`: the key concept, two takes (GPT Image 2.6 Sunburst, high, text only) | $0.08 |
| 2026-12-09 | `KHD-KH-VINE-STAGES`, `KHD-KH-TREE-STAGES`: three growth stages each (2.6, high, transparent, the key concept attached) | $0.10 |
| 2026-12-09 | `KHD-KH-L1-A`, `-S1-A`, `-H1-A`, `-X1-A`, `-B1-A`: one concept per map (2.6, high, the key concept attached) | $0.26 |
| 2026-12-09 | Rika: `hauntedvine` and `hauntedtree`, `grow12` and `grow23`, one take each, 32 frames | 32 credits (1062 → 1030) |
| | **Total: $0.44 of $4.00; $3.56 left** | |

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
  its direction. Its width is slimmed or widened toward the body's thickness (0.75 to 1.6 of the painted width); a body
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

## 5. Next: from the map concepts to the maps (the plan; not started, waits for the owner's word on the look)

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

## 3. Decisions (the owner's, as they come)

| Date | Decision | Source |
|---|---|---|
| 2026-12-09 | The lead's unsent "sprites follow-up" for `kh-vines` is replaced by this task and is not sent | the lead's brief |
| 2026-12-09 | **The painter is GPT Image 2.6**; the five-model bake-off is not run (no Tripo top-up) | the owner, on the bake-off's plan: "就用image2.6吧，我们似乎还没有试过？" |
| 2026-12-09 | **Rika: run it, as a test**, without asking again (four clips, 32 credits) | the owner: "然后rika的部分你直接跑了就行，测试一下。" |
| 2026-12-09 | **The redo's limit is $4 in all** from this day (read as: the allowance left is raised from $2.88 to $4.00; told to the owner) | the owner: "额度我们增加到4 usd一共。" |
| 2026-12-09 | **Each map's main subject is this session's to invent; every map must have one** (one, a pair, or a symmetric one) | the owner: "剩下的，你发挥自己的想象力，至于每张地图主体是什么，都可以，但是一定要有主体。可以是一个，两个，或者对称等等。" |
