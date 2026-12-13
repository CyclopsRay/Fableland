#!/usr/bin/env python3
"""The Kingdom of Horror's maps, edited again from the realm's OBJECTS (`Docs/_handoff/kh-art.md` §7).

The owner on the concepts (2026-12-09): "这样的地图也没有什么挑战性… 我们需要重新设计很多assets，然后重新编辑地图。"
So a map here is built the Vanilla Kingdom's way: from object kinds with their own colliders
(`Assets/Objects/KingdomOfHorror/`, cut by `Tools/realm_art/kh_objects.py`) on a ground of terrain
cells, with one main subject and a quiet backdrop (the sky and its moon, nothing repeated), and
each road is made harder with things that swing, give way or burn.

They were drafts in `Maps/Drafts/` (v0.17.22, v0.17.24) until the owner accepted them (2026-12-10:
"可以，替换"); since v0.17.25 this script writes the realm's five maps themselves, under the ids the
pool, the saves and the checks know. `build_kh_maps.py` built the maps they replace; its helpers are
still used here (`KhMap`, `ground`, `vine`, `mark`, `vine_zone`, ...), its `main` no longer writes.
A new map that is not accepted yet still belongs in `Maps/Drafts/` (KNOWLEDGE v0.17.22).

    /opt/homebrew/bin/python3 Tools/realm_maps/build_kh_redo.py [H1 L1 S1 X1 B1]

Coordinates as in `build_kh_maps.py`: x in metres from the west edge, h in metres above the main floor.
"""
from __future__ import annotations

import json
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import build_kh_maps as B  # noqa: E402
import kh_dress as kd  # noqa: E402

REPO = B.REPO
OUT_DIR = REPO / "Maps"
KIND_DIR = REPO / "Assets" / "Objects" / "KingdomOfHorror"
PX = 64.0
_kinds: dict = {}


def kind(kid: str) -> dict:
    if kid not in _kinds:
        _kinds[kid] = json.loads((KIND_DIR / f"{kid.split('.', 1)[1]}.object.json").read_text(encoding="utf-8"))
    return _kinds[kid]


def PIL_size(kid: str):
    """A kind's picture, px (its sprite is its size: 64 px a metre)."""
    from PIL import Image
    with Image.open(KIND_DIR / f"{kid.split('.', 1)[1]}.png") as im:
        return im.size


def top_of(kid: str, tag: str | None = None):
    """A kind's standable top (its first one-way, or the one tagged `tag`): (west end, east end, height),
    metres from the pivot, the height that of its highest point (negative under a hanging pivot)."""
    for c in kind(kid).get("colliders", []):
        if c["role"] == "oneway" and (tag is None or tag in (c.get("tags") or [])):
            xs = [p[0] for p in c["points"]]
            return min(xs) / PX, max(xs) / PX, -min(p[1] for p in c["points"]) / PX
    raise B.MapError(f"{kid}: no one-way top" + (f" tagged {tag}" if tag else ""))


def put_top(m, kid: str, x_west: float, h_top: float, tag: str | None = None, **kw):
    """Place a kind so its standable top starts at `x_west` and lies at `h_top`. Returns the top's
    (west, east) ends. No Vine Zone cell comes near it (as `build_kh_maps.ledge`)."""
    x0, x1, up = top_of(kid, tag)
    m.place(kid, round(x_west - x0, 3), round(h_top - up, 3), **kw)
    west, east = x_west, x_west + (x1 - x0)
    m.keep_clear.append((west - 1, east + 1, h_top - 1, h_top + 3))
    return west, east


def deco(m, kid: str, x: float, h: float, layer=None, **kw):
    return m.place(kid, x, h, layer=layer, **kw)


def lay(m, x: float, items):
    """Lay standable tops from west to east, starting at x: each item is (kind, height of its top, gap before it).
    Returns each top's (west, east, height), so a gap is what the map says it is whatever a kind's width."""
    ends = []
    for kid, h, gap in items:
        x += gap
        west, east = put_top(m, kid, x, h)
        ends.append((west, east, h))
        x = east
    return ends


def water_art(m, spans, bed: float):
    """The mire's water painted behind the fight over each (x0, x1): the first kit's 8 m water tile."""
    layer = kd.back_layer(m, "Mire Water")
    for x0, x1 in spans:
        x = float(x0)
        while x < x1:
            kd.put(m, "deco.khm_water", x, bed - 1.0, layer)
            x += 8.0
    return layer


def basin(m, oid, x0, x1, bed, rim, liquid="Lava", spill=None, side=None, over=()):
    """A basin a liquid fills (`core.basin`, Liquids.gdd §5): from x0 to x1, its bed at h `bed`, its rim at `rim`.
    Full, it spills over its `side` rim into `spill`; a basin `over` others fills once they are full."""
    props = {"liquid": liquid, "w": f"{x1 - x0:g}", "depth": f"{rim - bed:g}"}
    if spill:
        props["spill"] = spill
        props["side"] = side or "west"
    if over:
        props["over"] = ",".join(over)
    return m.place("core.basin", float(x0), float(bed), props=props, oid=oid)


def quiet_sky(m, spawn):
    """The backdrop of every map edited again: the sky and its moon, nothing repeated behind the subject."""
    m.canvas = kd.load("Sky")["canvas"]
    kd.back_sets(m, "Sky", spawn)


# ---------------------------------------------------------------------------- H1

def socket(kid: str, name: str):
    """A kind's socket, px from its pivot."""
    for q in kind(kid).get("sockets", []):
        if q["name"] == name:
            return q["at"]
    raise B.MapError(f"{kid}: no socket {name}")


def block(m, kid: str, x: float, h_top: float, end: str = "west", **kw):
    """Lay a block that is picture over the ground cells behind it (a dais, a wall's base): its level top's
    `end` (west or east) at x, on the cells' top at `h_top`. What it has more than the ground is deep lies under
    the floor's line at its foot."""
    at = socket(kid, f"attach:top_{end}")
    return m.place(kid, round(x - at[0] / PX, 3), round(h_top + at[1] / PX, 3), **kw)


def hollow_yard(m):
    """H1 The Hollow Yard, as the owner drew it (2026-12-10, `Docs/_handoff/kh-art/owner_sketch_hollow_yard.jpg`;
    42 x 30 m, almost one screen) and as they corrected it (2026-12-13: "中间的树没有在地上，然后地上似乎有什么东西会挡住
    岩浆的流动（当岩浆很高的时候）。另外中间的石柱比旁边的矮。旁边的下面也应该像中间的一样是机关。").

    A ruined viaduct crosses the yard in three lengths, background walls all three: only their tops are
    stood on, their bodies block nobody. A HALF stands against each edge of the map; the WHOLE one stands
    in the middle, the Lava Dragon asleep on it, a haunted tree under its arch. All three are ONE painting
    (`kh.dragon_viaduct` and its two halves), so their walks are one height, 13.4 m over the floor. Each
    stands on a clockwork base 4 m tall: the dragon's dais, as long as the whole viaduct's feet are wide
    (16 m), and the two halves of a second block under the side walls. Between the bases the yard's floor
    falls 4 m into two dry channels: where the dragon's lava will pour and rise.

    The dragon is a mechanism (`lavaDragon`): its tail turns a step a second toward the place where it
    pours; a blow turns it a step away from the fighter who struck.

    Low road (short, and it costs): west bank, down the channel and up the dais, the tree under the arch
    (9 m over the dais: cut it; rising again, it is a platform that carries a fighter up toward the dragon's
    wall), down the east channel under the dragon's jaws, the east bank.
    High road (open, haunted by souls): a cage on a long chain under the west wall's broken end, the west
    wall, a level jump onto the dragon's wall beside its tail, its saddle and its neck, a cage on a hook over
    the east channel, the east wall.
    """
    S = B.STONE
    W = m.w
    BED = -4.0                                                     # the channels' floor: the bases are 4 m tall
    WEST, EAST = 8, 34                                             # the banks: x 0-8 and x 34-42, eight cells each
    T, LONG = 11, 16                                               # the dais's top: x 11-27, as long as the whole viaduct's feet are wide (15.5 m)
    B.ground(m, 0, W, BED, S)                                      # the yard's bed, from edge to edge
    B.ground(m, 0, WEST, 0, S)                                     # the west bank
    B.ground(m, EAST, W, 0, S)                                     # the east bank
    B.ground(m, T, T + LONG, 0, S)                                 # the dais

    # --- the three walls: background, but for their walks. One painting, one height.
    w0, w1, WALK = top_of("kh.viaduct_west")
    put_top(m, "kh.viaduct_west", 0.0, WALK)                       # its cut edge on the map's edge; walk x 0-7.5, h 13.4
    e0, e1, east_up = top_of("kh.viaduct_east")
    put_top(m, "kh.viaduct_east", W - (e1 - e0), east_up)          # walk x 34.5-42
    v0, v1, mid_up = top_of("kh.dragon_viaduct")                   # the dragon's wall: the WHOLE viaduct, its feet on the dais
    if max(abs(east_up - WALK), abs(mid_up - WALK)) > 0.02:
        raise B.MapError(f"{m.name}: the three walls' walks are not one height ({WALK}, {mid_up}, {east_up})")
    wall_x = T + LONG / 2.0                                        # x 19: the middle of its dais
    put_top(m, "kh.dragon_viaduct", wall_x + v0, WALK)             # walk x 11.5-26.5: 4 m from the west wall's, level with it

    # --- what they stand on: pictures over the banks' and the dais's cells, in front of the walls' feet
    block(m, "kh.yard_base_west", 0.0, 0)                          # its cut on the map's edge, its end toward the yard
    block(m, "kh.yard_base_east", W, 0, end="east")
    block(m, "kh.dragon_dais", T, 0)

    # --- the gate of the low road, and the way up toward the dragon while it rises again. The tree stands on a
    # bed of its own roots between the feet of the two piers: a metre up, so its trunk tops out 9 m over the dais
    # (a jump's feet rise 8.27 m). The bed's body is the object's own and no ground cell: lava runs round it.
    m.place("kh.tree_root_bed", wall_x, 0)
    ROOTS = -socket("kh.tree_root_bed", "attach:top")[1] / PX      # how high the bed lifts the tree: 1 m
    m.keep_clear.append((wall_x - 2, wall_x + 2, 0, 10))
    m.place("kh.haunted_tree", wall_x, ROOTS, oid="arch_tree")

    # --- the dragon, on its wall: its fore claws at the wall's east end, so its jaws pour past the dais
    dragon_x = round(wall_x + v1 - 5.4, 2)
    m.place("kh.lava_dragon", dragon_x, round(WALK, 3), oid="dragon")
    s0, s1, saddle_up = top_of("kh.lava_dragon", "ledge")
    n0, n1, neck_up = top_of("kh.lava_dragon", "step")

    # --- the two cages
    WEST_CAGE = 6.8                                                # from the bank 6.8 m up, to the west wall 6.6 m more
    c0, c1, _ = top_of("kh.hanging_cage_long")
    west_end = w1 - w0                                             # the west walk runs from the map's edge to here
    put_top(m, "kh.hanging_cage_long", west_end + 0.1 - (c1 - c0) / 2, WEST_CAGE, oid="west_cage")   # hung under the wall's broken end
    HOOK_CAGE = 15.9                                               # 2.5 m over the east wall, 2.8 m under the dragon's neck: its hook's plate is the map's top
    h0, h1, _ = top_of("kh.hanging_cage")
    cage_west = dragon_x + n1 + 4.0                                # 4 m east of the neck: the jump passes over the pour
    put_top(m, "kh.hanging_cage", cage_west, HOOK_CAGE, oid="cage")
    cage_x = cage_west + (h1 - h0) / 2

    # --- markers. The owner's six collect points: five are claim points, the east foot is the protect point.
    B.mark(m, "spawn", 2, 0)
    B.mark(m, "respawn", 5, 0)
    B.mark(m, "respawn", W - 1, 0)
    B.mark(m, "nest", 7.0, 0, foe="crab")                          # a metre from the bank's end (the bank is eight cells)
    B.mark(m, "nest", W - 3.5, 0, foe="crab")
    B.soul_nest(m, 9.5, 21)
    B.soul_nest(m, 31, 21)
    B.goal(m, 3.8, WALK, "claim")                                  # on the west wall
    B.goal(m, 5.75, 0, "claim")                                    # at the west wall's foot, clear of the spawn (it stood 1 m from it until v0.22.1)
    B.goal(m, round(dragon_x + (s0 + s1) / 2, 3), round(WALK, 3) + saddle_up, "claim")   # on the dragon's saddle
    B.goal(m, round(cage_x, 3), HOOK_CAGE, "claim")                # on the cage on its hook
    B.goal(m, W - 4, WALK, "claim")                                # on the east wall
    B.goal(m, W - 0.75, 0, "protect")                              # at the east wall's foot, clear of the crab nest (1 m from it until v0.22.1: crabs were born touching the core)
    B.goal(m, 6.2, WALK, "destroy")
    B.goal(m, wall_x + 4, 0, "destroy")                            # on the dais, east of the tree
    B.goal(m, W - 1.5, WALK, "destroy")

    # Vine Zones under two of the walls (they are backgrounds: a zone deals in front of them). A dealt vine is
    # hopped once grown; GROWING it is a platform, the lift toward the wall over it.
    B.vine_zone(m, T, T + 4, 0, 6)                                 # the dais's west end: under the dragon's tail
    B.vine_zone(m, EAST, EAST + 3, 0, 7)                           # the east bank: the east wall has no cage under it

    # --- the look: the sky and its moon; the yard's stone; the hook the east cage hangs from
    spawn = (2.0, 0.0)
    m.canvas = kd.load("Sky")["canvas"]
    kd.back_sets(m, "Sky", spawn)
    back = kd.back_layer(m, "Castle Back")
    deco(m, "kh.chain_hook", round(cage_x, 3), round(HOOK_CAGE - top_of("kh.hanging_cage")[2] + 6.0, 3), back)   # its plate at the map's top
    # The channels' far wall: the sky is not painted under the floor's line. Two rows of wall, a hand over each
    # other at every joint: the upper row's tops at the yard's floor, the lower row's feet under the bed's top.
    for x, upper, lower in ((WEST - 0.5, "kh.wall_block", "kh.wall_block_b"), (T + LONG - 0.6, "kh.wall_block_f", "kh.wall_block_d"),
                            (T + LONG + 3.3, "kh.wall_block_c", "kh.wall_block_e")):
        deco(m, lower, x + 2.0, BED - 0.3, back)
        deco(m, upper, x + 2.0, round(-PIL_size(upper)[1] / PX, 3), back)
    # The lava's basins (Liquids.gdd §5; the owner, 2026-12-10: "岩浆会慢慢涨起来，直到末过下面一层地板"). The dragon pours
    # past the dais's east end into the east channel (28 m2); full, it spills west over the dais into the west channel
    # (12 m2); with both full the level rises over the whole lower floor to the cap, 0.6 m over the floor. Nothing of
    # the ground stands in that sheet between the banks (the tree's foot is an object's body). The yard starts dry:
    # the reach model never sees lava.
    basin(m, "east_channel", T + LONG, EAST, BED, 0, spill="west_channel", side="west")
    basin(m, "west_channel", WEST, T, BED, 0)
    basin(m, "lower_floor", 0, W, 0, 0.6, over=("east_channel", "west_channel"))
    kd.swap_ground(m, lambda d, x, h: "ground.khc_walk" if d == S else None)
    kd.hide(m)


# ---------------------------------------------------------------------------- L1

def witch_cauldron(m):
    """L1 The Witch's Cauldron (64 x 30 m; KingdomOfHorrorMaps.gdd §3c, the realm's trap maps, v0.18.3).

    The subject: the witch's cauldron on its iron post at the island's east end, a fire under it, its
    pot hung out over the scorched hollow. Strike it (a blow meant for a crab will do) and it tips:
    six seconds of lava fill the hollow 1.75 m deep, and it drains in about fourteen. Careful what you
    touch; or tip it on purpose, while the crabs from the east bank are down in the hollow.
    Low road: wade the mire (or step its stones and the lily pads that sink), climb onto the island,
    the haunted tree on it (9 m: cut it), past the fire, down through the hollow and up the east bank.
    High road (souls above it): a stump, a limb, a walkway on its ropes, the great limb over the tree
    and the pot, a cage on its chain and a last limb over the hollow; a toadstool comes up from the east.
    """
    E = B.EARTH
    for x0, x1 in ((0, 9), (25, 35), (47, 64)):                    # the west shore, the island, the east bank
        B.ground(m, x0, x1, 0, E)
    B.ground(m, 9, 25, -3, E)                                      # the mire: 16 m of water, 3 m deep
    B.water(m, 9, 25, -3, 0)
    B.ground(m, 35, 47, -3, E)                                     # the scorched hollow: dry until the pot tips

    # --- the low road
    lay(m, 9.0, [("kh.mire_stone_d", 1.0, 1.4), ("kh.lily_pads", 0.25, 2.6), ("kh.mire_stone_c", 1.7, 2.6)])
    B.tree(m, "gate_tree", 27.5, 0)                                # the gate, on the island
    m.place("kh.witch_cauldron", 32.4, 0, oid="cauldron")          # its fire x 31.7-34.5; tipped, its lip pours at x 38
    basin(m, "hollow", 35, 47, -3, 0)                              # 36 m2: one pour fills it 1.75 m deep

    # --- the high road
    m.place("kh.stump", 7.6, 0)
    west = lay(m, 9.5, [("kh.mossy_limb", 6, 0), ("kh.hanging_walkway", 9, 1.7), ("kh.mossy_limb", 12, 1.0)])
    east = lay(m, west[-1][1], [("kh.hanging_cage", 10, 2.2), ("kh.mossy_limb", 9, 2.0)])
    m.place("kh.toadstool", 52.5, 0)                               # up from the east bank

    B.mark(m, "spawn", 2.5, 0)
    B.mark(m, "respawn", 1.2, 0)
    B.mark(m, "respawn", 63, 0)
    B.mark(m, "nest", 49.5, 0, foe="crab")                         # on the hollow's lip: the crabs walk down into it
    B.mark(m, "nest", 59.5, 0, foe="crab")
    B.soul_nest(m, 20, 17)
    B.soul_nest(m, 44, 17)
    mid = lambda e: round((e[0] + e[1]) / 2, 2)                    # noqa: E731
    B.goal(m, 5, 0, "claim")
    B.goal(m, 30.2, 0, "claim")                                    # on the island, between the tree and the fire
    B.goal(m, mid(west[0]), 6, "claim")
    B.goal(m, mid(west[2]), 12, "claim")                           # on the great limb over the tree
    B.goal(m, 61, 0, "claim")
    B.goal(m, 55.5, 0, "protect")
    B.goal(m, mid(west[1]), 9, "destroy")
    B.goal(m, 41, -3, "destroy")                                   # in the hollow: go in between pours
    B.goal(m, mid(east[1]), 9, "destroy")
    B.vine_zone(m, 9, 15, -3, 3)                                   # vines are dealt into the water, either side of the pads,
    B.vine_zone(m, 18, 25, -3, 3)
    B.vine_zone(m, 43, 47, -3, 3)                                  # and into the hollow's east end: three zones deal two a fight

    spawn = (2.5, 0.0)
    quiet_sky(m, spawn)
    water_art(m, ((9, 25),), -3)
    back = kd.back_layer(m, "Mire Back")
    for kid, x, h in (("kh.mire_tree_a", 3.5, 0), ("kh.mire_tree_f", 13.5, -0.4), ("kh.mire_tree_h", 21.5, -0.4),
                      ("kh.mire_tree_g", 51, 0), ("kh.mire_tree_b", 60.5, 0)):
        deco(m, kid, x, h, back)
    for kid, x, h in (("kh.mire_stone_e", 37.2, -3.2), ("kh.mire_stone_b", 41.4, -3.3), ("kh.mire_stone_f", 45.2, -3.2),
                      ("kh.mire_stone_h", 39.3, -1.8), ("kh.mire_stone_g", 43.6, -1.9)):
        deco(m, kid, x, h, back)                                   # the hollow's far side: no sky under the floor's line
    for kid, x in (("kh.reeds", 8.3), ("kh.reeds_c", 24.6), ("kh.lantern_pole", 48.3), ("kh.reeds_b", 57.5)):
        deco(m, kid, x, 0)
    kd.swap_ground(m, lambda d, x, h: "ground.khm_bank" if d == E else None)
    kd.hide(m)


# ---------------------------------------------------------------------------- S1

def pumpkin_furnace(m):
    """S1 The Pumpkin Furnace (68 x 32 m; KingdomOfHorrorMaps.gdd §3c).

    The subject: the Pumpkin Furnace, a carved pumpkin kiln grown into a hollow tree in the middle of
    the wood, its two great limbs the high road's middle. Glowing roots run across the path; step on
    one and the furnace wakes: a second's rumble, then its jaw drops and five seconds of lava pour onto
    the floor before it (x 28-47), 0.6 m deep, drained in about seven. Hop the roots' glow or don't be
    there.
    Low road: the west flat, its haunted tree (cut it), a root, the furnace's floor with a root either
    side of its mouth, a step up to the east flat and its haunted tree.
    High road (souls above it): a toadstool throws you up to a walkway over the west tree, a limb, a
    cage on its chain, the furnace's west limb, a limb over its crown, its east limb, a plank bridge
    that gives way, a walkway and a last limb over the east tree.
    """
    E = B.EARTH
    B.ground(m, 0, 52, 0, E)
    B.ground(m, 52, 68, 3, E)
    B.tree(m, "tree_west", 13, 0)
    B.tree(m, "tree_east", 61, 3)
    FX = 38.0
    m.place("kh.pumpkin_furnace", FX, 0, oid="furnace")            # its mouth pours at x 36.2; its limbs h 8.6 and 8.5
    basin(m, "furnace_floor", 28, 47, 0, 0.6)                      # the floor before it: 11.4 m2, the rest of a pour runs off
    for kid, x in (("kh.trip_root", 26.4), ("kh.trip_root_b", 32.0), ("kh.trip_root_c", 43.6)):
        m.place(kid, x, 0, props={"machine": "furnace"})

    m.place("kh.toadstool", 5, 0)
    road = lay(m, 9.0, [("kh.hanging_walkway", 10.5, 0), ("kh.mossy_limb", 11, 1.5), ("kh.hanging_cage", 10, 2.2)])
    limbs = sorted((min(p[0] for p in c["points"]) / PX, max(p[0] for p in c["points"]) / PX, -c["points"][0][1] / PX)
                   for c in kind("kh.pumpkin_furnace")["colliders"] if c["role"] == "oneway")
    west_limb, east_limb = ((FX + a, FX + b, round(up, 3)) for a, b, up in limbs)   # a goal on one stands at its exact top
    crown = put_top(m, "kh.mossy_limb", west_limb[1] + 0.5, 14.5)  # over the furnace's crown (h 13)
    road += lay(m, east_limb[1], [("kh.rotten_bridge", 9, 1.5), ("kh.hanging_walkway", 11, 1.6), ("kh.mossy_limb", 13.5, 1.0)])

    B.mark(m, "spawn", 2.2, 0)
    B.mark(m, "respawn", 7.5, 0)
    B.mark(m, "respawn", 67.3, 3)
    B.mark(m, "nest", 24.2, 0, foe="crab")                         # nests and goals stand outside the Vine Zones: a zone
    B.mark(m, "nest", 64, 3, foe="crab")                           # deals a vine only where it has room on its floor
    B.soul_nest(m, 22, 20)
    B.soul_nest(m, 50, 24)
    mid = lambda e: round((e[0] + e[1]) / 2, 2)                    # noqa: E731
    B.goal(m, 9.6, 0, "claim")
    B.goal(m, mid(road[2]), 10, "claim")                           # on the cage on its chain
    B.goal(m, round(mid(west_limb), 2), west_limb[2], "claim")
    B.goal(m, mid(crown), 14.5, "claim")
    B.goal(m, 66, 3, "claim")
    B.goal(m, 40.5, 0, "protect")                                  # under the furnace: on the floor the lava takes
    B.goal(m, mid(road[1]), 11, "destroy")
    B.goal(m, round(mid(east_limb), 2), east_limb[2], "destroy")
    B.goal(m, mid(road[4]), 11, "destroy")                         # on the east walkway
    # Three zones with free floors (a vine roots on a floor cell no object covers): the west flat, the foot of the
    # east step, the east flat. None on the furnace's floor: the furnace stands over it.
    B.vine_zone(m, 15, 23, 0, 9)                                   # tall enough for a dealt tree under the limb at h 11
    B.vine_zone(m, 48, 52, 0, 6)
    B.vine_zone(m, 52, 60, 3, 9)

    spawn = (2.2, 0.0)
    quiet_sky(m, spawn)
    back = kd.back_layer(m, "Wood Back")
    for kid, x, h in (("kh.wood_tree_a", 8.5, 0), ("kh.wood_tree_c", 22.5, 0), ("kh.wood_tree_b", 54.5, 3),
                      ("kh.wood_tree_e", 65.5, 3)):
        deco(m, kid, x, h, back)
    for kid, x, h in (("kh.gravestone_g", 23.4, 0), ("kh.lantern_c", 49.6, 0), ("kh.gravestone_c", 58.6, 3),
                      ("kh.mushrooms", 16.4, 0)):
        deco(m, kid, x, h, back)                                   # behind the fight: a Vine Zone's floor stays free
    kd.swap_ground(m, lambda d, x, h: "ground.khw_path" if d == E else None)
    kd.hide(m)


# ---------------------------------------------------------------------------- X1

def lava_wheel(m):
    """X1 The Lava Wheel (64 x 34 m; KingdomOfHorrorMaps.gdd §3c).

    The subject: the Lava Wheel, the castle's great iron water-wheel turned in its moat by lava. It
    turns slowly; every 16.5 s it shakes and glows (2.5 s of warning) and spins fast, ladling six
    seconds of lava into the moat (0.75 m deep), which drains in about eight. Cross the moat between
    turns, or over it.
    Low road: the wood and its haunted tree (cut it), down through the moat under the wheel, the east
    bank, the gate's passage under the castle wall with its vine (thick and fast: cut it), the court.
    High road (souls above it): a toadstool, the limb over the tree, two cages on their chains over the
    moat, a limb and a plank bridge to the wall's top; inside, hoardings climb back up to it.
    """
    E, S = B.EARTH, B.STONE
    B.ground(m, 0, 16, 0, E)                                       # the wood
    B.ground(m, 16, 32, -4, S)                                     # the moat: 16 m wide, 4 m deep, dry between turns
    B.ground(m, 32, 64, 0, S)                                      # the east bank, the passage, the court
    B.ground(m, 42, 48, 13, S, down_to=6)                          # the castle wall, over a passage 6 m high
    B.tree(m, "tree", 11.5, 0)
    m.place("kh.lava_wheel", 24.0, -4, oid="wheel")                # its feet on the moat's bed; it ladles at x 27.4
    basin(m, "moat", 16, 32, -4, 0)
    B.vine(m, "gate_vine", 45, 0, "up", 6, 3, "fast", grown=True)  # in the passage

    m.place("kh.toadstool", 4.6, 0)
    road = lay(m, 7.5, [("kh.mossy_limb", 10.5, 0), ("kh.hanging_cage", 9.5, 2.0), ("kh.hanging_cage", 10.5, 2.6),
                        ("kh.mossy_limb", 12, 2.2), ("kh.rotten_bridge", 12.5, 1.2)])
    for h in (4.5, 9):
        put_top(m, "kh.hoarding", 48.4, h)                         # inside the court, back up to the wall's top (13)

    B.mark(m, "spawn", 2.0, 0)
    B.mark(m, "respawn", 1, 0)
    B.mark(m, "respawn", 62.5, 0)
    B.mark(m, "nest", 17.5, -4, foe="crab")                        # in the moat: the wheel's lava burns crabs too
    B.mark(m, "nest", 49.5, 0, foe="crab")
    B.soul_nest(m, 24, 20)
    B.soul_nest(m, 47, 24)
    mid = lambda e: round((e[0] + e[1]) / 2, 2)                    # noqa: E731
    B.goal(m, 7, 0, "claim")
    B.goal(m, 21.5, -4, "claim")                                   # on the moat's bed: between turns
    B.goal(m, mid(road[3]), 12, "claim")
    B.goal(m, 45, 13, "claim")                                     # on the wall's top
    B.goal(m, 61.5, 0, "claim")
    B.goal(m, 40, 0, "protect")
    B.goal(m, mid(road[0]), 10.5, "destroy")
    B.goal(m, 59, 0, "destroy")
    B.goal(m, 50.75, 9, "destroy")                                 # on the upper hoarding
    B.vine_zone(m, 33, 38, 0, 6)                                   # the east bank,
    B.vine_zone(m, 53, 57.5, 0, 6)                                 # the court,
    B.vine_zone(m, 24.5, 31, -4, 2)                                # and the moat under the wheel's ladle

    spawn = (2.0, 0.0)
    quiet_sky(m, spawn)
    back = kd.back_layer(m, "Moat Back")
    for kid, x, h in (("kh.wood_tree_b", 5.5, 0), ("kh.wood_tree_d", 14.0, 0), ("kh.tower_keep", 57.0, 0)):
        deco(m, kid, x, h, back)
    for x, upper, lower in ((16.0, "kh.wall_block", "kh.wall_block_b"), (19.9, "kh.wall_block_f", "kh.wall_block_d"),
                            (23.8, "kh.wall_block_c", "kh.wall_block_e"), (27.7, "kh.wall_block", "kh.wall_block_g")):
        deco(m, lower, x + 2.0, -4.3, back)                         # the moat's far wall
        deco(m, upper, x + 2.0, round(-PIL_size(upper)[1] / PX, 3), back)
    for kid, x, h in (("kh.lantern_b", 34.4, 0), ("kh.wall_torch", 41.3, 7.5), ("kh.wall_torch_b", 48.7, 7.5),
                      ("kh.banner", 44.0, 9.0)):
        deco(m, kid, x, h)

    def ground_of(d, x, h):                                        # only the two grounds: a Vine Zone cell stays one
        if d == E:
            return "ground.khw_path"
        if d == S:
            top = -4 if 16 <= x < 32 else 0
            surface = abs(h - top) < 0.01 or (42 <= x < 48 and abs(h - 13) < 0.01)
            return "ground.khc_walk" if surface else "ground.khc_rock"
        return None
    kd.swap_ground(m, ground_of)
    kd.hide(m)


MAPS = {
    "H1": ("kh_hollow_yard", "The Hollow Yard", "high-ground", 42, 30, -5, hollow_yard),
    "L1": ("kh_drowned_path", "The Witch's Cauldron", "low-ground", 64, 30, -5, witch_cauldron),
    "S1": ("kh_hanging_wood", "The Pumpkin Furnace", "sea-level", 68, 32, -4, pumpkin_furnace),
    "X1": ("kh_mire_to_gate", "The Lava Wheel", "sea-level", 64, 34, -5, lava_wheel),
}


# ---------------------------------------------------------------------------- B1

BOSS_SOURCE = REPO / "Maps" / "horror_pumpkings_castle.json"
BOSS_DRAFT = BOSS_SOURCE                    # edited in place since v0.17.25; running it again changes nothing
KEEP_RISE_M = 6.5        # the keep stands on higher ground behind the bailey wall: its face shows over the battlements, its foot stays behind them


BAILEY_FLOOR = 32.0      # the courts' floor, metres over the boss map's bottom
# The traps (KingdomOfHorror.gdd §5.8): (id, pivot x, pivot h over the map's bottom, faces west, its court's basin, x0, x1,
# delaySec). The gargoyle's pivot is its bracket's foot (the picture's bottom left); its back is set into the wall's face.
GARGOYLES = (
    ("gargoyle_gate", 59.75, 39.0, True, "outer_bailey", 50, 60, 0.0),        # the gatehouse's west face, over the outer bailey
    ("gargoyle_tower", 98.25, 40.0, False, "east_court", 98, 112, 12.75),     # the tall tower's east face, over the east court
)


def boss_castle():
    """B1 PumpKing's Castle: the boss map as it is fought (its ground, planks, vines and markers are not moved),
    with its backdrop and its traps edited again. The far and middle bands of repeated castles go; the Pumpkin Keep,
    the realm's subject, stands behind the inner bailey between the gatehouse and the tall tower; the sky and its moon
    stay. Since v0.18.3 two Lava Gargoyles guard the side courts half a turn apart (`delaySec`): every 12.75 s one of
    the two courts burns for 5 s; a blow while one warns or pours silences it for 12 s. The inner bailey, the boss's
    arena, never burns. The castle's inside is rock, only its walks are paved. Running it again changes nothing."""
    doc = json.loads(BOSS_SOURCE.read_text(encoding="utf-8"))
    doc["Layers"] = [layer for layer in doc["Layers"] if layer["Name"] != "Pumpkin Keep"]     # laid again below
    field = next(layer for layer in doc["Layers"] if layer["Role"] == "battlefield")
    H = field["GridH"]
    # the bailey's floor: the highest ground cell under the keep's middle
    keep_x = 78.5
    column = [t["Y"] for t in field["Tiles"] if t["X"] == int(keep_x) and t["DefId"].startswith("ground.")]
    floor_row = min(column)
    dropped = [layer["Name"] for layer in doc["Layers"] if layer["Name"] in ("Castle Far", "Castle Middle")]
    doc["Layers"] = [layer for layer in doc["Layers"] if layer["Name"] not in dropped]
    near = next(i for i, layer in enumerate(doc["Layers"]) if layer["Name"] == "Castle Near")
    keep = dict(doc["Layers"][near], Name="Pumpkin Keep", Tiles=[],
                Objects=[{"Id": "keep", "Kind": "kh.pumpkin_keep", "X": keep_x * PX, "Y": (floor_row - KEEP_RISE_M) * PX}])
    doc["Layers"].insert(near, keep)

    # the traps: each gargoyle and the basin of the court under it
    ours = {g[0] for g in GARGOYLES} | {g[4] for g in GARGOYLES}
    objects = [o for o in field.get("Objects", []) if o["Id"] not in ours]
    for oid, x, h, west, court, x0, x1, delay in GARGOYLES:
        o = {"Id": oid, "Kind": "kh.lava_gargoyle", "X": round(x * PX, 2), "Y": round((H - h) * PX, 2)}
        if west:
            o["FlipX"] = True
        if delay:
            o["Props"] = {"delaySec": f"{delay:g}"}
        objects.append(o)
        objects.append({"Id": court, "Kind": "core.basin", "X": x0 * PX, "Y": (H - BAILEY_FLOOR) * PX,
                        "Props": {"liquid": "Lava", "w": f"{x1 - x0:g}", "depth": "0.6"}})
    field["Objects"] = objects

    # the look: the castle's inside is rock, a cell with open air over it is paved
    ground = {(t["X"], t["Y"]) for t in field["Tiles"] if t["DefId"].startswith("ground.")}
    swapped = 0
    for t in field["Tiles"]:
        if t["DefId"] in ("ground.khc_walk", "ground.khc_rock"):
            new = "ground.khc_rock" if (t["X"], t["Y"] - 1) in ground else "ground.khc_walk"
            swapped += new != t["DefId"]
            t["DefId"] = new
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    BOSS_DRAFT.write_text(json.dumps(doc, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    return {"dropped": dropped, "floor_row": floor_row, "grid_h": H, "keep_at": [keep_x, floor_row],
            "traps": [g[0] for g in GARGOYLES], "rock": swapped}


def build(key):
    map_id, name, band, w, h, bottom, make = MAPS[key]
    m = B.KhMap(map_id, name, w, h, bottom, band)
    m.field()
    make(m)
    return m.finish()


def main(argv):
    wanted = [a.upper() for a in argv] or list(MAPS) + ["B1"]
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    if "B1" in wanted:
        wanted.remove("B1")
        did = boss_castle()
        print(f"wrote {BOSS_DRAFT.relative_to(REPO)}: the boss map with {', '.join(did['dropped'])} dropped and the Pumpkin Keep "
              f"behind the bailey (floor row {did['floor_row']} of {did['grid_h']}), traps {', '.join(did['traps'])}, {did['rock']} cells to rock")
    for key in wanted:
        m = build(key)
        path = OUT_DIR / f"{m.id}.json"
        doc = m.write(path)
        objs = sum(len(layer.get("Objects", [])) for layer in doc["Layers"])
        tiles = [t for layer in doc["Layers"] for t in layer.get("Tiles", [])]
        zone = sum(1 for t in tiles if t["DefId"] == B.ZONE)
        print(f"wrote {path.relative_to(REPO)}: {m.w} x {m.h} m, {objs} objects, "
              f"{len(tiles) - zone} terrain cells, {zone} Vine Zone cells, format {doc['Version']}")


if __name__ == "__main__":
    main(sys.argv[1:])
