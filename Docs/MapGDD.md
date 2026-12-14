# Fableland — World Map GDD

Design doc for the rogue-like meta-map (the overworld the player traverses between
fights). This is the *map layer*; the per-node content (fights, shelters, events) is
tracked separately and mostly **TODO** at this stage.

Implementation: `Scripts/Map/` (generation + view) and `Scenes/Menu.tscn`,
`Scenes/Map.tscn`. First landed in **v0.2.3**.

---

## 1. Worldview

Originally each fable's heroes lived in their own separate world inside **Fableland**.
One day a **magic turbulence** swept every fable and fused the worlds from different
storybooks together. **Pomegraknight** — guardian of her kingdom, and the starting
protagonist (others unlock on completing a run) — sets out to discover why the worlds
are now connected. Within a run she sets out alone and recruits the others in the realms she
crosses (`NODES.gdd` §3.1). On the road she meets friends and enemies and finally uncovers the
cause.

The game is a **rogue-like**. The goal of a run is to reach the **dark zone** at the
center and confront the **dark leader**: the final boss of the run's zone-6 variant, the
**Unwritten** in the Void Frontier or **Māra** in Avīci (`Zone6.gdd`, `Mara.gdd`). Reaching the center
means crossing the ring of fused worlds while the **VOID** closes in from outside.

## 2. Zones and realms

The map contains **6 zones**: five outer storybook **realms** plus the central dark zone
(`XX`). Each run picks five of the **seven** worlds in the pool (v0.17; eight from v0.11.0, six before),
keeping the home world first in a deterministic angular order. The five worlds still provide
their palette, terrain identity, foe pool, capital, and complete node roster; a *realm* is
their physical region on this run.

**The pool is every world whose combat realm is built** — a tile kit, its art, a map for
each altitude band and a boss arena (§2.2). Its order is data: a seed shuffles the list, so
a world joins at the end (`WorldDef.Pool`) and one that leaves is **retired**, never deleted
(`WorldDef.Retired`). A run records the pool it was generated from (`RunState.WorldPool`,
save version 4), so changing the pool changes which realms a *new* seed draws and never moves
a run that already exists: a save from the six-world days, or from the eight-world days,
wakes up on the same five realms, node for node.

The outer map is one connected island with a roughly circular, organically irregular coastline.
It has no detached outer islets. A static, regular pentagonal **VOID** sits near its geometric
centre; the generator derives its radius from the generated island area so it occupies roughly
**1/30** of it. The pentagon's position and orientation never vary with the seed.

Five seeded **realm-divider rivers** run from the VOID boundary to the coast. They are visibly
variable in width, never cross, and each joins both the VOID and open sea. Together they cut the
outer island into exactly five disconnected land regions: one per selected realm. The rivers are
real geographical barriers: outer-realm roads never cross them. The only detached land allowed
by the old zone-6 construction is inside the central VOID, not in the outer island.

**Every starter character has a home world, and it is always the start zone.** So the
home world is guaranteed to be one of the 5, placed at ring index 0 (top); the other 4
are random. **Pomegraknight's home is VanillaKindom (pink).** When other starting
characters unlock, they begin in their own home world. (Pixolotl is currently a
**non-starter** — recruit-only. Her home world, **The Forgotten**, has been in the pool
since v0.11.0; whether she becomes a starter there is still TBD registry #24.)

| World            | Abbr | Palette       | In the pool since | Home protagonist (v0.12.9) |
|------------------|------|---------------|-------------------|----------------------------|
| Starland         | SL   | orange        | the start | Cleopastar (confirmed 2026-12-04) |
| VanillaKindom    | VK   | pink          | the start | Pomegraknight |
| TheDeserted      | TD   | sandy yellow  | the start | — |
| Palace of LOOING | PL   | purple        | the start | — |
| Banboo Maze      | BM   | dark green    | the start | Sifu Pangda (confirmed 2026-12-04; the realm's Wulin) |
| Kingdom of Horror | KH  | danger red    | v0.11.0 — PumpKing's home; HollowCastle merged into it in v0.17 | PumpKing |
| The Forgotten    | TF   | canal jade    | v0.11.0 — Pixolotl's home | Pixolotl |
| **The VOID / dark zone** | **XX** | **black** | — | — |

**A retired world — HollowCastle (`HC`, grey).** In the pool from the start until v0.17, when it merged into the
Kingdom of Horror: one world, PumpKing's home, the swamp and the wood on its low ground and sea level, the castle on its
high ground (`Docs/KingdomOfHorror.gdd` §2). It is a *retired* world (`WorldDef.Retired`): no new seed draws it, but a
save that holds it still resolves it — its name, its colour and its run-map page stay — and wakes up on its own map, node
for node. Its fights are dealt the Kingdom of Horror's maps by altitude (`WorldDef.MergedInto`; `CombatMapCatalog`), so
its high ground is the castle; PumpKing stands in at its 4-1 and nobody is recruited there, as before.

A world's **home protagonist** is world data (`WorldDef.HomeProtagonistId`): a run that starts
in that world starts with them alone, and beating that realm's 4-1 recruits them, whichever
boss kit holds it (`NODES.gdd` §3.1, §4.5). It is fed to no seed, so changing one moves no map.

The two newcomers of v0.11.0 took the two hues the first six left free; blue stays the
rivers' and the sea's. (Cloud Court, the earlier aerial proposal for the Palace of LOOING, is
not a ninth world: it is the Palace's sky district — a second realm of the same world, met on
its high ground. The Kingdom of Horror's castle is the same kind of district. §2.2.)

Each realm receives its world's palette and remains a distinct kingdom, but its boundary is now
the river system rather than a sea gap. The central VOID and the day clock are **run-wide
systems shared by every realm**. As days pass the VOID eats the outer map from the rim inward;
zone 6 retains its separate generation rule.

### 2.1 Combat terrain and altitude (v0.9.0)

Every combat node also carries one terrain label used only to select an authored combat map;
it does not change the node's two-axis difficulty. The single outer island samples one
deterministic altitude field and classifies nodes as **`low-ground`**, **`sea-level`**, or
**`high-ground`**. A given seed may naturally contain only one or two labels. Function nodes
inherit the altitude at their road position. The central VOID has no altitude: its nodes carry
a neutral sea-level label that nothing reads — a zone-6 fight is dealt a map of any band (§7).

The atlas remains flat: low land is tinted darker and high land lighter, with clear contour lines
at the lowland/plain and plain/highland thresholds. These contours are decoration only — they do
not block roads or alter movement.

### 2.2 Combat identity per world (v0.10.6, v0.10.9, v0.11.0)

Each world's combat arenas have their own art language, building kit and map shape, so
crossing a river changes how a fight is fought, not only how it looks. The realm name is what
the combat layer calls that world's arenas. Art direction and kits:
`Docs/Art/RealmStyleBible.md`; the map system: `Docs/MapCreation.gdd` §2.6.

| World | Realm in combat | Medium | Arena shape | Favours |
|-------|-----------------|--------|-------------|---------|
| VanillaKindom | Beach | storybook watercolour | small flat cove | all-rounders |
| Starland | Starfield | flat minimalist poster | vast, level, nearly empty; colossal stone monuments | long range |
| Banboo Maze | Wulin (武林) | freehand ink painting (写意), mostly bare paper | vertical; bamboo and pine are soft volumes; a waterfall that carries whoever enters it down | assassins; whoever holds the height |
| TheDeserted | Ghost Town | linocut print | two-storey street, mid-range | skirmishers, duellists |
| Palace of LOOING | Loong's Nest (龙宫) | gongbi: fine line and graded mineral colour | **under the sea**: the whole map is water (low gravity, high resistance), with hidden currents and bubble lifts | precise movers |
| Palace of LOOING — *its sky district, high ground only* | Cloud Court | cloisonné enamel | **above the clouds**: almost all air; clouds are soft volumes, footing is scarce | air mobility |
| Kingdom of Horror — PumpKing's home; *low ground and sea level* | Hollow Castle: the Hollow (the Dark Wood kit) | scratchboard | a dark forest of traps, thickets and fog; a castle in some maps; vines grow in its low places | guards, tanks, the patient |
| Kingdom of Horror — *its castle district, high ground only* | Hollow Castle: the Castle (the Dungeon kit, HollowCastle's until v0.17) | lit realism | crowded, low, hazardous; lava; souls haunt its high places | brawlers, fire |
| The Forgotten — Pixolotl's home | Forgotten City | pixel art | swamp at sea level, a Teotihuacan-style pyramid city above it — taken for a ruin, secretly high technology | whoever goes over, not through |

Starfield, Wulin, Dungeon, Loong's Nest and the Dark Wood follow the owner's briefs; the
Forgotten City's design was delegated; Ghost Town is a proposal awaiting sign-off.

**One world, two realms — Cloud Court (v0.11.3, provisional; TBD #26).** The dragon's
palace is under the sea; its court is above the clouds. *Cloud Court*, the earlier proposal
for the Palace of LOOING, is that world's **sky district**: a Palace node on **high ground**
may be dealt the Cloud Court map as well as the world's other high-ground maps, and no node
on sea level or low ground ever is. It is not a ninth world — the pool, every seed and every
save are exactly as they were — and it keeps its own tile set and medium (style bible §7C).
From v0.10.9 until this it carried a world code no world owned (`CC`), so no run could open
it.

**One world, two realms — the Kingdom of Horror's castle (v0.17; `KingdomOfHorror.gdd` §2).**
When HollowCastle merged into the Kingdom of Horror, its Dungeon set became the Kingdom's
**castle district** by the same mechanism: its maps (`dungeon_high_ground`,
`dungeon_hollow_gaol`) are tagged `KH` and authored for **high ground only**, and the Dark
Wood — the world's primary realm — holds its low ground and sea level. Fights anywhere in the
world are labelled **Hollow Castle**: *the Hollow* below, *the Castle* above. A fight on a
castle map plays the Hollow Castle's own theme and is drawn in its medium (the set's `Medium`,
`TileSets.Info`); the wood keeps the Kingdom's waltz. Both kits stay until the repaint
replaces them (`KingdomOfHorror.gdd` §10).

**Every pool world ships a set of maps (v0.11.0):** one authored for each altitude band —
sea level, low ground, high ground — and a boss arena for its 4-1, besides its showcase map
(tagged `*`, every band). The band maps and boss arenas are **plain test maps** — the same
three shapes and one arena in each realm's own kit (`Tools/realm_maps/build_band_maps.py`) —
so that every kind of node in every realm opens a valid map while the real ones are designed;
the Kingdom of Horror's boss arena is the real one, PumpKing's castle. In the Kingdom altitude
is the place (v0.17), so its showcase maps are authored for their district's band: the Hanging
Wood for sea level, the Hollow Gaol for the castle's high ground. `MapContentCheck` fails a
pool world that lacks any of the four — and fails any shipped map that no node a run can
produce is ever dealt (**no orphan map**). Zone 6 has no maps of its own yet: it is dealt
the maps of the run's five worlds (§7). Open questions — Cleopastar's home world, whether
Gui Lin is the Banboo Maze — are listed in the style bible §10.

### 2.3 Realm laws (v0.12.0, provisional)

A realm may have a **law**: one rule unique to it, in force in every fight on its maps — so
crossing a river can change how bodies move, not only the art and the arena's shape. A law is a
data row (`Scripts/Data/RealmLawTable.cs`), applied by the arena as source-keyed modifiers with
source `realm:<code>` to **every fighter on both sides** (protagonists and a Foe-side boss
alike) and to ordinary foes **only if the row says so**. It is shown as one line when a fight
opens and listed on the HUD for the whole fight. A kit never learns which realm it is in: the
run hands the arena the rules (`AdventureContext.Rules`), the arena puts them on the bodies
(`Docs/Zone6.gdd` §2 has the mechanism).

| World | Realm | Law | Rule |
|-------|-------|-----|------|
| Banboo Maze | Wulin (武林) | **Qinggong (轻功)** — the owner's | **one more jump** on top of each kit's own, and **every jump 0.75 as high** (launch ×√0.75): ground jumps, air jumps and swim strokes; coyote time and the jump cooldown unchanged. Fighters only, not foes. Measured: 8.3 m → 6.2 m, twice |
| the other seven | — | **TBD #62** | — |

Zone 6 never applies the law of a world whose map it borrows (§7): it has rules of its own.

## 3. The seed

Every run has an **8-character seed** (`[0-9A-Z]`). **All** map/game randomness flows
through one deterministic PRNG built from that seed (`DetRandom`), so a seed reproduces
the entire map exactly. The debug dice button rolls a fresh seed; typing a seed +
Enter rebuilds that exact map.

**What a run adds to its map is not the seed's** (v0.22.0): a Bridge of Eidolon with its shelter
(§5), and the ship the run starts on with its lane ashore (§6a). They are added after the
generator has run, draw nothing from its streams and are saved with the run, so a seed's map is
the same island whether or not a run has them.

## 4. Levels (outer realms)

From the rim inward, each realm has 4 levels; levels 1–2 split into two sublevels.
Full hierarchy (outer → inner): **1-A, 1-B, 2-A, 2-B, 3, 4**, then **5, 6** in zone 6.

Combat nodes are named `ABBR-<level>-<index>`, index running **across sublevels** of
the same numeric level (e.g. 1-A is `SL-1-1..`, 1-B continues `SL-1-5..`). Level 1
and level 2 always contain the **same total number of cities**, and both retain A/B
sublevels:

- **1-A / 1-B:** each rolls 3 or 4 (50/50), making the level-1 total 6–8.
- **2-A / 2-B:** split that exact level-1 total as evenly as possible: 3/3 for six,
  seeded 3/4 or 4/3 for seven, and 4/4 for eight.
- **3:** always 2 (`3-1`, `3-2`).
- **4:** always 1 (`4-1`) — **BOSS** room.

Level assignment happens **independently within each realm** after all of its combat positions
are scattered. Sorting those positions by distance to the central VOID (nearest first) assigns:
`4-1`, then both LV3 nodes, then `2-B`, `2-A`, `1-B`, and `1-A`. This guarantees every realm's
capital and final approaches occupy its inner landmark area without forcing long roads through an
arbitrary placement band.

Higher level ⇒ stronger enemies and harder survival tasks, but better rewards.
*(Difficulty/reward content is TODO — noted here only.)*

## 5. Roads and cross-realm travel

**Within a realm:**
- Combat nodes scatter deterministically inside their own river-bounded land polygon. Their level
  tags are then derived from their sorted VOID distance (§4), rather than imposed by pre-selected
  radial bands. A reserved buffer around the central VOID keeps the capitals and the rest of the
  outer realms away from the singularity, leaving a clear approach for the zone-6 Shelter.
- The LV4 capital is an unobstructed inner landmark. A constrained spatial spanning tree grows
  from the two LV3 nodes and connects every other city; 1–3 short local roads then add route
  choice. Therefore **every city in a realm is reachable from its `4-1` capital**.
- Every route is sampled and checked against its owning realm polygon. It cannot enter the VOID,
  a realm-divider river, or another realm. A new road also cannot cross or overlap an existing
  road except at a shared node; a proposed hub spoke is simply omitted when no legal route
  remains.
- The two LV3→LV4 approaches remain separate. Exactly one contains a Transportation Hub (§6);
  the other remains an ordinary route. An edge stores the highest numeric level at either end;
  final-approach edges are level 4.

**Between realms and into zone 6 — `TwistedReality`, not prebuilt bridges:**
- There are **no cross-realm road edges, bridges, causeways, or bridge function nodes**. The
  river barrier stays meaningful in both topology and art until `TwistedReality` is used.
- Defeating the LV4 boss of the starting realm grants the unique wonder item
  **`TwistedReality`** as that boss's first-success reward. The player cannot visit another
  realm before earning it.
- A **Void-River peripheral city** is an outer combat city whose controlled field shares a bank
  with a realm-divider river; the map generator marks these bridge anchors deterministically.
  The completed LV4 capital is also always a bridge anchor. A bridge can originate only at one
  of these anchors while TwistedReality is held.
- From an ordinary peripheral city, **Bridge of Eidolon** finds the geographically closest realm
  with an eligible city, then its nearest eligible city. From an **LV4 capital**, it instead finds
  the geometrically closest available LV5 city in zone 6. Origin and destination must not be
  devoured or already used by another reality bridge. Ties resolve by deterministic realm order
  and node id.
- Building the bridge creates two violet `RealityBridge` legs with a generated **Eidolon Shelter**
  at their midpoint. The player remains at the origin when it is made. The Shelter's Blessing is
  the only crossing action: after the campfire's fire spirits (Rest until 2026-12-14) or either Sharpen, it automatically transfers the player
  to the other endpoint. Team Build is free preparation and does not cross. A zone-6 transfer
  crosses the singularity and devours the outer ring as normal. The skill costs no stamina and has
  a **4-day** held-item cooldown; failure to find a destination spends neither cooldown nor state.
- There are **no generated LV4 → LV5 / `XX-S` passages**. An LV4-origin Eidolon bridge is the
  only route into zone 6. If TwistedReality vanishes on a later LV4 BOSS loss before such a bridge
  exists, zone 6 is unreachable for that run. This is an intentional routing choice: build the
  zone-6 bridge promptly, or save the item for a future bridge and accept that risk.
- If the VOID devours either bridge endpoint, both legs and their Eidolon Shelter disappear. Any
  surviving endpoint is released for a future bridge; the spent cooldown is not refunded.

**Visuals:** zone 1–5 edges are grey lines; zone 6 edges are invisible.

## 6. Functional nodes

Function nodes occupy little map space and never create a sixth land region.

- **Transportation Hub** (the former shelter map node) is placed on a road where city density is
  high, splits that road, and gains legal local spokes to the nearby city cluster. It connects
  all of those cities without crossing a river or another path. One hub is compulsory on one
  LV3→LV4 approach in each realm. **Each realm** then rolls **3–5 hubs total**; extra hubs split
  dense local roads and may add nearby legal spokes, stopping as soon as a spoke would cover or
  cross an existing path.
- **Event node** (the former question-mark map node) occurs on a single ordinary road only: it
  splits that edge, has degree two, and creates no extra roads. **Each realm** generates **4–6
  event nodes**, distributed deterministically within its own road network.

Runtime ids remain realm-prefixed (`ABBR-H-n` for hubs and `ABBR-E-n` for events) so map/run
state is unambiguous. Runtime Eidolon Shelters use a bridge-derived id (`TR-<origin>-<target>`)
and are persisted as part of the corresponding reality bridge, not as seeded map content.

**Hub service contract:** Transportation Hubs are deliberately narrow: the campfire's **fire
spirits** (`NODES.gdd` §5.5; **Rest** until 2026-12-14), **Sharpen Weapon**, **Sharpen Armor**,
**Team Build**, and leaving/finishing the day; every hub also has a plantation and an enchanting
altar (v0.12.10). They do not host traders, jousting, or other optional functions. **One thing is
rolled per hub (2026-12-14): a chest**, in half of them, by the run's seed on a stream named by the
hub's own node (`seed:hub:chest:<node>`, `NODES.gdd` §5.0b), so the generator's map and every other
draw are what they were. Event nodes retain the existing question-mark event contract.

### 6a. The ship (v0.22.0)

A run starts aboard a **ship** (`NODES.gdd` §11): a shelter node on the sea, id `<home>-SHIP`
(`VK-SHIP`), level tag `S`. It is the run's own addition to its map (§3), not the generator's.

- **At sea** it waits off the middle of the home realm's coast, 112 px past it
  (`MapGenTable.ShipSeaOffset`), joined to nothing. The player may land at any city of the home
  realm's **lowest level** the VOID has not taken (`MapGenTable.ShipLandingLevel` = 1;
  `MapGraph.LandingChoices`); the random 1-A the seed names as its start (§8) is one of them.
- **Landed**, it is moored 38 px off the coast by its city (`ShipMooringOffset`) and joined to it by
  one edge of its own kind, a **sea lane** (`MapEdgeKind.SeaLane`), walked like a road. The mooring
  is geometry (`MapGraph.MooringOf`): the candidates straight out from the city and up to 22.5° to
  either side, in steps of 2.5° (`ShipFanDeg`, `ShipFanStepDeg`), are weighed — the lane's length,
  plus a penalty for leaving the realm's land (the heaviest), for passing within 26 px of another
  pin (`ShipLaneClearance`) and for each road crossed — and the best is taken. While that one
  would still run over a pin (under 14 px, `ShipLanePinRoom`) the fan grows to 60°
  (`ShipWideFanDeg`). No random draw: one city has one mooring. **These are preferences, not
  promises**, except the land: measured over 600 maps (4,206 landings), no lane leaves its land,
  about 1 in 15 crosses a road, about 1 in 9 passes within 26 px of a pin, and 9 run over one.
- **It is a function node** for the VOID (§8): joined to one city, it goes when that city goes.
- **In the views:** the schematic and the atlas draw it as a node with its edge. The torn pages
  (§11a) do not hold it: it is no pin of a page and no part of the island's shape, so the landing
  cuts nothing again; the view draws the ship (a cut-paper boat, `// NOTE(art)`) and its lane (dashes
  on a casing) from the graph as it stands. Aboard, a gold halo marks the ship and no tack is stuck
  in it.

## 7. Zone 6 — the dark zone (`XX`)

**The singularity (lore + mechanic).** Zone 6 is a **black hole that eats information**. Stepping
into it means crossing the **singularity** — there is **no turning back** (movement is one-way in).
The instant you cross, the whole outer ring (**zones 1-5) is devoured at once**: outside the hole,
the world evolves so fast that everything you left behind is already gone. And because the black
hole eats information, **time itself becomes unknowable inside** — the day counter stops showing a
number and reads **`???`**. (In the rendered map the devoured outer ring stays faintly visible as
dim "dead ruins" so you can still read where you've been — you just can't go there.)

Two layers + a river between; **entering zone 6 is one-way** (outer zones get devoured).
Zone 6 is drawn as a **dark disc**, and **level 5 sits inside that disc** (the lv5 ring is
within the VOID, not out on the rim next to the boss rooms). From the disc edge inward:
lv5 ring → lake → river ring → lv6 core.
- **Level 5:** 5 nodes around the circular **lake of the VOID** (`XX-5-1..5`), inside the
  zone-6 disc. They have **no prebuilt outer-realm links**. An LV4-origin Bridge of Eidolon
  chooses one and inserts its generated Eidolon Shelter between the capital and that LV5 city.
  Crossing that shelter triggers the singularity's one-way outer-ring devour.
- **Foe levels inside:** the five `XX-5` fights are level 7, the `XX-6-1` core is
  level 8 (`FOES.gdd` §2). The hidden day counter keeps advancing in-void (item CDs,
  perish timers, stamina all normal) — only the display is `???` (`NODES.gdd` §7.4).
- **River of the VOID:** every lv5 node connects to the river, so the player can hop
  between lv5 nodes in one step. It's a shelter-and-beyond, drawn as a shining dark ring
  wrapping level 6, with a **selectable node marker on the ring** (you route lv5 → river →
  lv6 through it).
- **Level 6:** the core (`XX-6-1`), a single edge to the river. The final confrontation.

**What a zone-6 fight is fought on — the VOID wears the worlds it has swallowed (v0.11.3,
provisional; TBD #33).** The VOID has no combat maps of its own yet. Until it does,
each zone-6 combat node is dealt an authored map from one of **this run's five worlds**:
- **Which.** Chosen once per node from the run seed — the world first (so each of the five is
  as likely as another, however many maps it ships), then one of that world's maps. The draw
  has a stream of its own (`seed:void-map:nodeId`), so it is the same every time the node is
  entered and takes nothing from the streams that build the overworld, roll missions or run
  the arena: no existing seed generates anything different.
- **Matched to the mission, nothing else.** An LV5 node gets a map that serves its mission; the
  core gets a **boss arena** (and only the core does). Altitude band and hardship level are
  not consulted — the VOID has no altitude, and no map is authored for LV5 or LV6: a swallowed
  world brings everything it had.
- **How it looks.** The map is drawn *VOID-touched*: its art and backdrop drained almost to
  grey and darkened toward violet, with no new art. Fighters, foes, projectiles, pickups,
  hazard sprites, telegraphs and the HUD keep their full colour.
- **What does not change.** Foe levels (7 and 8), timers, and which map each node is dealt:
  *since v0.12.0 every zone-6 combat node is fought as a boss (below), but a gate keeps the map
  its rolled mission deals, and only a variant may fix its final boss's arena (the Void
  Frontier's: Starland's sea-level plain, until its own is painted).*
- The legacy arena opens only when nothing matches (it cannot with the shipped maps — the
  content check walks every world × mission) and when `Arena.tscn` is run directly.
- **Saves.** Nothing new is saved: the map is derived from the seed and the node, as it is in
  the outer worlds. A save taken inside a zone-6 fight resumes that node as before — a fresh
  encounter — now on the map this rule deals it, where an older build opened the legacy arena.

**Zone 6 is a stage of its own, and it rotates (v0.12.0, provisional — `Docs/Zone6.gdd`).** Not
a recolour of the outer five: each run's zone 6 is one of a rotation of **variants**, each with
its own mechanic, story, bosses and look, drawn once from the seed on a stream of its own
(`seed:zone6:variant` — nothing any other system draws moves). The geography above is
unchanged; what the nodes hold is the variant's:
- **The five LV5 nodes are its five mini-bosses** (`XX-5-1` … `XX-5-5`, in order). Losing to one
  does **not** end the run: the team comes back with at least 25 % HP, the node stays
  unconquered, the variant's penalty applies, and the player is back on the map. A first win
  pays the variant's reward.
- **The core is its final boss.** A fall there costs a heart like any fight's, and the last heart's ends the run
  (`NODES.gdd` §2.2, 2026-12-14; it kept permadeath until then).
- **The Void Frontier (虚无边境):** beyond the Styx. Gravity ×0.8 per win, ×1.1 per loss
  (the owner's numbers), on every fighter, foe and thrown thing; the final boss, the Unwritten,
  sweeps an empty floor with the Styx Tide — a wave only a jump clears, easily at low gravity.
- **Avīci (无间地狱):** the five poisons hold the gates. Beat one and Māra, its lord, loses a
  power; lose to one and it seals you — an uncleansable debuff on every protagonist.

## 8. Time, stamina, and the VOID

- **Stamina:** 5 per day; traversing one edge = **1 step**.
- **Day model:** the day ends when the player clicks **`Finish the Day`** (or a day-ending
  shelter action triggers it). Stepping onto a **new (never-visited) node** transitions to
  Adventure mode — the node's content is resolved, then the player confirms "Finish the Day"
  to advance the clock. When **stamina reaches 0**, movement is **blocked** (no further
  edge traversal), but the day does not automatically end — the player can still use shelter
  functions or must complete an in-progress combat node before finishing the day.
  See `NODES.gdd` §7 for the full day-cycle spec and day-end resolution sequence.
- **Visited nodes render grey.** You may re-walk them freely (costing stamina).
- **Pathing:** movement is shortest-path within stamina; **only the destination node
  triggers content**. Paths may not pass *through* unvisited nodes or unconquered
  combat nodes — those are destination-only (`NODES.gdd` §1.3). Entering any combat
  node depletes all stamina (`NODES.gdd` §2.3).
- **Rest** (debug harness): the `Rest` button in the current debug build manually ends the day
  (wait in place) — same day-advance + devour + refresh. In the full game this is replaced by
  the `Finish the Day` button and shelter Rest/Sharpen/Wish actions (`NODES.gdd` §5.5).
- **Controlled fields and VOID devour:** every spot of an outer realm is assigned to one city
  by a city-control field. The map can show those field boundaries; when a city is devoured its
  whole field becomes VOID. On day **10**, each realm loses the furthest half of its LV1 cities;
  on day **20**, all remaining LV1 cities; on day **30**, the furthest half of LV2; on day
  **40**, all LV2; on day **43**, all LV3; and on day **45**, every remaining outer city
  (including LV4). At the end of each listed day, affected cities and their edges become
  unavailable. Function nodes are devoured only when **more than half** of the cities directly
  connected to them have been devoured. A reality bridge breaks when either endpoint is devoured,
  releasing any surviving endpoint (§5).
  **If the player's current node is devoured at day-end, the run is over** — the VOID
  eats the ground and the player with it (`NODES.gdd` §2.2); the `Finish the Day`
  confirmation warns when standing on flickering ground.
  *v0.22.0:* **a function node flickers too** on the day most of its cities go — a hub, an
  event, the ship (§6a). One rule serves the day-end step, the flicker and the warning
  (`VoidSchedule.IsFunction`, `FunctionFalls`, `IsFlickering`); until then only cities flickered,
  and a hub's fall came without a sign. Every door that ends a day gives the warning, a shelter's
  lantern included (`NODES.gdd` §7.4).
- Player starts **aboard the ship, at sea off the home world** (§6a; v0.22.0), day 1, stamina 5,
  and chooses a level-1 city to land at. *(Until v0.22 the run started standing on a random 1-A
  node of the home world; a run saved then still does, and has no ship.)*

### 8a. Mist (fog of war)

**Always on in the real game; a toggle in the debug harness for now.**
- Entering a realm **reveals all of its nodes** (and its internal roads).
- Other realms and the **VOID (zone 6)** stay dark until the player sets foot in them.
  Realm-divider rivers are visible geography, not a source of bridge-edge previews.
- A `TwistedReality` arrival counts as entering its target realm and reveals that realm's nodes
  and roads normally. The target node remains an ordinary unexplored node if it was not already
  visited.

**Pacing intent (design target, informs the 45-day clock).** A full run is budgeted at
**≤ ~90 min**, and usually shorter:
- ~**25 combats** @ 1.5–2 min, ~**15 loot/rest** stops @ ~1 min, up to **5 boss** fights
  @ 2–3 min, plus **level 5–6** @ ~20 min.
- The generous 45-day clock exists so the VOID doesn't force-end a normal-paced run; it's a
  cap on **deliberate stagnation** (farming loot), not the expected length.
- **Anti-stagnation mechanism (decided, not yet implemented):** the **enemies in zone 6
  scale up with elapsed time** — the longer a player farms the outer worlds, the more
  powerful the VOID's defenders become, so over-farming is paid for at the finale rather
  than hard-blocked. Exact scaling curve TBD; tune against real playtests.

## 9. Debug harness (current build)

- **Menu:** a Start button → Map scene.
- **Map, top-left:** `Dice` button (reroll seed + restart), seed field (type + Enter to
  rebuild), a Day / Stamina readout with a **traversed tracker** (total visited + a
  fights / hubs / shelter / ? breakdown), a `Rest` button (debug — advances the day), a `Mist`
  toggle, and a **Fields** toggle that outlines every city's controlled field.
- Click a highlighted node to move the smiley token: grey **visited** nodes cost stamina to
  re-walk; a gold-ringed **new** node transitions to Adventure mode (in the full game, the
  day ends via `Finish the Day` confirmation; the debug harness may auto-advance for now).
  Devoured nodes and the zone-6 one-way rule are respected; under mist, unexplored frontiers
  show as dim markers.
- **Icons:** combat = filled circle, boss = diamond, Transportation Hub = triangle, Eidolon
  Shelter = square, Event = circled `?`. Devoured city fields remain visibly dark even while the
  Fields overlay is off.

## 10. Decisions / interpretations (revisit)

These were resolved to keep the map functional; flag any you want changed:

- **2-A count** read as **uniform 2–4**; **2-B** as 50/50 between 2 and 3.
- **(v0.9.1) City fields and devour:** fields partition each realm around its cities. Days
  10/20 remove the furthest half/all LV1, days 30/40 the furthest half/all LV2, day 43 all LV3,
  and day 45 all remaining outer cities; function nodes require a strict majority of connected
  cities to be devoured.
- **Movement** is shortest-path to any reachable node within stamina (not adjacent-only).
- **River** modeled as a single hub node (drawn as the ring) linking all lv5 + lv6.
- **(v0.10.0) Zone-6 access is item-built, not generated.** The five old `XX-S` passages are
  removed. TwistedReality alone creates an LV4 → LV5 Eidolon bridge, so spending or losing it
  before making that crossing is a meaningful run-ending routing risk.
- **Dark leader:** each zone-6 variant's own final boss (the owner, 2026-11-27): the Unwritten
  or Māra. **The dark zone's proper name** is still TBD; each variant has its own (§7).
- **Home world** always at ring index 0 (Pomo → VanillaKindom); 45-day clock is
  intentional (see Pacing intent above).
- **(v0.3.7) Devour kills:** a player standing on a devoured ring at day-end loses the
  run (`NODES.gdd` §2.2).
- **(v0.3.7) Destination-only content triggers;** unvisited and unconquered-combat
  nodes cannot be pathed through (`NODES.gdd` §1.3).
- **(v0.3.7) Pixolotl is a non-starter** until her home world exists (TBD registry #24).
- **(v0.10.9) Building a realm is not adding a world.** The Kingdom of Horror and The
  Forgotten have combat sets and maps but are not in the six-world pool: adding a world
  changes what every existing seed generates, and it needs a palette, zone rules and a boss.
- **(v0.11.0) The pool is the eight worlds whose realm is built** (the owner: "arrange the
  realm pool"). The Kingdom of Horror and The Forgotten joined, each with a colour of its
  own, a map per altitude band, and a boss — PumpKing, who stands in as every realm's boss
  for now (`FOES.gdd` §8.1). The cost named above was paid once: every seed's realms changed
  for **new** runs. Existing runs did not move — a save now records its pool, and a save
  from before is given the six worlds of its day (`SaveGameService`, version 4). The pool is
  append-only from here on.
- **(v0.17) HollowCastle retires into the Kingdom of Horror** (the owner's answer `hc-name`,
  option A: the world is the Kingdom of Horror, its castle the Hollow Castle, seven worlds —
  `KingdomOfHorror.gdd` §2, §13). The pool is seven. A world leaves by **retiring**, never by
  deletion: it stays in `WorldDef.Retired`, so every save that recorded it regrows the same
  map, and its fights are dealt the maps of the world it became part of. The cost is the one
  v0.11.0 paid: a *new* seed draws different realms; no existing run moves. Its Dungeon set is
  the Kingdom's castle district, as Cloud Court is the Palace's (§2.2).
- **(v0.11.3, PROVISIONAL — decided on the owner's standing instruction to decide now
  and discuss rework later) Cloud Court is the sky district of the Palace of LOOING**, dealt
  on that world's high ground beside its other high-ground maps (§2.2). Chosen over a ninth
  world (which would move every seed) and over deleting a finished set. Rework would be a
  retag in `build_maps.py`: nothing else is keyed on it. TBD #26.
- **(v0.11.3, PROVISIONAL — same instruction) Zone 6 wears the worlds it has
  swallowed** (§7): until the VOID has maps of its own, its nodes are dealt maps of the run's
  five worlds, by mission, drawn drained. Chosen over leaving LV5 and the final fight on the
  legacy test arena. Rework: give the VOID its own maps (tag them `XX`) and point
  `CombatMapCatalog.SelectForVoid` at them. TBD #33.
- **(v0.9.0) One island, five realms:** a single seeded organic coast contains all outer land.
  A fixed central pentagon occupies roughly 1/30 of its area; five non-crossing, variable-width
  rivers join that VOID to the coast and create exactly five river-isolated realm polygons.
- **(v0.9.0) Per-realm level roster:** each realm independently keeps one LV4 capital and two
  LV3 cities. Level 1 and level 2 have equal 6–8 city totals, each retaining A/B sublevels.
  Distance to the VOID ranks cities as LV4, LV3, `2-B`, `2-A`, `1-B`, then `1-A`.
- **(v0.9.1) Realm-local roads and functions:** roads remain inside their realm and cannot cross
  or cover another path. Every realm has 3–5 Transportation Hubs (including the mandatory
  LV3→LV4 hub) and 4–6 degree-two Event nodes. Hubs offer only Rest (since 2026-12-14 the
  campfire's fire spirits), both Sharpen actions, and Team Build.
- **(v0.10.0) TwistedReality travel:** the first realm's LV4 victory grants the unique possession.
  Its held **Bridge of Eidolon** skill has a 4-day cooldown, costs no stamina, and builds from a
  completed VOID-river peripheral city to the closest eligible foreign realm (or nearest LV5 from
  an LV4). A midpoint Eidolon Shelter spends its Blessing to transfer across; no LV4→LV5 route is
  generated.
- **(v0.9.1) Reality-bridge collapse:** devouring either endpoint removes its bridge and releases
  the surviving endpoint for a future TwistedReality bridge.
- **(v0.9.0) Terrain is live map-selection data:** outer nodes sample one island height field and
  use `low-ground` / `sea-level` / `high-ground`; the threshold contours are decorative only.

## 11. Rendered map (atlas view) — v0.9.0

The map opens on the island as torn storybook pages (§11a — the default since v0.13.1). The
**View** button also shows the graph two other ways: the original **schematic** diagram, and
a rendered **atlas** that reads like a real world map (the default until v0.13.1). Same graph,
same gameplay — the atlas is a pure render layer (`Scripts/Map/MapRenderModel.cs` builds it;
`Scripts/Map/MapControllerAtlas.cs` draws it). The button is a tool for whoever builds the
game: a release build hides it, so players see only the pages.

**One island, river realms.** The outer silhouette is one roughly circular, softly irregular
coastline. The static pentagonal VOID sits near the centre; five river surfaces widen and wander
from it to the coast, cleanly separating the five coloured realm landforms. There are no outer
islets, petal gaps, causeways, or hard territorial walls. The rivers themselves make the
unavailable cross-realm route legible.

**Altitude.** The single island is filled with height-tint patches and readable contour strokes at
the lowland/plain and plain/highland boundaries, all sampled from the field that assigns node
terrain. Both are decorative and never participate in pathing, collision, or visibility.

**Roads, fields, and controls.** Every realm-local graph edge becomes a non-crossing road routed
around the VOID and rivers; Transportation Hubs read as small junctions and Event nodes as small
single-road stops. The **Fields** control outlines each city-control boundary; devoured fields
stay dark even when the overlay is hidden. `TwistedReality` is drawn as the violet reality bridge
it creates; it is the only allowed cross-realm route, breaks if the VOID devours either endpoint,
and otherwise locks those endpoints. The central VOID retains its pentagon, LV5 territories,
lake, and river; Eidolon Shelters appear only on built bridges. Wheel zoom is unchanged. A short left click selects a
node, left drag pans the map with the cursor, and right drag rotates it around the current player
token after centering that token as the pivot.

### 11a. Torn-pages view (the run map's view — built v0.11.4, the default since v0.13.1)

**The map opens on the pages** (v0.13.1). The owner picked this direction for the overworld,
OW-B, on 2026-11-28 (`Docs/Art/StyleExploration/PICKS.md`) and made it the default on
2026-11-29 ("Yes, make it default"). The **View** button cycles *pages → atlas → schematic*.
The pages view draws the same graph as **five pages torn from five storybooks, laid together
on a desk of sea-coloured paper**: each realm is one page in its world's medium, the tears
between pages are the rivers (deep blue paper shows through), the VOID is a hole burnt
through all of them, and devoured city fields are charred paper with an ember line at the
frontier — the day clock, drawn as fire. Mist is tracing paper laid over an unexplored
realm: nodes and roads are hidden, the page's colour and pattern are not. Cities are pins
(the node kinds keep their shapes: circle, diamond, triangle, square, ring), roads are
dotted ink, a Bridge of Eidolon is a violet thread. Same graph, same input, same hit-test —
it is a render layer (`Scripts/Map/Pages/`, fed by `Scripts/Map/MapControllerPages.cs`) and
draws nothing from the generator's random streams, so a seed's map is unchanged.

What makes any generated island read as a map is code and identical on every run; what
gives a realm its identity is a **page kit** — one ground, nine symbols, one of them the
seat that stands at the LV4 city — which is art, per world, replaceable file by file. The
method, the kit specification, the recipe that made the current (AI-made, placeholder)
kits, the placement rules, the cost and what is still weak are in
**`Docs/Art/OverworldStyle.md`**. Try it on any seed and any day in
`res://Scenes/Dev/OverworldArtDemo.tscn`. The Fields overlay is not drawn in this view.

**The island is cut once per run** (v0.13.1). Its model (every outline, tear, mesh and symbol
place) takes 150 – 250 ms to cut (`OverworldStyle.md` §8). The map scene is made anew every
time a fight, a shelter or an event hands back to it, and a scene swap has 200 ms (T40 §1).
So `MapControllerPages.cs` keeps the model between map scenes and cuts it again only for
another graph (a new run, a loaded save) or for a graph whose nodes or edges changed (a
Bridge of Eidolon built or broken). Measured at v0.13.1 in the real renderer: the first map
of a run drew its first frame in 190 ms, and a return to the map in 7 ms. `RunWalkCheck`
proves it on every return to the map in its walk: the map opens on the pages, and keeps the
island the run already cut. The ship a run starts on and its lane are not part of the island's
shape (§6a; v0.22.0), so the landing does not cut it again (`GameStartCheck`).
