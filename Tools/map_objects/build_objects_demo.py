#!/usr/bin/env python3
"""The map-objects demo map (MapObjects.gdd §15 phase 1's proof): a few rigged VK kinds and every
greybox shape on one small field, written with mapkit's metre mode (`ObjectMap`).

    python3 Tools/map_objects/build_objects_demo.py

Writes Maps/Dev/objects_demo.json — a dev map: `res://Maps/Dev/` is not dealt to runs (the run's
catalogue reads `res://Maps/*.json` only); the content check builds it, plays it and probes it.
It is also the worked example of the kit for the greybox builders.
"""

from __future__ import annotations

import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(REPO / "Tools" / "realm_maps"))
from mapkit import ObjectMap  # noqa: E402

OUT = REPO / "Maps" / "Dev" / "objects_demo.json"


def build():
    m = ObjectMap("objects_demo_v014", "Objects Demo (phase 1)", "VK", 64, 26, bottom=-4,
                  canvas="#F4C9A8", terrain="*", goals=("claim", "protect", "destroy", "slaughter"))
    field = m.field()
    m.fill_under("ground.vkc_walk", [[0, 0], [64, 0]])            # terrain: the castle walk, on the grid

    # Rigged kinds, their colliders drawn on their art (Tools/map_objects/rig_vk_castle.py).
    gate = m.place("vk.castle_gatehouse", 12, 0)                  # walk through its door; stand on its roof
    tower = m.place("vk.castle_tower", 26, 0)                     # stair, balcony, a cone that slides you off
    m.place("vk.castle_tub_tree", 36.5, 0, flip=True)             # a solid tub under a soft crown
    m.place("vk.castle_annex", 45, 0)                             # traced outline: its top is a rooftop
    m.place("vk.castle_tub_tree", 52, 0, rot=-12)                 # turned: art and colliders turn together

    # Greybox shapes (the `core.grey_*` kinds), in metres.
    m.grey("oneway", line=[[16, 9], [20, 10.5]], tags=["ledge"])                    # a sloped plank
    m.grey("solid", dome=[58.5, 0, 2.5, 2.5], tags=["dome"])                        # a dome: its sides slide
    m.grey("soft", ellipse=[58.5, 9, 3, 2], tags=["crown"])                         # a cloud of leaves
    m.grey("water", rect=[60, 0, 64, 1.5])                                          # a shallow pool
    m.grey("screen", rect=[33.6, 0, 34.4, 4], tags=["column"])                      # a column, drawn in front
    m.grey("oneway", line=[[3, 4], [7, 4]], tags=["deck"])
    m.grey("deco", rect=[1, 0, 2.5, 6])                                            # a placeholder for art

    # Markers: one spawn, two respawns, a nest of each kind, goals for each mission.
    m.marker("spawn", 5, 0)
    m.marker("respawn", 8, 0)
    m.marker("respawn", 40, 0)
    m.marker("nest", 30, 0, foe="crab")
    m.marker("nest", 48, 9, foe="gull")
    m.marker("goal", 0, 0, oid="g_gate", parent=gate, socket="goal", **{"for": "claim"})   # rides the gatehouse roof
    m.marker("goal", 0, 0, parent=tower, socket="goal", **{"for": "claim,destroy"})   # on the tower's balcony
    m.marker("goal", 45, 6.2, **{"for": "claim,protect"})                          # on the annex roof
    m.marker("goal", 18, 9.75, **{"for": "claim,destroy"})                         # on the plank
    m.marker("goal", 56, 0, **{"for": "destroy"})
    m.finish()
    return m


if __name__ == "__main__":
    doc = build().write(OUT)
    n = sum(len(layer.get("Objects", [])) for layer in doc["Layers"])
    print(f"wrote {OUT.relative_to(REPO)}: {n} objects, format {doc['Version']}")
