#!/usr/bin/env python3
"""Lay a realm's backdrop LAYER SET behind (and in front of) a map.

The set is `Assets/Sprites/Tiles/<Realm>/Backdrop/backdrop.json`, written by
`Tools/realm_art/backdrop.py`: layers far to near, each with its sideways parallax, each
holding pieces whose sizes and places are in METRES on the start screen (x from its left
edge, y from the horizon). This module turns that into map layers and placed tiles:

    backdrops.lay(m, "VanillaKingdom")                 # the far layers - call before m.field()
    backdrops.lay(m, "VanillaKingdom", front=True)     # the near ones  - call after the battlefield

Nothing here knows a cell's size: metres become PLAN cells through the view (`VIEW_W` plan
cells show 36 m). `mapkit` composes on the 2 m plan and writes the 1 m grid, doubling a layer's
grid and pixel numbers as it does. A place is rounded to a quarter plan cell (half a metre) and
carried by the tile's nudge; every layer has the same vertical parallax, so
all of them round the same way and what was composed on the horizon stays on it.
"""

from __future__ import annotations

import json
import math
from functools import lru_cache

from mapkit import Layer, MapError, REPO, VIEW_W, VIEW_H, tiles

SUB = 4                                    # nudge steps per cell (TilePlacement.SubcellsPerCell)


@lru_cache(maxsize=None)
def load(realm_dir: str, area: str | None = None) -> dict:
    """A realm's layer set — its one set, or one area's (`Backdrop/<area>/backdrop.json`)."""
    folder = REPO / "Assets" / "Sprites" / "Tiles" / realm_dir / "Backdrop"
    path = (folder / area if area else folder) / "backdrop.json"
    return json.loads(path.read_text(encoding="utf-8"))


def _quarter(value: float) -> tuple[int, int]:
    """A cell coordinate as (whole cell, quarter-cell nudge 0..3)."""
    q = int(math.floor(value * SUB + 0.5))
    return q // SUB, q % SUB


def lay(m, realm_dir: str, front: bool = False, area: str | None = None) -> list:
    """Add the set's far layers (or, with `front`, its near ones) to map `m`. The map's spawn
    must be set first: it is the anchor every parallax layer is composed around. `area` picks
    one of the realm's sets (a concept of its own: `Backdrop/<area>/`). Kit pieces are not
    laid here — they move with the battlefield and the map builder places them."""
    data = load(realm_dir, area)
    mpc = data["viewMeters"][0] / VIEW_W                    # metres per plan cell (2)
    px_per_m = 64.0 / mpc                                   # in the plan's pixels (64 per plan cell); the writer doubles them
    py = data["parallaxY"]
    made = []
    for spec in data["layers"]:
        if bool(spec["front"]) != front or not spec["pieces"]:
            continue
        px = spec["parallaxX"]
        loop = spec["loopMeters"] > 0
        grid_h = m.h + int(math.ceil(VIEW_H * 2))           # far layers are taller than the map: they slide
        grid_w = int(round(spec["loopMeters"] / mpc)) if loop else int(math.ceil(max(m.w, m.w * px))) + int(math.ceil(VIEW_W))
        def new_layer(suffix=""):
            made_layer = Layer(m, "closeview" if front else "farview", spec["name"] + suffix, grid_w, grid_h,
                               (px, py if not front else 1.0), loop, False, None, spec["opacity"],
                               (spec["driftMetersPerSecond"] * px_per_m, 0.0))
            m.layers.append(made_layer)
            made.append(made_layer)
            return made_layer

        stack = [new_layer()]          # one map layer holds one tile per cell: overlapping pieces of a
        layer = stack[0]               # set layer go to further map layers at the same parallax, drawn
        for piece in spec["pieces"]:   # over it in the set's order
            info = tiles()[piece["tile"]]
            y_m = data["horizonMeters"] + piece["atMeters"][1]
            row, sub_y = _quarter(layer.srow(y_m / mpc))
            if loop:
                col, sub_x = 0, 0                           # a looping plate fills its own period
            elif "seenFromMeters" in piece:
                # centred on screen when the camera has travelled this far east of its start
                c0x, c0y = m.start_camera()
                x, _ = layer.at_camera(c0x + piece["seenFromMeters"] / mpc, c0y)
                col, sub_x = _quarter(x - info["w"] / 2.0)
            else:
                col, sub_x = _quarter(layer.scol(piece["atMeters"][0] / mpc))
            if col < 0:
                col, sub_x = 0, 0
            if col + info["w"] > layer.grid_w:
                col, sub_x = layer.grid_w - info["w"], 0
            if row < 0:
                row, sub_y = 0, 0
            if row + info["h"] > layer.grid_h:
                row, sub_y = layer.grid_h - info["h"], 0
            for level, target in enumerate(stack + [None]):
                if target is None:
                    target = new_layer(" %d" % (level + 1))
                    stack.append(target)
                try:
                    target.put(piece["tile"], col, row, nudge=(sub_x, sub_y))
                    break
                except MapError:
                    if not all(target.free(col + dx, row + dy) for dx in range(info["w"]) for dy in range(info["h"])):
                        continue
                    raise
    return made
