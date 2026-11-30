#!/usr/bin/env python3
"""objectkit — rig a map-object kind from its art, headless (MapObjects.gdd §11).

The collider studio's two "from the art" tools, on the command line, writing the same
`<kind>.object.json` the studio writes (`Scripts/MapCreation/Data/Objects/ObjectKind.cs`):

  * Top edge — pick an x range; follow the topmost opaque pixel of each column and simplify it
    to a polyline (a roof's line in one call). Rule: column x (0-based) gives the point
    (x + 0.5, top), `top` = the first row whose alpha >= the threshold (searched inside an
    optional [y0, y1) band); columns with no such pixel end the line there.
  * Trace — the outline of the opaque area (the largest one), simplified to a polygon.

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
            pts = trace(w, h, rows, args.alpha, args.tol)
        print(json.dumps(to_kind_frame(pts, pivot)))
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
                pts = trace(w, h, rows, args.alpha, args.tol if args.tol is not None else 3.0)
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
