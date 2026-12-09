#!/usr/bin/env python3
"""The Kingdom of Horror's four new maps, as greyboxes (`Docs/KingdomOfHorrorMaps.gdd` §3, §5 step 2).

    python3 Tools/realm_maps/build_kh_maps.py [L1 S1 H1 X1 ...]

Writes run maps (world KH, every ordinary goal, every hardship level, sealed), dealt in the Kingdom of
Horror by their band and listed in Testing:

    Maps/kh_drowned_path.json   L1 The Drowned Path    low-ground   64 x 26 m
    Maps/kh_hanging_wood.json   S1 The Hanging Wood    sea-level    68 x 30 m
    Maps/kh_hollow_yard.json    H1 The Hollow Yard     high-ground  60 x 34 m
    Maps/kh_mire_to_gate.json   X1 From Mire to Gate   sea-level    72 x 40 m

A greybox is what is stood on, solids, water, lava, Vine Zones, the vines and haunted trees placed by
hand, and markers - nothing else. Coordinates are §3's: `x` metres from the west edge, `h` metres above
the map's main floor (h = 0). Where §3's shape broke a reach of §2, the geometry below moved it and
says why at the spot (the hand-off, `Docs/_handoff/kh-greybox.md`, lists every move).

What it is built of - kinds that exist, and only the Dark Wood set's tiles, because a map holds one
realm's tiles (MapContentCheck: "mixes realm tile sets") and every map here paints the set's Vine Zone:
  ground       `ground.kh_earth` in the mire and the wood, `ground.kh_stone` in the castle (the set's
               castle stone, which the boss map's gatehouse is built of); whole 1 m cells, so every top
               shows the tile's light cap
  limbs        one-way lines (`core.grey_oneway`): roots and limbs tagged `ledge`, planks, hoardings and
               the wall-walk `deck` - drawn as light lines, lighter than the night around them
  swamp water  `core.grey_water` with the Forgotten City's wading medium (`softvolume.tf_water`: 40 % of
               top speed, 60 % of gravity; harmless and slow), on a bed of ground
  lava         `core.grey_hazard` with the existing lava (`res://Scenes/LavaHazard.tscn`: burn stacks, no
               shove), tagged `fire`
  Vine Zones   `rule.kh_vineZone` cells (KingdomOfHorror.gdd §7.2), painted only where a dealt vine at
               full length leaves the high road and every marker's body clear (`vine_zone`)
  obstacles    `kh.haunted_vine` and `kh.haunted_tree` copies placed by hand (§5.2, §5.3)
  markers      `core.*`: one spawn, two respawns, crab nests on the ground, soul nests (`foe: soul`) where
               §3 puts them, five claim points, one protect point, three destroy points
The foe table is the world's (`Data/Balance/Shared/FoeMix.json`: KH crab 50, soul 50): the maps name none.

Two steps per map, so the art pass never moves a collider:
  geometry_<map>(m)  every collider, obstacle, marker and rule cell;
  dress(m, key)      the pictures - empty until the Kingdom's kit exists (see `dress`).
"""

from __future__ import annotations

import os
import sys
from pathlib import Path

REPO = Path(os.environ.get("FABLELAND_REPO") or Path(__file__).resolve().parents[2])
sys.path.insert(0, str(REPO / "Tools" / "realm_maps"))
from mapkit import PX, MapError, ObjectMap, num, vine_props  # noqa: E402
import kh_dress as kd  # noqa: E402

OUT_DIR = REPO / "Maps"
CANVAS = "#111B3D"                        # the Dark Wood's night (TileSets: KingdomOfHorror)
EARTH, STONE = "ground.kh_earth", "ground.kh_stone"
ZONE = "rule.kh_vineZone"
SWAMP = "softvolume.tf_water"             # the game's wading water: harmless, slow
LAVA = "res://Scenes/LavaHazard.tscn"     # the game's lava: burn stacks, no shove
BODY_CLEAR = 1.5                          # metres kept clear each side of a marker's point: a 1.5 m body and room round it


class KhMap(ObjectMap):
    """An ordinary map of the Kingdom of Horror: world KH, every ordinary goal, every hardship level, sealed.
    It names no foe weights, so the world's mix spawns (crab 50, soul 50), and it remembers the boxes a
    Vine Zone must keep clear of: every marker's body and the space over every one-way top."""

    def __init__(self, map_id, name, w, h, bottom, band):
        super().__init__(map_id, name, "KH", w, h, bottom=bottom, canvas=CANVAS, terrain=band,
                         goals=("claim", "protect", "destroy", "slaughter"), hardship=(), bounds="sealed")
        self.keep_clear = []              # (x0, x1, h0, h1) metres: no Vine Zone cell overlaps one

    def to_json(self):
        doc = super().to_json()
        doc["FoeCompositions"] = []       # the world's default (FoeMix.json), not weights of its own
        return doc


# ---------------------------------------------------------------------------- the pieces

def ground(m, x0, x1, top, kind=EARTH, down_to=None):
    """Terrain: whole 1 m cells from x0 to x1, from height `top` down to `down_to` (the map's bottom)."""
    lo = m.bottom if down_to is None else down_to
    f = m.battlefield
    for r in range(m.row(top), m.row(lo)):
        for cx in range(int(x0), int(x1)):
            if f.free(cx, r):
                f.put(kind, cx, r)


def ledge(m, x0, x1, h, tag="ledge"):
    """A one-way top: a root or a limb (`ledge`), a plank, a hoarding or a wall-walk (`deck`). No Vine Zone
    cell comes within a metre under it or two metres over it, so a dealt vine never stands in its way."""
    m.keep_clear.append((x0 - 1, x1 + 1, h - 1, h + 3))
    return m.grey("oneway", line=[[x0, h], [x1, h]], tags=[tag])


def water(m, x0, x1, bed, surface):
    """Swamp water from its bed to its surface (the bed is ground: `ground` it first)."""
    return m.grey("water", rect=[x0, bed, x1, surface], tuning=SWAMP, tags=["water"])


def lava(m, x0, x1, h0, h1):
    """A body of lava (or a falling sheet of it): the greybox hazard with the lava's scene."""
    oid = m.grey("hazard", rect=[x0, h0, x1, h1], tags=["fire"])
    _object(m, oid)["Geometry"]["Scene"] = LAVA
    return oid


def vine(m, oid, x, h, direction, length, thickness, speed, grown=False):
    """A haunted vine placed by hand, rooted at (x, h) (`KingdomOfHorror.gdd` §5.2)."""
    props, shape = vine_props(direction, length, thickness, speed, grown)
    geometry = {"Shape": "rect", "Center": [num(c * PX) for c in shape["center"]],
                "Size": [num(v * PX) for v in shape["size"]]}
    (cx, cy), (w, hh) = shape["center"], shape["size"]
    m.keep_clear.append((x + cx - w / 2 - 1, x + cx + w / 2 + 1, h - cy - hh / 2 - 1, h - cy + hh / 2 + 1))
    return m.place("kh.haunted_vine", x, h, props=props, geometry=geometry, oid=oid)


def tree(m, oid, x, floor):
    """A haunted tree (a trunk 2 m wide and 8 m tall, §5.3) on a root mound 1 m high and as wide as the
    trunk. A jump's feet rise 8.27 m (60 ticks a second: 2048 px/s under 4096 px/s^2), so an 8 m trunk
    standing on the floor can be landed on and hopped; on its mound the trunk tops out 9 m over the path."""
    ground(m, x - 1, x + 1, floor + 1, EARTH, down_to=floor)
    m.keep_clear.append((x - 2, x + 2, floor, floor + 10))
    return m.place("kh.haunted_tree", x, floor + 1, oid=oid)


def mark(m, what, x, h, **props):
    """A marker whose body stands at (x, h); no Vine Zone cell is painted where that body stands."""
    m.keep_clear.append((x - BODY_CLEAR, x + BODY_CLEAR, h, h + 3))
    return m.marker(what, x, h, **props)


def goal(m, x, h, *modes):
    return mark(m, "goal", x, h, **{"for": ",".join(modes)})


def soul_nest(m, x, h):
    """A soul's nest, in the air (§2: 8 m or more over the low road). It is not a body on a floor."""
    return m.marker("nest", x, h, foe="soul")


def vine_zone(m, x0, x1, h0, h1):
    """The Vine Zone over every free cell from x0 to x1 and h0 to h1 that overlaps no `keep_clear` box.
    A dealt vine's body lies inside its zone (`RuleResolver.Room`), so what the zone keeps clear stays clear.
    Returns the number of cells painted."""
    f = m.battlefield
    n = 0
    for r in range(m.row(h1), m.row(h0)):
        lo, hi = m.top_h - r - 1, m.top_h - r              # the cell's heights
        for cx in range(int(x0), int(x1)):
            if not f.free(cx, r):
                continue
            if any(cx < bx1 and cx + 1 > bx0 and lo < bh1 and hi > bh0 for bx0, bx1, bh0, bh1 in m.keep_clear):
                continue
            f.put(ZONE, cx, r)
            n += 1
    if n == 0:
        raise MapError(f"{m.name}: the Vine Zone {x0}-{x1} x {h0}-{h1} has no cell left to paint")
    return n


def _object(m, oid):
    for o in m._objects.get(m.battlefield, []):
        if o["Id"] == oid:
            return o
    raise MapError(f"{m.name}: no object '{oid}'")


# ---------------------------------------------------------------------------- the maps (geometry)

def geometry_L1(m):
    """L1 The Drowned Path - "Wade, cut, or climb". Five banks at h 0 and four 4 m gaps of swamp water,
    flush with the banks and 3 m deep. The low road goes bank to bank; the gate's vine on the middle bank
    closes it. The high road: root steps, limbs at h 6 and h 12.
    Moved: the gate's vine is 9 m, not 8 (a jump's feet reach 8.27 m, so 8 m can be landed on); the middle
    h 6 limb ends at x 31, not 35 (the gate stands at x 33 and would have grown through it); the west h 12
    limb reaches x 32, not 28, so the high road crosses over the gate (28 to 36 was an 8 m gap); the gaps'
    zones stop below the high road (h 2 under the root steps, h 5 under the h 6 limbs, h 9 only in the gap
    the high road crosses at h 12); the middle bank has no zone (its claim, protect and crab nest stand there)."""
    for x0, x1 in ((0, 10), (14, 22), (26, 34), (38, 46), (50, 64)):        # the banks
        ground(m, x0, x1, 0)
    gaps = ((10, 14), (22, 26), (34, 38), (46, 50))
    for x0, x1 in gaps:                                                      # beds 3 m down, water flush
        ground(m, x0, x1, -3)
        water(m, x0, x1, -3, 0)

    ledge(m, 7, 10, 3)                                                       # root steps on both shores
    ledge(m, 50, 53, 3)
    for x0, x1 in ((11, 21), (25, 31), (39, 49)):                            # limbs at h 6
        ledge(m, x0, x1, 6)
    for x0, x1 in ((18, 32), (36, 46)):                                      # limbs at h 12
        ledge(m, x0, x1, 12)

    vine(m, "gate_vine", 33, 0, "up", 9, 1, "medium")                        # the path's gate

    mark(m, "spawn", 5, 0)
    mark(m, "respawn", 2, 0)
    mark(m, "respawn", 61, 0)
    mark(m, "nest", 30, 0, foe="crab")
    mark(m, "nest", 60, 0, foe="crab")
    soul_nest(m, 23, 14)
    soul_nest(m, 41, 14)
    goal(m, 8, 0, "claim")
    goal(m, 30, 0, "claim", "protect")
    goal(m, 60, 0, "claim")
    goal(m, 30, 6, "claim")
    goal(m, 41, 12, "claim")
    goal(m, 18, 0, "destroy")
    goal(m, 42, 0, "destroy")
    goal(m, 23, 12, "destroy")

    for (x0, x1), top in zip(gaps, (2, 5, 9, 2)):                            # a zone over each gap, from the bed
        vine_zone(m, x0, x1, -3, top)


def geometry_S1(m):
    """S1 The Hanging Wood - "The trees stand in your way". A path of earth in three flats, each 3 m above
    the last; three haunted trees stand on it; limbs cross over them.
    Moved: each tree stands on a root mound 1 m high (an 8 m trunk on the floor can be landed on, `tree`),
    so its top is 9 m over the path, and every limb over a tree is 1 m higher than §3 to stay a metre clear
    of it: h 10 (x 8-18), h 13 (x 22-36), h 16 (x 40-60); the claims and the destroy point on them rise with
    them. The zones keep clear of every marker's body and of the space under the limbs."""
    ground(m, 0, 22, 0)
    ground(m, 22, 44, 3)
    ground(m, 44, 68, 6)

    tree(m, "tree_west", 12, 0)
    tree(m, "tree_middle", 33, 3)
    tree(m, "tree_east", 55, 6)

    ledge(m, 3, 7, 5)                                                        # the root
    ledge(m, 8, 18, 10)                                                      # limbs over the trees
    ledge(m, 22, 36, 13)
    ledge(m, 40, 60, 16)
    ledge(m, 62, 66, 10, "deck")                                             # the plank down

    mark(m, "spawn", 3, 0)
    mark(m, "respawn", 9, 0)
    mark(m, "respawn", 65, 6)
    mark(m, "nest", 18, 0, foe="crab")
    mark(m, "nest", 48, 6, foe="crab")
    soul_nest(m, 20, 16)
    soul_nest(m, 45, 20)
    goal(m, 6, 0, "claim")
    goal(m, 28, 3, "claim")
    goal(m, 62, 6, "claim")
    goal(m, 30, 13, "claim")
    goal(m, 50, 16, "claim")
    goal(m, 40, 3, "protect")
    goal(m, 20, 0, "destroy")
    goal(m, 52, 6, "destroy")
    goal(m, 13, 10, "destroy")

    vine_zone(m, 14, 22, 0, 6)                                               # the floor between the trees,
    vine_zone(m, 22, 30, 3, 9)                                               # 6 m deep over each flat
    vine_zone(m, 36, 44, 3, 9)
    vine_zone(m, 44, 52, 6, 12)


def geometry_H1(m):
    """H1 The Hollow Yard - "Cross the lava or walk the wall". A paved yard either side of a lava channel,
    a bridge over it closed by a vine; two towers you cannot jump, a wall-walk between their tops.
    The towers are the castle's gatehouse as built (`horror_pumpkings_castle`): 15 m tall (not 14) with a
    passage 5 m high through the foot - without one the spawn, west of the west tower, could not leave -
    and hoardings at 5 m and 10 m on the inner faces; the wall-walk is at h 15 with them. The bridge's vine
    is the gatehouse's gate vine (3 m thick, fast, grown at the start), 9 m tall.
    Moved: the bridge's claim to x 27 and the protect point to x 33 (the vine stands on x 28.5-31.5); the
    wall-walk's claims and destroy point to h 15; the lava fall hangs from under the wall-walk at x 37 (it
    burns whoever crosses the east gap on the low road; the walk passes over it); the yard's zones are
    x 19-22 and x 38-41 (the hoardings' corners stay clear for the climb)."""
    ground(m, 0, 22, 0, STONE)                                               # the yard, either side
    ground(m, 38, 60, 0, STONE)
    ground(m, 22, 38, -2, STONE)                                             # the channel's rock bed
    ground(m, 26, 34, 0, STONE, down_to=-2)                                  # the bridge
    lava(m, 22, 26, -2, -1)                                                  # lava, its surface at h -1
    lava(m, 34, 38, -2, -1)
    lava(m, 36.5, 37.5, -1, 14)                                              # the lava fall

    for x0 in (6, 48):                                                       # the towers over their passages
        ground(m, x0, x0 + 6, 15, STONE, down_to=5)
    for x0, x1 in ((12, 15), (45, 48)):                                      # hoardings on the inner faces
        ledge(m, x0, x1, 5, "deck")
        ledge(m, x0, x1, 10, "deck")
    ledge(m, 12, 48, 15, "deck")                                             # the wall-walk, over the lava

    vine(m, "bridge_vine", 30, 0, "up", 9, 3, "fast", grown=True)

    mark(m, "spawn", 2, 0)
    mark(m, "respawn", 4, 0)
    mark(m, "respawn", 56, 0)
    mark(m, "nest", 16, 0, foe="crab")
    mark(m, "nest", 44, 0, foe="crab")
    soul_nest(m, 20, 20)
    soul_nest(m, 40, 20)
    goal(m, 3, 0, "claim")
    goal(m, 57, 0, "claim")
    goal(m, 27, 0, "claim")
    goal(m, 14, 15, "claim")
    goal(m, 46, 15, "claim")
    goal(m, 33, 0, "protect")
    goal(m, 18, 0, "destroy")
    goal(m, 42, 0, "destroy")
    goal(m, 30, 15, "destroy")

    vine_zone(m, 19, 22, 0, 6)                                               # the yard's corners by the channel
    vine_zone(m, 38, 41, 0, 6)


def geometry_X1(m):
    """X1 From Mire to Gate - "The whole climb". The mire's water and banks, the wood with its tree and
    limbs, then the castle's outer wall: 15 m of it on the rock, a passage closed by the gate's vine, a
    gate court inside and hoardings to climb back out (the gatehouse as built).
    Moved: a west shore x 0-4 for the spawn (§3 has water there), so the first bank is x 7-12 and the water
    x 4-7; the tree on its mound (`tree`) and the first limb at h 10, not 8 (a metre over the tree's top);
    a root step at h 5 (x 22-26) up to it (the floor to h 10 is beyond a jump); the plank at h 17, not 16
    (the wall's top is 23: a ledge 6 m up, not 7); its destroy point with it; the wood's claim at x 27 (a
    body at 28 would stand against the tree's mound); the mire's zones lie in the middle of its two gaps of water
    and stop at h 2 - the mire has no high road, so a vine dealt there must never close the way from the spawn (a
    zone over the whole mire up to h 6 did in three seeds of eight; up to h 2 over the banks too, vines on both
    sides of a gap still left a fighter running 6.5 m/s no room to take off or land)."""
    ground(m, 0, 4, 0)                                                       # the west shore
    for x0, x1 in ((4, 7), (12, 16)):                                        # the mire's water, 2 m deep
        ground(m, x0, x1, -2)
        water(m, x0, x1, -2, 0)
    ground(m, 7, 12, 0)                                                      # its two banks
    ground(m, 16, 22, 0)
    ground(m, 22, 34, 0)                                                     # the wood
    ground(m, 34, 46, 4)
    tree(m, "tree", 30, 0)
    ground(m, 46, 72, 8, STONE)                                              # the rock
    ground(m, 58, 64, 23, STONE, down_to=13)                                 # the wall, over its passage

    vine(m, "gate_vine", 61, 8, "up", 5, 3, "fast", grown=True)              # the gate's vine fills the passage
    ledge(m, 64, 67, 13, "deck")                                             # hoardings inside, 5 m and 10 m
    ledge(m, 64, 67, 18, "deck")

    ledge(m, 22, 26, 5)                                                      # a root step into the limbs
    ledge(m, 24, 36, 10)
    ledge(m, 38, 48, 12)
    ledge(m, 50, 56, 17, "deck")                                             # the plank below the wall's top

    mark(m, "spawn", 3, 0)
    mark(m, "respawn", 1.5, 0)
    mark(m, "respawn", 50, 8)
    mark(m, "nest", 26, 0, foe="crab")
    mark(m, "nest", 68, 8, foe="crab")
    soul_nest(m, 44, 20)
    soul_nest(m, 60, 28)
    goal(m, 9, 0, "claim")
    goal(m, 27, 0, "claim")
    goal(m, 52, 8, "claim")
    goal(m, 68, 8, "claim")
    goal(m, 61, 23, "claim")
    goal(m, 40, 4, "protect")
    goal(m, 19, 0, "destroy")
    goal(m, 44, 4, "destroy")
    goal(m, 53, 17, "destroy")

    vine_zone(m, 5, 6, -2, 2)                                                # the mire's water, mid-gap only and
    vine_zone(m, 13, 15, -2, 2)                                              # hoppable: the mire has no high road


# ---------------------------------------------------------------------------- the art pass

def dress(m, key):
    """The art pass (`KingdomOfHorrorMaps.gdd` §4, §5 step 4): the district's kit laid over the greybox.

    It only adds pictures: backdrop layers behind the battlefield, the structure's art as Decoration tiles
    (no collider) on layers of their own, a foreground; `draw: none` on the greybox one-ways, water and
    lava it paints over (`MapObjectArt.IsHiddenHelper`); the greybox's ground swapped for the kit's ground
    cell for cell. It never adds, moves or removes a collider, an obstacle, a marker or a Vine Zone cell:
    those are `geometry_*`'s, and the reach check (`KhMapsCheck`) holds them. Layout: `Tools/realm_maps/kh_dress.py`."""
    fn = DRESS.get(key)
    if fn is not None:
        m.canvas = kd.load("Sky")["canvas"]                               # the realm's night sky, above the plate
        fn(m)
    return m


def dress_H1(m):
    """The Hollow Yard in the Castle's kit: the castle's sky, far towers and viaduct; its great wall and its
    tower at the yard's ends, the cauldron on its chains over the channel; the yard, the towers and the
    bridge in the castle's stone; the bridge's face before the fighters and its parapet behind; the
    wall-walk built of bridge sections, balconies for the hoardings, banners under the walk, braziers;
    the lava and its fall poured from a dragon's mouth; the castle's battlement before it all."""
    A, spawn = "Castle", (2.0, 0.0)
    kd.back_sets(m, A, spawn)
    near = kd.back_layer(m, "Castle Near")
    kd.put(m, "deco.khc_near_tower", -1.0, -1.5, near)
    kd.put(m, "deco.khc_near_wall", 52.0, -1.5, near)
    kd.put(m, "deco.khc_corner_turret", 15.5, -0.5, near)                  # turrets over the yard's inner corners
    kd.put(m, "deco.khc_tower", 40.5, -0.5, near)
    kd.put(m, "deco.khc_cauldron_chains", 27.0, 21.0, near)               # hangs over the channel, above the walk
    back = kd.back_layer(m, "Castle Back")
    for x in (12, 20, 28, 36, 44):                                        # the wall-walk: bridge sections, tower to tower
        kd.put_line(m, A, "deco.khc_bridge_section", x, 15.0, back)
    kd.put(m, "deco.khc_bridge_parapet", 26.0, -kd.meta(A, "deco.khc_bridge_parapet")["footMeters"], back)
    for x0, x1 in ((12, 15), (45, 48)):                                   # balconies for the hoardings
        for h in (5.0, 10.0):
            kd.put_line(m, A, "deco.khc_balcony", x0 - 0.5, h, back)
    for x, tile in ((6, "deco.khc_battlement"), (48, "deco.khc_battlement")):
        kd.put(m, tile, x, 14.9, back)                                    # crenels on the towers' tops, behind the fight
    kd.put(m, "deco.khc_banner_4", 17.0, 8.6, back)                       # banners under the walk
    kd.put(m, "deco.khc_banner_5", 39.0, 10.6, back)
    for x in (5.0, 47.0):                                                 # each tower's passage framed by an arch
        kd.put(m, "deco.khc_gateway", x, -0.2, back)
    kd.put(m, "deco.khc_brazier", 15.5, 0.0, back)
    kd.put(m, "deco.khc_brazier", 42.5, 0.0, back)
    kd.swap_ground(m, lambda d, x, h: "ground.khc_walk" if d == STONE else None)
    kd.hide(m)
    front = kd.front_layer(m, "Castle Front")
    kd.put_line(m, A, "deco.khc_bridge_face", 26.0, 0.0, front)           # the bridge over the lava
    kd.put(m, "deco.khc_wall_block_5", 7.0, 10.0, front)                  # the towers' faces: a variant here and there
    kd.put(m, "deco.khc_window_arch", 8.0, 5.8, front)
    kd.put(m, "deco.khc_torch_c", 6.2, 6.6, front)
    kd.put(m, "deco.khc_wall_block_6", 49.0, 6.0, front)
    kd.put(m, "deco.khc_window_round", 50.0, 11.0, front)
    lava = kd.front_layer(m, "Castle Lava")
    for x in (22.0, 30.0):                                                # the channel's lava, its surface at h -1
        kd.put(m, "deco.khc_lava", x, -5.0, lava)
    for h in (-2.0,):
        kd.put(m, "deco.khc_lavafall_foot", 36.0, h, lava)                # the fall: foot, middles, mouth, spout
    for h in (0.0, 4.0, 8.0):
        kd.put(m, "deco.khc_lavafall", 36.0, h, lava)
    kd.put(m, "deco.khc_lavafall_top", 36.0, 12.0, lava)
    mx, my = kd.meta(A, "deco.khc_spout_front")["mouthMeters"]
    kd.put(m, "deco.khc_spout_front", 37.0 - mx, 14.0 + my - kd.size("deco.khc_spout_front")[1], lava)
    kd.put(m, "deco.khc_splash", 35.0, -1.6, lava)
    kd.sets(m, A, spawn, front=True)                                      # the battlement before it all


def dress_L1(m):
    """The Drowned Path in the Mire's kit: the realm's sky, the far castle and the drowned trees, the water
    reaching back to them; the concept's huge tree at the west shore and its crooked tree at the east, a
    lantern pole and dead swamp trees on the banks; the banks in the Mire's ground; swamp water in every
    gap, flush with the banks, behind them; limbs and root steps drawn where the high road's one-ways are;
    reeds and lilies at the water's edge; the reeds and stumps of the foreground."""
    A, spawn = "Mire", (5.0, 0.0)
    kd.back_sets(m, A, spawn)
    near = kd.back_layer(m, "Mire Near")
    kd.put(m, "deco.khm_near_tree", -1.0, -0.5, near)
    kd.put(m, "deco.khm_near_tree_b", 56.5, -0.5, near)
    for tile, x in (("deco.khm_swamp_tree_2", 12.5), ("deco.khm_swamp_tree_6", 26.0), ("deco.khm_swamp_tree_5", 36.5),
                    ("deco.khm_swamp_tree_9", 49.0)):
        kd.put(m, tile, x, -0.3, near)
    kd.put(m, "deco.khm_near_lantern", 16.0, -0.5, near)
    water = kd.back_layer(m, "Mire Water")
    for x0, x1 in ((10, 14), (22, 26), (34, 38), (46, 50)):          # each gap: flush with the banks, behind them
        kd.put(m, "deco.khm_water", (x0 + x1) / 2.0 - 4.0, -4.0, water)
    kd.swap_ground(m, lambda d, x, h: "ground.khm_bank" if d == EARTH else None)
    kd.hide(m)
    limbs = kd.back_layer(m, "Mire Limbs")
    for x0, x1, h, tags in kd.oneways(m):
        if x1 - x0 <= 4.0:
            kd.put(m, "deco.khw_root_step", (x0 + x1) / 2.0 - 2.0, h - 1.0, limbs)
        else:
            kd.limb_over(m, "deco.khw_limb", x0, x1, h, limbs)
    edge = kd.front_layer(m, "Mire Water's Edge")
    for tile, x in (("deco.khm_reeds_1", 8.6), ("deco.khm_reeds_3", 13.2), ("deco.khm_reeds_2", 25.0),
                    ("deco.khm_low_rock", 44.6), ("deco.khm_reeds_1", 49.2)):
        kd.put(m, tile, x, -0.35, edge)
    for tile, x in (("deco.khm_lily_flower", 34.5), ("deco.khm_lily_pads", 46.0)):
        kd.put(m, tile, x, -0.45, edge)
    kd.sets(m, A, spawn, front=True)


def dress_S1(m):
    """The Hanging Wood in the Wood's kit: the realm's sky, the far castle on its rock and the trees of the
    middle distance; the concept's two huge trees and lantern at the west, trees without faces, lanterns,
    graves, stumps and mushrooms along the three flats (the haunted trees are the game's own); the path in
    the Wood's ground; the root, the limbs over the trees and the plank drawn where their one-ways are;
    the wood's roots before it all."""
    A, spawn = "Wood", (3.0, 0.0)
    kd.back_sets(m, A, spawn)
    near = kd.back_layer(m, "Wood Near")
    kd.put(m, "deco.khw_near_trees", -6.0, -4.5, near)
    for tile, x, h in (("deco.khw_tree_2", 16.0, -0.3), ("deco.khw_tree_5", 37.5, 2.7), ("deco.khw_tree_8", 58.0, 5.7),
                       ("deco.khw_tree_9", 26.0, 2.7)):
        kd.put(m, tile, x, h, near)
    for tile, x, h in (("deco.khw_lantern_2", 5.0, -0.2), ("deco.khw_lantern_3", 45.0, 5.8), ("deco.khw_stump_2", 19.5, -0.2),
                       ("deco.khw_grave_3", 24.0, 2.8), ("deco.khw_grave_8", 29.0, 2.8), ("deco.khw_mushrooms_2", 41.0, 2.8)
                       if False else ("deco.khw_candles", 41.0, 2.8), ("deco.khw_log", 49.0, 5.8),
                       ("deco.khw_grave_10", 62.0, 5.8), ("deco.khw_stump_3", 65.0, 5.8)):
        kd.put(m, tile, x, h, near)
    kd.swap_ground(m, lambda d, x, h: "ground.khw_path" if d == EARTH else None)
    kd.hide(m)
    limbs = kd.back_layer(m, "Wood Limbs")
    for x0, x1, h, tags in kd.oneways(m):
        if "deck" in tags:
            kd.put(m, "deco.khm_planks_a", x0, h - 1.0, limbs)
            kd.put(m, "deco.khm_planks_b", x0 + 2.0, h - 1.0, limbs)
        elif x1 - x0 <= 4.0:
            kd.put(m, "deco.khw_root_step", (x0 + x1) / 2.0 - 2.0, h - 1.0, limbs)
        else:
            kd.limb_over(m, "deco.khw_limb", x0, x1, h, limbs)
    kd.sets(m, A, spawn, front=True)


def dress_X1(m):
    """From Mire to Gate in all three kits, by where the player stands: the Wood's sky, far castle on its rock
    and middle trees over the whole climb (the castle it shows is where the climb ends); the mire's banks and
    beds in the Mire's ground with its water in the two gaps, swamp trees and reeds; the wood's path and the
    tree's mound in the Wood's ground, faceless trees, a lantern, graves and mushrooms, the root step, limbs
    and plank drawn where their one-ways are; the castle's rock in the hill's rock (the Hollow's, so the map
    stays the Hollow's at its band), the outer wall in the castle's stone with its battlement, a slit window
    and a banner, a gateway arch behind the gate's passage, balconies for the inner hoardings, a turret at
    the rock's edge and the keep's roofs rising behind the wall; the wood's roots in front."""
    spawn = (3.0, 0.0)
    kd.back_sets(m, "Wood", spawn)
    near = kd.back_layer(m, "Near")
    for tile, x, h in (("deco.khm_swamp_tree_7", -3.0, -0.3), ("deco.khm_swamp_tree_3", 15.0, -0.3),
                       ("deco.khw_tree_4", 22.0, -0.3), ("deco.khw_lantern_2", 33.0, -0.2), ("deco.khw_grave_6", 37.0, 3.8),
                       ("deco.khw_tree_6", 38.5, 3.7), ("deco.khw_mushrooms", 44.0, 3.8),
                       ("deco.khc_corner_turret", 46.0, 7.8), ("deco.khc_keep", 63.0, 7.8)):
        kd.put(m, tile, x, h, near)
    kd.put(m, "deco.khc_gateway", 57.0, 7.8, near)                       # behind the gate's passage
    kd.put(m, "deco.khc_battlement", 58.0, 22.9, near)                    # the wall's crenels, behind its top
    water = kd.back_layer(m, "Mire Water")
    for x0, x1 in ((4, 7), (12, 16)):
        kd.put(m, "deco.khm_water", (x0 + x1) / 2.0 - 4.0, -4.0, water)

    def ground_of(d, x, h):
        if d == EARTH:
            return "ground.khm_bank" if x < 22 else "ground.khw_path"
        if d == STONE:
            return "ground.khc_walk" if h > 8 else "ground.khc_rock"
        return None
    kd.swap_ground(m, ground_of)
    kd.hide(m)
    limbs = kd.back_layer(m, "Limbs")
    for x0, x1, h, tags in kd.oneways(m):
        if "deck" in tags and x1 - x0 <= 3.0:
            kd.put_line(m, "Castle", "deco.khc_balcony", x0 - 0.5, h, limbs)          # the inner hoardings
        elif "deck" in tags:
            kd.limb_over(m, "deco.khm_planks", x0, x1, h, limbs)
        elif x1 - x0 <= 4.0:
            kd.put(m, "deco.khw_root_step", (x0 + x1) / 2.0 - 2.0, h - 1.0, limbs)
        else:
            kd.limb_over(m, "deco.khw_limb", x0, x1, h, limbs)
    front = kd.front_layer(m, "Front")
    kd.put(m, "deco.khc_window_slit_b", 60.0, 16.0, front)                # on the wall's face
    kd.put(m, "deco.khc_banner_5", 58.5, 17.0, front)
    for tile, x in (("deco.khm_reeds_2", 5.7), ("deco.khm_reeds_3", 11.0), ("deco.khm_reeds_1", 14.8)):
        kd.put(m, tile, x, -0.35, front)
    kd.sets(m, "Wood", spawn, front=True)


DRESS = {"H1": dress_H1, "L1": dress_L1, "S1": dress_S1, "X1": dress_X1}


# ---------------------------------------------------------------------------- build

MAPS = {
    "L1": ("kh_drowned_path", "The Drowned Path", "low-ground", 64, 26, -5, geometry_L1),
    "S1": ("kh_hanging_wood", "The Hanging Wood", "sea-level", 68, 30, -4, geometry_S1),
    "H1": ("kh_hollow_yard", "The Hollow Yard", "high-ground", 60, 34, -4, geometry_H1),
    "X1": ("kh_mire_to_gate", "From Mire to Gate", "sea-level", 72, 40, -4, geometry_X1),
}


def build(key):
    map_id, name, band, w, h, bottom, geometry = MAPS[key]
    m = KhMap(map_id, name, w, h, bottom, band)
    m.field()
    geometry(m)
    dress(m, key)
    return m.finish()


def main(argv):
    # Retired in v0.17.25: the owner took the maps edited again from the realm's objects ("可以，替换"), and
    # `build_kh_redo.py` writes `Maps/kh_*.json` now. This file stays for its helpers and as the record of the
    # first maps' geometry; writing from it would put the old maps back over the new ones.
    if "--old" not in argv:
        raise SystemExit("build_kh_maps.py is retired (v0.17.25): the maps are built by Tools/realm_maps/build_kh_redo.py")
    argv = [a for a in argv if a != "--old"]
    wanted = [a.upper() for a in argv] or list(MAPS)
    unknown = [k for k in wanted if k not in MAPS]
    if unknown:
        raise SystemExit(f"unknown map(s) {', '.join(unknown)}: one of {', '.join(MAPS)}")
    for key in wanted:
        m = build(key)
        path = OUT_DIR / f"{m.id}.json"
        doc = m.write(path)
        objs = sum(len(layer.get("Objects", [])) for layer in doc["Layers"])
        tiles = [t for layer in doc["Layers"] for t in layer.get("Tiles", [])]
        zone = sum(1 for t in tiles if t["DefId"] == ZONE)
        print(f"wrote {path.relative_to(REPO)}: {m.w} x {m.h} m, {objs} objects, "
              f"{len(tiles) - zone} terrain cells, {zone} Vine Zone cells, format {doc['Version']}")


if __name__ == "__main__":
    main(sys.argv[1:])
