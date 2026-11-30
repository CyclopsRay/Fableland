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
                "provenance": self.prov}
        for p in self.parts:
            save_png(p["img"], OUT / p["sprite"])
            ph, pw = p["img"].shape[:2]
            data["parts"].append({k: v for k, v in p.items() if k != "img"} | {"sizePx": [pw, ph], "sizeM": [self.m(pw), self.m(ph)]})
        (OUT / f"{self.name}.art.json").write_text(json.dumps(data, indent=1, ensure_ascii=False) + "\n", encoding="utf-8")
        return data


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
        sails.append({"role": "soft", "geometry": "polygon", "points": pts, "tags": ["sail", "carry"], "angleDeg": a0,
                      "canvasFromM": round(u0 / PPM, 2), "canvasToM": round(u1 / PPM, 2)})
        o.sockets[f"attach:sail_tip_{a0}"] = {"part": "sails", "at": tip, "note": "a claim point rides here, 12 m out"}
    o.parts.append({"name": "sails", "sprite": "windmill_sails.png", "img": canvas, "pivotPx": [half, half],
                    "at": o.sockets["attach:sails"], "colliders": sails,
                    "motion": {"type": "rotate", "degPerSecond": -20, "note": "clockwise on screen, one turn in 18 s; riders carried"},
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


SHEET_SCALE = {"beach": 0.75, "hill": 0.375}           # the cut sheet's px per sprite px
KITS = {"beach": (beach, beach_tower, beach_shore, beach_palms, beach_clouds), "hill": (hill,)}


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
