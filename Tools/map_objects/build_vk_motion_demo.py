#!/usr/bin/env python3
"""The Vanilla Kingdom's moving kinds on one map (MapObjects.gdd §7): the bell tower (its bell swings
when rung), the fountain (its jet surges), the campfire (its flame flickers), the harbour crane (its
net is lifted on the quay, carried out and lowered to the boats; the trolley stays over it) and the
three boats bobbing on a basin — S2's quay in small, written with mapkit's metre mode.

    python3 Tools/map_objects/build_vk_motion_demo.py

Writes Maps/Dev/vk_motion_demo.json (a dev map: never dealt to runs). The content check builds it and
asks every moving piece where it is (arena, Playtest and ObjectPlacement agree); a time-lapse of it is
`MapObjectShots --times=… --strike` (40-QA.md).
"""

from __future__ import annotations

import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(REPO / "Tools" / "realm_maps"))
from mapkit import ObjectMap  # noqa: E402

OUT = REPO / "Maps" / "Dev" / "vk_motion_demo.json"
QUAY_END = 38.0      # the quay's edge, metres from the west; the basin beyond it
WATER = -3.0         # the basin's surface, metres below the quay (S2's)


def build():
    m = ObjectMap("vk_motion_demo_v014", "VK Motion Demo", "VK", 66, 38, bottom=-8,
                  canvas="#F4A89F", terrain="*")
    m.field()
    m.fill_under("ground.vkt_quay", [[0, 0], [QUAY_END, 0]])
    m.fill_under("ground.vkt_quay", [[QUAY_END, -6], [66, -6]])
    m.grey("water", rect=[QUAY_END, -6, 66, WATER])

    m.place("vk.bell_tower", 5, 0)
    m.place("vk.fountain", 15, 0)
    m.place("vk.campfire", 25, 0)
    # The crane's net turns round 5.16 m east of its pivot (on the quay) and is lowered 9.02 m east
    # of it, to the water, just astern of the fishing boat (a ride probe rides the whole loop).
    m.place("vk.crane", 31, 0)
    fishing = m.place("vk.boat_fishing", 44.2, WATER)
    m.place("vk.boat_rowing", 50.5, WATER)
    m.place("vk.boat_sail", 59.5, WATER)
    # S2's claim point that rides the fishing boat (on its deck, 1.34 m above the hull's base).
    m.marker("goal", 1.0, 1.34, parent=fishing, **{"for": "claim"})

    m.marker("spawn", 21, 0)
    m.marker("respawn", 9.5, 0)
    m.marker("respawn", 35, 0)
    m.marker("nest", 27.5, 0, foe="crab")
    m.marker("nest", 60, 14, foe="gull")
    m.marker("goal", 20, 0, **{"for": "protect,destroy"})
    m.finish()
    return m


if __name__ == "__main__":
    doc = build().write(OUT)
    n = sum(len(layer.get("Objects", [])) for layer in doc["Layers"])
    print(f"wrote {OUT.relative_to(REPO)}: {n} objects, format {doc['Version']}")
