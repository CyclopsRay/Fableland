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


def quiet_sky(m, spawn):
    """The backdrop of every map edited again: the sky and its moon, nothing repeated behind the subject."""
    m.canvas = kd.load("Sky")["canvas"]
    kd.back_sets(m, "Sky", spawn)


# ---------------------------------------------------------------------------- H1

def hollow_yard(m):
    """H1 The Hollow Yard — "Cross the lava or ride the dragon" (64 x 36 m).

    The subject: the Lava Dragon, asleep on a length of the wall-walk over the lava channel, pouring
    its fall of lava off the wall's east end. The wall-walk is BROKEN either side of it.

    Low road (short, and it costs): from the west yard a hop onto a block of stone in the lava, the low
    bridge with the gate's vine on it (9 m, thick, fast: cut it), a rotten plank bridge that gives way
    under you, then through the lava's curtain to a second block and the east yard.
    High road (open, haunted by souls): up the west tower's hoardings to the wall-walk, over a row of
    spikes, across a rotten bridge onto the dragon's wall; onto its saddle and its neck, and a jump from
    the neck clears the lava it pours; or down to a cage swinging on its chain beside the fall.
    """
    S = B.STONE
    B.ground(m, 0, 20, 0, S)                                      # the yard, either side of the channel
    B.ground(m, 44, 64, 0, S)
    B.ground(m, 20, 44, -2, S)                                    # the channel's rock bed
    B.lava(m, 20, 44, -2, -1)                                     # lava, its surface at h -1
    for x0 in (6, 52):                                            # two towers over their passages (5 m high)
        B.ground(m, x0, x0 + 4, 15, S, down_to=5)

    # --- the high road, west to east
    for h in (5, 10):
        put_top(m, "kh.hoarding", 10.2, h)                        # hoardings up the west tower's inner face
        put_top(m, "kh.hoarding", 47.2, h)                        # and the east tower's
    put_top(m, "kh.stone_bridge", 10, 15)                         # the wall-walk's west length: x 10-18
    m.place("kh.iron_spikes", 15.5, 15)                           # a row of spikes on it
    put_top(m, "kh.rotten_bridge", 18.3, 15)                      # it gives way: x 18.3-21.5
    WALL_H = 12.0                                                  # the dragon's wall is a ruin of its own, 3 m under the walk
    v0, v1, _ = top_of("kh.dragon_viaduct")
    put_top(m, "kh.dragon_viaduct", 38.5 - (v1 - v0), WALL_H)     # ONE building: its piers stand in the lava, its walk ends at x 38.5
    dragon_x = 34.2
    m.place("kh.lava_dragon", dragon_x, WALL_H, oid="dragon")     # saddle 4.5 m over the wall, neck 5.4 m
    spout = next(s["at"] for s in kind("kh.lava_dragon")["sockets"] if s["name"] == "attach:spout")
    fall_x, fall_h = dragon_x + spout[0] / PX, WALL_H - spout[1] / PX
    B.lava(m, fall_x - 0.5, fall_x + 0.5, -1, fall_h - 0.4)       # the fall: a burning curtain, wall-top to channel
    put_top(m, "kh.hanging_cage", 40.6, 13.5, oid="cage")         # a cage swinging on its chain, half-way up to the east walk
    put_top(m, "kh.stone_bridge", 44, 15)                         # the wall-walk's east length: x 44-52


    # --- the low road
    put_top(m, "kh.stone_ledge", 21.3, 0.5)                       # a block of stone in the lava, its top just over the yard's level
    B.ground(m, 26, 34, 0, S, down_to=-2)                         # the low bridge's body: solid from the bed up, so the
    put_top(m, "kh.stone_bridge", 26, 0)                          # channel's bed is no way round the gate (x 26-34)
    B.tree(m, "bridge_tree", 30, 0)                               # the gate: a haunted tree, 9 m over the bridge (cut it). It was
                                                                  # a vine 3 m thick; the owner: "那么大的藤蔓为什么不换成树？"
    put_top(m, "kh.rotten_bridge", 34.4, 0)                       # x 34.4-37.6, and it gives way
    put_top(m, "kh.stone_ledge", 40.5, 0.5)                       # a second block east of the curtain

    B.mark(m, "spawn", 2, 0)
    B.mark(m, "respawn", 4, 0)
    B.mark(m, "respawn", 60, 0)
    B.mark(m, "nest", 14, 0, foe="crab")
    B.mark(m, "nest", 51, 0, foe="crab")
    B.soul_nest(m, 20, 23)
    B.soul_nest(m, 46, 23)
    B.goal(m, 3, 0, "claim")
    B.goal(m, 61, 0, "claim")
    B.goal(m, 27.5, 0, "claim")
    B.goal(m, dragon_x, WALL_H + 4.5, "claim")                    # on the dragon's saddle
    B.goal(m, 48, 15, "claim")
    B.goal(m, 32.5, 0, "protect")
    B.goal(m, 12.5, 5, "destroy")                                 # on a hoarding of each tower, and on the walk
    B.goal(m, 49.5, 5, "destroy")
    B.goal(m, 12, 15, "destroy")

    B.vine_zone(m, 15, 20, 0, 6)                                  # the yards by the channel: a dealt vine is hopped
    B.vine_zone(m, 44, 49, 0, 6)

    # --- the look: the sky and its moon, nothing repeated; the towers' and the walk's trimmings
    spawn = (2.0, 0.0)
    m.canvas = kd.load("Sky")["canvas"]
    kd.back_sets(m, "Sky", spawn)
    back = kd.back_layer(m, "Castle Back")
    for x in (8, 54):
        deco(m, "kh.battlement", x, 15, back)                     # crenels on the towers' tops
        deco(m, "kh.window_a", x, 9.0)                            # on the towers' faces (pictures on the battlefield)
        deco(m, "kh.wall_torch", x - 1.3, 6.2)
        deco(m, "kh.wall_torch_b", x + 1.3, 12.0)
    deco(m, "kh.banner", 14, 12.2, back)                          # banners hang under the walk
    deco(m, "kh.banner_b", 48, 12.2, back)
    deco(m, "kh.chain_hook", 41.6, 22.6, back)                    # the cage's chain runs on up
    kd.swap_ground(m, lambda d, x, h: "ground.khc_walk" if d in (S, B.EARTH) else None)   # the tree's mound too
    kd.hide(m)
    lava = kd.front_layer(m, "Castle Lava")
    for x in (20.0, 28.0, 36.0):                                  # the channel's lava
        kd.put(m, "deco.khc_lava", x, -5.0, lava)
    kd.put(m, "deco.khc_lavafall_foot", fall_x - 1.0, -2.0, lava)
    h = 0.0
    while h + 4.0 <= fall_h - 1.5:
        kd.put(m, "deco.khc_lavafall", fall_x - 1.0, h, lava)
        h += 4.0
    kd.put(m, "deco.khc_lavafall_top", fall_x - 1.0, h, lava)
    kd.put(m, "deco.khc_splash", fall_x - 2.0, -1.6, lava)


# ---------------------------------------------------------------------------- L1

def drowned_path(m):
    """L1 The Drowned Path — "Through the Giant" (64 x 30 m).

    The subject: the Hollow Giant, the colossal dead tree on the middle bank; the path runs through the
    arch in its trunk and the gate's vine stands in it (9 m: cut it). Either side of its bank the water
    is 18 m wide and 3 m deep now, not four 4 m gaps.
    Low road: wade (slow, and the Vine Zones deal vines into the water), or step: mossy stones that hold
    and lily pads that sink under you, 2.6 to 3 m apart.
    High road (souls above it): a stump and a limb on each shore, a walkway swinging on its ropes up to
    the two great boughs that cross over the gate at h 12; a toadstool on the east shore throws you up.
    """
    E = B.EARTH
    for x0, x1 in ((0, 9), (27, 37), (55, 64)):                    # two shores and the Giant's bank
        B.ground(m, x0, x1, 0, E)
    waters = ((9, 27), (37, 55))
    for x0, x1 in waters:
        B.ground(m, x0, x1, -3, E)
        B.water(m, x0, x1, -3, 0)

    # --- the low road over the water
    lay(m, 9.0, [("kh.mire_stone_d", 1.0, 1.4), ("kh.lily_pads", 0.25, 2.6), ("kh.mire_stone_c", 1.7, 2.6)])
    lay(m, 37.0, [("kh.lily_pads_b", 0.25, 1.6), ("kh.mire_stone", 1.6, 2.6), ("kh.lily_pads", 0.25, 2.8)])
    B.vine(m, "gate_vine", 32, 0, "up", 9, 1, "medium")            # the gate, in the Giant's arch

    # --- the high road
    m.place("kh.stump", 7.6, 0)
    west = lay(m, 9.5, [("kh.mossy_limb", 6, 0), ("kh.hanging_walkway", 9, 1.7), ("kh.mossy_limb", 12, 1.3)])
    east = lay(m, west[-1][1], [("kh.mossy_limb", 12, 0.8), ("kh.hanging_walkway", 9, 1.4), ("kh.mossy_limb", 6, 1.5)])
    m.place("kh.toadstool", 58, 0)                                 # up from the east shore

    B.mark(m, "spawn", 3, 0)
    B.mark(m, "respawn", 1.2, 0)
    B.mark(m, "respawn", 63, 0)
    B.mark(m, "nest", 28.3, 0, foe="crab")
    B.mark(m, "nest", 60, 0, foe="crab")
    B.soul_nest(m, 20, 17)
    B.soul_nest(m, 44, 17)
    B.goal(m, 5.2, 0, "claim")
    B.goal(m, 30, 0, "claim")
    B.goal(m, 61.5, 0, "claim")
    B.goal(m, 11.5, 6, "claim")
    B.goal(m, 30.5, 12, "claim")
    B.goal(m, 34.5, 0, "protect")
    B.goal(m, 56, 0, "destroy")
    B.goal(m, 16, 6, "destroy")
    B.goal(m, 40, 12, "destroy")
    for x0, x1 in waters:                                          # vines are dealt into the water, up to h 3
        B.vine_zone(m, x0, x1, -3, 3)

    spawn = (3.0, 0.0)
    quiet_sky(m, spawn)
    water_art(m, waters, -3)
    back = kd.back_layer(m, "Mire Back")
    for kid, x, h in (("kh.mire_tree_a", 3.5, 0), ("kh.mire_tree_f", 14, -0.4), ("kh.mire_tree_h", 23, -0.4),
                      ("kh.hollow_giant", 32, 0), ("kh.mire_tree_g", 43, -0.4), ("kh.mire_tree_d", 51, -0.4),
                      ("kh.mire_tree_b", 61, 0)):
        deco(m, kid, x, h, back)
    for kid, x in (("kh.reeds", 8.3), ("kh.reeds_c", 27.8), ("kh.lantern_pole", 35.9), ("kh.reeds_b", 55.9)):
        deco(m, kid, x, 0)
    kd.swap_ground(m, lambda d, x, h: "ground.khm_bank" if d == E else None)
    kd.hide(m)


# ---------------------------------------------------------------------------- S1

def hanging_wood(m):
    """S1 The Hanging Wood — "Under the Great Lantern" (68 x 32 m).

    The subject: the Great Lantern, the giant carved pumpkin hung on its chains over the middle of the
    wood; its mossy top is the middle of the high road.
    Low road: the path in three flats, three haunted trees standing on it (cut each), a thorn bramble
    to hop on two of the flats, the Vine Zones between.
    High road (souls above it): nothing on it stands still for long: a toadstool throws you up to a
    walkway swinging on its ropes, a limb, a second walkway, the lantern's top, a third walkway, a limb,
    a plank bridge that gives way, a last limb; a second toadstool comes up from the east.
    """
    E = B.EARTH
    B.ground(m, 0, 22, 0, E)
    B.ground(m, 22, 46, 3, E)
    B.ground(m, 46, 68, 6, E)
    B.tree(m, "tree_west", 12, 0)
    B.tree(m, "tree_middle", 38.5, 3)                            # east of the lantern, so the lantern is seen whole
    B.tree(m, "tree_east", 57, 6)
    m.place("kh.thorn_bramble", 19.5, 0)
    m.place("kh.thorn_bramble", 43, 3)

    m.place("kh.toadstool", 4.2, 0)
    road = lay(m, 5.5, [("kh.hanging_walkway", 10, 0), ("kh.mossy_limb", 11, 1.5), ("kh.hanging_walkway", 12, 1.6)])
    cap = put_top(m, "kh.great_lantern", road[-1][1] + 1.9, 13, oid="lantern")
    road += lay(m, cap[1], [("kh.hanging_walkway", 14, 1.8), ("kh.mossy_limb", 16, 1.6), ("kh.rotten_bridge", 16, 1.0),
                            ("kh.mossy_limb", 16, 1.0)])
    put_top(m, "kh.mossy_limb", cap[0] - 2.4, 17.9)                # the bough the lantern hangs from
    m.place("kh.toadstool", 64, 6)

    B.mark(m, "spawn", 2.2, 0)
    B.mark(m, "respawn", 9, 0)
    B.mark(m, "respawn", 66.5, 6)
    B.mark(m, "nest", 15.2, 0, foe="crab")
    B.mark(m, "nest", 49, 6, foe="crab")
    B.soul_nest(m, 22, 20)
    B.soul_nest(m, 48, 24)
    B.goal(m, 6.8, 0, "claim")
    B.goal(m, 26, 3, "claim")
    B.goal(m, 61.5, 6, "claim")
    B.goal(m, 16.5, 11, "claim")
    B.goal(m, 47, 16, "claim")
    B.goal(m, 32.3, 3, "protect")                                 # under the lantern
    B.goal(m, 17, 0, "destroy")
    B.goal(m, 52.5, 6, "destroy")
    B.goal(m, 61, 16, "destroy")
    B.vine_zone(m, 13, 22, 0, 6)
    B.vine_zone(m, 24, 30, 3, 9)
    B.vine_zone(m, 34, 37, 3, 9)
    B.vine_zone(m, 47, 55, 6, 12)

    spawn = (2.2, 0.0)
    quiet_sky(m, spawn)
    back = kd.back_layer(m, "Wood Back")
    for kid, x, h in (("kh.wood_tree_a", 8.5, 0), ("kh.wood_tree_c", 27.5, 3), ("kh.wood_tree_b", 42.5, 3),
                      ("kh.wood_tree_a", 53, 6), ("kh.wood_tree_c", 65, 6)):
        deco(m, kid, x, h, back)
    for kid, x, h in (("kh.gravestone_g", 23.6, 3), ("kh.lantern_c", 45.2, 3), ("kh.gravestone_c", 59.6, 6)):
        deco(m, kid, x, h)
    kd.swap_ground(m, lambda d, x, h: "ground.khw_path" if d == E else None)
    kd.hide(m)


# ---------------------------------------------------------------------------- X1

def mire_to_gate(m):
    """X1 From Mire to Gate — "The whole climb" (72 x 42 m).

    The subject: the Grinning Gate, the castle's gate tower carved as the pumpkin king's head, at the top
    of the climb; the gate's vine stands in its mouth (thick, fast, grown: cut it) and its crown, 12.8 m
    up, is the wall's top.
    The mire: 18 m of water with lily pads that sink and stones that hold. The wood: a haunted tree on
    the path (cut it), a bramble on the upper flat; a toadstool throws you up to the limb over the tree,
    then a swinging walkway, a second limb, a cage swinging on its chain and a plank bridge that gives
    way, and from it one jump onto the gate's crown. Inside, hoardings climb back up to the crown.
    """
    E, S = B.EARTH, B.STONE
    B.ground(m, 0, 4, 0, E)                                        # the west shore
    B.ground(m, 4, 22, -2, E)                                      # the mire: 18 m of water, 2 m deep
    B.water(m, 4, 22, -2, 0)
    stones = lay(m, 4.0, [("kh.lily_pads", 0.25, 1.4), ("kh.mire_stone_d", 1.0, 2.4), ("kh.lily_pads_b", 0.25, 2.4),
                          ("kh.mire_stone_g", 1.0, 2.4)])
    B.ground(m, 22, 34, 0, E)                                      # the wood
    B.ground(m, 34, 46, 4, E)
    B.tree(m, "tree", 30, 0)
    m.place("kh.thorn_bramble", 39.5, 4)
    B.ground(m, 46, 72, 8, S)                                      # the rock
    B.ground(m, 58, 64, 21, S, down_to=14)                         # the gate's wall, over a passage 6 m high
    m.place("kh.grinning_gate", 61, 8, oid="gate")                 # the picture of it: x 56.3-65.7, its crown at the wall's top
    B.vine(m, "gate_vine", 61, 8, "up", 5, 3, "fast", grown=True)
    for h in (13, 17.5):
        put_top(m, "kh.hoarding", 66.4, h)                         # inside the court, back up to the crown

    m.place("kh.toadstool", 23.4, 0)
    lay(m, 23.5, [("kh.mossy_limb", 10, 0), ("kh.hanging_walkway", 11, 1.7), ("kh.mossy_limb", 12, 1.5),
                  ("kh.hanging_cage", 14, 1.0), ("kh.rotten_bridge", 16.5, 0.6)])

    B.mark(m, "spawn", 2.2, 0)
    B.mark(m, "respawn", 1, 0)
    B.mark(m, "respawn", 48.4, 8)
    B.mark(m, "nest", 26, 0, foe="crab")
    B.mark(m, "nest", 69.5, 8, foe="crab")
    B.soul_nest(m, 44, 21)
    B.soul_nest(m, 60, 31)
    sx = (stones[1][0] + stones[1][1]) / 2
    B.goal(m, round(sx, 1), 1.0, "claim")                          # on the first stone in the mire
    B.goal(m, 27.8, 0, "claim")
    B.goal(m, 52.4, 8, "claim")
    B.goal(m, 67.5, 8, "claim")
    B.goal(m, 61, 21, "claim")                                     # on the gate's crown
    B.goal(m, 36.5, 4, "protect")
    B.goal(m, 32.6, 0, "destroy")
    B.goal(m, 50.4, 8, "destroy")                                 # on the rock: none stands inside a Vine Zone
    B.goal(m, 45, 12, "destroy")
    B.vine_zone(m, 41, 46, 4, 10)                                  # the upper flat, and before the gate
    B.vine_zone(m, 54, 57, 8, 13)

    spawn = (2.2, 0.0)
    quiet_sky(m, spawn)
    water_art(m, ((4, 22),), -2)
    back = kd.back_layer(m, "Climb Back")
    for kid, x, h in (("kh.mire_tree_b", 1.5, 0), ("kh.mire_tree_f", 13, -0.4), ("kh.wood_tree_b", 27, 0),
                      ("kh.wood_tree_d", 42, 4), ("kh.wood_tree_c", 51.2, 8), ("kh.tower_keep", 69.5, 8)):   # the cage hangs in the last tree
        deco(m, kid, x, h, back)
    for kid, x, h in (("kh.reeds_b", 3.6, 0), ("kh.lantern_b", 35.2, 4), ("kh.wall_torch", 55.6, 11.5)):
        deco(m, kid, x, h)

    def ground_of(d, x, h):                                        # only the two grounds: a Vine Zone cell stays one
        if d == E:
            return "ground.khm_bank" if x < 22 else "ground.khw_path"
        if d == S:
            return "ground.khc_walk" if h > 8 else "ground.khc_rock"
        return None
    kd.swap_ground(m, ground_of)
    kd.hide(m)


MAPS = {
    "H1": ("kh_hollow_yard", "The Hollow Yard", "high-ground", 64, 36, -4, hollow_yard),
    "L1": ("kh_drowned_path", "The Drowned Path", "low-ground", 64, 30, -5, drowned_path),
    "S1": ("kh_hanging_wood", "The Hanging Wood", "sea-level", 68, 32, -4, hanging_wood),
    "X1": ("kh_mire_to_gate", "From Mire to Gate", "sea-level", 72, 42, -4, mire_to_gate),
}


# ---------------------------------------------------------------------------- B1

BOSS_SOURCE = REPO / "Maps" / "horror_pumpkings_castle.json"
BOSS_DRAFT = BOSS_SOURCE                    # edited in place since v0.17.25; running it again changes nothing
KEEP_RISE_M = 6.5        # the keep stands on higher ground behind the bailey wall: its face shows over the battlements, its foot stays behind them


def boss_castle():
    """B1 PumpKing's Castle: the boss map as it is fought (its Battlefield layer is not touched: the
    ground, the planks, the vines, every marker), with its backdrop edited again. The far and middle
    bands of repeated castles go; the Pumpkin Keep, the realm's subject, stands behind the inner bailey
    between the gatehouse and the tall tower; the sky and its moon stay. Returns what it did."""
    doc = json.loads(BOSS_SOURCE.read_text(encoding="utf-8"))
    doc["Layers"] = [layer for layer in doc["Layers"] if layer["Name"] != "Pumpkin Keep"]     # laid again below
    field = next(layer for layer in doc["Layers"] if layer["Role"] == "battlefield")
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
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    BOSS_DRAFT.write_text(json.dumps(doc, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    return {"dropped": dropped, "floor_row": floor_row, "grid_h": field["GridH"], "keep_at": [keep_x, floor_row]}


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
              f"behind the bailey (floor row {did['floor_row']} of {did['grid_h']})")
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
