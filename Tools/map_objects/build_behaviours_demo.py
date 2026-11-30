#!/usr/bin/env python3
"""The behaviours demo (MapObjects.gdd §15 phase 5's proof): each behaviour, a screen, sky cover and
the tsunami event on greyboxes, written with mapkit's metre mode.

    python3 Tools/map_objects/build_behaviours_demo.py

Writes Maps/Dev/behaviours_demo.json (a dev map; the content check probes it). Its tsunami comes
after 4 calm seconds so the probe does not wait 25.
"""

from __future__ import annotations

import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(REPO / "Tools" / "realm_maps"))
from mapkit import ObjectMap  # noqa: E402

OUT = REPO / "Maps" / "Dev" / "behaviours_demo.json"


def build():
    m = ObjectMap("behaviours_demo_v014", "Behaviours Demo (phase 5)", "VK", 56, 24, bottom=-4,
                  canvas="#BFE3F0", terrain="*")
    m.field()
    m.fill_under("ground.vkc_walk", [[0, 0], [56, 0]])

    m.grey("cloud", line=[[6, 4], [10, 4]], oid="cloud")                           # holds 1.5 s, back after 4 s
    m.grey("springboard", line=[[14, 1], [17, 1]], oid="board", props={"launchM": 3})
    m.grey("bell", rect=[25.4, 4.5, 26.6, 6.25], oid="bell")
    m.grey("solid", rect=[25.8, 6.25, 26.2, 9], tags=["wall"])                    # the bell's post
    m.grey("fruit_tree", ellipse=[34, 3.5, 2.5, 1.75], oid="tree")                 # crown: sky cover, shake
    m.grey("solid", rect=[33.8, 0, 34.2, 1.75], tags=["trunk"])
    m.grey("screen", rect=[40, 0, 41.2, 4.5], tags=["column"], oid="column")
    m.grey("breakable", rect=[46, 0, 48.5, 1.5], oid="crate", props={"hp": 30})

    m.event("tsunami", From="east", SafeAboveM=6, CooldownSec=10,
            Trigger={"CalmSeconds": 4, "LingerZone": [50, 56], "LingerSeconds": 5})
    m.marker("spawn", 3, 0)
    m.marker("respawn", 20, 0)
    m.marker("nest", 30, 0, foe="crab")
    m.marker("nest", 52, 10, foe="gull")
    m.marker("goal", 21, 0)
    m.finish()
    return m


if __name__ == "__main__":
    doc = build().write(OUT)
    n = sum(len(layer.get("Objects", [])) for layer in doc["Layers"])
    print(f"wrote {OUT.relative_to(REPO)}: {n} objects, format {doc['Version']}")
