# kh-art — the Kingdom of Horror's art, redone the Vanilla Kingdom's way

Branch `claude/kh-art-f1bd9c`, cut from `main` at v0.17.17 (`5799063`). One session (Fable), started 2026-12-09 by the
lead on the owner's review of the dressed maps. This note is the record: the review, each decision the owner takes, what
was spent, what was built. Pictures are in `Docs/_handoff/kh-art/`.

## The owner's request (2026-12-09), word for word

> 开一个fable做美术检查。我们似乎并没有遵守之前做vanilla kingdom的美术规范，首先生成概念图，然后从中抽取assets单独生成，然后用assets重组地图。现在的地图非常丑陋。然后关于闹鬼藤蔓和闹鬼树，我们可以先分别做一种。然后每种东西都要有三个阶段，不同的生长阶段，之后使用rika来生成链接三个阶段的精灵图。（两两分别生成，最高帧率）然后可以apply到地图中。现在的美术背景图也不好看，重复的城堡太多，没有艺术的主体。尝试用不同的模型生成concept图，我们看看哪个效果更好点。

## Where it stands

| Step | State |
|---|---|
| 1. Art review, nothing spent | **done, sent** (2026-12-09): the findings below, four side-by-side pictures in `kh-art/review/` |
| 2. Concept bake-off | **planned, waiting for the owner**: the brief is `Tools/realm_art/kh_bakeoff_prompts.json`; models, pictures and prices below. Nothing run, nothing spent |
| 3. Assets one by one from the approved concept, the kit, the five maps | not started |
| 4. The vine and the tree: three growth stages each, four Rika clips | not started |
| 5. Checks, docs, push on the owner's word | not started |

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

## 2. The bake-off, as proposed to the owner

One brief, word for word the same on every model, text only: `Tools/realm_art/kh_bakeoff_prompts.json`. It keeps the lock
(dark fairy-tale gouache, key B, magenta only on the vine and the tree's eyes) and changes the composition:
- **One main subject:** one castle, the only building in the picture, whole, on a crag; its keep carved like a giant
  jack-o'-lantern lit from inside (the Hollow Castle: a vain pumpkin king's house in the shape of his own head); the
  green moon directly behind it as a halo. *The subject is a proposal; the owner may name another.*
- **Everything else quiet:** a third of the picture empty sky, no second castle, no skyline, no viaduct, no crowd of
  ghosts; two or three misty far layers.
- **The play field** across the lower third: one path climbing from the swamp through a few dead trees to the crag's
  steps; pale moss tops; two fighters for scale; one vine and one haunted tree.

| Model | Where | Pictures | Cost |
|---|---|---:|---|
| GPT Image 2.5 Sunburst (the control: it painted everything so far) | OpenAI API, high | 2 | $0.08 (the tool's `plan`) |
| GPT Image 2.6 | OpenAI API, high | 2 | about $0.08 to $0.10 |
| Nano Banana Pro | Tripo Studio web | 2 | 40 credits |
| Nano Banana 2 | Tripo Studio web | 2 | 20 credits |
| Midjourney v8.2 (four square pictures a run) | Tripo Studio web | 4 | 40 credits |

**Balances read on 2026-12-09 (nothing spent):** Tripo **0 credits** (signed in; the month's allowance is not back; cost
lines read on the page: GPT Image 2.5 and Nano Banana Pro 20 a picture, Nano Banana 2 and Nano Banana 10, Midjourney 40
for four). OpenAI API: the key works; **$2.88 left of the $5** the owner allowed for this realm ($2.12 in the ledger for
2026-12-04). Rika **1062 credits**.

So the API half (4 pictures, about $0.18) can run on the owner's yes; the Tripo half (8 pictures, 100 credits) needs
credits there first, which only the owner can buy (a $10 top-up was 1,000 credits when read on 2026-12-01).

## 3. Decisions (the owner's, as they come)

| Date | Decision | Source |
|---|---|---|
| 2026-12-09 | The lead's unsent "sprites follow-up" for `kh-vines` is replaced by this task and is not sent | the lead's brief |
