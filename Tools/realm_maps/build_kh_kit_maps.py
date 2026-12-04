#!/usr/bin/env python3
"""The Kingdom of Horror's kit maps: each district's opening screen rebuilt from its kit, where its
concept put every piece, and carried on past the frame's edges with modules and library pieces.

    /opt/homebrew/bin/python3 Tools/realm_maps/build_kh_kit_maps.py [castle mire wood]

Writes `Maps/Dev/kh_kit_<district>.json` (dev maps: the content check builds and probes them, runs
never deal them). Each is 72 m (two screens) by 21 m; the concept's frame is the map's first 36 m,
its walking line on h = 0 and the map's bottom where the start screen's is. The kit is cut by
`Tools/realm_art/kh_kit.py --export`; `kh_dress.py` lays it. Nothing of the old code-painted `kh`
and `hc` sets is used.

Layers, back to front: the realm's sky and the district's Far and Middle (parallax); Near (the
structure behind the fight, parallax 1); the liquids that lie behind the walk's face; Back (what the
walk paints above its walking line: the moss behind the feet, the bodies of the ledges); the
battlefield (hidden solids under the art, one-way ledges, terrain past the frame, markers); Front
(the walk's face, before the fighters); water, its mirror; the Foreground (parallax 1.2).
"""

from __future__ import annotations

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import kh_dress as kd  # noqa: E402
from mapkit import ObjectMap, REPO  # noqa: E402

OUT = REPO / "Maps" / "Dev"
W, H = 72, 21                      # two screens wide; a screen and a bit tall
WALL = {"draw": "none"}


def new(district: str, area: str, spawn, h: int = H):
    drop = kd.frame_info(area)["dropMeters"]
    canvas = kd.load("Sky")["canvas"]
    m = ObjectMap(f"kh_kit_{district}", f"Hollow Castle · Kit: the {area}", "KH", W, h, bottom=-drop, canvas=canvas, terrain="*",
                  goals=("claim",))
    kd.sets(m, area, spawn)                                   # the sky, Far, Middle
    return m


def markers(m, spawn, east, nest_x):
    m.marker("spawn", *spawn)
    m.marker("respawn", spawn[0] - 3.0, spawn[1])
    m.marker("respawn", *east)
    m.marker("nest", nest_x, 0.0 if m.id != "kh_kit_wood" else 3.0, foe="crab")
    m.marker("goal", spawn[0] + 6.0, spawn[1], **{"for": "claim"})
    m.finish()


def castle():
    """The bridge over the lava, as the concept stands it; past the frame the bridge runs on, a tower
    of wall blocks too tall to jump (a hidden solid tagged `wall` under it) is climbed by a hoarding and
    a stone ledge, a lava fall pours from its spout, a gateway and a free tower stand on the bridge."""
    A, spawn = "Castle", (7.0, 0.0)
    m = new("castle", A, spawn, h=24)                             # room above for the tower's battlements
    near = kd.kit_layer(m, "Castle Near")
    kd.place_kit(m, A, ("Near",), near)
    kd.stack(m, "deco.khc_wall_block", 40, -2, 3, 4, near)          # a tower 12 m wide, its top at h 14
    kd.row(m, "deco.khc_battlement", 40, 52, 14, near)
    kd.put(m, "deco.khc_window", 43, 9, near)
    kd.put(m, "deco.khc_window_slit", 49, 10, near)
    kd.put(m, "deco.khc_torch", 40.5, 3.5, near)
    kd.put(m, "deco.khc_spout", 45, 4.5, near)
    kd.put(m, "deco.khc_banner_1", 48.5, 4.0, near)
    kd.stack(m, "deco.khc_wall_block", 52, -2, 1, 3, near)       # a turret one block wide, its cone roof on it
    kd.put(m, "deco.khc_cone_roof", 51, 9.6, near)
    kd.put(m, "deco.khc_gateway", 57, -0.2, near)                 # on the bridge: its arch shows what is behind
    kd.put(m, "deco.khc_tower", 66, -0.2, near)
    lava = kd.kit_layer(m, "Castle Lava")
    kd.row(m, "deco.khc_lava_deep", 0, W, -6.0, lava)             # the depth under the strip, to the map's bottom
    kd.row(m, "deco.khc_lava", 0, W, -5.2, lava)                  # its surface 1.2 m under the walk, as the concept fills the arches
    for h in (-4.5, -0.5, 3.5):                                   # the spout's fall, stacked down into the lava
        kd.put(m, "deco.khc_lavafall", 46, h, lava)
    kd.put(m, "deco.khc_splash", 45, -1.6, lava)
    for h in (-4.0, 0.0, 4.0):                                    # the frame's own spout pours as the concept does
        kd.put(m, "deco.khc_lavafall", 31.2, h, lava)
    kd.put(m, "deco.khc_splash", 30.2, -1.6, lava)
    back = kd.kit_layer(m, "Castle Back")
    kd.place_kit(m, A, ("Back",), back)
    m.field()
    kd.ground(m, A, extend={0: [[float(W), 0.0]]})                # the bridge, solid to the map's bottom
    kd.ledges(m, A)
    m.grey("solid", rect=[40, 0, 52, 14], tags=["wall"], props=WALL)          # only walls block
    m.grey("oneway", line=[[40, 14], [52, 14]], tags=["rooftop"], props=WALL)
    kd.put(m, "platform.khc_hoarding", 36, 0.0)                   # its deck at h 4, just past the frame
    kd.put(m, "platform.khc_stone_ledge", 37, 6.0)                # its top at h 8: then a clean jump to the roof
    front = kd.kit_layer(m, "Castle Front", role="closeview")
    kd.place_kit(m, A, ("Front",), front)
    kd.sets(m, A, spawn, front=True)
    markers(m, spawn, (66.0, 0.0), 30.0)
    return m


def mire():
    """The three banks and what stands on them, as painted; past the frame more banks of the Mire's
    ground with a plank walk over the water and a limb above, a swamp tree; the water before the
    banks' feet mirrors them."""
    A, spawn = "Mire", (7.0, 0.0)
    m = new("mire", A, spawn)
    near = kd.kit_layer(m, "Mire Near")
    kd.place_kit(m, A, ("Near",), near)
    kd.put(m, "deco.khm_swamp_tree", 60, -0.4, near)
    back = kd.kit_layer(m, "Mire Back")
    kd.place_kit(m, A, ("Back",), back)
    m.field()
    kd.ground(m, A)
    for x0, x1 in ((38, 47), (52, 60), (64, W)):                  # banks past the frame: the Mire's ground
        m.fill_under("ground.khm_bank", [[x0, 0], [x1, 0]])
    m.grey("solid", rect=[0, m.bottom, W, m.bottom + 1], tags=["ground"], props=WALL)   # the bed under the water
    kd.ledges(m, A)
    kd.run(m, "platform.khm_planks", 45, 1, 2.0)                  # a plank walk over the water, 9 m
    kd.run(m, "platform.khw_limb", 55, 2, 6.0)                    # a limb above the banks, 11 m
    front = kd.kit_layer(m, "Mire Front", role="closeview")
    kd.place_kit(m, A, ("Front",), front)
    surface = -2.8                                                # the banks' waterline in the concept
    water = kd.kit_layer(m, "Mire Water", role="closeview")
    kd.row(m, "deco.khm_water", 0, W, surface - 4.0, water)
    mirror = kd.kit_layer(m, "Mire Mirror", role="closeview")     # after what it mirrors (KNOWLEDGE v0.13.2)
    kd.row(m, "deco.khm_mirror", 0, W, surface - 4.0, mirror)
    pads = kd.kit_layer(m, "Mire Lily Pads", role="closeview")
    for x in (40.0, 61.0):
        kd.put(m, "deco.khm_lily_pads", x, surface - 1.2, pads)
    kd.sets(m, A, spawn, front=True)
    markers(m, spawn, (68.0, 0.0), 54.0)
    return m


def wood():
    """The path climbing between the huge trees and its four ledges, as painted; past the frame the
    path runs on at h 3 in the Wood's ground, a tree without a face, a stump, a lantern, mushrooms, a
    gravestone, a long limb and a root step."""
    A, spawn = "Wood", (9.0, 0.0)
    m = new("wood", A, spawn)
    near = kd.kit_layer(m, "Wood Near")
    kd.place_kit(m, A, ("Near",), near)
    kd.put(m, "deco.khw_tree", 40, 2.6, near)
    kd.put(m, "deco.khw_stump", 52, 2.7, near)
    kd.put(m, "deco.khw_lantern", 56, 2.6, near)
    kd.put(m, "deco.khw_mushrooms", 62, 2.8, near)
    kd.put(m, "deco.khw_gravestone", 66, 2.8, near)
    back = kd.kit_layer(m, "Wood Back")
    kd.place_kit(m, A, ("Back",), back)
    m.field()
    kd.ground(m, A, extend={0: [[37.0, 3.0], [float(W), 3.0]]})
    m.fill_under("ground.khw_path", [[36, 3], [W, 3]])
    m.fill_under("ground.khw_path", [[0, -1], [36, -1]])          # earth under the painted path, behind its face
    kd.ledges(m, A)
    kd.run(m, "platform.khw_limb", 43, 2, 9.0)                    # a limb 6 m over the path, 11 m
    kd.put(m, "platform.khw_root_step", 58, 5.0)                  # its crest at h 6
    front = kd.kit_layer(m, "Wood Front", role="closeview")
    kd.place_kit(m, A, ("Front",), front)
    kd.sets(m, A, spawn, front=True)
    markers(m, spawn, (68.0, 3.0), 60.0)
    return m


BUILD = {"castle": castle, "mire": mire, "wood": wood}


def main(argv):
    for name in [a for a in argv if a in BUILD] or list(BUILD):
        m = BUILD[name]()
        path = OUT / f"{m.id}.json"
        doc = m.write(path)
        objs = sum(len(l.get("Objects", [])) for l in doc["Layers"])
        print(f"wrote {path.relative_to(REPO)}: {m.w} x {m.h} m, {len(doc['Layers'])} layers, {objs} objects")
        for l in doc["Layers"]:
            print(f"   {l['Role']:11s} {l['Name']:24s} parallax {l.get('Parallax')}  objects {len(l.get('Objects', []))}"
                  f"  tiles {len(l.get('Tiles', []))}")


if __name__ == "__main__":
    main(sys.argv[1:])
