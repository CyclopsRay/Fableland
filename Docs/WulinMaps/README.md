# 武林 · Three ways to fight for height

## Playable maps · 16 December 2026

The [current designs](../WulinMaps.gdd) are in the BM combat pool alongside the older maps.
In the editor, use the three area names in **Wulin 武林**. A roof or branch moves with
the landmark it belongs to. Move the mission and spawn markers separately if you reposition it.

| Map | What to try | Godot captures |
| --- | --- | --- |
| [望月楼](../../Maps/bm_wangyue_lou.json) · 68 × 36 m | Climb from the tea stall to the gallery house, back to the gable, left over the white caps to the tower and right to the crown. Cross from the gable's roof to the east court's white cap with two jumps. | [West bank](../Art/Realms/BambooMaze/shots/BM-play-S1-bank.jpg) · [Top](../Art/Realms/BambooMaze/shots/BM-play-S1-top.jpg) · [Crossing](../Art/Realms/BambooMaze/shots/BM-play-S1-crossing.jpg) · [East bank](../Art/Realms/BambooMaze/shots/BM-play-S1-east.jpg) |
| [吟竹阁](../../Maps/bm_yinzhu_ge.json) · 48 × 48 m | Start in the bamboo, then transfer to the rock and pavilion. | [Crag](../Art/Realms/BambooMaze/shots/BM-play-L1-crag.jpg) · [Pavilion](../Art/Realms/BambooMaze/shots/BM-play-L1-spire.jpg) |
| [怀松观](../../Maps/bm_huaisong_guan.json) · 36 × 72 m | Climb from the gate to the lit side of the trunk. Catch a crown while falling. | [Gate](../Art/Realms/BambooMaze/shots/BM-play-H1-gate.jpg) · [Middle](../Art/Realms/BambooMaze/shots/BM-play-H1-limb.jpg) · [Upper fork](../Art/Realms/BambooMaze/shots/BM-play-H1-crown.jpg) |

At 望月楼 the crossing check (`res://Scenes/MapCreation/WangyueCrossingCheck.tscn`, v0.22.15) drives the five
base kits with Qinggong on the map as built. The high gable's roof and the east court's white cap face each other
12.06 m apart at about 15.5 m. A single press from seven take-offs lands on the bridge, in the water or on the
west tea stall. Two presses cross both ways: the second press after 18 ticks for Pomegraknight, Pixolotl and
PumpKing, after 26 for Cleopastar and after 30–34 for Sifu, from the edge of the coyote grace. Running off any
higher top and pressing once at any moment of the fall still lands short.

At 吟竹阁, all five base kits reached the upper roof from the ground in a continuous
Qinggong trial. Jump onto the right boulder, double jump across to the left shoulder,
then use the upper sunlit seam, the wooden gallery and the west ends of the two eaves.
A single jump across the first gap was unreliable for the slower kits.

### Full arena review

| Map | Clean | DBG | Ground / flying nests |
| --- | --- | --- | --- |
| 望月楼 | [Full](../Art/Realms/BambooMaze/shots/BM-full-S1.jpg) | [Collision](../Art/Realms/BambooMaze/shots/BM-dbg-S1.png) | 5 / 7 |
| 吟竹阁 | [Full](../Art/Realms/BambooMaze/shots/BM-full-L1.jpg) | [Collision](../Art/Realms/BambooMaze/shots/BM-dbg-L1.png) | 5 / 5 |
| 怀松观 | [Full](../Art/Realms/BambooMaze/shots/BM-full-H1.jpg) | [Collision](../Art/Realms/BambooMaze/shots/BM-dbg-H1.png) | 5 / 8 |

Run `Godot --path . --resolution 1152x648 res://Scenes/MapCreation/WulinShots.tscn -- --out=/absolute/directory`
in a debug build with a window and a scratch HOME. The camera takes in the full arena at
32 px/m. Only the sky is reframed to cover this viewport. The hero stands at spawn for scale.
The scene opens DBG and traces exposed solid tops and one-way lines in mint, soft volumes
in gold. Red G denotes a ground nest and purple F a flying nest. Each dot marks the actual
spawn centre from `CombatMapBuild.EnemySpawns`. These are possible entries for waves.

### Rebuild the playable maps

1. Use the [layer manifest](../Art/Realms/BambooMaze/manifest.json) and originals in
   `ArtOriginals/`. Use `BM-S1-homes` and `BM-S1-east` for the six individual houses,
   `BM-S1-watch` for the tower and `BM-S1-trees` for the two trees. Each is cut at one scale.
   The east bank's three are mirrored in the cutter so every white gable faces west. The quay uses the
   paving from `BM-H1-front`, VK water and a submerged solid bed.
   At 吟竹阁 use `BM-L1-crag` and `BM-L1-gazebo`. Place `bm.yinzhu_pavilion` first
   and `bm.jade_crag` in front of it. The mountain covers the base of the posts.
2. Run `python3 -B Tools/realm_art/bm_objects.py` to cut the sprites, create the three ground
   faces, and write the [object catalogue](../../Assets/Objects/BambooMaze/bm.catalogue.json).
   Use `python3 -B Tools/realm_maps/build_wulin_maps.py` for placements and markers.
3. Build the C# project, import the art and run the map, goal, foreground, editor and run
   checks in [QA](../Instructions/40-QA.md), and 望月楼's crossing check. Check the frame at
   the start and the highest fork.

## Archived concept review · 15 December 2026

Let the paintings set the silhouettes, spacing and mood. Fit the playable surfaces to the approved artwork afterwards. The earlier greyboxes below are superseded for composition and remain available as movement tests only.

- **望月楼** — [The single moon arch](../Art/Realms/BambooMaze/concept/BM-S1-C.jpg) replaces the wide river studies. Retain the intimate scale of BM-INK-B and raise the arch a little. A direct crossing between the buildings takes two jumps. The bridge is open to everyone.
- **吟竹阁** — [A wider clearing](../Art/Realms/BambooMaze/concept/BM-L1-A.jpg) gives each side of the central rock and pavilion its own opening of mist. Keep the bamboo upright at the edges.
- **怀松观** — [The pine scroll](../Art/Realms/BambooMaze/concept/BM-H1-A.jpg) explores 36 × 72 m with four main boughs. Preserve the white intervals and let the crown extend out of frame.

## Archived movement studies · prototype sizes and markers only

**Design proposal · 15 December 2026.** The owner chose the feeling of [A](../Art/Realms/BambooMaze/concept/BM-INK-A.jpg) and [B](../Art/Realms/BambooMaze/concept/BM-INK-B.jpg). The layouts, dimensions, enemy mix and branch rules below are first tests. The three studies live in `Maps/Dev` outside the run catalogue. The shipped Wulin maps and boss arena stay in place during review.

**The higher you go, the more directions you have to watch.** Every landing should let you see where you could go next and where a threat could enter. A slow fighter can take the long way. A mobile fighter can skip a contested landing, change sides in the air or recover before a fall costs a whole screen. Each map should teach one of those choices.

![Three layout studies with a camera frame on each](routes.svg)

The gold frames are sample views at normal zoom. Green lines show only the traversable tops of larger objects. Red dots are candidate nests. The blue dot marks the opening position. Height is measured from the main walking line. All sizes include the six metres below it.

## 望月楼 · Choose the crossing

[S1 study](../../Maps/Dev/bm_wangyue_lou_study.json) · sea-level · 44 × 46 m · highest landing 30 m

Open on the crest of the moon bridge. The left tower rises out of frame, with warm windows under indigo eaves. The houses across the river stop at half its height. On the way up, the houses sink beneath the camera until a single gallery cuts across the moon. Keep the sky over the right bank empty.

- **Decision.** Walk over a single arch or spend a second jump to stay above it. At 10 m, the nearest roof edges are 12.25 m apart in the study. The higher galleries step back to prevent a long fall and a single late jump bypassing the crossing. Test in both directions with Qinggong, at base speed without mobility skills. Keep the bridge usable without the realm law.
- **Water.** The study uses the same liquid and real-time reflection as [Arcade & Canal](../../Maps/vk_arcade_canal.json). A single 8 m mirror spans the water below the 16 m deck with its crest 4 m above the bank. Keep the water and reflections out of the painted bridge cutout.
- **Pressure.** Ground patrols pinch the bridge from both ends. West galleries and flyers over the east roof threaten the upper transfer. Put Protect on the tower's first projecting gallery. Spread Claim and Destroy across both banks to pull the fight back down.
- **First paint order.** One coherent tower with six marked landing runs, a stone arch bridge, two house silhouettes and a quay face. Separate the distant village, moon and mountains. Use the existing water system for the river. Save minute lattice detail for the window nearest the player.
- **Reject if** a normal single jump connects the two buildings, a well-timed double jump cannot, or a player can win most encounters by staying on the top roof.

**Crossing check · 15 December 2026.** In Godot, drive each of the five base kits with Qinggong and no movement skill. Start at x = 13 or 31 m on the 10 m eaves, run toward the other bank and count the first landing. For a long double jump, try the first jump just after the feet leave the edge and the second late in the descent. At 60 physics ticks per second, the sampled second presses at 44, 49 and 51 ticks after the first all reached the opposite building in both directions. Walking from x = 12 or 32 m also cleared the bridge both ways.

The single-jump test includes running off a roof before jumping. A delayed jump from the top gallery could reach the opposite 10 m roof, and a late jump from that height could reach the opposite 5 m roof. Pulling back the high galleries and low awnings closed both shortcuts in the Pomegraknight and Pixolotl trials. Repeat the checks after fitting the actual roof art, especially if the upturned tips carry collision.

## 吟竹阁 · Choose when to leave the tower

[L1 study](../../Maps/Dev/bm_yinzhu_ge_study.json) · low-ground · 40 × 62 m · highest landing 45 m

Keep the [old Bamboo Sea Pagoda](../../Maps/wulin_bamboo_sea.json)'s central rhythm. Compress its 88 m width to bring both flanks into view. A roof every 10 m and alternating brackets halfway between make a visible zigzag. The tower sits on the forest floor. Try the little pavilion on rock from [C](../Art/Realms/BambooMaze/concept/BM-INK-C.jpg) as the silhouette of its **uppermost** tier, with no competing tower.

- **Decision.** Follow the brackets, jump directly between roofs or climb a bamboo clump and re-enter above a crowded eave. The four clumps start and end at different heights. None reaches the summit alone.
- **Pressure.** Put walkers on selected roofs and flyers outside the bracket ends. Let the player see an occupied landing early enough to switch sides. Protect sits on the second roof. Claim uses the two flanks and the crown.
- **First paint order.** One open-sided pavilion tower, left and right bracket ends, two rock shelves, short and tall bamboo clumps with different tips. Paint the canes nearly upright, 3 m across per playable clump. Use a broken brush silhouette within each footprint. Pale distant bamboo has no collision. Omit C's giant diagonal foreground canes and the old waterfall.
- **Reject if** the entire ascent can be made by holding Up in one clump, or if the fastest route never leaves the central shaft.

## 怀松观 · Save the fall

[H1 study](../../Maps/Dev/bm_huaisong_guan_study.json) · high-ground · 36 × 108 m · highest landing 90 m

The tree is wider and taller than the picture. At the foot, retain A's red gate, a short courtyard, left-hand light and the distant waterfall. Within one climb the gate disappears. Halfway up, show a massive elbow of bark, a long reach into paper mist and a few fans of needles. Above the spray, let sun and open sky dominate. Let the trunk leave the top of the map.

- **Decision.** Spend the extra jump reaching a high fork or keep it to catch a lower bough after a shove. Offset short forks and long sweeps. Let the player drop through the inside of a fork to intercept a threat below. Use a different branch silhouette in each camera view so a player can judge how far they fell.
- **Proposed exception to [the current pine rule](../Art/RealmStyleBible.md#4-wulin-武林--banboo-maze-bm).** Give only the broad sunlit sections of old wood one-way tops. The eight green needle masses remain soft. The dark trunk and narrow branch tips are scenery. This lets the tree carry the whole route without making it a continuous lift. The waterfall stays distant scenery. If the pine must remain entirely soft, put the marked tops on narrow timber walks cradled in the forks instead.
- **Pressure.** Stagger threat entries by height. A flyer can rise into the open side while a walker contests the next fork. Keep one nearby catch clear. Put Protect at the 45 m fork and distribute other goals up the trunk. Time the longest return trip in Claim before accepting that spread.
- **First paint order.** A gate and wall, a continuous trunk design broken into overlapping sections at natural forks, several unequal boughs, their needle masses and a distant waterfall. Paint the whole sweep of each branch. Keep left-hand light consistent across every cut. Place a landing only on the part of the stroke that can hold a body.
- **Reject if** a fall regularly returns the player to the gate, a long climb leaves all foes below, or an objective changes location before the slowest fighter can get near it.

## Production order

1. **Start with a route.** Keep metres and marker positions in [the blueprints](blueprints.json). Build on the [Vanilla Kingdom workflow](../VanillaKingdomMaps.gdd) and [Hollow Yard lessons](../KingdomOfHorrorMaps.gdd). Reserve the outline of the landmark first. Use the 1 m grid for terrain and format 4 objects for the rest. Check each 36 × 20.25 m view with a 2 m fighter. The drafts use mostly 5 m rises, with a path through neighbouring tops separated horizontally by at most 3 m.
2. **Play both ways.** In the editor check jumps from below, drops, landing width, recovery after a missed jump and clean water exits. In Testing compare the slowest kit, Pomegraknight and a mobile kit with Qinggong on and off. [Qinggong](../Zone6.gdd#2-the-rules-of-a-place) adds a jump and scales each rise to 75%. Pomegraknight gets about 6.2 m per held jump. Try skipping a 10 m pair of rises. Zone 6 borrows the map without the law. Test the slow route there too.
3. **Prove pressure before painting.** Test the tallest middle section first. Track the active foes' heights, time until they can threaten the player, and whether a fight stalls after climbing or falling one screen. Run all four ordinary goals. A marker below the player only counts as pressure if its foe can get there.
4. **Paint one camera view per landmark for review.** Start with the bridge and lower tower at 望月楼, then the bamboo transfer, then the first great fork over the gate. Use A and B as attached references, with the measured layout and a separate scale figure. Once the first frame reads at game size, approve overlapping upper views for continuity. Keep one main dark shape, one quiet opening of unpainted paper around the leap and a warm accent. Use broad ink strokes for beams and branches, dry edges and clusters of leaves. Group tiles into a few strokes per roof. Keep the strongest light on the surfaces that catch feet.
5. **Separate by use.** Follow [the layer process](../Art/RealmRepaintPipeline.md#10-from-an-approved-concept-to-a-kit--the-layered-method-every-realm). Generate each depth separately in the same frame. Separate the sky, far mountains, middle scenery, near structure, reachable surfaces and the foreground below the floor. Keep structures and their collision together at world speed. A distant layer needs at least one view plus its vertical parallax times camera travel, with extra paint at both ends. Check the low and high camera clamps. Make the landmark as a whole design before cutting. Vary secondary objects, keeping their feet and collision consistent.
6. **Build the editor library.** Plan a BambooMaze catalogue with three area filters and shared families for roofs, brackets, stone, foliage and scenery. Each kind needs a transparent sprite, base pivot, true scale at 64 px/m, tags, collider roles, sockets and source record. Use `Tools/map_objects/objectkit.py` and refine in **Objects → Collider Studio**. Trace only the playable top, hand-correct stray leaves and upturned roof tips and drop-test a 2 m body. Keep blocking walls explicit. Save a kind once and reuse it. Attach goals to measured sockets or collider tops. Verify via the overlay, then with the overlay off.
7. **Accept each map separately.** Compare spawn, middle, upper and drop views against the approved frames. Recheck the same routes after fitting art. Require clear fighter silhouettes, no parallax seams, no hidden collisions, no painted ledges that lie about landing and no foreground over swimmers. Check all markers, including five distinct Destroy sites and Claim sites spanning half the width. Run the shipped-map goal and foreground checks, map content and the run walk on the candidate release. Retire the old maps only after their replacements pass review.

## Enemy placement needs its own test

Each draft has a spawn, two respawns, ground and air nests, Claim sites, one Protect site and five Destroy sites. Slaughter uses the nests. Crabs and gulls are stand-ins. Their weights are experiments. The [current spawn selection](../../Scripts/Orchestration/Arena/GameManager.cs) draws from eligible nests across the whole arena. A gull's nest sets a flight band. Neither guarantees that the next enemy will approach from the missing direction.

If distant spawns empty the fight, test a Wulin-only placement rule in a separate gameplay proposal. Keep authored nests and the seeded selection. Prefer the player's current and adjoining height bands, exclude unsafe arrivals, and favour an approach the last wave left open. Rotate above, below and both flanks over time. Leave a visible escape, and give attacks from beyond the frame a readable warning. Check that existing distant foes cannot fill the cap indefinitely. Keep new foe movement and spawn logic out of the art pass.

## Working files

Run `/opt/homebrew/bin/python3 Tools/realm_maps/build_wulin_studies.py` from the repository root to rebuild the three development JSON files. Edit the blueprint first. The builder replaces its three study files. The diagram is a review snapshot. A development map is outside ordinary map selection. The editor's Playtest is for movement and collision. Enemy pressure and survival require a real fight.
