#!/usr/bin/env python3
"""The windmill demo (MapObjects.gdd §15 phase 4's proof): the art session's windmill, its sails
turning on the fight clock, four claim goals riding the sail tips, and a one-way cloud that drifts
on a path — written with mapkit's metre mode.

    python3 Tools/map_objects/build_windmill_demo.py

Writes Maps/Dev/windmill_demo.json (a dev map: not dealt to runs; the content check builds and
probes it). Blueprint H1's `rotor` is this kind: `place("vk.windmill", …)` plus goals on its
`sails/attach:sail_tip_<deg>` sockets.
"""

from __future__ import annotations

import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(REPO / "Tools" / "realm_maps"))
from mapkit import ObjectMap  # noqa: E402

OUT = REPO / "Maps" / "Dev" / "windmill_demo.json"


def build():
    m = ObjectMap("windmill_demo_v014", "Windmill Demo (phase 4)", "VK", 48, 34, bottom=-4,
                  canvas="#F6CBA6", terrain="*")
    m.field()
    m.fill_under("ground.vkc_walk", [[0, 0], [48, 0]])

    mill = m.place("vk.windmill", 24, 0)
    for deg in (45, 135, 225, 315):
        # h = -1: the goal's point (a metre above its feet) sits exactly on the sail's tip.
        m.marker("goal", 0, -1, parent=mill, socket=f"sails/attach:sail_tip_{deg}", **{"for": "claim"})

    # A cloud that drifts 2 m east and back every 10 s, holding a second at each end.
    m.grey("oneway", line=[[5, 8], [9, 8]], tags=["deck"],
           motion={"Type": "path", "Points": [[0, 0], [128, 0]], "PeriodSec": 10, "Mode": "pingpong", "HoldSec": 1})
    m.grey("oneway", line=[[38, 6], [42, 6]], tags=["deck"])

    m.marker("spawn", 8, 0)
    m.marker("respawn", 12, 0)
    m.marker("respawn", 40, 0)
    m.marker("nest", 4, 0, foe="crab")
    m.marker("nest", 44, 12, foe="gull")
    m.marker("goal", 40, 6, **{"for": "protect,destroy"})
    m.finish()
    return m


if __name__ == "__main__":
    doc = build().write(OUT)
    n = sum(len(layer.get("Objects", [])) for layer in doc["Layers"])
    print(f"wrote {OUT.relative_to(REPO)}: {n} objects, format {doc['Version']}")
