#!/usr/bin/env python3
"""The Liquid Lab (Liquids.gdd §12, v0.20): every liquid on one map, still and flowing, in front of the Vanilla
Kingdom's generated sea — the test environment the owner asked for ("Build test environment to test if they works").

West to east, on a quay with five pits (x metres from the west, h metres over the quay, as mapkit's ObjectMap):

  the tank      x 3-7,  h 5-6     a small basin of Water on a ledge, full; a spout over it never stops, so it runs
                                  over its east rim: FLOWING water, falling into …
  the pool      x 9-19, h -3-0    … a basin of Water, full: STILL water as a liquid's pool (a fighter swims in it)
  the mire      x 24-32, h -2-0   a greybox water volume drawn as Swamp: still water as a map's SOFT VOLUME
  the vat       x 37-45, h -3-0   a basin of Acid, started 0.7 full; a spout over it pours on a clock (4 s in 10):
                                  4 m² a turn, which acid's drain (1 m²/s) takes back in the rest, so it breathes
  the forge     x 49-57, h -2-0   a basin of Lava, started 0.6 full; a spout over it pours on a clock (5 s in 11)
  the cistern   x 62-70, h -5-0   a greybox water volume drawn as Water, 5 m deep: a soft volume to swim in

A basin a map starts wet keeps that much (`fill`), so the pools never run dry; what a spout adds on top runs off
or drains by the liquid's own numbers.

    python3 Tools/realm_maps/build_liquid_lab.py

Writes Maps/Dev/liquid_lab.json (a dev map: never dealt to runs). `res://Scenes/Liquids/LiquidLab.tscn` plays it in
the real arena; `res://Scenes/Liquids/LiquidLabCheck.tscn` is its headless check (40-QA.md).
"""

from __future__ import annotations

import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(REPO / "Tools" / "realm_maps"))
import build_vk_maps as VK  # noqa: E402
from mapkit import ObjectMap  # noqa: E402

OUT = REPO / "Maps" / "Dev" / "liquid_lab.json"
STONE = "ground.vkt_quay"
WIDTH, HEIGHT, BOTTOM = 72, 30, -8
SPAWN = (21.5, 0)

# the pits: name -> (x0, x1, bed h)
PITS = {"pool": (9, 19, -3), "mire": (24, 32, -2), "vat": (37, 45, -3), "forge": (49, 57, -2), "cistern": (62, 70, -5)}
TANK = (3, 7, 5, 6)             # the tank's basin: x0, x1, bed h, rim h


def basin(m, oid, x0, x1, bed, rim, liquid, fill=0.0, spill=None, side=None):
    """A basin a liquid fills (`core.basin`, Liquids.gdd §5): from x0 to x1, its bed at h `bed`, its rim at `rim`;
    `fill` is the share of its depth it starts filled to (and keeps)."""
    props = {"liquid": liquid, "w": f"{x1 - x0:g}", "depth": f"{rim - bed:g}"}
    if fill:
        props["fill"] = f"{fill:g}"
    if spill:
        props["spill"] = spill
        props["side"] = side or "east"
    return m.place("core.basin", float(x0), float(bed), props=props, oid=oid)


def spout(m, oid, x, h, liquid, flow, on=0.0, off=0.0, delay=0.0, speed=2.5, deg=90.0):
    """A spout (`core.spout`, Liquids.gdd §8.2): its mouth at (x, h); it pours `flow` m² of `liquid` a second,
    `on` seconds in every `on + off` (0: it never stops)."""
    props = {"liquid": liquid, "flowM2PerSec": f"{flow:g}", "spoutMps": f"{speed:g}", "spoutDeg": f"{deg:g}"}
    if on and off:
        props.update(onSec=f"{on:g}", offSec=f"{off:g}")
    if delay:
        props["delaySec"] = f"{delay:g}"
    return m.place("core.spout", float(x), float(h), props=props, oid=oid)


def build():
    m = ObjectMap("liquid_lab_v020", "Liquid Lab", "VK", WIDTH, HEIGHT, bottom=BOTTOM, canvas="#F4A89F", terrain="*")
    # a test bench shows its liquids, not a waterfront: the quay ground's own face (the quay's stones over the
    # harbour's water, MapCreation.gdd §1.3) is refused here — the lab keeps the plain cut of its pits
    m.front = {"Apron": "none", "Riser": "none"}
    VK.lay_backdrop(m, "Beach", SPAWN)                      # the generated sea behind everything
    m.field()

    # the quay and its pits
    profile = [[0, 0]]
    for x0, x1, bed in sorted(PITS.values()):
        profile += [[x0, 0], [x0, bed], [x1, bed], [x1, 0]]
    profile.append([WIDTH, 0])
    m.fill_under(STONE, profile)
    # the tank's ledge: a floor a metre thick and a rim each side
    x0, x1, bed, rim = TANK
    m.fill_under(STONE, [[x0 - 1, bed], [x1 + 1, bed]], down_to=bed - 1)
    m.fill_under(STONE, [[x0 - 1, rim], [x0, rim]], down_to=bed)
    m.fill_under(STONE, [[x1, rim], [x1 + 1, rim]], down_to=bed)

    # still and flowing water: the tank runs over into the pool
    px0, px1, pbed = PITS["pool"]
    basin(m, "pool", px0, px1, pbed, 0, "Water", fill=1)
    basin(m, "tank", x0, x1, bed, rim, "Water", fill=1, spill="pool", side="east")
    spout(m, "tank_spout", (x0 + x1) / 2, rim + 4, "Water", flow=1.5)

    # still water as a soft volume: the mire (swamp) and the cistern (water), drawn by their `liquid`
    mx0, mx1, mbed = PITS["mire"]
    m.grey("water", rect=[mx0, mbed, mx1, 0], tags=["water", "swamp"], tuning="softvolume.tf_water",
           props={"liquid": "Swamp"}, oid="mire")
    cx0, cx1, cbed = PITS["cistern"]
    m.grey("water", rect=[cx0, cbed, cx1, 0], tags=["water"], tuning="softvolume.ln_water",
           props={"liquid": "Water"}, oid="cistern")

    # acid: a vat that starts wet, and a spout on a clock
    vx0, vx1, vbed = PITS["vat"]
    basin(m, "vat", vx0, vx1, vbed, 0, "Acid", fill=0.7)
    spout(m, "vat_spout", (vx0 + vx1) / 2, 6, "Acid", flow=1.0, on=4, off=6)

    # lava: the forge, the same way
    fx0, fx1, fbed = PITS["forge"]
    basin(m, "forge", fx0, fx1, fbed, 0, "Lava", fill=0.6)
    spout(m, "forge_spout", (fx0 + fx1) / 2, 6, "Lava", flow=1.5, on=5, off=6, delay=2)

    m.marker("spawn", *SPAWN)
    m.marker("respawn", 21.5, 0)
    m.marker("respawn", 47, 0)
    m.marker("respawn", 59.5, 0)
    m.marker("nest", 34.5, 0, foe="crab")
    m.marker("nest", 59.5, 0, foe="crab")
    m.marker("nest", 28, 12, foe="gull")
    m.marker("goal", 34.5, 0, **{"for": "claim,protect,destroy"})
    m.finish()
    return m


if __name__ == "__main__":
    doc = build().write(OUT)
    n = sum(len(layer.get("Objects", [])) for layer in doc["Layers"])
    print(f"wrote {OUT.relative_to(REPO)}: {n} objects, format {doc['Version']}")
