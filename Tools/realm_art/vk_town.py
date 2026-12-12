#!/usr/bin/env python3
"""The Vanilla Kingdom's harbour town — the approved concept VKC-VK-TOWN-A, generated ONE RUN
PER STANDARD LAYER (the owner's method; `Docs/Art/RealmRepaintPipeline.md` §10) and cut with the
castle's helpers (`vk_castle.py`). It is the test of the method: the castle took 15 sheets cut
feature by feature; this scene took seven runs (one per layer, Near in two) and the recipe below
is mostly the layer list.

Runs (`vk_town_prompts.json`): Sky (plate), Far, Middle, Near (buildings), Props (what stands on
the quay — Near's second run), Quay (Battlefield and Front in one run, split at the walking
line), Foreground (free, chroma green).

Usage:  /opt/homebrew/bin/python3 Tools/realm_art/vk_town.py --demo <dir> [--notes notes.html]
        /opt/homebrew/bin/python3 Tools/realm_art/vk_town.py --export     # the game's tiles (then build_harbour_map.py)
"""

from __future__ import annotations

import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image

import aikit as A
import backdrop as B
import common as C
import vk_castle as V

REALM, SET, AREA = "VanillaKingdom", "vk", "Town"
CLASS = "VanillaKingdomTownTileSet"
CONCEPT = "VKC-VK-TOWN-A"
RECIPE = Path(__file__).with_name("vk_town_prompts.json")
MAP_W_M = 56.0            # the harbour map's width (Tools/realm_maps/build_harbour_map.py): the quay's strips span it
BELOW_M = 6.0             # the map's bottom under the walking line: the start screen's (20.25 - 14.25)
FW, FH, FPX, WALK_Y, WALK_M, PX = V.FW, V.FH, V.FPX, V.WALK_Y, V.WALK_M, V.PX


def provenance(sheet_id: str) -> dict:
    return {"source": sheet_id, "model": "GPT Image 2.5 (Tripo Studio web)", "concept": CONCEPT}


def periodic(img: np.ndarray, y0: float, y1: float, period_m: float = 34.0, over_m: float = 2.0, wide_m: float = MAP_W_M,
             lead_m: float = 2.0, seed: int = 0) -> np.ndarray:
    """A full-width band of an in-place sheet (frame rows y0..y1) made periodic and laid wider
    than the screen, its phase the frame's: the strip starts `lead_m` left of the screen."""
    band = V.sample(img, 0, y0, FW, y1, int(round(36.0 * PX)), int(round((y1 - y0) / FPX * PX)))
    tile = A.wrap(band, int(period_m * PX), int(over_m * PX), seed=seed, hard_from=0)
    strip = np.concatenate([tile] * (int(wide_m / period_m) + 2), axis=1)
    return np.roll(strip, int(round(lead_m * PX)), axis=1)[:, :int(wide_m * PX)]


def on_canvas(strip: np.ndarray, top_m: float, offset_m: float, height_m: float):
    """A band on a canvas of whole even metres: the canvas starts `top_m` from the walking line,
    the band `offset_m` below the canvas's top. Returns (canvas, (w_m, h_m))."""
    h = int(round(V.even_up(height_m) * PX))
    canvas = C.new(h, strip.shape[1])
    y = int(round(offset_m * PX))
    rows = min(strip.shape[0], h - y)
    canvas[y:y + rows] = strip[:rows]
    return canvas, (strip.shape[1] / PX, h / PX)


def build(src: Path):
    concept = V.opaque(src, CONCEPT)
    sky = V.opaque(src, "VKC-VK-TOWN-SKY")
    far = V.magenta_strict(src, "VKC-VK-TOWN-FAR")
    mid = V.magenta(src, "VKC-VK-TOWN-MIDDLE")
    near = V.magenta(src, "VKC-VK-TOWN-NEAR")
    props = V.magenta(src, "VKC-VK-TOWN-PROPS")
    quay = V.magenta(src, "VKC-VK-TOWN-QUAY")
    fore = V.green(src, "VKC-VK-TOWN-FORE-B")
    harbour = V.magenta_strict(src, "VKC-VK-TOWN-HARBOUR")       # Middle 2: the pier, the hut on stilts, the moored boats
    # the horizon: the sky plate's strongest level edge, away from the sun
    lum = sky[..., :3] @ np.array([0.3, 0.59, 0.11], np.float32)
    cols = np.r_[100:1050, 1450:1700]
    grad = np.abs(np.diff(lum[200:700, cols], axis=0)).mean(axis=1)
    horizon_y = 200 + int(np.argmax(grad)) + 1
    far[260:640, 1120:1338, 3] = 0.0                     # the Far run repeated the sun and its reflection: the Sky's
    qtop = V.alpha_box(np.where(np.arange(FH)[:, None] < WALK_Y, quay[..., 3], 0.0), 0.3)[1]
    props[int(qtop) + 3:, :, 3] = 0.0                    # the Props run painted the quay under them: the Quay's
    # One thing, one layer — by the scene's own layout, not by subtracting one run from another
    # (that took cream houses for a cream wall and hollowed the island; the owner saw it):
    # * the Far run repeated the boats moored in the harbour: they are the Middle run's
    far[412:, 640:1060, 3] = 0.0
    # * it painted sea beside its far land too (by the sun's column, at the headland's foot) and
    #   streaks under it: far land meets the horizon and only the headland stands in the sea, so
    #   below the horizon the Far run keeps the headland's mass alone (from x 1400 down to its
    #   waterline). Its far range then lies on the horizon and goes with the Sky, as it should
    far[horizon_y + 2:, :1400, 3] = 0.0
    far[462:, :, 3] = 0.0
    far[370:, 1300:1400, 3] = 0.0                        # the far land the patch held: cut square, it read as a stub
    far[:, FW - 48:, 3] *= np.linspace(1.0, 0.0, 48, dtype=np.float32)   # a cloud the frame cut fades out, not a square edge
    # * the harbour things (pier, hut on stilts, moored boats) have their own run and layer
    #   (Middle 2): things that stand together are one layer, and they move between the hillside
    #   across the bay and the quay. The Near run's hut goes (the Harbour run has it); the Middle
    #   run keeps only the hillside: nothing below its waterline, and where the harbour's masts and
    #   sails stood in front of its foot, the notch is filled from the rock around it
    near[395:700, 425:700, 3] = 0.0
    # The hillside's waterline is measured on the hillside alone: above the pier's deck (row 540)
    # and off what the harbour run has (its median over every column took the pier's feet: 596).
    # Where the harbour's sails and hut stood before its foot, the notch is grown in from the rock
    # around it, between the hillside's top edge and its waterline — never into the sky above it
    rows = np.arange(FH)[:, None]
    taken = V.dilate(harbour[..., 3] > 0.3, 8) & (mid[..., 3] > 0.3)     # 8 px: the two runs' masts differ by a few
    above = (mid[..., 3] > 0.5) & ~taken & (rows < 540)
    has = above.any(axis=0)
    foot = np.where(has, FH - 1 - np.argmax(above[::-1], axis=0), -1)
    top = np.where(has, np.argmax(above, axis=0), FH)
    island_wl = int(np.percentile(foot[has], 90))
    mid[..., 3] = np.where(taken, 0.0, mid[..., 3])
    # under the notch the foot is the one on either side of it (the lowest foot within 150 px), and
    # each column of the notch takes the rock just above it, mirrored down: the paint's own grain
    # (a blur smeared it, and pulled the foam's white up into the sails' shapes)
    reach = np.array([foot[max(0, x - 150):x + 151].max() for x in range(FW)])
    notch = taken & has[None, :] & (rows >= top[None, :]) & (rows < reach[None, :])
    for x in np.nonzero(notch.any(axis=0))[0]:
        ys = np.nonzero(notch[:, x])[0]
        starts = np.r_[ys[0], ys[1:][np.diff(ys) > 1]]
        for a in starts:
            b = a
            while b < FH and notch[b, x]:
                b += 1
            rock = np.nonzero(above[int(top[x]):a, x])[0][::-1] + int(top[x])     # painted rows above the run, nearest first
            if not len(rock):
                continue
            for i in range(b - a):
                mid[a + i, x, :3] = mid[rock[i % len(rock)], x, :3]
            mid[a:b, x, 3] = 1.0
    mid[island_wl + 6:, :, 3] = 0.0
    dedup = {"island waterline": island_wl}

    # where the concept shows its background (no structure, no corner foliage, no boat)
    struct = (near[..., 3] > 0.3) | (props[..., 3] > 0.3) | (quay[..., 3] > 0.3)
    struct[620:, :380] = True
    struct[:300, :480] = True
    struct[560:, 1540:] = True
    background = ~V.dilate(struct, 6)

    horizon_m = V.screen_y(horizon_y)

    bd = B.Backdrop(REALM, SET, "VK", CLASS, horizon_m, V.CANVAS, provenance=provenance, area=AREA)
    # the standard layers; this scene's Middle is two parallax steps (RealmRepaintPipeline.md §10.1)
    for name, px, front in (("Sky", 0.02, False), ("Far", 0.06, False), ("Middle 1", 0.2, False),
                            ("Middle 2", 0.6, False), ("Foreground", 1.2, True)):
        bd.layer(name, px, front=front)
    brief = ("Vanilla Kingdom harbour town at golden hour, mid-century gouache: one run per standard layer from the "
             "approved concept VKC-VK-TOWN-A (GPT Image 2.5, image-to-image), cut by Tools/realm_art/vk_town.py.")

    def piece(tile, name, layer, img, box, subject, sheet, edge=False, pad_m=0.25):
        canvas, (xm, ym), size = V.inplace(img, box, edge=edge, pad_m=pad_m)
        bd.piece(tile, name, layer, canvas, size, (xm, ym - horizon_m), subject, sheet)

    # Sky — the plate, graded row by row to the concept where the concept shows sky or sea
    vis = background & ~V.dilate((far[..., 3] > 0.2) | (mid[..., 3] > 0.2), 8)
    sk = V.grade_rows(sky, concept, vis)
    piece("deco.vkt_sky", "Town Sky and Sea", "Sky", sk, (-1.0 * FPX, V.frame_y(-0.75), FW + 1.0 * FPX, V.frame_y(21.5)),
          "The evening sky, the low sun and its glow, the calm sea with the sun's reflection, down to the bottom.",
          "VKC-VK-TOWN-SKY", edge=True, pad_m=0.0)

    # Far — every far thing in one run (the sun and its reflection are the Sky's)
    fg = V.grade(far, concept, background & (far[..., 3] > 0.9))
    fg[..., 2] = np.where(fg[..., 1] > fg[..., 0] * 0.7, fg[..., 2], np.minimum(fg[..., 2], fg[..., 1] + 0.03))
    ripple = set()

    def with_reflection(tile, name, layer, part, box, subject, sheet):
        dedup[tile] = V.trim_foot(part, sk)                 # the water painted round its foot
        piece(tile, name, layer, part, box, subject, sheet)
        r = V.reflect(part, sk, horizon_y)
        if r is not None and (r[..., 3] > 0.05).sum() > 300:
            piece(tile + "_refl", name + " (reflection)", layer, r, V.alpha_box(r[..., 3], 0.02),
                  "Its reflection in the sea, made by code: mirrored about its waterline, fading, tinted.", sheet)
            ripple.add(tile + "_refl")

    for i, (mask, box) in enumerate(V.separate(fg[..., 3])):
        x0, y0, x1, y1 = box
        # far land lying on the horizon (a mountain range) barely moves: it goes with the Sky
        distant = abs(y1 - horizon_y) < 16 and (y1 - y0) < 0.4 * (x1 - x0) and y0 > 250
        with_reflection(f"deco.vkt_far_{i + 1}", f"Far {i + 1}", "Sky" if distant else "Far", fg * mask[..., None], box,
                        "A far thing of the town's view: a cloud, the hazy mountain, the lighthouse headland, a far sail.",
                        "VKC-VK-TOWN-FAR")

    # Middle — the hillside town, the moored boats, the pier
    mg = V.grade(mid, concept, background & (mid[..., 3] > 0.9))
    for i, (mask, box) in enumerate(V.separate(mg[..., 3])):
        with_reflection(f"deco.vkt_mid_{i + 1}", f"Hillside {i + 1}", "Middle 1", mg * mask[..., None], box,
                        "The hillside town across the bay: small white houses, palms, cypresses, its rocky foot.",
                        "VKC-VK-TOWN-MIDDLE")

    # Middle 2 — the harbour things behind the quay, from their own run
    hg = V.grade(harbour, concept, background & (harbour[..., 3] > 0.9))
    for i, (mask, box) in enumerate(V.separate(hg[..., 3], min_px=800)):
        # a boat whose waterline lies well above the harbour's is out on the bay: it moves with the hillside
        out_on_bay = box[3] < island_wl + 40
        with_reflection(f"deco.vkt_harbour_{i + 1}", f"Harbour {i + 1}", "Middle 1" if out_on_bay else "Middle 2",
                        hg * mask[..., None], box,
                        "A harbour thing standing in the water behind the quay: the pier on stilts, the thatched hut, a moored boat.",
                        "VKC-VK-TOWN-HARBOUR")

    # Near — two runs: the buildings, then what stands on the quay before them (cut at the walking line)
    def kit(tile, name, img, box, subject, sheet, layer="Near", **meta):
        x0, y0, x1, y1 = box
        xm = V.half_down(x0 / FPX)
        top_m = V.half_down((y0 - WALK_Y) / FPX)
        wm = V.even_up(x1 / FPX - xm)
        hm = V.even_up((y1 - WALK_Y) / FPX - top_m)
        canvas = V.sample(img, xm * FPX, WALK_Y + top_m * FPX, (xm + wm) * FPX, WALK_Y + (top_m + hm) * FPX,
                          int(wm * PX), int(hm * PX))
        bd.kit_piece(tile, name, canvas, (wm, hm), (xm, top_m), subject, sheet, layer=layer, **meta)

    # the quay's far band (the paving behind the fighters' feet) lies behind every building
    qb = quay.copy()
    qb[int(WALK_Y):, :, 3] = 0.0
    qtop = V.alpha_box(qb[..., 3], 0.3)[1]
    band = periodic(qb, qtop - 4, WALK_Y, seed=505)
    band_m = band.shape[0] / PX
    canvas, size = on_canvas(band, -2.0, 2.0 - band_m, 2.0)
    bd.kit_piece("deco.vkt_quay_back", "Quay paving (far band)", canvas, size, (-2.0, -2.0),
                 "The quay's paving behind the walking line.", "VKC-VK-TOWN-QUAY", layer="Near", copiesAt=[-2.0])
    nb = near.copy()
    # a wall the frame cut ends in a shade band, so it reads as a corner and not a cut
    edge = np.nonzero(nb[:, FW - 2, 3] > 0.5)[0]
    if len(edge):
        nb[edge.min():edge.max(), FW - 14:, :3] = nb[edge.min():edge.max(), FW - 14:, :3] * 0.78
    for i, (mask, box) in enumerate(V.separate(nb[..., 3], min_px=2000)):
        kit(f"deco.vkt_building_{i + 1}", f"Building {i + 1}", nb * mask[..., None], box,
            "A building of the harbour: white plaster, coral tiles, a balcony, a hut on stilts, a floating rock ledge.",
            "VKC-VK-TOWN-NEAR")
    pr = props.copy()
    for i, (mask, box) in enumerate(V.separate(pr[..., 3], min_px=600)):
        kit(f"deco.vkt_prop_{i + 1}", f"Quay Prop {i + 1}", pr * mask[..., None], box,
            "What stands on the quay: a striped market stall, the crane and its crates, a bollard.",
            "VKC-VK-TOWN-PROPS", layer="Near")

    # Battlefield and Front — the quay below the walking line, periodic: its light cap, then its face
    qf = quay.copy()
    qf[:int(WALK_Y), :, 3] = 0.0
    qbot = V.alpha_box(qf[..., 3], 0.3)[3]
    cap_px = int(round(V.CAP_M * FPX))
    cap = periodic(qf, WALK_Y, WALK_Y + cap_px, seed=507)
    face = periodic(qf, WALK_Y + cap_px, qbot, seed=509)
    canvas, size = on_canvas(cap, 0.0, 0.0, 2.0)
    bd.kit_piece("deco.vkt_quay_top", "Quay top", canvas, size, (-2.0, 0.0),
                 "The quay's pale paving at the walking line: what the fighters stand on, the lightest band.",
                 "VKC-VK-TOWN-QUAY", layer="Battlefield", copiesAt=[-2.0])
    face_top = cap_px / FPX
    canvas, size = on_canvas(face, 0.0, face_top, face_top + face.shape[0] / PX)
    bd.kit_piece("deco.vkt_quay_face", "Quay face", canvas, size, (-2.0, 0.0),
                 "The quay's stone face of big blocks, the steps, the mooring posts and chains, the jetty posts.",
                 "VKC-VK-TOWN-QUAY", layer="Front", copiesAt=[-2.0], front=True)

    # Foreground — the free sheet's four pieces, fitted to the corners the concept frames
    # the sheet was asked as four quarters; the palm's fronds touch the boat's mast, so the boat is
    # told apart by where it is (its sail and mast right of x 1300 from row 470, its hull lower)
    yy, xx = np.mgrid[0:FH, 0:FW]
    boat_mask = ((yy >= 470) & (xx >= 1300)) | ((yy >= 600) & (xx >= 1150))
    parts = {}
    for name, mask in (("leaves", (xx < FW / 2) & (yy < FH / 2)), ("rocks", (xx < FW / 2) & (yy >= FH / 2)),
                       ("boat", boat_mask & (xx >= FW / 2)), ("palm", (xx >= FW / 2) & ~boat_mask)):
        part = fore.copy()
        part[..., 3] *= mask
        parts[name] = part
    names = ["leaves", "palm", "rocks", "boat"]
    # (middle x, height, base row) of each piece where the concept frames it; the palm hangs in from
    # the top-left corner as the concept's does: only its crown and upper trunk, the trunk leaving the
    # screen's left edge (its foot and the bush at it would float in the air)
    places = {"leaves": (3.2, 7.6, V.frame_y(21.0)), "palm": (2.25, 7.75, V.frame_y(7.0)),
              "rocks": (11.5, 2.6, V.frame_y(21.2)), "boat": (33.6, 8.3, V.frame_y(20.0))}
    for name in names:
        part = parts[name]
        cx_m, tall_m, base_y = places[name]
        x0, y0, x1, y1 = V.alpha_box(part[..., 3], 0.3)
        if name == "palm":
            y1 = y0 + int(0.62 * (y1 - y0))
        s = tall_m * FPX / (y1 - y0)
        fw, fh = (x1 - x0) * s, (y1 - y0) * s
        img, margin = V.place_free(part[y0:y1, x0:x1], cx_m * FPX - fw / 2, base_y - fh, fw, fh)
        canvas, (xm, ym), size = V.inplace(img, (cx_m * FPX - fw / 2, base_y - fh, cx_m * FPX + fw / 2, base_y), origin=margin)
        bd.piece(f"deco.vkt_fore_{name}", f"Foreground {name}", "Foreground", canvas, size, (xm, ym - horizon_m),
                 f"The foreground {name}, nearer than the fight.", "VKC-VK-TOWN-FORE-B")
    # ---- the water, live (the page and, later, the game's effect): where the quay meets it, the
    # feet of the posts, its colour in the concept, and the realm's foam kit laid along it
    cols = np.arange(FW)
    solid = qf[..., 3] > 0.5
    bottoms = np.where(solid.any(axis=0), FH - 1 - np.argmax(solid[::-1], axis=0), -1)
    face_cols = (cols > 200) & (cols < 1300) & (bottoms > 0)
    wl = float(np.median(bottoms[face_cols]))
    deep = bottoms > wl + 12
    posts, start = [], None
    for x in range(FW):
        if deep[x] and start is None:
            start = x
        elif not deep[x] and start is not None:
            if 8 <= x - start <= 120:
                posts.append((start + x) / 2.0)
            start = None
    below = concept[int(wl) + 30:int(wl) + 110, 500:1300, :3].reshape(-1, 3).mean(axis=0)
    tint = "#%02X%02X%02X" % tuple(int(round(v * 255)) for v in below)
    foam = V.magenta(src, "VKC-VK-TOWN-FOAM")
    period_quay = 34.0
    water = dict(sea_top_m=horizon_m, sway_m=0.12, waterline_m=V.screen_y(wl), tint=tint, tint_alpha=0.22,
                 reflect=0.8, squash=0.8, wobble_m=0.12, fade=0.7, foam=[])
    rows = A.bands(foam[..., 3], min_rows=20)             # the strips, top to bottom, then the row of splashes
    strips, splash_top = rows[:-1], rows[-1][0]
    tall_m = 0.45
    for i, (y0, y1) in enumerate(strips):
        band = foam[y0:y1]
        scale = tall_m * PX / (y1 - y0)
        wide = A.resize(band, band.shape[1] * scale, tall_m * PX)
        period = int(max(2.0, 2.0 * np.floor((wide.shape[1] / PX - 1.0) / 2.0)) * PX)     # whole even metres, a metre to spare for the wrap
        tile = A.wrap(wide, period, min(PX, wide.shape[1] - period), seed=600 + i, hard_from=0)
        p_m = tile.shape[1] / PX
        n = len(strips)
        copies = [-2.0 + (n * j + i) * p_m for j in range(int(60 / (n * p_m)) + 2)]
        water["foam"].append(dict(image=tile, size_m=(p_m, tall_m), y_m=V.screen_y(wl) - 0.34, copies=copies, phase=i * 2.1,
                                  kind="strip"))
    splash = foam.copy()
    splash[:splash_top, :, 3] = 0.0
    sparts = V.separate(splash[..., 3], min_px=1500)
    for i, (mask, box) in enumerate(sparts[:3]):
        x0, y0, x1, y1 = box
        crop = (splash * mask[..., None])[y0:y1, x0:x1]
        h_m = 1.1
        w_m = (x1 - x0) * h_m / (y1 - y0)
        xs = [px / FPX for j, px in enumerate(posts) if j % len(sparts[:3]) == i]
        copies = [x - w_m / 2 + period_quay * r for x in xs for r in (0, 1)]
        water["foam"].append(dict(image=crop, size_m=(w_m, h_m), y_m=V.screen_y(wl) - h_m + 0.25, copies=copies,
                                  phase=0.9 + i * 1.3, kind="splash"))
    return bd, concept, dict(horizonY=horizon_y, waterlineY=wl, posts=[round(p) for p in posts], tint=tint, water=water,
                             removed=dedup, ripple=ripple, quay=quay, quay_face_cols=face_cols)


def export(src: Path) -> dict:
    """The town as GAME tiles (`Docs/Art/RealmRepaintPipeline.md` §10.7): the layer set and the
    kit with their water effects (`WaterFx`), the foam kit, the near water's mirror and the quay's
    ground. `Tools/realm_maps/build_harbour_map.py` lays them as the concept stands them."""
    bd, concept, notes = build(src)
    water = notes["water"]
    for p in bd.pieces:                                   # the game draws the sea below the horizon; reflections ripple
        if p["tile"] == "deco.vkt_sky":
            p["fx"] = B.ocean_fx(p)                       # the generated sea, the sun's path under the sun
        elif p["tile"] in notes["ripple"]:
            p["fx"] = "ripple"
    # the foam kit: the strips along the waterline, the splashes at the posts' feet. A kit place is
    # on the half-metre lattice through the walking line; the foam sits inside its canvas where the
    # page draws it
    k = {"strip": 0, "splash": 0}
    for f in water["foam"]:
        kind = f["kind"]
        k[kind] += 1
        w_m, h_m = f["size_m"]
        top = f["y_m"] - WALK_M
        top0 = V.half_down(top)
        off = top - top0
        cw, ch = (w_m if kind == "strip" else V.even_up(w_m)), V.even_up(off + h_m)
        canvas = C.new(int(round(ch * PX)), int(round(cw * PX)))
        img = A.resize(f["image"], int(round(w_m * PX)), int(round(h_m * PX)))
        y = int(round(off * PX))
        canvas[y:y + img.shape[0], :img.shape[1]] = img[:canvas.shape[0] - y]
        copies = [round(x * 2.0) / 2.0 for x in f["copies"]]
        bd.kit_piece(f"deco.vkt_foam_{kind}_{k[kind]}", f"Foam {kind} {k[kind]}", canvas, (cw, ch), (copies[0], top0),
                     "Foam where the sea meets the quay: a breaking strip along the waterline, or the splash at a post's foot.",
                     "VKC-VK-TOWN-FOAM", fx="foam", layer="Foam", copiesAt=copies)
    # the near water's mirror: from the waterline down to the map's bottom, in modules the map repeats
    wl_m = water["waterline_m"] - WALK_M
    mh = V.even_up(BELOW_M - wl_m)
    mtop = BELOW_M - mh
    mw = 8.0
    mirror = np.ones((int(mh * PX), int(mw * PX), 4), np.float32)
    bd.kit_piece("deco.vkt_mirror", "Near water mirror", mirror, (mw, mh), (-2.0, mtop),
                 "The near water: it mirrors what the screen shows above the waterline, live (WaterFx mirror).",
                 "VKC-VK-TOWN-QUAY", fx="mirror top=%.4f tint=%s" % ((wl_m - mtop) / mh, notes["tint"]), layer="Mirror",
                 copiesAt=[-2.0 + mw * j for j in range(int(MAP_W_M // mw))])
    # the quay's ground: a strip atlas from the quay's own cap and stones (the walls, the floor's cells)
    quay, cols = notes["quay"], np.nonzero(notes["quay_face_cols"])[0]
    W0 = int(WALK_Y)
    slab = A.flatten_top(quay[W0:W0 + 80, cols.min():cols.max()])
    # the body is the cap's sunlit stone a shade down (the face's own is in shadow: as a wall at the
    # map's end it read as a hole); the cap stays the lightest thing, as every standable top must
    stone = quay[W0 + 2:W0 + 14, cols.min():cols.max()]
    stone = stone[stone[..., 3] > 0.9][:, :3]
    base = np.median(stone, axis=0) * 0.82
    hexc = lambda c: "#%02X%02X%02X" % tuple(int(round(min(max(v, 0.0), 1.0) * 255)) for v in c)
    body = A.streaked(4, hexc(base), [(hexc(base * 0.86), 0.22), (hexc(base * 1.07), 0.12)], 707, length=230.0, width=9.0)
    atlas = A.slab_atlas(slab, body, seed=711, shade=C.rgb(hexc(base * 0.55)), reach=25, hard_from=40)
    atlas_path = C.save_fill(atlas, REALM, "Ground", "ground_vkt_quay_atlas")
    path = C.save_fill(atlas[0:C.CELL, C.CELL:2 * C.CELL], REALM, "Ground", "ground_vkt_quay")
    C.write_manifest(path, "ground.vkt_quay", "Quay Stone", "Ground", 1, 1,
                     "Vanilla Kingdom harbour quay, cut from the Quay run (VKC-VK-TOWN-QUAY) by Tools/realm_art/vk_town.py: "
                     "its pale cap and big blocks over a streaked stone body.", fill=True, autotile_group="terrain.vkt_quay",
                     autotile_kind="layered_hill_strip", art_source="res://" + atlas_path.relative_to(C.REPO).as_posix(),
                     extra=dict(provenance("VKC-VK-TOWN-QUAY"), autotileVariants=4, autotileSpan=2, tileSet=SET))
    bd.extra_defs.append('yield return RealmTiles.Ground(Set, Dir, "ground.vkt_quay", "Quay Stone", "%s", "ground_vkt_quay", '
                         '"terrain.vkt_quay");' % hexc(base))
    brief = ("Vanilla Kingdom harbour town at golden hour, mid-century gouache: one run per standard layer from the "
             "approved concept VKC-VK-TOWN-A (GPT Image 2.5, image-to-image), cut by Tools/realm_art/vk_town.py.")
    data = bd.export(brief)
    return dict(pieces=len(bd.pieces), kit=len(bd.kit), waterline_below_walk_m=round(wl_m, 3), tint=notes["tint"],
                quay=hexc(base), layers=[(l["name"], len(l["pieces"])) for l in data["layers"]])


def demo(out_dir: Path, src: Path, notes_html: str = "") -> dict:
    import parallax_demo as D
    bd, concept, notes = build(src)
    fighter = np.asarray(Image.open(V.FIGHTER_SHEET).convert("RGBA").crop(V.FIGHTER_CELL)).astype(np.float32) / 255.0
    f_m = 256 * V.FIGHTER_SCALE / PX
    order = [k["tile"] for k in bd.kit]
    info = D.write_demo(bd, WALK_M, out_dir, "Harbour Town in Layers",
                        "The harbour town concept, generated one run per standard layer and laid as the game lays "
                        "them: one screen is 36 m by 20.25 m. Drag the view, or use the buttons, to move the camera.",
                        src / f"{CONCEPT}.png", WALK_M - WALK_Y / FPX, FH / FPX,
                        dict(image=fighter, size_m=(f_m, f_m), centre_above_walk_m=1.0),
                        walk_cap=None, kit_order=order, camera=(0.0, 8.0), notes_html=notes_html,
                        water=notes.pop("water"), sway_tiles={"deco.vkt_sky"}, ripple_tiles=notes.pop("ripple"))
    return dict(info, notes=notes)


if __name__ == "__main__":
    src = Path(sys.argv[sys.argv.index("--src") + 1]) if "--src" in sys.argv else A.ORIGINALS
    if "--export" in sys.argv:
        print(json.dumps(export(src), indent=1))
        sys.exit(0)
    out = Path(sys.argv[sys.argv.index("--demo") + 1])
    notes = Path(sys.argv[sys.argv.index("--notes") + 1]).read_text(encoding="utf-8") if "--notes" in sys.argv else ""
    res = demo(out, src, notes)
    print(json.dumps({k: v for k, v in res.items() if k != "files"}, indent=1, default=str))
