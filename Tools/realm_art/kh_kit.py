#!/usr/bin/env python3
"""The Kingdom of Horror's kit — its three district concepts cut into pieces the game lays.

The lead painted every picture one run per standard layer, in each concept's frame
(`kh_layers_prompts.json`, `Docs/KingdomOfHorrorMaps.gdd` §4.2). This is the code half of the
layered method (`Docs/Art/RealmRepaintPipeline.md` §10.4): it keys the runs, finds their pieces,
grades each back to its concept, resamples everything from the frame's 49.8 px per metre to 64,
and writes one layer set and kit per district (`backdrop.py`, `area` Castle, Mire, Wood) plus the
realm's one sky (`area` Sky), the grounds, the one-way platforms and the liquids.

**One table per district** (`DISTRICTS`). A district's frame is one screen (36 m); its walking
line is measured where its concept's fighters stand (`walking_line`); every piece keeps its place
in the frame, so a map lays it where the concept put it (`Tools/realm_maps/kh_dress.py`).

**Keys.** In-place runs are on magenta: a STRICT key, by distance to pure #FF00FF alone, its edge
pixels un-mixed (the realm's crimson banners and violet stone stand close to magenta, and the
chroma matte of `aikit.key` ate both; `key_check` prints what each keeps). Free sheets painted
through the API came back transparent: their own alpha is the cut-out (`OpenAIImages.md` §3);
the castle's pieces (Tripo) are on magenta and take the strict key.

**What every piece obeys** (printed by `--export`):
* *Danger is one colour.* Hot magenta-pink is worn only by dangerous things. A piece of scenery,
  a platform or a terrain body that carries it has it repainted to the colour around it (a hue
  remap, not a hole: `repaint_danger`), and the number of pixels changed is printed per piece.
  The castle's banners are crimson by the lead's ruling and are kept as painted; their share of
  pink-leaning pixels is printed for the lead.
* *A top you stand on is the lightest thing around it* (`law_top`): its cap against its own paint
  below and against the concept around it.
* *Only walls block.* Every piece here is a Decoration tile (no collider), a one-way Platform tile
  or a Ground fill; a map builder that wants a wall puts a solid tagged `wall` under wall art.

Usage:
    /opt/homebrew/bin/python3 Tools/realm_art/kh_kit.py              # cut and print, write nothing
    /opt/homebrew/bin/python3 Tools/realm_art/kh_kit.py --export     # write the kit (tiles, sets, registry)
    /opt/homebrew/bin/python3 Tools/realm_art/kh_kit.py --sheet DIR  # contact sheets of every piece
"""

from __future__ import annotations

import json
import math
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import aikit as A  # noqa: E402
import backdrop as B  # noqa: E402
import common as C  # noqa: E402
import vk_castle as V  # noqa: E402

REALM, SET, CODE = "KingdomOfHorror", "kh", "KH"
RECIPE = HERE / "kh_layers_prompts.json"
PIECES_RECIPE = HERE / "kh_pieces_prompts.json"          # the fine-grained sheets (kh-merge, KingdomOfHorrorMaps.gdd §4.3)
PIPELINE = "Tools/realm_art/kh_kit.py"
FW, FH = 1792, 1024                  # every in-place run is in its concept's frame
FPX = FW / B.VIEW_M[0]               # 49.78 frame px per metre: the frame is one screen wide
PX = B.PX_PER_M                      # 64 px per metre in the game
VIEW_W, VIEW_H = B.VIEW_M
PERIOD_M, OVER_M = 34.0, 2.0         # a band that crosses the frame repeats every 34 m (2 m blended)
LEDGE_BAND_M = 1.0                   # a ledge's platform tile: the band from its walking line down
LEDGE_SINK_PX = 3.0                  # a ledge's walking line, under its moss's top (the ground's is the fighters')
SKY = "KHC-KH-CASTLE-SKY"
LUM = np.array([0.3, 0.59, 0.11], np.float32)

# The standard layers behind and before the fight (RealmRepaintPipeline.md §10.1). Near (the
# structure behind the fight), Back (what the walk paints above its walking line: the fringe of
# moss behind the feet, the bodies of the ledges), Front (the walk's face below its line) and the
# Library (free pieces, modules) are KIT: parallax 1, placed by the map builder.
LAYERS = (("Sky", 0.02, False), ("Far", 0.06, False), ("Middle", 0.25, False), ("Foreground", 1.2, True))

# One row per district. `fighters`: a box round each of the concept's two fighters (frame px):
# the walking line is measured there. `splits`: things that touch in a run and are told apart by
# where they are (RealmRepaintPipeline.md §10.2), as named boxes.
DISTRICTS = {
    "castle": dict(
        area="Castle", code="khc", cls="KingdomOfHorrorCastleTileSet", concept="KHC-KH-CASTLE-A",
        set="hc", set_const="HollowCastle",
        far="KHC-KH-CASTLE-FAR", middle="KHC-KH-CASTLE-MIDDLE", near="KHC-KH-CASTLE-NEAR",
        walk="KHC-KH-CASTLE-WALK", fore="KHC-KH-CASTLE-FORE",
        fighters=((290, 560, 440, 760), (1280, 560, 1440, 760)),
        ledges=(("ledge_1", 84, 433), ("ledge_2", 604, 880), ("dais", 888, 1210), ("ledge_3", 1259, 1583)),
        standing=((480, 600),), ground_spans=((0, FW),), band_walk=True,
        what="the castle district: a stone bridge over lava between the castle's tower and its great wall",
        near_names=("near_tower", "near_cauldron", "near_wall"),
        ground=dict(id="ground.khc_walk", name="Castle Bridge Stone", body="wall", seed=3101),
        ground_b=dict(id="ground.khc_rock", name="Castle Hill Rock", body="rock", seed=3121, set="kh",
                      set_const="KingdomOfHorror"),       # the hill's rock is the Hollow's: a climb's maps stay the Hollow's
    ),
    "mire": dict(
        area="Mire", code="khm", cls="KingdomOfHorrorMireTileSet", concept="KHC-KH-MIRE-A",
        set="kh", set_const="KingdomOfHorror", back_water=True,
        far="KHC-KH-MIRE-FAR", middle="KHC-KH-MIRE-MIDDLE", near="KHC-KH-MIRE-NEAR",
        walk="KHC-KH-MIRE-WALK", fore="KHC-KH-MIRE-FORE",
        fighters=((290, 520, 440, 700), (1320, 520, 1480, 700)),
        ledges=(("trunk", 480, 735), ("round", 992, 1285)),
        standing=(), ground_spans=((96, 735), (800, 1285), (1285, 1600)), band_walk=False,
        what="the mire district: mossy banks in black swamp water under dead trees",
        near_names=("near_tree", "near_lantern", "near_tree_b"),
        ground=dict(id="ground.khm_bank", name="Mire Bank Mud", body="mud", seed=3201),
    ),
    "wood": dict(
        area="Wood", code="khw", cls="KingdomOfHorrorWoodTileSet", concept="KHC-KH-WOOD-A",
        set="kh", set_const="KingdomOfHorror",
        far="KHC-KH-WOOD-FAR-B", middle="KHC-KH-WOOD-MIDDLE", near="KHC-KH-WOOD-NEAR",
        walk="KHC-KH-WOOD-WALK", fore="KHC-KH-WOOD-FORE",
        fighters=((370, 600, 520, 800), (1220, 560, 1380, 740)),
        ledges=(("ledge_1", 192, 447), ("ledge_2", 448, 735), ("ledge_3", 992, 1183), ("ledge_4", 1376, 1567)),
        standing=(), ground_spans=((0, FW),), band_walk=False,
        what="the wood district: a mossy earth path climbing between huge dead trees",
        near_names=("near_trees", "near_lantern"),
        ground=dict(id="ground.khw_path", name="Wood Path Earth", body="earth", seed=3301,
                    slope=dict(id="ground.khw_slope", name="Wood Path Slope")),   # the terraces' ramp block
    ),
}

hexc = lambda c: "#%02X%02X%02X" % tuple(int(round(min(max(float(v), 0.0), 1.0) * 255)) for v in c)  # noqa: E731


def lum(rgb):
    return rgb[..., :3] @ LUM


def even_up(v: float) -> float:
    return 2.0 * math.ceil(v / 2.0 - 1e-6)


def half_down(v: float, base: float = 0.0) -> float:
    return base + 0.5 * math.floor((v - base) / 0.5 + 1e-6)


def recipe() -> dict:
    data = json.loads(RECIPE.read_text(encoding="utf-8"))
    if PIECES_RECIPE.exists():
        data["sheets"].update(json.loads(PIECES_RECIPE.read_text(encoding="utf-8"))["sheets"])
    return data


def provenance(sheet_id: str) -> dict:
    s = recipe()["sheets"].get(sheet_id, {})
    return {"source": sheet_id, "model": recipe()["model"], "layer": s.get("layer", ""),
            "concept": (s.get("input") or [""])[0] if isinstance(s.get("input"), list) else s.get("input", ""),
            "pipeline": PIPELINE}


# ======================================================================== sheets
def load_rgb(sheet_id: str) -> np.ndarray:
    path = A.ORIGINALS / f"{sheet_id}.png"
    if not Path(path).exists():
        raise SystemExit(f"{sheet_id}: original not found (Tools/art_originals.py)")
    return A.load_rgb(path)


def opaque(sheet_id: str) -> np.ndarray:
    rgb = load_rgb(sheet_id)
    return np.dstack([rgb, np.ones(rgb.shape[:2], np.float32)]).astype(np.float32)


def key_strict(rgb: np.ndarray) -> np.ndarray:
    """A run on flat magenta -> RGBA by distance to pure #FF00FF alone. No hue rule, no hole rule:
    the realm's crimson banners and dark violet stone are as far from the key as moss is, and a
    chroma or hole test ate both (`vk_castle.magenta_strict` drops dark crimson as a hole). Edge
    pixels are un-mixed from the key; what magenta is left in a two-pixel rim is pulled to the
    colour just inside it."""
    k = np.array([1.0, 0.0, 1.0], np.float32)
    dist = np.sqrt(((rgb - k) ** 2).sum(axis=2))
    alpha = C.smoothstep(0.24, 0.50, dist)
    a = np.maximum(alpha, 1e-3)[..., None]
    colour = np.clip((rgb - (1.0 - alpha)[..., None] * k) / a, 0.0, 1.0)
    colour = np.where(alpha[..., None] > 0.98, rgb, colour)
    solid = (alpha > 0.98).astype(np.float32)
    inner = np.dstack([C.blur(colour[..., c] * solid, 3) for c in range(3)]) / np.maximum(C.blur(solid, 3), 1e-3)[..., None]
    rim = (alpha > 0.02) & (alpha <= 0.98) & (C.blur(solid, 3) > 0.05)
    spill = (colour[..., 0] > colour[..., 1] + 0.25) & (colour[..., 2] > colour[..., 1] + 0.25)
    colour = np.where((rim & spill)[..., None], inner, colour)
    return np.dstack([colour, alpha]).astype(np.float32)


def keyed(sheet_id: str) -> np.ndarray:
    """A sheet as RGBA: its own alpha when the API returned it transparent, else the strict key."""
    im = Image.open(A.ORIGINALS / f"{sheet_id}.png")
    if im.mode == "RGBA":
        a = np.asarray(im.getchannel("A")).astype(np.float32) / 255.0
        if (a == 0).mean() > 0.2:
            rgb = np.asarray(im.convert("RGB")).astype(np.float32) / 255.0
            return np.dstack([rgb, np.clip((a - 0.02) / 0.95, 0.0, 1.0)]).astype(np.float32)
    return key_strict(load_rgb(sheet_id))


def hsv(rgb: np.ndarray):
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    mx, mn = rgb[..., :3].max(axis=2), rgb[..., :3].min(axis=2)
    d = mx - mn + 1e-6
    h = np.where(mx == r, ((g - b) / d) % 6.0, np.where(mx == g, (b - r) / d + 2.0, (r - g) / d + 4.0)) * 60.0
    return h, (mx - mn) / (mx + 1e-6), mx


def key_check(sheet_id: str, img: np.ndarray) -> str:
    """What the key kept of the realm's own near-magenta colours: crimson (hue 330-360 and 0-15,
    saturated) and violet (hue 255-300) pixels of the original that are clearly paint, and how many
    of them stayed opaque."""
    rgb = load_rgb(sheet_id)
    h, s, v = hsv(rgb)
    paint = np.sqrt(((rgb - np.array([1.0, 0.0, 1.0])) ** 2).sum(axis=2)) > 0.55
    interior = C.blur(paint.astype(np.float32), 3) > 0.99
    crimson = interior & (s > 0.35) & (v > 0.15) & ((h >= 330) | (h <= 15))
    violet = interior & (s > 0.15) & (v > 0.12) & (h >= 255) & (h < 300)
    kept = img[..., 3] > 0.9
    out = []
    for name, m in (("crimson", crimson), ("violet", violet)):
        n = int(m.sum())
        out.append(f"{name} {100.0 * (kept & m).sum() / n:.2f}% of {n}" if n else f"{name} none")
    return ", ".join(out)


# ======================================================================== danger colour
def danger(img: np.ndarray) -> np.ndarray:
    """Hot magenta-pink (the vines' colour, hue 300-345, saturated and bright) or the key itself."""
    h, s, v = hsv(img[..., :3])
    pink = (h >= 300) & (h <= 345) & (s >= 0.5) & (v >= 0.5)
    return pink & (img[..., 3] > 0.05)


def sprigs(img: np.ndarray) -> np.ndarray:
    """The free sheets' sprigs: magenta-pink to pink-red paint, darker and less saturated than the
    vines' hot pink (hue 305-360 or under 6, saturation 0.3+, value 0.22+). Used on free scenery,
    platforms and terrain bodies only — never on the castle's crimson banners."""
    h, s, v = hsv(img[..., :3])
    return ((h >= 305) | (h <= 6)) & (s >= 0.3) & (v >= 0.22) & (img[..., 3] > 0.05)


def repaint_danger(img: np.ndarray, broad: bool = False) -> int:
    """Repaint hot pink to the colour around it, keeping its shading: each pink pixel takes the
    local colour of the paint that is not pink (a normalised blur), scaled to its own brightness.
    Where the neighbourhood is pink too, plum. `broad` takes the sprigs' darker pinks too.
    Returns how many pixels changed."""
    bad = danger(img) | (sprigs(img) if broad else False)
    n = int(bad.sum())
    if not n:
        return 0
    ok = ((img[..., 3] > 0.5) & ~bad).astype(np.float32)
    w = C.blur(ok, 14)
    local = np.dstack([C.blur(img[..., c] * ok, 14) for c in range(3)]) / np.maximum(w, 1e-3)[..., None]
    plum = np.array(C.rgb("#4A2E4F"), np.float32)
    local = np.where((w > 0.02)[..., None], local, plum)
    ratio = (img[..., :3].max(axis=2) / np.maximum(local.max(axis=2), 1e-3))[..., None]
    new = np.clip(local * np.clip(ratio, 0.4, 1.3), 0.0, 1.0)
    img[..., :3] = np.where(bad[..., None], new, img[..., :3])
    still = danger(img) | (sprigs(img) if broad else False)
    if still.any():                              # the neighbourhood itself was pink: plum, shaded
        v = img[..., :3].max(axis=2, keepdims=True)
        img[..., :3] = np.where(still[..., None], np.clip(plum / plum.max() * v * 0.8, 0, 1), img[..., :3])
    return n


# ======================================================================== the frame
class Frame:
    """One district's frame: the walking line (frame row) and where the start screen lies on it.
    The map's bottom is `drop` whole metres under the walking line (the start screen's bottom);
    the screen is 20.25 m tall, so the walking line is `walk_m` metres under its top."""

    def __init__(self, walk_y: float):
        self.walk_y = float(walk_y)
        # the whole number of metres to the map's bottom that keeps the screen most on the frame
        best = None
        for drop in range(3, 12):
            bottom = walk_y + drop * FPX
            top = bottom - VIEW_H * FPX
            miss = max(0.0, -top) + max(0.0, bottom - FH)
            if best is None or miss < best[0] - 1e-6:
                best = (miss, drop)
        self.drop = float(best[1])
        self.walk_m = VIEW_H - self.drop

    def screen_y(self, py: float) -> float:
        """Frame row -> metres from the start screen's top."""
        return (py - self.walk_y) / FPX + self.walk_m

    def frame_y(self, m: float) -> float:
        return self.walk_y + (m - self.walk_m) * FPX

    def up_m(self, py: float) -> float:
        """Frame row -> metres above the walking line."""
        return (self.walk_y - py) / FPX


def inplace(fr: Frame, img: np.ndarray, box, edge=False, pad_m=0.0):
    """A layer piece on a canvas of whole even metres, its corner on the half-metre lattice
    (x from the screen's left edge, y through the walking line). Returns canvas, (x_m, y_m), size."""
    x0, y0, x1, y1 = box
    xm = half_down(x0 / FPX - pad_m)
    ym = half_down(fr.screen_y(y0) - pad_m, fr.walk_m)
    wm = even_up(x1 / FPX + pad_m - xm)
    hm = even_up(fr.screen_y(y1) + pad_m - ym)
    canvas = V.sample(img, xm * FPX, fr.frame_y(ym), (xm + wm) * FPX, fr.frame_y(ym + hm), int(wm * PX), int(hm * PX), edge)
    return canvas, (xm, ym), (wm, hm)


def kit_canvas(fr: Frame, img: np.ndarray, box):
    """A kit piece cut where the frame painted it: canvas, (x_m from the frame's left edge,
    top_m from the walking line, up negative), (w_m, h_m)."""
    x0, y0, x1, y1 = box
    xm = half_down(x0 / FPX)
    top = half_down((y0 - fr.walk_y) / FPX)
    wm = even_up(x1 / FPX - xm)
    hm = even_up((y1 - fr.walk_y) / FPX - top)
    canvas = V.sample(img, xm * FPX, fr.walk_y + top * FPX, (xm + wm) * FPX, fr.walk_y + (top + hm) * FPX,
                      int(wm * PX), int(hm * PX))
    return canvas, (xm, top), (wm, hm)


def band_tile(fr: Frame, img: np.ndarray, y0: float, y1: float, seed: int, on_walk: bool = False):
    """A band that crosses the frame made periodic (34 m, the last 2 m laid over the first along a
    ragged edge: `aikit.wrap`), so copies every 34 m from the frame's left edge carry it on. The
    canvas is whole even metres tall, its top on the half-metre lattice; returns canvas, top
    (metres from the screen's top, or from the walking line with `on_walk`), size."""
    if on_walk:
        top = half_down((y0 - fr.walk_y) / FPX)
        hm = even_up((y1 - fr.walk_y) / FPX - top)
        fy0 = fr.walk_y + top * FPX
    else:
        top = half_down(fr.screen_y(y0), fr.walk_m)
        hm = even_up(fr.screen_y(y1) - top)
        fy0 = fr.frame_y(top)
    strip = V.sample(img, 0, fy0, FW, fy0 + hm * FPX, int(VIEW_W * PX), int(hm * PX))
    tile = A.wrap(strip, int(PERIOD_M * PX), int(OVER_M * PX), seed=seed, hard_from=0)
    return tile, top, (PERIOD_M, hm)


def fade_edges(img: np.ndarray, left=0.0, right=0.0, top=0.0, bottom=0.0) -> np.ndarray:
    """Soften the sides a frame cut (metres of fade), so a cut never shows as a ruled line."""
    out = img.copy()
    h, w = out.shape[:2]
    for amount, axis, rev in ((left, 1, False), (right, 1, True), (top, 0, False), (bottom, 0, True)):
        n = int(round(amount * PX))
        if n <= 0:
            continue
        ramp = C.smoothstep(0.0, 1.0, np.arange(n, dtype=np.float32) / n)
        if rev:
            ramp = ramp[::-1]
        if axis == 1:
            sl = slice(w - n, w) if rev else slice(0, n)
            out[:, sl, 3] *= ramp[None, :]
        else:
            sl = slice(h - n, h) if rev else slice(0, n)
            out[sl, :, 3] *= ramp[:, None]
    return out


# ======================================================================== grading
def grade(piece: np.ndarray, ref: np.ndarray, mask: np.ndarray, limits=(0.78, 1.3)):
    """Gain and offset per channel that carry a run onto its concept where both show the same
    thing; a second pass leaves out the worst 15 % of pixels (a fighter, a ghost, a vine, the
    lava fall: what the concept has in front and the run painted out). Returns (graded, gains)."""
    out = piece.copy()
    m = mask & (piece[..., 3] > 0.95)
    if m.sum() < 800:
        return out, None
    p, r = piece[..., :3][m], ref[..., :3][m]
    keep = np.ones(len(p), bool)
    gains = []
    for _ in range(2):
        gains = []
        for c in range(3):
            pc, rc = p[keep, c], r[keep, c]
            gain = float(np.clip(rc.std() / max(pc.std(), 1e-3), *limits))
            gains.append((gain, float(rc.mean() - gain * pc.mean())))
        pred = np.stack([p[:, c] * g + o for c, (g, o) in enumerate(gains)], axis=1)
        err = np.abs(pred - r).mean(axis=1)
        keep = err <= np.percentile(err, 85)
    for c, (g, o) in enumerate(gains):
        out[..., c] = np.clip(piece[..., c] * g + o, 0.0, 1.0)
    return out, gains


def grade_rows(piece: np.ndarray, refs, sigma: float = 18.0) -> np.ndarray:
    """A plate's vertical colour profile matched, row by row, to the mean correction its
    references ask for (each `(image, mask)`): the realm's one sky, graded to all three concepts."""
    h = piece.shape[0]
    rows = np.arange(h)
    corrs = []
    for ref, mask in refs:
        corr = np.full((h, 3), np.nan, np.float32)
        for y in range(h):
            m = mask[y]
            if m.sum() >= 40:
                corr[y] = np.median(ref[y][m][:, :3], axis=0) - np.median(piece[y][m][:, :3], axis=0)
        have = ~np.isnan(corr[:, 0])
        if have.sum() >= 10:
            for c in range(3):
                corr[:, c] = np.interp(rows, rows[have], corr[have, c])
            corrs.append(corr)
    if not corrs:
        return piece.copy()
    corr = np.mean(corrs, axis=0)
    k = np.exp(-0.5 * (np.arange(-3 * sigma, 3 * sigma + 1) / sigma) ** 2)
    k /= k.sum()
    for c in range(3):
        corr[:, c] = np.convolve(np.pad(corr[:, c], (len(k) // 2, len(k) // 2), mode="edge"), k, mode="valid")[:h]
    out = piece.copy()
    out[..., :3] = np.clip(piece[..., :3] + corr[:, None, :], 0.0, 1.0)
    return out


def transfer(img: np.ndarray, ref_pixels: np.ndarray, limits=(0.8, 1.25)) -> np.ndarray:
    """A free piece's colours carried toward an in-place reference (mean and spread per channel):
    a free sheet is not in the concept, but what it is made of is."""
    out = img.copy()
    m = img[..., 3] > 0.9
    if m.sum() < 500 or len(ref_pixels) < 500:
        return out
    for c in range(3):
        p, r = img[..., c][m], ref_pixels[:, c]
        g = float(np.clip(r.std() / max(p.std(), 1e-3), *limits))
        out[..., c] = np.clip(img[..., c] * g + float(r.mean() - g * p.mean()), 0.0, 1.0)
    return out


# ======================================================================== the walk
def walking_line(concept: np.ndarray, walk: np.ndarray, box) -> tuple[int, int]:
    """(feet row, top of the walk's paint under them) for one fighter. The runs paint the fighters
    out and the moss they stand on is the lightest band of the walk, so a fighter's boots are dark
    paint in the concept where the walk run shows light moss: the lowest row of them (three pixels
    or more, in the walk's top 60 rows) is the feet. A plain difference of the two pictures is not
    enough: the run repaints the stone under the moss, and the concept lights it with lava."""
    x0, y0, x1, y1 = box
    c, w = concept[y0:y1, x0:x1, :3], walk[y0:y1, x0:x1]
    solid = w[..., 3] > 0.5
    tops = [int(np.argmax(solid[:, x])) for x in range(solid.shape[1]) if solid[:, x].any()]
    top = int(np.median(tops))
    # near-black paint (boots) per row, from the moss's top down: the feet end where two empty
    # rows part the fighter from the dark stone under the moss
    dark = [(lum(c[y]) < 0.10).sum() >= 4 for y in range(len(c))]
    y = top
    last, gap = y - 1, 0
    while y < min(len(dark), top + 40) and gap < 2:
        gap = 0 if dark[y] else gap + 1
        last = y if dark[y] else last
        y += 1
    return y0 + last + 1, y0 + top


def top_profile(alpha: np.ndarray) -> np.ndarray:
    """The first painted row of each column (FH where a column is empty)."""
    solid = alpha > 0.5
    return np.where(solid.any(axis=0), solid.argmax(axis=0), FH)


def flat_runs(top: np.ndarray, tol: int = 14, min_px: int = 70) -> list:
    """Level runs of a top profile: (x0, x1, row) where neighbouring columns stay within `tol`
    of the run's median and the run is at least `min_px` wide."""
    runs, x = [], 0
    while x < len(top):
        if top[x] >= FH:
            x += 1
            continue
        x1 = x + 1
        while x1 < len(top) and top[x1] < FH and abs(int(top[x1]) - int(np.median(top[x:x1]))) <= tol:
            x1 += 1
        if x1 - x >= min_px:
            runs.append((x, x1, int(np.median(top[x:x1]))))
        x = x1
    return runs


# ======================================================================== free sheets
def free_pieces(sheet_id: str, min_px: int = 1500) -> list:
    """The separate things of a free sheet as (crop RGBA, box), left to right."""
    img = keyed(sheet_id)
    out = []
    for mask, box in V.separate(img[..., 3], min_px=min_px):
        x0, y0, x1, y1 = box
        crop = (img * mask[..., None])[y0:y1, x0:x1]
        out.append((crop, box))
    return out


def on_canvas(crop: np.ndarray, w_m: float, h_m: float, w_cv: float, h_cv: float, mode: str = "base") -> np.ndarray:
    """A free piece at `w_m` x `h_m` metres on a canvas of `w_cv` x `h_cv` metres: standing on the
    canvas's bottom edge (`base`), hanging from its top (`top`) or filling it (`fill`), centred."""
    W, H = int(round(w_cv * PX)), int(round(h_cv * PX))
    small = A.resize(crop, w_m * PX, h_m * PX)
    canvas = C.new(H, W)
    x = (W - small.shape[1]) // 2
    y = H - small.shape[0] if mode == "base" else 0 if mode == "top" else (H - small.shape[0]) // 2
    canvas[max(0, y):y + small.shape[0], max(0, x):x + small.shape[1]] = small[max(0, -y):H - y, max(0, -x):W - x]
    return canvas


def seamless(strip: np.ndarray, period_px: int, over_px: int, seed: int, vertical: bool = False) -> np.ndarray:
    """`aikit.wrap` across x, or (vertical) down y."""
    if vertical:
        t = np.transpose(strip, (1, 0, 2))
        return np.transpose(A.wrap(t, period_px, over_px, seed=seed, hard_from=0), (1, 0, 2)).copy()
    return A.wrap(strip, period_px, over_px, seed=seed, hard_from=0)


def course_px(img: np.ndarray, box=None) -> float:
    """The height of a stone course: the strongest period (15-90 px) of the mortar lines, from
    the autocorrelation of a masonry area's row profile (dark horizontal joints)."""
    x0, y0, x1, y1 = box if box else (0, 0, img.shape[1], img.shape[0])
    part = img[y0:y1, x0:x1]
    m = part[..., 3] > 0.9
    l = lum(part)
    hp = l - C.blur(l, 12)
    prof = np.array([hp[y][m[y]].mean() if m[y].sum() > 10 else 0.0 for y in range(part.shape[0])])
    prof -= prof.mean()
    ac = np.correlate(prof, prof, mode="full")[len(prof) - 1:]
    ac /= max(ac[0], 1e-6)
    lags = np.arange(15, min(90, len(ac) - 1))
    return float(lags[int(np.argmax(ac[lags]))])


# ======================================================================== the district's walk
def moss_top(img: np.ndarray) -> np.ndarray:
    """The first row of moss (green, light) in each column, -1 where none: what a fighter stands
    on. Stakes, merlons and bark rising above a top are not moss, so they do not lift it."""
    r, g, b = img[..., 0], img[..., 1], img[..., 2]
    moss = (img[..., 3] > 0.5) & (g > r + 0.05) & (g > b - 0.05) & (lum(img) > 0.3)
    return np.where(moss.any(axis=0), moss.argmax(axis=0), -1)


def ground_moss_top(img: np.ndarray) -> np.ndarray:
    """`moss_top` of the LOWEST solid run in each column: the ground's moss under a floating
    ledge, not the ledge's. Where a stump joins a ledge to the ground the run reaches the ledge's
    cap; the district's data bridges those columns (`ground_line`)."""
    solid = img[..., 3] > 0.5
    r, g, b = img[..., 0], img[..., 1], img[..., 2]
    moss = solid & (g > r + 0.05) & (g > b - 0.05) & (lum(img) > 0.3)
    out = np.full(img.shape[1], -1)
    for x in range(img.shape[1]):
        ys = np.nonzero(solid[:, x])[0]
        if not len(ys):
            continue
        y = int(ys.max())
        while y > 0 and solid[y - 1, x]:
            y -= 1
        m = np.nonzero(moss[y:, x])[0]
        if len(m):
            out[x] = y + int(m[0])
    return out


def simplify(points, tol: float) -> list:
    """Ramer-Douglas-Peucker on [(x, y), ...]."""
    if len(points) < 3:
        return list(points)
    (x0, y0), (x1, y1) = points[0], points[-1]
    dx, dy = x1 - x0, y1 - y0
    n = math.hypot(dx, dy) or 1e-9
    d = [abs(dy * (x - x0) - dx * (y - y0)) / n for x, y in points[1:-1]]
    i = int(np.argmax(d)) + 1
    if d[i - 1] <= tol:
        return [points[0], points[-1]]
    return simplify(points[:i + 1], tol)[:-1] + simplify(points[i:], tol)


def ground_line(walk: np.ndarray, mt: np.ndarray, spans, skip, sink: float) -> np.ndarray:
    """The walking line of the ground, per column (frame rows, NaN where there is no ground): the
    moss's top plus the sink the fighters show, bridged straight across what stands on the ground
    (a ledge's stump, the dais, a post), smoothed, and only where the walk has paint under it."""
    line = np.full(FW, np.nan)
    for x0, x1 in spans:
        xs = np.arange(x0, min(x1, FW))
        good = np.array([mt[x] >= 0 and not any(a <= x < b for a, b in skip) for x in xs])
        if good.sum() < 4:
            continue
        vals = mt[xs[good]].astype(np.float64)
        k = 15
        pad = np.pad(vals, (k // 2, k // 2), mode="edge")
        vals = np.array([np.median(pad[i:i + k]) for i in range(len(vals))])
        line[xs] = np.interp(xs, xs[good], vals) + sink
    for x in range(FW):
        if np.isfinite(line[x]):
            y = int(round(line[x])) + 6
            if y >= FH or walk[y, x, 3] < 0.5:
                line[x] = np.nan
    # a gap under a metre between ground (a ragged drip of moss) is bridged, not a hole
    fin = np.nonzero(np.isfinite(line))[0]
    for a, b in zip(fin[:-1], fin[1:]):
        if 1 < b - a <= FPX:
            line[a:b + 1] = np.interp(np.arange(a, b + 1), [a, b], [line[a], line[b]])
    return line


def ledge_band(walk: np.ndarray, mt: np.ndarray, a: int, b: int, sink: float):
    """A ledge's walking line and the extent of its top: (row, xL, xR). The row is the moss's
    median top over the ledge's range plus the sink; the top runs along that row while it is paint."""
    tops = mt[a:b]
    row = float(np.median(tops[tops >= 0])) + sink
    y = int(round(row)) + 3
    solid = walk[y, :, 3] > 0.5
    mid = (a + b) // 2
    while not solid[mid] and mid < b:
        mid += 1
    xl, xr = mid, mid
    while xl > max(0, a - 40) and solid[xl - 1]:
        xl -= 1
    while xr < min(FW, b + 40) and solid[xr]:
        xr += 1
    return row, xl, xr


def law_top(name: str, cap: np.ndarray, below: np.ndarray, around: np.ndarray | None) -> str:
    """The standable top is the lightest thing around it: the cap's mean luminance against the
    95th percentile of its own paint below and of the concept around it (above and beside)."""
    def l95(px):
        return float(np.percentile(lum(px), 95)) if len(px) > 20 else float("nan")
    c = float(lum(cap).mean()) if len(cap) else float("nan")
    b = l95(below)
    a = l95(around) if around is not None else float("nan")
    ok = (c >= b - 0.02 or not np.isfinite(b)) and (c >= a - 0.02 or not np.isfinite(a))
    return f"{name:28s} cap {c:.2f} | its paint below p95 {b:.2f} | concept around p95 {a:.2f}  {'OK' if ok else 'LOW'}"


class District:
    """Everything cut from one district: its frame, its graded runs, its pieces (not yet written)."""

    def __init__(self, key: str):
        t = DISTRICTS[key]
        self.key, self.t, self.code = key, t, t["code"]
        self.concept = opaque(t["concept"])
        self.runs = {name: keyed(t[name]) for name in ("far", "middle", "near", "walk", "fore")}
        self.report = [f"== {t['area']} ({t['concept']})"]
        for name, img in self.runs.items():
            self.report.append(f"  key {t[name]:24s} {key_check(t[name], img)}")
        walk = self.runs["walk"]
        feet = [walking_line(self.concept, walk, box) for box in t["fighters"]]
        self.feet = feet
        self.sink = float(np.median([f - m for f, m in feet]))
        # grade every run to the concept where the concept shows it (nothing nearer in front)
        order = ("far", "middle", "near", "walk", "fore")
        self.graded = {}
        for i, name in enumerate(order):
            nearer = np.zeros((FH, FW), bool)
            for other in order[i + 1:]:
                nearer |= self.runs[other][..., 3] > 0.2
            vis = (self.runs[name][..., 3] > 0.95) & ~V.dilate(nearer, 6)
            g, gains = grade(self.runs[name], self.concept, vis)
            self.graded[name] = g
            self.report.append(f"  grade {name:6s} " + (" ".join(f"{'rgb'[c]} x{gn:.2f}{o:+.3f}" for c, (gn, o) in enumerate(gains))
                                                        if gains else "too little shown: kept as painted"))
        # the danger colour: repainted in every run but the castle's walk, whose banners are crimson
        for name in order:
            n = int(danger(self.graded[name]).sum())
            if name == "walk" and key == "castle":
                self.report.append(f"  danger {name:6s} {n} pink-leaning px kept (the banners, crimson by the lead's ruling)")
            else:
                done = repaint_danger(self.graded[name])
                self.report.append(f"  danger {name:6s} {done} px repainted to the colour around them")
        self.mt = ground_moss_top(self.graded["walk"])
        # the ground's walking line, per column; the map's h = 0 is that line under the first fighter
        skip = [(a, b) for _, a, b in t["ledges"]] + [(a, b) for a, b in t["standing"]]
        self.line = ground_line(self.graded["walk"], self.mt, t["ground_spans"], skip, self.sink)
        box = t["fighters"][0]
        under = self.line[(box[0] + box[2]) // 2]
        self.walk_y = float(round(under)) if np.isfinite(under) else float(feet[0][0])
        self.fr = Frame(self.walk_y)
        self.report.append(f"  walking line: fighters' feet at rows {[f for f, _ in feet]} on the walk's top {[m for _, m in feet]}"
                           f" (sunk {self.sink:.1f} px into the moss); the ground's line under the first is row {self.walk_y:.0f}:"
                           f" h = 0. Map bottom {self.fr.drop:g} m under it; the line is {self.fr.walk_m:g} m under the start screen's top")
        self.layer_pieces = []      # (tile, name, layer, canvas, size, at_m, subject, sheet, copies, fx)
        self.kit = []               # (tile, name, canvas, size, frame_m, subject, sheet, meta)
        self.platforms = []         # (tile, name, canvas, (w, h) m, (x_left_m, up_m), subject, sheet)
        self.extra = {}
        self._names = set()

    def unique(self, tile: str) -> str:
        """A tile id this district has not used yet (two pieces may want the same name)."""
        base, n = tile, 2
        while tile in self._names:
            tile, n = f"{base}_{n}", n + 1
        self._names.add(tile)
        return tile

    # ------------------------------------------------------------------ far layers
    def cut_layers(self):
        t, fr, code = self.t, self.fr, self.code
        for run, layer, what in (("far", "Far", "far view"), ("middle", "Middle", "middle distance"),
                                 ("fore", "Foreground", "foreground")):
            img = self.graded[run]
            parts = V.separate(img[..., 3], min_px=1500)
            for i, (mask, box) in enumerate(parts):
                x0, y0, x1, y1 = box
                tile = f"deco.{code}_{run}" + (f"_{i + 1}" if len(parts) > 1 else "")
                name = f"{t['area']} {layer}" + (f" {i + 1}" if len(parts) > 1 else "")
                piece = img * mask[..., None]
                if y0 <= 2:
                    piece = fade_edges_frame(piece, top=0.6)
                if run != "fore" and y1 < FH - 2:          # land at a distance dissolves into the mist, not a ruled line
                    piece = fade_edges_frame(piece, bottom=1.0)
                subject = f"{layer}: {recipe()['sheets'][t[run]]['what']}"
                if x0 <= 0.02 * FW and x1 >= 0.98 * FW:
                    canvas, top, size = band_tile(fr, piece, y0, y1, seed=hash_seed(tile))
                    self.layer_pieces.append((tile, name, layer, canvas, size, (0.0, top - fr.walk_m),
                                              subject + " Made to repeat every 34 m.", t[run], PERIOD_M, None))
                else:
                    canvas, (xm, ym), size = inplace(fr, piece, box, pad_m=0.25)
                    period = PERIOD_M if (x0 > 0.02 * FW and x1 < 0.98 * FW) else None
                    self.layer_pieces.append((tile, name, layer, canvas, size, (xm, ym - fr.walk_m), subject, t[run], period, None))

    # ------------------------------------------------------------------ near
    def cut_near(self):
        t, fr, code = self.t, self.fr, self.code
        img = self.graded["near"]
        parts = V.separate(img[..., 3], min_px=3000)
        names = t["near_names"]
        for i, (mask, box) in enumerate(parts):
            x0, y0, x1, y1 = box
            piece = img * mask[..., None]
            # a foot the run cut flat (what stood before it in the concept was painted out) dissolves
            low = np.where(mask.any(axis=0), FH - 1 - np.argmax(mask[::-1], axis=0), -1)
            cols = low[low >= 0]
            flat = len(cols) and (np.abs(cols - (y1 - 1)) <= 3).mean() > 0.3 and y1 < FH - 2
            piece = fade_edges_frame(piece, top=1.2 if y0 <= 2 else 0.0, right=1.0 if x1 >= FW - 2 else 0.0,
                                     bottom=0.6 if flat else 0.0)
            canvas, frame_m, size = kit_canvas(fr, piece, box)
            nm = names[i] if i < len(names) else f"near_{i + 1}"
            self.kit.append((self.unique(f"deco.{code}_{nm}"), f"{t['area']} {nm.replace('_', ' ').title()}", canvas, size, frame_m,
                             f"Near, in place: {recipe()['sheets'][t['near']]['what']}", t["near"], dict(layer="Near")))

    # ------------------------------------------------------------------ walk
    def cut_walk(self):
        t, fr, code, sink = self.t, self.fr, self.code, self.sink
        walk = self.graded["walk"].copy()
        mt, line = self.mt, self.line
        skip = [(a, b) for _, a, b in t["ledges"]] + [(a, b) for a, b in t["standing"]]
        # ledges: a platform tile whose sprite is the band its top lies on (its own moss, from the top down)
        ledges = []
        top_mt = moss_top(walk)
        for name, a, b in t["ledges"]:
            # a ledge shows a thin top, not the ground's deep three-quarter band: its line sits just in its moss
            row, xl, xr = ledge_band(walk, top_mt, a, b, min(sink, LEDGE_SINK_PX))
            band_px = LEDGE_BAND_M * FPX
            w_m = max(2.0, float(round((xr - xl) / FPX)))
            cx = (xl + xr) / 2.0
            only = np.zeros_like(walk)
            r0, r1 = int(math.floor(row)), int(math.ceil(row + band_px))
            only[r0:r1 + 3, xl:xr] = walk[r0:r1 + 3, xl:xr]          # 3 rows more than it hides: no seam
            fx0 = cx - w_m / 2.0 * FPX
            canvas = V.sample(only, fx0, row, fx0 + w_m * FPX, row + band_px, int(w_m * PX), int(LEDGE_BAND_M * PX))
            canvas = A.flatten_top(canvas)
            if (xr - xl) > w_m * FPX:
                canvas = fade_edges(canvas, left=0.06, right=0.06)
            C.pin_corners(canvas)
            walk[r0:r1 - 3, xl:xr] = 0.0              # the band is the platform's alone; the body starts under its last rows
            up = (self.walk_y - row) / FPX
            tile = f"platform.{code}_{name}"
            around = self.concept[max(0, r0 - 45):r0 - 8, xl:xr, :3].reshape(-1, 3)
            ah, as_, av = hsv(around[None])
            around = around[~((ah[0] < 60) & (as_[0] > 0.45) & (av[0] > 0.45))]      # not fire or lava light
            below = canvas[12:][canvas[12:, :, 3] > 0.9][:, :3]
            cap = canvas[:6][canvas[:6, :, 3] > 0.9][:, :3]
            verdict = law_top(tile, cap, below, around)
            if verdict.endswith("LOW"):
                # the house rule kept by code, as paint: the cap's own moss lifted by a gain on the band's
                # top rows, full over six rows and fading out over four more (a drawn line read as debug)
                target = max([float(np.percentile(lum(px), 95)) for px in (below, around) if len(px) > 20] + [0.0]) + 0.04
                ramp = np.r_[np.ones(6), np.linspace(1.0, 0.0, 6)[1:]][:, None, None].astype(np.float32)
                for _ in range(10):
                    c = float(lum(cap).mean())
                    if c >= target:
                        break
                    g = min(1.35, target / max(c, 1e-3))
                    canvas[:len(ramp), :, :3] = np.clip(canvas[:len(ramp), :, :3] * (1.0 + (g - 1.0) * ramp), 0.0, 1.0)
                    cap = canvas[:6][canvas[:6, :, 3] > 0.9][:, :3]
                verdict += " -> its moss lifted: " + law_top(tile, cap, below, around).split(tile, 1)[1].strip()
            self.report.append("  law  " + verdict)
            self.platforms.append((tile, f"{t['area']} {name.replace('_', ' ').title()}", canvas, (w_m, LEDGE_BAND_M),
                                   (fx0 / FPX, up), f"The walkable top of the {name.replace('_', ' ')} (one-way): the band of "
                                   "its own paint from its walking line down, cut from the Walk run.", t["walk"]))
            ledges.append(dict(tile=tile, leftMeters=round(fx0 / FPX, 4), widthMeters=w_m, upMeters=round(up, 4),
                               paintMeters=[round(xl / FPX, 3), round(xr / FPX, 3)]))
        self.extra["ledges"] = ledges
        # the ground's walking line, metres: x from the frame's left edge, up from the walking line
        spans = []
        x = 0
        while x < FW:
            if not np.isfinite(line[x]):
                x += 1
                continue
            x1 = x
            while x1 < FW and np.isfinite(line[x1]):
                x1 += 1
            pts = [(xx / FPX, (self.walk_y - line[xx]) / FPX) for xx in range(x, x1)] + [(x1 / FPX, (self.walk_y - line[x1 - 1]) / FPX)]
            spans.append([[round(px_, 3), round(py_, 3)] for px_, py_ in simplify(pts, 0.04)])
            x = x1
        self.extra["ground"] = spans
        # split what is left at the ground's walking line: in front of the fighters below it, behind above
        rows = np.arange(FH)[:, None]
        below = np.where(np.isfinite(line), rows >= line[None, :], False)
        front = walk * below[..., None]
        back = walk * (~below)[..., None]
        ground_cols = np.isfinite(line)
        # a band that crosses the frame (the castle's bridge) repeats every 34 m: its face, and the
        # fringe of moss above its walking line; what stands on it does not repeat
        if t["band_walk"]:
            fy = front[..., 3] > 0.3
            fy0 = float(np.nanmin(line))
            fy1 = float(np.nonzero(fy.any(axis=1))[0].max()) + 1
            canvas, top, size = band_tile(fr, front, fy0, fy1, seed=hash_seed(code + "front"), on_walk=True)
            self.kit.append((f"deco.{code}_bridge", f"{t['area']} Bridge", canvas, size, (0.0, top),
                             "The bridge's face below its walking line: big mossy stones, the post, three arches over the "
                             "lava; in front of the fighters. Made to repeat every 34 m.", t["walk"],
                             dict(layer="Front", module=True, periodMeters=PERIOD_M, copiesAt=[0.0, 34.0, 68.0, 102.0])))
            fringe_h = sink + 10.0
            fr_mask = np.where(np.isfinite(line), (rows >= line[None, :] - fringe_h) & (rows < line[None, :]), False)
            # columns where something stands on the bridge (the post, the dais): paint rises straight
            # from the fringe; under a floating ledge there is air between, and the fringe is the bridge's
            stands = np.zeros(FW, bool)
            for x in range(FW):
                if np.isfinite(line[x]):
                    y = int(round(line[x] - fringe_h))
                    stands[x] = (back[max(0, y - 24):max(0, y - 2), x, 3] > 0.5).mean() > 0.8
            standing = V.dilate(stands[None, :], 6)[0]
            fringe = back * (fr_mask & ~standing[None, :])[..., None]
            # where something stands on the bridge, the fringe is carried on from beside it
            runs, x = [], 0
            while x < FW:
                if standing[x]:
                    x1 = x
                    while x1 < FW and standing[x1]:
                        x1 += 1
                    runs.append((x, x1))
                    x = x1
                else:
                    x += 1
            for a, b in runs:
                for xx in range(a, b):
                    src = a - 1 - ((xx - a) % 40)
                    if src >= 0:
                        fringe[:, xx] = back[:, src] * fr_mask[:, src][:, None]
            canvas, top, size = band_tile(fr, fringe, fy0 - fringe_h - 2, fy0 + 2, seed=hash_seed(code + "fringe"), on_walk=True)
            self.kit.append((f"deco.{code}_bridge_back", f"{t['area']} Bridge Moss", canvas, size, (0.0, top),
                             "The moss of the bridge's top behind the fighters' feet (above the walking line). Repeats every 34 m.",
                             t["walk"], dict(layer="Back", module=True, periodMeters=PERIOD_M, copiesAt=[0.0, 34.0, 68.0, 102.0])))
            back = back * ~(fr_mask & ~standing[None, :])[..., None]
            front_parts = []
        else:
            front_parts = V.separate(front[..., 3], min_px=2000)
        for i, (mask, box) in enumerate(front_parts):
            piece = front * mask[..., None]
            if box[2] >= FW - 2:
                piece = fade_edges_frame(piece, right=1.5)
            canvas, frame_m, size = kit_canvas(fr, piece, box)
            nm = (f"bank_{i + 1}" if self.key == "mire" else "path" if len(front_parts) == 1 else f"front_{i + 1}")
            self.kit.append((self.unique(f"deco.{code}_{nm}"), f"{t['area']} {nm.replace('_', ' ').title()}", canvas, size, frame_m,
                             "The walk below its walking line, in front of the fighters: "
                             + recipe()["sheets"][t["walk"]]["what"], t["walk"], dict(layer="Front")))
        # what is left above the line: one piece per owner — a bank (the Mire: a bank and what stands on
        # it are one piece with two tops), else the ledge or the post it belongs to, else the walk's rest
        owners = {}
        spans = t["ground_spans"]
        for mask, box in V.separate(back[..., 3], min_px=300):
            x0, y0, x1, y1 = box
            cx = (x0 + x1) / 2.0
            if len(spans) > 1:
                owner = next((f"bank_{i + 1}_back" for i, (a, b) in enumerate(spans) if a <= cx < b), "back")
            else:
                owner = "back"
                share = 0.0
                for n, a, b in list(t["ledges"]) + [("post", a, b) for a, b in t["standing"]]:
                    ov = max(0, min(b, x1) - max(a, x0)) / max(1, x1 - x0)
                    if ov > max(share, 0.5):
                        owner, share = (n if n == "post" else f"{n}_body"), ov
            owners.setdefault(owner, np.zeros((FH, FW), bool))
            owners[owner] |= mask
        for owner, mask in sorted(owners.items(), key=lambda kv: np.nonzero(kv[1].any(axis=0))[0].min()):
            ys, xs = np.nonzero(mask)
            box = (int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1)
            canvas, frame_m, size = kit_canvas(fr, back * mask[..., None], box)
            self.kit.append((self.unique(f"deco.{code}_{owner}"), f"{t['area']} {owner.replace('_', ' ').title()}", canvas, size,
                             frame_m, "What the walk paints above its walking line, behind the fighters: the body of a "
                             "ledge under its walkable band, a stump, the moss behind the feet.", t["walk"], dict(layer="Back")))
        # the ground strip atlas: the cap is the walk's own band at the walking line
        self.walk_graded = self.graded["walk"]


def hash_seed(s: str) -> int:
    return C.seed_of(s) % 100000


def fade_edges_frame(img: np.ndarray, left=0.0, right=0.0, top=0.0, bottom=0.0) -> np.ndarray:
    """`fade_edges` for a frame-sized image: the fade runs inward from where the paint is cut
    (the frame's own edge), measured in metres of the frame."""
    out = img.copy()
    for amount, side in ((left, "l"), (right, "r"), (top, "t"), (bottom, "b")):
        n = int(round(amount * FPX))
        if n <= 0:
            continue
        ramp = C.smoothstep(0.0, 1.0, np.arange(n, dtype=np.float32) / n)
        if side == "l":
            out[:, :n, 3] *= ramp[None, :]
        elif side == "r":
            out[:, FW - n:, 3] *= ramp[::-1][None, :]
        elif side == "t":
            ys = np.nonzero(out[..., 3].max(axis=1) > 0.05)[0]
            y0 = int(ys.min()) if len(ys) else 0
            out[y0:y0 + n, :, 3] *= ramp[:, None]
        else:
            ys = np.nonzero(out[..., 3].max(axis=1) > 0.05)[0]
            y1 = int(ys.max()) + 1 if len(ys) else FH
            out[max(0, y1 - n):y1, :, 3] *= ramp[::-1][-(y1 - max(0, y1 - n)):, None]
    return out


# ======================================================================== the realm's one sky
def moon_of(img: np.ndarray):
    """(x, y, radius) of the green-tinged moon in a picture's top half: the brightest green disc,
    its edge where the radial profile falls half way to the sky around it."""
    l = lum(img)
    r_, g_, b_ = img[..., 0], img[..., 1], img[..., 2]
    pale_green = (g_ > b_ + 0.02) & (g_ > r_ + 0.05) & (l > 0.55)       # the moon; the ghosts are cyan
    mask = np.zeros(l.shape, np.float32)
    mask[:330] = pale_green[:330]
    blobs = V.separate(mask, min_px=200, step=2)
    _, (x0, y0, x1, y1) = max(blobs, key=lambda b: (b[1][2] - b[1][0]) * (b[1][3] - b[1][1]))
    return (x0 + x1) / 2.0, (y0 + y1) / 2.0, (x1 - x0 + y1 - y0) / 4.0


def build_sky(districts: dict):
    """The Sky plate without its moon (shared by the three districts) and the moon as a piece of
    light of its own, each graded row by row to the three concepts where they show sky."""
    sky = opaque(SKY)
    refs = []
    for d in districts.values():
        cover = np.zeros((FH, FW), bool)
        for img in d.runs.values():
            cover |= img[..., 3] > 0.2
        mx, my, mr = moon_of(d.concept)
        yy, xx = np.mgrid[0:FH, 0:FW]
        agree = np.abs(d.concept[..., :3] - sky[..., :3]).mean(axis=2) < 0.2
        vis = ~V.dilate(cover, 10) & agree & (np.hypot(xx - mx, yy - my) > mr * 3)
        refs.append((d.concept, vis))
    graded = grade_rows(sky, refs)
    mx, my, mr = moon_of(graded)
    yy, xx = np.mgrid[0:FH, 0:FW]
    rr = np.hypot(xx - mx, yy - my)
    ring = mr * 1.35                       # the moon carries its glow this far, fading out
    # the moon: the plate's own paint there, opaque over the disc, fading through its glow
    alpha = np.clip(1.0 - (rr - (mr + 2.0)) / (ring - mr - 2.0), 0.0, 1.0)
    alpha = C.smoothstep(0.0, 1.0, alpha)
    moon = np.dstack([graded[..., :3], alpha]).astype(np.float32)
    # the plate without it: the hole is filled with the plate's own clouds from beside it (a smooth
    # fill read as a blank patch where a district hangs its moon elsewhere), matched to the ring
    plate = graded.copy()
    hole = ring + 6.0
    dx = int(2.4 * hole) if mx + 3.4 * hole < FW else -int(2.4 * hole)
    donor = np.roll(graded, -dx, axis=1)
    edge = (rr > hole + 30) & (rr < hole + 60)
    shift = graded[..., :3][edge].mean(axis=0) - donor[..., :3][edge].mean(axis=0)
    w = C.smoothstep(hole + 30.0, hole - 30.0, rr)[..., None]
    plate[..., :3] = plate[..., :3] * (1 - w) + np.clip(donor[..., :3] + shift, 0, 1) * w
    top_rows = plate[:40, :, :3].reshape(-1, 3)
    canvas_hex = hexc(np.median(top_rows, axis=0))
    return dict(plate=plate, moon=moon, moon_at=(mx, my, mr), canvas=canvas_hex,
                concept_moons={k: moon_of(d.concept) for k, d in districts.items()})


# ======================================================================== free sheets
# Each free sheet's pieces, by where they lie on it (their middles, sheet px), and the size each is
# fitted to. A free sheet paints its pieces at whatever size fills its cell, so one scale per sheet
# would make a gravestone as tall as a tree: each piece is fitted to its in-place twin where a
# concept has one (the lantern pole: the Mire's, 5.97 m), else to the size the maps want.
FREE = {
    "KHC-KH-CASTLE-PIECES": {"battlement": (394, 748), "wall": (333, 250), "gateway": (897, 250),
                             "tower": (898, 703), "hoarding": (1415, 783), "cone_roof": (1447, 243)},
    "KHC-KH-GROUNDS": {"mud": (307, 487), "earth": (896, 487), "rock": (1485, 487)},
    "KHC-KH-LIQUIDS": {"swamp": (896, 155), "lava": (895, 365), "fall": (520, 724), "splash": (1147, 787)},
    "KHC-KH-PLATFORMS": {"limb": (899, 222), "planks": (896, 522), "root_step": (543, 807), "stone_ledge": (1436, 834)},
    "KHC-KH-WILD-PIECES": {"tree": (337, 347), "lantern": (216, 844), "mushrooms": (630, 903), "swamp_tree": (992, 374),
                           "gravestone": (1025, 854), "lily_pads": (1523, 910), "stump": (1551, 529)},
}
# The wall block's stone courses are 46 sheet px; the castle Near's great wall's are 22 frame px.
# At that scale the block is only 3.6 m, too little for a 4 m module with its 0.5 m overlap, so the
# masonry is drawn 1.24 times bigger than the Near wall's (courses 0.55 m against 0.44 m): the
# smallest scale a seamless 4 m module can be cut at. Every masonry piece of the sheet shares it.
WALL_COURSE_SHEET, WALL_COURSE_FRAME, WALL_M = 46.0, 22.0, 4.0
COURSE_SCALE = WALL_COURSE_FRAME / WALL_COURSE_SHEET * PX / FPX          # game px per sheet px, matched
CASTLE_SCALE = (WALL_M * PX + 34) / (389 - 16)                          # the 4 m module's: the block is 394 x 389 px
WILD = {  # piece: (district, size in metres: ("h", v) or ("w", v), what it is)
    "tree": ("wood", ("h", 12.0), "A whole crooked dead tree with no face: picture, it does not block."),
    "swamp_tree": ("mire", ("h", 11.0), "A dead swamp tree hung with grey moss, standing in reeds."),
    "stump": ("wood", ("h", 2.4), "A broken hollow stump."),
    "lantern": ("wood", ("h", 5.97), "A carved pumpkin lantern hung from a crooked pole (scenery: lit orange)."),
    "mushrooms": ("wood", ("h", 1.2), "A clump of pale mushrooms."),
    "gravestone": ("wood", ("h", 1.6), "An old gravestone with a cross, moss at its foot."),
    "lily_pads": ("mire", ("w", 3.6), "Lily pads on the black water."),
}
PLATS = {  # piece: (district, size, what)
    "limb": ("wood", ("w", 10.0), "a long mossy limb"),
    "planks": ("mire", ("w", 10.0), "a rotten plank walk on posts"),
    "root_step": ("wood", ("w", 4.0), "a mossy root step"),
    "stone_ledge": ("castle", ("w", 3.0), "a mossy stone ledge"),
}


def sheet_named(sheet_id: str) -> dict:
    """The named pieces of a free sheet: each name takes the piece whose middle is nearest."""
    found = free_pieces(sheet_id)
    out = {}
    for name, (cx, cy) in FREE[sheet_id].items():
        best = min(found, key=lambda p: (((p[1][0] + p[1][2]) / 2 - cx) ** 2 + ((p[1][1] + p[1][3]) / 2 - cy) ** 2))
        out[name] = best
    return out


def fit(crop: np.ndarray, size) -> np.ndarray:
    """A crop resized to ("h", metres) or ("w", metres), aspect kept."""
    side, metres = size
    s = metres * PX / (crop.shape[0] if side == "h" else crop.shape[1])
    return A.resize(crop, crop.shape[1] * s, crop.shape[0] * s)


def walk_top_row(img: np.ndarray, frac=(0.2, 0.8)) -> int:
    """The walkable top of a platform piece: the median first-paint row over its middle columns."""
    top = top_profile_any(img[..., 3])
    w = img.shape[1]
    mid = top[int(w * frac[0]):int(w * frac[1])]
    return int(np.median(mid[mid < img.shape[0]]))


def top_profile_any(alpha: np.ndarray) -> np.ndarray:
    solid = alpha > 0.5
    return np.where(solid.any(axis=0), solid.argmax(axis=0), alpha.shape[0])


def platform_from(img: np.ndarray, h_m: float | None = None, flatten_tol: int = 14, frac=(0.2, 0.8)) -> np.ndarray:
    """A platform piece cut at its walkable top: rows above the top go (twigs, stakes), columns
    whose top lies within `flatten_tol` px of it are slid up onto it (one straight walking line),
    and the canvas is whole metres tall."""
    row = walk_top_row(img, frac)
    out = img[row:].copy()
    top = top_profile_any(out[..., 3])
    for x in range(out.shape[1]):
        t = int(top[x])
        if 0 < t <= flatten_tol:
            out[:out.shape[0] - t, x] = out[t:, x]
            out[out.shape[0] - t:, x] = 0.0
    h = int(round((h_m or math.ceil(out.shape[0] / PX - 0.05)) * PX))
    canvas = C.new(h, out.shape[1])
    canvas[:min(h, out.shape[0])] = out[:h]
    return canvas


def cross(a: np.ndarray, b: np.ndarray) -> np.ndarray:
    """`a` turning into `b` from left to right (premultiplied), same shape."""
    n = a.shape[1]
    t = C.smoothstep(0.0, 1.0, np.linspace(0.0, 1.0, n, dtype=np.float32))[None, :, None]
    aa, ba = a[..., 3:4] * (1 - t), b[..., 3:4] * t
    al = aa + ba
    rgb = (a[..., :3] * aa + b[..., :3] * ba) / np.maximum(al, 1e-4)
    return np.dstack([rgb, al[..., 0]]).astype(np.float32)


def modules(img: np.ndarray, seed: int, ov_px: int = 24) -> dict:
    """A long platform (a limb, a plank walk) as pieces that join to any length: two middles A
    and B (2 m each, one 4 m strip made seamless), a left end that leads into A, and two right
    ends — `r` after B, `ra` after A. So L + (A B)* + (A ra | r) is seamless, any length L+2n+R."""
    W = img.shape[1]
    P, half = 4 * PX, 2 * PX
    xa = (W - P) // 2 - 8                                   # the strip, from the limb's middle
    strip = img[:, xa:xa + P + ov_px]
    S = seamless(strip, P, ov_px, seed)
    left = img[:, :xa]
    right = img[:, xa + P:]
    lw = int(math.ceil(left.shape[1] / PX)) * PX
    rw = int(math.ceil(right.shape[1] / PX)) * PX
    L = C.new(img.shape[0], lw)
    L[:, lw - left.shape[1]:] = left
    L[:, lw - ov_px:] = cross(L[:, lw - ov_px:], S[:, P - ov_px:P])
    R = C.new(img.shape[0], rw)
    R[:, :right.shape[1]] = right
    Ra = R.copy()
    R[:, :ov_px] = cross(S[:, :ov_px], R[:, :ov_px])
    Ra[:, :ov_px] = cross(S[:, half:half + ov_px], Ra[:, :ov_px])
    return {"l": L, "a": S[:, :half].copy(), "b": S[:, half:P].copy(), "r": R, "ra": Ra}


def body_texture(crop: np.ndarray, scale: float, seed: int, calm: float = 0.85) -> np.ndarray:
    """A deep material from a slab or a wall block: `aikit.slab_atlas`'s body, 4 cells x 1 cell
    (512 x 128 px), seamless both ways; its detail calmed a little (it repeats every 2 m down)."""
    inset = 12
    crop = crop[inset:-inset, inset:-inset]
    small = A.resize(crop, crop.shape[1] * scale, crop.shape[0] * scale)
    h, w = small.shape[:2]
    P = 512 if w >= 512 + 48 else 256
    need_h = 128 + 40
    if w < P + 48 or h < need_h:
        raise ValueError(f"body source {w}x{h} too small for a {P}-px period")
    y0, x0 = (h - need_h) // 2, (w - (P + 48)) // 2
    t = seamless(small[y0:y0 + need_h, x0:x0 + P + 48], P, 48, seed)
    t = seamless(t, 128, 40, seed + 1, vertical=True)
    if P == 256:
        t = np.concatenate([t, t], axis=1)
    mean = t[..., :3].reshape(-1, 3).mean(axis=0)
    t[..., :3] = np.clip(mean + (t[..., :3] - mean) * calm, 0.0, 1.0)
    t[..., 3] = 1.0
    return t.astype(np.float32)


def ground_atlas(d: "District", body: np.ndarray, seed: int):
    """The district's ground as a layered strip atlas: its cap is the Walk run's own band from the
    walking line down (a straight cut, the lightest band), over `body`. The cap must stay lighter
    than the body: the body is darkened until it is (`law_top`)."""
    walk, line = d.walk_graded, d.line
    # every column whose ground lies on the walking line; what stands on the ground (a stump, the
    # dais) stands above the line, so under the line the walk is ground there too
    cols = [x for x in range(FW) if np.isfinite(line[x]) and abs(line[x] - d.walk_y) <= 4.5]
    y0 = int(round(d.walk_y))
    # the body takes the colours of the walk's own face (what the concept shows under the cap)
    face = walk[y0 + int(0.4 * FPX):y0 + int(2.0 * FPX), cols]
    face = face[face[..., 3] > 0.95][:, :3]
    body = transfer(body, face, limits=(0.7, 1.2))
    mean = body[..., :3].reshape(-1, 3).mean(axis=0)
    body[..., :3] = np.clip(mean + (body[..., :3] - mean) * 0.7, 0.0, 1.0)
    slab = A.flatten_top(walk[y0:y0 + 80, cols])
    slab = slab[:, slab[:min(40, slab.shape[0]), :, 3].min(axis=0) > 0.5]      # columns solid through the cap
    for _ in range(6):
        atlas = A.slab_atlas(slab, body, seed=seed, shade=np.array(C.rgb(hexc(body[..., :3].reshape(-1, 3).mean(axis=0) * 0.55))),
                             reach=25, hard_from=40)
        cap = atlas[0:6, 0:16 * C.CELL]
        cap = cap[cap[..., 3] > 0.9][:, :3]
        deep = atlas[C.CELL:3 * C.CELL]
        deep = deep[deep[..., 3] > 0.9][:, :3]
        c, b = float(lum(cap).mean()), float(np.percentile(lum(deep), 95))
        if c >= b + 0.04:
            break
        body = body.copy()
        body[..., :3] *= max(0.6, (c - 0.06) / max(b, 1e-3))
    return atlas, body, (c, b, len(cols))


def lib(d: "District", tile: str, name: str, canvas: np.ndarray, subject: str, sheet: str, **meta):
    """A Library kit piece: not in the concept's frame; the map builder stands it where it wants."""
    size = (canvas.shape[1] / PX, canvas.shape[0] / PX)
    d.kit.append((tile, name, canvas, size, (0.0, -size[1]), subject, sheet, dict(layer="Library", **meta)))


def platform(d: "District", tile: str, name: str, canvas: np.ndarray, subject: str, sheet: str):
    """A one-way Platform tile: its walking line is its canvas's top row (RealmStyleBible §2.2)."""
    C.pin_corners(canvas)
    w_m, h_m = canvas.shape[1] / PX, canvas.shape[0] / PX
    share = float((canvas[:4, :, 3] > 0.5).any(axis=0).mean())
    if share < 0.25:
        raise ValueError(f"{tile}: its paint does not start on the canvas's top row (the walking line)")
    d.report.append(f"  plat {tile:28s} {w_m:g} x {h_m:g} m, its top row painted across {100 * share:.0f}% of its width")
    d.platforms.append((tile, name, canvas, (w_m, h_m), None, subject, sheet))


def stone_ref(img: np.ndarray) -> np.ndarray:
    """The stone of an in-place run: opaque pixels that are not fire or lava light."""
    h, s, v = hsv(img[..., :3])
    m = (img[..., 3] > 0.95) & ~((h < 60) & (s > 0.45) & (v > 0.45))
    return img[..., :3][m]


def feathered(img: np.ndarray, box, feather: int = 8) -> np.ndarray:
    """A rectangle of a run with its alpha fading over `feather` px at the box's edges: a window
    or a torch cut from a wall, to be laid on other masonry."""
    x0, y0, x1, y1 = box
    out = np.zeros_like(img)
    out[y0:y1, x0:x1] = img[y0:y1, x0:x1]
    yy, xx = np.mgrid[0:FH, 0:FW]
    d = np.minimum.reduce([xx - x0, x1 - 1 - xx, yy - y0, y1 - 1 - yy]).astype(np.float32)
    out[..., 3] *= np.clip(d / feather, 0.0, 1.0)
    return out


def build_free(ds: dict) -> dict:
    """The free sheets' pieces, fitted and added to their districts' kits; returns the bodies the
    grounds are laid over and what was repainted."""
    castle, mire, wood = ds["castle"], ds["mire"], ds["wood"]
    rep = castle.report
    # ---- the castle's building pieces (Tripo, on magenta): masonry carried to the Near's stone
    cp = sheet_named("KHC-KH-CASTLE-PIECES")
    ref = stone_ref(castle.graded["near"])
    pieces = {k: transfer(crop, ref) for k, (crop, _) in cp.items()}
    for k, img in pieces.items():
        n = repaint_danger(img)              # masonry is violet: only the vines' own hot pink goes
        rep.append(f"  free  castle piece {k:12s} {n} hot-pink px repainted")
    # the wall block: a 4 m module, seamless both ways (walls and towers of any size)
    wall = pieces["wall"][8:-8, 8:-8]
    small = A.resize(wall, wall.shape[1] * CASTLE_SCALE, wall.shape[0] * CASTLE_SCALE)
    m = int(WALL_M * PX)
    blk = seamless(small[:m + 32, :m + 32], m, 32, 3401)
    blk = seamless(blk, m, 32, 3402, vertical=True)
    blk[..., 3] = 1.0
    lib(castle, "deco.khc_wall_block", "Castle Wall Block", blk,
        "Castle masonry, a 4 m module seamless both ways: copies side by side and stacked make a wall or a tower of any "
        "size. Picture: a wall that must block gets a solid tagged `wall` under it.", "KHC-KH-CASTLE-PIECES",
        module=True, periodMeters=WALL_M, repeats="both")
    # the battlement strip: whole merlon bays, cut gap to gap, repeating sideways
    bat = A.resize(pieces["battlement"], pieces["battlement"].shape[1] * CASTLE_SCALE, pieces["battlement"].shape[0] * CASTLE_SCALE)
    head = bat[:int(bat.shape[0] * 0.35), :, 3].mean(axis=0) < 0.3
    gaps, start = [], None
    for x, g in enumerate(list(head) + [False]):
        if g and start is None:
            start = x
        elif not g and start is not None:
            if 0 < start and x < len(head) and x - start >= 3:
                gaps.append((start + x) / 2.0)
            start = None
    if len(gaps) >= 2:
        g0, g1 = gaps[0], gaps[-1]
    else:
        g0, g1 = 0.0, float(bat.shape[1])
    bw = max(2.0, even_up((g1 - g0) / PX - 0.5))
    strip = V.sample(bat, g0, 0, g1, bat.shape[0], int(bw * PX), bat.shape[0])
    canvas = C.new(int(even_up(strip.shape[0] / PX) * PX), strip.shape[1])
    canvas[canvas.shape[0] - strip.shape[0]:] = strip
    lib(castle, "deco.khc_battlement", "Castle Battlement", canvas,
        f"A battlement strip, {len(gaps) - 1 if len(gaps) >= 2 else 0} merlon bays cut gap to gap ({bw:g} m): copies side by "
        "side crown a wall of any length; its foot is the canvas's bottom.", "KHC-KH-CASTLE-PIECES",
        module=True, periodMeters=bw, repeats="x")
    rep.append(f"  free  masonry scale {CASTLE_SCALE:.3f} game px per sheet px ({CASTLE_SCALE / COURSE_SCALE:.2f} x the Near wall's courses)")
    rep.append(f"  free  battlement: merlon gaps at {[round(g) for g in gaps]} px -> module {bw:g} m")
    # gateway, tower, cone roof: whole pieces standing on their canvas's bottom edge
    gw = fit(pieces["gateway"], ("h", 6.0))
    lib(castle, "deco.khc_gateway", "Castle Gateway",
        on_canvas(gw, gw.shape[1] / PX, gw.shape[0] / PX, even_up(gw.shape[1] / PX), even_up(gw.shape[0] / PX)),
        "A stone gateway with an open round arch (the passage shows what is behind it).", "KHC-KH-CASTLE-PIECES")
    tw = fit(pieces["tower"], ("h", 12.0))
    lib(castle, "deco.khc_tower", "Castle Tower",
        on_canvas(tw, tw.shape[1] / PX, tw.shape[0] / PX, even_up(tw.shape[1] / PX), even_up(tw.shape[0] / PX)),
        "A tall narrow tower with a slate cone roof and a lit window: picture.", "KHC-KH-CASTLE-PIECES")
    cone = pieces["cone_roof"]
    base = cone[-12:, :, 3].max(axis=0) > 0.5
    base_w = float(base.sum()) or float(cone.shape[1])
    s = WALL_M * PX / base_w
    cone_s = A.resize(cone, cone.shape[1] * s, cone.shape[0] * s)
    cw = even_up(cone_s.shape[1] / PX)
    cc = C.new(int(even_up(cone_s.shape[0] / PX) * PX), int(cw * PX))
    bx = np.nonzero(cone_s[-12:, :, 3].max(axis=0) > 0.5)[0]
    x = int(round(cc.shape[1] / 2.0 - (bx.min() + bx.max()) / 2.0))
    C.over_img(cc, cone_s, x=x, y=cc.shape[0] - cone_s.shape[0])
    lib(castle, "deco.khc_cone_roof", "Castle Cone Roof", cc,
        "A slate cone roof with a crimson pennant: its eaves are 4 m wide, centred on the canvas, so it caps a tower of wall "
        "blocks one module wide.", "KHC-KH-CASTLE-PIECES")
    # the hoarding: a free-standing timber platform, its deck the walking line
    ho = platform_from(fit(pieces["hoarding"], ("w", 6.0)))
    platform(castle, "platform.khc_hoarding", "Castle Hoarding", ho,
             "A free-standing timber hoarding: its plank deck is the walking line (one-way), legs and braces under it.",
             "KHC-KH-CASTLE-PIECES")
    # ---- what the castle's Near run gives besides its in-place pieces: windows, torches, the spout
    nr = castle.graded["near"]
    for tile, name, box, what in (
            ("deco.khc_window", "Castle Window", (28, 188, 86, 294), "an arched window lit from inside"),
            ("deco.khc_window_slit", "Castle Arrow Slit", (1442, 234, 1476, 308), "a narrow lit arrow slit"),
            ("deco.khc_torch", "Castle Torch", (1558, 36, 1654, 178), "a torch burning in its iron bracket"),
            ("deco.khc_torch_b", "Castle Torch B", (1678, 412, 1792, 554), "a torch burning in its iron bracket"),
            ("deco.khc_spout", "Dragon Spout", (1576, 186, 1694, 364), "the dragon-head spout (its lava fall is a piece)")):
        piece = feathered(nr, box)
        canvas, _, _ = kit_canvas(castle.fr, piece, box)
        lib(castle, tile, name, canvas, f"Cut from the castle's great wall: {what}; its stone fades out at the edges so "
            "it lies on any masonry.", "KHC-KH-CASTLE-NEAR")
    # ---- the banners, from the Walk run: crimson cloth, its emblem's holes filled
    wk = castle.graded["walk"]
    h, s_, v = hsv(wk[..., :3])
    cloth = (wk[..., 3] > 0.5) & (s_ > 0.5) & ((h >= 322) | (h <= 4)) & (v > 0.2)
    cloth[int(castle.walk_y) - 12:] = False                  # the bridge's lava-lit stones are not cloth
    cloth = C.blur(cloth.astype(np.float32), 3) > 0.75       # an opening: pinkish stones beside it go
    cloth = C.blur(cloth.astype(np.float32), 3) > 0.05
    loose = (wk[..., 3] > 0.5) & (s_ > 0.28) & ((h >= 300) | (h <= 10)) & (v > 0.12)
    parts = sorted(V.separate(cloth.astype(np.float32), min_px=1500, step=1), key=lambda p: -p[0].sum())[:3]
    rep.append(f"  free  banners at {[p[1] for p in sorted(parts, key=lambda p: p[1][0])]}")
    for i, (mask, box) in enumerate(sorted(parts, key=lambda p: p[1][0])):
        x0, y0, x1, y1 = box
        y0 = max(0, y0 - 50)                                  # its muted top hangs higher than its lit cloth
        m = V.dilate(mask, 3)
        m[y0:y1, x0:x1] |= loose[y0:y1, x0:x1]
        inv = ~m[y0 - 2:y1 + 2, x0 - 2:x1 + 2]
        lab, n = A._label(inv)
        border = set(np.unique(np.r_[lab[0], lab[-1], lab[:, 0], lab[:, -1]])) - {0}
        holes = (lab > 0) & ~np.isin(lab, list(border))
        full = np.zeros((FH, FW), bool)
        full[y0:y1, x0:x1] = m[y0:y1, x0:x1]
        full[y0 - 2:y1 + 2, x0 - 2:x1 + 2] |= holes
        piece = wk * (C.blur(full.astype(np.float32), 1.0) > 0.5)[..., None]
        canvas, _, _ = kit_canvas(castle.fr, piece, (x0 - 2, y0 - 2, x1 + 2, y1 + 2))
        lib(castle, f"deco.khc_banner_{i + 1}", f"Castle Banner {i + 1}", canvas,
            "A tattered crimson banner with its dark emblem, cut from a ledge of the Walk run: hang it under a ledge or on a wall.",
            "KHC-KH-CASTLE-WALK")
    # ---- liquids
    lq = sheet_named("KHC-KH-LIQUIDS")
    deep_hex = {}
    refs = {}
    for key_, d, rows, warm in (("swamp", mire, (800, 1010), False), ("lava", castle, (740, 900), True)):
        cover = np.zeros((FH, FW), bool)
        for img in d.runs.values():
            cover |= img[..., 3] > 0.2
        m = ~V.dilate(cover, 4)
        m[:rows[0]] = False
        m[rows[1]:] = False
        if warm:
            hh, ss, vv = hsv(d.concept[..., :3])
            m &= (hh < 50) & (ss > 0.5) & (vv > 0.5)
        refs[key_] = d.concept[..., :3][m]
    for key_, d, code, seed in (("swamp", mire, "khm_water", 3501), ("lava", castle, "khc_lava", 3511)):
        crop = lq[key_][0]
        s = 1.5 * PX / crop.shape[0]
        img = A.resize(crop, crop.shape[1] * s, 1.5 * PX)
        P, ov = 8 * PX, PX
        x0 = (img.shape[1] - (P + ov)) // 2
        surf = seamless(img[:, x0:x0 + P + ov], P, ov, seed)
        deep_rgb = np.median(img[int(img.shape[0] * 0.55):][img[int(img.shape[0] * 0.55):, :, 3] > 0.9][:, :3], axis=0) * 0.85
        deep_hex[key_] = hexc(deep_rgb)
        deep = A.streaked(4, hexc(deep_rgb), [(hexc(deep_rgb * 0.82), 0.25), (hexc(np.clip(deep_rgb * 1.15, 0, 1)), 0.12)],
                          seed + 5, length=220.0, width=6.0)
        surf = transfer(surf, refs[key_], limits=(0.7, 1.4))        # what the concept shows of its water, its lava
        deep = transfer(deep, refs[key_], limits=(0.7, 1.4))
        deep[..., :3] *= 0.8
        module = np.concatenate([deep, deep], axis=0)[:4 * PX].copy()
        fade = surf.copy()
        n = int(0.3 * PX)
        fade[-n:, :, 3] *= np.linspace(1.0, 0.0, n, dtype=np.float32)[:, None]
        C.over_img(module, fade, x=0, y=0)
        fx = "sea top=0.02 drift=0.004 speed=0.25" if key_ == "lava" else "sea top=0.02 drift=0.003 speed=0.3"
        what = "lava: its crusted bright surface over a glowing body" if key_ == "lava" else "black swamp water: its rippled surface over the deep water"
        lib(d, f"deco.{code}", f"{d.t['area']} {'Lava' if key_ == 'lava' else 'Swamp Water'}", module,
            f"A strip of {what}, 8 m, repeating sideways; its surface is the canvas's top. Lives (WaterFx sea: a slow drift).",
            "KHC-KH-LIQUIDS", module=True, periodMeters=8.0, repeats="x", fx=fx)
        lib(d, f"deco.{code}_deep", f"{d.t['area']} {'Lava' if key_ == 'lava' else 'Water'} Depth", deep.copy(),
            "More of the same body, 8 x 2 m, seamless both ways: stack it under the strip for a deeper pool.",
            "KHC-KH-LIQUIDS", module=True, periodMeters=8.0, repeats="both", fx=fx)
    fall = fit(lq["fall"][0], ("w", 2.0))
    t0 = int(fall.shape[0] * 0.12)
    tex = seamless(fall[t0:t0 + 4 * PX + 48], 4 * PX, 48, 3521, vertical=True)       # 2 x 4 m, seamless down
    Hm = tex.shape[0]

    def shaped(rows, w0, w1, fade_foot=False):
        """The fall's texture between `rows` of its 4 m period, cut to a stream w0 m wide at its top and
        w1 m at its foot, its sides wobbling (periodic over the period, so the pieces meet) and feathered."""
        part = tex[rows[0]:rows[1]].copy()
        yy = np.arange(rows[0], rows[1], dtype=np.float32)
        t = (yy - rows[0]) / max(rows[1] - rows[0] - 1, 1)
        half = (w0 + (w1 - w0) * t) * PX / 2.0

        def wob(phase):
            return sum(a * np.sin(2.0 * np.pi * k * yy / Hm + phase * k) for k, a in ((1, 3.5), (2, 2.2), (5, 1.4), (9, 0.8)))
        cx = part.shape[1] / 2.0
        left, right = cx - half + wob(0.9), cx + half + wob(2.6)
        xx = np.arange(part.shape[1], dtype=np.float32)[None, :]
        a = C.smoothstep(left[:, None] - 3.0, left[:, None] + 3.0, xx) * (1.0 - C.smoothstep(right[:, None] - 3.0, right[:, None] + 3.0, xx))
        if fade_foot:
            a *= np.clip((rows[1] - yy - 4.0) / 28.0, 0.0, 1.0)[:, None]
        part[..., 3] *= a
        return part

    fx = "sea top=0 drift=0.006 speed=0.45"
    lib(castle, "deco.khc_lavafall_top", "Lava Fall Mouth", shaped((Hm // 2, Hm), 1.2, 1.35),
        "Where the lava leaves a spout's mouth: a stream 1.2 m wide, its sides ragged and soft. Hang it under "
        "`khc_spout_front`'s mouth; the middle stacks under it.", "KHC-KH-LIQUIDS", fx=fx, joins="khc_lavafall")
    lib(castle, "deco.khc_lavafall", "Lava Fall", shaped((0, Hm), 1.35, 1.35),
        "The falling lava, 2 x 4 m: a stream 1.35 m wide with ragged soft sides, seamless top to bottom: stack copies "
        "under the mouth. Lives (WaterFx sea).", "KHC-KH-LIQUIDS", module=True, periodMeters=4.0, repeats="y", fx=fx)
    lib(castle, "deco.khc_lavafall_foot", "Lava Fall Foot", shaped((0, Hm // 2), 1.35, 1.9, fade_foot=True),
        "The fall's last 2 m, widening to 1.9 m into the lava; lay `khc_splash` where it lands.", "KHC-KH-LIQUIDS", fx=fx)
    sp = fit(lq["splash"][0], ("w", 4.0))
    lib(castle, "deco.khc_splash", "Lava Splash", on_canvas(sp, 4.0, sp.shape[0] / PX, 4.0, even_up(sp.shape[0] / PX)),
        "Where the lava fall meets the lava: a splash of molten drops, its foot on the canvas's bottom. Breathes (WaterFx foam).",
        "KHC-KH-LIQUIDS", fx="foam drift=0.01")
    # the near water's mirror: the Mire's swamp water mirrors what stands above it, live
    gaps = mire.concept[820:980, :, :3][:, np.r_[740:790, 1610:1780]].reshape(-1, 3)
    tint = hexc(np.median(gaps, axis=0))
    lib(mire, "deco.khm_mirror", "Mire Water Mirror", np.ones((4 * PX, 8 * PX, 4), np.float32),
        "The near swamp water's mirror (WaterFx mirror): laid with its top on the waterline, on a front layer after the banks, "
        "it mirrors what the screen shows above the water.", "KHC-KH-MIRE-A", module=True, periodMeters=8.0, repeats="x",
        fx=f"mirror top=0 tint={tint} tint_amount=0.35 strength=0.6")
    rep.append(f"  free  liquids: swamp body {deep_hex['swamp']}, lava body {deep_hex['lava']} (before their grade to "
               f"the concepts' {len(refs['swamp'])} water and {len(refs['lava'])} lava px), mirror tint {tint}")
    # ---- platforms
    pl = sheet_named("KHC-KH-PLATFORMS")
    for key_, (dk, size, what) in PLATS.items():
        d = ds[dk]
        img = fit(pl[key_][0], size)
        n = repaint_danger(img, broad=True)
        d.report.append(f"  free  platform {key_:12s} {n} hot-pink px repainted")
        if key_ in ("limb", "planks"):
            mods = modules(platform_from(img), seed=hash_seed(key_))
            for part, canvas in mods.items():
                platform(d, f"platform.{d.code}_{key_}_{part}", f"{d.t['area']} {key_.title()} {part.upper()}", canvas,
                         f"{what.capitalize()}, as pieces that join to any length: L, then A B A B ..., then R after B or RA "
                         f"after A. This is part {part.upper()}; its top is the walking line (one-way).", "KHC-KH-PLATFORMS")
        else:
            frac = (0.38, 0.62) if key_ == "root_step" else (0.2, 0.8)          # a root arches: its crest is the step
            platform(d, f"platform.{d.code}_{key_}", f"{d.t['area']} {key_.replace('_', ' ').title()}", platform_from(img, frac=frac),
                     f"{what.capitalize()}: its top is the walking line (one-way).", "KHC-KH-PLATFORMS")
    # ---- the wood's and the mire's scenery
    wp = sheet_named("KHC-KH-WILD-PIECES")
    for key_, (dk, size, what) in WILD.items():
        d = ds[dk]
        img = fit(wp[key_][0], size)
        n = repaint_danger(img, broad=True)
        d.report.append(f"  free  scenery {key_:12s} {n} hot-pink px repainted")
        lib(d, f"deco.{d.code}_{key_}", f"{d.t['area']} {key_.replace('_', ' ').title()}",
            on_canvas(img, img.shape[1] / PX, img.shape[0] / PX, even_up(img.shape[1] / PX), even_up(img.shape[0] / PX)),
            what + " Stands on its canvas's bottom edge.", "KHC-KH-WILD-PIECES")
    # ---- the grounds' bodies
    gr = sheet_named("KHC-KH-GROUNDS")
    bodies = {}
    for key_, seed in (("mud", 3601), ("earth", 3611), ("rock", 3621)):
        crop = gr[key_][0].copy()
        repaint_danger(crop, broad=True)
        bodies[key_] = body_texture(crop, 0.62, seed)
    # the castle's body is its own masonry: the wall block (seamless both ways, 4 m) tiled twice
    # across, and wrapped down to the atlas's one-cell period
    wb = np.concatenate([blk, blk], axis=1)
    wb = seamless(np.concatenate([wb, wb], axis=0)[:128 + 40], 128, 40, 3631, vertical=True)
    wb[..., 3] = 1.0
    bodies["wall"] = wb
    return bodies


# ======================================================================== the Mire's back water
def back_water(d: "District") -> None:
    """The swamp reaching back from the banks' feet to the middle trees' feet, as the concept paints it:
    the concept's own water between rows 556 and 806, where nothing stands before it, and filled from
    the water around it where something does (the banks, the stumps, the vines, the ghosts, the fighters);
    made to repeat every 34 m and laid on a layer of its own just behind the Middle, at the Middle's
    parallax, so the trees' faded feet stand in it wherever the camera is."""
    c = d.concept
    y0, y1 = 556, 806
    cover = np.zeros((FH, FW), bool)
    for name in ("walk", "near", "fore"):
        cover |= d.runs[name][..., 3] > 0.2
    cover |= danger(c) | sprigs(c)
    cover |= (lum(c) > 0.55) & (c[..., 2] > c[..., 0] + 0.1)            # the ghosts: bright and cyan
    for x0, fy0, x1, fy1 in d.t["fighters"]:
        cover[fy0:fy1, x0:x1] = True
    img = np.zeros((FH, FW, 4), np.float32)
    img[y0:y1, :, :3] = c[y0:y1, :, :3]
    img[y0:y1, :, 3] = 1.0
    hole = np.zeros((FH, FW), bool)
    hole[y0:y1] = V.dilate(cover, 5)[y0:y1]
    V.fill_from_around(img, hole, radius=12.0, grow=True)
    n = int(0.8 * FPX)
    img[y0:y0 + n, :, 3] *= C.smoothstep(0.0, 1.0, np.linspace(0.0, 1.0, n, dtype=np.float32))[:, None]
    canvas, top, size = band_tile(d.fr, img, y0, y1, seed=hash_seed("khm_back_water"))
    d.layer_pieces.append(("deco.khm_back_water", "Mire Back Water", "Middle Water", canvas, size, (0.0, top - d.fr.walk_m),
                           "The swamp reaching back from the banks' feet to the middle trees' feet: the concept's own water, "
                           "filled where the banks, stumps, vines and ghosts stood before it; repeats every 34 m.",
                           d.t["concept"], PERIOD_M, "sea top=0.15 drift=0.002 speed=0.25"))
    d.report.append(f"  back water: concept rows {y0}-{y1}, {int(hole.sum())} px filled from the water around them")


# ======================================================================== the fine-grained sheets
# KingdomOfHorrorMaps.gdd §4.3: one family per sheet, every piece whole and large. Each piece, in reading
# order (rows top to bottom, left to right), takes a name and the size it is fitted to — ("h", m) its
# height, ("w", m) its width, ("fill", w, h) a block filled edge to edge — and how it sits on its canvas
# ("base": it stands on the bottom edge; "top": it hangs from the top edge; "center"). A walkable top
# (`deck`) records its line under the canvas's top (`topMeters`); a spout records its mouth (`mouthMeters`).
VARIANTS = {
    "KHC-KH-WOOD-TREES": ("wood", [("tree_2", ("h", 13.0)), ("tree_3", ("h", 9.5)), ("tree_4", ("h", 12.5))], "base",
                          "A crooked dead tree of the wood, no face: picture, it does not block."),
    "KHC-KH-WOOD-TREES-B": ("wood", [(f"tree_{i}", ("h", hh)) for i, hh in zip(range(5, 11), (10.5, 9.0, 11.5, 8.5, 10.0, 12.0))],
                            "base", "A crooked dead tree of the wood, no face: picture, it does not block."),
    "KHC-KH-MIRE-TREES": ("mire", [("swamp_tree_2", ("h", 12.0)), ("swamp_tree_3", ("h", 6.5)), ("swamp_tree_4", ("h", 10.5))],
                          "base", "A dead swamp tree hung with moss: picture."),
    "KHC-KH-MIRE-TREES-B": ("mire", [(f"swamp_tree_{i}", ("h", hh)) for i, hh in zip(range(5, 11), (8.0, 7.0, 6.5, 8.5, 7.5, 9.0))],
                            "base", "A dead swamp tree standing in the water, its foot a level waterline: picture."),
    "KHC-KH-MIRE-STONES": ("mire", [(f"stone_{i}", ("h", hh)) for i, hh in zip(range(1, 7), (2.2, 1.6, 1.4, 2.0, 1.8, 1.5))],
                           "base", "A mossy stone or stump standing in the water, its foot a level waterline.", "deck"),
    "KHC-KH-MIRE-REEDS": ("mire", [("reeds_1", ("h", 2.8)), ("reeds_2", ("h", 2.3)), ("reeds_3", ("h", 1.8)),
                                   ("flat_stone", ("w", 2.6)), ("low_rock", ("w", 2.4))], "base",
                          "The mire's water's edge: reeds and cattails, a flat mossy stone, a low mossy rock."),
    "KHC-KH-MIRE-PLANTS": ("mire", [("mushrooms_2", ("h", 1.4)), ("mushrooms_3", ("h", 0.8)), ("lily_flower", ("w", 2.6)),
                                    ("swamp_grass", ("h", 1.6)), ("hanging_moss", ("h", 2.4))], "base",
                           "Small swamp plants: mushrooms, lily pads with a white flower, swamp grass, hanging moss."),
    "KHC-KH-STUMPS": ("wood", [("stump_2", ("h", 2.4)), ("stump_3", ("h", 1.4)), ("log", ("w", 3.6)), ("root_arch", ("w", 3.6))],
                      "base", "The wood's floor: a stump with mushrooms, a split stump, a fallen log, an arch of roots."),
    "KHC-KH-GRAVES": ("wood", [(f"grave_{i}", ("h", hh)) for i, hh in zip(range(2, 7), (1.6, 2.0, 1.1, 1.6, 1.8))], "base",
                      "A blank gravestone, crooked and mossy."),
    "KHC-KH-GRAVES-B": ("wood", [(f"grave_{i}", ("h", hh)) for i, hh in zip(range(7, 13), (1.6, 1.4, 1.8, 1.5, 1.7, 1.3))],
                        "base", "A blank grave marker, crooked and mossy."),
    "KHC-KH-LANTERNS": ("wood", [("lantern_2", ("h", 6.0)), ("lantern_3", ("h", 5.0)), ("lantern_iron", ("h", 2.6)),
                                 ("candles", ("h", 1.1))], "base", "A warm light of the wood, lit orange (scenery)."),
    "KHC-KH-CASTLE-WALLS": ("castle", [(f"wall_block_{i}", ("fill", 4.0, 4.0)) for i in range(2, 8)], "fill",
                            "A variant of the wall block, 4 x 4 m (plain, cracked, mossy, a vent, a ring, stones missing): laid "
                            "here and there over a wall of `khc_wall_block`, its edges feathered into it."),
    "KHC-KH-CASTLE-WINDOWS": ("castle", [("window_arch", ("h", 2.8)), ("window_round", ("h", 1.8)), ("window_slit_b", ("h", 2.0)),
                                         ("window_barred", ("h", 1.6)), ("window_shutter", ("h", 2.2))], "center",
                              "A castle window in its stone frame, lit orange from inside."),
    "KHC-KH-CASTLE-HANGINGS": ("castle", [("banner_4", ("h", 4.6)), ("banner_5", ("h", 3.4)), ("torch_c", ("h", 2.3)),
                                          ("torch_d", ("h", 1.8)), ("chain", ("h", 4.0))], "top",
                               "What hangs on the castle's walls: a crimson banner, a wall torch, an iron chain with a hook."),
    "KHC-KH-CASTLE-FIRE": ("castle", [("spout_side", ("h", 2.8)), ("spout_front", ("h", 2.8)), ("cauldron_chains", ("h", 7.5)),
                                      ("brazier", ("h", 1.8))], "base",
                           "The castle's fire: a dragon-head spout (side, front; its mouth pours a lava fall), the cauldron "
                           "of lava on three chains, a brazier."),
    "KHC-KH-CASTLE-BRIDGE": ("castle", [("bridge_section", ("w", 8.0)), ("bridge_pier", ("h", 5.0)), ("balcony", ("w", 3.0))],
                             "base", "Stone to cross the lava and stand on: a bridge section (one arch, paved mossy top; "
                             "repeats sideways), its end pier, a balcony on corbels.", "deck"),
    "KHC-KH-CASTLE-KEEP": ("castle", [("keep", ("h", 22.0)), ("corner_turret", ("h", 12.0))], "base",
                           "The castle's big buildings: the keep with its cone roofs, a round corner turret."),
}


def reading_order(parts: list, h: int) -> list:
    rows: list = []
    for item in sorted(parts, key=lambda p: (p[1][1] + p[1][3]) / 2):
        cy = (item[1][1] + item[1][3]) / 2
        if rows and abs(cy - rows[-1][0]) < h / 5:
            rows[-1][1].append(item)
        else:
            rows.append([cy, [item]])
    return [it for _, row in rows for it in sorted(row, key=lambda p: p[1][0])]


def deck_row(img: np.ndarray, share: float = 0.7) -> int:
    """The walkable top of a piece: the first row painted across `share` of its painted width (a
    railed deck: 0.9, so the rail's gaps between its posts keep it from counting)."""
    a = img[..., 3] > 0.5
    cols = np.nonzero(a.any(axis=0))[0]
    if not len(cols):
        return 0
    span = cols.max() - cols.min() + 1
    for y in range(a.shape[0]):
        if a[y].sum() >= share * span:
            return y
    return 0


def build_variants(ds: dict) -> None:
    for sheet, spec in VARIANTS.items():
        dk, names, mode, what = spec[:4]
        deck = len(spec) > 4 and spec[4] == "deck"
        d = ds[dk]
        parts = reading_order(free_pieces(sheet, min_px=1200), FH)
        if len(parts) != len(names):
            raise SystemExit(f"{sheet}: {len(parts)} pieces on the sheet, {len(names)} named")
        changed = 0
        for (crop, box), (name, size) in zip(parts, names):
            crop = crop.copy()
            changed += repaint_danger(crop, broad=(dk != "castle"))
            if size[0] == "fill":
                img = A.resize(crop, size[1] * PX, size[2] * PX)
                img[..., 3] = np.clip(img[..., 3] * 1.04, 0.0, 1.0)
                img = fade_edges(img, 0.1, 0.1, 0.1, 0.1)
                canvas = img
            else:
                img = fit(crop, size)
                w, h = img.shape[1] / PX, img.shape[0] / PX
                canvas = on_canvas(img, w, h, even_up(w), even_up(h), mode)
            meta = {}
            railed = name in ("bridge_section", "balcony")
            if deck or name in ("bridge_pier",):
                meta["topMeters"] = round(deck_row(canvas, 0.9 if railed else 0.7) / PX, 3)
            if name == "bridge_section":
                # the bridge parted at its deck, as a walk is: its face before the fighters, its parapet behind
                r = deck_row(canvas, 0.9)
                face = canvas[r:]
                fc = C.new(int(even_up(face.shape[0] / PX) * PX), canvas.shape[1])
                fc[:face.shape[0]] = face
                lib(d, "deco.khc_bridge_face", "Castle Bridge Face", fc, "The bridge section from its deck down (paved "
                    "mossy top, one arch): laid in front of the fighters, its top on the walking line.", sheet,
                    variantOf=sheet, topMeters=0.0)
                par = canvas[:r + 3]
                ph = int(even_up(par.shape[0] / PX) * PX)
                pc = C.new(ph, canvas.shape[1])
                pc[ph - par.shape[0]:] = par
                lib(d, "deco.khc_bridge_parapet", "Castle Bridge Parapet", pc, "The bridge section's parapet above its "
                    "deck: laid behind the fighters, its foot 3 px under the walking line.", sheet, variantOf=sheet,
                    footMeters=round(3 / PX, 3))
            if name.startswith("spout"):
                hh, ss, vv = hsv(canvas[..., :3])
                warm = (canvas[..., 3] > 0.5) & (hh < 50) & (ss > 0.5) & (vv > 0.5)
                ys, xs = np.nonzero(warm)
                if len(xs):
                    meta["mouthMeters"] = [round(float(xs.mean()) / PX, 3), round(float(ys.max() + 1) / PX, 3)]
            lib(d, f"deco.{d.code}_{name}", f"{d.t['area']} {name.replace('_', ' ').title()}", canvas,
                what, sheet, variantOf=sheet, **meta)
        d.report.append(f"  variants {sheet:24s} {len(parts)} pieces, {changed} hot-pink px repainted")


# ======================================================================== writing
def write_deco_twin(d: "District", tile, name, canvas, size, subject, sheet) -> str:
    """The same picture as a Decoration tile (no collider): what a map's dressing lays over a greybox's
    one-way (`deco.<code>_<name>` for `platform.<code>_<name>`), so the art adds no collider."""
    did = "deco." + tile.split(".", 1)[1]
    stem = did.replace(".", "_")
    path = C.TILES_ROOT / REALM / "Decoration" / f"{stem}.png"
    path.parent.mkdir(parents=True, exist_ok=True)
    C.to_pil(canvas).save(path, optimize=True)
    w, h = int(round(size[0])), int(round(size[1]))
    C.write_manifest(path, did, name + " (picture)", "Decoration", w, h,
                     f"Kingdom of Horror, {d.t['what']}. SUBJECT: {subject} The picture alone: no collider (its top is "
                     f"{tile}'s walking line).", extra=dict(provenance(sheet), cellMeters=1, tileSet=d.t["set"], kit=d.t["area"]))
    top = canvas[:4][canvas[:4, :, 3] > 0.5][:, :3]
    colour = hexc(np.median(top, axis=0)) if len(top) else "#8FBF8F"
    return f'yield return RealmTiles.Deco(Set, Dir, "{did}", "{name} (picture)", {w}, {h}, "{colour}", "{stem}");'


def write_platform(d: "District", tile, name, canvas, size, subject, sheet) -> str:
    stem = tile.replace(".", "_")
    path = C.TILES_ROOT / REALM / "Platform" / f"{stem}.png"
    path.parent.mkdir(parents=True, exist_ok=True)
    C.to_pil(canvas).save(path, optimize=True)
    w, h = int(round(size[0])), int(round(size[1]))
    C.write_manifest(path, tile, name, "Platform", w, h, f"Kingdom of Horror, {d.t['what']}. SUBJECT: {subject}",
                     extra=dict(provenance(sheet), cellMeters=1, tileSet=d.t["set"], kit=d.t["area"]))
    top = canvas[:4][canvas[:4, :, 3] > 0.5][:, :3]
    colour = hexc(np.median(top, axis=0)) if len(top) else "#8FBF8F"
    return f'yield return RealmTiles.Platform(Set, Dir, "{tile}", "{name}", {w}, {h}, "{colour}", "{stem}");'


def write_slope(d: "District", spec: dict, atlas: np.ndarray, colour: str) -> str:
    """A ramp block of the ground (`RealmStyleBible.md` §2.3a): 4 x 4 m, its top rising one cell in two across
    its upper half over two solid rows, the cap sheared up the ramp; the shape of the realm's old ramp block, so
    a map's ramp is swapped cell for cell (`vk_grounds.slope_block`)."""
    import vk_grounds as G
    sl = spec["slope"]
    block = G.slope_block(atlas, spec["seed"] + 20)
    stem = sl["id"].replace(".", "_")
    path = C.save_fill(block, REALM, "Ground", stem)
    group = "terrain." + spec["id"].split(".", 1)[1]
    C.write_manifest(path, sl["id"], sl["name"], "Ground", 4, 4,
                     f"Kingdom of Horror, {d.t['what']}. SUBJECT: a block of the same ground whose top is a ramp rising to "
                     "the right, one cell in two, its cap sheared up the ramp; solid below. Joins end to end into one slope.",
                     autotile_group=group, extra=dict(provenance(d.t["walk"]), cellMeters=1, tileSet=spec.get("set", d.t["set"]),
                                                      kit=d.t["area"]))
    return (f'yield return RealmTiles.Slope(Set, Dir, "{sl["id"]}", "{sl["name"]}", run: 4, rise: 2, solidRows: 2, '
            f'"{colour}", "{stem}", "{group}");')


def write_ground(d: "District", spec: dict, atlas: np.ndarray, body: np.ndarray) -> str:
    stem = spec["id"].replace(".", "_")
    atlas_path = C.save_fill(atlas, REALM, "Ground", stem + "_atlas")
    path = C.save_fill(atlas[0:C.CELL, C.CELL:2 * C.CELL], REALM, "Ground", stem)
    group = "terrain." + spec["id"].split(".", 1)[1]
    C.write_manifest(path, spec["id"], spec["name"], "Ground", 1, 1,
                     f"Kingdom of Horror, {d.t['what']}. SUBJECT: the Walk run's own band from its walking line down "
                     f"(a straight cut: the pale moss cap, the lightest band) over a {spec['body']} body, seamless both ways.",
                     fill=True, autotile_group=group, autotile_kind="layered_hill_strip",
                     art_source="res://" + atlas_path.relative_to(C.REPO).as_posix(),
                     extra=dict(provenance(d.t["walk"]), autotileVariants=4, autotileSpan=2, tileSet=spec.get("set", d.t["set"]),
                                kit=d.t["area"]))
    colour = hexc(body[..., :3].reshape(-1, 3).mean(axis=0))
    set_ref = f"TileSets.{spec['set_const']}" if spec.get("set_const") else "Set"
    return f'yield return RealmTiles.Ground({set_ref}, Dir, "{spec["id"]}", "{spec["name"]}", "{colour}", "{stem}", "{group}");'


def clean_own(prefixes, folder: Path, keep: set):
    """Leave the old code-painted `kh` set alone: only this kit's own files are cleaned."""
    for f in sorted(folder.glob("*")):
        if f.is_file() and any(f.name.startswith(p) for p in prefixes) and f.name.split(".")[0] not in keep:
            f.unlink()


def build_all():
    ds = {k: District(k) for k in DISTRICTS}
    for d in ds.values():
        d.cut_layers()
        d.cut_near()
        d.cut_walk()
    for d in ds.values():
        if d.t.get("back_water"):
            back_water(d)
    sky = build_sky(ds)
    bodies = build_free(ds)
    build_variants(ds)
    grounds = {}
    for d in ds.values():
        for gk in ("ground", "ground_b"):
            spec = d.t.get(gk)
            if not spec:
                continue
            atlas, body, (c, b, n) = ground_atlas(d, bodies[spec["body"]], spec["seed"])
            grounds[spec["id"]] = (d, spec, atlas, body)
            d.report.append(f"  law  {spec['id']:28s} cap {c:.2f} | body p95 {b:.2f}  {'OK' if c >= b + 0.04 else 'LOW'}"
                            f"  ({n} columns of the walk's band, over the {spec['body']} body)")
    return ds, sky, grounds


def export(ds, sky, grounds) -> dict:
    out = {}
    castle = ds["castle"]
    # the realm's one sky: its own set, laid by every district's Sky layer
    sb = B.Backdrop(REALM, SET, CODE, "KingdomOfHorrorSkyTileSet", castle.fr.walk_m, sky["canvas"], provenance=provenance, area="Sky")
    sb.layer("Sky", 0.02)
    fr = castle.fr
    # the plate's margins are its own clouds reflected, not its edge rows stretched: a tall map's camera
    # rises far enough (the sky moves 0.04 of it) to see above the plate's top
    ext, side = 360, 240
    plate_ext = np.pad(sky["plate"], ((ext, 0), (side, side), (0, 0)), mode="reflect")
    pxm, pym = -2.0, half_down(-3.0, fr.walk_m)
    plate_size = (40.0, even_up(VIEW_H + 3.0 - pym))
    plate_c = V.sample(plate_ext, pxm * FPX + side, fr.frame_y(pym) + ext, (pxm + plate_size[0]) * FPX + side,
                       fr.frame_y(pym + plate_size[1]) + ext, int(plate_size[0] * PX), int(plate_size[1] * PX), edge=True)
    sb.piece("deco.khs_sky", "Hollow Castle Sky", "Sky", plate_c, plate_size, (pxm, pym - fr.walk_m),
             "The realm's night sky without its moon: violet clouds lit green from the moon, mist low down. One plate for "
             "the three districts.", SKY, density=32)
    mx, my, mr = sky["moon_at"]
    R = mr * 1.4
    moon_c, (mxm, mym), moon_size = inplace(fr, sky["moon"], (mx - R, my - R, mx + R, my + R), pad_m=0.1)
    moon_off = (mx / FPX - mxm, fr.screen_y(my) - mym)
    sb.piece("deco.khs_moon", "Hollow Castle Moon", "Sky", moon_c, moon_size, (mxm, mym - fr.walk_m),
             "The green-tinged full moon and its glow, lifted out of the sky plate so each district hangs it where its "
             "concept does.", SKY)
    sb.export("Kingdom of Horror's night sky, dark fairy-tale gouache: one plate for the realm (KHC-KH-CASTLE-SKY), cut by "
              "Tools/realm_art/kh_kit.py.")
    out["sky"] = dict(plate=plate_size, moon=moon_size, canvas=sky["canvas"],
                      moons={k: [round(v, 1) for v in m] for k, m in sky["concept_moons"].items()})
    for key, d in ds.items():
        t, fr = d.t, d.fr
        bd = B.Backdrop(REALM, t["set"], CODE, t["cls"], fr.walk_m, sky["canvas"], provenance=provenance, area=t["area"],
                        set_const=t["set_const"])
        for name, px, front in LAYERS:
            if name == "Middle" and t.get("back_water"):
                bd.layer("Middle Water", px)                  # the Mire's water reaching back, under the middle trees
            bd.layer(name, px, front=front)
        copies = {}
        for tile, name, layer, canvas, size, at_m, subject, sheet, period, fx in d.layer_pieces:
            bd.piece(tile, name, layer, canvas, size, at_m, subject, sheet, fx=fx)
            if period:
                copies[tile] = period
        for tile, name, canvas, size, frame_m, subject, sheet, meta in d.kit:
            meta = dict(meta)
            fx = meta.pop("fx", None)
            bd.kit_piece(tile, name, canvas, size, frame_m, subject, sheet, fx=fx, **meta)
        keep = set()
        keep_deco = set()
        for tile, name, canvas, size, place, subject, sheet in d.platforms:
            bd.extra_defs.append(write_platform(d, tile, name, canvas, size, subject, sheet))
            bd.extra_defs.append(write_deco_twin(d, tile, name, canvas, size, subject, sheet))
            keep.add(tile.replace(".", "_"))
            keep_deco.add("deco_" + tile.split(".", 1)[1])
        clean_own((f"deco_{d.code}_",), C.TILES_ROOT / REALM / "Decoration", keep_deco)
        for gid, (gd, spec, atlas, body) in grounds.items():
            if gd is d:
                bd.extra_defs.append(write_ground(d, spec, atlas, body))
                keep.update({gid.replace(".", "_"), gid.replace(".", "_") + "_atlas"})
                if spec.get("slope"):
                    bd.extra_defs.append(write_slope(d, spec, atlas, hexc(body[..., :3].reshape(-1, 3).mean(axis=0))))
                    keep.add(spec["slope"]["id"].replace(".", "_"))
        clean_own((f"platform_{d.code}_",), C.TILES_ROOT / REALM / "Platform", keep)
        clean_own((f"ground_{d.code}_",), C.TILES_ROOT / REALM / "Ground", keep)
        cx, cy, _ = sky["concept_moons"][key]
        bd.extra.update(dict(
            frame=dict(walkRow=d.walk_y, sinkPx=d.sink, dropMeters=fr.drop, walkMeters=fr.walk_m, framePxPerMeter=FPX,
                       note="x from the concept frame's left edge; up from the walking line (h); the map's bottom is dropMeters under it"),
            moonCentreMeters=[round(cx / FPX, 3), round(fr.screen_y(cy), 3)],
            **d.extra))
        data = bd.export(f"Kingdom of Horror, {t['what']}, dark fairy-tale gouache under a green-tinged moon: one run per "
                         f"standard layer from the concept {t['concept']} (GPT Image 2.5), cut by Tools/realm_art/kh_kit.py.")
        # the shared sky and the moon where this concept hangs it; repeating far pieces' copies
        for layer in data["layers"]:
            if layer["name"] == "Sky":
                layer["pieces"] = [dict(tile="deco.khs_sky", sizeMeters=list(plate_size), atMeters=[pxm, pym - fr.walk_m]),
                                   dict(tile="deco.khs_moon", sizeMeters=list(moon_size),
                                        atMeters=[round(cx / FPX - moon_off[0], 3), round(fr.screen_y(cy) - moon_off[1] - fr.walk_m, 3)])]
            extra = []
            for p in layer["pieces"]:
                if p["tile"] in copies:
                    extra += [dict(p, atMeters=[p["atMeters"][0] + copies[p["tile"]] * k, p["atMeters"][1]]) for k in range(1, 5)]
            layer["pieces"] += extra
        path = bd.folder / "backdrop.json"
        path.write_text(json.dumps(data, indent=1, ensure_ascii=False) + "\n", encoding="utf-8")
        out[key] = dict(layers=[(l["name"], len(l["pieces"])) for l in data["layers"]], kit=len(data["kit"]),
                        platforms=len(d.platforms))
    return out


# ======================================================================== looking
def contact_sheet(items, title: str, path: Path, ppm: int = 16, width: int = 2400):
    """Every piece on a dark ground at one scale (ppm px per metre), its id and size beneath."""
    try:
        font = ImageFont.truetype("/System/Library/Fonts/Helvetica.ttc", 15)
        big = ImageFont.truetype("/System/Library/Fonts/Helvetica.ttc", 24)
    except OSError:
        font = big = ImageFont.load_default()
    placed, x, y, row_h = [], 16, 56, 0
    for tid, img, size in items:
        w, h = max(1, int(round(size[0] * ppm))), max(1, int(round(size[1] * ppm)))
        if x + max(w, 150) > width - 16:
            x, y, row_h = 16, y + row_h + 44, 0
        placed.append((tid, img, size, x, y, w, h))
        x += max(w, 150) + 18
        row_h = max(row_h, h)
    H = y + row_h + 50
    sheet = Image.new("RGB", (width, H), (22, 20, 28))
    d = ImageDraw.Draw(sheet)
    d.text((16, 14), title, fill=(235, 225, 240), font=big)
    for tid, img, size, x, y, w, h in placed:
        d.rectangle([x - 1, y - 1, x + w, y + h], outline=(60, 56, 72))
        im = C.to_pil(np.clip(img, 0, 1)).resize((w, h), Image.LANCZOS)
        sheet.paste(im, (x, y), im)
        d.text((x, y + h + 4), tid.split(".", 1)[1], fill=(225, 215, 230), font=font)
        d.text((x, y + h + 21), f"{size[0]:g} x {size[1]:g} m", fill=(150, 140, 160), font=font)
    path.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(path, quality=88)
    return path


def sheets(ds, sky, grounds, out_dir: Path) -> list:
    written = []
    for key, d in ds.items():
        items = [(t, c, s) for t, _, _, c, s, *_ in d.layer_pieces]
        items += [(t, c, s) for t, _, c, s, _, _, _, m in d.kit if m.get("layer") != "Library"]
        items += [(t, c, s) for t, _, c, s, *_ in d.platforms if not any(t.endswith(x) for x in ("_l", "_a", "_b", "_r", "_ra"))
                  and t.split(".")[1].count("_") >= 1 and any(t.endswith(n) for n, *_ in d.t["ledges"])]
        for gid, (gd, spec, atlas, body) in grounds.items():
            if gd is d:
                items.append((gid + " (atlas)", atlas, (atlas.shape[1] / PX, atlas.shape[0] / PX)))
        written.append(contact_sheet(items, f"Kingdom of Horror kit - {d.t['area']}: layers, in-place kit, ledges, ground "
                                            f"({len(items)} pieces, 16 px per metre)", out_dir / f"kit_{key}.jpg"))
    items = [("deco.khs_sky", sky["plate"], (FW / FPX, FH / FPX))]
    for d in ds.values():
        items += [(t, c, s) for t, _, c, s, _, _, _, m in d.kit if m.get("layer") == "Library"]
        items += [(t, c, s) for t, _, c, s, *_ in d.platforms if not any(t.endswith(n) for n, *_ in d.t["ledges"])]
    written.append(contact_sheet(items, "Kingdom of Horror kit - the library: modules, liquids, platforms, scenery, "
                                        "castle pieces (16 px per metre)", out_dir / "kit_library.jpg", ppm=24))
    return written


def main(argv):
    ds, sky, grounds = build_all()
    for d in ds.values():
        print("\n".join(d.report))
    print(f"== Sky: canvas {sky['canvas']}, plate moon at {[round(v) for v in sky['moon_at']]}, concepts' moons "
          + ", ".join(f"{k} {[round(v) for v in m]}" for k, m in sky["concept_moons"].items()))
    if "--export" in argv:
        print(json.dumps(export(ds, sky, grounds), indent=1))
    if "--sheet" in argv:
        for p in sheets(ds, sky, grounds, Path(argv[argv.index("--sheet") + 1])):
            print("sheet:", p)


if __name__ == "__main__":
    main(sys.argv[1:])
