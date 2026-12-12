# Realm repaint pipeline — the model paints, code cuts

How a world's picked direction (`StyleExploration/PICKS.md`) becomes a kit in the game. Written
on the pilot, the Vanilla Kingdom in VK-B (v0.12.16, phase 1: the reference slice); the other
eight worlds follow it. Companion to `RealmStyleBible.md` (the rules every tile obeys) and
`BeachTileSet.md` (the pilot's style lock and catalog).

**Status.** Phase 1 only: a style lock, both grounds, two platforms, a hazard, the sky pieces,
a far sky, and one foe (the crab) — in the engine, waiting for the owner's yes. Sections marked
*phase 2* are plans, not practice.

## 0. The division of labour

The owner allowed AI-made sprites into kits (2026-11-28). That does not change what
`BeachTileSet.md` learned in v0.6.16 and the bible repeats: **an image model does not hold a
grid.** So:

| The model paints | Code owns |
|---|---|
| the marks of the medium — a slab of ground, a prop, a creature's poses | every size, canvas and footprint |
| | where a walking line is (flat, on the canvas's top row) |
| | tiling: the strip atlas, and anything that loops across the screen |
| | keying, cutting, the ground line of a pose |
| | the rules that must never break (a light cap on a deck) |

A piece that must tile over more than one sprite is **painted by code** in the medium (the
beach's sky strip). A piece that is one object is **generated**. Ground is both: a generated
slab, made into an atlas.

**Two kinds of art, two styles** (the owner, 2026-11-28):

- **Maps take the realm's medium** — one per world, `RealmStyleBible.md` §0.
- **Characters keep one house style in every world** — fighters *and foes*: chibi pixel art, a
  bold dark outline, glossy cel shading (`50-ART-AUDIO.md` §3). A foe is never painted in a
  realm's medium. (The pilot's first crab sheet was; it is in the manifest as a record and is
  used by nothing.)

## 1. Before generating: write the lock

A world's style lock comes first and is short enough to check a sprite against
(`BeachTileSet.md` §1–§6 is the model): what a mark is · what is forbidden · the palette, as
hex and as words · the light cap on every walkable top · how a fighter still reads first ·
how a wall and a roof are painted. Then turn it into **prompt blocks** — `key`, `medium`,
`forms`, `palette`, `tail` in `Tools/realm_art/vkb_prompts.json` — so every sheet of the world
is asked for in the same words.

## 2. Prompts that worked

One sheet per prompt, several pieces per sheet. All five of the pilot's sheets were usable on
the first roll; these are the habits that got there.

- **Start with what the sheet is** ("Sprite sheet of three beach props for a 2D side-view
  platform game — three separate objects with wide empty margins, nothing touching").
- **The key, word for word:** "Background: one perfectly flat solid magenta (#FF00FF), no
  texture, no gradient, no shadows on the background, no ground, no grid lines, no frame."
- **Say where each piece is and what shape it is**, in footprint terms: "at the top, spanning
  most of the image width… three times as wide as it is tall", "a clean 4 by 4 grid".
- **Say what code needs, as geometry:** "its top is one perfectly straight, level line";
  "seen exactly side-on as a flat cross-section — its top surface is not visible"; "each runs
  off both the left and the right edge of the image"; "the same creature at the same size in
  every cell".
- **Name the medium by what is forbidden** as much as by what it is ("no outlines, no ink
  lines, no gradients, no airbrush, no glow, no glossy highlights").
- **Ask for the light from above** unless the sprite will never be mirrored.
- **End with the tail:** "No text, no lettering, no numbers, no labels, no watermark, no
  border."
- Keep pinks and purples out of anything that will be keyed off magenta, or say so in the
  recipe (`despill="edge"`): KNOWLEDGE v0.11.4.
- A pose sheet names every pose, row by row, and which side the creature's leading feature is
  on — the crab's big claw is "on the right side of the picture" so it faces right unflipped.

`python3 Tools/realm_art/beach.py --prompts` and `python3 Tools/foe_art/build_foes.py --prompts`
print each prompt exactly as it was typed.

## 3. Generating — Tripo Studio, in the built-in browser

**Or the same model through OpenAI's API (from 2026-12-01).** Tripo's "GPT Image 2.5" is
OpenAI's model. `Tools/openai_image/openai_image.py` calls it directly, reading the same recipe
and filing the same way, at about $0.04 a picture against Tripo's 20 credits ($0.13–0.20). It
needs no browser, harvest or sign-in. It works once the owner has saved an OpenAI key; the
manual is `OpenAIImages.md`.

The owner's plan is the web one; the API has no credits and the `tripo` CLI must not be used.

1. Open `https://studio.tripo3d.ai/workspace/generate-image` in the desktop app's browser
   pane (the owner is signed in). Read the credit counter at the top right before and after.
2. Model **GPT Image 2.5**; **1** image; aspect **1:1** (1024²) for a grid of poses or pieces,
   **16:9** (1792 × 1024) for long things. The cost line must say 20. Switching model resets
   the count to 4 — set it back. 4K is off.
3. Fill the prompt box, press Generate Image. GPT Image jobs may be queued back to back; each
   takes under a minute.
4. **Harvest** the result links: run `Tools/style_exploration/tripo_harvest.js` in the page
   with its `WANT` list filled in. Its return value must come back as the tool's result.
5. **Fetch** at once (links expire within hours):

   ```bash
   /opt/homebrew/bin/python3 Tools/style_exploration/fetch_tripo_images.py <harvest.json | transcript.jsonl> \
       --set vkb --only-missing --recipe Tools/realm_art/vkb_prompts.json --recipe Tools/foe_art/foe_prompts.json
   ```

   Originals land in `Docs/Art/StyleExploration/_originals/<id>.png` (**git-ignored**: keep the
   folder, or the kit can no longer be rebuilt), previews and the manifest — id, model, time,
   prompt, source path — in `Docs/Art/StyleExploration/vkb/`.
6. **Look at the sheet at full size before spending another image.** A sheet is kept or
   re-rolled whole; nothing is patched by hand.

Midjourney (40 credits for four square images, one job at a time, a minute apart) was not
needed in the pilot.

## 4. Processing — `Tools/realm_art/aikit.py`

Deterministic: the same originals give the same bytes. The steps a realm's recipe calls:

| Step | What it does | Used for |
|---|---|---|
| `key` | the chroma-difference magenta matte of the overworld kits (`build_kits.key_magenta`) | every sheet |
| `objects` | boxes of the separate pieces, in reading order; a piece inside another's box is part of it | prop sheets |
| `split_grid` | cuts a cols × rows sheet along its emptiest lines | pose sheets |
| `main_only` | keeps a cut-out's largest piece (the sun without the ring drawn round it) | where a sheet over-delivers |
| `place` | fits a cut-out on its footprint canvas: `deck` (spans the width, paint on the top row), `stand` (bottom-centre), `float` (centred) | props |
| `light_cap` | a thin light line along a deck's top profile | every platform |
| `bands`, `flatten_top` | finds the slabs on a material sheet; slides each column up so the top is one level line | ground |
| `wrap` | makes a strip repeat every *n* px: soft blend across strokes, a hard ragged cut across stones | ground |
| `streaked` / `facets` | a deep body that repeats in x and y | ground |
| `slab_atlas` | slab + body → the 16 × 4 strip atlas of `HillAutotile.KindStrip` | ground |
| `frames` | every pose on one ground line, centred on its own feet, one scale for all | characters |

**Ground, in one paragraph.** The slab is laid over the body in layer 1 and ends inside its
cell; layers 2 and 3 are the bare body; layer 4 is the body shaded to a closed bottom. Every
row therefore starts and ends on the same paint, so any row can sit on any other (bible §2.3).
The bottom is closed on purpose: a realm's "mass" ground stands on its floor ground in every
band map, and a ragged underside there shows the sky through a wall's foot. The body is nearly
blank on purpose too: it repeats cell for cell down a nineteen-row wall, and anything in it
becomes wallpaper.

A realm's recipe is one module (`Tools/realm_art/beach.py`): the palette as constants, the
sheets and what each holds (`SHEETS`), the pieces code paints itself, and `export()`. It skips
with a message when the originals are missing, so a fresh clone still builds.

```bash
/opt/homebrew/bin/python3 Tools/realm_art/beach.py --sheet /tmp/beach.png    # the kit + a contact sheet
/opt/homebrew/bin/python3 Tools/foe_art/build_foes.py crab --sheet /tmp/crab.png
/opt/homebrew/bin/python3 Tools/realm_art/audit_edges.py VanillaKingdom     # paint on a canvas edge: recognise each line
```

## 5. Sizes

| Thing | Painted at | In game |
|---|---|---|
| A tile | 128 px per 2 m module = 64 px per 1 m cell, canvas = footprint (pinned) | 1:1 (64 px/m) |
| A strip atlas | 2048 × 512 (16 × 4 cells of 2 m) | one atlas cell per 2 × 2 map cells (`autotileSpan` 2), group = 2 m column mod 4 |
| A far strip that fills the screen | 32 px per metre — it is far, and it is large | enlarged 2× |
| The beach's cap | a quarter of the 2 m module | 0.5 m |
| A character sheet | the sheet's own pixels, 256 px cells or larger, never resampled | `Sprite2D.scale` 0.5638 — the fighters' own |
| The crab | 212 px across at rest, cells 256 × 224, ground line on row 190 | 1.87 m (120 px) across; collision 88 × 88 px |

The resolution question of `PICKS.md` is answered for the pilot by what the engine already
did then: 32 px/m with art at twice that. Since 2026-11-28 the world itself is 64 px per metre
on a 1 m grid (the owner's house rule), so that art is shown 1:1. Fine marks were not needed — the medium's shapes are big.

## 6. Wiring

- **Same id, same footprint, same file name** → no map changes and no code changes: the new
  PNG is the tile (`platform_sun_lounger.png`, `deco_sun_chibi.png`…).
- **Ground** becomes a strip atlas: its registry entry turns into
  `RealmTiles.Ground(set, dir, id, name, colour, stem, group)` and the art into `<stem>.png`
  (swatch) + `<stem>_atlas.png`. Ids and autotile groups stay, so maps stay.
- **A new tile** (the far sky) needs a registry line and a sidecar; the band maps take it
  through their realm's sky recipe (`Tools/realm_maps/build_band_maps.py`, `sky_beach`) and
  are regenerated — the diff must touch only the canvas colour and far layers.
- **Sidecars carry provenance:** the prompt as typed, the sheet id, the model, the tool.
- **A foe's scene is written by the tool** from its clip table (`build_foes.py`): one
  `AtlasTexture` per pose, one `Animation` per clip, keys naming their pose. The script picks
  a clip in `UpdateAnimator` (`BaseFoe`, the fighters' contract); `death` is played by a husk
  because a dead foe is freed at once (`FoeHusk`).
- After any art change: `Godot --headless --path . --import`, then build, then the checks.

## 7. Looking — in the engine, not on the sheet

A contact sheet cannot show what matters (KNOWLEDGE v0.10.9); three things in the pilot were
only visible in the game: the ground's first body read as wallpaper on a wall, the sun's
ring read as a target on the platform in front of it, and the sea's glints were busy behind
the fighter.

```bash
# the map alone, four views (spawn, mid, high, far)
open -g -n -W --env HOME=<scratch>/home -a /Applications/Godot_mono.app --args --path "$PWD" \
     --resolution 1152x648 res://Scenes/MapCreation/MapScreenshot.tscn -- --out=<dir> --map=beach_
# the slice: the real Arena, Pomegraknight for scale, the foe in every state, then alive
open -g -n -W --env HOME=<scratch>/home --env FABLELAND_SAVE_DIR=<scratch>/saves -a /Applications/Godot_mono.app \
     --args --path "$PWD" -s Docs/Art/StyleExploration/vkb/stage_slice.gd -- --out=<dir> --scratch=<scratch>/home
```

`stage_slice.gd` lives under `StyleExploration/` (a `.gdignore` folder), so it is not part of
the project; it refuses to run against a real `user://`. The captures the owner was shown are
in `Docs/Art/StyleExploration/vkb/shots/`.

**Checks before a commit:** `dotnet build`, `MapContentCheck`, `RunWalkCheck`, and — when a
foe's scene or body changes — `BossFightCheck` and `FeedbackCheck` (40-QA.md).

## 8. The pilot's ledger

| # | Sheet | Model | Credits | Kept? |
|---|---|---|---:|---|
| 1 | `VKB-VK-CRAB` — the crab in gouache | GPT Image 2.5, 1:1 | 20 | **No** — foes keep the house style (the owner's ruling, the same day) |
| 2 | `VKB-VK-GROUND` — two slabs | GPT Image 2.5, 16:9 | 20 | yes |
| 3 | `VKB-VK-WIDE` — lounger, bench, campfire | GPT Image 2.5, 16:9 | 20 | yes |
| 4 | `VKB-VK-SKY` — sun, three clouds | GPT Image 2.5, 1:1 | 20 | yes |
| 5 | `FOE-VK-CRAB` — the crab in the house style, sixteen poses | GPT Image 2.5, 1:1 | 20 | yes — **the test sheet for the owner** |

Five images, 100 credits (2535 → 2435). The month's 100 free images were already used; every
image cost credits. Phase 1's cap was 10 images, the pilot's is 40.

## 9. Phase 2 (planned, not done)

The rest of the beach kit (palm, tower, sand castle, sign, tsunami); far pieces to pin over
the sky (a headland and lighthouse, a sail); the seagull and its poop in the house style;
the older `seashore*` maps' canvases; optionally the overworld page kit in VK-B. Then this
document loses its "phase 1" notes, and `RealmStyleBible.md` gains a Beach section.

## 10. From an approved concept to a kit — the layered method (every realm)

The owner's method (2026-11-28/29): a concept picture is approved, then the image model
separates it into its parts, every feature of the background its own piece so each can have its
own parallax, and code standardises the pieces into a kit. Proved on the Vanilla Kingdom's
castle wall (`VKC-VK-CASTLE-A`, 15 images, the `vk-kit` session) and generated one run per layer
on its harbour town (`VKC-VK-TOWN-A`, 7 runs and one re-roll; `Tools/realm_art/vk_town.py`, demo
https://claude.ai/artifact/Ak5KhJnX2RfoR2mQ1F739Q). Worked example: `Tools/realm_art/vk_castle.py`;
the demo page writer: `Tools/realm_art/parallax_demo.py`.

**A realm whose look is settled is painted from its settled pictures (v0.17.21).** A new concept, a variant, an
object sheet: each is made with the approved pictures attached as inputs, never from the lock's words alone. The
Kingdom of Horror's redo skipped this once (a key concept from text only) and every picture after it lost the look
(`Docs/_handoff/kh-art.md` §6, KNOWLEDGE v0.17.21).

### 10.1 The standard layers

Every scene uses these names, far to near. They are the map creator's layer roles; a scene uses
the ones it needs, and splits one into two runs when its things overlap (10.2). A layer that needs
two parallax steps is numbered far to near — the harbour town's Middle 1 (the hillside across the
bay, 0.2) and Middle 2 (the pier, the hut on stilts and the moored boats behind the quay, 0.6), each
its own run.

| Layer | In the map | Parallax (default) | Holds | Sheet |
|---|---|---|---|---|
| Canvas | the map's solid colour | — | the sky's top colour | none |
| Sky | farview, one plate | 0.02 | sky, sun and glow, the sea down to the bottom | a plate: nothing cut out |
| Far | farview | 0.06 | far land, islands, far boats, clouds | cut-outs |
| Middle | farview | 0.15–0.45 | headlands, towns across the water, moored boats, sea stacks, rocks and surf | cut-outs |
| Near | farview at 1.0 | 1.0 | the structure behind the fight: walls, towers, houses, stalls, props | cut-outs (often two runs) |
| Battlefield | battlefield | 1.0 | what is stood on: the ground's top and the ledges — always the lightest tops | cut from the run that paints the structure |
| Front | the ground's FACE (v0.21: the game draws it on solid ground under the walking line, §10.8); a walk on arches keeps its arcade as a closeview piece | 1.0 | the walk's or quay's face, arches, posts; the strand; a terrace's wall; the meadow | cut from the same run as the Battlefield, made solid and repeating |
| Foreground | closeview, two layers (v0.21) | 1.0 (`Front`: things standing in the band) and 1.2 (`Foreground`: the nearer clumps) | leaves, rocks, a boat, posts before the fighters — under the walking line, off any water a body can go into | whole pieces on a transparent sheet, four to a sheet |

### 10.2 One run per layer, in the concept's frame

- **In place.** Every run keeps the concept's 16:9 frame ("keep only X, exactly where it is, the
  same frame, the same size; paint in what was hidden; everything else flat magenta"). A piece's
  place in its sheet is then its place on the opening screen and needs no fitting. Pieces asked
  for alone, whole, came back in other proportions (the castle's free tower: a flatter roof, the
  balcony higher) — use a free sheet only for what the frame cuts off and must be whole (a
  foreground clump, a roof tip), and fit it to the in-place piece by code.
- **One run per set of things that do not overlap.** That is usually one layer. A layer whose
  things overlap is two runs (the castle's parapet runs behind its tower and gatehouse; the
  town's stalls stand before its houses): one for the continuous thing at the back, one for what
  stands before it. In one run they come back as one blob and the wall cannot repeat.
- **Name the other layers' things in every run** ("take away the houses, the hut on stilts, the
  stalls"). The town's per-layer prompts listed only what to keep, and the model kept neighbours in
  two runs (its moored boats in the Far run and the Middle run) — at two parallaxes a thing splits in
  two when the camera moves. The castle's prompts named what to take away and had none.
- **Things that stand together are one layer**: a hut on its pier, boats moored at it. Split across
  two parallaxes, the hut slides off its own pier.
- **Never subtract one run from another.** Colour likeness is not sameness: comparing the town's runs
  pixel by pixel took the hillside's cream houses for the cream house in front and hollowed the
  island, and its cut edges did not follow any outline (the owner saw both). What one run must lose
  is said by the scene's own layout, like a sheet's pieces in reading order — the recipe names the
  region ("the Far run's boats below the horizon over the harbour"), and a whole object goes or
  stays. Only a thing's foot is trimmed by colour (`vk_castle.trim_foot`: the water a run painted
  round it, in its bottom eighth, where it matches the Sky plate's sea).
- **Far land on the horizon goes with the Sky** (a mountain range, parallax 0.02): it should barely
  move (the owner, 2026-11-29).
- **A structure that crosses layers is one run.** A walkway (parapet above the walking line,
  floor on it, arches below) or a quay (paved top, stone face, posts) is painted in one run and
  split by code along the walking line, so the Near, Battlefield and Front pieces meet to the
  pixel.
- **Pieces inside a run** are its painted regions that do not touch (`vk_castle.separate`; never
  merge two because their boxes overlap — a wide cloud's box covers everything under it). Pieces
  that touch (a range running into an islet, a palm's fronds on a boat's mast) are told apart by
  where they are, like a sheet's pieces in reading order; things of one layer that touch may also
  stay one piece (the town's stalls, goods and crates).
- **The key colour is chosen per run:** magenta by default; a strict magenta key (distance to pure
  `#FF00FF`, edges un-mixed, blue clamped to green) for pink subjects — evening clouds with rose
  undersides; **chroma green** for dark foliage (asked for magenta, the model painted dark leaves
  on black with a halo, twice). A plate (Sky) has no key. **In a free sheet, name the key colour first**:
  the town's foreground came back on black with the green key at the end of its prompt and clean
  with it in the first sentence.
- **Avoid "glow" words in a free sheet**: "the same soft painted glow" gave black grounds with
  halos. In-place runs were not affected.

### 10.3 The prompt

Shared blocks, word for word (`Tools/realm_art/vk_town_prompts.json`): `like` (the same painter,
light, brushwork, colours, no outlines), `inplace` (the same frame, every kept thing at the same
place and size), `complete` (paint in what something in front hid), `waterline` (a thing on the
water ends in one straight level waterline), `key` or `green_key`, `tail`. A run's own sentence
names the layer and lists every thing it keeps, where it is ("the white house on the right with
its stone stair"), and what was in front of it.

### 10.4 Standardising — what code owns

- **The frame's scale.** The frame is one screen (36 m), so a 1792 px sheet is painted at 49.8 px
  per metre; the walking line is where the concept's fighters stand (row 720 in both VK
  concepts), six metres above the map's bottom edge. Every piece is resampled to 64 px per metre.
- **Canvases** are whole even metres, their corner on the half-metre lattice the map kit places
  exactly (x from the screen's left edge, y through the walking line).
- **What is a tile, a piece, a plate.** A *tile* plays: the ground (a strip atlas cut from the
  walk's own top band: its light near band is the cap and the walking line is a straight cut)
  and the ledges (one-way platforms whose sprite is the band of the building they lie on, so the
  collider and the painted top are one line). A *piece* is one object: a building, a tree, a
  range, an island — or a *module* for what repeats: a whole number of its own features (9 merlon
  bays, 3 arches) cut between two like points, stretched to whole metres (under 2 %), made
  seamless (`aikit.wrap`, a hard cut) and rolled so its copies fall where the concept painted
  them. A *plate* fills the frame and has no edge of its own: the Sky (sky, sun, sea). A plate
  whose parallax times the camera's travel stays under its margin needs no loop: edge-extend it.
- **Agreement.** Each piece is graded to the concept where the concept shows it (gain and offset
  per channel; row by row for the sky and the sea). Pieces made from a plate drifted (the castle's
  sky more orange, its sea bluer) and come back.
- **Standable tops are lighter than what is around them** (the owner, 2026-11-29; every world).
  Check it on the Battlefield pieces before export.
- **Roofs and towers the frame cut** are carried on by code from their own top band (the castle
  tower's cone, `extrude_cone`); fronds and leaves are taken whole from a free sheet.

### 10.5 Tools

```bash
# fetch a run's images into the realm's home (prompts from the recipe)
/opt/homebrew/bin/python3 Tools/style_exploration/fetch_tripo_images.py <transcript.jsonl> --only-missing --realm VK --recipe Tools/realm_art/vk_castle_prompts.json
# or paint the recipe's sheets through OpenAI's API instead: same recipe, same filing (OpenAIImages.md)
/opt/homebrew/bin/python3 Tools/openai_image/openai_image.py run Tools/realm_art/vk_castle_prompts.json --all --realm VK
# cut, grade, place; write the demo page (publish its folder as an Artifact)
/opt/homebrew/bin/python3 Tools/realm_art/vk_castle.py --demo <dir> --notes <notes.html>
```

`backdrop.py` takes one layer set per concept (`area="Castle"`) and kit pieces placed by the map
builder; `backdrops.lay(m, realm, area=...)` lays the far layers. Originals live in
`/Users/cyclops/fableland/ArtOriginals/` (the owner's choice), found by `Tools/art_originals.py`.

### 10.6 What to expect

At the opening screen a rebuilt scene is almost the concept: framing, light, colours, every
feature in place. What is lost: some inner shading of big soft shapes (a cloud), thin things the
cut takes away (a climbing plant, a palm frond), whatever was repainted on a free sheet. What
separate pieces cannot carry: the painting's soft overlaps and its glow across things — a glow
layer over the Sky is the remedy if it shows. Past the concept's edges the scene is filled in
(modules repeat, roofs are carried on). One run per layer costs about 6–8 images a scene.

**Later edition (the owner's idea, not built):** a palette that sets the Battlefield apart from
the decoration and the background — fixed value bands per layer, applied by the per-layer grade.

### 10.6b Variants for substitution (the owner, 2026-11-29)

"Each layer should have their own drawing. For example when drawing the sea level, there shouldn't
have any island or kayak. When drawing the island, even on the concept there is only one or two,
but as long as there is room, you can let it draw more for substitution. Water house, lighthouse
and kayak are the same." So:

- **The sea level is a drawing of its own and holds nothing standing in it** — no island, no boat
  (the castle's SEA sheet already was; the town's Sky plate keeps only sky, sun and sea).
- **Every kind of thing that stands in the water gets a VARIANT sheet**: one free sheet per kind,
  as many as fit in a clean grid (islands 6 in 3×2, lighthouses 4 in 2×2, boats and kayaks 8 in
  4×2, houses on stilts 4 in 2×2), each whole, each standing on one straight level line at its base
  (its waterline), painted from the area's concept so they share its hand. Key colour first;
  a sheet that comes back black with a halo is re-rolled on chroma green (the houses were).
- **Each variant is a tile with a reflection of its own** (`vk_variants.py`): cut, scaled with its
  sheet (one scale per sheet, so a reef stays smaller than a sea stack), its waterline on its
  canvas's bottom edge, mirrored about that one line (`WaterFx` ripple). They join the area's set as
  LIBRARY pieces (`backdrop.json` "kit", `"layer": "Library"`, `"variant"`: the kind), which no
  layer lays by itself; a map builder stands them where it has room (`backdrops.sea_layer`,
  `backdrops.stand`) — east of the opening frame on the castle wall, where the camera's travel
  brings them in. The concept's own things stay where the concept put them.

### 10.7 Live water — code, not painting (the owner's question, 2026-11-29)

What a still concept has that separated pieces lose is mostly the water acting as water. Three
effects put it back in every realm with water, from parameters alone (prototype:
`parallax_demo.py`, `water=`; the game's effect uses the same maths):

- **Reflection** — on the strip of near water under a structure's waterline: the screen just above
  the waterline, mirrored (squashed to ~0.8), shifted sideways in thin bands by a slow sine,
  tinted toward the water's own colour (sampled from the concept), fading with depth. It reflects
  whatever is on screen — stone, posts, fighters, foes, effects — and moves with them. Settings
  per map: the waterline; per realm: tint, strength, wobble.
- **Reflections of far things** — every thing that stands in the sea (an island, a headland, a
  moored boat, a pier) gets a reflection piece made by code in its own layer (`vk_castle.reflect`:
  mirrored column by column about its own lowest paint, squashed, fading, tinted toward the sea under it), so it moves
  with its thing at that layer's parallax. One mirror line on the screen cannot do it: a far island
  reflects about the horizon, a moored boat about a lower line, the quay about the lowest. The live
  screen reflection is kept for the near strip only, where it also catches the fighters.
- **Moving water** — over the Sky plate, two copies of its sea drift a little apart and back and
  fade in and out by turns, more toward the viewer (three soft zones). Rows sliding in bands — the
  first try — tore the strokes apart; the cross-fade keeps every stroke whole.
- **Foam** — one free sheet per realm (three long strips, three splashes; key colour first in the
  prompt), the strips made loopable and laid along every waterline, splashes at the feet of posts
  (found where a structure reaches below its waterline), their opacity and place breathing.

Thin dark strokes (palm trunks, masts) are kept by the strict key: only rose-tinted edge pixels
are trimmed. Not built yet: a glow and haze overlay per scene (sun position, colours).

**In the game (vk-kit, 2026-11-29).** The same four effects are shaders
(`Scripts/MapCreation/Runtime/WaterFx.cs`), and a TILE asks for one: its kind carries the
`waterFx` prop, `name key=value …` (`TileProps.WaterFx`; for a generated piece, the last argument
of its `RealmTiles.Backdrop` line). `MapVisualBuilder` hands every tile sprite to `WaterFx.Apply`,
which gives it a material or leaves it alone — nothing about what a tile does changes.

| kind | on | settings (defaults: the Vanilla Kingdom's) |
|---|---|---|
| `ocean` | the Sky plate (v0.20: the generated sea, below) | `top` the horizon as a share of the plate's height, `sun` the sun's place across the plate; `speed`, `stroke`, `swell`, `path`, `path_width`, `sky_reach`; the colours `far_color`, `blue_color`, `mid_color`, `near_color`, `light_color`, `sky_color`, `sun_color`, `glint_color` (`#RRGGBB`) |
| `sea` | a painted strip of liquid (the Kingdom of Horror's swamp and lava strips; the Sky plate until v0.20) | `top`, `drift`, `speed` |
| `ripple` | every reflection piece | `amp`, `freq`, `gaps` |
| `foam` | each foam strip and splash (kit pieces) | `drift`; the phase comes from where a copy lies, so copies never breathe in step |
| `mirror` | the near water, a white kit strip on a front layer after the structure | `top` the waterline as a share of the strip's height, `tint`, `tint_amount`, `strength`, `squash`, `wobble`, `fade` |

**The generated sea (v0.20; the owner, 2026-12-12: "water right now is just a background, without any movement. We
want it to move, and generate the wave … consider the light (sunset), wave, and reflection, and be as close to the
concept").** The cross-fade above moved the painted strokes by a few pixels, which read as a still picture. The `ocean`
kind (`Scripts/MapCreation/Runtime/WaterFx.Ocean.cs`) shows nothing of the plate's painted sea: below the horizon the
water is drawn from numbers, in the plate's own manner.

- **Strokes.** Rows of gouache brush strokes, thin at the horizon (3 cm) and taller toward the viewer (30 cm at 9 m):
  each stroke a lens with pointed ends, the rows locked together like scales, their edges ragged. Each stroke has a
  tone of its own that swings slowly (deep, plain, pale, light), and the rows slide past each other.
- **The water's colour by distance**, measured on the Beach plate away from the sun's path: `#9AA0C2` at the horizon,
  `#789FBF` at 1 m, `#7AABB1` at 3 m, `#5A96A8` from 8 m; the pale strokes `#ADC5AC`.
- **The swell.** Long waves roll toward the viewer; they lift and press the rows as they pass and light their near
  slopes, and their crests catch the light as thin cream strokes.
- **The light.** The evening sky (`#F4A6AA`) lies on the far water, most of it around the sun. Under the sun runs its
  path: a column of lit strokes (`#FDD0A5`, cream `#FFECC7`) that twinkle and break up toward the viewer. The sun's
  place across the plate is `sun`, measured by the recipe (`backdrop.sun_share`: the brightest columns of the band of
  sky over the horizon; the Castle's sun is a piece of its own, so its place comes from that piece).
- **Reflections of things** stay pieces of their own (above); `ripple` now lays them in the same rows of strokes,
  rolling toward the viewer and broken by the waves toward their foot.
- One pass, about 60 hashes a pixel, no texture but the plate; rows thinner than a pixel melt into their mean colour.

A realm with another sea sets its own colours in the prop. The recipes set the kind and its two numbers
(`backdrop.ocean_fx`); the six Vanilla Kingdom plates were switched by hand to the same numbers the recipes print,
without exporting their pictures again.

### 10.8 The front and the foreground (v0.21; the owner, 2026-12-12)

"In the front view we see the sea wave on the beach which is very beautiful … I still want to start designing it,
and you lead the design" — then "let's fix the design and populate to the rest maps in VK realm. You might need to
draw extra figures … well designed and beautiful, same to the concept style". The design is the style bible's
§2.9; how the game draws a face is `MapCreation.gdd` §1.3. The art, by `Tools/realm_art/vk_front.py` from
`vk_front_prompts.json` (eight sheets, GPT Image 2.5 Sunburst through the API, $0.50):

- **A face is an in-place run**, exactly as the quay and the castle walk were (10.2): "keep only the long stone
  terrace wall that the two little fighters stand on and paint it whole from the left edge to the right edge …
  going straight down to the bottom edge of the picture … The top of the wall is one straight level line and the
  lightest part." Asked at xhigh on magenta. All three (the city's bridge, the terrace wall, the meadow) came back
  usable on the first roll.
- **Code then:** finds the walking line (the first row the kept thing fills from edge to edge); **paints the
  concept's two little fighters' feet and shadows out** of the top half metre (an in-place run keeps them: the row
  under their shoes is painted again from the nearest clean stretch); takes 6 m under the line at 64 px per metre;
  makes it repeat (`aikit.wrap`: 34 m of the 36 m frame; stone cut along a ragged edge, sand blended); a strip with
  openings (the bridge's arches) repeats from the middle of one pier to the middle of another, so every arch stays
  whole; **makes it solid** — a cut's top edge is a row of half-clear pixels, and behind a face lies whatever is
  behind the map, so a clear pixel takes the colour under it (an open face only in its top rows). A tier is the
  wall's top 3 m; the dry-stone tier is a free sheet of two long walls, their stones scaled to the whole 3 m with
  the fringe of grass and flowers laid over the top half metre.
- **The older kit's quay** keeps its light cap as a piece of its own (the face starts a third of a metre down): a
  face starts AT the walking line, so the cap is laid back over the face's clear top rows.
- **Figures are a free sheet of four** on a transparent ground (`--background transparent`, high), each sheet from
  its own area's concept: "Four separate foreground pieces copied from the attached picture and painted exactly
  like it … Top left: … Bottom right: …; each piece … ends below in one straight level base line". The sheet is
  split, not labelled (two rows at its emptiest band of rows, each row at its widest gap), because a piece may be
  several things (three mooring posts). Each piece is sized by its paint's width against a 2 m fighter and stood on
  the bottom edge of a canvas of whole even metres; its paint's box goes into the set's `backdrop.json` (`artBox`),
  which is what the map builder stands it by.
- **The hill's pile of boulders, end pieces and foot strips** (v0.21.1, three more sheets, $0.18; the owner: "why
  don't you use what's in the concept figure, the pile of stone?"). The pile is one more in-place run of the hill's
  concept ("keep only the rocky hillside that the windmill stands on … paint it whole as one long band … its top
  is one straight level line of sunlit grass … big boulders resting on big boulders, the same pile all the way
  across and all the way down"): its 6 m are the face under the line, its top 3 m the tier. How a face ENDS is a
  free sheet of three pieces per kind of face: "the END of a bank of piled boulders … its RIGHT side is one
  straight vertical edge from top to bottom, as if the heap were cut there; from its flat grassy top at the right
  it steps down boulder by boulder to the ground at its left", a second such end, and "a long strip" of what grows
  at its foot. Code splits the sheet (the two ends over the strip, at the emptiest band of rows; the ends at the
  widest gap), scales an end to one tier (3 m) and the strip to 0.75 m, and makes the strip repeat. The straight
  side must be the RIGHT one on both: the game mirrors an end for an east end. ForegroundCheck holds an end to a
  tier's height, paint along its right side and nothing at its far top (a heap, not a block), and a foot strip to
  a broken top (plants, not a band).
- **A crest and a root are cut by code, not painted** (v0.21.2, no new sheet; Windmill Hill's real slopes). Where
  raised ground slopes the game cuts its face along the ground's line, and a cut shows the middle of the picture;
  where a hill stands on the same pile there is a seam and, under it, the strip's bright top. `vk_front.py` cuts two
  ribbons out of the strip itself, each as wide as the strip so they repeat with it column for column: the
  **crest** (`crest`: the top metre, whole for its first third, then kept only where the paint is sunlit growth —
  more green than blue, not much redder than green — with a wander along the strip, so its lower edge is tufts;
  a stone is never kept below the whole rows: cut off, its lit top would lie on the face as a floating cap) and
  the **root** (`root`: 2.5 m from one metre down, under the top light, whole in the middle, its top 0.75 m and
  its bottom 0.9 m cut along the picture's lighter shapes). The hill's tier is no longer its own file: the 6 m
  strip is the face over the line too (one stretch as tall as the pile). ForegroundCheck holds a crest to a whole
  top and a clear bottom, a root to a clear top and bottom and a whole middle.
- **A living face** is a shader over the painted strip (`WaterFx` shore, `WaterFx.Shore.cs`), worked out in a
  harness outside the build over a real frame of the map, then moved into its C# string. Its foam is the realm's
  PAINTED foam strip, laid along each wave's edge: painted where it can be, computed where it must move. One pass
  over the band (30 % of the screen): about 150 hashes and five texture reads a pixel, no buffer, nothing read
  back.
- **After the art changes, import before looking** (`Godot --headless --path . --import`): a run uses the imported
  copy, and the first look at the new dry-stone tier showed the old one.

The recipe sets them (`vk_town.py --export`: the sea's `top` from the plate's place, `ripple` on
every `_refl` piece, the foam kit and the mirror from the page's water settings), and the map builder
lays the foam and the mirror as kit pieces (`Tools/realm_maps/build_harbour_map.py`). The mirror reads
the screen (`hint_screen_texture`): its layer must come after everything it should mirror and before
what it must not (the foam, the foreground). `MapContentCheck` compiles every kind and checks every
tile's settings (`WaterFx.SelfTest`): a shader that fails to compile fails no node count, so the
self-test is what catches it. Overlapping pieces of one layer go to further map layers at the same
parallax (a map layer holds one tile per cell): `backdrops.lay` and the harbour builder both stack
them in the set's order.
