#!/usr/bin/env python3
"""Greybox maps of the Vanilla Kingdom's ten designs, built straight from their blueprints
(`Docs/VanillaKingdomMaps/blueprints.json`, `Docs/VanillaKingdomMaps.gdd`) with the map-objects
kit (`mapkit.ObjectMap`, `Docs/MapObjects.gdd` phase 1).

    python3 Tools/realm_maps/build_vk_greyboxes.py [map_id ...]

Writes `Maps/Dev/vk_<name>_greybox.json`: dev maps, never dealt to a run (the run reads
`res://Maps/*.json` only), built and probed by the content check like every map in `Maps/Dev/`.
A greybox is the design's shapes and nothing else — what you stand on, solids, soft volumes,
water, hazards, screens, markers and the map's events — so its idea can be played before its art
exists. What the engine cannot do yet is placed still: the windmill's sails and the crane's net
stand where the blueprint draws them, clouds do not give way, awnings do not bounce (phases 4-5).

Terrain: the blueprint's ground line is laid on the 1 m grid only where a whole cell lies under it;
wherever the line leaves the grid (a slope, a floor at a fractional height) an exact solid polygon
carries the surface, so a fighter walks the drawn line and never a staircase.
"""

from __future__ import annotations

import json
import math
import os
import sys
from pathlib import Path

REPO = Path(os.environ.get("FABLELAND_REPO") or Path(__file__).resolve().parents[2])
sys.path.insert(0, str(REPO / "Tools" / "realm_maps"))
from mapkit import ObjectMap  # noqa: E402

BLUEPRINTS = REPO / "Docs" / "VanillaKingdomMaps" / "blueprints.json"
OUT_DIR = REPO / "Maps" / "Dev"
CANVAS = "#F4A89F"          # the realm's sunset sky (the town and castle maps' canvas)
EPS = 1e-6

# The blueprint's ground kinds that have no tiles yet borrow the nearest VK ground.
GROUND = {
    "ground.vk_sand": "ground.sand",
    "ground.vkt_quay": "ground.vkt_quay",
    "ground.vk_cobbles": "ground.vkt_quay",
    "ground.vk_paving": "ground.vkt_quay",
    "ground.vk_earth": "ground.grass",
    "ground.vk_grass": "ground.grass",
    "ground.vk_lawn": "ground.grass",
    "ground.vk_terrace": "ground.vkc_walk",
    "ground.vkc_walk": "ground.vkc_walk",
}
TERRAIN = {"sea-level": "sea-level", "low-ground": "low-ground", "high-ground": "high-ground", "boss": "*"}


def heights_at(pts, x):
    """Every height the polyline takes at x (two at a vertical step, none outside it)."""
    out = []
    for (x0, h0), (x1, h1) in zip(pts, pts[1:]):
        lo, hi = min(x0, x1), max(x0, x1)
        if x0 == x1 or not (lo - EPS <= x <= hi + EPS):
            continue
        t = (x - x0) / (x1 - x0)
        out.append(h0 + t * (h1 - h0))
    return out


def lowest_over(pts, a, b):
    """The lowest point of the polyline over the open interval (a, b), or None if the line does
    not cover all of it."""
    xs = [a + 1e-3, b - 1e-3] + [x for x, _ in pts if a < x < b]
    lows = []
    for x in xs:
        hs = heights_at(pts, x)
        if not hs:
            return None
        lows.append(min(hs))
    # a vertical step strictly inside the interval counts with both its ends
    for (x0, h0), (x1, h1) in zip(pts, pts[1:]):
        if x0 == x1 and a < x0 < b:
            lows.append(min(h0, h1))
    return min(lows)


def lay_ground(m, def_id, pts):
    """Terrain cells wholly under the line, then exact solids where the line is off the grid."""
    layer = m.battlefield
    for cx in range(layer.grid_w):
        low = lowest_over(pts, cx, cx + 1)
        if low is None:
            continue
        for r in range(layer.grid_h):
            top = m.top_h - r
            if top - 1 < m.bottom - EPS:
                continue
            if top <= low + EPS and layer.free(cx, r):
                layer.put(def_id, cx, r)
    for (x0, h0), (x1, h1) in zip(pts, pts[1:]):
        if x0 == x1:
            continue
        on_grid = h0 == h1 and float(h0).is_integer() and float(x0).is_integer() and float(x1).is_integer()
        if on_grid:
            continue
        floor = math.floor(min(h0, h1) + EPS) - 1
        floor = max(floor, m.bottom)
        m.grey("solid", pts=[[x0, h0], [x1, h1], [x1, floor], [x0, floor]], tags=["ground"])


def shape_args(it):
    for key, arg in (("rect", "rect"), ("pts", "pts"), ("line", "line"), ("ellipse", "ellipse"), ("arc", "dome")):
        if key in it:
            return {arg: it[key]}
    raise ValueError(f"no shape in {it}")


def rotor_blades(it):
    """The windmill's sails as still quads (phase 4 turns them): blades at 45° + k·90°."""
    cx, ch = it["hub"]
    r0, r1 = it["r"]
    w = it["width"]
    blades = []
    for i in range(it["blades"]):
        a = math.radians(45 + i * 360 / it["blades"])
        ux, uh = math.cos(a), math.sin(a)
        px, ph = -uh, ux
        quad = [[round(cx + ux * r0 + px * w / 2, 3), round(ch + uh * r0 + ph * w / 2, 3)],
                [round(cx + ux * r1 + px * w / 2, 3), round(ch + uh * r1 + ph * w / 2, 3)],
                [round(cx + ux * r1 - px * w / 2, 3), round(ch + uh * r1 - ph * w / 2, 3)],
                [round(cx + ux * r0 - px * w / 2, 3), round(ch + uh * r0 - ph * w / 2, 3)]]
        tips = [(round(cx + ux * att["r"], 3), round(ch + uh * att["r"], 3), att) for att in it.get("attach", [])]
        blades.append((quad, tips))
    return blades


def build(bp):
    band = bp["band"]
    boss = band == "boss"
    w, h = bp["size"]
    m = ObjectMap(bp["id"] + "_greybox", f'{bp["name"]} (greybox)', "VK", w, h, bottom=bp["bottom"],
                  canvas=CANVAS, terrain=TERRAIN[band],
                  goals=("boss",) if boss else ("claim", "protect", "destroy", "slaughter"),
                  hardship=(4,) if boss else (), crab=bp["foes"]["crab"], seagull=bp["foes"]["gull"])
    m.field()
    perches = []
    for it in bp["items"]:
        t = it["t"]
        tags = it.get("tags")
        if t == "ground":
            lay_ground(m, GROUND.get(it.get("kind"), "ground.vkc_walk"), it["pts"])
        elif t == "water":
            m.grey("water", **shape_args(it))
        elif t in ("solid", "oneway", "screen", "hazard"):
            m.grey(t, tags=tags, **shape_args(it))
        elif t == "soft":
            what = "current" if tags and "lift" in tags else "soft"
            m.grey(what, tags=tags, **shape_args(it))
        elif t in ("deco", "interactive"):
            m.grey("deco", **shape_args(it))
        elif t == "rotor":
            for quad, tips in rotor_blades(it):
                m.grey("soft", pts=quad, tags=["sail"])
                for x, hh, att in tips:
                    # a marker's point is a metre above its feet: put the point on the tip
                    m.marker(att["t"], x, hh - 1, **{"for": ",".join(att["for"])})
        elif t == "spawn":
            m.marker("spawn", *it["at"])
        elif t == "respawn":
            m.marker("respawn", *it["at"])
        elif t == "nest":
            m.marker("nest", *it["at"], foe=it["foe"])
        elif t == "goal":
            m.marker("goal", *it["at"], **{"for": ",".join(it["for"])})
        elif t == "perch":
            perches.append(it)
        elif t == "note-line":
            pass
        else:
            raise ValueError(f'{bp["id"]}: unknown blueprint item {t}')
    for it in sorted(perches, key=lambda p: p["order"]):
        m.marker("perch", *it["at"])
    for ev in bp.get("events", []):
        if ev["type"] == "tsunami":
            m.event("tsunami", From=ev["from"], SafeAboveM=ev["safeAboveH"], CooldownSec=ev["cooldownSeconds"],
                    Trigger={"CalmSeconds": ev["calmSeconds"], "LingerZone": ev["lingerZone"],
                             "LingerSeconds": ev["lingerSeconds"]})
    m.finish()
    return m


def main(argv):
    wanted = set(argv)
    data = json.loads(BLUEPRINTS.read_text())
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    for bp in data["maps"]:
        if wanted and bp["id"] not in wanted:
            continue
        m = build(bp)
        path = OUT_DIR / f'{bp["id"]}_greybox.json'
        doc = m.write(path)
        objs = sum(len(layer.get("Objects", [])) for layer in doc["Layers"])
        tiles = sum(len(layer.get("Tiles", [])) for layer in doc["Layers"])
        print(f"wrote {path.relative_to(REPO)}: {objs} objects, {tiles} terrain cells, format {doc['Version']}")


if __name__ == "__main__":
    main(sys.argv[1:])
