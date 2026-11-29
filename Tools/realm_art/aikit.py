#!/usr/bin/env python3
"""Shared steps for a realm kit whose paint is AI-made: *the model paints, code cuts*.

The code-painted realms (`common.py`) own every pixel. A kit in a medium a painter cannot
reach — gouache, wet ink — takes its marks from an image model instead, and this module does
what the model cannot: hold a grid. It keys a sheet off flat magenta, finds the separate
pieces, fits each on its footprint canvas (the pinned canvas, RealmStyleBible §2.1), turns a
painted slab of ground into a strip atlas that tiles by construction (§2.3), and packs a
character's poses into frames that share one ground line.

Everything here is deterministic: the same original gives the same bytes. Images are the
float32 HxWx4 arrays of `common.py` (straight RGB + alpha in 0..1). The recipe for one realm
— which original becomes which asset — lives in that realm's module (`beach.py`).
Pipeline, prompts and sizes: `Docs/Art/RealmRepaintPipeline.md`.
"""

from __future__ import annotations

import sys
from pathlib import Path

import numpy as np
from PIL import Image

import common as C
from common import CELL

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "overworld_art"))
import build_kits as K  # noqa: E402  — the one magenta matte (KNOWLEDGE v0.11.4)

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import art_originals  # noqa: E402

# The full-size generated images are not in git. `ORIGINALS / "<id>.png"` finds one wherever
# it is — the durable folder, this checkout, another worktree (Tools/art_originals.py).
ORIGINALS = art_originals.search_folder()


# ------------------------------------------------------------------------ sheets

def load_rgb(path) -> np.ndarray:
    """An original as float RGB in 0..1."""
    return np.asarray(Image.open(path).convert("RGB")).astype(np.float32) / 255.0


def key(rgb: np.ndarray, soft: bool = False, despill: str = "all", hue: float = 0.30) -> np.ndarray:
    """RGB sheet on flat magenta -> RGBA. `despill="all"` for a palette with no pink or
    purple of its own (any magenta-hued paint is spill and is neutralised everywhere),
    `"edge"` for one that owns them. See `build_kits.key_magenta` for the three traps."""
    return K.key_magenta(rgb, soft=soft, despill_all=(despill == "all"), hue_window=hue)


def key_glow(rgb: np.ndarray, floor: float = 0.03) -> np.ndarray:
    """A piece of LIGHT on flat black -> RGBA: its brightness is its alpha and its colour is
    what is left when the black is divided out. A glow has no edge to key along — a sun's halo,
    a reflection on water, a lit window — so it is asked for on black, where "how much light"
    and "how opaque" are the same number. Laid over a sky it brightens it like a screen blend.
    `floor` is the black level below which a pixel is nothing at all (the model's black is
    rarely zero)."""
    peak = rgb[..., :3].max(axis=2)
    alpha = np.clip((peak - floor) / (1.0 - floor), 0.0, 1.0)
    colour = rgb[..., :3] / np.maximum(peak, 1e-3)[..., None]
    return np.dstack([np.clip(colour, 0.0, 1.0), alpha]).astype(np.float32)


def resize(rgba: np.ndarray, w: float, h: float) -> np.ndarray:
    """Lanczos resize in premultiplied alpha (no colour bleeds in from clear pixels)."""
    return np.clip(C.resize(rgba, max(1, int(round(w))), max(1, int(round(h)))), 0.0, 1.0)


def _label(mask: np.ndarray) -> tuple[np.ndarray, int]:
    """4-connected components of a small boolean mask (plain flood fill)."""
    h, w = mask.shape
    labels = np.zeros((h, w), np.int32)
    count = 0
    for y0, x0 in zip(*np.nonzero(mask)):
        if labels[y0, x0]:
            continue
        count += 1
        stack = [(int(y0), int(x0))]
        labels[y0, x0] = count
        while stack:
            y, x = stack.pop()
            for ny, nx in ((y - 1, x), (y + 1, x), (y, x - 1), (y, x + 1)):
                if 0 <= ny < h and 0 <= nx < w and mask[ny, nx] and not labels[ny, nx]:
                    labels[ny, nx] = count
                    stack.append((ny, nx))
    return labels, count


def objects(alpha: np.ndarray, join: int = 12, min_share: float = 0.002) -> list[tuple[int, int, int, int]]:
    """Boxes (x0, y0, x1, y1) of the separate painted pieces on a sheet, in reading order
    (rows top to bottom, then left to right). Paint closer than `join` px counts as one piece
    (a towel beside its lounger, sparks beside a fire); specks under `min_share` of the sheet
    are dropped."""
    step = 4
    h, w = alpha.shape
    hh, ww = h // step, w // step
    small = (alpha[:hh * step, :ww * step] > 0.12).reshape(hh, step, ww, step).any(axis=(1, 3))
    grown = small.copy()
    for _ in range(max(1, join // (2 * step))):
        grown = K._dilate(grown)
    labels, count = _label(grown)
    found = []
    for i in range(1, count + 1):
        ys, xs = np.nonzero((labels == i) & small)
        if len(xs):
            found.append([int(xs.min()) * step, int(ys.min()) * step, (int(xs.max()) + 1) * step,
                          (int(ys.max()) + 1) * step, len(xs) * step * step])
    # a piece inside another's box belongs to it: a sun's ring round its disc, a spark over its fire
    merged = True
    while merged:
        merged = False
        for i in range(len(found)):
            for j in range(i + 1, len(found)):
                a, b = found[i], found[j]
                if a[0] < b[2] and b[0] < a[2] and a[1] < b[3] and b[1] < a[3]:
                    found[i] = [min(a[0], b[0]), min(a[1], b[1]), max(a[2], b[2]), max(a[3], b[3]), a[4] + b[4]]
                    del found[j]
                    merged = True
                    break
            if merged:
                break
    boxes = [tuple(f[:4]) for f in found if f[4] >= min_share * h * w]
    # reading order: group into rows by vertical overlap, then sort each row by x
    boxes.sort(key=lambda b: (b[1] + b[3]) / 2)
    rows: list[list[tuple[int, int, int, int]]] = []
    for b in boxes:
        mid = (b[1] + b[3]) / 2
        if rows and rows[-1][0][1] <= mid <= max(r[3] for r in rows[-1]):
            rows[-1].append(b)
        else:
            rows.append([b])
    return [b for row in rows for b in sorted(row, key=lambda b: b[0])]


def split_grid(alpha: np.ndarray, cols: int, rows: int) -> list[tuple[int, int, int, int]]:
    """Cell boxes of a cols x rows sheet, row by row. Rows are cut first, then each row into
    columns on its own, each cut laid in the emptiest line near where it should be."""
    h, w = alpha.shape
    solid = alpha > 0.12
    profile = solid.mean(axis=1)
    ys = [0] + [K._cut_near(profile, h * r // rows, h // (rows * 3)) for r in range(1, rows)] + [h]
    boxes = []
    for r in range(rows):
        band = solid[ys[r]:ys[r + 1]].mean(axis=0)
        xs = [0] + [K._cut_near(band, w * c // cols, w // (cols * 3)) for c in range(1, cols)] + [w]
        boxes += [(xs[c], ys[r], xs[c + 1], ys[r + 1]) for c in range(cols)]
    return boxes


def trim(alpha: np.ndarray, box, margin: int = 2) -> tuple[int, int, int, int]:
    """Paint bounds inside a box, ignoring specks."""
    return K.trim(alpha, box, margin)


def main_piece(alpha: np.ndarray) -> tuple[int, int, int, int]:
    """Bounds of the largest connected piece of a cut-out (a body without the sand it kicks up)."""
    step = 2
    h, w = alpha.shape
    hh, ww = h // step, w // step
    small = (alpha[:hh * step, :ww * step] > 0.3).reshape(hh, step, ww, step).any(axis=(1, 3))
    labels, count = _label(K._dilate(small))
    if count == 0:
        return 0, 0, w, h
    sizes = np.bincount(labels.ravel())[1:]
    ys, xs = np.nonzero(labels == 1 + int(np.argmax(sizes)))
    return int(xs.min()) * step, int(ys.min()) * step, min(w, (int(xs.max()) + 1) * step), min(h, (int(ys.max()) + 1) * step)


def main_only(crop: np.ndarray) -> np.ndarray:
    """A cut-out with everything but its largest connected piece cleared (a sun without the
    ring the model drew round it)."""
    step = 2
    h, w = crop.shape[:2]
    hh, ww = h // step, w // step
    small = (crop[:hh * step, :ww * step, 3] > 0.3).reshape(hh, step, ww, step).any(axis=(1, 3))
    labels, count = _label(small)
    if count <= 1:
        return crop
    sizes = np.bincount(labels.ravel())[1:]
    keep = K._dilate(K._dilate(labels == 1 + int(np.argmax(sizes))))
    mask = np.zeros((h, w), bool)
    mask[:hh * step, :ww * step] = np.repeat(np.repeat(keep, step, axis=0), step, axis=1)
    out = crop.copy()
    out[..., 3] *= mask
    ys, xs = np.nonzero(out[..., 3] > 0.06)
    return out[ys.min():ys.max() + 1, xs.min():xs.max() + 1]


# ------------------------------------------------------------------ pinned props

def place(crop: np.ndarray, w_cells: int, h_cells: int, mode: str = "stand", margin: int = 3,
          squash: float = 1.0) -> np.ndarray:
    """A keyed cut-out on its footprint canvas (`w_cells x h_cells` cells of CELL px).

    deck   a one-way platform: it spans the footprint's width and its paint starts on the
           canvas's top row — the collider's standing surface (§2.2). What hangs below the
           deck (legs, a towel) hangs inside the footprint; `squash` < 1 flattens a piece
           that would otherwise be taller than its footprint.
    stand  something that stands on the ground: aspect-fitted, bottom-centre.
    float  something that hangs in the air: aspect-fitted and centred, clear of every edge.
    """
    W, H = w_cells * CELL, h_cells * CELL
    ch, cw = crop.shape[:2]
    canvas = C.new(H, W)
    if mode == "deck":
        nw, nh = W, cw and int(round(ch * W / cw * squash))
        if nh > H:
            raise ValueError(f"deck piece is {nh} px tall at full width; its footprint is {H} px (use squash)")
        x, y = 0, 0
    elif mode == "stand":
        s = min((W - 2 * margin) / cw, (H - margin) / ch)
        nw, nh = int(round(cw * s)), int(round(ch * s))
        x, y = (W - nw) // 2, H - nh
    elif mode == "float":
        s = min((W - 2 * margin) / cw, (H - 2 * margin) / ch)
        nw, nh = int(round(cw * s)), int(round(ch * s))
        x, y = (W - nw) // 2, (H - nh) // 2
    else:
        raise ValueError(mode)
    canvas[y:y + nh, x:x + nw] = resize(crop, nw, nh)
    return canvas


def light_cap(img: np.ndarray, colour, thickness: int = 4, strength: float = 0.9) -> np.ndarray:
    """Lay a thin light line along the top profile of a deck, whatever the model painted
    there: the house rule that every walkable top carries a light cap, kept by code so that
    no sheet can break it. The line follows the paint column by column and never adds paint
    where there was none."""
    solid = img[..., 3] > 0.5
    top = np.where(solid.any(axis=0), solid.argmax(axis=0), img.shape[0])
    yy = np.arange(img.shape[0])[:, None]
    band = ((yy >= top[None, :]) & (yy < top[None, :] + thickness)).astype(np.float32)
    C.tint_inside(img, np.array(C.rgb(colour), np.float32), band * strength * (img[..., 3] > 0.5))
    return img


# ------------------------------------------------------------------ ground slabs

def bands(alpha: np.ndarray, min_rows: int = 40) -> list[tuple[int, int]]:
    """Row ranges (y0, y1) of the slabs on a material sheet: runs of rows that are mostly paint."""
    covered = (alpha > 0.5).mean(axis=1) > 0.02
    runs, start = [], None
    for y, on in enumerate(covered):
        if on and start is None:
            start = y
        elif not on and start is not None:
            if y - start >= min_rows:
                runs.append((start, y))
            start = None
    if start is not None and len(covered) - start >= min_rows:
        runs.append((start, len(covered)))
    return runs


def flatten_top(band: np.ndarray) -> np.ndarray:
    """Slide every column of a slab up so its top edge is one level line on row 0. The model
    draws a top that wanders by a pixel or two; a walking line cannot."""
    h, w = band.shape[:2]
    solid = band[..., 3] > 0.5
    top = np.where(solid.any(axis=0), solid.argmax(axis=0), 0)
    out = np.zeros_like(band)
    for x in range(w):
        t = int(top[x])
        out[:h - t, x] = band[t:, x]
    return out


def wrap(strip: np.ndarray, period: int, overlap: int, seed: int, hard_from: int = 0) -> np.ndarray:
    """Make a painted strip repeat every `period` px: its first `overlap` columns are laid
    over what follows the period, along a ragged edge. Above row `hard_from` (long horizontal
    strokes) the two are blended softly; below it (stones, facets) one is cut over the other,
    the way one painted shape overlaps the next — a soft blend there would ghost."""
    h = strip.shape[0]
    if strip.shape[1] < period + overlap:
        raise ValueError(f"strip is {strip.shape[1]} px wide; a {period} px period needs {period + overlap}")
    out = strip[:, :period].copy()
    xx, yy = C.grid(h, overlap)
    lean = xx / overlap - 0.5 + (C.fbm(xx / 46.0, yy / 30.0, seed, octaves=3) - 0.5) * 0.9
    soft = C.smoothstep(-0.22, 0.22, lean)
    hard = C.smoothstep(-0.03, 0.03, lean)
    w = np.where(yy < hard_from, soft, hard)[..., None]
    head, tail = strip[:, :overlap], strip[:, period:period + overlap]
    # premultiplied blend, so a clear pixel on one side cannot tint the other
    a = head[..., 3:4] * w + tail[..., 3:4] * (1.0 - w)
    rgb = head[..., :3] * head[..., 3:4] * w + tail[..., :3] * tail[..., 3:4] * (1.0 - w)
    out[:, :overlap, :3] = np.where(a > 1e-4, rgb / np.maximum(a, 1e-4), 0.0)
    out[:, :overlap, 3] = a[..., 0]
    return out


def facets(w_cells: int, tones, seed: int, size: float = 58.0, streak: float = 0.035) -> np.ndarray:
    """A calm field of flat angular facets, `w_cells x 1` cells, periodic in x and in y: the
    deep body under a painted slab. Flat tones only — no gradient, no outline; a faint dry-
    brush streak inside each facet. `tones` is [(colour, weight), ...]."""
    H, W = CELL, w_cells * CELL
    ss = 2                                                   # supersample for clean facet edges
    xx, yy = C.grid(H * ss, W * ss)
    xx, yy = xx / ss, yy / ss
    nx, ny = max(2, int(round(W / size))), max(2, int(round(H / (size * 0.8))))
    best = np.full(xx.shape, 1e9, np.float32)
    pick = np.zeros(xx.shape, np.int32)
    weights = np.array([t[1] for t in tones], np.float64)
    edges = np.cumsum(weights) / weights.sum()
    index = 0
    for j in range(ny):
        for i in range(nx):
            r1 = C._hash01(np.array(i), np.array(j), seed)
            r2 = C._hash01(np.array(i), np.array(j), seed + 17)
            r3 = C._hash01(np.array(i), np.array(j), seed + 31)
            px = (i + 0.5 + (float(r1) - 0.5) * 0.9) * W / nx
            py = (j + 0.5 + (float(r2) - 0.5) * 0.9) * H / ny
            dx = np.abs(xx - px)
            dx = np.minimum(dx, W - dx)
            dy = np.abs(yy - py)
            dy = np.minimum(dy, H - dy)
            d = dx * dx + (dy * 1.25) ** 2
            closer = d < best
            best = np.where(closer, d, best)
            pick = np.where(closer, int(np.searchsorted(edges, float(r3))), pick)
            index += 1
    img = np.zeros((H * ss, W * ss, 4), np.float32)
    img[..., 3] = 1.0
    for k, (colour, _) in enumerate(tones):
        img[pick == k, :3] = np.array(C.rgb(colour), np.float32)
    grain = C.fbm(xx / 38.0, yy / 5.0, seed + 5, octaves=3, period=(max(1, int(round(W / 38.0))), max(1, int(round(H / 5.0)))))
    img[..., :3] *= (1.0 + (grain[..., None] - 0.5) * 2.0 * streak)
    return resize(img, W, H)


def streaked(w_cells: int, base, tones, seed: int, length: float = 150.0, width: float = 3.6) -> np.ndarray:
    """One flat colour dragged with a few long dry-brush streaks, `w_cells x 1` cells, periodic
    in x and in y: the plainest deep body there is, for a material that fills a whole cliff.
    `tones` is [(colour, share of the field 0..1), ...]; each lies in hard-edged streaks."""
    H, W = CELL, w_cells * CELL
    img = np.zeros((H, W, 4), np.float32)
    img[..., :3] = np.array(C.rgb(base), np.float32)
    img[..., 3] = 1.0
    for k, (colour, share) in enumerate(tones):
        drag = C.field(H, W, 1.0, seed + 29 * k, octaves=3, period_px=(W, H), stretch=(length, width))
        level = float(np.quantile(drag, 1.0 - share))
        C.over(img, np.array(C.rgb(colour), np.float32), C.smoothstep(level - 0.012, level + 0.012, drag))
    return img


def side(cell: np.ndarray, left: bool, seed: int, inset: float = 6.0, wobble: float = 9.0) -> None:
    """Cut a cell's exposed flank along a ragged, dry-brushed edge. The wobble dies away at
    the cell's top and bottom, so stacked flanks meet."""
    C.carve_side(cell, left, seed, inset=inset, wobble=wobble)


def slab_atlas(slab: np.ndarray, body: np.ndarray, seed: int, shade, reach: int = 14, hard_from: int = 44,
               variants: int = 4, scale: float | None = None) -> np.ndarray:
    """A layered-hill strip atlas (HillAutotile.KindStrip) from a painted slab.

    `slab`  a flattened, keyed slab at source size: its walking line on row 0, its own
            ragged underside below. It is made to repeat every `variants` cells and ends
            `reach` px above the bottom of a cell.
    `scale` None fits the whole slab, underside and all, into that height. A larger factor
            draws the slab bigger — a thicker cap, bolder stones — and lets the body's paint
            be dragged over whatever no longer fits, along a dry-brushed edge.
    `body`  the deep material under it (`variants x 1` cells, periodic both ways).

    Layer 1 is the slab laid over the body; layers 2 and 3 are the bare body; layer 4 is the
    body shaded toward a closed bottom edge. Every row therefore begins and ends on the bare
    body, which is what lets any row sit on any other (§2.3, boundary-neutral rows). The
    bottom is closed on purpose: these blocks stand on other ground as often as they hang.
    """
    period = variants * CELL
    tall = CELL - reach
    solid = slab[..., 3] > 0.5
    depth = int(np.nonzero(solid.any(axis=1))[0].max()) + 1            # rows of paint, source px
    fit = tall / depth
    scale = fit if scale is None else max(scale, fit)
    rows = min(depth, int(np.ceil(tall / scale)))
    overlap_src = int(round(48 / scale))
    need_src = int(round(period / scale)) + overlap_src
    if slab.shape[1] < need_src:
        raise ValueError(f"slab is {slab.shape[1]} px wide; {variants} cells need {need_src}")
    x0 = (slab.shape[1] - need_src) // 2
    piece = slab[:rows, x0:x0 + need_src]
    small = resize(piece, int(round(need_src * scale)), tall)
    if scale > fit * 1.02:
        # the slab is deeper than the row: the body is brushed over its foot
        xx, yy = C.grid(tall, small.shape[1])
        swell = (C.fbm(xx / 120.0, yy * 0.0 + 4.2, seed + 3, octaves=2) - 0.5) * 20.0
        drag = (C.fbm(xx / 30.0, yy / 2.3, seed + 4, octaves=3) - 0.5) * 16.0
        small[..., 3] *= 1.0 - C.smoothstep(-0.8, 0.8, yy - (tall - 22.0 + swell + drag))
    layer1 = wrap(small, period, small.shape[1] - period, seed, hard_from=hard_from)

    def render(g, layer, open_left, open_right):
        cell = C.cut(body, g)
        if layer == 0:
            cell[:8, :, 3] = 0.0                                       # the top edge is the slab's alone
            C.over_img(cell, layer1[:, g * CELL:(g + 1) * CELL])
        elif layer == 3:
            gx, gy = C.grid(CELL, CELL)
            C.tint_inside(cell, shade, C.smoothstep(CELL - 54.0, CELL - 4.0, gy) * 0.62)
        if open_left:
            side(cell, True, seed + 11 + g)
        if open_right:
            side(cell, False, seed + 23 + g)
        return cell

    return C.build_hill_atlas(render, variants)


# ------------------------------------------------------------------ character frames

def frames(rgba: np.ndarray, boxes, cell_w: int, cell_h: int, baseline: int, body_width: float | None = None,
           measure: int = 0, flip: bool = False, nudge=None) -> tuple[np.ndarray, float, int]:
    """Pack a character's poses into one sheet of equal cells that share a ground line.

    Every pose is scaled by the SAME factor, so the character does not breathe between
    frames: 1 (the sheet's own pixels, as the fighters' sheets are kept) when `body_width`
    is None, else the factor that makes pose `measure` that many px wide. Each pose stands
    on `baseline` (its main piece's lowest paint) and is centred on the middle of its lower
    half, which stays put when a claw is raised. `flip` mirrors art that was drawn facing
    left. `nudge` is {index: (dx, dy)} for the pose the rule gets wrong. Returns the sheet,
    the scale used and the width of pose `measure` on the sheet (what a scene sizes by)."""
    alpha = rgba[..., 3]
    crops = []
    for box in boxes:
        x0, y0, x1, y1 = trim(alpha, box)
        crops.append(rgba[y0:y1, x0:x1])
    mx0, _, mx1, _ = main_piece(crops[measure][..., 3])
    scale = 1.0 if body_width is None else body_width / max(1, mx1 - mx0)
    measured = int(round((mx1 - mx0) * scale))
    cols = int(np.ceil(np.sqrt(len(crops))))
    rows = int(np.ceil(len(crops) / cols))
    sheet = C.new(rows * cell_h, cols * cell_w)
    for i, crop in enumerate(crops):
        if flip:
            crop = crop[:, ::-1]
        small = crop if scale == 1.0 else resize(crop, crop.shape[1] * scale, crop.shape[0] * scale)
        bx0, by0, bx1, by1 = main_piece(small[..., 3])
        lower = small[(by0 + by1) // 2:by1, :, 3]
        weight = lower.sum(axis=0)
        cx = float((weight * np.arange(small.shape[1])).sum() / max(1e-6, weight.sum()))
        dx, dy = (nudge or {}).get(i, (0, 0))
        x = int(round(cell_w / 2 - cx)) + dx
        y = baseline - by1 + dy
        if x < 0 or y < 0 or x + small.shape[1] > cell_w or y + small.shape[0] > cell_h:
            raise ValueError(f"pose {i} ({small.shape[1]}x{small.shape[0]} at {x},{y}) leaves its {cell_w}x{cell_h} cell")
        cy0, cx0 = (i // cols) * cell_h, (i % cols) * cell_w
        C.over_img(sheet[cy0:cy0 + cell_h, cx0:cx0 + cell_w], small, x=x, y=y)
    return sheet, scale, measured
