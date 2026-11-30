#!/usr/bin/env python3
"""Rig the Vanilla Kingdom castle pieces (v0.13.2 art) as map-object kinds (MapObjects.gdd §3).

The castle map (B1) stood on invisible platform tiles laid beside this art; as kinds, each piece
carries its own colliders, drawn on the art (`objectkit.py`'s Top edge and Trace, plus a few
hand-placed shapes). Re-run after the art changes:

    python3 Tools/map_objects/rig_vk_castle.py

Writes Assets/Objects/VanillaKingdom/castle_*.object.json. Coordinates are sprite pixels turned
into the kind's frame (px from the pivot: the middle of the base).
"""

from __future__ import annotations

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import objectkit as kit  # noqa: E402

OUT = kit.REPO / "Assets/Objects/VanillaKingdom"
ART = "res://Assets/Sprites/Tiles/VanillaKingdom/Backdrop/Castle/"
PROVENANCE = {"source": "VK castle backdrop set (v0.13.2, RealmRepaintPipeline.md §10)",
              "pipeline": "Tools/map_objects/rig_vk_castle.py (objectkit Top edge / Trace + drawn shapes)"}


def kind(name, label, category, sprite, replaces):
    w, h, rows = kit.load_alpha(ART + sprite)
    k = kit.new_kind(f"vk.{name}", label, "vk", category, ART + sprite)
    k["replaces"] = [replaces]
    k["tags"] = ["castle"]
    k["provenance"] = PROVENANCE
    return k, (w, h, rows), kit.pivot_of(k)


def frame(points, pivot):
    return kit.to_kind_frame(points, pivot)


def top(art, pivot, x0, x1, y0=0, y1=None, tol=6.0):
    w, h, rows = art
    return frame(kit.top_edge(w, h, rows, x0, x1, y0, y1, 128, tol), pivot)


def gatehouse():
    k, art, pv = kind("castle_gatehouse", "Castle Gatehouse", "structure", "vkc_gatehouse.png", "deco.vkc_gatehouse")
    k["colliders"] = [
        # the flat roof, from the art's top edge (the vines on the left are not roof)
        {"role": "oneway", "name": "roof", "shape": "polyline", "points": top(art, pv, 150, 556), "tags": ["rooftop"]},
        # the walls, with the doorway left open: walk through the gate (a concave polygon)
        {"role": "solid", "name": "walls", "shape": "polygon", "tags": ["wall"], "points": frame([
            (120, 60), (555, 60), (555, 412), (318, 412), (318, 170), (286, 146), (254, 138),
            (222, 146), (190, 170), (190, 412), (120, 412)], pv)},
    ]
    k["sockets"] = [{"name": "goal", "at": frame([(350, 30)], pv)[0]}]
    return k


def annex():
    k, (w, h, rows), pv = kind("castle_annex", "Castle Annex", "structure", "vkc_annex.png", "deco.vkc_annex")
    # The whole block is solid; its top is a rooftop (a solid's top is floor where flatter than 45°).
    outline = frame(kit.trace(w, h, rows, 128, 6.0), pv)
    k["colliders"] = [{"role": "solid", "name": "block", "shape": "polygon", "points": outline, "tags": ["rooftop"]}]
    return k


def tub_tree():
    k, art, pv = kind("castle_tub_tree", "Potted Pomegranate", "plant", "vkc_tub_tree.png", "deco.vkc_tub_tree")
    k["colliders"] = [
        {"role": "solid", "name": "tub", "shape": "rect", "center": [0, -22], "size": [118, 44], "tags": ["rim"]},
        {"role": "soft", "name": "crown", "shape": "ellipse", "center": [0, -160], "size": [250, 190],
         "tags": ["crown", "skyCover"], "soft": {"stagnationIndex": 0.3}},
    ]
    return k


def tower():
    k, art, pv = kind("castle_tower", "Castle Sea Tower", "structure", "vkc_tower.png", "deco.vkc_tower")
    w, h, rows = art
    # The cone: its top edge above the eave line (y < 600), closed along the eave. Steeper than
    # 45°, so it slides you off (MapObjects.gdd §4 "floor or wall is the slope").
    cone = kit.top_edge(w, h, rows, 60, 540, 0, 600, 128, 6.0)
    cone_poly = list(cone) + [(cone[-1][0], 600), (cone[0][0], 600)]
    k["colliders"] = [
        {"role": "solid", "name": "cone", "shape": "polygon", "points": frame(cone_poly, pv), "tags": ["roof"]},
        {"role": "oneway", "name": "balcony", "shape": "polyline", "points": frame([(36, 877), (318, 877)], pv), "tags": ["balcony"]},
        # the stair: a 28° ramp, walkable both ways
        {"role": "solid", "name": "stair", "shape": "polygon", "tags": ["step"],
         "points": frame([(40, 1381), (40, 1345), (250, 1236), (286, 1236), (286, 1381)], pv)},
        {"role": "solid", "name": "tub", "shape": "rect", "center": frame([(352, 1338)], pv)[0], "size": [140, 86], "tags": ["rim"]},
        {"role": "soft", "name": "crown", "shape": "ellipse", "center": frame([(345, 1140)], pv)[0], "size": [290, 220],
         "tags": ["crown", "skyCover"], "soft": {"stagnationIndex": 0.3}},
    ]
    k["sockets"] = [{"name": "goal", "at": frame([(180, 877)], pv)[0]}]
    return k


def main():
    for k in (gatehouse(), annex(), tub_tree(), tower()):
        path = OUT / (k["id"].split(".", 1)[1] + ".object.json")
        kit.write_kind(path, k)
        print(f"wrote {path.relative_to(kit.REPO)}: {len(k['colliders'])} colliders")


if __name__ == "__main__":
    main()
