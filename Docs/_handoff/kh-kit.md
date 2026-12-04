# kh-kit — the Kingdom of Horror's kit, cut from its paintings (v0.17, Part 1)

Branch `claude/kh-kit-922e9f`, unversioned commits (`kh-kit (unversioned): …`). The lead bumps the
version and files the caveats below in `KNOWLEDGE.md` when it lands. Part 2 (dressing the five maps)
waits for the greyboxes.

## Run it

```bash
/opt/homebrew/bin/python3 Tools/realm_art/kh_kit.py                  # cut, grade and print every law number; writes nothing
/opt/homebrew/bin/python3 Tools/realm_art/kh_kit.py --export         # write the kit (tiles, sets, registry classes)
/opt/homebrew/bin/python3 Tools/realm_art/kh_kit.py --sheet Docs/_handoff/kh-kit   # contact sheets of every piece
/opt/homebrew/bin/python3 Tools/realm_maps/build_kh_kit_maps.py      # Maps/Dev/kh_kit_{castle,mire,wood}.json
```

Then `Godot --headless --path . --import` (new art), and in the engine (needs a window):

```bash
open -g -n -W --env HOME=<scratch>/home -a /Applications/Godot_mono.app --args --path "$PWD" --resolution 1152x648 \
     res://Scenes/MapCreation/MapObjectShots.tscn -- --map=res://Maps/Dev/kh_kit_castle.json --out=<dir> \
     "--spots=open:7:0;east:54:0" --floor=18 --plain        # --floor: the map's h 0, metres from its top (mire 14, wood 16)
```

The whole cut takes about 35 s. It reads the originals in `ArtOriginals/` (never writes there).

## What it writes

| Where | What |
|---|---|
| `Assets/Sprites/Tiles/KingdomOfHorror/Backdrop/Sky/` | `deco.khs_sky` (the plate, its moon lifted out) and `deco.khs_moon` |
| `…/Backdrop/{Castle,Mire,Wood}/` + `backdrop.json` | per district: Sky (the shared plate, the moon where that concept hangs it), Far 0.06, Middle 0.25, Foreground 1.2; the kit (Near, Back, Front, Library) with each piece's frame place; `frame` (walking line, map bottom), `ground` (the measured walking lines), `ledges` (each one-way top) |
| `…/Ground/ground_kh{c,m,w}_*` | `ground.khc_walk` (bridge cap over the wall block), `ground.khc_rock` (over rock), `ground.khm_bank` (over mud), `ground.khw_path` (over earth): strip atlases |
| `…/Platform/platform_kh{c,m,w}_*` | 23 one-way Platform tiles (sizes in 1 m cells, `cellMeters: 1`) |
| `Scripts/MapCreation/Data/TileSets/KingdomOfHorror{Sky,Castle,Mire,Wood}TileSet.cs` | generated registry classes, added to `TileRegistry` |
| `Maps/Dev/kh_kit_{castle,mire,wood}.json` | the kit maps (72 m wide; the castle's 24 m tall, the others 21 m) |
| `Tools/realm_maps/kh_dress.py` | lays the kit on any metre-mode map (Part 2 uses it) |

Ids follow the Vanilla Kingdom's (`deco.vkc_*` / `ground.vkc_walk` / `platform.vkc_*`): `khc` Castle, `khm`
Mire, `khw` Wood, `khs` the shared sky. Nothing of the old `kh` / `hc` sets is used or touched.

## Every piece and where it came from

**The frame.** Each concept is one screen (36 m, 49.78 px per metre). Its walking line is measured on the
fighters: their boots in the moss (`walking_line`), then the ground's own line under the first fighter is h = 0.

| District | Fighters' feet / moss top (rows) | h = 0 row | Map bottom | Notes |
|---|---|---|---|---|
| Castle | 701, 701 / 692, 693 | 702 | 6 m under | the bridge is level |
| Mire | 652, 653 / 641, 643 | 654 | 7 m under | the middle bank is 0.3 m lower, the right 0.05 |
| Wood | 763, 697 / 754, 691 | 756 | 5 m under | the path climbs: 1.3 m at the second fighter, 2.84 m at the frame's right edge |

| Set | From | Pieces |
|---|---|---|
| Sky | `KHC-KH-CASTLE-SKY` (plate, graded row by row to all three concepts) | `khs_sky` 40 × 28 m at 32 px/m; `khs_moon` (disc r 1.5 m and a ring of its glow): castle at 18.5 m, mire 21.0 m, wood 25.8 m from the screen's left |
| Castle Far / Middle / Fore | `-FAR`, `-MIDDLE`, `-FORE` | `khc_far` (towers; a band repeating every 34 m), `khc_middle` (viaduct, one piece, copies every 34 m), `khc_fore` (the battlement wall, band) |
| Castle Near | `-NEAR` | `khc_near_tower` (the tower with the left ledge's corbel, as the lead asked), `khc_near_cauldron`, `khc_near_wall` (great wall, windows, torches, dragon spout; its right edge fades where the frame cut it) |
| Castle walk | `-WALK` split at the walking line | Front `khc_bridge` (face and three arches, repeating every 34 m); Back `khc_bridge_back` (the moss behind the feet, repeating), `khc_ledge_{1,2,3}_body` (each ledge's body with its banner), `khc_dais_body` (the dais parted from the bridge at the walking line), `khc_post`; one-way `platform.khc_ledge_{1,2,3}`, `platform.khc_dais` (the band its top lies on, 1 m) |
| Castle library | `KHC-KH-CASTLE-PIECES` | `khc_wall_block` 4 × 4 seamless both ways, `khc_battlement` 6 m (4 merlon bays cut gap to gap), `khc_gateway`, `khc_tower` (12 m), `khc_cone_roof` (eaves 4 m: caps a one-block turret), one-way `platform.khc_hoarding` 6 × 4 (its deck the line) |
| | `-NEAR` cut-outs | `khc_window`, `khc_window_slit`, `khc_torch`, `khc_torch_b`, `khc_spout` (stone feathered at the edges, to lie on any masonry) |
| | `-WALK` cut-outs | `khc_banner_{1,2,3}` (cloth only, the emblem's holes filled) |
| | `KHC-KH-LIQUIDS`, `-PLATFORMS` | `khc_lava` 8 × 4 (surface + body, `WaterFx sea`), `khc_lava_deep` 8 × 2, `khc_lavafall` 2 × 4 (stacks; `sea`), `khc_splash` (`foam`); one-way `platform.khc_stone_ledge` 3 × 2. The lava and the swamp water are graded to what the concepts show of them (41 616 lava px under the arches, 211 330 water px) |
| Mire Far / Middle / Fore | `KHC-KH-MIRE-*` | `khm_far`, `khm_middle` (bands), `khm_fore_{1..4}` (reeds left and right, a stump, lily pads; the inner two repeat every 34 m) |
| Mire Near | `-NEAR` | `khm_near_tree` (with its long limb, no face), `khm_near_lantern`, `khm_near_tree_b` (feet faded: the concept hid them behind vines) |
| Mire walk | `-WALK` | Front `khm_bank_{1,2,3}`; Back `khm_bank_{1,2,3}_back`; one-way `platform.khm_trunk`, `platform.khm_round`. Each bank and what stands on it is one piece with two tops: the bank's (the ground) and the trunk's or the round ledge's (one-way) |
| Mire library | `-LIQUIDS`, `-PLATFORMS`, `-WILD-PIECES` | `khm_water` 8 × 4 (`sea`), `khm_water_deep`, `khm_mirror` 8 × 4 (`WaterFx mirror`, tint from the concept's water); `platform.khm_planks_{l,a,b,r,ra}`; `khm_swamp_tree`, `khm_lily_pads` |
| Wood Far / Middle / Fore | `KHC-KH-WOOD-FAR-B` (not the first roll), `-MIDDLE`, `-FORE` | `khw_far`, `khw_middle`, `khw_fore` (bands) |
| Wood Near | `-NEAR` | `khw_near_trees` (the two huge trees and the left lantern touch: one piece), `khw_near_lantern` |
| Wood walk | `-WALK` | Front `khw_path` (36 m, right edge faded into the ground past the frame); Back `khw_back` (the path's moss behind the feet and the stumps), `khw_ledge_{1..4}_body`; one-way `platform.khw_ledge_{1..4}` |
| Wood library | `-PLATFORMS`, `-WILD-PIECES` | `platform.khw_limb_{l,a,b,r,ra}`, `platform.khw_root_step`; `khw_tree`, `khw_stump`, `khw_lantern`, `khw_mushrooms`, `khw_gravestone` |

**Modules that join to any length** (the limb and the plank walk): `L`, then `A B A B …`, then `R` after a B
or `RA` after an A — lengths L + 2n + R (limb 3 + 2n + 4 m). `kh_dress.run(m, "platform.khw_limb", x, n, h)`.

**Sizes of the free pieces.** A free sheet paints each piece at whatever fills its cell, so one scale per sheet
made a gravestone as tall as a tree. Each is fitted: the lantern pole to the Mire's in-place pole (5.97 m), the
masonry by its stone courses (below), the rest to what the maps want — tree 12 m, swamp tree 11 m, stump 2.4 m,
mushrooms 1.2 m, gravestone 1.6 m, lily pads 3.6 m wide, limb and plank walk 10 m, root step 4 m, stone ledge
3 m, hoarding 6 m, gateway 6 m tall, tower 12 m, swamp/lava surface 1.5 m, lava fall 2 m wide, splash 4 m.

## The law, measured (printed by every run)

- **Key.** Every in-place run keeps 100 % of its crimson and of its violet paint (`key_check`).
- **Danger colour.** Repainted to the colour around it, counted per run and per piece. In-place runs: castle
  1618 / 47 / 1851 / – / 2156 px (far, middle, near, walk, fore), mire 94 / 1303 / 642 / 255 / 233, wood
  498 / 3419 / 831 / 874 / 3228. The free sheets' sprigs (hue 305–6°, the darker pinks too): tree 19 471,
  lantern pole 6 830, stump 1 931, swamp tree 1 922, gravestone 590, limb 530, mushrooms 458, plank walk 277,
  root step 240, stone ledge 38 px. The castle's pieces lose only the vines' own hot pink (72–506 px each).
  **Kept as painted: the castle's banners** (6882 pink-leaning px in the Walk run; hue ≈ 338° against the vines'
  331°, darker: V ≈ 0.45 against 0.50). They are crimson by the lead's ruling; if the owner reads them as vines,
  shift them toward red (one line in `District.__init__`).
- **Tops are the lightest thing around them.** Every ground cap against its body: castle 0.59 / 0.25, rock
  0.59 / 0.26, mire 0.48 / 0.23, wood 0.64 / 0.28 (cap / body p95). Every ledge against its own paint below and
  the concept around it (fire and lava light left out): see the `law` lines; a LOW cap gets a light line along
  its top, kept by code (castle ledge 1 and the dais).
- **Only walls block.** Every piece is a Decoration tile (no collider), a one-way Platform tile or a Ground fill.
  The kit maps' ground is a hidden solid under the painted walk (`draw: none`); the castle map's one wall is a
  hidden solid tagged `wall` under the wall-block tower (`castle_colliders.jpg`).

## Pictures (`Docs/_handoff/kh-kit/`)

`{castle,mire,wood}_opening_vs_concept.jpg` (the engine's opening screen beside the concept's, same size),
`{…}_east.jpg` (a screen east), `{…}_overview.jpg` (the whole map), `castle_colliders.jpg`, and
`kit_{castle,mire,wood,library}.jpg` (every exported piece on a dark ground, its name and size in metres).
The yellow ring in the captures is the capture tool's goal marker.

## What the paintings could not give

- **Tops the frame cut** (the castle's tower and great wall, the cauldron's chain, the Wood's trees): they fade
  out over 1.2 m. The kit maps are a screen tall (the castle's 24 m), so this barely shows; a taller map needs
  real tops — walls carry on with `khc_wall_block` and `khc_battlement`, but there is no painting of the huge
  trees' crowns.
- **The Mire's far water.** The concept's water reaches back to the middle trees; the runs took it away and the
  liquids sheet paints near water only, so the Sky plate's mist shows between the banks and the middle distance,
  with a faint level line on the right. A far water band would need a picture (or `khm_water` laid on a far layer).
- **The lava fall** is a straight column; the concept's pours from the dragon's mouth in a curve.
- **Masonry at one stone size.** The wall block is 3.6 m at the Near wall's stone size: too small for a seamless
  4 m module with its overlap, so the masonry pieces are drawn 1.26 × bigger than the in-place wall's stones.
- **The root step** arches: its crest is 45 % of its 4 m; its one-way top spans all 4 m.
- **Water level.** The concept's water lies 2.8 m under the Mire's banks; L1 wants it flush with them (the
  dressing will follow the greybox).

## Caveats for KNOWLEDGE.md (symptom → rule → why)

1. **A strict magenta key with a hole rule erases dark crimson.** `vk_castle.magenta_strict` drops a pixel whose
   green is under 0.55 × min(red, blue) as "magenta between strokes"; the castle's banners (≈ 0.6, 0.1, 0.2) are
   exactly that. Rule: for a palette that owns crimson and violet, key by distance to #FF00FF alone, un-mix the
   edge, and print what the key kept (`kh_kit.key_strict`, `key_check`). Why: a hole test cannot tell dark
   crimson from magenta seen through a stroke.
2. **The walking line from the fighters: a plain picture difference is fooled.** Comparing the concept with the
   Walk run (fighters painted out) found the feet 10–60 px too low: the run repaints the stone under the moss and
   the concept lights it with lava. Rule: find the boots — near-black rows inside the light moss band, from the
   moss's top down, ending at the first two empty rows (`walking_line`). Why: the moss is the one band where a
   fighter's dark boots stand out from both pictures.
3. **The fighters' sink is not a ledge's.** The ground shows a deep three-quarter top (feet 8–11 px into the
   moss); a ledge shows a thin one. Cut at the fighters' depth, the ledges' platform bands fell under their moss
   (caps 0.17–0.22, darker than the stone). Rule: a ledge's line sits at most 3 px into its moss.
4. **Measure a floating ledge on its own moss, the ground on the lowest run.** The first moss from the top under a
   floating ledge is the ledge's; the moss of the lowest solid run is the ground's. Using one for both put the
   castle's ledge bands on the bridge. Rule: `moss_top` for ledges, `ground_moss_top` for the ground, the
   district's ledge ranges bridged.
5. **The moon finder took a ghost.** The brightest green-ish pixels of a concept include the cyan ghosts. Rule:
   pale green (green over blue and red) and the largest blob.
6. **A smoothly filled hole shows where the hole was.** A blur fill of the lifted moon would read as a blank patch
   in every district that hangs its moon elsewhere. Rule: refill with the plate's own clouds from beside it,
   shifted and matched to the ring round the hole.
7. **A piece cut by a band leaves fragments and a seam.** Taking a ledge's walkable band out of the Walk run left
   thin strips above and below it as separate pieces, and in the engine a dark line where band and body met (both
   cut rows resampled half transparent). Rule: one piece per owner (ledge, bank) and the band 3 px deeper than the
   hole it leaves.
8. **A broad colour test meant for sprigs recolours violet stone.** Hue 290–360 caught the castle masonry's
   purple courses (44 000 px of the wall block). Rule: the sprig test is for scenery, platforms and terrain
   bodies only, from hue 305; masonry takes the vines' own hot pink only.
9. **A free sheet is not one scale** (see Sizes above): fit each piece to its in-place twin or a stated size.
10. **A band's foot is a ruled line.** Far and middle bands end in a straight edge where the run stopped; a
    near piece whose foot the concept hid ends flat in mid-air. Rule: fade a band's foot over 1 m and a flat-cut
    foot over 0.6 m.

## Open

- **Part 2** — dress L1, S1, H1, X1 and B1 once the greyboxes land (`kh_dress.py` is ready: sets, kit places,
  modules; the dressing adds no collider: Decoration art over the greybox, which keeps its shapes).
- For the lead/owner: the banners' hue; the free pieces' sizes; the root step's width; the masonry's stone size;
  the far water of the Mire.
- The kit maps are dev maps; no pool deals them.

## Checks (on the final kit, scratch HOME, one at a time)

`dotnet build Fableland.csproj`: 0 warnings, 0 errors. `MapCreation/MapContentCheck`: OK (4605 checks, 441 tile
kinds; the three kit maps sealed, built and probed: castle 91 objects · 17 shapes, mire 64 · 25 (+175 terrain),
wood 40 · 25 (+432 terrain); every `WaterFx` kind compiles). `MapCreation/ObjectEditorCheck`: OK (111 checks).
`MapCreation/ColliderStudioCheck`: OK (27 checks). `Run/RunWalkCheck`: OK (2163 checks, 8 worlds).
`Testing/TestingCheck`: OK (90 checks).

## Part 2 — the five maps dressed (v0.17.14 →)

**Kit changes the lead asked for.** A LOW ledge cap lifts its own moss (a gain on its top band, full over six rows
and fading over five) instead of a drawn line: castle ledge 1 0.30 → 0.49, the dais 0.31 → 0.45. The lava fall is
three pieces from the liquids sheet's column, cut to a stream with ragged feathered sides (sines periodic over its
4 m, so they meet): `khc_lavafall_top` (1.2 m at the mouth), `khc_lavafall` (1.35 m, stacks), `khc_lavafall_foot`
(widening to 1.9 m), hung from `khc_spout_front` (its `mouthMeters` in the set), `khc_splash` where it lands. The
Mire's back water (`khm_back_water`, a layer "Middle Water" at the Middle's parallax, under the middle trees): the
concept's own water from its row 556 to 806, filled from around it where banks, stumps, vines, ghosts and fighters
stood, repeating every 34 m.

**The fine-grained sheets** (`KingdomOfHorrorMaps.gdd` §4.3), all seventeen, cut as Library pieces, each fitted to a
size (`kh_kit.VARIANTS`): `khw_tree_2..10`, `khm_swamp_tree_2..10`, `khm_stone_1..6`, `khm_reeds_1..3`,
`khm_flat_stone`, `khm_low_rock`, `khm_mushrooms_2/3`, `khm_lily_flower`, `khm_swamp_grass`, `khm_hanging_moss`,
`khw_stump_2/3`, `khw_log`, `khw_root_arch`, `khw_grave_2..12`, `khw_lantern_2/3`, `khw_lantern_iron`, `khw_candles`,
`khc_wall_block_2..7`, `khc_window_arch/round/slit_b/barred/shutter`, `khc_banner_4/5`, `khc_torch_c/d`, `khc_chain`,
`khc_spout_side/front`, `khc_cauldron_chains`, `khc_brazier`, `khc_bridge_section` (and its `khc_bridge_face` /
`khc_bridge_parapet`, parted at its deck), `khc_bridge_pier`, `khc_balcony`, `khc_keep`, `khc_corner_turret`.

**Decoration twins.** Every one-way Platform tile has a Decoration twin (`deco.<code>_<name>` for
`platform.<code>_<name>`, under `KingdomOfHorror/Decoration/`): the same picture with no collider, which is what a
dressing lays over a greybox's one-way.

**One realm, its districts' sets (data, no switch).** The Castle's kit is now in the castle district's set (`hc`,
`Medium` "HC"); the Mire's, the Wood's and the sky in the Hollow's (`kh`); `ground.khc_rock` stays in the Hollow's,
so a climb (From Mire to Gate) is the Hollow's map. `TileSets.Info.Realm` ("Hollow Castle" for `kh` and `hc`) lets
one realm's sets share a map; `MapContentCheck`'s purity rule compares realms. A map's theme still follows the set
most of its cells come from (`MapRealm.Of`): The Hollow Yard's ground is the castle's, so it plays the Hollow
Castle's theme ("district hc high-ground").

**Dressing** (`dress(m, key)` in `Tools/realm_maps/build_kh_maps.py`, helpers in `kh_dress.py`): the district's sky,
far and middle behind the battlefield (`back_sets`, the set moved so its walking line meets the map's floor; the sky
stays the screen's), structure on layers of their own (Decoration only), the greybox's one-ways, water and lava
`draw: none`, its ground swapped cell for cell, the foreground last. Every map was checked unchanged: the same
battlefield objects (only `draw: none` added), the same cells, the same Vine Zone.

| Map | Its kit | What it uses | Pictures (`Docs/_handoff/kh-kit/dressed/`) |
|---|---|---|---|
| The Hollow Yard (H1) | the Castle | castle sky, far towers, viaduct; the concept's tower (west) and great wall (east), two turrets, the cauldron on three chains over the channel; yard, towers and bridge in `ground.khc_walk` (wall-block variants, windows, a torch on the towers' faces); the bridge's face before the fighters and its parapet behind; a gateway arch behind each tower's passage; the wall-walk of five bridge sections; balconies for the four hoardings; two banners under the walk; braziers; the channel's lava; the fall from a front-view spout; the castle battlement in front | `kh_hollow_yard_whole.jpg`, `_play.jpg` (the bridge's vine and the fall), `_yard.jpg` (the west yard) |
| The Drowned Path (L1) | the Mire | the Mire's sky, far castle, middle trees and its back water; the concept's huge tree (west) and crooked tree (east), four swamp-tree variants and the lantern pole on the banks; the banks and beds in `ground.khm_bank`; swamp water in each gap, flush with the banks and behind them; the five limbs drawn on their one-ways (`deco.khw_limb_*`, lengths fitted), root steps on the two root one-ways; reeds, a low rock, lily pads and a lily at the water's edge; the Mire's reeds and stumps in front | `kh_drowned_path_whole.jpg`, `_play.jpg` (the gate's vine under the limbs), `_west.jpg` (the spawn's bank) |
| The Hanging Wood (S1) | the Wood | the Wood's sky, far castle on its rock, middle trees; the concept's two huge trees and lantern at the west; four faceless tree variants, two lanterns, graves, stumps, a log and candles along the three flats (the haunted trees are the game's own); the path and the trees' mounds in `ground.khw_path`; the root step, the three limbs over the trees and the 4 m plank drawn on their one-ways; the wood's roots in front | `kh_hanging_wood_whole.jpg`, `_play.jpg` (the middle tree under its limb), `_west.jpg` (the spawn and the first tree) |
| PumpKing's Castle (B1) | the Wood (arrival, terraces), the Castle (the rest) | the castle's sky, far towers and viaduct; faceless trees and a grave on the arrival strip, a lantern on each riser; the strip, the west wall and the terraces in `ground.khw_path`, the old ramp blocks swapped for the Wood's own `ground.khw_slope` (same 4 × 4 block, same collider); the bailey, the gatehouse, the tall tower and the keep's wall in `ground.khc_walk`; curtain walls of wall blocks with battlements and three variants, the keep's cone roofs rising over them, a corner turret, a gateway arch behind the gate's passage, banners, braziers, windows and a torch on the towers' faces; the kit's timber hoarding laid over each old plank (they keep their colliders) and a balcony beside the top one; the wood's roots in front. Built by `_castle_dress`, a 1 m edit after the gatehouse in `build_maps.py`; the old Dark Wood pictures are gone, its bramble (a soft volume, a collider) stays as drawn | `horror_pumpkings_castle_whole.jpg`, `_arrival.jpg`, `_gate.jpg` (the gate's vine under the gatehouse), `_tower.jpg` (the ladder of hoardings) |
| From Mire to Gate (X1) | all three, by where the player stands | the Wood's sky, far castle on its rock and middle trees over the whole climb; the mire (x < 22): banks and beds in `ground.khm_bank`, water in its two gaps, swamp trees, reeds; the wood (22–46): path and mound in `ground.khw_path`, faceless trees, a lantern, a grave, mushrooms, the root step, two limbs and the plank drawn on their one-ways; the castle (46–72): the rock in `ground.khc_rock` (the Hollow's set: the map stays the Hollow's, at sea level), the outer wall in `ground.khc_walk` (60 cells) with its battlement, a slit window and a banner, a gateway arch behind the gate's passage, balconies for the inner hoardings, a turret at the rock's edge and the keep rising behind the wall; the wood's roots in front | `kh_mire_to_gate_whole.jpg`, `_play.jpg` (the wall, its gate's vine, the plank up), `_mire.jpg` (the spawn in the mire) |

The kit maps are named by the scheme now ("Hollow Castle · Kit: the Castle", "… the Mire", "… the Wood"); the
Mire's kit map shows its back water.

### What could not be dressed, and why

- **The game's own obstacles** (vines, haunted trees, pumpkins, souls) keep their greybox drawing, as the brief says.
- **Old tiles that carry colliders stay as drawn where nothing covers them:** PumpKing's Castle's bramble (a soft
  volume) in the arrival corner. Its planks and balcony are covered by the kit's timber; their colliders are theirs.
- **No near-water mirror in The Drowned Path or From Mire to Gate:** the gaps are 3–4 m and the mirror module is 8 m;
  laid there it would mirror over the banks. The water lies behind the banks, flush.
- **The far layers cannot take turns by district:** at parallax 0.06 a far layer moves 2 m across a 72 m map, so
  From Mire to Gate shows the Wood's far castle and middle trees over the whole climb.
- **Big plain masonry:** PumpKing's bailey is a solid block 60 × 24 m of one masonry (its cells go down to the floor);
  the variants sit on the curtains and towers, not on it. The Hollow Yard's bridge cells show their masonry through
  the bridge face's arch above the lava.

### Caveats for KNOWLEDGE.md (Part 2)

11. **A layer inserted before the battlefield re-deals its Vine Zones.** `RuleResolver` seeds each zone's stream with
    its layer's index (`zone:{LayerIndex}:…`); dressing puts the sky, far and middle before the battlefield (as the
    greybox hand-off asks), so a seed deals other vines than it did on the greybox. KhMapsCheck still proves every
    seed (3179 → 3178 checks: one seed deals one vine fewer). Rule: prove reach after dressing, never before only.
    Why: the index is the layer's place in the list, not its identity.
12. **A set laid on a map whose floor is not its concept's floor rides high or low.** The set's walking line is
    `walkMeters` under its start screen's top; on The Hollow Yard (a 4 m drop, the concept's 6 m) the castle's
    foreground battlement hid the bridge. Rule: `kh_dress.sets` moves the set so its walking line meets the map's
    floor — all but the sky, which is the screen's.
13. **A plate's stretched margin shows when a tall map's camera climbs.** The sky plate's top 3 m were its top row
    stretched; moved or climbed, they read as streaks. Rule: reflect the plate's own clouds into its margins.
14. **Dressing a one-way needs a picture without a collider.** A Platform tile laid over a greybox one-way adds a
    second collider; the kit exports a Decoration twin of every platform for that.

### Checks (Part 2, on the last commit's tree; scratch HOME, one at a time, the boss check alone at the end)

`dotnet build`: 0 warnings, 0 errors. `MapCreation/MapContentCheck`: OK (5450 checks, 548 tile kinds; "district hc
high-ground"). `MapCreation/KhMapsCheck`: OK (3178 checks, unedited; see caveat 11). `Obstacles/ObstacleCheck`: OK (304).
`Run/RealmCheck`: OK (44). `MapCreation/ObjectEditorCheck`: OK (111). `Testing/TestingCheck`: OK (90).
`Run/RunWalkCheck`: OK (2142 checks, 7 worlds). `Bosses/BossFightCheck` (alone): OK (500 checks, 13 bosses).

### Open (Part 2)

- For the lead or the owner: the far layers of From Mire to Gate (the Wood's over the whole climb); the bramble's old
  art in PumpKing's Castle; variants on the bailey's foundation; the music of PumpKing's fight is now the Hollow
  Castle's (its cells are mostly the castle's), as the lead asked.
- The vines', trees', pumpkins' and souls' sprites are another session's.

**The run check's castle, by data (the lead's note after v0.17.14).** `RunWalkCheck`'s retired-world walk calls a
dealt map a castle map when its realm (`MapRealm.Of`) carries the castle's medium (the one a Kingdom set carries,
read from `TileSets`), not when it is the one id `hc`. `MapRealm.SelfTest` gains four probes: a map mostly of the
painted castle's stone (with the Hollow's Vine Zone) is the castle's; a climb mostly of the Mire's and the Wood's
ground is the Hollow's; the Hollow and the Castle share one realm; Loong's Nest and Cloud Court do not. On this
branch the walk plays `kh_hollow_yard` as HC and `kh_mire_to_gate` as KH (RunWalkCheck OK, 2142 checks;
MapContentCheck OK, 5450; RealmCheck OK, 44).
