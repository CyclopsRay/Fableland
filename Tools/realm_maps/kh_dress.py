#!/usr/bin/env python3
"""Lay the Kingdom of Horror's kit on a metre-mode map (`mapkit.ObjectMap`).

The kit is cut by `Tools/realm_art/kh_kit.py` into one layer set per district (`Castle`, `Mire`,
`Wood`; `Assets/Sprites/Tiles/KingdomOfHorror/Backdrop/<area>/backdrop.json`) and the realm's one
sky. Everything in it is a TILE placed as an OBJECT (`MapObjects.gdd` §12: a tile's look, its
footprint's collider): Decoration pieces collide with nothing, Platform tiles are one-way, and the
ground's collision is a hidden greybox under the art (`draw: none`), so the art and what a fighter
stands on are one line. Nothing here switches on a district: every number is in the set's json.

    m = ObjectMap(...); kd.sets(m, "Castle", spawn)            # Sky, Far, Middle (call before field)
    near = kd.kit_layer(m, "Near"); kd.place_kit(m, "Castle", ("Near",), near)
    m.field(); kd.ground(m, "Castle"); kd.ledges(m, "Castle")
    ...; kd.sets(m, "Castle", spawn, front=True)               # the Foreground, last

Coordinates are the map's: x metres from its west edge, h metres above its main floor. The
concept's frame lies `frame_x0` metres from the west edge, its walking line on h = 0.
"""

from __future__ import annotations

import math
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import backdrops  # noqa: E402
import mapkit  # noqa: E402
from mapkit import MapError  # noqa: E402

REALM = "KingdomOfHorror"
HIDDEN = {"draw": "none"}
VIEW = (36.0, 20.25)


def load(area: str) -> dict:
    return backdrops.load(REALM, area)


def size(tile: str) -> tuple[float, float]:
    t = mapkit.preview.load_tiles()[tile]
    return float(t["w"]), float(t["h"])


def start_screen(m, spawn):
    """The parallax anchor (the spawn's marker point) and the start camera's centre, metres from
    the map's top left (y down): the camera is clamped so the screen stays on the battlefield."""
    vw, vh = VIEW
    ax, ay = float(spawn[0]), m.top_h - (float(spawn[1]) + 1.0)
    c0x = min(max(ax, vw / 2), max(vw / 2, m.w - vw / 2))
    c0y = min(max(ay, vh / 2), max(vh / 2, m.h - vh / 2))
    return ax, ay, c0x, c0y


def parallax_layer(m, name, px, py, role="farview", opacity=1.0, drift=0.0):
    grid_w = int(math.ceil(max(m.w, m.w * px))) + int(math.ceil(VIEW[0]))
    grid_h = m.h + int(math.ceil(VIEW[1] * 2))
    layer = mapkit.Layer(m, role, name, grid_w, grid_h, (px, py), False, False, None, opacity, (drift * 64.0, 0.0))
    m.layers.append(layer)
    return layer


def kit_layer(m, name, role="farview", spill_m=40.0, extra_h=0):
    """A layer that moves with the battlefield (parallax 1) for kit pieces, `spill_m` wider than the
    map so a module's last copy is laid whole (the camera never sees past the east edge), and
    `extra_h` metres deeper (a liquid's body may reach under the map's bottom edge)."""
    layer = mapkit.Layer(m, role, name, m.w + int(math.ceil(spill_m)), m.h + int(extra_h), (1.0, 1.0), False, False)
    m.layers.append(layer)
    return layer


# ------------------------------------------------------------------ dressing a greybox (Part 2)

def behind(m, layer):
    """Move a layer made after the battlefield to just before it (drawn behind the fight)."""
    m.layers.remove(layer)
    m.layers.insert(m.layers.index(m.battlefield), layer)
    return layer


def back_sets(m, area: str, spawn) -> list:
    """A district's Sky, Far and Middle, laid behind a battlefield that already exists."""
    return [behind(m, layer) for layer in sets(m, area, spawn)]


def back_layer(m, name, extra_h=8):
    return behind(m, kit_layer(m, name, extra_h=extra_h))


def front_layer(m, name, extra_h=8):
    return kit_layer(m, name, role="closeview", extra_h=extra_h)


GREY_DRAWN = ("core.grey_oneway", "core.grey_water", "core.grey_hazard")


def hide(m, kinds=GREY_DRAWN) -> int:
    """`draw: none` on the greybox shapes the art paints over (MapObjectArt.IsHiddenHelper): they still
    collide, the editor still shows them, play draws the art instead. Vines, trees and markers are kinds
    of their own and keep their look."""
    n = 0
    for o in m._objects.get(m.battlefield, []):
        if o["Kind"] in kinds:
            o.setdefault("Props", {})["draw"] = "none"
            n += 1
    return n


def swap_ground(m, choose) -> int:
    """Swap terrain cells' kind, cell for cell: `choose(def_id, x, h)` (x the cell's west edge, h its top)
    returns the kit's ground for that cell or None. Nothing is added or removed."""
    n = 0
    for t in m.battlefield.tiles:
        new = choose(t["DefId"], t["X"], m.top_h - t["Y"])
        if new and new != t["DefId"]:
            t["DefId"] = new
            n += 1
    return n


def oneways(m) -> list:
    """The greybox one-ways as (x0, x1, h, tags), metres, west to east."""
    out = []
    for o in m._objects.get(m.battlefield, []):
        if o["Kind"] != "core.grey_oneway":
            continue
        pts = o["Geometry"]["Points"]
        xs = [(o["X"] + p[0]) / 64.0 for p in pts]
        hs = [m.top_h - (o["Y"] + p[1]) / 64.0 for p in pts]
        out.append((min(xs), max(xs), round(sum(hs) / len(hs), 3), tuple(o["Geometry"].get("Tags", []))))
    return sorted(out)


def limb_over(m, prefix: str, x0: float, x1: float, h: float, layer) -> float:
    """A long platform's picture laid over a one-way from x0 to x1 at h: its painted length (the end
    pieces' paint stops short of their canvases: 0.15 m at the left, 0.9 m at the right) covers the line,
    centred on it. Returns the number of middle pieces."""
    tiles = mapkit.preview.load_tiles()
    lw, mw, rw = tiles[prefix + "_l"]["w"], tiles[prefix + "_a"]["w"], tiles[prefix + "_r"]["w"]
    pad_l, pad_r = 0.15, 0.9
    painted0 = lw - pad_l + rw - pad_r
    n = max(0, int(math.ceil((x1 - x0 - painted0) / mw - 1e-6)))
    painted = painted0 + n * mw
    start = x0 - (painted - (x1 - x0)) / 2.0 - pad_l
    run(m, prefix, start, n, h, layer)
    return n


def _inside(layer, x, h, m) -> bool:
    X, Y = x * 64.0, (m.top_h - h) * 64.0
    return 0 <= X <= layer.grid_w * 64.0 and 0 <= Y <= layer.grid_h * 64.0


def sets(m, area: str, spawn, front: bool = False) -> list:
    """The set's far layers (or, with `front`, its Foreground), each piece an object on its own
    parallax layer where the start screen shows it, composed around the spawn's marker point.
    A repeating piece's copies that fall past the layer are left out (the camera never gets there)."""
    data = load(area)
    ax, ay, c0x, c0y = start_screen(m, spawn)
    vw, vh = data["viewMeters"]
    # the set is composed with its walking line `walkMeters` under the start screen's top; this map's
    # floor (h 0) may lie higher or lower on its own start screen: the set is moved to meet it
    floor_on_screen = m.top_h - (c0y - vh / 2.0)
    shift = floor_on_screen - data["frame"]["walkMeters"] if "frame" in data else 0.0
    made = []
    for spec in data["layers"]:
        if bool(spec["front"]) != front or not spec["pieces"]:
            continue
        px = spec["parallaxX"]
        py = 1.0 if front else data["parallaxY"]
        layer = parallax_layer(m, f"{area} {spec['name']}", px, py, "closeview" if front else "farview",
                               spec["opacity"], spec["driftMetersPerSecond"])
        for piece in spec["pieces"]:
            w, h = size(piece["tile"])
            lift = 0.0 if spec["name"] == "Sky" else shift          # the sky is the screen's, not the ground's
            top = ay + (data["horizonMeters"] + lift + piece["atMeters"][1] - vh / 2) + py * (c0y - ay)
            left = ax + (piece["atMeters"][0] - vw / 2) + px * (c0x - ax)
            x, hh = left + w / 2.0, m.top_h - (top + h)
            if _inside(layer, x, hh, m):
                m.place(piece["tile"], round(x, 3), round(hh, 3), layer=layer)
        made.append(layer)
    return made


def place_kit(m, area: str, layer_names, layer, frame_x0: float = 0.0, x_max: float | None = None) -> int:
    """Every copy of the set's kit pieces whose `layer` is one of `layer_names`, where the concept
    stands them: x from the frame's left edge, y from the walking line. Returns how many."""
    n = 0
    for k in load(area)["kit"]:
        if k.get("layer") not in layer_names:
            continue
        w, h = k["sizeMeters"]
        fx, fy = k["frameMeters"]
        for x in k.get("copiesAt") or [fx]:
            cx, hb = frame_x0 + x + w / 2.0, -(fy + h)
            if (x_max is None or frame_x0 + x < x_max) and _inside(layer, cx, hb, m):
                m.place(k["tile"], round(cx, 3), round(hb, 3), layer=layer)
                n += 1
    return n


def put(m, tile: str, x_left: float, h_bottom: float, layer=None):
    """A piece with its canvas's left edge at x and its bottom edge at h."""
    w, _ = size(tile)
    return m.place(tile, round(x_left + w / 2.0, 3), round(h_bottom, 3), layer=layer)


def stack(m, tile: str, x0: float, h0: float, cols: int, rows: int, layer) -> None:
    """A module laid `cols` across and `rows` up from (x0, h0): a wall of wall blocks."""
    w, h = size(tile)
    for r in range(rows):
        for c in range(cols):
            put(m, tile, x0 + c * w, h0 + r * h, layer)


def row(m, tile: str, x0: float, x1: float, h_bottom: float, layer) -> None:
    """A module repeated sideways from x0 until it covers x1."""
    w, _ = size(tile)
    x = x0
    while x < x1 - 1e-6:
        put(m, tile, x, h_bottom, layer)
        x += w


def ledges(m, area: str, frame_x0: float = 0.0) -> list:
    """The one-way platform tiles on the tops the walk paints, at their measured walking lines."""
    out = []
    for led in load(area).get("ledges", []):
        _, th = size(led["tile"])
        x = frame_x0 + led["leftMeters"] + led["widthMeters"] / 2.0
        out.append(m.place(led["tile"], round(x, 3), round(led["upMeters"] - th, 3)))
    return out


def ground(m, area: str, frame_x0: float = 0.0, extend=None) -> int:
    """Hidden solids under the ground's measured walking lines (the art is the walk's own paint):
    one polygon per span down to the map's bottom. `extend` = {span index: [[x, h], ...]} carries a
    span on past the frame (map metres)."""
    spans = load(area).get("ground", [])
    for i, pts in enumerate(spans):
        line = [[frame_x0 + x, h] for x, h in pts] + list((extend or {}).get(i, []))
        line = [[min(max(x, 0.0), float(m.w)), h] for x, h in line]
        poly = line + [[line[-1][0], m.bottom], [line[0][0], m.bottom]]
        m.grey("solid", pts=[[round(x, 3), round(h, 3)] for x, h in poly], tags=["ground"], props=HIDDEN)
    return len(spans)


def run(m, prefix: str, x0: float, n_mid: int, h_top: float, layer=None) -> float:
    """A long platform laid from its modules: L, then A B A B ... (n_mid of them), then the right
    end that follows the last one (R after B, RA after A). Returns where it ends."""
    tiles = mapkit.preview.load_tiles()
    th = tiles[prefix + "_l"]["h"]
    x = x0
    seq = [prefix + "_l"] + [prefix + ("_a" if i % 2 == 0 else "_b") for i in range(n_mid)]
    seq.append(prefix + ("_ra" if n_mid % 2 == 1 else "_r"))
    for t in seq:
        put(m, t, x, h_top - th, layer)
        x += tiles[t]["w"]
    return x


def frame_info(area: str) -> dict:
    return load(area)["frame"]


def meta(area: str, tile: str) -> dict:
    """A kit piece's entry in its set (its size and what the cutter measured: `topMeters`, `mouthMeters`)."""
    for k in load(area)["kit"]:
        if k["tile"] == tile:
            return k
    raise MapError(f"{tile}: not in the {area} kit")


def put_line(m, area: str, tile: str, x_left: float, h_line: float, layer):
    """A piece whose measured walkable top (`topMeters` under its canvas's top) lies on the line h."""
    k = meta(area, tile)
    w, h = k["sizeMeters"]
    return put(m, tile, x_left, h_line + k.get("topMeters", 0.0) - h, layer)


__all__ = ["load", "sets", "kit_layer", "place_kit", "put", "stack", "row", "ledges", "ground", "run",
           "frame_info", "parallax_layer", "MapError"]
