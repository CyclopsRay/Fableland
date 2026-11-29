#!/usr/bin/env python3
"""The Vanilla Kingdom's sea things as VARIANTS: several of each kind, each whole, each a tile
of its own with a reflection of its own — for substitution. The owner (2026-11-29): "each layer
should have their own drawing … when drawing the island, even on the concept there is only one
or two, but as long as there is room, you can let it draw more for substitution. Water house,
lighthouse and kayak are the same."

One free sheet per kind (`vk_castle_prompts.json`, kind "variants", painted from the castle
concept so they share its hand): islands, lighthouses, boats and kayaks, houses on stilts. Each
thing stands on one level line at its base (its waterline); it is cut out, scaled with its
sheet (one scale per sheet, so a reef stays smaller than a sea stack), set on a canvas of even
metres with its waterline on the canvas's bottom edge, and given a reflection piece mirrored
column by column about that line (`WaterFx` ripple in the game).

They join an area's set as LIBRARY pieces: exported and registered like kit pieces, listed in
`backdrop.json` under "kit" with `"layer": "Library"` and `"variant"` (the kind), placed by a map
builder where it wants them (`backdrops.stand`), never laid by `backdrops.lay`.
"""

from __future__ import annotations

from pathlib import Path

import numpy as np

import aikit as A
import common as C
import vk_castle as V

PX = V.PX

# sheet -> (kind, key, the tallest piece's height in metres, what the pieces are, left to right, top row first)
SHEETS = {
    "VKC-VK-ISLANDS": ("island", "magenta", 3.2,
                       ["a tall narrow sea stack", "a low reef of flat rocks", "a round rocky islet with two palms",
                        "a long low island with a green top and a pale beach", "two jagged rocks",
                        "a high island with a cypress and an old wall"]),
    "VKC-VK-LIGHTHOUSES": ("lighthouse", "magenta", 5.0,
                           ["a red-and-white striped lighthouse on a rocky islet with a keeper's house and palms",
                            "a short white lighthouse with a coral roof and a house on a flat rock",
                            "a tall slim pale lighthouse on a steep crag",
                            "a small lighthouse at the end of a stone breakwater"]),
    "VKC-VK-BOATS": ("boat", "magenta", 2.6,
                     ["a small sailboat with a white sail", "a small sailboat with a coral sail",
                      "a two-masted sailing boat", "a wooden rowing boat", "a kayak with a paddle across it",
                      "a red-and-white kayak", "a little fishing boat with a cabin", "a flat barge with crates"]),
    "VKC-VK-WATERHOUSES-B": ("waterhouse", "green", 4.5,
                             ["a thatched fisherman's hut on stilts with a ladder",
                              "a plaster cottage with a coral roof on stone piers",
                              "an open wooden boathouse on posts with a landing stage",
                              "a round thatched hut on stilts with a plank walkway"]),
}


def cut(src: Path, sheet: str, key: str, count: int) -> list:
    """The sheet's pieces as tight RGBA crops, top row first, each row left to right."""
    img = V.magenta_strict(src, sheet) if key == "magenta" else V.green(src, sheet)
    parts = V.separate(img[..., 3], min_px=1500)
    parts = sorted(parts, key=lambda t: (t[1][3] + t[1][1]) / 2.0)          # by height on the sheet
    rows, row = [], []
    for mask, box in parts:                                                 # rows: pieces whose middles share a band
        if row and abs((box[1] + box[3]) / 2 - (row[0][1][1] + row[0][1][3]) / 2) > V.FH / 6:
            rows.append(row)
            row = []
        row.append((mask, box))
    if row:
        rows.append(row)
    ordered = [p for r in rows for p in sorted(r, key=lambda t: t[1][0])]
    if len(ordered) != count:
        raise ValueError(f"{sheet}: expected {count} pieces, found {len(ordered)}")
    out = []
    for mask, (x0, y0, x1, y1) in ordered:
        part = img * mask[..., None]
        out.append(part[y0:y1, x0:x1].copy())
    return out


def reflection(piece: np.ndarray, sea_rgb, squash: float = 0.7, depth_m: float = 2.0, strength: float = 0.5,
               fade: float = 1.5, tint: float = 0.35) -> np.ndarray:
    """The thing's reflection, `depth_m` deep, as the rows under its waterline. A variant stands on
    one level line (its bottom edge), so it mirrors about that line — a sail overhanging the hull
    mirrors there too, not about its own lowest paint (the column-wise mirror is for in-place sheets,
    where things stand at different depths) — squashed, fading with depth, tinted toward the sea."""
    h = piece.shape[0]
    depth = int(round(depth_m * PX))
    out = np.zeros((depth, piece.shape[1], 4), np.float32)
    sea = np.asarray(sea_rgb, np.float32)
    for r in range(depth):
        s = h - 1 - int(round((r + 1) / squash))
        if s < 0:
            break
        k = (1.0 - r / depth) ** fade
        out[r, :, :3] = piece[s, :, :3] * (1 - tint) + sea * tint
        out[r, :, 3] = piece[s, :, 3] * strength * k
    return out


def add(bd, src: Path, sea_rgb, provenance=None) -> dict:
    """Cut every variant sheet into `bd` as library pieces (and their reflections). Returns
    {kind: [(tile, size_m), …]} for the map builder."""
    made = {}
    for sheet, (kind, key, tall_m, names) in SHEETS.items():
        crops = cut(src, sheet, key, len(names))
        spm = max(c.shape[0] for c in crops) / tall_m                         # sheet px per metre, one per sheet
        for i, (crop, what) in enumerate(zip(crops, names)):
            w_m, h_m = crop.shape[1] / spm, crop.shape[0] / spm
            cw, ch = V.even_up(w_m + 0.25), V.even_up(h_m)
            W, H = int(round(cw * PX)), int(round(ch * PX))
            small = A.resize(crop, w_m * PX, h_m * PX)
            canvas = C.new(H, W)
            x = (W - small.shape[1]) // 2
            canvas[H - small.shape[0]:, x:x + small.shape[1]] = small            # the waterline on the canvas's bottom
            tile = f"deco.vkv_{kind}_{i + 1}"
            bd.kit_piece(tile, f"{kind.capitalize()} {i + 1}", canvas, (cw, ch), (0.0, -ch),
                         f"A variant of the realm's sea things: {what}; whole, its base one level waterline on the "
                         "canvas's bottom edge.", sheet, layer="Library", variant=kind, waterline="bottom")
            r = reflection(small, sea_rgb)
            rh = V.even_up(r.shape[0] / PX)
            rc = C.new(int(round(rh * PX)), W)
            rc[:r.shape[0], x:x + r.shape[1]] = r
            bd.kit_piece(tile + "_refl", f"{kind.capitalize()} {i + 1} (reflection)", rc, (cw, rh), (0.0, 0.0),
                         "Its reflection in the sea, made by code: mirrored about its waterline (the canvas's top "
                         "edge), fading, tinted.", sheet, fx="ripple", layer="Library", variant=kind + "_refl",
                         waterline="top")
            made.setdefault(kind, []).append((tile, (cw, ch)))
    return made
