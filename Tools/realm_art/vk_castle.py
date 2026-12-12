#!/usr/bin/env python3
"""Vanilla Castle's sea wall — the approved concept VKC-VK-CASTLE-A, separated and made a kit.

The owner's method (2026-11-28): a concept is reviewed, then the image model separates it into
its components, every feature of the background on its own so that each can have its own
parallax. This is the recipe for the castle concept, and the worked example of the rules
`Docs/Art/RealmRepaintPipeline.md` §10 sets for every realm:

**The frame.** Every in-place sheet (`vk_castle_prompts.json`) keeps the concept's 1792 x 1024
frame, so a piece's place in the sheet IS its place on the opening screen. The frame is one
screen, 36 m wide, so it is painted at 49.8 px per metre; the walking line is where the
concept's fighters stand (row 720), six metres above the map's bottom edge. Code resamples
every piece to 64 px per metre.

**Three kinds of piece.**
* *Far pieces* (sky, sun, clouds, far range, sea, islet, boats, headland, sea stack, rocks):
  each on its own parallax layer of the area's layer set (`backdrop.py`), cut where it was
  painted, on a canvas of whole even metres whose corner lies on the half-metre lattice the
  map kit can place exactly. A plate the camera can slide past (sky, sea, rocks) is made
  periodic (`aikit.wrap`) and laid wider than the screen.
* *Kit pieces* (parallax 1: the parapet, the arcade, the gatehouse, the tower, the wall
  beside it, the potted tree): what the fighters stand among. Anything that repeats is a
  MODULE — a whole number of its own features (9 merlon bays, 3 arches) cut from the sheet
  between two like points, stretched to whole metres (under 2 %), made seamless and rolled
  so that, laid from the map's left edge, it falls where the concept painted it. The rest
  are single pieces placed by the map builder in map coordinates.
* *Tiles that play* (the walk's ground, the ledges): a strip atlas cut from the walk's own
  floor (its light near band is the cap; the walking line is straight because it is a cut),
  and one-way platforms whose sprite is the very band of the building they lie on, so the
  collider and the painted top are the same line.

**Agreement.** Pieces from different sheets are graded to the concept where the concept
shows them (gain and offset per channel; row by row for the sky and the sea), so a far piece
painted from the plate keeps the concept's colours, not the plate's drift.

Usage:  /opt/homebrew/bin/python3 Tools/realm_art/vk_castle.py [--sheet out.png] [--src DIR]
"""

from __future__ import annotations

import json
import math
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter

import aikit as A
import backdrop as B
import common as C

REALM, SET, AREA = "VanillaKingdom", "vk", "Castle"
CLASS = "VanillaKingdomCastleTileSet"
RECIPE = Path(__file__).with_name("vk_castle_prompts.json")
CONCEPT = "VKC-VK-CASTLE-A"
CANVAS = "#F4A89F"                       # vanilla pink: the sky's top, the map's canvas

# ------------------------------------------------------------------------- the frame
FW, FH = 1792, 1024                      # every in-place sheet
FPX = FW / B.VIEW_M[0]                   # 49.78 frame px per metre: the frame is one screen wide
WALK_Y = 720.0                           # the walking line in the frame: the concept's fighters' feet
DROP = 6.0                               # walking line -> the map's bottom edge, whole metres
WALK_M = B.VIEW_M[1] - DROP              # 14.25: the walking line on the start screen, from its top
PX = B.PX_PER_M                          # 64 px per metre in the game
FRAME_X0 = 2.0                           # the castle map puts the frame's left edge here (its west wall is 0-2 m)
CAP_M = 0.32                             # the walk's light near band: the ground's cap; the arcade starts under it

# The standard layers behind and before the fight, far to near: (name, parallax X, in front of
# the fighters). Near (the structure behind the fight), Battlefield (what is stood on) and Front
# (the walk's face) move with the ground and are the kit. A scene uses the layers it needs.
STANDARD_FAR = (("Sky", 0.02, False), ("Far", 0.06, False), ("Middle", 0.2, False), ("Foreground", 1.2, True))


def screen_y(py: float) -> float:
    """Frame row -> metres from the start screen's top."""
    return (py - WALK_Y) / FPX + WALK_M


def frame_y(m: float) -> float:
    """Metres from the start screen's top -> frame row."""
    return WALK_Y + (m - WALK_M) * FPX


def even_up(v: float) -> float:
    return 2.0 * math.ceil(v / 2.0 - 1e-6)


def half_down(v: float, base: float = 0.0) -> float:
    """The half-metre lattice through `base`, at or below v."""
    return base + 0.5 * math.floor((v - base) / 0.5 + 1e-6)


# --------------------------------------------------------------------------- sheets
def recipe():
    return json.loads(RECIPE.read_text(encoding="utf-8"))


def prompt(sheet_id: str) -> str:
    data = recipe()
    return data["sheets"][sheet_id]["prompt"].format(**data["blocks"])


def magenta(src: Path, sheet_id: str) -> np.ndarray:
    """A sheet keyed off magenta. The realm owns pinks and mauve: only the edge is despilled."""
    return A.key(A.load_rgb(src / f"{sheet_id}.png"), despill="edge")


def magenta_strict(src: Path, sheet_id: str) -> np.ndarray:
    """A sheet whose subject is itself pink — evening clouds with rose undersides, mauve far
    land — keyed by distance to pure magenta alone: the chroma matte read the clouds' own
    rose shading as background and left holes. Edge pixels are un-mixed from the magenta."""
    rgb = A.load_rgb(src / f"{sheet_id}.png")
    key = np.array([1.0, 0.0, 1.0], np.float32)
    dist = np.sqrt(((rgb - key) ** 2).sum(axis=2))
    alpha = C.smoothstep(0.30, 0.55, dist)
    # the model's edge pixels are a mix of the subject and the key: un-mix them
    a = np.maximum(alpha, 1e-3)[..., None]
    colour = np.clip((rgb - (1.0 - alpha)[..., None] * key) / a, 0.0, 1.0)
    colour = np.where(alpha[..., None] > 0.98, rgb, colour)
    # then pull in by two pixels only the edge that is still rose-magenta (a cloud's rim); a thin
    # dark stroke — a palm's trunk, a mast — is left whole (trimming every edge erased them)
    eroded = np.asarray(Image.fromarray((alpha * 255).astype(np.uint8)).filter(ImageFilter.MinFilter(5))).astype(np.float32) / 255.0
    rosy = (colour[..., 2] > colour[..., 1] + 0.02) & (colour[..., 0] > colour[..., 1] + 0.05)
    alpha = np.where(rosy, eroded, alpha)
    # magenta seen between dry strokes inside a thin streak is a hole, not paint
    hole = colour[..., 1] < 0.55 * np.minimum(colour[..., 0], colour[..., 2])
    alpha = np.where(hole, 0.0, alpha)
    return np.dstack([colour, alpha]).astype(np.float32)


def green(src: Path, sheet_id: str) -> np.ndarray:
    """A sheet keyed off chroma green (the near leaves: asked for magenta twice, the model
    painted dark foliage on black both times). A pixel greener than its red and blue by a
    wide margin is background; what green is left at an edge is pulled down to the brighter
    of the other two."""
    rgb = A.load_rgb(src / f"{sheet_id}.png")
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    excess = g - np.maximum(r, b)
    alpha = 1.0 - C.smoothstep(0.16, 0.40, excess)
    g2 = np.where(excess > 0.04, np.minimum(g, np.maximum(r, b) + 0.04), g)
    return np.dstack([r, g2, b, alpha]).astype(np.float32)


def opaque(src: Path, sheet_id: str) -> np.ndarray:
    rgb = A.load_rgb(src / f"{sheet_id}.png")
    return np.dstack([rgb, np.ones(rgb.shape[:2], np.float32)])


def sample(img: np.ndarray, fx0: float, fy0: float, fx1: float, fy1: float, ow: int, oh: int,
           edge: bool = False) -> np.ndarray:
    """The frame rectangle (fx0, fy0)-(fx1, fy1), which may run past the sheet, resampled to
    ow x oh in premultiplied alpha. Outside the sheet it is clear — or, with `edge`, the
    sheet's edge pixels carried on (for a plate)."""
    h, w = img.shape[:2]
    pad = int(math.ceil(max(0.0, -fx0, -fy0, fx1 - w, fy1 - h))) + 4
    padded = np.pad(img, ((pad, pad), (pad, pad), (0, 0)), mode="edge" if edge else "constant")
    pil = C.to_pil(padded).convert("RGBa")
    out = pil.resize((ow, oh), Image.LANCZOS, box=(fx0 + pad, fy0 + pad, fx1 + pad, fy1 + pad)).convert("RGBA")
    return np.asarray(out).astype(np.float32) / 255.0


def inplace(img: np.ndarray, box, edge: bool = False, pad_m: float = 0.0, min_size=(0.0, 0.0), origin: int = 0):
    """Cut an in-place piece onto a canvas of whole even metres whose top-left corner lies on
    the half-metre lattice the map kit places exactly (x from the screen's left edge; y
    through the walking line). `box` is in frame px; `origin` is where the frame's (0, 0)
    lies in `img` when the image has room around the frame. Returns (canvas, (x_m, y_m) of
    the corner on the start screen, (w_m, h_m))."""
    x0, y0, x1, y1 = box
    xm = half_down(x0 / FPX - pad_m)
    ym = half_down(screen_y(y0) - pad_m, WALK_M)
    wm = even_up(max(x1 / FPX + pad_m - xm, min_size[0]))
    hm = even_up(max(screen_y(y1) + pad_m - ym, min_size[1]))
    canvas = sample(img, xm * FPX + origin, frame_y(ym) + origin, (xm + wm) * FPX + origin, frame_y(ym + hm) + origin,
                    int(wm * PX), int(hm * PX), edge)
    return canvas, (xm, ym), (wm, hm)


def place_free(crop: np.ndarray, fx0: float, fy0: float, fw: float, fh: float, margin: int = 900):
    """A free piece (painted whole, not in place) scaled to fw x fh frame px with its corner
    at (fx0, fy0) of a frame that has `margin` px of room all round. Returns (image, margin)."""
    img = np.zeros((FH + 2 * margin, FW + 2 * margin, 4), np.float32)
    small = A.resize(crop, fw, fh)
    x, y = int(round(fx0)) + margin, int(round(fy0)) + margin
    img[y:y + small.shape[0], x:x + small.shape[1]] = small
    return img, margin


def alpha_box(alpha: np.ndarray, thr: float = 0.3):
    ys, xs = np.nonzero(alpha > thr)
    return int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1


def trim_foot(part: np.ndarray, sea: np.ndarray, frac: float = 0.12, tol: float = 0.07) -> int:
    """The water a run painted round a thing's foot: in the bottom `frac` of the thing only, a pixel
    whose colour is the sea's own there (the Sky plate, softened) goes, so the thing stands on its
    waterline. Only the foot: matching colours over a whole sheet took a cliff for sea, and
    subtracting one run from another took cream houses for a cream wall (the owner saw both)."""
    rows = np.nonzero((part[..., 3] > 0.5).any(axis=1))[0]
    if not len(rows):
        return 0
    y0 = int(rows.max() - frac * (rows.max() - rows.min()))
    sk = np.dstack([C.blur(sea[..., c], 6) for c in range(3)])
    im = np.dstack([C.blur(part[..., c], 1) for c in range(3)])
    water = (np.abs(im - sk).mean(axis=2) < tol) & (part[..., 3] > 0)
    water[:y0] = False
    part[..., 3] = np.where(water, 0.0, part[..., 3])
    return int(water.sum())


def fill_from_around(img: np.ndarray, holes: np.ndarray, radius: float = 10.0, grow: bool = False) -> None:
    """Paint `holes` from the paint around them (a normalised blur of the sheet's own colours),
    opaque where the surroundings are: the notch a nearer run's mast or sail leaves in a hillside's
    foot, seen only when the layers slide apart. `grow` fills a hole wider than the blur, ring by
    ring from its edge inward, and makes it all opaque (one blur leaves a big hole's middle empty)."""
    keep = (img[..., 3] > 0.5) & ~holes
    if not grow:
        k = keep.astype(np.float32)
        w = C.blur(k, radius)
        for ch in range(3):
            img[..., ch] = np.where(holes, C.blur(img[..., ch] * k, radius) / np.maximum(w, 1e-3), img[..., ch])
        img[..., 3] = np.where(holes, np.clip(w * 1.6, 0.0, 1.0), img[..., 3])
        return
    todo = holes.copy()
    rgb = img[..., :3].copy()
    for _ in range(400):
        if not todo.any():
            break
        k = keep.astype(np.float32)
        w = C.blur(k, radius)
        ring = todo & (w > 0.15)
        if not ring.any():
            break
        for ch in range(3):
            est = C.blur(rgb[..., ch] * k, radius) / np.maximum(w, 1e-3)
            rgb[..., ch] = np.where(ring, est, rgb[..., ch])
        keep |= ring
        todo &= ~ring
    filled = holes & ~todo
    img[..., :3] = np.where(filled[..., None], rgb, img[..., :3])
    img[..., 3] = np.where(filled, 1.0, img[..., 3])


def reflect(piece: np.ndarray, sea: np.ndarray, horizon_y: float, squash: float = 0.7, depth_m: float = 3.0,
            strength: float = 0.55, fade: float = 1.5, tint: float = 0.35):
    """The reflection of a thing standing in the water, in place, column by column: each column of
    the thing is mirrored down from its own lowest paint — an island about its rocky foot, the pier
    beside it about its posts' feet — squashed, fading with depth, tinted toward the sea's own
    colour under it. It is a piece of the same layer, so it moves with its thing at that layer's
    parallax (one mirror line on the screen cannot: a far island reflects about the horizon, a
    moored boat about a lower line). None for a thing that does not reach below the horizon."""
    solid = piece[..., 3] > 0.5
    has = solid.any(axis=0)
    if not has.any():
        return None
    low = np.where(has, FH - 1 - np.argmax(solid[::-1], axis=0), -1)
    cols = np.nonzero(has & (low > horizon_y + 3))[0]
    if not len(cols):
        return None
    depth = int(depth_m * FPX)
    out = np.zeros_like(piece)
    sk = np.dstack([C.blur(sea[..., c], 8) for c in range(3)])
    for r in range(1, depth):
        dst = low[cols] + r
        src = low[cols] - int(round(r / squash))
        ok = (dst < FH) & (src >= 0)
        c, d, s = cols[ok], dst[ok], src[ok]
        if not len(c):
            break
        k = (1.0 - r / depth) ** fade
        out[d, c, :3] = piece[s, c, :3] * (1 - tint) + sk[d, c, :3] * tint
        out[d, c, 3] = piece[s, c, 3] * strength * k
    return out


def separate(alpha: np.ndarray, min_px: int = 600, step: int = 4):
    """The separate things of a layer sheet as (mask, box), left to right: painted regions that
    do not touch (closer than ~2 * step px counts as touching). Unlike `aikit.objects` it never
    merges two things because their boxes overlap — a wide cloud's box covers everything under it."""
    h, w = alpha.shape
    hh, ww = h // step, w // step
    small = (alpha[:hh * step, :ww * step] > 0.3).reshape(hh, step, ww, step).any(axis=(1, 3))
    labels, count = A._label(A.K._dilate(small))
    out = []
    for i in range(1, count + 1):
        m = labels == i
        if (m & small).sum() * step * step < min_px:
            continue
        full = np.zeros((h, w), bool)
        full[:hh * step, :ww * step] = np.repeat(np.repeat(m, step, axis=0), step, axis=1)
        mask = full & (alpha > 0.02)
        ys, xs = np.nonzero(mask)
        out.append((mask, (int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1)))
    return sorted(out, key=lambda t: t[1][0])


def components(alpha: np.ndarray, min_px: int = 400):
    """Boxes of the separate pieces of an in-place sheet, left to right."""
    return sorted(A.objects(alpha, join=14, min_share=min_px / alpha.size), key=lambda b: b[0])


# --------------------------------------------------------------------------- grading
def grade(piece: np.ndarray, ref: np.ndarray, mask: np.ndarray, limits=(0.75, 1.35)) -> np.ndarray:
    """Carry a piece's colours onto the reference's where both show the same thing: per
    channel, the gain that matches the spread and the offset that matches the mean."""
    out = piece.copy()
    m = mask & (piece[..., 3] > 0.95)
    if m.sum() < 500:
        return out
    for c in range(3):
        p, r = piece[..., c][m], ref[..., c][m]
        gain = float(np.clip(r.std() / max(p.std(), 1e-3), *limits))
        off = float(r.mean() - gain * p.mean())
        out[..., c] = np.clip(piece[..., c] * gain + off, 0.0, 1.0)
    return out


def grade_rows(piece: np.ndarray, ref: np.ndarray, mask: np.ndarray, sigma: float = 18.0) -> np.ndarray:
    """A plate's vertical colour profile matched to the reference's, row by row (the median of
    each row where the reference shows it), smoothed so no band appears; rows the reference
    never shows take the nearest measured correction."""
    out = piece.copy()
    h = piece.shape[0]
    rows = np.arange(h)
    corr = np.full((h, 3), np.nan, np.float32)
    for y in range(h):
        m = mask[y] & (piece[y, :, 3] > 0.95)
        if m.sum() >= 40:
            corr[y] = np.median(ref[y][m][:, :3], axis=0) - np.median(piece[y][m][:, :3], axis=0)
    have = ~np.isnan(corr[:, 0])
    if have.sum() < 10:
        return out
    for c in range(3):
        corr[:, c] = np.interp(rows, rows[have], corr[have, c])
    k = np.exp(-0.5 * (np.arange(-3 * sigma, 3 * sigma + 1) / sigma) ** 2)
    k /= k.sum()
    for c in range(3):
        padded = np.pad(corr[:, c], (len(k) // 2, len(k) // 2), mode="edge")
        corr[:, c] = np.convolve(padded, k, mode="valid")[:h]
    out[..., :3] = np.clip(piece[..., :3] + corr[:, None, :], 0.0, 1.0)
    return out


def dilate(mask: np.ndarray, r: int) -> np.ndarray:
    return C.blur(mask.astype(np.float32), r) > 0.02


# --------------------------------------------------------------------------- modules
def module(img: np.ndarray, fx0: float, fx1: float, fy0: float, fy1: float, w_m: float, h_m: float,
           roll_m: float, seed: int, overlap_m: float = 1.0) -> np.ndarray:
    """A repeating piece of the frame: the band between two like points (fx0, fx1: pier to
    pier, gap to gap), stretched to `w_m` whole metres, made seamless and rolled by `roll_m`
    so its copies, laid from x = 0, fall where the frame painted them. The wrap cuts hard
    (stone overlaps stone, a soft blend would ghost)."""
    span = fx1 - fx0
    ov_src = overlap_m * span / w_m
    W, H, OV = int(round(w_m * PX)), int(round(h_m * PX)), int(round(overlap_m * PX))
    strip = sample(img, fx0, fy0, fx1 + ov_src, fy1, W + OV, H)
    tile = A.wrap(strip, W, OV, seed, hard_from=0)
    return np.roll(tile, int(round(roll_m * PX)), axis=1)


def roll_for(fx0: float, fx1: float, w_m: float) -> float:
    """The roll that lays a module cut from frame px fx0..fx1 back where it was painted, its
    copies starting at map x = 0 and the frame starting at FRAME_X0."""
    centre_m = (fx0 + fx1) / 2.0 / FPX
    return (centre_m + FRAME_X0 - w_m / 2.0) % w_m


def extrude_cone(img: np.ndarray, rows_up: int, slope: float, band: int = 70) -> np.ndarray:
    """A cone roof the frame cut off at its top, carried on upward: each new row is a row of
    the roof's top band (mirrored back and forth, so the tiles do not repeat in step) squeezed
    to the cone's width there, until the width comes to a point. `slope` is the width lost per
    row. Returns the image with `rows_up` rows added on top."""
    h, w = img.shape[:2]
    out = np.zeros((h + rows_up, w, 4), np.float32)
    out[rows_up:] = img
    solid = img[0, :, 3] > 0.5
    xs = np.nonzero(solid)[0]
    left, right = float(xs.min()), float(xs.max() + 1)
    centre, width0 = (left + right) / 2.0, right - left
    for k in range(1, rows_up + 1):
        width = width0 - slope * k
        if width < 2.0:
            break
        src_y = (k - 1) % (2 * band)
        src_y = src_y if src_y < band else 2 * band - 1 - src_y
        row = img[src_y:src_y + 1, int(left):int(right)]
        nw = max(1, int(round(width)))
        squeezed = A.resize(row, nw, 1)[0]
        x = int(round(centre - nw / 2.0))
        out[rows_up - k, x:x + nw] = squeezed
    return out


# ---------------------------------------------------------------------------- build
def provenance(sheet_id: str) -> dict:
    return {"source": sheet_id, "model": recipe()["model"], "concept": CONCEPT}


def build(src: Path):
    """The area's layer set and kit, and the tiles that play. Returns (backdrop, tiles, notes)."""
    concept = opaque(src, CONCEPT)
    walk = magenta(src, "VKC-VK-CASTLE-WALK")
    gate = magenta(src, "VKC-VK-CASTLE-GATE")
    props = magenta(src, "VKC-VK-CASTLE-PROPS")
    tower_b = magenta(src, "VKC-VK-CASTLE-TOWER-B")
    sky = opaque(src, "VKC-VK-CASTLE-SKY")
    clouds = magenta_strict(src, "VKC-VK-CASTLE-CLOUDS")
    far = magenta_strict(src, "VKC-VK-CASTLE-FAR")
    headland = magenta(src, "VKC-VK-CASTLE-HEADLAND")
    sea = opaque(src, "VKC-VK-CASTLE-SEA")                  # mostly sea: cut at the horizon, not keyed
    s_rgb = sea[..., :3]
    sea[..., 3] = 1.0 - ((s_rgb[..., 0] > 0.75) & (s_rgb[..., 2] > 0.75) & (s_rgb[..., 1] < 0.35))
    rocks = magenta(src, "VKC-VK-CASTLE-ROCKS")
    near = green(src, "VKC-VK-CASTLE-NEAR-C")

    # Where the concept shows its background: not the castle, not the near leaves.
    castle = (walk[..., 3] > 0.3) | (gate[..., 3] > 0.3) | (props[..., 3] > 0.3)
    castle[400:740, 1660:] = True                        # the wall beside the tower (not in place) and its plant
    castle[220:440, 1690:] = True
    castle[600:, :560] = True                            # the near leaves, bottom left and right
    castle[650:, 1440:] = True
    background = ~dilate(castle, 6)

    # The horizon: the sea sheet's top edge, column by column, away from the sun.
    sea_top = np.argmax(sea[..., 3] > 0.5, axis=0).astype(np.float32)
    cols = np.r_[0:1000, 1450:FW]
    horizon_y = float(np.median(sea_top[cols]))
    horizon_m = screen_y(horizon_y)

    bd = B.Backdrop(REALM, SET, "VK", CLASS, horizon_m, CANVAS, provenance=provenance, area=AREA)
    notes = {"horizonY": horizon_y, "horizonM": round(horizon_m, 3)}
    brief = ("Vanilla Castle's sea wall at golden hour, mid-century gouache: separated from the approved concept "
             "VKC-VK-CASTLE-A by GPT Image 2.5 (image-to-image), cut and standardised by Tools/realm_art/vk_castle.py.")

    def far_piece(tile, name, layer, img, box, subject, sheet, edge=False, pad_m=0.0, min_size=(0.0, 0.0)):
        canvas, (xm, ym), size = inplace(img, box, edge=edge, pad_m=pad_m, min_size=min_size)
        bd.piece(tile, name, layer, canvas, size, (xm, ym - horizon_m), subject, sheet)
        return canvas, (xm, ym), size

    # ---- layers, far to near (parallax X); the vertical parallax is the set's one PY
    # The standard layers (RealmRepaintPipeline.md §10): Canvas (the map's colour), Sky, Far,
    # Middle behind the fight; Near, Battlefield, Front at the fight (the kit, below); Foreground.
    for name, px, front in STANDARD_FAR:
        bd.layer(name, px, front=front)

    # -- the sky, with the sun lifted out of it
    others = np.zeros((FH, FW), bool)
    for sheet in (clouds, far, headland):
        others |= sheet[..., 3] > 0.2
    sky_visible = background & ~dilate(others, 8)
    sky_visible[int(horizon_y) - 4:] = False
    sky = grade_rows(sky, concept, sky_visible)
    lum = sky[..., :3] @ np.array([0.3, 0.59, 0.11], np.float32)
    sy0, sy1, sx0, sx1 = int(horizon_y) - 260, int(horizon_y) + 140, 1000, 1450
    window = lum[sy0:sy1, sx0:sx1]
    disc = C.smoothstep(window.max() - 0.075, window.max() - 0.035, window)
    sun = np.zeros((FH, FW, 4), np.float32)
    sun[sy0:sy1, sx0:sx1, :3] = sky[sy0:sy1, sx0:sx1, :3]
    sun[sy0:sy1, sx0:sx1, 3] = disc
    keep = 1.0 - C.blur(disc, 3)
    region = sky[sy0:sy1, sx0:sx1, :3]
    fill = np.dstack([C.blur(region[..., c] * keep, 40) for c in range(3)]) / np.maximum(C.blur(keep, 40), 1e-3)[..., None]
    sky_plate = sky.copy()
    sky_plate[sy0:sy1, sx0:sx1, :3] = region * keep[..., None] + fill * (1.0 - keep[..., None])
    far_piece("deco.vkc_sky", "Castle Sky", "Sky", sky_plate, (-1.0 * FPX, frame_y(-0.75), FW + 1.0 * FPX, horizon_y + 3 * FPX),
              "The evening sky alone: vanilla pink at the top through rose and peach to the apricot glow of the "
              "horizon, the sun's warm glow in it. No sun disc (a piece of its own), no cloud, no land.",
              "VKC-VK-CASTLE-SKY", edge=True)
    far_piece("deco.vkc_sun", "Castle Sun", "Sky", sun, alpha_box(sun[..., 3], 0.05),
              "The low sun: one cream disc. It sits on the horizon; the sea layer covers its lower half.",
              "VKC-VK-CASTLE-SKY", pad_m=0.25)

    # -- clouds: one piece (they never part at this distance), edges faded where the frame cut them
    cl = grade(clouds, concept, background & (clouds[..., 3] > 0.9))
    # the realm's clouds are cream, apricot and rose: never more blue than green. Paint blended
    # with the key between dry strokes is pulled back into that range (the far range keeps its mauve)
    cl[..., 2] = np.minimum(cl[..., 2], cl[..., 1] + 0.03)
    fade = np.ones(FW, np.float32)
    fade[:40] = np.linspace(0.0, 1.0, 40)
    fade[-40:] = np.linspace(1.0, 0.0, 40)
    cl[..., 3] *= fade[None, :]
    far_piece("deco.vkc_clouds", "Castle Clouds", "Far", cl, alpha_box(cl[..., 3]),
              "The evening clouds: a tall cream cumulus over the town and long high streaks to the right, "
              "apricot-pink undersides. Finished with dry-brushed edges where the frame cut them.",
              "VKC-VK-CASTLE-CLOUDS", pad_m=0.25)

    # -- the far things: one cut-out each, sorted into their layers by what they are
    fg = grade(far, concept, background & (far[..., 3] > 0.9))
    # The far things touch on the sheet (the range's foot runs into the islet), so they are
    # told apart by where they are, like a sheet's pieces in reading order.
    yy, xx = np.mgrid[0:FH, 0:FW]
    wl = horizon_y - 2                                       # the far waterline
    masks = {
        "range_a": (xx < 830) & (yy < wl) & (xx > 300),
        "range_b": (xx >= 1300),
        "boat_a": (xx >= 655) & (xx < 725) & (yy >= wl) & (yy < 490),
        "stack": (xx < 725) & (yy >= 480),
        "islet": ((xx >= 830) | ((xx >= 735) & (yy >= wl))) & (xx < 980) & (xx < 1300),
        "boat_b": (xx >= 980) & (xx < 1300),
    }
    named = {}
    for key, mk in masks.items():
        part = fg.copy()
        part[..., 3] *= mk
        if (part[..., 3] > 0.5).sum() > 150:
            named[key] = (part, alpha_box(part[..., 3]))
    notes["far"] = {k: v[1] for k, v in named.items()}
    named_boxes = {"range": [v for k, v in named.items() if k.startswith("range")],
                   "boats": [v for k, v in named.items() if k.startswith("boat")],
                   "islet": named.get("islet"), "stack": named.get("stack")}
    for i, (part, box) in enumerate(named_boxes["range"]):
        far_piece(f"deco.vkc_range_{'ab'[i]}", f"Far Range {'AB'[i]}", "Sky", part, box,
                  "A far mountain range in mauve-pink haze, its base one level waterline.", "VKC-VK-CASTLE-FAR", pad_m=0.25)
    standing = []                                            # what stands in the sea gets a reflection (below)
    part, box = named_boxes["islet"]
    far_piece("deco.vkc_lighthouse", "Lighthouse Islet", "Far", part, box,
              "The islet with the red-and-white striped lighthouse, its house and palms; base one level waterline.",
              "VKC-VK-CASTLE-FAR", pad_m=0.25)
    standing.append(("deco.vkc_lighthouse", "Lighthouse Islet", "Far", part))
    for i, (part, box) in enumerate(named_boxes["boats"]):
        far_piece(f"deco.vkc_boat_{'ab'[i]}", f"Sailing Boat {'AB'[i]}", "Far", part, box,
                  "A small sailing boat far out, cream sails, seen from the side.", "VKC-VK-CASTLE-FAR", pad_m=0.25)
        standing.append((f"deco.vkc_boat_{'ab'[i]}", f"Sailing Boat {'AB'[i]}", "Far", part))
    if named_boxes["stack"]:
        part, box = named_boxes["stack"]
        far_piece("deco.vkc_sea_stack", "Sea Stack", "Middle", part, box,
                  "A dark rounded sea stack left of the islet, a little foam at its foot.", "VKC-VK-CASTLE-FAR", pad_m=0.25)
        standing.append(("deco.vkc_sea_stack", "Sea Stack", "Middle", part))

    # -- the headland and its town
    hd = grade(headland, concept, background & (headland[..., 3] > 0.9))
    far_piece("deco.vkc_headland", "Headland Town", "Middle", hd, alpha_box(hd[..., 3]),
              "The cliff at the upper left: the hilltop town (cream houses, coral roofs, two towers with flags), "
              "palms and pomegranate trees, the rocky face with its thin waterfall, surf at its foot.",
              "VKC-VK-CASTLE-HEADLAND", pad_m=0.25)
    standing.append(("deco.vkc_headland", "Headland Town", "Middle", hd))

    # -- the sea: from the horizon down, its top made one straight line, wider than the screen
    sv = background & (sea[..., 3] > 0.95)
    for sheet in (far, headland, rocks):
        sv &= ~dilate(sheet[..., 3] > 0.2, 6)
    sg = grade_rows(sea, concept, sv)
    hy = int(round(horizon_y)) + 2                           # under the row where the sheet blended sea into magenta
    sg[:hy, :, 3] = 0.0
    sg[hy:, :, 3] = 1.0
    far_piece("deco.vkc_sea", "Castle Sea", "Sky", sg, (-2.0 * FPX, hy, FW + 2.0 * FPX, frame_y(WALK_M + DROP + 1.0)),
              "The evening sea from the horizon down: hazy lilac water at the horizon deepening to turquoise and teal, "
              "long strokes of swell, the sun's pink-gold reflection under the sun. Its top is the horizon, one straight line.",
              "VKC-VK-CASTLE-SEA", edge=True)

    # -- every thing standing in the sea is mirrored in it: a reflection piece in its own layer,
    # column by column about its own waterline (the owner: "objects in the far background also
    # should have reflections"); the far ranges lie on the horizon and mirror nothing
    for tile, name, layer, part in standing:
        r = reflect(part, sg, horizon_y)
        if r is not None and (r[..., 3] > 0.05).sum() > 300:
            far_piece(tile + "_refl", name + " (reflection)", layer, r, alpha_box(r[..., 3], 0.02),
                      "Its reflection in the sea, made by code: mirrored about its waterline, fading, tinted.",
                      "VKC-VK-CASTLE-SEA")

    # -- the rocks the arches look out on: made periodic, laid wider than the camera can slide them
    rg = grade(rocks, concept, background & (rocks[..., 3] > 0.9))
    rb = alpha_box(rg[..., 3], 0.2)
    period_m, over_m = 34.0, 2.0
    band = sample(rg, 0, rb[1], FW, FH, int(round(B.VIEW_M[0] * PX)), int(round((FH - rb[1]) / FPX * PX)))
    tile = A.wrap(band, int(period_m * PX), int(over_m * PX), seed=71, hard_from=0)
    wide_m = 50.0
    reps = int(math.ceil(wide_m / period_m)) + 1
    strip = np.concatenate([tile] * reps, axis=1)
    lead = int(round(2.0 * PX))                    # the strip starts 2 m left of the screen: the tile's phase is the frame's
    strip = np.roll(strip, lead, axis=1)[:, :int(wide_m * PX)]
    ym = half_down(screen_y(rb[1]), WALK_M)
    top_px = int(round((screen_y(rb[1]) - ym) * PX))
    hm = even_up((strip.shape[0] + top_px) / PX)
    canvas = C.new(int(hm * PX), int(wide_m * PX))
    canvas[top_px:top_px + strip.shape[0]] = strip[:int(hm * PX) - top_px]
    bd.piece("deco.vkc_rocks", "Rocks and Surf", "Middle", canvas, (wide_m, hm), (-2.0, ym - horizon_m),
             "A row of low dark rounded rocks with white surf at their feet, the water close round them: what the "
             "arches look out on. Periodic (34 m).", "VKC-VK-CASTLE-ROCKS")

    # -- the near leaves: two clumps framing the bottom corners, as in the concept
    nb = components(near[..., 3], min_px=4000)
    left_box, right_box = nb[0], nb[-1]
    # The free sheet's colours are the concept's own corner leaves' (graded on the concept's
    # dark pixels there); each clump is fitted to the corner it frames: its height, its middle,
    # its base a little under the screen's bottom edge.
    corner = np.zeros((FH, FW), bool)
    corner[700:, :420] = True
    corner[760:, 1500:] = True
    corner &= concept[..., :3].mean(axis=2) < 0.33
    dark = near[..., 3] > 0.95
    leaves = near.copy()
    for c in range(3):
        p, r = near[..., c][dark], concept[..., c][corner]
        gain = float(np.clip(r.std() / max(p.std(), 1e-3), 0.75, 1.35))
        leaves[..., c] = np.clip(near[..., c] * gain + float(r.mean() - gain * p.mean()), 0.0, 1.0)
    base_y = frame_y(B.VIEW_M[1] + 0.6)
    for side, box, (cx_m, tall_m) in (("a", left_box, (3.6, 8.0)), ("b", right_box, (33.8, 6.5))):
        x0, y0, x1, y1 = box
        s = tall_m * FPX / (y1 - y0)
        fw, fh = (x1 - x0) * s, (y1 - y0) * s
        img, margin = place_free(leaves[y0:y1, x0:x1], cx_m * FPX - fw / 2, base_y - fh, fw, fh)
        fb = (cx_m * FPX - fw / 2, base_y - fh, cx_m * FPX + fw / 2, base_y)
        canvas, (xm, ym), size = inplace(img, fb, origin=margin)
        bd.piece(f"deco.vkc_leaves_{side}", f"Near Leaves {side.upper()}", "Foreground", canvas, size,
                 (xm, ym - horizon_m),
                 "A clump of big dark navy and teal leaves with red pomegranates, nearer than the fight; its base "
                 "a straight cut below the screen's bottom edge.", "VKC-VK-CASTLE-NEAR-C")

    # ================================================================ the kit (parallax 1)
    kit_meta = {}

    def kit(tile, name, img, frame_box, subject, sheet, shift_y_px=0.0, **meta):
        """A single kit piece cut where the frame painted it (moved by `shift_y_px` frame rows
        to meet a ledge exactly). `frame_box` is in frame px."""
        x0, y0, x1, y1 = frame_box
        moved = np.zeros_like(img)
        dy = int(round(shift_y_px))
        if dy >= 0:
            moved[dy:] = img[:img.shape[0] - dy]
        else:
            moved[:dy] = img[-dy:]
        xm = half_down(x0 / FPX)
        top_m = half_down((y0 + dy - WALK_Y) / FPX)                 # from the walking line, up is negative
        wm = even_up(x1 / FPX - xm)
        hm = even_up((y1 + dy - WALK_Y) / FPX - top_m)
        canvas = sample(moved, xm * FPX, WALK_Y + top_m * FPX, (xm + wm) * FPX, WALK_Y + (top_m + hm) * FPX,
                        int(wm * PX), int(hm * PX))
        meta.setdefault("layer", "Near")
        bd.kit_piece(tile, name, canvas, (wm, hm), (xm, top_m), subject, sheet, **meta)
        kit_meta[tile] = dict(frame=(xm, top_m), size=(wm, hm))
        return canvas

    # -- the parapet module: nine merlon bays, gap to gap, with the floor's far band at its foot
    gaps = _gaps(walk[..., 3])
    g0 = min(gaps, key=lambda g: abs(g - 7.39 * FPX))
    g1 = gaps[gaps.index(g0) + 9]
    par_w = 2.0 * round((g1 - g0) / FPX / 2.0)
    par_roll = roll_for(g0, g1, par_w)
    parapet = module(walk, g0, g1, WALK_Y - 4.0 * FPX, WALK_Y, par_w, 4.0, par_roll, seed=401)
    copies = [x for x in np.arange(0.0, 80.0, par_w)]
    bd.kit_piece("deco.vkc_parapet", "Parapet (module)", parapet, (par_w, 4.0), (-FRAME_X0, -4.0),
                 "The crenellated parapet of the sea wall with the pale floor's far band at its foot: nine merlon "
                 "bays, seamless, its bottom edge the walking line.", "VKC-VK-CASTLE-WALK",
                 module=True, periodMeters=par_w, stretch=round(par_w / ((g1 - g0) / FPX), 4),
                 copiesAt=[c - FRAME_X0 for c in copies], layer="Near")
    notes["parapet"] = dict(cut_px=(g0, g1), metres=par_w, roll=round(par_roll, 3))

    # -- the arcade module: three arches, pier to pier, from under the floor's near band down
    piers = _piers(walk[..., 3])
    p0 = min(piers, key=lambda p: abs(p - 4.42 * FPX))
    p1 = piers[piers.index(p0) + 3]
    arc_w = 2.0 * round((p1 - p0) / FPX / 2.0)
    arc_roll = roll_for(p0, p1, arc_w)
    arcade = module(walk, p0, p1, WALK_Y, WALK_Y + DROP * FPX, arc_w, DROP, arc_roll, seed=409)
    arcade[:int(round(CAP_M * PX)), :, 3] = 0.0
    copies = [x for x in np.arange(0.0, 80.0, arc_w)]
    bd.kit_piece("deco.vkc_arcade", "Arcade (module)", arcade, (arc_w, DROP), (-FRAME_X0, 0.0),
                 "The sea wall's bridge under the walk: the course of big stones under the floor, round arches on "
                 "square piers, the openings clear. Three arches, seamless; laid in FRONT of the ground from just "
                 "under its light cap down.", "VKC-VK-CASTLE-WALK",
                 module=True, periodMeters=arc_w, stretch=round(arc_w / ((p1 - p0) / FPX), 4),
                 copiesAt=[c - FRAME_X0 for c in copies], front=True, layer="Front")
    notes["arcade"] = dict(cut_px=(p0, p1), metres=arc_w, roll=round(arc_roll, 3))

    # -- the gatehouse, its top moved onto the 6 m ledge
    gb = alpha_box(gate[..., 3])
    gate_top = float(np.median(np.argmax(gate[:, 60:400, 3] > 0.5, axis=0)))
    ledge_y = WALK_Y - 6.0 * FPX
    gate_shift = ledge_y - gate_top
    kit("deco.vkc_gatehouse", "Gatehouse", gate, gb,
        "The gatehouse on the west of the walk: a pale stone block with a round-arched dark doorway, ivy and "
        "flowers over its left part, two low steps before the door; its flat top is a ledge.",
        "VKC-VK-CASTLE-GATE", shift_y_px=gate_shift)
    notes["gatehouse"] = dict(top_px=gate_top, shift_px=round(gate_shift, 2))

    # -- the potted tree on the gatehouse (the props sheet's, its tub moved onto the same ledge)
    pa = props[..., 3]
    tub_base = float(np.median(np.argmax(pa[:, 210:420] > 0.5, axis=0)))      # the props sheet's own gatehouse top
    tree = props.copy()
    tree[int(tub_base):, :, 3] = 0.0
    tree[:, 230:, 3] = 0.0
    tb = alpha_box(tree[..., 3])
    kit("deco.vkc_tub_tree", "Potted Pomegranate", tree, tb,
        "A small pomegranate tree in a round stone tub, dark leaves and red fruit; the tub's foot is level.",
        "VKC-VK-CASTLE-PROPS", shift_y_px=ledge_y - tub_base)

    # -- the tower, its stair and its potted tree: in place, the cone carried on past the frame
    tw = props.copy()
    tw[:, :1300, 3] = 0.0
    rail = _rail_top(tw[..., 3])
    balcony_y = WALK_Y - 9.0 * FPX
    tower_shift = balcony_y - rail
    rows_up = 340
    slope = _cone_slope(tw[..., 3])
    tall = extrude_cone(tw, rows_up, slope)
    tbx = alpha_box(tall[..., 3])
    tall_box = (tbx[0], tbx[1] - rows_up, tbx[2], tbx[3] - rows_up)
    # `kit` samples in frame coordinates: hand it the tall image with its origin moved up by rows_up
    canvas = _kit_tall(bd, kit_meta, "deco.vkc_tower", "Sea Tower", tall, rows_up, tall_box, tower_shift,
                       "The round sea tower: coral cone roof (carried on to its point past the concept's frame), "
                       "cream plaster, dark arched windows, a stone balcony on corbels half way up; at its foot a "
                       "flight of pale steps and a potted pomegranate tree.", "VKC-VK-CASTLE-PROPS")
    notes["tower"] = dict(rail_px=rail, shift_px=round(tower_shift, 2), cone_slope=round(slope, 3))

    # -- the low wall beside the tower (the free tower sheet's), fitted to the in-place tower's scale
    scale = _tower_scale(tw[..., 3], tower_b[..., 3])
    wb = tower_b.copy()
    junction = _junction(tower_b[..., 3])
    wb[:, :junction, 3] = 0.0
    wall_top = float(np.median(np.argmax(tower_b[:, junction + 40:junction + 200, 3] > 0.5, axis=0)))
    wb[:int(wall_top) - 4, :, 3] = 0.0                      # the wall alone: not the eave or the plant above it
    wbb = alpha_box(wb[..., 3])
    fw_, fh_ = (wbb[2] - wbb[0]) * scale, (wbb[3] - wbb[1]) * scale
    small = A.resize(wb[wbb[1]:wbb[3], wbb[0]:wbb[2]], fw_, fh_)
    placed = np.zeros((FH + 400, FW + 400, 4), np.float32)
    fx0 = 1680.0
    fy0 = ledge_y - (wall_top - wbb[1]) * scale
    placed[int(round(fy0)):int(round(fy0)) + small.shape[0], int(round(fx0)):int(round(fx0)) + small.shape[1]] = small
    kit("deco.vkc_annex", "Tower Annex", placed, (fx0, fy0, fx0 + fw_, fy0 + fh_),
        "The low wall joined to the sea tower's east side: pale stone, a round-arched dark doorway, a flat top "
        "that is a ledge, the tower's climbing plant over its west end.", "VKC-VK-CASTLE-TOWER-B")
    notes["annex"] = dict(scale=round(scale, 4), junction=junction, wall_top_px=wall_top)

    return bd, concept, notes, dict(walk=walk, gate=gate, props=props, tower=tall, rows_up=rows_up,
                                    tower_shift=tower_shift, gate_shift=gate_shift, annex=placed)


def _only(img: np.ndarray, box) -> np.ndarray:
    """The sheet with everything outside `box` cleared (a far piece and its neighbours)."""
    out = np.zeros_like(img)
    x0, y0, x1, y1 = box
    out[y0:y1, x0:x1] = img[y0:y1, x0:x1]
    return out


def _gaps(alpha: np.ndarray) -> list:
    """Frame x of the middle of each gap between merlons."""
    band = alpha[590:615].mean(axis=0) > 0.5
    out, start = [], None
    for x, on in enumerate(band):
        if not on and start is None:
            start = x
        elif on and start is not None:
            if 20 < x - start < 80:
                out.append((start + x) / 2.0)
            start = None
    return out


def _piers(alpha: np.ndarray) -> list:
    """Frame x of the middle of each pier at the frame's foot."""
    band = alpha[995:1015].mean(axis=0) > 0.5
    out, start = [], None
    for x, on in enumerate(band):
        if on and start is None:
            start = x
        elif not on and start is not None:
            if x - start > 120:
                out.append((start + x) / 2.0)
            start = None
    if start is not None and len(band) - start > 120:
        out.append((start + len(band)) / 2.0)
    return out


def _rail_top(alpha: np.ndarray) -> float:
    """The balcony's top rail: the first row where the tower's outline juts out west of its body."""
    body_left = np.median([np.argmax(alpha[y] > 0.5) for y in range(150, 240)])
    for y in range(200, 400):
        if np.argmax(alpha[y] > 0.5) < body_left - 40:
            return float(y)
    raise ValueError("no balcony found")


def _cone_slope(alpha: np.ndarray) -> float:
    """Width the roof gains per row just under the frame's top edge."""
    def width(y):
        xs = np.nonzero(alpha[y] > 0.5)[0]
        return float(xs.max() - xs.min())
    return (width(60) - width(0)) / 60.0


def _tower_scale(in_place: np.ndarray, free: np.ndarray) -> float:
    """Frame px per free-sheet px: the two towers' bodies, measured between roof and balcony."""
    def body(alpha, rows):
        ws = []
        for y in rows:
            xs = np.nonzero(alpha[y] > 0.5)[0]
            ws.append(xs.max() - xs.min())
        return float(np.median(ws))
    return body(in_place, range(150, 240)) / body(free, range(620, 760))


def _junction(alpha: np.ndarray) -> int:
    """Where the free sheet's low wall leaves the tower: the tower body's east edge."""
    return int(np.median([np.nonzero(alpha[y] > 0.5)[0].max() for y in range(620, 760)]))


def _kit_tall(bd, kit_meta, tile, name, tall, rows_up, box, shift_px, subject, sheet):
    """A kit piece from an image that has `rows_up` rows of new paint above the frame."""
    x0, y0, x1, y1 = box
    dy = shift_px
    xm = half_down(x0 / FPX)
    top_m = half_down((y0 + dy - WALK_Y) / FPX)
    wm = even_up(x1 / FPX - xm)
    hm = even_up((y1 + dy - WALK_Y) / FPX - top_m)
    fy0 = WALK_Y + top_m * FPX - dy + rows_up
    canvas = sample(tall, xm * FPX, fy0, (xm + wm) * FPX, fy0 + hm * FPX, int(wm * PX), int(hm * PX))
    bd.kit_piece(tile, name, canvas, (wm, hm), (xm, top_m), subject, sheet, layer="Near")
    kit_meta[tile] = dict(frame=(xm, top_m), size=(wm, hm))
    return canvas


def _longest_run(flags: np.ndarray):
    """(start, end) of the longest run of True in a 1-D array, end exclusive."""
    best, start = (0, 0), None
    for i, f in enumerate(list(flags) + [False]):
        if f and start is None:
            start = i
        elif not f and start is not None:
            if i - start > best[1] - best[0]:
                best = (start, i)
            start = None
    return best


def export(src: Path) -> dict:
    """The castle as GAME tiles (`Docs/Art/RealmRepaintPipeline.md` §10.7): the layer set and the
    kit with their water effects, the realm's sea-thing variants (`vk_variants`), the walk's ground
    and one-way platforms on the tops the kit paints. `Tools/realm_maps/build_castle_wall.py`
    lays them."""
    import vk_variants as VV
    bd, concept, notes, parts = build(src)
    sun = next(p for p in bd.pieces if p["tile"] == "deco.vkc_sun")
    disc = sun["img"][..., 3].sum(axis=0)
    sun_x = sun["at_m"][0] + float((disc * np.arange(disc.size)).sum() / disc.sum() / disc.size) * sun["size_m"][0]
    for p in bd.pieces:                                   # the game draws the sea (the generated sea); reflections ripple
        if p["tile"] == "deco.vkc_sea":
            # its top is the horizon (a hair under the canvas's top); the sun is a piece of its own
            p["fx"] = "ocean top=%.4f sun=%.4f" % (-p["at_m"][1] / p["size_m"][1], (sun_x - p["at_m"][0]) / p["size_m"][0])
        elif p["tile"].endswith("_refl"):
            p["fx"] = "ripple"
    sea = opaque(src, "VKC-VK-CASTLE-SEA")
    hy = int(notes["horizonY"])
    sea_rgb = sea[hy + 20:hy + 120, 100:1700, :3].reshape(-1, 3).mean(axis=0)
    notes["variants"] = {k: len(v) for k, v in VV.add(bd, src, sea_rgb).items()}
    hexc = lambda c: "#%02X%02X%02X" % tuple(int(round(min(max(v, 0.0), 1.0) * 255)) for v in c)

    # the walk's ground: its pale cap over the course of big stones (the arcade covers all of it but
    # the cap, CAP_M), a streaked body in the walk's own sunlit stone a shade down — the town's quay
    # ground, made the same way; seen whole only in the walls at the map's ends
    walk = parts["walk"]
    W0 = int(WALK_Y)
    slab = A.flatten_top(walk[W0:W0 + 80, 400:1400])
    stone = walk[W0 + 2:W0 + 14, 400:1400]
    stone = stone[stone[..., 3] > 0.9][:, :3]
    base = np.median(stone, axis=0) * 0.82
    body = A.streaked(4, hexc(base), [(hexc(base * 0.86), 0.22), (hexc(base * 1.07), 0.12)], 811, length=230.0, width=9.0)
    atlas = A.slab_atlas(slab, body, seed=813, shade=C.rgb(hexc(base * 0.55)), reach=25, hard_from=40)
    atlas_path = C.save_fill(atlas, REALM, "Ground", "ground_vkc_walk_atlas")
    path = C.save_fill(atlas[0:C.CELL, C.CELL:2 * C.CELL], REALM, "Ground", "ground_vkc_walk")
    C.write_manifest(path, "ground.vkc_walk", "Castle Walk Stone", "Ground", 1, 1,
                     "Vanilla Castle's sea wall walk, cut from VKC-VK-CASTLE-WALK by Tools/realm_art/vk_castle.py: "
                     "its pale cap over the big stones, a streaked body in its sunlit stone.", fill=True,
                     autotile_group="terrain.vkc_walk", autotile_kind="layered_hill_strip",
                     art_source="res://" + atlas_path.relative_to(C.REPO).as_posix(),
                     extra=dict(provenance("VKC-VK-CASTLE-WALK"), autotileVariants=4, autotileSpan=2, tileSet=SET))
    bd.extra_defs.append('yield return RealmTiles.Ground(Set, Dir, "ground.vkc_walk", "Castle Walk Stone", "%s", '
                         '"ground_vkc_walk", "terrain.vkc_walk");' % hexc(base))

    # the ledges: a one-way platform on each top the kit paints — its line where the kit put the
    # top (6 m: the gatehouse's and the annex's; 9 m: the balcony's rail), as wide as the solid top
    # under it in whole even metres, centred. The platform draws nothing: the kit is its look
    ledges = {}
    for tile, name, kit_tile, up_m in (("platform.vkc_gate_top", "Gatehouse Top", "deco.vkc_gatehouse", 6.0),
                                       ("platform.vkc_annex_top", "Annex Top", "deco.vkc_annex", 6.0),
                                       ("platform.vkc_balcony", "Tower Balcony", "deco.vkc_tower", 9.0)):
        k = next(k for k in bd.kit if k["tile"] == kit_tile)
        img, (xm, top_m) = k["img"], k["frame_m"]
        row = int(round((-up_m - top_m) * PX))
        c0, c1 = _longest_run(img[row + 3:row + 12, :, 3].min(axis=0) > 0.5)
        x0, x1 = xm + c0 / PX, xm + c1 / PX
        w = max(2, int(2 * math.floor((x1 - x0) / 2.0 + 1e-6)))
        left = half_down((x0 + x1) / 2.0 - w / 2.0 + 0.25)
        stem = tile.replace(".", "_")
        ppath = C.TILES_ROOT / REALM / "Platform" / f"{stem}.png"
        ppath.parent.mkdir(parents=True, exist_ok=True)
        C.to_pil(np.zeros((2 * PX, w * PX, 4), np.float32)).save(ppath, optimize=True)
        C.write_manifest(ppath, tile, name, "Platform", w // 2, 1,
                         f"Vanilla Castle: the walkable top of the {name.lower()}, a one-way platform that draws "
                         "nothing — the kit piece under it is its look.", extra=dict(tileSet=SET, invisible=True))
        bd.extra_defs.append('yield return RealmTiles.Platform(Set, Dir, "%s", "%s", %d, 2, "#F2E6CF", "%s");'
                             % (tile, name, w, stem))
        ledges[tile] = dict(leftMeters=left, widthMeters=float(w), upMeters=up_m, kit=kit_tile)
    bd.extra["ledges"] = ledges
    notes["ledges"] = ledges
    brief = ("Vanilla Castle's sea wall at golden hour, mid-century gouache: separated from the approved concept "
             "VKC-VK-CASTLE-A by GPT Image 2.5 (image-to-image), cut and standardised by Tools/realm_art/vk_castle.py.")
    data = bd.export(brief)
    return dict(pieces=len(bd.pieces), kit=len(bd.kit), walk=hexc(base), variants=notes["variants"], ledges=ledges,
                layers=[(l["name"], len(l["pieces"])) for l in data["layers"]],
                kit_places={k["tile"]: (k["frame_m"], k["size_m"]) for k in bd.kit if k["meta"].get("layer") != "Library"})


FIGHTER_SHEET = C.REPO / "Assets/Sprites/Protagonists/Pomegraknight/pome_idle/Pome_idle.png"
FIGHTER_CELL = (256, 0, 512, 256)          # the idle frame the scene shows first
FIGHTER_SCALE = 0.5638                     # the fighters' Sprite2D scale (Scenes/Pomegraknight.tscn)


def demo(out_dir: Path, src: Path, notes_html: str = "") -> dict:
    """The castle as a page to try before the map exists (`parallax_demo.py`)."""
    import parallax_demo as D
    bd, concept, notes, parts = build(src)
    walk = parts["walk"]
    cap = module(walk, 8.0 * FPX, 16.0 * FPX, WALK_Y, WALK_Y + 0.5 * FPX, 8.0, 0.5, 0.0, seed=413)
    fighter = np.asarray(Image.open(FIGHTER_SHEET).convert("RGBA").crop(FIGHTER_CELL)).astype(np.float32) / 255.0
    f_m = 256 * FIGHTER_SCALE / PX
    order = ["deco.vkc_parapet", "deco.vkc_tower", "deco.vkc_gatehouse", "deco.vkc_tub_tree", "deco.vkc_annex",
             "deco.vkc_arcade"]
    info = D.write_demo(bd, WALK_M, out_dir, "Vanilla Castle in Layers",
                        "The approved castle concept, separated into pieces and laid as the game lays them: one "
                        "screen is 36 m by 20.25 m. Drag the view, or use the buttons, to move the camera; the far "
                        "layers slide less than the wall you stand on.",
                        src / f"{CONCEPT}.png", WALK_M - WALK_Y / FPX, FH / FPX,
                        dict(image=fighter, size_m=(f_m, f_m), centre_above_walk_m=1.0),
                        walk_cap=dict(image=cap, size_m=(8.0, 0.5), copies=[x - FRAME_X0 for x in range(0, 80, 8)]),
                        kit_order=order, camera=(0.0, 16.0), notes_html=notes_html,
                        water=dict(sea_top_m=bd.horizon_m, sway_m=0.1, waterline_m=None), sway_tiles={"deco.vkc_sea"})
    still = bd.compose(scale=32, walk_m=WALK_M)
    Image.fromarray((np.clip(still, 0, 1) * 255 + 0.5).astype(np.uint8)).save(Path(out_dir).parent / "castle_still.png")
    return dict(info, notes=notes)


if __name__ == "__main__":
    src = Path(sys.argv[sys.argv.index("--src") + 1]) if "--src" in sys.argv else A.ORIGINALS
    if "--export" in sys.argv:
        print(json.dumps(export(src), indent=1, default=str))
    elif "--demo" in sys.argv:
        out = Path(sys.argv[sys.argv.index("--demo") + 1])
        notes_file = Path(sys.argv[sys.argv.index("--notes") + 1]) if "--notes" in sys.argv else None
        res = demo(out, src, notes_file.read_text(encoding="utf-8") if notes_file else "")
        print(json.dumps({k: v for k, v in res.items() if k != "notes"}, indent=1, default=str))
    else:
        bd, concept, notes, parts = build(src)
        print(json.dumps(notes, indent=1, default=str))
