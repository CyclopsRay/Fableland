# Hand-off — `vk-maps` (the Vanilla Kingdom's ten designed maps, with their art)

Branch `claude/vk-maps-5e5338`, cut from the integrator at `f2b9a44` and fast-forwarded to v0.14.5
(`798b952`) before anything moving was built. Commits are unversioned, one map per commit; the
integrator applies the version trio, `KNOWLEDGE.md`, `Migration.md`, `HANDOFF.md` from this file.
The task (owner, 2026-11-30): "let's put our map design into the game … Make sure all the maps from
Vanilla kingdom is no longer my previous handcraft maps."

## What landed

**Ten maps** in `Maps/vk_<name>.json`, every VK band and the boss covered by designed maps only:

| # | Map | Band | Size (m) | Commit |
|---|---|---|---|---|
| S1 | Sunset Beach `vk_sunset_beach` | sea-level | 72 × 30 | `3d11381` |
| H1 | Windmill Hill `vk_windmill_hill` | high-ground | 56 × 40 | `04e9da9` |
| L1 | Fishermen's Row `vk_fishermens_row` | low-ground | 60 × 24 | `49a7bff` |
| B1 | Castle Sea Wall `vk_castle_sea_wall` | boss (LV4) | 60 × 30 | `1010953` |
| S2 | Harbour Quay `vk_harbour_quay` | sea-level | 68 × 32 | `8d4a492` |
| L2 | Market Day `vk_market_day` | low-ground | 60 × 26 | `6f27010` |
| L3 | Pomegranate Orchard `vk_pomegranate_orchard` | low-ground | 60 × 24 | `f76b732` |
| H2 | Bell Terraces `vk_bell_terraces` | high-ground | 60 × 42 | `46ffae0` |
| H3 | Arcade & Canal `vk_arcade_canal` | high-ground | 60 × 35 | `24fa3f2` |
| B2 | The Royal Garden `vk_royal_garden` | boss (LV4) | 60 × 30 | `0f4463c` |

**The old maps are retired** (the commit after B2; the content check's VK line now reads "39/39 · own
maps for 3/3 bands · boss arena: Castle Sea Wall", and every one of the 46 shipped maps is dealt in an
outer world): the eleven of `VanillaKingdomMaps.gdd` §1
(`beach_sea_level`, `beach_low_ground`, `beach_high_ground`, `beach_boss_arena`, `seashore`,
`seashore_1/3/4/5`, `harbour_town`, `castle_sea_wall`) and the ten greyboxes (`Maps/Dev/vk_*_greybox.json`;
`build_vk_greyboxes.py` can still write them from the blueprints for design work). VK's row left
`Tools/realm_maps/build_band_maps.py` (rerun: every other realm's maps came out byte for byte). The
two v0.13.2 builders now write to `Maps/Dev/` if ever rerun (`build_harbour_map.py`,
`build_castle_wall.py`). The Arena scene's debug map (F5 on `Arena.tscn`) is `vk_sunset_beach.json`
(was `seashore.json`); the VFX gallery's default list names it too.

**How it is built:** `python3 Tools/realm_maps/build_vk_maps.py [S1 H1 … | vk_sunset_beach …]` (use
`/opt/homebrew/bin/python3`: numpy). One function per map, read top to bottom as the design: terrain
on the 1 m grid (`ground`), the art objects in draw order, motion and behaviours, markers, events.
Every goal, nest and perch stands on what the art holds — a kind's socket (`at_socket`) or a
collider's measured top (`span`) — never on a typed number beside it. Rebuilding reproduces every map
byte for byte. Open questions Q1–Q5 of the GDD were taken as proposed (columns are screens; tsunami
after 25 s of calm; 2/3/3/2; fruit hurts foes only; castle maps built for BOSS PumpKing).

Two builder techniques the earlier builders did not have:
- **Backdrop pieces are objects** on their parallax layers (`lay_backdrop`), placed where
  `backdrops.lay` would put their tiles. A tile cannot start left of its layer's west edge, so a
  plate composed around a spawn less than ~19.5 m from the west edge was pushed east and the screen's
  west part showed the bare canvas; an object needs only its pivot inside the layer. `WaterFx` comes
  along (an adapter is drawn as its tile). A layer whose piece would still fall west of the edge is
  moved east as one (printed), and a map whose nearer plate would show its cut edge moves its spawn
  in instead (B2: the terraces widened).
- **Hidden helpers** (engine, `MapObjectArt.IsHiddenHelper`): a greybox shape with
  `Props {"draw": "none"}` collides but is not drawn in play; the editor still draws it;
  `render_map_preview.py` skips it unless `--colliders`. Used for the water under painted seas and
  canals. Near water is the harbour's mirror piece on a front layer (`near_water`).

**Pictures:** `Docs/VanillaKingdomMaps/maps/<id>.jpg`, one sheet per map (overview plain and with
colliders, the start screen, the key reaches), all sent to the owner. Made with `MapObjectShots`
(40-QA.md) in a window under a scratch HOME.

## Compact variants (owner, 2026-12-01: "For map you may copy and edit. Keep all the variants then I'll choose.")

The four maps that grew for the art stay exactly as they are; each has an edited copy at the design's
size, its own map in the pool (same band, goals and tags) until the owner chooses. Pictures, each pair
side by side: `Docs/VanillaKingdomMaps/maps/variants/<id>_pair.jpg` (sent to the owner).

| Variant | Size (m) | What changed |
|---|---|---|
| `vk_harbour_quay_compact` S2 | 64 × 32 | the lighthouse is `vk.lighthouse_small` (75 %: rock 9 m wide) on a rock shelf 3 m under the quay, so its rock top (5.7 m) and gallery (8.1 m) stand about where the full one's do; the harbour water runs over the shelf |
| `vk_market_day_compact` L2 | 56 × 26 | no piece smaller: the stalls stand shoulder to shoulder, the tub trees between them, the narrow house at the east end |
| `vk_bell_terraces_compact` H2 | 56 × 38 | `vk.bell_tower_small` (60 %, 16.2 m: ledge 10, eave 13.4, dome 16.2 above the piazza) and no cypress lifts — the well beside the tower is the step (its roof 12.5 m, the belfry 19 m: one jump); cypresses at the foot as designed; gulls at 20–26 m. This one copy answers both "closer to the design's size" and "a shorter tower that reaches its belfry without the lifts" |
| `vk_royal_garden_compact` B2 | 52 × 30 | the design's 5 m terraces with the sides swapped: the player's terrace is the east one and the boss holds the west terrace and west arch (the Garden set's castle headland needs a spawn at least 8.6 m in from the west edge) |

New kinds, made by `python3 Tools/map_objects/scale_kind.py <kind> <scale> <name> ["Display name"]`
(the art resampled with premultiplied alpha; every pixel measure — pivot, colliders, sockets, parts,
motion amplitudes — scaled; angles, periods and behaviour numbers kept; the copy joins its original's
family, so the catalogue files it with no edit): `vk.lighthouse_small` (×0.75),
`vk.bell_tower_small` (×0.6, its bell part and toll trigger with it). The originals are untouched.
After adding pictures, `Godot --headless --path . --import`.

Checks with the variants (scratch HOME): build 0 warnings; content 3404 (catalogue 106 kinds in 78
families; coverage VK 39/39; 50 shipped maps all dealt), run 2163, boss 298, testing 90, editor 90;
content again after S2 compact's water reached over its shelf: 3405.

## The maps, fitted to the art (where they differ from the GDD)

- **S1** — as designed. The sea is the Beach set's painted sea; its shelf steps down a metre at a
  time under a hidden volume (surface −0.8), foam at its edge, mirror water over it, the breakwater on
  the seabed. Lounger seats 1.41 (crab-safe), tower deck 6.0 / roof 10.6 (above the wave's 9 m),
  palm crowns 6–10, five clouds drifting ±2 m / 10 s out of step. Tsunami: 25 s calm or 5 s at the
  waterline, from the east, safe above 9 m, 20 s cooldown.
- **H1** — the hill is two 3 m grass steps (foot · terrace · plateau 6 m: no slope art exists) instead
  of 1:2 slopes; the mill's balcony is the art's (16.3 m: claim, protect, the wonder point), the hub
  20.9 m; sails turn clockwise at 20°/s, a claim rides each tip; cypresses on the plateau's edges lift
  to 21 m; umbrella pines and miller's huts at the foot.
- **L1** — the washing lines came with their own posts, so they stand in the street in the gaps
  between the houses: springboards (3 m) from the street up to the roof lane, sheets as screens; the
  roof lane is run roof to roof (gaps 3.5–4.5 m). Ridges 5.6 / 6.5 / 5.6, the pergola 7.4 m. Crab
  pots are the crab nests and the destroy targets. The Town set's front pieces (a boat, a palm) are
  left out (they stood in the street).
- **B1** — the v0.13.2 castle art as rigged kinds (solid: a wall map), the parapet behind the walk,
  the arcade under it (the walk 2 m thick, so the arches open on the sea), sea-thing variants at 0.6
  parallax. Tower balcony 7.9 (designed 9) and annex top 6.2: perches one hop apart (5.3 m).
- **S2** — 68 m wide (three boats and the 12 m lighthouse rock need the room). The crane's net runs
  its kind's four stops on a 20 s loop (this copy's `PartMotions`; the trolley follows): rests on the
  quay, lifts to 5.75 m under the jib, lowers onto the fishing boat's deck 1.5 m below the quay. Boats
  bob out of phase; claims ride the crow's nest (8.6 m, designed 9) and the fishing boat's cabin. The
  lighthouse rock stands on the seabed: its top 5.6 m, the gallery 8.8 m (designed 11).
- **L2** — 60 m wide (stalls 5.6 m, the fountain 10 m). Awnings throw you to 12 m; the dish 5.0 m
  (designed 4); the jet an upward current to 14 m with a claim at its top; balconies 5.1 / 4.5 m.
- **L3** — the farmhouse brings its own tree on its west side, so the four orchard trees stand two
  each side; pitched roof 6.6, terrace wing 4.3, dovecote 8.5 m; crowns are sky cover; trunks shake
  down three fruit (15 s).
- **H2** — terraces step 3 m (the stair art rises 2.9 m: foot 0 · 3 · 6 · piazza 9) instead of 4 m;
  the bell tower art is 27 m tall (ledge 25.75, eave ring 31.3, dome top 36 m), so the map is 42 m
  tall and a cypress either side of the tower is the lift from the piazza to the belfry; a flat
  cottage on each upper terrace stands for the "house built into the terrace" (no such art); pergolas
  on the lower terraces bridge to the upper ones.
- **H3** — the colonnade is one storey (gallery 4.8, balustrade 5.9): the west is the low hiding side,
  its orange trees on the gallery; the east is the tall side (3-storey house: 4.5 / 8.6 / 14 m;
  pitched house: 5.1 m, ridge 13.9). The canal is 16 m with the 12 m bridge in its middle (deck flush
  with the plazas); the 2 m open at each end is where you fall in and climb out up two steps.
- **B2** — 60 m wide with 11 m terraces (the Garden set's castle headland is composed for a spawn at
  least 8.6 m in; with the GDD's 5 m terrace it had to be moved and its cut edge showed). Gazebo ring
  7.1, dome top 11; hedges 2.5; rose arches 4.9; perches the east terrace and the east arch, 14 m apart.

## Checks (scratch HOME; build always 0 warnings, 0 errors)

| After | content | run | boss | testing | editor |
|---|---|---|---|---|---|
| f2b9a44 (before the fast-forward) | 2932 | — | — | — | — |
| S1 | 3267 | 2140 | 298 | 90 | 87 |
| H1 | 3322 | 2146 | 298 | 90 | 87 |
| L1 | 3384 | 2152 | 298* | 90 | 87 |
| B1 | 3445 | 2169 | 298 | 90 | 87 |
| S2 | 3508 | 2175 | 298 | 90 | 87 |
| L2 + L3 | 3615 | 2187 | 298 | 90 | 87 |
| H2 + H3 (+ the first B2) | 3778 | 2216 | 298 | 90 | 87 |
| B2 + the eleven old maps and the greyboxes retired | 3178 | 2128 | 298 | 90 | 87 |

\* one timing line ("prison takes sides: the player runs 8.9 m/s") failed while window pictures were
taken alongside; alone it passed. Run the checks with nothing else on the machine.

## Caveats (for KNOWLEDGE.md: symptom → rule → why)

- **A backdrop laid as tiles is pushed east when the spawn is near the west edge.** Symptom: S1's
  sky and sea filled only the east two-thirds of the screen; the west showed the canvas colour.
  Rule: lay backdrop pieces as objects (`build_vk_maps.lay_backdrop`), or keep the spawn at least
  half a screen plus the plate's margin (~19.5 m) from the west edge. Why: a plate is authored where
  it lands on the start screen, which for a spawn near the edge is left of the layer's origin;
  `backdrops.lay` clamps a negative column to 0, and at parallax 0.02 the error never scrolls away.
- **A nearer backdrop plate shows its cut edge if moved.** Symptom: B2's castle headland (parallax
  0.2) had to move 4.9 m east to keep its pivot in the layer, and its painted-off left edge stood in
  the start screen. Rule: give such a map its spawn far enough in (the builder prints any move);
  move a layer only by what no one will see. Why: a plate is painted to be cut by the screen's edge.
- **A greybox shape is drawn in play.** Symptom: water under painted art showed as a flat blue
  polygon. Rule: a helper under art carries `draw: none`. Why: a kind without a picture is drawn from
  its colliders so greyboxes can be played; art maps need the opposite.
- **Checks that time physics fail under load.** Symptom: the boss check's Black-Prison speed line
  failed once while `MapObjectShots` ran in a window. Rule: run the headless checks alone.

## Open items

- **The run check does not walk the claim points** (the engine hand-off's open item): not built — a
  reach walker over drawn colliders, moving parts and each kit's jumps is its own piece of work. The
  builder's reaches were planned by the GDD's §2.1 budget and photographed (each sheet).
- No terrace or VK grass ground art: H1, H2, B2 and L3 stand on `ground.grass` / `ground.vkc_walk`
  blocks (the art session ran out of credits for them).
- The Orchard backdrop shows a second sun once the camera leaves the start screen (a Far piece
  carries one that drifts from the sky's) — the art kit's.
- Saves from before this change that stored a retired map's path for a node (if any) would no
  longer find it — worth a look by whoever owns the save format.

## Open questions for the owner

- Which of each pair to keep (S2, L2, H2, B2: as built or compact) — both are in the pool until then.
- Ground art: a grass and a terrace ground may come from the last 80 Tripo credits; until then the
  maps keep `ground.grass` / `ground.vkc_walk`.
