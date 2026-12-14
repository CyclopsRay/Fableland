#!/usr/bin/env python3
"""objectkit — rig a map-object kind from its art, headless (MapObjects.gdd §11).

The collider studio's two "from the art" tools, on the command line, writing the same
`<kind>.object.json` the studio writes (`Scripts/MapCreation/Data/Objects/ObjectKind.cs`):

  * Top edge — pick an x range; follow the topmost opaque pixel of each column and simplify it
    to a polyline (a roof's line in one call). Rule: column x (0-based) gives the point
    (x + 0.5, top), `top` = the first row whose alpha >= the threshold (searched inside an
    optional [y0, y1) band); columns with no such pixel end the line there.
  * Trace — the outline of the opaque area (the largest one), simplified to a polygon; the
    tolerance rises in 0.5 px steps until it has at most 64 points (the §14 budget).

Both simplify with Douglas-Peucker at a tolerance in pixels (`MapGeometry.Simplify` in C#).
Coordinates printed and written are in the kind's frame: px from the pivot (+x right, +y down).
The pivot defaults to the middle of the base: the middle of the opaque area's width, its
last opaque row's bottom (§3 convention).

Usage:
  objectkit.py info    SPRITE                          size, used rect, default pivot
  objectkit.py topedge SPRITE --x0 A --x1 B [--y0 C --y1 D] [--pivot X Y] [--alpha 128] [--tol 2]
  objectkit.py trace   SPRITE [--pivot X Y] [--alpha 128] [--tol 3]
  objectkit.py new     KIND.object.json --id vk.x --name "X" --realm vk --category structure --sprite res://... [--pivot X Y]
  objectkit.py add     KIND.object.json --role oneway --tags rooftop  (--topedge A B [--y0 C --y1 D] | --trace | --json '{...}')
  objectkit.py from-art NAME.art.json [--out KIND.object.json]   a kind from the art session's sidecar
                                                                (its motions in the engine's names)

Pure Python + Pillow (no numpy: it is broken on the dev Mac).
"""

from __future__ import annotations

import argparse
import json
import math
import sys
from pathlib import Path

from PIL import Image

REPO = Path(__file__).resolve().parents[2]


# ---------------------------------------------------------------- the art

def load_alpha(sprite: str):
    """(width, height, alpha rows) of a sprite given as a file path or a res:// path."""
    path = resolve(sprite)
    im = Image.open(path).convert("RGBA")
    w, h = im.size
    a = im.getchannel("A").tobytes()
    return w, h, [a[y * w:(y + 1) * w] for y in range(h)]


def resolve(sprite: str) -> Path:
    if sprite.startswith("res://"):
        return REPO / sprite[len("res://"):]
    return Path(sprite)


def used_rect(w, h, rows, alpha=1):
    xs = [x for y in range(h) for x in range(w) if rows[y][x] >= alpha]
    ys = [y for y in range(h) if any(v >= alpha for v in rows[y])]
    if not xs:
        return (0, 0, w, h)
    return (min(xs), min(ys), max(xs) + 1, max(ys) + 1)


def default_pivot(w, h, rows, alpha=128):
    """The middle of the opaque area's width, at the bottom of its last opaque row."""
    left, _, right, bottom = used_rect(w, h, rows, alpha)
    return ((left + right) / 2.0, float(bottom))


# ---------------------------------------------------------------- geometry

def simplify(points, tol):
    """Douglas-Peucker; the ends are kept (MapGeometry.Simplify)."""
    if len(points) < 3:
        return list(points)
    keep = [False] * len(points)
    keep[0] = keep[-1] = True
    stack = [(0, len(points) - 1)]
    while stack:
        first, last = stack.pop()
        worst, at = -1.0, -1
        for i in range(first + 1, last):
            d = seg_dist(points[i], points[first], points[last])
            if d > worst:
                worst, at = d, i
        if at >= 0 and worst > tol:
            keep[at] = True
            stack.append((first, at))
            stack.append((at, last))
    return [p for p, k in zip(points, keep) if k]


def seg_dist(p, a, b):
    ax, ay = a
    bx, by = b
    px, py = p
    dx, dy = bx - ax, by - ay
    l2 = dx * dx + dy * dy
    if l2 < 1e-12:
        return math.hypot(px - ax, py - ay)
    t = max(0.0, min(1.0, ((px - ax) * dx + (py - ay) * dy) / l2))
    return math.hypot(px - (ax + t * dx), py - (ay + t * dy))


def top_edge(w, h, rows, x0, x1, y0=0, y1=None, alpha=128, tol=2.0):
    """The Top edge rule (module docstring), in sprite pixels."""
    y1 = h if y1 is None else y1
    line = []
    for x in range(max(0, int(x0)), min(w, int(x1))):
        top = next((y for y in range(max(0, int(y0)), min(h, int(y1))) if rows[y][x] >= alpha), None)
        if top is None:
            if line:
                break
            continue
        line.append((x + 0.5, float(top)))
    return simplify(line, tol)


def trace(w, h, rows, alpha=128, tol=3.0):
    """The outline of the largest opaque area, on pixel corners, clockwise on screen (the
    opaque side on the right of each step), simplified."""
    solid = lambda x, y: 0 <= x < w and 0 <= y < h and rows[y][x] >= alpha
    out = {}
    def edge(a, b):
        out.setdefault(a, []).append(b)
    for y in range(h):
        for x in range(w):
            if not solid(x, y):
                continue
            if not solid(x, y - 1):
                edge((x, y), (x + 1, y))              # top, going right
            if not solid(x + 1, y):
                edge((x + 1, y), (x + 1, y + 1))      # right side, going down
            if not solid(x, y + 1):
                edge((x + 1, y + 1), (x, y + 1))      # bottom, going left
            if not solid(x - 1, y):
                edge((x, y + 1), (x, y))              # left side, going up
    used, loops = set(), []
    for start in sorted(out):
        for first in out[start]:
            if (start, first) in used:
                continue
            loop, a, b = [start], start, first
            while (a, b) not in used:
                used.add((a, b))
                if b == start:
                    break
                loop.append(b)
                nxt = [c for c in out.get(b, []) if (b, c) not in used]
                if not nxt:
                    break
                a, b = b, nxt[0]
            if len(loop) >= 4:
                loops.append(loop)
    if not loops:
        return []
    best = max(loops, key=lambda l: abs(area(l)))
    pts = [(float(x), float(y)) for x, y in best]
    # Simplify a closed ring in two halves split at the point farthest from the first.
    far = max(range(len(pts)), key=lambda i: math.hypot(pts[i][0] - pts[0][0], pts[i][1] - pts[0][1]))
    a = simplify(pts[:far + 1], tol)
    b = simplify(pts[far:] + [pts[0]], tol)
    return a[:-1] + b[:-1]


MAX_POINTS = 64     # §14: the most vertices an authored polygon may have (ColliderSampling.MaxPolygonVertices)


def trace_within_budget(w, h, rows, alpha=128, tol=3.0, max_points=MAX_POINTS):
    """Trace, raising the tolerance in 0.5 px steps until the outline fits the budget
    (`ArtOutline.TraceWithinBudget`). Returns (points, tolerance used)."""
    pts = trace(w, h, rows, alpha, tol)
    while len(pts) > max_points and tol < 64.0:
        tol += 0.5
        pts = trace(w, h, rows, alpha, tol)
    return pts, tol


def area(loop):
    s = 0.0
    for i in range(len(loop)):
        x1, y1 = loop[i]
        x2, y2 = loop[(i + 1) % len(loop)]
        s += x1 * y2 - x2 * y1
    return s / 2.0


def to_kind_frame(points, pivot):
    px, py = pivot
    return [[num(x - px), num(y - py)] for x, y in points]


def num(v):
    """A number as the C# writer would print it: whole numbers without a decimal point."""
    r = round(float(v), 2)
    return int(r) if r == int(r) else r


# ---------------------------------------------------------------- kind files

def read_kind(path):
    return json.loads(Path(path).read_text(encoding="utf-8"))


def write_kind(path, kind):
    """Write a kind file in the layout the game writes (`ObjectKindJson`): indented, camelCase."""
    Path(path).parent.mkdir(parents=True, exist_ok=True)
    Path(path).write_text(json.dumps(kind, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")


def new_kind(kind_id, name, realm, category, sprite=None, pivot=None):
    kind = {"id": kind_id, "displayName": name, "realm": realm, "category": category}
    if sprite:
        w, h, rows = load_alpha(sprite)
        pv = pivot or default_pivot(w, h, rows)
        kind["art"] = {"sprite": sprite, "pivot": [num(pv[0]), num(pv[1])]}
    kind["colliders"] = []
    return kind


SCENES = {"FireHazard": "res://Scenes/FireHazard.tscn", "FreezeHazard": "res://Scenes/FreezeHazard.tscn",
          "LavaHazard": "res://Scenes/LavaHazard.tscn", "SpikeHazard": "res://Scenes/SpikeHazard.tscn"}


# The art sidecars' words for a few engine names (MapBehaviours.cs reads the right-hand ones).
BEHAVIOUR_TYPES = {"toll": "bell"}
BEHAVIOUR_PARAMS = {"cooldownSeconds": "cooldownSec", "holdSeconds": "holdSec", "reformSeconds": "reformSec",
                    "knockbackRadiusM": "radiusM", "gullScatterSeconds": "gullFleeSec"}
TAG_SPELLING = {"crowsnest": "crowsNest"}


def _behaviour_from_art(b):
    out = {}
    for k, v in b.items():
        if k == "type":
            out["type"] = BEHAVIOUR_TYPES.get(v, v)
        else:
            out[BEHAVIOUR_PARAMS.get(k, k)] = v
    return out


def _collider_from_art(c):
    """One sidecar collider (vk-art-kit's `.art.json`) as a kind collider (ObjectKind.cs)."""
    geometry = c.get("geometry") or c.get("shape")
    out = {"role": c["role"]}
    if geometry == "ellipse":
        cx, cy = c["centre"]
        rx, ry = c["radii"]
        out.update(shape="ellipse", center=[num(cx), num(cy)], size=[num(2 * rx), num(2 * ry)])
    else:
        out.update(shape=geometry, points=[[num(x), num(y)] for x, y in c["points"]])
    if c.get("name"):
        out["name"] = c["name"]
    if c.get("tags"):
        out["tags"] = [TAG_SPELLING.get(t, t) for t in c["tags"]]
    if c["role"] == "hazard":
        scene = c.get("scene") or "FireHazard"
        out["scene"] = scene if scene.startswith("res://") else SCENES.get(scene, f"res://Scenes/{scene}.tscn")
    if c["role"] == "soft" and isinstance(c.get("soft"), dict):
        # the sidecar's own soft settings, in the engine's names (SoftTuningData: stagnationIndex, gravityIndex,
        # gravityScale, sinkSpeed, drag, flowX, flowY, medium) — a windmill's sails carry whoever they take
        out["soft"] = {k: (v if isinstance(v, bool) else num(v)) for k, v in c["soft"].items()}
    elif c["role"] == "soft" and "soft" not in c and "tuning" not in c:
        out["soft"] = {"stagnationIndex": 0.3}      # foliage / cloud (MapCreation.gdd §2.2a)
    return out


PX = 64.0   # px per metre (Units.PixelsPerMeter)

# The engine's motion fields in the order the game writes them (MotionDef, ObjectKind.cs).
MOTION_KEYS = ("type", "degPerSec", "phaseDeg", "amplitudeDeg", "periodSec", "phase", "amplitude", "points",
               "speed", "mode", "holdSec", "easing", "follows", "axis", "settleSec", "stretch")

# A sidecar types some of a motion's numbers (`degPerSecond`, `ampM`, `periodS`, `deg`) and leaves the
# rest to its `note`; those are made numbers once, here (MapObjects.gdd §7, Decisions 2026-12-01).
ART_MOTIONS = {
    # "rung: swings and settles in 2 s" — a STRUCK pendulum about the bell's yoke (`deg` is its swing)
    "swing": {"type": "pendulum", "periodSec": 0.8, "settleSec": 2},
    # "scale y 0.9-1.1 and sway +-3 deg, ~0.6 s"
    "flicker": {"type": "flicker", "amplitudeDeg": 3, "periodSec": 0.6, "stretch": 0.1},
    # the fountain's jet, "the water column shimmers": it surges, without a sway
    "loop": {"type": "flicker", "periodSec": 1.2, "stretch": 0.03},
}

# Paths a sidecar leaves to the map ("the map sets the loop"): per kind, per part, the stops of the
# part's PIVOT in the KIND's frame (px from the kind's pivot, +y down) and the path's timing — the
# kind's default; a map gives a copy its own (`PartMotions`). A part that `follows` another is written
# as a follower (`follows`, `axis`): the engine gives it its leader's motion — as each copy runs it —
# on that axis, so it is over (or beside) it at every instant: a trolley on its rail over the load it
# carries, whatever loop the map sets (MapObjects.gdd §7).
ART_PATHS = {
    "vk.crane": {
        # Blueprint S2: "lifted on the quay, carried over the water, lowered to the boats and back
        # (14 s, 1.5 s holds)". The net's ring at its pivot: on the quay its pallet rests on the base
        # line (pivot 203 px up: its height); lifted, its ring meets the trolley's hook (the trolley's
        # bottom, 485 px up: the floor at 5.75 m, a jump below the jib); lowered at the jib's end, its
        # floor is 1.5 m below the quay (a boat's deck). It turns round at x 330, clear of the brace
        # where it meets the jib; the far end is the art's own rest place (577.1, the jib's tip).
        "net": {"stops": [[330, -203], [330, -485], [577.1, -485], [577.1, -21]],
                "periodSec": 14, "holdSec": 1.5, "mode": "pingpong", "easing": "smooth"},
        "trolley": {"follows": "net", "axis": "x"},
    },
}


def _ordered_motion(m):
    """A motion's fields in the game's order; unset ones (0, empty) left out, as the game leaves them."""
    return {k: m[k] for k in MOTION_KEYS if k == "type" or m.get(k) not in (None, 0, "", [])}


def _motion_from_art(m, kind_id, part=None, parts=None):
    """One sidecar motion (a part's, or the whole kind's with `part` None) in the engine's names
    (`ObjectMotion`). A motion the converter does not know stops the conversion: a motion dropped
    silently is a kind that stands still (the v0.14.4 crane, boats, bell, flame and jet)."""
    if not m:
        return None
    t = m.get("type")
    out = {"type": t}
    if t == "rotate":
        out["degPerSec"] = num(m.get("degPerSecond", m.get("degPerSec", 0)))
        out["phaseDeg"] = num(m.get("phaseDeg", 0))
    elif t == "bob":
        # The swell lifts and drops (ampM, metres); the map sets each copy's phase (an instance motion).
        out["periodSec"] = num(m.get("periodS", m.get("periodSec", 0)))
        out["amplitude"] = [0, num(m.get("ampM", 0) * PX)]
    elif t == "pendulum":
        # A pendulum that never rests, in the engine's own names (the Kingdom of Horror's hanging
        # walkway, cage and lantern: `kh_objects.py`): it swings about the pivot it hangs from.
        out["amplitudeDeg"] = num(m.get("amplitudeDeg", 0))
        out["periodSec"] = num(m.get("periodSec", 0))
        out["phase"] = num(m.get("phase", 0))
    elif t in ART_MOTIONS:
        out = dict(ART_MOTIONS[t])
        if t == "swing" and m.get("deg") is not None:
            out["amplitudeDeg"] = num(m["deg"])
    elif t == "path":
        own = ART_PATHS.get(kind_id, {}).get(part)
        if own is None:
            raise SystemExit(f"{kind_id}: part '{part}' has a path with no stops — add them to ART_PATHS")
        if own.get("follows"):
            if own["follows"] not in ART_PATHS[kind_id] or "follows" in ART_PATHS[kind_id][own["follows"]]:
                raise SystemExit(f"{kind_id}: part '{part}' follows '{own['follows']}', which has no stops of its own")
            out["follows"] = own["follows"]
        else:
            origin = next(q for q in parts if q["name"] == part)["at"]
            out.update({k: v for k, v in own.items() if k != "stops"})
            out["points"] = [[num(x - origin[0]), num(y - origin[1])] for x, y in own["stops"]]
        if own.get("axis"):
            out["axis"] = own["axis"]
    else:
        raise SystemExit(f"{kind_id}: unknown art motion '{t}'" + (f" on part '{part}'" if part else "") +
                         " — map it to an engine motion in objectkit (MapObjects.gdd §7)")
    return _ordered_motion(out)


# Buildings pass through (the owner, 2026-12-01; MapObjects.gdd Decisions): fighters walk in front
# of a building. On a structure, a solid body (tagged tower or post) does not collide, and a solid
# top (tagged dome, cap, chimney or dovecote) is a one-way — a dome's or cap's line keeps its
# points, a chimney's or dovecote's box becomes its top edge. Props, rocks, walls and rims stay solid.
# "Only walls block the way" (the owner, 2026-12-04; MapObjects.gdd, Decisions). A building's body
# never blocks (2026-12-01: "buildings pass through"), and now neither does a plant, a pot, a prop,
# a rim or a plinth: each keeps its top as a one-way you can stand on and walk through. What stays
# solid is a wall: a collider tagged `wall` or `rock`, on a kind that is neither a building (a kind
# with a roof, a balcony, a gallery, a dome …) nor a plant.
PASS_THROUGH_BODY = {"tower", "post"}
WALL_TAGS = {"wall", "rock"}
BUILDING_TOPS = {"rooftop", "roof", "balcony", "gallery", "dome", "eave", "cap", "chimney", "dovecote", "terrace"}
TOP_FLOOR_PX = 24      # a top chain starts and ends where it leaves the shape's bottom band (the feet of its sides)
TOP_TOL_PX = 2.0       # the chain is simplified at this tolerance (Douglas-Peucker)


def is_building(colliders):
    return any(set(c.get("tags") or []) & BUILDING_TOPS for c in colliders)


def top_chain(points):
    """The upper boundary of a closed polygon (kind frame, +y down), left to right: the chain between
    its leftmost and rightmost corners that runs higher, without the stretches in the shape's bottom
    band (the feet of its sides), simplified. Its steep stretches are walls of the shape, which a
    one-way never holds, so a body walks through them."""
    n = len(points)
    if n < 3:
        return [list(p) for p in points]
    left = min(range(n), key=lambda i: (points[i][0], points[i][1]))
    right = min(range(n), key=lambda i: (-points[i][0], points[i][1]))

    def walk(step):
        chain, i = [points[left]], left
        while i != right:
            i = (i + step) % n
            chain.append(points[i])
        return chain

    a, b = walk(1), walk(-1)
    chain = a if sum(p[1] for p in a) / len(a) <= sum(p[1] for p in b) / len(b) else b
    bottom = max(p[1] for p in points)
    keep = [i for i, p in enumerate(chain) if p[1] < bottom - TOP_FLOOR_PX]
    if keep:
        chain = chain[keep[0]: keep[-1] + 1]
    chain = simplify([tuple(p) for p in chain], TOP_TOL_PX) if len(chain) > 2 else chain
    return [[num(x), num(y)] for x, y in chain]


def _as_top(c):
    """A solid collider as the one-way along its top (its name and tags kept)."""
    shape = c.get("shape")
    if shape == "polygon":
        pts = top_chain(c["points"])
    elif shape == "rect":
        (cx, cy), (w, h) = c["center"], c["size"]
        pts = [[num(cx - w / 2), num(cy - h / 2)], [num(cx + w / 2), num(cy - h / 2)]]
    elif shape == "polyline":
        pts = c["points"]
    else:
        return None
    if len(pts) < 2:
        return None
    out = {"role": "oneway", "shape": "polyline", "points": pts}
    for key in ("tags", "name"):
        if c.get(key):
            out[key] = c[key]
    return out


def walls_only(colliders, category):
    """A kind's colliders with "only walls block the way" applied (it covers the older
    buildings-pass-through rule: a structure's tower and post bodies are dropped)."""
    building = is_building(colliders)
    out = []
    for c in colliders:
        tags = set(c.get("tags") or [])
        if c.get("role") != "solid":
            out.append(c)
        elif category == "structure" and tags & PASS_THROUGH_BODY:
            continue
        elif tags & WALL_TAGS and not building and category != "plant":
            out.append(c)
        else:
            top = _as_top(c)
            if top:
                out.append(top)
    return out


def pass_through(colliders, category):
    """Kept for older callers: the rule is now `walls_only`."""
    return walls_only(colliders, category)


def kind_from_art(sidecar_path, realm="vk", realm_dir="VanillaKingdom"):
    """A kind file from an art sidecar (`<name>.art.json`, written by the art session): its sprite,
    pivot, colliders, parts, sockets and behaviours, in the kind's frame. Sizes stay the sprite's."""
    d = json.loads(Path(sidecar_path).read_text(encoding="utf-8"))
    base = f"res://Assets/Objects/{realm_dir}/"
    # The id is the file's own name: several sprites of one catalogue entry (cloud_s, cloud_m_b …)
    # share the sidecar's `kind`, which is kept as the kind's `family` (the palette groups by it).
    stem = Path(sidecar_path).name[: -len(".art.json")]
    kid = f"{realm}.{stem}"
    family = d.get("kind") or kid
    name = stem.replace("_", " ").title()
    kind = {"id": kid, "displayName": name, "realm": realm, "category": d.get("category", "prop"),
            "art": {"sprite": base + d["sprite"], "pivot": [num(v) for v in d["pivotPx"]]},
            "colliders": [_collider_from_art(c) for c in d.get("colliders", [])]}
    kind["colliders"] = pass_through(kind["colliders"], kind["category"])
    if family != kid:
        kind["family"] = family
    behaviours = []
    for i, c in enumerate(d.get("colliders", [])):
        b = c.get("behaviour")
        if isinstance(b, dict) and b.get("type"):
            entry = _behaviour_from_art(b)
            entry.setdefault("collider", i)
            behaviours.append(entry)
    parts = []
    for p in d.get("parts", []):
        part = {"name": p["name"], "at": [num(v) for v in p["at"]],
                "art": {"sprite": base + p["sprite"], "pivot": [num(v) for v in p["pivotPx"]]}}
        if p.get("colliders"):
            part["colliders"] = [_collider_from_art(c) for c in p["colliders"]]
        motion = _motion_from_art(p.get("motion"), kid, p["name"], d.get("parts", []))
        if motion:
            part["motion"] = motion
        parts.append(part)
    sockets = []
    for sname, at in (d.get("sockets") or {}).items():
        if isinstance(at, dict):
            target = next((q for q in parts if q["name"] == at.get("part")), None)
            if target is None:
                continue
            target.setdefault("sockets", []).append({"name": sname, "at": [num(v) for v in at["at"]]})
        else:
            sockets.append({"name": sname, "at": [num(v) for v in at]})
    if sockets:
        kind["sockets"] = sockets
    if parts:
        kind["parts"] = parts
    whole = _motion_from_art(d.get("motion"), kid)      # the whole object moves (the boats' bob)
    if whole:
        kind["motion"] = whole
    if behaviours:
        kind["behaviours"] = behaviours
    kind["provenance"] = d.get("provenance", {})
    if d.get("notes"):
        kind["provenance"] = dict(kind["provenance"], notes=d["notes"])
    return kind


def pivot_of(kind):
    p = (kind.get("art") or {}).get("pivot") or [0, 0]
    return (float(p[0]), float(p[1]))


# ---------------------------------------------------------------- CLI

def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = ap.add_subparsers(dest="cmd", required=True)

    i = sub.add_parser("info")
    i.add_argument("sprite")

    for name in ("topedge", "trace"):
        p = sub.add_parser(name)
        p.add_argument("sprite")
        p.add_argument("--pivot", nargs=2, type=float)
        p.add_argument("--alpha", type=int, default=128)
        p.add_argument("--tol", type=float, default=2.0 if name == "topedge" else 3.0)
        if name == "topedge":
            p.add_argument("--x0", type=float, required=True)
            p.add_argument("--x1", type=float, required=True)
            p.add_argument("--y0", type=float, default=0)
            p.add_argument("--y1", type=float, default=None)

    n = sub.add_parser("new")
    n.add_argument("kind")
    n.add_argument("--id", required=True)
    n.add_argument("--name", required=True)
    n.add_argument("--realm", required=True)
    n.add_argument("--category", required=True)
    n.add_argument("--sprite")
    n.add_argument("--pivot", nargs=2, type=float)

    fa = sub.add_parser("from-art", help="a kind file from an art sidecar (<name>.art.json)")
    fa.add_argument("sidecar")
    fa.add_argument("--out", help="default: <name>.object.json beside the sidecar")

    wo = sub.add_parser("walls-only", help="apply 'only walls block the way' to kind files in place")
    wo.add_argument("kinds", nargs="+")
    wo.add_argument("--dry", action="store_true", help="print what would change, write nothing")

    a = sub.add_parser("add")
    a.add_argument("kind")
    a.add_argument("--role", required=True)
    a.add_argument("--tags", default="")
    a.add_argument("--name")
    a.add_argument("--alpha", type=int, default=128)
    a.add_argument("--tol", type=float)
    g = a.add_mutually_exclusive_group(required=True)
    g.add_argument("--topedge", nargs=2, type=float, metavar=("X0", "X1"))
    g.add_argument("--trace", action="store_true")
    g.add_argument("--json")
    a.add_argument("--y0", type=float, default=0)
    a.add_argument("--y1", type=float, default=None)

    args = ap.parse_args(argv)

    if args.cmd == "info":
        w, h, rows = load_alpha(args.sprite)
        print(json.dumps({"size": [w, h], "used": used_rect(w, h, rows, 128), "pivot": default_pivot(w, h, rows)}))
        return 0

    if args.cmd in ("topedge", "trace"):
        w, h, rows = load_alpha(args.sprite)
        pivot = tuple(args.pivot) if args.pivot else default_pivot(w, h, rows, args.alpha)
        if args.cmd == "topedge":
            pts = top_edge(w, h, rows, args.x0, args.x1, args.y0, args.y1, args.alpha, args.tol)
        else:
            pts, _ = trace_within_budget(w, h, rows, args.alpha, args.tol)
        print(json.dumps(to_kind_frame(pts, pivot)))
        return 0

    if args.cmd == "from-art":
        kind = kind_from_art(args.sidecar)
        out = args.out or str(Path(args.sidecar)).replace(".art.json", ".object.json")
        write_kind(out, kind)
        print(f"wrote {out}: {len(kind['colliders'])} colliders, {len(kind.get('parts', []))} parts, "
              f"{len(kind.get('sockets', []))} sockets")
        return 0

    if args.cmd == "walls-only":
        for path in args.kinds:
            kind = read_kind(path)
            before = json.dumps(kind)
            kind["colliders"] = walls_only(kind.get("colliders", []), kind.get("category"))
            for part in kind.get("parts", []) or []:
                if part.get("colliders"):
                    part["colliders"] = walls_only(part["colliders"], kind.get("category"))
            if json.dumps(kind) == before:
                continue
            solid = sum(1 for c in kind["colliders"] if c.get("role") == "solid")
            print(f"{'would change' if args.dry else 'wrote'} {path}: "
                  f"{', '.join(c['role'] + ':' + ','.join(c.get('tags') or []) for c in kind['colliders'])}"
                  f" ({solid} solid left)")
            if not args.dry:
                write_kind(path, kind)
        return 0

    if args.cmd == "new":
        kind = new_kind(args.id, args.name, args.realm, args.category, args.sprite, tuple(args.pivot) if args.pivot else None)
        write_kind(args.kind, kind)
        print(f"wrote {args.kind}")
        return 0

    if args.cmd == "add":
        kind = read_kind(args.kind)
        if args.json:
            collider = json.loads(args.json)
        else:
            sprite = kind["art"]["sprite"]
            w, h, rows = load_alpha(sprite)
            pivot = pivot_of(kind)
            if args.topedge:
                pts = top_edge(w, h, rows, args.topedge[0], args.topedge[1], args.y0, args.y1, args.alpha,
                               args.tol if args.tol is not None else 2.0)
                collider = {"shape": "polyline", "points": to_kind_frame(pts, pivot)}
            else:
                pts, _ = trace_within_budget(w, h, rows, args.alpha, args.tol if args.tol is not None else 3.0)
                collider = {"shape": "polygon", "points": to_kind_frame(pts, pivot)}
        collider = {"role": args.role, **collider}
        if args.name:
            collider["name"] = args.name
        if args.tags:
            collider["tags"] = [t for t in args.tags.split(",") if t]
        kind.setdefault("colliders", []).append(collider)
        write_kind(args.kind, kind)
        print(f"{args.kind}: + {args.role} {collider['shape']} ({len(collider.get('points', []))} points)")
        return 0
    return 1


if __name__ == "__main__":
    sys.exit(main())
