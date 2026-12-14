#!/usr/bin/env python3
"""The Vanilla Kingdom's objects for the v0.14 map pool (`Docs/VanillaKingdomMaps.gdd` §4).

Every object is painted whole on a free sheet, image-to-image from an approved look-C concept
(the area's own: `VKC-VK-BEACH-A`, `-HILL-A`, ...; prompts in `vk_objects_prompts.json`), keyed,
cut, scaled to 64 px per metre and MEASURED: what can be stood on, what is solid, what is soft,
what moves and about which point. Output, per object:

    Assets/Objects/VanillaKingdom/<name>.png          the sprite (its pixels ARE its size)
    Assets/Objects/VanillaKingdom/<name>_<part>.png   a part that moves on its own (sails, a flame)
    Assets/Objects/VanillaKingdom/<name>.art.json     the sidecar the engine session turns into
                                                      a `.object.json` kind (MapObjects.gdd §3)

**The sidecar's frame** is the kind's own (MapObjects.gdd §3): every point is px from the
PIVOT — the middle of the base, where the thing stands — +x right, +y down. `pivotPx` says
where the pivot is in the sprite (origin: its top-left corner). A part has its own sprite and
pivot and is placed at `at` (the part's pivot, in the kind's frame).

**What code owns.** The model paints; code decides the size (each object is fitted to the
height or width the catalogue gives — the reach is what the jump budget checks — and says the
other measure it got), the base (the lowest paint is the base line), and every collider, read
off the alpha: a top profile for what is stood on, a heightfield polygon for what is solid, a
fitted ellipse for a crown. Where the catalogue asks for a reach the art does not have (the
lounger's crab-safe seat at 1.4 m), code stretches the part that carries it (the legs) and says
so in the sidecar's `notes`.

Usage:
    /opt/homebrew/bin/python3 Tools/realm_art/vk_objects.py [kit ...] [--sheet DIR]

kits: beach, hill. `--sheet DIR` writes `<kit>_objects.png` there: every object of the kit at one
scale beside a 2 m fighter, its colliders drawn on it (green one-way, blue solid, yellow soft,
red hazard, violet screen, white points and sockets).
"""
from __future__ import annotations

import json
import math
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path.insert(0, str(HERE))
sys.path.insert(0, str(ROOT / "Tools"))
import aikit as A  # noqa: E402
import art_originals  # noqa: E402
import vk_castle as VC  # noqa: E402

PPM = 64                                            # px per metre (Units.PixelsPerMeter)
OUT = ROOT / "Assets" / "Objects" / "VanillaKingdom"
RECIPE = HERE / "vk_objects_prompts.json"
MANIFEST = ROOT / "Docs" / "Art" / "Realms" / "VanillaKingdom" / "manifest.json"
PIPELINE = "Tools/realm_art/vk_objects.py"
FRAME = "px from the pivot (the middle of the base), +x right, +y down"


# --------------------------------------------------------------------------- sheets
_cache: dict = {}


def sheet(sheet_id: str, key: str = "green") -> np.ndarray:
    """An original as RGBA (float 0..1). GPT Image 2.5 sometimes returns a TRANSPARENT sheet
    (RGBA, alpha 0 behind the pieces — Tripo's page and the JPG previews show it as black with a
    halo, which is the colour left in the clear pixels): its own alpha is the matte. Otherwise the
    sheet is keyed: chroma green (free sheets) or strict magenta."""
    if (sheet_id, key) not in _cache:
        src = art_originals.find(sheet_id)
        if src is None:
            raise SystemExit(f"{sheet_id}: original not found (Tools/art_originals.py)")
        im = Image.open(src)
        a = np.asarray(im.getchannel("A")).astype(np.float32) / 255.0 if im.mode == "RGBA" else None
        if a is not None and (a == 0).mean() > 0.2:
            rgb = np.asarray(im.convert("RGB")).astype(np.float32) / 255.0
            # the pieces' paint is alpha ~0.98, the halo's colour sits in alpha 1/255
            _cache[(sheet_id, key)] = np.dstack([rgb, np.clip((a - 0.02) / 0.95, 0.0, 1.0)]).astype(np.float32)
        else:
            _cache[(sheet_id, key)] = (VC.green if key == "green" else VC.magenta_strict)(src.parent, sheet_id)
    return _cache[(sheet_id, key)]


def pieces(rgba: np.ndarray, min_px: int = 2500) -> list:
    """The separate things of a free sheet as (mask, box), in reading order: rows top to
    bottom (a row is the things whose middles lie within a fifth of the sheet's height of each
    other), left to right in a row."""
    found = VC.separate(rgba[..., 3], min_px=min_px)
    h = rgba.shape[0]
    found.sort(key=lambda t: (t[1][1] + t[1][3]) / 2)
    rows: list = []
    for item in found:
        cy = (item[1][1] + item[1][3]) / 2
        if rows and abs(cy - rows[-1][0]) < h / 5:
            rows[-1][1].append(item)
        else:
            rows.append([cy, [item]])
    return [it for _, row in rows for it in sorted(row, key=lambda t: t[1][0])]


def cut(rgba: np.ndarray, mask: np.ndarray, box) -> np.ndarray:
    """One piece alone, cropped tight to its paint."""
    x0, y0, x1, y1 = box
    out = rgba[y0:y1, x0:x1].copy()
    out[..., 3] *= mask[y0:y1, x0:x1]
    a = out[..., 3] > 0.02
    ys, xs = np.nonzero(a)
    return out[ys.min():ys.max() + 1, xs.min():xs.max() + 1]


def fit(img: np.ndarray, height_m: float | None = None, width_m: float | None = None) -> tuple[np.ndarray, float]:
    """Scale to a height (or a width) in metres at 64 px/m; returns the image and the scale."""
    h, w = img.shape[:2]
    s = (height_m * PPM / h) if height_m else (width_m * PPM / w)
    return A.resize(img, w * s, h * s), s


def clean(img: np.ndarray) -> np.ndarray:
    """Alpha below 3 % is nothing; then trim to the paint again (resampling grows a soft rim)."""
    img = img.copy()
    img[..., 3] = np.where(img[..., 3] < 0.03, 0.0, img[..., 3])
    ys, xs = np.nonzero(img[..., 3] > 0)
    return img[ys.min():ys.max() + 1, xs.min():xs.max() + 1]


# --------------------------------------------------------------------------- measuring
def solid_mask(img: np.ndarray, thr: float = 0.5) -> np.ndarray:
    return img[..., 3] > thr


def top_profile(img: np.ndarray, x0: int = 0, x1: int | None = None, thr: float = 0.5) -> np.ndarray:
    """For each column in [x0, x1) the first row whose alpha passes `thr` (-1 where none)."""
    m = solid_mask(img, thr)[:, x0:x1]
    has = m.any(axis=0)
    first = np.argmax(m, axis=0)
    return np.where(has, first, -1)


def row_widths(img: np.ndarray, thr: float = 0.5) -> np.ndarray:
    """Opaque px per row."""
    return solid_mask(img, thr).sum(axis=1)


def foot(img: np.ndarray, rows: int = 4) -> tuple[float, float]:
    """The pivot: the middle of the paint in the bottom rows, on the bottom edge."""
    m = solid_mask(img, 0.3)[-rows:]
    xs = np.nonzero(m.any(axis=0))[0]
    return float((xs.min() + xs.max() + 1) / 2), float(img.shape[0])


def simplify(points, tol: float = 1.5) -> list:
    """Douglas-Peucker on an open chain."""
    pts = np.asarray(points, float)
    if len(pts) < 3:
        return pts.tolist()
    a, b = pts[0], pts[-1]
    d = b - a
    n = math.hypot(*d) or 1.0
    dist = np.abs(d[0] * (pts[:, 1] - a[1]) - d[1] * (pts[:, 0] - a[0])) / n
    i = int(np.argmax(dist))
    if dist[i] <= tol:
        return [pts[0].tolist(), pts[-1].tolist()]
    return simplify(pts[:i + 1], tol)[:-1] + simplify(pts[i:], tol)


def profile_line(img: np.ndarray, x0: int, x1: int, tol: float = 1.5, thr: float = 0.5) -> list:
    """The top edge over [x0, x1) as a simplified polyline in sprite px."""
    prof = top_profile(img, x0, x1, thr)
    pts = [(x0 + i + 0.5, float(y)) for i, y in enumerate(prof) if y >= 0]
    return simplify(pts, tol)


def running_median(v: np.ndarray, k: int) -> np.ndarray:
    pad = np.pad(v.astype(float), k // 2, mode="edge")
    return np.median(np.lib.stride_tricks.sliding_window_view(pad, k), axis=1)[:len(v)]


def heightfield(img: np.ndarray, tol: float = 2.0, thr: float = 0.5, smooth: int = 0) -> list:
    """A solid that stands on the ground, as a polygon: its top edge, closed along the base.
    `smooth` (px, odd) takes a running median of the top first — grass blades are not rock."""
    h, w = img.shape[:2]
    prof = top_profile(img, 0, w, thr)
    xs = np.nonzero(prof >= 0)[0]
    ys = prof[xs].astype(float)
    if smooth:
        ys = running_median(ys, smooth)
    top = simplify([(float(x) + 0.5, float(y)) for x, y in zip(xs, ys)], tol)
    return [[float(xs[0]), float(h)]] + top + [[float(xs[-1] + 1), float(h)]]


def ellipse_of(mask: np.ndarray) -> list:
    """Centre and radii (px) of the box of a mask: [cx, cy, rx, ry]."""
    ys, xs = np.nonzero(mask)
    return [float((xs.min() + xs.max() + 1) / 2), float((ys.min() + ys.max() + 1) / 2),
            float((xs.max() + 1 - xs.min()) / 2), float((ys.max() + 1 - ys.min()) / 2)]


def rel(points, pivot) -> list:
    """Sprite px -> the kind's frame (px from the pivot), rounded to a tenth."""
    px, py = pivot
    return [[round(x - px, 1), round(y - py, 1)] for x, y in points]


def stretch_rows(img: np.ndarray, y0: int, factor: float) -> np.ndarray:
    """Stretch the rows from y0 to the bottom by `factor` (legs, stilts): nothing above moves."""
    top, band = img[:y0], img[y0:]
    band = A.resize(band, band.shape[1], band.shape[0] * factor)
    return np.concatenate([top, band], axis=0)


def odd(n: float) -> int:
    n = max(3, int(round(n)))
    return n if n % 2 else n + 1


def roof_and_chimneys(img: np.ndarray, x0: int, x1: int, rise_m: float = 0.25, window_m: float = 1.1, tol: float = 2.5):
    """A roof's top edge over [x0, x1) as a polyline, with anything narrow standing on it (a
    chimney, a dovecote) lifted out as its own solid: where the top is higher than a running
    median of it by more than `rise_m`, the roof is the median and the bump is a box."""
    prof = top_profile(img, x0, x1).astype(float)
    good = prof >= 0
    prof[~good] = np.interp(np.nonzero(~good)[0], np.nonzero(good)[0], prof[good]) if (~good).any() else prof[~good]
    base = running_median(prof, odd(window_m * PPM))
    bump = prof < base - rise_m * PPM
    roof = [(x0 + i + 0.5, float(base[i] if bump[i] else prof[i])) for i in range(len(prof))]
    solids = []
    i = 0
    while i < len(bump):
        if bump[i]:
            j = i
            while j < len(bump) and bump[j]:
                j += 1
            top = float(prof[i:j].min())
            solids.append([(x0 + i, float(base[i])), (x0 + i, top), (x0 + j, top), (x0 + j, float(base[j - 1]))])
            i = j
        else:
            i += 1
    return simplify(roof, tol), solids


def flat_top(img: np.ndarray, x0: int, x1: int, q: float = 50) -> float:
    """The level of a flat top over [x0, x1): a percentile of the top profile there."""
    prof = top_profile(img, x0, x1)
    return float(np.percentile(prof[prof >= 0], q))


def crown_of(img: np.ndarray, x0: int, x1: int, min_w_m: float = 1.2) -> list:
    """A tree's crown in [x0, x1) as an ellipse: the rows whose paint there is wider than
    `min_w_m`, from the top down to where the trunk takes over."""
    m = solid_mask(img)[:, x0:x1]
    widths = m.sum(axis=1)
    y1 = int(np.argmax(widths))                 # from the widest row down to where the trunk takes over
    while y1 + 1 < len(widths) and widths[y1 + 1] > min_w_m * PPM:
        y1 += 1
    y1 += 1
    mm = np.zeros_like(solid_mask(img))
    mm[:y1, x0:x1] = m[:y1]
    return ellipse_of(mm)


# --------------------------------------------------------------------------- writing
def recipe_sheet(sheet_id: str) -> dict:
    data = json.loads(RECIPE.read_text(encoding="utf-8"))
    s = data["sheets"][sheet_id]
    return dict(s, prompt=s["prompt"].format(**data["blocks"]))


def provenance(sheet_id: str, box, scale: float, piece: int) -> dict:
    s = recipe_sheet(sheet_id)
    row = next((r for r in json.loads(MANIFEST.read_text(encoding="utf-8"))["images"] if r.get("id") == sheet_id), {})
    return {"sheet": sheet_id, "piece": piece, "boxInSheet": [int(v) for v in box], "scale": round(scale, 4),
            "input": s.get("input", ""), "model": "GPT Image 2.5 (Tripo Studio web)",
            "time": row.get("generated", ""), "credits": 20, "prompt": s["prompt"],
            "source": row.get("source", ""), "pipeline": PIPELINE}


def save_png(img: np.ndarray, path: Path) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    Image.fromarray((np.clip(img, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(path, optimize=True)


class Obj:
    """One object being written: its sprite, pivot, colliders, parts, sockets, notes."""

    def __init__(self, kit: str, name: str, kind: str, img: np.ndarray, prov: dict, pivot=None, category: str = "prop"):
        self.kit, self.name, self.kind, self.img, self.prov, self.category = kit, name, kind, img, prov, category
        self.pivot = pivot or foot(img)
        self.colliders, self.parts, self.sockets, self.notes = [], [], {}, []
        self.motion = None

    def m(self, px: float) -> float:
        return round(px / PPM, 2)

    def line(self, role: str, pts, tags, **extra):
        self.colliders.append(dict({"role": role, "geometry": "polyline", "points": rel(pts, self.pivot), "tags": tags}, **extra))

    def poly(self, role: str, pts, tags, **extra):
        self.colliders.append(dict({"role": role, "geometry": "polygon", "points": rel(pts, self.pivot), "tags": tags}, **extra))

    def ellipse(self, role: str, e, tags, **extra):
        (cx, cy), = rel([(e[0], e[1])], self.pivot)
        self.colliders.append(dict({"role": role, "geometry": "ellipse", "centre": [cx, cy],
                                    "radii": [round(e[2], 1), round(e[3], 1)], "tags": tags}, **extra))

    def height_of(self, y_sprite: float) -> float:
        """Metres above the base of a sprite row."""
        return round((self.pivot[1] - y_sprite) / PPM, 2)

    def write(self) -> dict:
        save_png(self.img, OUT / f"{self.name}.png")
        h, w = self.img.shape[:2]
        data = {"kind": self.kind, "category": self.category, "sprite": f"{self.name}.png",
                "sizePx": [w, h], "sizeM": [self.m(w), self.m(h)],
                "pivotPx": [round(self.pivot[0], 1), round(self.pivot[1], 1)], "frame": FRAME,
                "colliders": self.colliders, "parts": [], "sockets": self.sockets, "notes": self.notes,
                **({"motion": self.motion} if self.motion else {}),
                "provenance": self.prov}
        for p in self.parts:
            save_png(p["img"], OUT / p["sprite"])
            ph, pw = p["img"].shape[:2]
            data["parts"].append({k: v for k, v in p.items() if k != "img"} | {"sizePx": [pw, ph], "sizeM": [self.m(pw), self.m(ph)]})
        (OUT / f"{self.name}.art.json").write_text(json.dumps(data, indent=1, ensure_ascii=False) + "\n", encoding="utf-8")
        return data


# --------------------------------------------------------------------------- rules: one object = a fit + measuring rules
# Fractions are of the fitted sprite: x from its left edge, y from its TOP edge (0..1).
RAIL = None


def _rows_where(img: np.ndarray, pred) -> np.ndarray:
    rgb, a = img[..., :3], img[..., 3] > 0.5
    return (pred(rgb) & a).sum(axis=1)


def railing(rgb: np.ndarray) -> np.ndarray:
    """Wood or iron: a railing, a balcony's boards, a beam — browner or darker than plaster."""
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    v = rgb.max(axis=2)
    wood = (r > g) & (g > b) & (r - b > 0.16) & (v < 0.72)
    iron = v < 0.30
    return wood | iron


def first_wide_row(img: np.ndarray, frac: float = 0.8, y0: int = 0, y1: int | None = None) -> int:
    w = row_widths(img)
    seg = w[y0:y1]
    return y0 + int(np.argmax(seg >= frac * seg.max()))


def fit_spec(crop: np.ndarray, spec):
    kind = spec[0]
    if kind == "h":
        return fit(crop, height_m=spec[1])
    if kind == "w":
        return fit(crop, width_m=spec[1])
    if kind == "widetop":                      # this wide row (a roof terrace's parapet) lands spec[2] m up
        y = first_wide_row(crop, spec[1])
        s = spec[2] * PPM / (crop.shape[0] - y)
        return A.resize(crop, crop.shape[1] * s, crop.shape[0] * s), s
    raise ValueError(spec)


def band_top(img: np.ndarray, y0f: float, y1f: float, frac: float = 0.9, which: str = "last") -> tuple[int, int, int]:
    """In the rows y0f..y1f, the bands of rows whose width is at least `frac` of the widest row
    there; returns the top row of the first or last band and that row's x extent."""
    h = img.shape[0]
    y0, y1 = int(y0f * h), max(int(y0f * h) + 2, int(y1f * h))
    w = row_widths(img)[y0:y1]
    wide = np.nonzero(w >= frac * w.max())[0]
    groups = np.split(wide, np.nonzero(np.diff(wide) > 1)[0] + 1)
    g = groups[-1] if which == "last" else groups[0]
    y = y0 + int(g[0])
    xs = np.nonzero(solid_mask(img)[min(h - 1, y + 2)])[0]
    return y, int(xs.min()), int(xs.max()) + 1


def apply_rule(o: "Obj", r) -> None:
    img, (w, h) = o.img, (o.img.shape[1], o.img.shape[0])
    X = lambda f: int(round(f * w))            # noqa: E731
    Y = lambda f: int(round(f * h))            # noqa: E731
    op = r[0]
    if op == "roof":                           # a roof: real slopes; chimneys and turrets solid
        _, tag, rise, win = (list(r) + [None, None])[:4] if len(r) < 4 else r
        widths = row_widths(img)
        eave = int(np.argmax(widths[: int(h * 0.6)]))
        prof = top_profile(img)
        cols = [x for x in range(w) if 0 <= prof[x] <= eave + 2]
        roof, bumps = roof_and_chimneys(img, cols[0], cols[-1] + 1, rise_m=rise or 0.35, window_m=win or 2.2)
        o.line("oneway", roof, [tag], heightM=o.height_of(min(y for _, y in roof)))
        for b in bumps:
            o.poly("solid", b, ["chimney"])
    elif op == "widetop":                      # a flat roof or terrace: the first row as wide as the house
        _, tag, frac = r
        y = first_wide_row(img, frac)
        xs = np.nonzero(solid_mask(img)[min(h - 1, y + 2)])[0]
        o.line("oneway", [(xs.min(), y), (xs.max() + 1, y)], [tag], heightM=o.height_of(y))
    elif op == "top":                          # the top edge over x0f..x1f as a polyline
        _, tag, x0f, x1f = r[:4]
        extra = r[4] if len(r) > 4 else {}
        smooth = extra.pop("smooth", 0) if extra else 0
        xa, xb = X(x0f), X(x1f)
        prof = top_profile(img, xa, xb).astype(float)
        if smooth:
            prof = running_median(prof, odd(smooth * PPM))
        pts = simplify([(xa + i + 0.5, y) for i, y in enumerate(prof) if y >= 0], 2.5)
        o.line(extra.pop("role", "oneway") if extra else "oneway", pts, [tag] if isinstance(tag, str) else tag,
               heightM=o.height_of(min(y for _, y in pts)), **(extra or {}))
    elif op == "band":                         # a floor: the top of a solid band of rows (deck, ring, counter)
        _, tag, y0f, y1f = r[:4]
        frac = r[4] if len(r) > 4 else 0.9
        which = r[5] if len(r) > 5 else "last"
        y, xa, xb = band_top(img, y0f, y1f, frac, which)
        o.line("oneway", [(xa, y), (xb, y)], [tag], heightM=o.height_of(y))
    elif op == "rail":                         # a balcony seen from the front: its railing band's foot
        _, tag, y0f, y1f = r[:4]
        x0f, x1f = (r[4] if len(r) > 4 else (0.0, 1.0))
        y0, y1 = Y(y0f), Y(y1f)
        cnt = _rows_where(img[:, X(x0f):X(x1f)], railing)[y0:y1].astype(float)
        cnt = np.convolve(cnt, np.ones(5) / 5, mode="same")
        peak = int(np.argmax(cnt))
        yb = peak
        while yb + 1 < len(cnt) and cnt[yb + 1] > 0.45 * cnt[peak]:
            yb += 1
        y = y0 + yb + 1
        cols = np.nonzero(railing(img[max(0, y - 6):y, X(x0f):X(x1f), :3]).any(axis=0) & solid_mask(img)[max(0, y - 6):y, X(x0f):X(x1f)].any(axis=0))[0]
        xa, xb = X(x0f) + int(cols.min()), X(x0f) + int(cols.max()) + 1
        o.line("oneway", [(xa, y), (xb, y)], [tag], heightM=o.height_of(y))
        o.notes.append(f"{tag}: found by its railing's colour at {o.height_of(y)} m; check it in the collider studio")
    elif op == "solid":                        # a heightfield solid (optionally only the rows below y0f)
        _, tag = r[:2]
        y0f = r[2] if len(r) > 2 else 0.0
        smooth = r[3] if len(r) > 3 else 0
        sub = img.copy()
        sub[: Y(y0f), :, 3] = 0
        if r[4:] and r[4]:
            sub[:, : X(r[4][0]), 3] = 0
            sub[:, X(r[4][1]):, 3] = 0
        o.poly("solid", heightfield(sub, tol=2.5, smooth=odd(smooth * PPM) if smooth else 0), [tag])
    elif op == "crown":                        # a soft crown (ellipse) over x0f..x1f, above y1f
        _, tags, x0f, x1f = r[:4]
        minw = r[4] if len(r) > 4 else 1.2
        lim = r[5] if len(r) > 5 else None
        sub = img
        if lim is not None:
            y1 = first_wide_row(img, 0.85) if lim == "widetop" else Y(lim)
            sub = img.copy()
            sub[y1:, :, 3] = 0
        e = crown_of(sub, X(x0f), X(x1f), min_w_m=minw)
        o.ellipse("soft", e, tags, heightM=[o.height_of(e[1] + e[3]), o.height_of(e[1] - e[3])])
    elif op in ("soft_rect", "screen_rect", "hazard_rect", "solid_rect", "trigger_rect"):
        _, tag, x0f, y0f, x1f, y1f = r[:6]
        role = op.split("_")[0]
        extra = r[6] if len(r) > 6 else {}
        o.poly(role, [(X(x0f), Y(y0f)), (X(x1f), Y(y0f)), (X(x1f), Y(y1f)), (X(x0f), Y(y1f))], [tag] if isinstance(tag, str) else tag, **extra)
    elif op == "columns":                      # the shafts between y0f and y1f, found as opaque runs: screens
        _, tag, y0f, y1f = r[:4]
        mid = solid_mask(img)[Y((y0f + y1f) / 2)]
        runs, x = [], 0
        while x < w:
            if mid[x]:
                x2 = x
                while x2 < w and mid[x2]:
                    x2 += 1
                if x2 - x >= 0.15 * PPM:
                    runs.append((x, x2))
                x = x2
            else:
                x += 1
        for xa, xb in runs:
            o.poly("screen", [(xa, Y(y0f)), (xb, Y(y0f)), (xb, Y(y1f)), (xa, Y(y1f))], [tag])
    elif op == "dome":                         # a round top: solid, its sides slide
        _, x0f, x1f = r[:3]
        o.line("solid", profile_line(img, X(x0f), X(x1f), tol=2.0), ["dome", "round"])
    elif op == "deck":                         # a solid deck: the top edge and the same edge depth_m lower
        _, tag, depth = r[:3]
        top = profile_line(img, 0, w, tol=2.0)
        o.poly("solid", top + [(x, y + depth * PPM) for x, y in reversed(top)], [tag])
    elif op == "top_off":                      # a top edge moved down by dy_m (a stair's treads under its balustrade)
        _, tag, x0f, x1f, dy = r[:5]
        pts = [(x, y + dy * PPM) for x, y in profile_line(img, X(x0f), X(x1f), tol=3.0)]
        o.line("oneway", pts, [tag], heightM=o.height_of(min(y for _, y in pts)))
        o.notes.append(f"{tag}: the top edge moved {dy} m down; check it in the collider studio")
    elif op == "socket":
        _, name, xf, yf = r
        o.sockets[name] = rel([(X(xf), Y(yf))], o.pivot)[0]
    elif op == "motion":
        o.motion = r[1]
    elif op == "note":
        o.notes.append(r[1])
    else:
        raise ValueError(op)


def run_sheet(kit: str, sid: str, specs: list, order: str = "reading", min_px: int = 2500) -> list:
    """Cut every piece of a sheet by its spec: (name, kind, category, fit, rules)."""
    rgba = sheet(sid)
    pcs = pieces(rgba, min_px=min_px)
    if order == "x":
        pcs = sorted(pcs, key=lambda t: t[1][0])
    if len(pcs) < len(specs):
        raise SystemExit(f"{sid}: {len(pcs)} pieces for {len(specs)} specs")
    out = []
    for i, sp in enumerate(specs):
        if sp is None:
            continue
        name, kind, cat, fspec, rules = sp
        img, s = fit_spec(cut(rgba, *pcs[i]), fspec)
        o = Obj(kit, name, kind, clean(img), provenance(sid, pcs[i][1], s, i), category=cat)
        for r in rules:
            apply_rule(o, r)
        out.append(o)
    return out


def part_from(o: "Obj", sid: str, index: int, name: str, fspec, at_frac, motion: dict, colliders=None, pivot="foot") -> dict:
    """Another piece of a sheet made a part of `o`, its pivot placed at `at_frac` of o's sprite."""
    rgba = sheet(sid)
    pcs = pieces(rgba)
    img, s = fit_spec(cut(rgba, *pcs[index]), fspec)
    img = clean(img)
    pv = foot(img) if pivot == "foot" else (img.shape[1] / 2, 0.0) if pivot == "top" else (img.shape[1] / 2, img.shape[0] / 2)
    at = rel([(at_frac[0] * o.img.shape[1], at_frac[1] * o.img.shape[0])], o.pivot)[0]
    part = {"name": name, "sprite": f"{o.name}_{name}.png", "img": img, "pivotPx": [round(pv[0], 1), round(pv[1], 1)],
            "at": at, "motion": motion, "provenance": provenance(sid, pcs[index][1], s, index)}
    if colliders:
        part["colliders"] = colliders(img, pv)
    o.parts.append(part)
    return part


# --------------------------------------------------------------------------- the beach (S1)
def beach() -> list:
    out = []
    # --- PROPS: lounger, umbrella, bench (top row); campfire logs, flame, sandcastle, big sandcastle
    sid = "VKC-VK-BEACH-PROPS"
    rgba = sheet(sid)
    pcs = pieces(rgba)
    assert len(pcs) == 7, f"{sid}: {len(pcs)} pieces"
    get = lambda i: cut(rgba, *pcs[i])  # noqa: E731

    # lounger: 3.5 m long; the seat (crab-safe) must be 1.4 m up: the legs are stretched to it
    img, s = fit(get(0), width_m=3.5)
    img = clean(img)
    w = img.shape[1]
    widths = row_widths(img)
    frame_rows = np.nonzero(widths > 0.55 * w)[0]
    seat_bottom = int(frame_rows.max()) + 1              # under it only the legs
    prof = top_profile(img)
    right = prof[int(w * 0.45):int(w * 0.95)]
    seat_top = int(np.median(right[right >= 0]))
    h0 = img.shape[0]
    factor = max(1.0, (1.4 * PPM - (seat_bottom - seat_top)) / (h0 - seat_bottom))
    img = clean(stretch_rows(img, seat_bottom, factor))
    o = Obj("beach", "sun_lounger", "vk.sun_lounger", img, provenance(sid, pcs[0][1], s, 0))
    prof = top_profile(o.img)
    seat_y = float(np.median(prof[int(w * 0.45):int(w * 0.95)]))
    seat = [x for x in range(w) if prof[x] >= 0 and abs(prof[x] - seat_y) <= 4]
    xa, xb = seat[0], seat[-1] + 1
    o.line("oneway", [(xa, seat_y), (xb, seat_y)], ["crabSafe", "seat"], heightM=o.height_of(seat_y))
    back = [x for x in range(0, xa) if prof[x] >= 0]
    if back:
        o.line("oneway", profile_line(o.img, back[0], xa, tol=2.0), ["backrest"])
    o.sockets["goal"] = rel([((xa + xb) / 2, seat_y)], o.pivot)[0]
    o.notes.append(f"legs stretched x{factor:.2f} so the seat lies {o.height_of(seat_y)} m up (the catalogue's crab-safe 1.4 m)")
    out.append(o)

    # umbrella: canopy top at 3.2 m; the canopy is a one-way dome
    img, s = fit(get(1), height_m=3.2)
    o = Obj("beach", "beach_umbrella", "vk.beach_umbrella", clean(img), provenance(sid, pcs[1][1], s, 1))
    widths = row_widths(o.img)
    w = o.img.shape[1]
    canopy_rows = np.nonzero(widths > 0.3 * w)[0]
    rim = int(canopy_rows.max())
    o.line("oneway", profile_line(o.img, 0, w, tol=2.0), ["canopy", "awning"], heightM=o.height_of(top_profile(o.img).clip(0).min()))
    o.notes.append(f"canopy from {o.height_of(rim)} m (rim) to {o.height_of(top_profile(o.img)[top_profile(o.img) >= 0].min())} m (top); its outer slopes are steeper than 45 deg and slide")
    out.append(o)

    # log bench: 2 m long, a one-way top
    img, s = fit(get(2), width_m=2.0)
    o = Obj("beach", "log_bench", "vk.log_bench", clean(img), provenance(sid, pcs[2][1], s, 2))
    w = o.img.shape[1]
    o.line("oneway", profile_line(o.img, int(w * 0.03), int(w * 0.97), tol=1.5), ["seat"])
    out.append(o)

    # campfire: logs and stones 2.5 m wide + the flame as a part (it flickers)
    img, s = fit(get(3), width_m=2.5)
    o = Obj("beach", "campfire", "vk.campfire", clean(img), provenance(sid, pcs[3][1], s, 3), category="hazard")
    flame, fs = fit(get(4), height_m=1.3)
    flame = clean(flame)
    fpx, fpy = foot(flame, rows=6)
    logs_top = float(top_profile(o.img)[o.img.shape[1] // 2])
    at = rel([(o.pivot[0], logs_top + 0.25 * (o.pivot[1] - logs_top))], o.pivot)[0]
    o.parts.append({"name": "flame", "sprite": "campfire_flame.png", "img": flame, "pivotPx": [round(fpx, 1), round(fpy, 1)],
                    "at": at, "motion": {"type": "flicker", "note": "scale y 0.9-1.1 and sway +-3 deg, ~0.6 s, out of step per copy"},
                    "provenance": provenance(sid, pcs[4][1], fs, 4)})
    w, h = o.img.shape[1], o.img.shape[0]
    top_y = at[1] - flame.shape[0] + o.pivot[1]
    o.poly("hazard", [(w * 0.15, h), (w * 0.15, top_y), (w * 0.85, top_y), (w * 0.85, h)], ["fire"], scene="FireHazard")
    o.notes.append("the hazard box covers the logs and the flame part; the flame part's pivot sits a quarter of the way down into the logs")
    out.append(o)

    # sandcastles: 1.6 m tall, solid, standable; destroy targets
    for i, name, kind in ((5, "sandcastle", "vk.sandcastle"), (6, "sandcastle_big", "vk.sandcastle")):
        img, s = fit(get(i), height_m=1.6)
        o = Obj("beach", name, kind, clean(img), provenance(sid, pcs[i][1], s, i), category="structure")
        o.poly("solid", heightfield(o.img, tol=2.5), ["sandcastle"])
        o.sockets["destroy"] = [0.0, round(-o.img.shape[0] * 0.5, 1)]
        out.append(o)
    return out


def beach_tower() -> list:
    """The lifeguard tower: roof ridge at 9.5 m; the deck is measured where its floor is."""
    out = []
    sid = "VKC-VK-BEACH-TOWER-B"
    rgba = sheet(sid)
    pcs = pieces(rgba)
    big = max(range(len(pcs)), key=lambda i: (pcs[i][1][2] - pcs[i][1][0]) * (pcs[i][1][3] - pcs[i][1][1]))
    img, s = fit(cut(rgba, *pcs[big]), height_m=9.5)
    img = clean(img)
    # the deck floor is the lowest full-width band of the railing (the rails above have gaps);
    # the stilts under it are stretched so the floor lies 6 m up, as the map has it
    h = img.shape[0]
    widths = row_widths(img)
    region = np.arange(int(h * 0.25), int(h * 0.75))
    wmax = widths[region].max()
    wide = region[widths[region] >= 0.9 * wmax]
    floor_bottom = int(wide.max())
    floor_top = floor_bottom
    while widths[floor_top - 1] >= 0.9 * wmax:
        floor_top -= 1
    factor = max(1.0, (6.0 * PPM - (floor_bottom + 1 - floor_top)) / (h - floor_bottom - 1))
    img = clean(stretch_rows(img, floor_bottom + 1, factor))
    o = Obj("beach", "lifeguard_tower", "vk.lifeguard_tower", img, provenance(sid, pcs[big][1], s, big), category="structure")
    w, h = o.img.shape[1], o.img.shape[0]
    deck_y = floor_top
    xs = np.nonzero(solid_mask(o.img)[deck_y + 2])[0]
    o.line("oneway", [(xs.min(), deck_y), (xs.max() + 1, deck_y)], ["deck"], heightM=o.height_of(deck_y))
    prof = top_profile(o.img)
    roof_x = [x for x in range(w) if 0 <= prof[x] < deck_y * 0.55]
    o.line("oneway", profile_line(o.img, roof_x[0], roof_x[-1] + 1, tol=2.0), ["rooftop"], heightM=o.height_of(prof[prof >= 0].min()))
    o.notes.append(f"stilts stretched x{factor:.2f} so the deck floor lies {o.height_of(deck_y)} m up; the roof's ridge is "
                   f"{o.height_of(prof[prof >= 0].min())} m up (above the tsunami's safe line, h 9)")
    o.sockets["protect"] = rel([((xs.min() + xs.max()) / 2, deck_y)], o.pivot)[0]
    o.sockets["goal"] = rel([(float(np.argmin(np.where(prof >= 0, prof, 1 << 20))), float(prof[prof >= 0].min()))], o.pivot)[0]
    out.append(o)
    return out


def beach_shore() -> list:
    """Shore rocks (3 m), the breakwater (6.5 m), a foreground grass clump (1.4 m)."""
    out = []
    sid = "VKC-VK-BEACH-ROCKS"
    rgba = sheet(sid)
    pcs = pieces(rgba)
    pcs = sorted(pcs, key=lambda t: t[1][0])[:3]
    for i, (name, kind, hm, cat) in enumerate((("rocks_shore", "vk.rocks_shore", 3.0, "structure"),
                                                ("breakwater", "vk.breakwater", 6.5, "structure"),
                                                ("beach_grass", "vk.beach_grass", 1.4, "decoration"))):
        img, s = fit(cut(rgba, *pcs[i]), height_m=hm)
        o = Obj("beach", name, kind, clean(img), provenance(sid, pcs[i][1], s, i), category=cat)
        if cat == "structure":
            o.poly("solid", heightfield(o.img, tol=3.0, smooth=41), ["rock"])
        out.append(o)
    return out


def beach_palms() -> list:
    """Palms: 10 m; the crown is a soft volume (rows where the paint is wider than 1.3 m)."""
    out = []
    for sid, suffix in (("VKC-VK-BEACH-PALMS-B", ""), ("VKC-VK-BEACH-PALMS", "_b")):
        out += _palms(sid, suffix)
    return out


def _palms(sid: str, suffix: str) -> list:
    out = []
    rgba = sheet(sid)
    pcs = sorted(pieces(rgba), key=lambda t: t[1][0])[:3]
    for i, name in enumerate(n + suffix for n in ("palm_coconut", "palm_coconut_lean_l", "palm_coconut_lean_r")):
        img, s = fit(cut(rgba, *pcs[i]), height_m=10.0)
        o = Obj("beach", name, "vk.palm_coconut", clean(img), provenance(sid, pcs[i][1], s, i), category="plant")
        o.pivot = foot(o.img, rows=6)
        widths = row_widths(o.img)
        crown_rows = np.nonzero(widths > 1.3 * PPM)[0]
        y1 = int(crown_rows.max()) + 1
        mask = solid_mask(o.img).copy()
        mask[y1:] = False
        o.ellipse("soft", ellipse_of(mask), ["crown"], heightM=[o.height_of(y1), o.height_of(0)])
        o.sockets["goal"] = rel([(ellipse_of(mask)[0], 0.0)], o.pivot)[0]
        out.append(o)
    return out


def beach_clouds() -> list:
    """Clouds: S 4 m, M 5 m, L 6 m wide; a one-way top that holds a body 1.5 s; they drift."""
    out = []
    sid = "VKC-VK-BEACH-CLOUDS-B"
    rgba = sheet(sid)
    pcs = pieces(rgba)
    names = ("cloud_s", "cloud_s_b", "cloud_m", "cloud_m_b", "cloud_l", "cloud_l_b")
    for i, name in enumerate(names[:len(pcs)]):
        wm = {"s": 4.0, "m": 5.0, "l": 6.0}[name.split("_")[1]]
        img, s = fit(cut(rgba, *pcs[i]), width_m=wm)
        o = Obj("beach", name, "vk.cloud", clean(img), provenance(sid, pcs[i][1], s, i), category="platform")
        w = o.img.shape[1]
        xa, xb = int(w * 0.12), int(w * 0.88)
        prof = top_profile(o.img, xa, xb).astype(float)
        k = 33                                              # half a metre: the puffs become one gentle arc
        smooth = np.convolve(np.pad(prof, k // 2, mode="edge"), np.ones(k) / k, mode="valid")
        o.line("oneway", simplify([(xa + i + 0.5, y) for i, y in enumerate(smooth)], 2.5), ["cloud"],
               behaviour={"type": "temporary", "holdSeconds": 1.5, "reformSeconds": 4.0})
        o.notes.append("motion: drift x +-2 m / 10 s (the map sets it); the engine fades the sprite while it thins")
        out.append(o)
    return out


# --------------------------------------------------------------------------- the windmill hill (H1)
def hill() -> list:
    out = []
    # --- the tower and cap, 20 m from its foot to the cap's tip (the hub 15 m up, as the map has it)
    sid = "VKC-VK-HILL-MILL"
    rgba = sheet(sid)
    pcs = pieces(rgba)
    big = max(range(len(pcs)), key=lambda i: (pcs[i][1][2] - pcs[i][1][0]) * (pcs[i][1][3] - pcs[i][1][1]))
    img, s = fit(cut(rgba, *pcs[big]), height_m=20.0)
    o = Obj("hill", "windmill", "vk.windmill", clean(img), provenance(sid, pcs[big][1], s, big), category="structure")
    w, h = o.img.shape[1], o.img.shape[0]
    widths = row_widths(o.img)
    # the balcony: the widest band in the middle of the tower; its floor is that band's bottom
    lo, hi = int(h * 0.30), int(h * 0.65)
    band = lo + int(np.argmax(widths[lo:hi]))
    floor_y = band
    while floor_y + 1 < h and widths[floor_y + 1] > 0.9 * widths[band]:
        floor_y += 1
    m = solid_mask(o.img)[band]
    bx = np.nonzero(m)[0]
    # the floor boards are the solid band at the balcony's foot (the railing above has gaps):
    # stand on their top, not their underside
    under = floor_y
    floor_y = band
    while floor_y - 1 > 0 and widths[floor_y - 1] >= 0.96 * widths[band]:
        floor_y -= 1
    o.line("oneway", [(bx.min(), floor_y), (bx.max() + 1, floor_y)], ["balcony"], heightM=o.height_of(floor_y))
    o.sockets["item"] = rel([((bx.min() + bx.max()) / 2, floor_y)], o.pivot)[0]
    # the tower body under the balcony is solid; the cap is a round solid (its sides slide)
    body = o.img[under:].copy()
    pts = heightfield(body, tol=3.0)
    o.poly("solid", [(x, y + under) for x, y in pts], ["tower"])
    cap_rows = [y for y in range(int(h * 0.35)) if widths[y] > 0]
    prof = top_profile(o.img)
    cx = [x for x in range(w) if 0 <= prof[x] < h * 0.35]
    o.line("solid", profile_line(o.img, cx[0], cx[-1] + 1, tol=2.0), ["cap", "round"])
    # the hub: the round wooden boss on the cap, found as the darkest blob near the middle of the cap
    rgb = o.img[..., :3]
    lum = rgb.mean(axis=2)
    y_a, y_b = int(h * 0.12), int(h * 0.35)
    x_a, x_b = int(w * 0.3), int(w * 0.7)
    sub = np.where(solid_mask(o.img)[y_a:y_b, x_a:x_b], lum[y_a:y_b, x_a:x_b], 9.0)
    dark = sub < np.percentile(sub[sub < 9], 6)
    ys, xs = np.nonzero(dark)
    hub = (x_a + float(np.median(xs)), y_a + float(np.median(ys)))
    o.sockets["attach:sails"] = rel([hub], o.pivot)[0]
    o.notes.append(f"balcony floor {o.height_of(floor_y)} m up, hub {o.height_of(hub[1])} m up (the sails' pivot); "
                   "the tower is solid only under the balcony floor, so the balcony is a whole floor to stand on")

    # --- the sails: one sprite centred on the hub, each sail 13 m from the hub to its tip
    sid2 = "VKC-VK-HILL-SAILS"
    rgba2 = sheet(sid2)
    pcs2 = pieces(rgba2, min_px=800)
    mask = np.zeros(rgba2.shape[:2], bool)
    for mk, _ in pcs2:
        mask |= mk
    ys, xs = np.nonzero(mask)
    cross = rgba2.copy()
    cross[..., 3] *= mask
    # the hub is the middle of the cross's box; the reach is the farthest paint from it
    hx, hy = (xs.min() + xs.max() + 1) / 2, (ys.min() + ys.max() + 1) / 2
    reach = float(np.sqrt((xs - hx) ** 2 + (ys - hy) ** 2).max())
    s2 = 13.0 * PPM / reach
    half = int(math.ceil(reach * s2)) + 2
    big2 = A.resize(cross, cross.shape[1] * s2, cross.shape[0] * s2)
    canvas = np.zeros((2 * half, 2 * half, 4), np.float32)
    ox, oy = int(round(half - hx * s2)), int(round(half - hy * s2))
    hh, ww = big2.shape[:2]
    sx0, sy0 = max(0, -ox), max(0, -oy)
    dx0, dy0 = max(0, ox), max(0, oy)
    cw, ch = min(ww - sx0, 2 * half - dx0), min(hh - sy0, 2 * half - dy0)
    canvas[dy0:dy0 + ch, dx0:dx0 + cw] = big2[sy0:sy0 + ch, sx0:sx0 + cw]
    canvas[..., 3] = np.where(canvas[..., 3] < 0.03, 0.0, canvas[..., 3])
    # each sail as a soft quad, in the part's frame (px from the hub)
    yy, xx = np.nonzero(canvas[..., 3] > 0.5)
    dx, dy = xx + 0.5 - half, yy + 0.5 - half
    ang = np.degrees(np.arctan2(dy, dx)) % 360
    rad = np.hypot(dx, dy)
    sails = []
    for a0 in (45, 135, 225, 315):
        sel = (np.abs(((ang - a0 + 180) % 360) - 180) < 40) & (rad > 1.2 * PPM)
        th = math.radians(a0)
        u = dx[sel] * math.cos(th) + dy[sel] * math.sin(th)
        v = -dx[sel] * math.sin(th) + dy[sel] * math.cos(th)
        # the canvas: the band of u where the sail is wide (more than 1 m across)
        ub = np.round(u / 8).astype(int)
        wide = [k for k in np.unique(ub) if np.ptp(v[ub == k]) > 1.0 * PPM]
        u0, u1 = min(wide) * 8, (max(wide) + 1) * 8
        inb = (u >= u0) & (u <= u1)
        v0, v1 = np.percentile(v[inb], 1), np.percentile(v[inb], 99)
        quad = [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]
        pts = [[round(uu * math.cos(th) - vv * math.sin(th), 1), round(uu * math.sin(th) + vv * math.cos(th), 1)] for uu, vv in quad]
        tip = [round(12 * PPM * math.cos(th), 1), round(12 * PPM * math.sin(th), 1)]
        # A sail carries whoever it takes (2026-12-14, the owner's approval: "A sail sweeps over that spot and hides the
        # balcony: the sail takes the fighter and carries them round. They stay in it until they swim or drift out."):
        # no drop for a swimmer (gravityIndex 0) and no gravity for a body carried passively, a foe (gravityScale 0), so
        # nothing sinks out of the cloth by itself. Foliage's resistance otherwise (stagnation 0.3).
        sails.append({"role": "soft", "geometry": "polygon", "points": pts, "tags": ["sail", "carry"], "angleDeg": a0,
                      "canvasFromM": round(u0 / PPM, 2), "canvasToM": round(u1 / PPM, 2),
                      "soft": {"stagnationIndex": 0.3, "gravityIndex": 0.0, "gravityScale": 0.0}})
        o.sockets[f"attach:sail_tip_{a0}"] = {"part": "sails", "at": tip, "note": "a claim point rides here, 12 m out"}
    o.parts.append({"name": "sails", "sprite": "windmill_sails.png", "img": canvas, "pivotPx": [half, half],
                    "at": o.sockets["attach:sails"], "colliders": sails,
                    # positive = clockwise on screen: the engine's sense, Godot's y-down (the shipped sidecar's sign, kept)
                    "motion": {"type": "rotate", "degPerSecond": 20,
                               "note": "clockwise on screen (the engine's positive sense, Godot's y-down), one turn in 18 s; riders carried"},
                    "provenance": provenance(sid2, (xs.min(), ys.min(), xs.max() + 1, ys.max() + 1), s2, 0)})
    out.append(o)

    # --- trees, the miller's hut, grain sacks
    sid3 = "VKC-VK-HILL-PROPS"
    rgba3 = sheet(sid3)
    pcs3 = sorted(pieces(rgba3), key=lambda t: t[1][0])
    spec = (("umbrella_pine", "vk.umbrella_pine", 14.0, "plant"), ("cypress", "vk.cypress", 15.0, "plant"),
            ("miller_hut", "vk.miller_hut", 4.5, "structure"), ("grain_sacks", "vk.grain_sacks", 1.4, "prop"))
    for i, (name, kind, hm, cat) in enumerate(spec):
        img, s = fit(cut(rgba3, *pcs3[i]), height_m=hm)
        o = Obj("hill", name, kind, clean(img), provenance(sid3, pcs3[i][1], s, i), category=cat)
        w, h = o.img.shape[1], o.img.shape[0]
        if cat == "plant":
            o.pivot = foot(o.img, rows=6)
            widths = row_widths(o.img)
            trunk_w = np.median(widths[int(h * 0.92):])
            crown_rows = np.nonzero(widths > max(2.2 * trunk_w, 1.0 * PPM))[0]
            y1 = int(crown_rows.max()) + 1
            mask = solid_mask(o.img).copy()
            mask[y1:] = False
            o.ellipse("soft", ellipse_of(mask), ["crown"], heightM=[o.height_of(y1), o.height_of(0)])
        elif name == "miller_hut":
            prof = top_profile(o.img)
            roof = [x for x in range(w) if 0 <= prof[x] < h * 0.42]          # the roof's own columns
            o.line("oneway", profile_line(o.img, roof[0], roof[-1] + 1, tol=2.0), ["rooftop"],
                   heightM=o.height_of(prof[prof >= 0].min()))
        else:
            o.poly("solid", heightfield(o.img, tol=2.5), ["sacks"])
            o.sockets["destroy"] = [0.0, round(-h * 0.5, 1)]
        out.append(o)
    return out


# --------------------------------------------------------------------------- the lower town (L1, L2)
def low_cottages() -> list:
    """Three one-storey cottages, gable end on: roofs are real slopes; the chimney is solid."""
    out = []
    sid = "VKC-VK-LOW-COTTAGES"
    rgba = sheet(sid)
    pcs = sorted(pieces(rgba), key=lambda t: t[1][0])[:3]
    for i, (name, hm) in enumerate((("cottage_pitched_s", 5.8), ("cottage_pitched_m", 6.2), ("cottage_pitched_l", 6.5))):
        img, s = fit(cut(rgba, *pcs[i]), height_m=hm)
        o = Obj("low", name, "vk.cottage_pitched", clean(img), provenance(sid, pcs[i][1], s, i), category="structure")
        w, h = o.img.shape[1], o.img.shape[0]
        widths = row_widths(o.img)
        eave_y = int(np.argmax(widths[: int(h * 0.6)]))           # the roof's widest row: its eaves
        prof = top_profile(o.img)
        cols = [x for x in range(w) if 0 <= prof[x] <= eave_y + 2]
        roof, chims = roof_and_chimneys(o.img, cols[0], cols[-1] + 1, rise_m=0.35, window_m=2.2)
        ridge = min(y for _, y in roof)
        o.line("oneway", roof, ["rooftop"], heightM=o.height_of(ridge))
        for c in chims:
            o.poly("solid", c, ["chimney"])
        o.sockets["goal"] = rel([(next(x for x, y in roof if y == ridge), ridge)], o.pivot)[0]
        o.notes.append(f"eaves {o.height_of(eave_y)} m, ridge {o.height_of(ridge)} m; the house body is not solid (the street runs in front)")
        out.append(o)
    return out


# --------------------------------------------------------------------------- the orchard (L3)
def orch_farm() -> list:
    """The farmhouse: the main roof (gable end on) with the dovecote on its ridge, the flat-roofed
    wing, and the pomegranate tree the sheet painted against its left wall (a soft crown).
    The x-ranges of the three parts are read off the sheet (fractions of the piece's width)."""
    sid = "VKC-VK-ORCH-FARM"
    rgba = sheet(sid)
    pcs = pieces(rgba)
    big = max(range(len(pcs)), key=lambda i: (pcs[i][1][2] - pcs[i][1][0]) * (pcs[i][1][3] - pcs[i][1][1]))
    img, s = fit(cut(rgba, *pcs[big]), height_m=8.5)
    o = Obj("orchard", "farmhouse", "vk.farmhouse", clean(img), provenance(sid, pcs[big][1], s, big), category="structure")
    w, h = o.img.shape[1], o.img.shape[0]
    X = lambda f: int(round(f * w))  # noqa: E731
    roof, bumps = roof_and_chimneys(o.img, X(FARM["roof"][0]), X(FARM["roof"][1]), rise_m=0.8, window_m=4.5)
    ridge = min(y for _, y in roof)
    o.line("oneway", roof, ["rooftop"], heightM=o.height_of(ridge))
    for b in bumps:
        o.poly("solid", b, ["dovecote"])
        top = min(y for _, y in b)
        o.sockets["goal"] = rel([((b[0][0] + b[2][0]) / 2, top)], o.pivot)[0]
        o.notes.append(f"dovecote top {o.height_of(top)} m (the map's high point)")
    wy = flat_top(o.img, X(FARM["wing"][0]) + 4, X(FARM["wing"][1]) - 4, q=50)
    on = [x for x in range(X(FARM["wing"][0]), X(FARM["wing"][1])) if abs(top_profile(o.img, x, x + 1)[0] - wy) <= 6]
    o.line("oneway", [(on[0], wy), (on[-1] + 1, wy)], ["rooftop", "terrace"], heightM=o.height_of(wy))
    o.ellipse("soft", crown_of(o.img, X(FARM["tree"][0]), X(FARM["tree"][1])), ["crown", "skyCover"])
    o.notes.append(f"ridge {o.height_of(ridge)} m, terrace wing {o.height_of(wy)} m; the terrace door is the destroy target (map socket)")
    return [o]


FARM = {"tree": (0.0, 0.27), "roof": (0.26, 0.68), "wing": (0.69, 0.99)}


# --------------------------------------------------------------------------- the lower town, the orchard, the city, the harbour, the garden
SPRING = lambda m: {"behaviour": {"type": "springboard", "launchM": m}}  # noqa: E731
DESTROY = ("socket", "destroy", 0.5, 0.5)
BOB = lambda amp, period: ("motion", {"type": "bob", "ampM": amp, "periodS": period, "note": "the map sets phase"})  # noqa: E731


def low_rest() -> list:
    out = run_sheet("low", "VKC-VK-LOW-HOUSES", [
        ("cottage_flat", "vk.cottage_flat", "structure", ("widetop", 0.85, 4.5),
         [("widetop", "rooftop", 0.85), ("crown", ["crown"], 0.0, 0.75, 0.5, "widetop")]),
        ("cottage_flat_pergola", "vk.cottage_flat", "structure", ("h", 7.5),
         [("band", "rooftop", 0.38, 0.65, 0.92, "first"), ("top", "pergola", 0.05, 0.95, {"smooth": 0.4}),
          ("note", "the pergola's top is the row's high point (7.5 m)")]),
        ("house_2storey", "vk.house_2storey", "structure", ("widetop", 0.85, 10.0),
         [("widetop", "rooftop", 0.85), ("rail", "balcony", 0.35, 0.68)]),
        ("house_2storey_b", "vk.house_2storey", "structure", ("widetop", 0.85, 10.0),
         [("widetop", "rooftop", 0.85), ("rail", "balcony", 0.30, 0.62)]),
    ], order="x")
    out += run_sheet("low", "VKC-VK-LOW-PROPS", [
        ("washing_line", "vk.washing_line", "platform", ("w", 4.0),
         [("top", "rope", 0.08, 0.92, SPRING(3)), ("screen_rect", "laundry", 0.1, 0.22, 0.9, 0.8)]),
        ("washing_line_b", "vk.washing_line", "platform", ("w", 4.0),
         [("top", "rope", 0.08, 0.92, SPRING(3)), ("screen_rect", "laundry", 0.1, 0.22, 0.9, 0.8)]),
        ("upturned_boat", "vk.upturned_boat", "structure", ("w", 4.0), [("solid", "hull")]),
        ("net_frame", "vk.net_frame", "prop", ("h", 2.5), [("soft_rect", "net", 0.12, 0.15, 0.88, 0.85, {"tuning": "slow"})]),
        ("crab_pot", "vk.crab_pot", "prop", ("w", 1.0), [("solid", "pot"), ("socket", "nest", 0.5, 0.0), DESTROY]),
        ("crab_pot_small", "vk.crab_pot", "prop", ("w", 0.8), [("solid", "pot"), ("socket", "nest", 0.5, 0.0), DESTROY]),
    ])
    out += run_sheet("low", "VKC-VK-LOW-STALLS", [
        ("awning_stall", "vk.awning_stall", "platform", ("h", 3.9),
         [("top", "awning", 0.03, 0.97, SPRING(12)), ("band", "counter", 0.45, 0.85, 0.9, "first"), DESTROY]),
        ("awning_stall_b", "vk.awning_stall", "platform", ("h", 3.9),
         [("top", "awning", 0.03, 0.97, SPRING(12)), ("band", "counter", 0.45, 0.85, 0.9, "first"), DESTROY]),
        ("market_stall", "vk.market_stall", "platform", ("h", 4.0),
         [("top", "awning", 0.03, 0.97), ("band", "counter", 0.45, 0.85, 0.9, "first"), DESTROY]),
        ("market_stall_b", "vk.market_stall", "platform", ("h", 4.0),
         [("top", "awning", 0.03, 0.97), ("band", "counter", 0.45, 0.85, 0.9, "first"), DESTROY]),
    ])
    # the fountain: basin rim solid, water soft, pillar solid, dish one-way; the jet is a part and an upward current
    f = run_sheet("low", "VKC-VK-LOW-FOUNTAIN", [
        ("fountain", "vk.fountain", "interactive", ("w", 10.0),
         [("solid", "rim", 0.6), ("soft_rect", "water", 0.06, 0.64, 0.94, 0.82, {"tuning": "shallow water"}),
          ("solid_rect", "pillar", 0.45, 0.3, 0.55, 0.64), ("band", "dish", 0.12, 0.5, 0.9, "first")]),
        None], order="x")[0]
    dish = next(c for c in f.colliders if "dish" in c["tags"])
    dy = dish["points"][0][1]                                  # px from the pivot (negative: up)
    h = f.img.shape[0]
    part_from(f, "VKC-VK-LOW-FOUNTAIN", 1, "jet", ("h", 9.0), (0.5, (f.pivot[1] + dy) / h), {"type": "loop", "note": "the water column shimmers; the current is the collider"})
    f.colliders.append({"role": "soft", "geometry": "polygon", "tags": ["current", "lift"], "tuning": "upward current",
                        "points": [[-0.6 * PPM, dy], [0.6 * PPM, dy], [0.6 * PPM, dy - 9 * PPM], [-0.6 * PPM, dy - 9 * PPM]]})
    f.sockets["goal"] = [0.0, round(dy - 9 * PPM, 1)]
    f.notes.append(f"dish {round(-dy / PPM, 2)} m up; the jet (part) and its current rise 9 m above the dish")
    out.append(f)
    return out


def orch_rest() -> list:
    shake = {"behaviour": {"type": "shake", "drops": "vk.pomegranate_fruit", "count": 3, "cooldownSeconds": 15}}
    tree = lambda name, hm: (name, "vk.pomegranate_tree", "plant", ("h", hm),  # noqa: E731
                             [("crown", ["crown", "skyCover"], 0.0, 1.0, 1.5),
                              ("trigger_rect", "trunk", 0.42, 0.72, 0.58, 1.0, shake),
                              ("socket", "fruit_1", 0.32, 0.5), ("socket", "fruit_2", 0.5, 0.56), ("socket", "fruit_3", 0.68, 0.5)])
    out = run_sheet("orchard", "VKC-VK-ORCH-TREES", [tree("pomegranate_tree", 7.5), tree("pomegranate_tree_tall", 8.5),
                                                    tree("pomegranate_tree_young", 5.5),
                                                    ("pomegranate_fruit", "vk.pomegranate_fruit", "prop", ("w", 0.45), [])], order="x")
    out += run_sheet("orchard", "VKC-VK-ORCH-PROPS", [
        ("stone_wall_low", "vk.stone_wall_low", "structure", ("h", 1.2), [("solid", "wall")]),
        ("stone_wall_low_short", "vk.stone_wall_low", "structure", ("h", 1.2), [("solid", "wall")]),
        ("hay_cart", "vk.hay_cart", "prop", ("w", 4.0),
         [("soft_rect", "hay", 0.18, 0.0, 0.82, 0.5, {"tuning": "soft"}), ("band", "bed", 0.42, 0.75, 0.9, "first"), DESTROY]),
        ("well", "vk.well", "structure", ("h", 3.5), [("top", "rooftop", 0.05, 0.95), ("solid", "rim", 0.6), DESTROY]),
    ])
    return out


def city() -> list:
    out = []
    t = run_sheet("city", "VKC-VK-CITY-BELL", [
        ("bell_tower", "vk.bell_tower", "structure", ("h", 27.0),
         [("dome", 0.2, 0.8), ("band", "eave", 0.08, 0.24, 0.95, "last"), ("band", "ledge", 0.24, 0.42, 0.9, "last")]), None], order="x")[0]
    part_from(t, "VKC-VK-CITY-BELL", 1, "bell", ("w", 2.0), (0.5, 0.235),
              {"type": "swing", "deg": 18, "note": "rung: swings and settles in 2 s"}, pivot="top")
    t.colliders.append({"role": "trigger", "geometry": "polygon", "tags": ["bell"], "points": rel(
        [(0.38 * t.img.shape[1], 0.22 * t.img.shape[0]), (0.62 * t.img.shape[1], 0.22 * t.img.shape[0]),
         (0.62 * t.img.shape[1], 0.31 * t.img.shape[0]), (0.38 * t.img.shape[1], 0.31 * t.img.shape[0])], t.pivot),
        "behaviour": {"type": "toll", "cooldownSeconds": 20, "knockbackRadiusM": 10, "gullScatterSeconds": 5, "crabAggroRadiusM": 20, "crabAggroSeconds": 5}})
    t.notes.append("the bell part hangs from its yoke in the belfry; any hit inside the trigger rings it")
    out.append(t)
    out += run_sheet("city", "VKC-VK-CITY-HOUSES", [
        ("house_3storey", "vk.house_3storey", "structure", ("widetop", 0.85, 14.0),
         [("widetop", "rooftop", 0.85), ("rail", "balcony", 0.28, 0.5), ("rail", "balcony", 0.5, 0.74)]),
        ("house_2storey_pitched", "vk.house_2storey_pitched", "structure", ("h", 14.0),
         [("roof", "rooftop", 0.35, 2.4), ("rail", "balcony", 0.4, 0.72)])], order="x")
    arc = run_sheet("city", "VKC-VK-CITY-ARCADE", [
        ("colonnade_3bay", "vk.colonnade", "structure", ("h", 6.5),
         [("band", "gallery", 0.05, 0.45, 0.95, "last"), ("widetop", "rail", 0.9), ("columns", "column", 0.55, 0.97)]),
        ("pergola", "vk.pergola", "structure", ("h", 4.0), [("top", "vines", 0.0, 1.0, {"smooth": 0.5}), ("columns", "post", 0.45, 0.95)])], order="x")
    out += arc
    out.append(bay_module(arc[0]))
    out += run_sheet("city", "VKC-VK-CITY-PROPS", [
        ("orange_pot", "vk.orange_pot", "plant", ("h", 4.0), [("crown", ["crown"], 0.0, 1.0, 1.2, 0.6), ("solid", "tub", 0.62)]),
        ("orange_pot_small", "vk.orange_pot", "plant", ("h", 2.5), [("crown", ["crown"], 0.0, 1.0, 0.8, 0.6), ("solid", "tub", 0.6)]),
        ("bridge_canal", "vk.bridge_canal", "structure", ("w", 12.0), [("deck", "deck", 0.7)]),
        ("stair_40", "vk.stair_40", "structure", ("w", 4.8), [("top_off", "stair", 0.0, 1.0, 0.9)])])
    return out


def bay_module(o: "Obj") -> "Obj":
    """One bay of the colonnade, cut between the middle two column centres: a module that repeats."""
    cols = [c for c in o.colliders if "column" in c["tags"]]
    cx = sorted((c["points"][0][0] + c["points"][1][0]) / 2 + o.pivot[0] for c in cols)
    mid = len(cx) // 2
    xa, xb = int(round(cx[mid - 1])), int(round(cx[mid]))
    img = o.img[:, xa:xb].copy()
    m = Obj("city", "colonnade_bay", "vk.colonnade", img, dict(o.prov, note="one bay of colonnade_3bay, cut between two column centres"), category="structure")
    m.pivot = (img.shape[1] / 2, float(img.shape[0]))
    for c in o.colliders:
        pts = [(x + o.pivot[0] - xa, y + o.pivot[1]) for x, y in c["points"]]
        if "column" in c["tags"]:
            pts = [(min(max(x, 0), img.shape[1]), y) for x, y in pts]
            if max(x for x, _ in pts) - min(x for x, _ in pts) < 2:
                continue
        elif c["geometry"] == "polyline":
            pts = [(0, pts[0][1]), (img.shape[1], pts[-1][1])]
        m.colliders.append(dict(c, points=rel(pts, m.pivot)))
    m.notes.append(f"a module {round(img.shape[1] / PPM, 2)} m wide: copies laid side by side meet at half columns")
    return m


def harbour() -> list:
    out = run_sheet("harbour", "VKC-VK-HARB-HOUSE", [
        ("house_harbour", "vk.house_harbour", "structure", ("widetop", 0.85, 9.5),
         [("widetop", "rooftop", 0.85), ("rail", "balcony", 0.32, 0.66)]),
        ("crate_stack", "vk.crate_stack", "prop", ("h", 1.8), [("solid", "crates"), DESTROY]),
        ("bollard", "vk.bollard", "prop", ("h", 0.9), [("solid", "bollard"), DESTROY]),
        ("barrels", "vk.barrels", "prop", ("h", 1.0), [("solid", "barrels")])], order="x")
    c = run_sheet("harbour", "VKC-VK-HARB-CRANE", [
        ("crane", "vk.crane", "structure", ("h", 11.0),
         [("band", "jib", 0.0, 0.2, 0.9, "first"), ("solid", "post", 0.12, 0, (0.0, 0.3))]), None, None], order="x")[0]
    xs = sorted(range(len(pieces(sheet("VKC-VK-HARB-CRANE")))), key=lambda i: pieces(sheet("VKC-VK-HARB-CRANE"))[i][1][0])
    part_from(c, "VKC-VK-HARB-CRANE", xs[1], "trolley", ("w", 1.2), (0.86, 0.13),
              {"type": "path", "note": "runs along the jib; the map sets the loop (14 s, 1.5 s holds)"}, pivot="top")

    def net_top(img, pv):
        y = first_wide_row(img, 0.7)
        xs_ = np.nonzero(solid_mask(img)[y + 2])[0]
        return [{"role": "oneway", "geometry": "polyline", "tags": ["net", "lift"], "points": rel([(xs_.min(), y), (xs_.max() + 1, y)], pv)}]
    part_from(c, "VKC-VK-HARB-CRANE", xs[2], "net", ("w", 2.6), (0.86, 0.5),
              {"type": "path", "note": "hangs under the trolley: lifted on the quay, carried over the water, lowered to the boats"},
              colliders=net_top, pivot="top")
    out.append(c)
    out += run_sheet("harbour", "VKC-VK-HARB-BOATS", [
        ("boat_rowing", "vk.boat_rowing", "platform", ("w", 4.0), [("top", "deck", 0.15, 0.85, {"smooth": 0.6}), BOB(0.4, 3.6)]),
        ("boat_fishing", "vk.boat_fishing", "platform", ("w", 6.0),
         [("band", "deck", 0.5, 0.85, 0.9, "first"), ("top", "cabinRoof", 0.3, 0.55, {"smooth": 0.3}), BOB(0.45, 4.4)]),
        ("boat_sail", "vk.boat_sail", "platform", ("h", 14.0),
         [("band", "deck", 0.78, 0.95, 0.9, "first"), ("band", "crowsnest", 0.05, 0.35, 0.9, "first"), BOB(0.5, 5.0),
          ("note", "the mast may sway (MapObjects.gdd motion 'sway'); the crow's nest is its band near the top")])], order="x")
    out += run_sheet("harbour", "VKC-VK-HARB-LIGHT", [
        ("lighthouse", "vk.lighthouse", "structure", ("h", 20.0),
         [("solid", "rock", 0.42, 0.5), ("band", "gallery", 0.04, 0.3, 0.9, "last"), ("dome", 0.4, 0.6), ("socket", "nest", 0.5, 0.06)])])
    return out


def garden() -> list:
    out = run_sheet("garden", "VKC-VK-GARD-GAZEBO", [
        ("gazebo", "vk.gazebo", "structure", ("h", 11.0),
         [("solid", "plinth", 0.86), ("columns", "column", 0.5, 0.84), ("band", "ring", 0.28, 0.5, 0.95, "last"), ("dome", 0.12, 0.88)])])
    out += run_sheet("garden", "VKC-VK-GARD-PROPS", [
        ("hedge", "vk.hedge", "structure", ("h", 2.5), [("solid", "hedge")]),
        ("hedge_short", "vk.hedge", "structure", ("h", 2.5), [("solid", "hedge")]),
        ("topiary", "vk.topiary", "plant", ("h", 3.0), [("crown", ["topiary"], 0.0, 1.0, 0.8, 0.7), ("solid", "pot", 0.7)]),
        ("topiary_small", "vk.topiary", "plant", ("h", 2.0), [("crown", ["topiary"], 0.0, 1.0, 0.6, 0.65), ("solid", "pot", 0.65)]),
        ("rose_arch", "vk.rose_arch", "structure", ("h", 5.0), [("top", "arch", 0.0, 1.0, {"smooth": 0.4})]),
        ("garden_fountain", "vk.garden_fountain", "structure", ("w", 3.0), [("solid", "rim", 0.45)]),
        ("balustrade", "vk.balustrade", "structure", ("h", 1.6), [("top", "rail", 0.0, 0.7, {"smooth": 0.3})])])
    return out


SHEET_SCALE = {"beach": 0.75, "hill": 0.375, "low": 0.5, "orchard": 0.5, "city": 0.375, "harbour": 0.375, "garden": 0.5}           # the cut sheet's px per sprite px
KITS = {"beach": (beach, beach_tower, beach_shore, beach_palms, beach_clouds), "hill": (hill,),
        "low": (low_cottages, low_rest), "orchard": (orch_farm, orch_rest), "city": (city,), "harbour": (harbour,),
        "garden": (garden,)}


# --------------------------------------------------------------------------- the cut sheet
COL = {"oneway": (40, 220, 90), "solid": (60, 120, 255), "soft": (255, 210, 40), "hazard": (240, 60, 50),
       "screen": (190, 90, 255), "trigger": (255, 255, 255)}


def draw_collider(d: ImageDraw.ImageDraw, c: dict, ox: float, oy: float, k: float, width: int = 3) -> None:
    col = COL.get(c["role"], (255, 255, 255))
    if c["geometry"] == "ellipse":
        cx, cy = c["centre"]
        rx, ry = c["radii"]
        d.ellipse([ox + (cx - rx) * k, oy + (cy - ry) * k, ox + (cx + rx) * k, oy + (cy + ry) * k], outline=col, width=width)
        return
    pts = [(ox + x * k, oy + y * k) for x, y in c["points"]]
    if c["geometry"] == "polygon":
        pts = pts + pts[:1]
    d.line(pts, fill=col, width=width)


def contact(objs: list, path: Path, kit: str, scale: float = 0.375) -> None:
    """Every object of a kit at one scale (default 24 px/m) on the realm's sky pink, with a 2 m
    fighter for scale and the colliders drawn on."""
    k = scale
    tiles = []
    for o in objs:
        im = Image.fromarray((np.clip(o.img, 0, 1) * 255).astype(np.uint8), "RGBA")
        im = im.resize((max(1, int(im.width * k)), max(1, int(im.height * k))), Image.LANCZOS)
        extra = []
        for p in o.parts:
            pi = Image.fromarray((np.clip(p["img"], 0, 1) * 255).astype(np.uint8), "RGBA")
            pi = pi.resize((max(1, int(pi.width * k)), max(1, int(pi.height * k))), Image.LANCZOS)
            extra.append((p, pi))
        tiles.append((o, im, extra))
    pad, label_h = 24, 34
    # lay out in rows no wider than 2400 px; a part extends its object's box
    def box_of(o, im, extra):
        x0, y0, x1, y1 = 0, 0, im.width, im.height
        for p, pi in extra:
            ax = o.pivot[0] * k + p["at"][0] * k - p["pivotPx"][0] * k
            ay = o.pivot[1] * k + p["at"][1] * k - p["pivotPx"][1] * k
            x0, y0, x1, y1 = min(x0, ax), min(y0, ay), max(x1, ax + pi.width), max(y1, ay + pi.height)
        return x0, y0, x1, y1
    rows, row, rw = [], [], 0
    for t in tiles:
        x0, y0, x1, y1 = box_of(*t)
        tw = max(x1 - x0, 10 + 8.2 * len(f"{t[0].name}  00.0 x 00.0 m")) + pad
        if row and rw + tw > 2400:
            rows.append(row)
            row, rw = [], 0
        row.append((t, (x0, y0, x0 + tw - pad, y1)))
        rw += tw
    if row:
        rows.append(row)
    fighter_w = int(2 * PPM * k * 0.45) + pad
    W = int(max(sum(b[2] - b[0] + pad for _, b in r) for r in rows) + fighter_w + pad)
    heights = [int(max(b[3] - b[1] for _, b in r)) + label_h + pad for r in rows]
    H = sum(heights) + pad
    sheet_img = Image.new("RGBA", (W, H), (244, 196, 178, 255))
    d = ImageDraw.Draw(sheet_img)
    try:
        font = ImageFont.truetype("/System/Library/Fonts/Helvetica.ttc", 16)
    except OSError:
        font = ImageFont.load_default()
    y = pad
    for r, rh in zip(rows, heights):
        base = y + rh - label_h - pad // 2
        # a 2 m fighter for scale at the row's start
        fh = int(2 * PPM * k)
        d.rounded_rectangle([pad, base - fh, pad + int(fh * 0.45), base], radius=6, fill=(48, 40, 80, 255))
        x = pad + fighter_w
        for (o, im, extra), (x0, y0, x1, y1) in r:
            ox = x - x0
            top = base - (o.img.shape[0] * k)
            sheet_img.alpha_composite(im, (int(ox), int(top)))
            for p, pi in extra:
                ax = ox + o.pivot[0] * k + p["at"][0] * k - p["pivotPx"][0] * k
                ay = top + o.pivot[1] * k + p["at"][1] * k - p["pivotPx"][1] * k
                sheet_img.alpha_composite(pi, (int(ax), int(ay)))
            px, py = ox + o.pivot[0] * k, top + o.pivot[1] * k
            for c in o.colliders:
                draw_collider(d, c, px, py, k)
            for p in o.parts:
                ppx, ppy = px + p["at"][0] * k, py + p["at"][1] * k
                for c in p.get("colliders", []):
                    draw_collider(d, c, ppx, ppy, k, width=2)
                d.ellipse([ppx - 4, ppy - 4, ppx + 4, ppy + 4], outline=(255, 255, 255), width=2)
            for name, v in o.sockets.items():
                at = v["at"] if isinstance(v, dict) else v
                if isinstance(v, dict) and v.get("part"):
                    p = next(p for p in o.parts if p["name"] == v["part"])
                    sx, sy = px + (p["at"][0] + at[0]) * k, py + (p["at"][1] + at[1]) * k
                else:
                    sx, sy = px + at[0] * k, py + at[1] * k
                d.line([sx - 5, sy, sx + 5, sy], fill=(255, 255, 255), width=2)
                d.line([sx, sy - 5, sx, sy + 5], fill=(255, 255, 255), width=2)
            d.ellipse([px - 4, py - 4, px + 4, py + 4], fill=(255, 255, 255))
            hm, wm = o.img.shape[0] / PPM, o.img.shape[1] / PPM
            d.text((x, base + 6), f"{o.name}  {wm:.1f} x {hm:.1f} m", fill=(40, 30, 60), font=font)
            x += (x1 - x0) + pad
        y += rh
    d.text((pad, H - 20), f"{kit}: {len(objs)} objects at {PPM * k:.0f} px/m · green one-way · blue solid · yellow soft · red hazard · white pivot, sockets",
           fill=(40, 30, 60), font=font)
    path.parent.mkdir(parents=True, exist_ok=True)
    sheet_img.convert("RGB").save(path, quality=88)


def main() -> None:
    args = sys.argv[1:]
    out_dir = Path(args[args.index("--sheet") + 1]) if "--sheet" in args else None
    kits = [a for a in args if a in KITS] or list(KITS)
    for kit in kits:
        objs = []
        for part in KITS[kit]:
            try:
                objs += part()
            except SystemExit as e:                       # an original not fetched yet
                print(f"{kit}: {part.__name__} skipped - {e}")
        for o in objs:
            data = o.write()
            lines = [f"{c['role']}:{'/'.join(c['tags'])}" + (f"@{c['heightM']}" if 'heightM' in c else '') for c in data["colliders"]]
            print(f"{kit:6} {o.name:22} {data['sizeM'][0]:5.2f} x {data['sizeM'][1]:5.2f} m  {' '.join(lines)}")
        if out_dir:
            contact(objs, out_dir / f"{kit}_objects.jpg", kit, scale=SHEET_SCALE.get(kit, 0.375))
            print("sheet:", out_dir / f"{kit}_objects.jpg")


if __name__ == "__main__":
    main()
