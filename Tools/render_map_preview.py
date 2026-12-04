#!/usr/bin/env python3
"""Render a combat map JSON (`Maps/*.json` or a `user://maps` file) to a PNG, offline.

This mirrors what the game draws — `Scripts/MapCreation/Runtime/MapVisualBuilder.cs`
and `Scripts/MapCreation/Data/TileVisualResolver.cs` — so a map can be reviewed without
launching Godot:

  * layers back-to-front, with tint / opacity, horizontal looping and camera parallax;
  * layered-hill ground atlases classified from same-group neighbours
    (`HillAutotile.cs`), including the per-column variant groups;
  * prop sprites trimmed to their used rect, aspect-fitted in the footprint and anchored
    bottom-centre;
  * each tile at its anchor cell plus its sub-cell nudge (`TilePlacement.cs`): `SubX` /
    `SubY` quarter cells for props, platforms, hazards and markers, never for terrain.

Everything here is on the 1 m grid: a cell is 1 m (64 px in game), footprints are in 1 m
cells. A map file still on the 2 m grid (format 2) is brought over in memory first, by the
same rule the game uses (`Tools/scale64/grid.py`).

Tile metadata comes from the `*.tile.json` sidecars under `Assets/Sprites/Tiles/`, plus a
small table for the older beach tiles that predate sidecars. The C# `TileRegistry` is
still the source of truth in-game; `TileSetAudit` (run at editor boot) checks the two agree.

Usage:
    python3 Tools/render_map_preview.py Maps/wulin_bamboo_sea.json
    python3 Tools/render_map_preview.py --all --scale 16 --out-dir /tmp/previews
    python3 Tools/render_map_preview.py Maps/x.json --view 30,12        # an in-game screen
    python3 Tools/render_map_preview.py Maps/x.json --markers           # show spawn/goal markers
"""

from __future__ import annotations

import argparse
import json
import math
import sys
from pathlib import Path

try:
    from PIL import Image, ImageDraw
except ImportError:
    print("This script requires Pillow: pip install Pillow", file=sys.stderr)
    sys.exit(1)

REPO = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(REPO / "Tools" / "scale64"))
import grid as metre_grid  # noqa: E402  (the 2 m -> 1 m rules)

TILES = REPO / "Assets" / "Sprites" / "Tiles"
VK = "Assets/Sprites/Tiles/VanillaKingdom/"
VIEW_W, VIEW_H = 1152 / 32.0, 648 / 32.0      # one screen in cells: the 1152x648 view shows 32 px per metre (36 x 20.25 m)
SUBCELLS = 4                                  # nudge steps per cell (TilePlacement.SubcellsPerCell): 16 px = 0.25 m
MAX_NUDGE = SUBCELLS - 1                      # a nudge is -3..3 quarter cells; a fourth is the next cell

# Beach / core tiles registered in TileRegistry.cs without a sidecar: (sprite, w, h, color).
LEGACY = {
    # (Beach sand and grass left this table in v0.12.16: they are strip atlases with sidecars
    # now, like every painted realm's ground, and are read from those below.)
    "ground.stone": dict(color="#8D8D8D"),
    # Footprints are in 1 m cells, as in TileRegistry.cs: ground and rule zones are one cell,
    # everything else from the first kits is an even number of cells each way.
    "platform.wood": dict(w=2, h=2, color="#A0693D"),
    "platform.vine": dict(w=2, h=2, color="#6B8E23"),
    "platform.bench": dict(sprite=VK + "Platform/platform_bench.png", w=4, h=2, color="#B88755"),
    "platform.sun_lounger": dict(sprite=VK + "Platform/platform_sun_lounger.png", w=6, h=2, color="#C8A675"),
    "platform.lifeguard_tower": dict(sprite=VK + "Platform/platform_lifeguard_tower.png", w=8, h=16, color="#4F9B9B"),
    "softvolume.bush1x1": dict(w=2, h=2, color="#2E8B57"),
    "softvolume.cloud1x1": dict(sprite=VK + "SoftVolume/softvolume_cloud_small.png", w=2, h=2, color="#B0E0E6"),
    "softvolume.cloud2x1": dict(sprite=VK + "SoftVolume/softvolume_cloud_medium.png", w=4, h=2, color="#ADD8E6"),
    "softvolume.cloud3x2": dict(sprite=VK + "SoftVolume/softvolume_cloud_large.png", w=6, h=4, color="#A9D7E3"),
    "softvolume.palm_tree": dict(sprite=VK + "SoftVolume/softvolume_palm_tree_v2.png", w=6, h=8, color="#4E9A51"),
    "hazard.bonfire": dict(sprite=VK + "Hazard/hazard_bonfire_flat.png", w=4, h=2, color="#FF4500"),
    "hazard.freezepit": dict(w=2, h=2, color="#66CCFF"),
    "hazard.tsunami_trigger": dict(w=2, h=2, color="#287DB5"),
    "deco.flower": dict(w=2, h=2, color="#FF69B4"),
    "deco.rock": dict(w=2, h=2, color="#708090"),
    "deco.caution_sign": dict(sprite=VK + "Decoration/deco_caution_monkey.png", w=2, h=4, color="#E66B42"),
    "deco.sand_castle": dict(sprite=VK + "Decoration/deco_sand_castle.png", w=4, h=4, color="#DDBB68"),
    "deco.sun": dict(sprite=VK + "Decoration/deco_sun_chibi.png", w=4, h=4, color="#FFD24A"),
    "deco.column": dict(w=2, h=6, color="#CFC7B0"),
    "rule.cloudZone": dict(color="#DDA0DD", locked=True),
    "rule.pl_cloudZone": dict(color="#DDA0DD", locked=True),
    "rule.kh_vineZone": dict(color="#E0218A", locked=True),
}
MARKER_CELLS = 2      # a marker's footprint, each way: the 2 m box of a body
MARKERS = {
    "spawn.character": ("#1E90FF", "P"),
    "spawn.respawn": ("#FFD700", "R"),
    "spawn.enemy": ("#E03131", "E"),
    "goal.level": ("#B24BF3", "G"),
}


def grid_locked(def_id, info):
    """`TilePlacement.IsGridLocked`: terrain (ground and every connected-look fill, such as
    lava), rule zones and unknown ids stay on the grid; everything else can be nudged."""
    if def_id in MARKERS:
        return False
    if info is None or def_id.startswith("rule."):
        return True
    return bool(info.get("locked"))


def nudge(tile, info):
    """A placed tile's sub-cell nudge in CELLS, as `TilePlacement.NudgeX/NudgeY` read it:
    0 for a grid-locked kind, otherwise the stored quarter cells kept within +-3."""
    if grid_locked(tile["DefId"], info):
        return 0.0, 0.0
    clamp = lambda v: max(-MAX_NUDGE, min(MAX_NUDGE, int(v or 0)))
    return clamp(tile.get("SubX")) / SUBCELLS, clamp(tile.get("SubY")) / SUBCELLS


def load_tiles():
    """Tile id -> metadata, footprints in 1 m cells. Markers are included (`marker=True`)."""
    tiles = {}
    for k, v in LEGACY.items():
        tiles[k] = dict(w=1, h=1, fill=False, locked=k.startswith("ground."))
        tiles[k].update(v)
    for k in MARKERS:
        tiles[k] = dict(w=MARKER_CELLS, h=MARKER_CELLS, fill=False, locked=False, marker=True)
    for side in sorted(TILES.rglob("*.tile.json")):
        d = json.loads(side.read_text(encoding="utf-8"))
        metre_grid.upgrade_sidecar(d)            # a sidecar still on the 2 m grid, read as it will be
        tid = d["id"]
        if tid in LEGACY:                        # beach sand/grass keep their registry wiring
            continue
        png = Path(str(side)[: -len(".tile.json")] + ".png")
        rel = str(png.relative_to(REPO))
        entry = dict(w=d.get("footprint", {}).get("w", 1), h=d.get("footprint", {}).get("h", 1),
                     fill=bool(d.get("fillFootprint")), sprite=rel, color="#FF00FF",
                     locked=str(d.get("role", "")).lower() == "ground" or bool(d.get("autotileGroup")))
        if d.get("autotileGroup"):
            # Group membership alone (a slope block: one sprite that the ground around it
            # counts as more of the same ground) — `AutotileProbe.SameGroup` asks only this.
            entry.update(group=d["autotileGroup"])
        if d.get("autotileGroup") and d.get("autotileKind") == "layered_hill_strip" and d.get("artSource"):
            entry.update(atlas=d["artSource"][len("res://"):],
                         variants=int(d.get("autotileVariants", 1)), strip=True,
                         span=max(1, int(d.get("autotileSpan", 1))))
        tiles[tid] = entry
    return tiles


class Painter:
    def __init__(self, scale):
        self.scale = scale
        self._img = {}
        self._fit = {}

    def image(self, rel):
        if rel not in self._img:
            path = REPO / rel
            self._img[rel] = Image.open(path).convert("RGBA") if path.exists() else None
        return self._img[rel]

    def prop(self, rel, w, h, flip):
        """Used-rect trim -> aspect-fit -> bottom-centre, exactly like the game."""
        key = (rel, w, h, flip)
        if key not in self._fit:
            im = self.image(rel)
            if im is None:
                self._fit[key] = None
            else:
                box = im.getchannel("A").getbbox() or (0, 0, im.width, im.height)
                im = im.crop(box)
                fw, fh = w * self.scale, h * self.scale
                s = min(fw / im.width, fh / im.height)
                size = (max(1, round(im.width * s)), max(1, round(im.height * s)))
                im = im.resize(size, Image.LANCZOS)
                if flip:
                    im = im.transpose(Image.FLIP_LEFT_RIGHT)
                self._fit[key] = (im, round((fw - size[0]) / 2), fh - size[1])
        return self._fit[key]

    def atlas_cell(self, rel, col, row, cols, rows, span=1, sub_col=0, sub_row=0):
        """One map cell's part of an atlas cell: (sub_col, sub_row) of span x span
        (`TileVisual.Region`). The atlas cell is scaled as a whole first, so the parts of
        one cell meet without a seam."""
        whole = (rel, col, row)
        if whole not in self._fit:
            im = self.image(rel)
            if im is None:
                self._fit[whole] = None
            else:
                cw, ch = im.width / cols, im.height / rows
                cell = im.crop((round(col * cw), round(row * ch), round((col + 1) * cw), round((row + 1) * ch)))
                self._fit[whole] = cell.resize((self.scale * span, self.scale * span), Image.LANCZOS)
        cell = self._fit[whole]
        if cell is None or span <= 1:
            return cell
        key = (rel, col, row, sub_col, sub_row)
        if key not in self._fit:
            s = self.scale
            self._fit[key] = cell.crop((sub_col * s, sub_row * s, (sub_col + 1) * s, (sub_row + 1) * s))
        return self._fit[key]

    def fill(self, rel, w, h):
        key = (rel, "fill", w, h)
        if key not in self._fit:
            im = self.image(rel)
            self._fit[key] = None if im is None else im.resize((w * self.scale, h * self.scale), Image.LANCZOS)
        return self._fit[key]


def comp(dst, src, x, y):
    """Alpha-composite `src` onto `dst` at (x, y), clipping to the destination."""
    sx0, sy0 = max(0, -x), max(0, -y)
    sx1, sy1 = min(src.width, dst.width - x), min(src.height, dst.height - y)
    if sx1 <= sx0 or sy1 <= sy0:
        return
    if (sx0, sy0, sx1, sy1) != (0, 0, src.width, src.height):
        src = src.crop((sx0, sy0, sx1, sy1))
    dst.alpha_composite(src, (x + sx0, y + sy0))


def hill_cell(same, x, y, variants, strip=True, span=1):
    """HillAutotile.Classify / ClassifyStrip, as TileVisualResolver dispatches them.
    Returns (col, row, cols, rows, sub_col, sub_row): with `span` > 1 an atlas cell covers
    span x span map cells and this cell draws one part of it."""
    if not strip:                                # legacy 4x4 sheet: only Layer 1 has a Peak
        up = 0
        while same(x, y - up - 1):
            up += 1
        down = 0
        while same(x, y + down + 1):
            down += 1
        layer = 0 if up == 0 else (3 if down == 0 else (1 if up == 1 else 2))
        left_air, right_air = not same(x - 1, y), not same(x + 1, y)
        pos = 3 if (left_air and right_air and layer == 0) else (1 if left_air and right_air else (0 if left_air else (2 if right_air else 1)))
        return pos, layer, 4, 4, 0, 0

    def run(dx, dy, cap):
        n = 0
        while n < cap and same(x + dx * (n + 1), y + dy * (n + 1)):
            n += 1
        return n
    s = max(1, span)
    up, down, left, right = run(0, -1, 2 * s), run(0, 1, s), run(-1, 0, s), run(1, 0, s)
    if up < s:
        layer, sub_row = 0, up
    elif down < s:
        layer, sub_row = 3, s - 1 - down
    elif up < 2 * s:
        layer, sub_row = 1, up - s
    else:
        layer, sub_row = 2, y % s
    left_air, right_air = left < s, right < s
    if left_air:                                 # Left, or Peak when the other side is open too
        pos, sub_col, column = (3 if right_air else 0), left, (x - left) // s
    elif right_air:
        pos, sub_col, column = 2, s - 1 - right, (x + right - (s - 1)) // s
    else:
        pos, sub_col, column = 1, x % s, x // s
    return (column % variants) * 4 + pos, layer, variants * 4, 4, sub_col, sub_row


def hex_rgba(h, a=255):
    h = (h or "#FF00FF").lstrip("#")
    return (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16), a)


# ------------------------------------------------------------------ objects (MapObjects.gdd §5)
# Mirrors ObjectPlacement (mirror, then turn, then move; children ride their parent's socket) and
# draws what MapObjectArt draws: a kind's sprite hung from its pivot, a greybox from its shapes.

OBJECTS = REPO / "Assets" / "Objects"
ROLE_COLOURS = {"solid": "#8C8577", "oneway": "#5DBB63", "soft": "#9CCB5A", "hazard": "#F08A24",
                "screen": "#9B6BD6", "trigger": "#E8C33A", "art": "#D8D2C4"}
_KINDS = None


def object_kinds():
    global _KINDS
    if _KINDS is None:
        _KINDS = {}
        for f in sorted(OBJECTS.rglob("*.object.json")):
            k = json.loads(f.read_text(encoding="utf-8"))
            _KINDS[k["id"]] = k
            for t in k.get("replaces") or []:
                _KINDS.setdefault("~" + t, k)
    return _KINDS


def kind_of(kid):
    ks = object_kinds()
    return ks.get(kid) or ks.get("~" + kid)


class Frame:
    def __init__(self, ox=0.0, oy=0.0, rot=0.0, flip=False):
        self.ox, self.oy, self.rot, self.flip = ox, oy, rot, flip

    def apply(self, x, y):
        if self.flip:
            x = -x
        r = math.radians(self.rot)
        c, s = math.cos(r), math.sin(r)
        return (x * c - y * s + self.ox, x * s + y * c + self.oy)

    def then(self, inner):
        ox, oy = self.apply(inner.ox, inner.oy)
        return Frame(ox, oy, self.rot + (-inner.rot if self.flip else inner.rot), self.flip != inner.flip)


def _socket_frame(kind, frame, socket):
    if not socket:
        return frame
    if "/" not in socket:
        for s in kind.get("sockets") or []:
            if s["name"] == socket:
                return frame.then(Frame(s["at"][0], s["at"][1]))
        return frame
    path, name = socket.rsplit("/", 1)
    level, f = kind.get("parts") or [], frame
    part = None
    for pname in path.split("/"):
        part = next((p for p in level if p["name"] == pname), None)
        if part is None:
            return frame
        f = f.then(_part_rest(part))
        level = part.get("parts") or []
    for s in part.get("sockets") or []:
        if s["name"] == name:
            return f.then(Frame(s["at"][0], s["at"][1]))
    return f


def _part_rest(part):
    m = part.get("motion") or {}
    rot = float(m.get("phaseDeg", 0)) if m.get("type") == "rotate" else 0.0
    return Frame(part["at"][0], part["at"][1], rot)


def object_frame(o, by_id, depth=0):
    own = Frame(float(o.get("X", 0)), float(o.get("Y", 0)), float(o.get("Rot", 0)), bool(o.get("FlipX")))
    parent = by_id.get(o.get("Parent")) if o.get("Parent") else None
    if parent is None or depth > 16:
        return own
    pkind = kind_of(parent["Kind"]) or {}
    return _socket_frame(pkind, object_frame(parent, by_id, depth + 1), o.get("Socket")).then(own)


_ALLOWED = {"x", "pi", "e", "sin", "cos", "abs", "sqrt", "pow", "min", "max"}


def _expr(expr):
    """The whitelisted y = f(x) of ColliderExpression, checked by name before it is evaluated."""
    import ast
    tree = ast.parse(expr.replace("^", "**"), mode="eval")
    for node in ast.walk(tree):
        if isinstance(node, ast.Name) and node.id not in _ALLOWED:
            raise ValueError(f"'{node.id}' is not allowed")
        if isinstance(node, (ast.Attribute, ast.Subscript, ast.Lambda)):
            raise ValueError("not allowed")
    code = compile(tree, "<collider>", "eval")
    env = {"__builtins__": {}, "pi": math.pi, "e": math.e, "sin": math.sin, "cos": math.cos, "abs": abs,
           "sqrt": math.sqrt, "pow": pow, "min": min, "max": max}
    return lambda x: eval(code, env, {"x": x})


def outline(c):
    """(points, closed) of an authored collider in its frame — near enough the sampled shape to draw."""
    shape = c.get("shape") or c.get("Shape")
    g = {k[0].lower() + k[1:]: v for k, v in c.items()}          # map files are PascalCase
    cx, cy = (g.get("center") or [0, 0])[:2]
    if shape in ("polygon", "polyline"):
        return [tuple(p) for p in g.get("points") or []], shape == "polygon"
    if shape == "rect":
        w, h = g["size"]
        a = math.radians(g.get("angle", 0))
        pts = [(-w / 2, -h / 2), (w / 2, -h / 2), (w / 2, h / 2), (-w / 2, h / 2)]
        return [(x * math.cos(a) - y * math.sin(a) + cx, x * math.sin(a) + y * math.cos(a) + cy) for x, y in pts], True
    if shape in ("circle", "ellipse", "capsule"):
        rx, ry = ((g["radius"], g["radius"]) if shape == "circle" else
                  (g["size"][0] / 2, g["size"][1] / 2) if shape == "ellipse" else (g["radius"], g["height"] / 2))
        return [(cx + rx * math.cos(2 * math.pi * i / 32), cy + ry * math.sin(2 * math.pi * i / 32)) for i in range(32)], True
    if shape == "arc":
        r, a0, a1 = g["radius"], g.get("startDeg", 0), g.get("endDeg", 0)
        n = max(2, int(abs(a1 - a0) / 6))
        rim = [(cx + r * math.cos(math.radians(a0 + (a1 - a0) * i / n)), cy + r * math.sin(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]
        if g.get("filled"):
            return rim + [(cx, cy)], True
        if g.get("thickness"):
            t = r - g["thickness"]
            inner = [(cx + t * math.cos(math.radians(a0 + (a1 - a0) * i / n)), cy + t * math.sin(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n, -1, -1)]
            return rim + inner, True
        return rim, False
    if shape == "bezier":
        p = [tuple(q) for q in g.get("points") or []]
        out = [p[0]] if p else []
        for i in range(0, len(p) - 3, 3):
            a, b, cc, d = p[i:i + 4]
            for k in range(1, 17):
                t = k / 16
                u = 1 - t
                out.append(tuple(a[j] * u ** 3 + b[j] * 3 * u * u * t + cc[j] * 3 * u * t * t + d[j] * t ** 3 for j in (0, 1)))
        return out, bool(g.get("closed"))
    if shape == "function":
        f = _expr(g["expr"])
        x0, x1 = g.get("x0", 0), g.get("x1", 0)
        pts = [(x0 + (x1 - x0) * i / 64, f(x0 + (x1 - x0) * i / 64)) for i in range(65)]
        if g.get("fillTo") is not None:
            return pts + [(x1, g["fillTo"]), (x0, g["fillTo"])], True
        return pts, False
    return [], False


def kind_colliders(o, kind):
    """(collider dict, role) of an object's root: the kind's, or a greybox instance's geometry."""
    cols = kind.get("colliders") or []
    if kind.get("greybox") and o.get("Geometry") and cols:
        g = dict(o["Geometry"])
        return [(g, cols[0]["role"], g.get("Tags") or cols[0].get("tags") or [])]
    return [(c, c.get("role"), c.get("tags") or []) for c in cols]


def draw_objects(layer, surf, paint, scale, off_x, off_y, colliders=False):
    objs = layer.get("Objects") or []
    if not objs:
        return
    by_id = {o["Id"]: o for o in objs}
    k = scale / 64.0                                              # preview px per world px
    over = Image.new("RGBA", surf.size, (0, 0, 0, 0))             # shapes blend over the art
    d = ImageDraw.Draw(over)
    ox, oy = off_x * scale, off_y * scale
    for o in objs:
        kind = kind_of(o["Kind"])
        if kind is None or kind.get("marker"):
            continue
        fr = object_frame(o, by_id)
        art = kind.get("art")
        if art and art.get("sprite"):
            _draw_sprite(surf, paint, art, fr, k, ox, oy)
            for part in kind.get("parts") or []:
                if part.get("art"):
                    _draw_sprite(surf, paint, part["art"], fr.then(_part_rest(part)), k, ox, oy)
        hidden = kind.get("greybox") and (o.get("Props") or {}).get("draw") == "none"   # a helper under art (MapObjectArt.IsHiddenHelper)
        shapes = kind_colliders(o, kind) if (not art and not hidden) or colliders else []
        for c, role, tags in shapes:
            pts, closed = outline(c)
            if len(pts) < 2:
                continue
            col = hex_rgba(ROLE_COLOURS.get(role, "#FFFFFF"))
            if role == "soft" and ("water" in tags or "lift" in tags):
                col = hex_rgba("#4FA3E0")
            xy = [(fr.apply(x, y)[0] * k + ox, fr.apply(x, y)[1] * k + oy) for x, y in pts]
            if closed and len(xy) >= 3:
                d.polygon(xy, fill=col[:3] + ((150 if not art else 70) if role != "art" else 0,), outline=col)
            else:
                d.line(xy, fill=col, width=max(2, round(6 * k)))
        if shapes and art:
            surf.alpha_composite(over)
            over = Image.new("RGBA", surf.size, (0, 0, 0, 0))
            d = ImageDraw.Draw(over)
    surf.alpha_composite(over)


def _draw_sprite(surf, paint, art, fr, k, ox, oy):
    """A sprite whose pivot sits at frame `fr`: an affine map from output pixels back to the sprite."""
    rel = art["sprite"][len("res://"):] if art["sprite"].startswith("res://") else art["sprite"]
    im = paint.image(rel)
    if im is None:
        return
    frames = max(1, int(art.get("frames") or 1))
    if frames > 1:
        im = im.crop((0, 0, im.width // frames, im.height))
    pvx, pvy = art.get("pivot") or [0, 0]
    corners = [fr.apply(x - pvx, y - pvy) for x, y in ((0, 0), (im.width, 0), (im.width, im.height), (0, im.height))]
    xs = [cx * k + ox for cx, _ in corners]
    ys = [cy * k + oy for _, cy in corners]
    bx, by = math.floor(min(xs)), math.floor(min(ys))
    bw, bh = math.ceil(max(xs)) - bx, math.ceil(max(ys)) - by
    if bw <= 0 or bh <= 0 or bx >= surf.width or by >= surf.height or bx + bw <= 0 or by + bh <= 0:
        return
    f = -1.0 if fr.flip else 1.0
    r = math.radians(-fr.rot)
    c, s = math.cos(r), math.sin(r)
    qx0, qy0 = bx - fr.ox * k - ox, by - fr.oy * k - oy
    a, b = f * c / k, -f * s / k
    d, e = s / k, c / k
    c0 = pvx + f * (c * qx0 - s * qy0) / k
    f0 = pvy + (s * qx0 + c * qy0) / k
    patch = im.transform((bw, bh), Image.AFFINE, (a, b, c0, d, e, f0), resample=Image.BILINEAR)
    comp(surf, patch, bx, by)


def render(doc, tiles, scale=24, markers=False, view=None, colliders=False):
    if int(doc.get("Version", 1)) < metre_grid.MAP_VERSION:
        doc = json.loads(json.dumps(doc))
        metre_grid.upgrade_map(doc, tiles, strict=False)
    layers = doc.get("Layers") or []
    bf = next((l for l in layers if l.get("Role") == "battlefield"), None)
    gw, gh = (bf["GridW"], bf["GridH"]) if bf else (128, 72)
    paint = Painter(scale)

    anchor = None
    if bf:
        for t in bf.get("Tiles", []):
            if t["DefId"] == "spawn.character":
                # The spawn marker point (TilePlacement.Marker): the middle of its footprint's
                # floor, 1 m up, moved by the marker's nudge.
                nx, ny = nudge(t, None)
                anchor = (t["X"] + nx + MARKER_CELLS / 2.0, t["Y"] + ny + MARKER_CELLS - 1.0)
                break
    anchor = anchor or (gw / 2.0, gh / 2.0)
    if view:
        cam = (min(max(view[0], VIEW_W / 2), max(VIEW_W / 2, gw - VIEW_W / 2)),
               min(max(view[1], VIEW_H / 2), max(VIEW_H / 2, gh - VIEW_H / 2)))
    else:
        cam = anchor
    canvas = Image.new("RGBA", (gw * scale, gh * scale), hex_rgba((doc.get("Canvas") or {}).get("Color", "#87CEEB")))

    for layer in layers:
        lt = layer.get("Tiles") or []
        if not lt and not layer.get("Objects"):
            continue
        px, py = layer.get("ParallaxX", 1.0), layer.get("ParallaxY", 1.0)
        off_x = (cam[0] - anchor[0]) * (1.0 - px)
        off_y = (cam[1] - anchor[1]) * (1.0 - py)
        loop = bool(layer.get("Loop")) and layer.get("GridW", 0) > 0
        loop_w = layer.get("GridW", 0)
        groups = {}
        for t in lt:
            info = tiles.get(t["DefId"])
            if info and info.get("group"):
                for dy in range(info["h"]):         # every footprint cell, as LayerOccupancy does
                    for dx in range(info["w"]):
                        groups[(t["X"] + dx, t["Y"] + dy)] = info["group"]
        lw, lh = layer.get("GridW", gw), layer.get("GridH", gh)

        def same_group(ax, ay, grp, span=1):
            """AutotileProbe.SameGroup: terrain continues one atlas cell (`span` map cells)
            past the left, right and bottom edges of the layer grid; above the top edge is
            open air."""
            if ay < 0 or ax < -span or ax > lw - 1 + span or ay > lh - 1 + span:
                return False
            return groups.get((min(max(ax, 0), lw - 1), min(ay, lh - 1))) == grp
        surf = Image.new("RGBA", canvas.size, (0, 0, 0, 0))

        def draw_at(t, info, cx, cy):
            x0, y0 = round(cx * scale), round(cy * scale)
            w, h = info["w"], info["h"]
            if x0 + w * scale <= 0 or y0 + h * scale <= 0 or x0 >= surf.width or y0 >= surf.height:
                return
            if info.get("group") and info.get("atlas"):
                grp, span = info["group"], info.get("span", 1)
                col, row, cols, rows, sub_col, sub_row = hill_cell(
                    lambda ax, ay: same_group(ax, ay, grp, span), t["X"], t["Y"],
                    info.get("variants", 1), info.get("strip", False), span)
                cell = paint.atlas_cell(info["atlas"], col, row, cols, rows, span, sub_col, sub_row)
                if cell is not None:
                    comp(surf, cell, x0, y0)
                    return
            if info.get("sprite"):
                if info.get("fill"):
                    im = paint.fill(info["sprite"], w, h)
                    if im is not None:
                        comp(surf, im, x0, y0)
                        return
                else:
                    fit = paint.prop(info["sprite"], w, h, bool(t.get("FlipX")))
                    if fit is not None:
                        im, dx, dy = fit
                        comp(surf, im, x0 + dx, y0 + dy)
                        return
            ImageDraw.Draw(surf).rectangle([x0, y0, x0 + w * scale - 1, y0 + h * scale - 1], fill=hex_rgba(info.get("color")))

        for t in lt:
            did = t["DefId"]
            if did in MARKERS or did.startswith("rule."):
                continue
            info = tiles.get(did)
            nx, ny = nudge(t, info)                 # before the unknown-id fallback: unknown stays on grid
            if info is None:
                info = dict(w=1, h=1, color="#FF00FF")
            tx, ty = t["X"] + nx, t["Y"] + ny       # footprint corner in cells: anchor + nudge
            if loop:
                first = int((-(off_x + tx + info["w"])) // loop_w) - 1
                last = int((gw - off_x - tx) // loop_w) + 1
                for k in range(first, last + 1):
                    draw_at(t, info, tx + off_x + k * loop_w, ty + off_y)
            else:
                draw_at(t, info, tx + off_x, ty + off_y)

        # A layer's objects draw after its tiles, in list order (MapObjects.gdd §5).
        draw_objects(layer, surf, paint, scale, off_x, off_y, colliders)

        tint = layer.get("Tint")
        opacity = float(layer.get("Opacity", 1.0))
        if tint or opacity < 1.0:
            r, g, b, _ = hex_rgba(tint or "#FFFFFF")
            bands = list(surf.split())
            for i, k in enumerate((r, g, b)):
                bands[i] = bands[i].point(lambda v, k=k: v * k // 255)
            bands[3] = bands[3].point(lambda v: int(v * opacity))
            surf = Image.merge("RGBA", bands)
        canvas.alpha_composite(surf)

    if markers and bf:
        d = ImageDraw.Draw(canvas)
        by_id = {o["Id"]: o for o in bf.get("Objects") or []}
        letters = {"spawn": ("#FFFFFF", "S"), "respawn": ("#9AD0FF", "R"), "nest": ("#FF7A6B", "N"),
                   "goal": ("#FFE15A", "G"), "perch": ("#FFB347", "P")}
        for o in bf.get("Objects") or []:
            kind = kind_of(o["Kind"]) or {}
            if not kind.get("marker"):
                continue
            pt = next((s["at"] for s in kind.get("sockets") or [] if s["name"] == "point"), [0, 0])
            px_, py_ = object_frame(o, by_id).apply(pt[0], pt[1])
            col, ch = letters.get(kind["marker"], ("#FFFFFF", "?"))
            r = max(4, scale // 2)
            cx, cy = px_ * scale / 64.0, py_ * scale / 64.0
            d.ellipse([cx - r, cy - r, cx + r, cy + r], outline=hex_rgba(col), width=2)
            d.text((cx - r * 0.35, cy - r * 0.6), ch, fill=hex_rgba(col))
        for t in bf.get("Tiles", []):
            if t["DefId"] in MARKERS:
                col, ch = MARKERS[t["DefId"]]
                nx, ny = nudge(t, None)
                x0, y0 = round((t["X"] + nx) * scale), round((t["Y"] + ny) * scale)
                box = scale * MARKER_CELLS
                d.rectangle([x0 + 2, y0 + 2, x0 + box - 3, y0 + box - 3], outline=hex_rgba(col), width=max(2, box // 16))
                d.text((x0 + box * 0.36, y0 + box * 0.28), ch, fill=hex_rgba(col))

    if view:
        x0 = round((cam[0] - VIEW_W / 2) * scale)
        y0 = round((cam[1] - VIEW_H / 2) * scale)
        canvas = canvas.crop((x0, y0, x0 + round(VIEW_W * scale), y0 + round(VIEW_H * scale)))
    return canvas


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("maps", nargs="*", help="map JSON files")
    ap.add_argument("--all", action="store_true", help="render every Maps/*.json")
    ap.add_argument("--scale", type=int, default=24, help="output px per 1 m map cell (game = 64)")
    ap.add_argument("--out", help="output PNG (single map)")
    ap.add_argument("--out-dir", help="output directory (default: alongside the map as <name>.preview.png in the cwd)")
    ap.add_argument("--markers", action="store_true", help="draw spawn / goal markers")
    ap.add_argument("--view", help="camera centre 'x,y' in cells: render one in-game screen with parallax")
    ap.add_argument("--colliders", action="store_true", help="draw every object's colliders over its art")
    args = ap.parse_args()

    paths = [Path(p) for p in args.maps]
    if args.all:
        paths += sorted((REPO / "Maps").glob("*.json"))
    if not paths:
        ap.error("give a map file or --all")
    tiles = load_tiles()
    view = tuple(float(v) for v in args.view.split(",")) if args.view else None
    for p in paths:
        doc = json.loads(Path(p).read_text(encoding="utf-8"))
        img = render(doc, tiles, args.scale, args.markers, view, args.colliders)
        if args.out and len(paths) == 1:
            out = Path(args.out)
        else:
            out = Path(args.out_dir or ".") / (Path(p).stem + ".preview.png")
        out.parent.mkdir(parents=True, exist_ok=True)
        img.convert("RGB").save(out)
        print(f"{p} -> {out} ({img.width}x{img.height})")


if __name__ == "__main__":
    main()
