#!/usr/bin/env python3
"""The Vanilla Kingdom's FRONT and FOREGROUND art (v0.21).

What every area concept paints under its walking line, and no map showed: the FACE of the ground the
fighters stand on (the strand, the quay, the city's bridge, the terrace wall, the meadow) and the
FIGURES that stand before them (dark leaves with flowers and fruit, boulders, a reef with its surf, a
rowing boat). Design: `Docs/Art/RealmStyleBible.md` §2.9; how the game draws a face:
`Docs/MapCreation.gdd` §1.3 (`GroundFace`).

    /opt/homebrew/bin/python3 Tools/realm_art/vk_front.py --export        # the game's art
    /opt/homebrew/bin/python3 Tools/realm_art/vk_front.py --look <dir>    # preview sheets only

Writes

    Assets/Sprites/Tiles/VanillaKingdom/Face/vkf_<face>.png   a strip per face, 64 px per metre, 6 m tall
                                                              (a wall's tier: 3 m), exactly one PERIOD wide:
                                                              the game repeats it sideways; with them the end
                                                              pieces, foot strips and crests
    Assets/Sprites/Tiles/VanillaKingdom/Face/faces.json       what each strip is and where it came from
    Assets/Sprites/Tiles/VanillaKingdom/Backdrop/Front/…      the figures, one Decoration tile each
    Scripts/MapCreation/Data/TileSets/VanillaKingdomFrontTileSet.cs

Sheets (`vk_front_prompts.json`; the sand and the quay are older sheets of their areas):

* a face is an IN-PLACE run of its area's concept, cut at the walking line like the quay and the castle
  walk (RealmRepaintPipeline.md §10.2), then made to repeat (`aikit.wrap`): stone is cut along a ragged
  edge, sand is blended;
* the city's bridge repeats from the middle of one pier to the middle of another, so its arches stay whole;
* a figure is one piece of a free sheet (transparent ground), trimmed, sized against a 2 m fighter and stood
  on the bottom edge of a canvas of whole even metres.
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

REALM, SET, AREA = "VanillaKingdom", "vk", "Front"
CLASS = "VanillaKingdomFrontTileSet"
RECIPE = Path(__file__).with_name("vk_front_prompts.json")
CANVAS = "#F4A89F"
FACE_DIR = C.TILES_ROOT / REALM / "Face"
FW, FH, FPX, PX = V.FW, V.FH, V.FPX, V.PX
BAND_M = 6.0              # a face is as tall as the walking line stands over the map's bottom edge
TIER_M = 3.0              # a raised terrace's wall repeats downwards every tier
PERIOD_M = 34.0           # a full-frame strip repeats every 34 m: the 36 m frame less a 2 m overlap
OVER_M = 2.0


def provenance(sheet_id: str) -> dict:
    return {"source": sheet_id, "model": "GPT Image 2.5 Sunburst (OpenAI API)", "pipeline": "Tools/realm_art/vk_front.py"}


# ------------------------------------------------------------------ faces

def top_line(alpha: np.ndarray, share: float = 0.9) -> int:
    """The walking line of an in-place run: the first row that the kept thing fills from edge to edge
    (little fighters left standing on it do not count)."""
    full = (alpha > 0.5).mean(axis=1)
    rows = np.nonzero(full >= share)[0]
    if len(rows) == 0:
        raise ValueError("no row is filled edge to edge")
    return int(rows[0])


def clean_top(img: np.ndarray, top: int, rows_m: float = 0.5, reach_m: float = 1.3) -> int:
    """An in-place run keeps the concept's two little fighters, and their feet and shadows lie on the first
    rows under the walking line. Where those rows hold a pixel far darker than the band is (a shoe), the
    band's top `rows_m` for `reach_m` either side is painted again from the nearest clean stretch of the
    same rows, feathered in. Returns how many places were cleaned."""
    rows = int(round(rows_m * FPX))
    strip = img[top:top + rows]
    luma = strip[..., :3] @ np.array([0.3, 0.59, 0.11], np.float32)
    dark = (luma[:max(6, rows // 3)] < 0.42 * np.median(luma[:max(6, rows // 3)])).any(axis=0)
    reach = int(round(reach_m * FPX))
    marked = np.zeros(FW, bool)
    for x in np.nonzero(dark)[0]:
        marked[max(0, x - reach):x + reach + 1] = True
    spans = solid_runs(marked, 1)
    feather = np.linspace(0.0, 1.0, 14, dtype=np.float32)
    for x0, x1 in spans:
        width = x1 - x0
        source = None
        for step in range(width + 20, FW, 20):               # the nearest clean stretch, east first
            for cand in (x0 + step, x0 - step):
                if cand >= 0 and cand + width <= FW and not marked[cand:cand + width].any():
                    source = cand
                    break
            if source is not None:
                break
        if source is None:
            raise ValueError("no clean stretch to paint the top band from")
        mask = np.ones(width, np.float32)
        n = min(len(feather), width // 2)
        mask[:n], mask[-n:] = feather[:n], feather[:n][::-1]
        fade = np.linspace(1.0, 0.0, rows, dtype=np.float32)[:, None] ** 0.6 * mask[None, :]
        fade = fade[..., None]
        strip[:, x0:x1, :3] = strip[:, source:source + width, :3] * fade + strip[:, x0:x1, :3] * (1.0 - fade)
    return len(spans)


def band(img: np.ndarray, top: int, height_m: float = BAND_M) -> np.ndarray:
    """The frame's rows from `top` down `height_m`, the whole width, at the game's 64 px per metre. A sheet
    that ends a little short of the height is stretched to it (under 3 %)."""
    rows = height_m * FPX
    y1 = min(float(FH), top + rows)
    if (top + rows - y1) / rows > 0.03:
        raise ValueError(f"the sheet holds only {(y1 - top) / FPX:.2f} m under its walking line")
    return V.sample(img, 0, top, FW, y1, int(round(B.VIEW_M[0] * PX)), int(round(height_m * PX)))


def periodic(strip: np.ndarray, period_m: float = PERIOD_M, over_m: float = OVER_M, seed: int = 0, soft: bool = False):
    """One period of a full-width strip: its head laid over what follows the period."""
    return A.wrap(strip, int(round(period_m * PX)), int(round(over_m * PX)), seed=seed,
                  hard_from=strip.shape[0] if soft else 0)


def solid_runs(flags: np.ndarray, least: int):
    """(start, end) of every run of True at least `least` long."""
    runs, start = [], None
    for i, f in enumerate(list(flags) + [False]):
        if f and start is None:
            start = i
        elif not f and start is not None:
            if i - start >= least:
                runs.append((start, i))
            start = None
    return runs


def between_piers(strip: np.ndarray, seed: int):
    """A strip with openings (arches) cut from the middle of its first whole pier to the middle of its
    last, and made to repeat there: the seam lies in stone, and every arch stays whole. Returns the period
    (stretched to whole metres, under 2 %) and how many openings it holds."""
    h = strip.shape[0]
    low = strip[int(h * 0.45):, :, 3]                      # under the spring of the arches
    piers = solid_runs((low > 0.5).mean(axis=0) > 0.97, int(0.5 * PX))
    # a pier touching the strip's edge is not whole
    piers = [p for p in piers if p[0] > 2 and p[1] < strip.shape[1] - 2]
    if len(piers) < 2:
        raise ValueError(f"need two whole piers, found {len(piers)}")
    over = int(min(min(p[1] - p[0] for p in (piers[0], piers[-1])) * 0.45, 0.8 * PX))
    x0 = (piers[0][0] + piers[0][1]) // 2 - over // 2
    x1 = (piers[-1][0] + piers[-1][1]) // 2 - over // 2
    tile = A.wrap(strip[:, x0:], x1 - x0, over, seed=seed, hard_from=0)
    whole = max(2, round((x1 - x0) / PX))
    stretch = whole * PX / (x1 - x0)
    if abs(stretch - 1.0) > 0.02:
        whole = (x1 - x0) / PX                              # leave it: a stretch that shows is worse than odd metres
        stretch = 1.0
    tile = np.clip(C.resize(tile, int(round(whole * PX)), h), 0.0, 1.0)
    return tile, len(piers) - 1, stretch


def join(a: np.ndarray, b: np.ndarray, over: int, seed: int) -> np.ndarray:
    """`a` then `b`, `b`'s head laid over `a`'s tail along a ragged edge (stone over stone)."""
    h = a.shape[0]
    xx, yy = C.grid(h, over)
    lean = xx / over - 0.5 + (C.fbm(xx / 46.0, yy / 30.0, seed, octaves=3) - 0.5) * 0.9
    w = C.smoothstep(-0.03, 0.03, lean)[..., None]
    tail, head = a[:, -over:], b[:, :over]
    alpha = tail[..., 3:4] * (1.0 - w) + head[..., 3:4] * w
    rgb = tail[..., :3] * tail[..., 3:4] * (1.0 - w) + head[..., :3] * head[..., 3:4] * w
    mid = np.dstack([np.where(alpha > 1e-4, rgb / np.maximum(alpha, 1e-4), 0.0), alpha])
    return np.concatenate([a[:, :-over], mid, b[:, over:]], axis=1).astype(np.float32)


QUAY_PLAIN_M = (15.2, 20.0)   # a stretch of the quay's wall with no step, ring or post (read off the strip)


def quay_stone(quay: np.ndarray) -> np.ndarray:
    """A solid strip of the quay's stone: a stretch of plain wall (`QUAY_PLAIN_M`: the steps and rings are as
    solid as the wall, so the stretch is named, and only checked for posts under it), the wall's courses
    repeated downwards to the strip's 6 m, made to repeat sideways."""
    h = quay.shape[0]
    alpha = quay[..., 3] > 0.5
    full = np.nonzero(alpha.mean(axis=1) > 0.9)[0]         # the rows the wall fills from edge to edge
    foot = int(full[-1]) - 4                               # the wall is solid to here
    x0, x1 = (int(v * PX) for v in QUAY_PLAIN_M)
    if alpha[foot + 14:, x0:x1].any() or alpha[:foot, x0:x1].mean() < 0.999:
        raise ValueError("the named stretch of the quay's wall is not plain wall")
    wall = quay[:foot, x0:x1].copy()
    wall[..., 3] = 1.0
    courses = wall[int(0.5 * PX):]                         # under the lit cap: block courses
    rows = [wall]
    while sum(r.shape[0] for r in rows) < h:
        rows.append(courses)
    strip = np.concatenate(rows, axis=0)[:h]
    over = int(0.8 * PX)
    period = strip.shape[1] - over
    period -= period % PX
    return A.wrap(strip, period, over, seed=609, hard_from=0)


def drystone(src: Path) -> np.ndarray:
    """The dry-stone tier from the free sheet's two walls: each wall's stones scaled to the whole 3 m of a tier,
    its fringe of grass and flowers laid over their top half metre (tufts taller than that are cut at the walking
    line). Nothing of a tier is clear: where the fringe is ragged the stones show, not the sky behind the map.
    In a wall of two tiers the fringe is the planting on the ledge between. The two walls are joined end to end
    and made to repeat."""
    sheet = A_rgba(src / "VKF-VK-DRYSTONE.png")
    walls = []
    for y0, y1 in A.bands(sheet[..., 3], min_rows=60):
        cut = sheet[y0:y1]
        stone_top = top_line(cut[..., 3], 0.92)             # the fringe is ragged; the stones fill the row
        scale = TIER_M * PX / (cut.shape[0] - stone_top)
        w, h = int(round(cut.shape[1] * scale)), int(round(cut.shape[0] * scale))
        cut = np.clip(C.resize(cut, w, h), 0.0, 1.0)
        rows = int(TIER_M * PX)
        tier = cut[h - rows:].copy()                        # the stones
        tier[..., 3] = 1.0
        solid = cut[h - rows:, :, 3:4]
        tier[..., :3] = tier[..., :3] * solid + tier[rows // 8:rows // 8 + 1, :, :3] * (1.0 - solid)   # a clear chink takes the stone's colour
        fringe = cut[max(0, h - rows - int(0.5 * PX)):h - rows]         # what stood over the stones, at most half a metre
        fr = fringe.shape[0]
        a = fringe[..., 3:4]
        tier[:fr, :, :3] = fringe[..., :3] * a + tier[:fr, :, :3] * (1.0 - a)
        walls.append(tier.astype(np.float32))
    if len(walls) != 2:
        raise ValueError(f"expected two walls, found {len(walls)}")
    over = int(1.0 * PX)
    both = join(walls[0], walls[1], over, 611)
    period = both.shape[1] - over
    period -= period % PX                                   # whole metres
    return A.wrap(both, period, over, seed=613, hard_from=0)


def A_rgba(path: Path) -> np.ndarray:
    """A transparent original as float RGBA in 0..1."""
    return np.asarray(Image.open(path).convert("RGBA")).astype(np.float32) / 255.0


def solid(strip: np.ndarray, rows: int | None = None) -> np.ndarray:
    """A strip with no clear pixel in its first `rows` rows (all of it by default). A cut's top edge is a row of
    half-clear pixels and the key leaves a clear speck here and there: behind a face lies whatever is behind the
    map, and it would show as a hairline under the fighters' feet. A clear pixel takes the colour of the nearest
    paint under it in its column (over it, when there is none under)."""
    out = strip.copy()
    h = out.shape[0] if rows is None else min(rows, out.shape[0])
    alpha = out[..., 3]
    for y in range(h - 1, -1, -1):                 # from the bottom up: a clear pixel copies the one under it
        clear = alpha[y] < 0.98
        if y + 1 < out.shape[0]:
            under = alpha[y + 1] >= 0.98
            fix = clear & under
            out[y, fix, :3] = out[y + 1, fix, :3]
            alpha[y, fix] = 1.0
    for y in range(1, h):                          # what is left has paint over it only
        fix = (alpha[y] < 0.98) & (alpha[y - 1] >= 0.98)
        out[y, fix, :3] = out[y - 1, fix, :3]
        alpha[y, fix] = 1.0
    if rows is None and (alpha < 0.98).any():
        raise ValueError("a column of the strip has no paint at all")
    return out


def faces(src: Path) -> dict:
    """Every face strip as (image, notes). All are one period wide; the game repeats them. A face that is not open
    has no clear pixel; an open one (the quay, the bridge) has none in its top rows, where the fighters stand."""
    out = _faces(src)
    opens = {"vkf_quay", "vkf_embank"}
    out = {stem: (solid(img, 6) if stem in opens else solid(img), meta) for stem, (img, meta) in out.items()}
    out.update(ends(src))           # ends and feet are cut-outs: clear around their paint
    for stem, crest_stem in CRESTS.items():
        img, meta = out[stem]
        out[crest_stem] = (crest(img, seed=621), dict(sheet=meta["sheet"], what="The strip's own sunlit top, clear along a ragged "
                                                      "lower edge: the crest that lies along the top of raised ground "
                                                      "where it slopes, as wide as its strip."))
    for stem, root_stem in ROOTS.items():
        img, meta = out[stem]
        out[root_stem] = (root(img, seed=623), dict(sheet=meta["sheet"], overMeters=ROOT_OVER_M,
                                                    what="A band of the strip from under its top light, clear along a ragged "
                                                    "edge above and below: what lies over the seam, and over the strip's "
                                                    "sunlit top, under raised ground of the same pile (a hill is one mass, "
                                                    "over the walking line and under it)."))
    return out


def _faces(src: Path) -> dict:
    out = {}

    sand = V.magenta(src, "VKC-VK-BEACH-SAND")
    out["vkf_strand"] = (periodic(band(sand, top_line(sand[..., 3])), seed=601, soft=True),
                         dict(sheet="VKC-VK-BEACH-SAND", what="The beach's sand, from its far edge down 6 m: the strand's dry "
                              "ground. The wet edge, the wave and the shallows are drawn over it (`WaterFx` shore)."))

    quay = A_rgba(C.TILES_ROOT / REALM / "Backdrop" / "Town" / "vkt_quay_face.png")
    cap = A_rgba(C.TILES_ROOT / REALM / "Backdrop" / "Town" / "vkt_quay_top.png")
    period = int(PERIOD_M * PX)                             # vk_town.periodic laid both with a 34 m period
    if np.abs(quay[:, :256] - quay[:, period:period + 256]).mean() > 0.02:
        raise ValueError("the quay face does not repeat at 34 m")
    # the kit keeps the quay's light cap (its top third of a metre) as a piece of its own: a face starts AT the
    # walking line, so the cap is laid back over the face's clear top rows
    quay = quay[:, :period].copy()
    rows = min(cap.shape[0], quay.shape[0])
    a = cap[:rows, :period, 3:4]
    quay[:rows, :, :3] = cap[:rows, :period, :3] * a + quay[:rows, :, :3] * (1.0 - a)
    quay[:rows, :, 3] = np.maximum(quay[:rows, :, 3], cap[:rows, :period, 3])
    top = np.nonzero((quay[..., 3] > 0.5).mean(axis=1) > 0.9)[0]
    if top[0] > 2:
        raise ValueError(f"the quay face starts {top[0]} px under the walking line")
    out["vkf_quay"] = (quay,
                       dict(sheet="VKC-VK-TOWN-QUAY", what="The harbour quay's light cap and stone face, its steps, mooring posts "
                            "and jetty (one period of `deco.vkt_quay_top` over `deco.vkt_quay_face`). Open below: the harbour's "
                            "water shows under it."))

    out["vkf_quay_stone"] = (quay_stone(quay),
                             dict(sheet="VKC-VK-TOWN-QUAY", what="The quay's own blocks, solid to 6 m: the face of the steps down "
                                  "to its water (a stretch of its wall with no steps or posts, its courses carried on down)."))

    city = V.magenta(src, "VKF-VK-CITY-FACE")
    tile, arches, stretch = between_piers(band(city, top_line(city[..., 3])), seed=603)
    out["vkf_embank"] = (tile, dict(sheet="VKF-VK-CITY-FACE", arches=arches, stretch=round(stretch, 4),
                                    what="The city's street bridge: stone, ivy and low arches, pier middle to pier middle. "
                                    "Open: the water shows through the arches."))

    wall = V.magenta(src, "VKF-VK-TERRACE-FACE")
    top = top_line(wall[..., 3])
    clean_top(wall, top)
    strip = periodic(band(wall, top), seed=605)
    out["vkf_wall"] = (strip, dict(sheet="VKF-VK-TERRACE-FACE", what="The hillside town's terrace wall, 6 m of sun-warmed stone."))
    out["vkf_wall_tier"] = (strip[:int(TIER_M * PX)].copy(),
                            dict(sheet="VKF-VK-TERRACE-FACE", what="Its top 3 m: the tier of a raised stone terrace."))

    meadow = V.magenta(src, "VKF-VK-MEADOW")
    top = top_line(meadow[..., 3])
    clean_top(meadow, top)
    out["vkf_meadow"] = (periodic(band(meadow, top), seed=607),
                         dict(sheet="VKF-VK-MEADOW", what="The orchard's meadow under the path: grass and flowers, deeper "
                              "toward the viewer."))

    out["vkf_drystone_tier"] = (drystone(src), dict(sheet="VKF-VK-DRYSTONE", what="A dry-stone terrace wall under a fringe of "
                                                    "grass and flowers: a tier for a field's terrace."))

    rocks = V.magenta(src, "VKF-VK-HILL-ROCKS")
    strip = periodic(band(rocks, top_line(rocks[..., 3])), seed=615)
    out["vkf_rocks"] = (strip, dict(sheet="VKF-VK-HILL-ROCKS", what="The hill's pile of boulders under a top of sunlit grass, with "
                                    "grass, bushes and flowers between them, 6 m: the hill under its walking line, and the face "
                                    "of its raised ground (one stretch as tall as the pile: a hill is one mass)."))
    return out


# ------------------------------------------------------------------ crests

# What lies along the top of raised ground that SLOPES (v0.21.2: Windmill Hill's shoulders). The game cuts a face
# along the ground's line, and a cut shows the middle of the picture; the crest is the strip's own sunlit top, laid
# along that line with each column upright. strip -> its crest
CRESTS = {"vkf_rocks": "vkf_rock_crest"}
CREST_M = 1.0            # a crest's height: as far down as the strip's top light reaches
CREST_WHOLE_M = 0.34     # ... of which this much, from the top, is whole paint
# Where raised ground is ONE MASS with the ground under the walking line (the same pile over and under it), the
# seam between the two would be a ruled line, and the strip's sunlit top under the mass a second walking line that
# nobody walks: the ROOT lies over both — a band of the strip from under its top light, clear along a ragged edge
# above and below. strip -> its root
ROOTS = {"vkf_rocks": "vkf_rock_root"}
ROOT_FROM_M = 1.0        # a root starts this far down its strip: under the top light
ROOT_M = 2.5             # ... and is this tall
ROOT_OVER_M = 0.75       # ... of which this much lies OVER the walking line (`GroundFaceDef.RootOverM`), ragged along its top
ROOT_FADE_M = 0.9        # ... and this much, at the bottom, is its ragged lower edge


def crest(strip: np.ndarray, seed: int) -> np.ndarray:
    """A strip's CREST: its top CREST_M, whole along the top and clear along a ragged lower edge. The edge follows
    the picture (a sunlit tuft reaches further down than the shade between two) and wanders along the strip; it
    repeats with its strip, column for column, so on level ground it lies on the strip's own top unseen."""
    h, whole = int(round(CREST_M * PX)), int(round(CREST_WHOLE_M * PX))
    out = strip[:h].copy()
    w = out.shape[1]
    rng = np.random.default_rng(seed)
    lum = out[..., :3] @ np.array([0.299, 0.587, 0.114], np.float32)
    lo, hi = np.percentile(lum[whole:], [15, 85])
    bright = np.clip((lum - lo) / max(hi - lo, 1e-3), 0.0, 1.0)
    # what reaches further down is sunlit GROWTH (yellow and green: more green than blue, not much redder than
    # green), never a stone, lit or shaded: a boulder cut off by the crest's edge would lie on the face under it
    # as a floating cap
    r, g, b = out[..., 0], out[..., 1], out[..., 2]
    growth = np.clip((g - b) / 0.25, 0.0, 1.0) * np.clip(1.0 - np.maximum(r - g - 0.12, 0.0) / 0.1, 0.0, 1.0)
    # a wander along the strip, whole periods of it so the crest repeats
    x = np.arange(w, dtype=np.float32) / w
    wander = sum(a * np.sin(2 * np.pi * (k * x + rng.random())) for k, a in ((7, 0.5), (17, 0.3), (41, 0.2)))
    t = np.clip((np.arange(h, dtype=np.float32) - whole) / max(h - 1 - whole, 1), 0.0, 1.0)[:, None]      # 0 at the whole rows' end, 1 at the bottom
    keep = (1.0 - t) + 0.25 * wander[None, :] + 0.35 * (bright - 0.5) - 0.6 * (1.0 - growth)
    alpha = np.clip(keep / 0.3, 0.0, 1.0)
    alpha = alpha * alpha * (3.0 - 2.0 * alpha)
    for axis in (0, 1):                                          # no single specks: the edge is tufts
        alpha = (np.roll(alpha, 1, axis) + 2.0 * alpha + np.roll(alpha, -1, axis)) / 4.0
    alpha *= np.clip((1.0 - t) / 0.12, 0.0, 1.0)                 # nothing reaches the bottom rows
    alpha[:whole] = 1.0
    alpha[-2:] = 0.0
    out[..., 3] = np.minimum(out[..., 3], alpha)
    return out


def root(strip: np.ndarray, seed: int) -> np.ndarray:
    """A strip's ROOT: ROOT_M of it from ROOT_FROM_M down, whole in the middle and clear along a ragged edge above
    (its first ROOT_OVER_M: what stands over the walking line, before the foot of the mass) and below. Both edges
    wander along the strip and keep to the picture's lighter shapes (a leaf, a stone's top), so the band ends in
    things and not in a ruled line. It repeats with its strip."""
    y0, h = int(round(ROOT_FROM_M * PX)), int(round(ROOT_M * PX))
    over, fade = int(round(ROOT_OVER_M * PX)), int(round(ROOT_FADE_M * PX))
    out = strip[y0:y0 + h].copy()
    w = out.shape[1]
    rng = np.random.default_rng(seed)
    lum = out[..., :3] @ np.array([0.299, 0.587, 0.114], np.float32)
    lo, hi = np.percentile(lum, [15, 85])
    bright = np.clip((lum - lo) / max(hi - lo, 1e-3), 0.0, 1.0)
    x = np.arange(w, dtype=np.float32) / w

    def wander(freqs):
        return sum(a * np.sin(2 * np.pi * (k * x + rng.random())) for k, a in freqs)

    rows = np.arange(h, dtype=np.float32)[:, None]
    # 1 inside the band, falling to 0 at its top row and at its bottom row
    up = np.clip(rows / max(over, 1), 0.0, 1.0)
    down = np.clip((h - 1 - rows) / max(fade, 1), 0.0, 1.0)
    keep_up = up + 0.3 * wander(((6, 0.5), (15, 0.3), (37, 0.2)))[None, :] + 0.5 * (bright - 0.5) - 0.3
    keep_down = down + 0.3 * wander(((5, 0.5), (13, 0.3), (31, 0.2)))[None, :] + 0.5 * (bright - 0.5) - 0.3
    alpha = np.clip(np.minimum(keep_up, keep_down) / 0.3, 0.0, 1.0)
    alpha = alpha * alpha * (3.0 - 2.0 * alpha)
    for axis in (0, 1):
        alpha = (np.roll(alpha, 1, axis) + 2.0 * alpha + np.roll(alpha, -1, axis)) / 4.0
    alpha *= np.clip(up / 0.15, 0.0, 1.0) * np.clip(down / 0.12, 0.0, 1.0)      # nothing reaches its first or last rows
    alpha[over + 4:h - fade] = 1.0                 # whole across the walking line and under it: the apron's top is covered
    alpha[:2] = 0.0
    alpha[-2:] = 0.0
    out[..., 3] = np.minimum(out[..., 3], alpha)
    return out


# ------------------------------------------------------------------ ends and feet

# How a raised terrace's face ENDS, and what grows along its FOOT (v0.21.1; the owner, 2026-12-12: "the connection
# between different parts are verticle corners, which is not nature"). sheet -> (stem of its two ends, of its foot)
ENDS = {
    "VKF-VK-HILL-ENDS": ("vkf_rock_end", "vkf_rock_foot", "a steep heap of boulders", "grass, small stones and flowers"),
    "VKF-VK-WALL-ENDS": ("vkf_wall_end", "vkf_wall_foot", "a stepped stone buttress", "ferns, grass and small flowering bushes"),
}
FOOT_M = 0.75            # a foot strip's height


def ends(src: Path) -> dict:
    """The end pieces and foot strips as (image, notes). An END is cut whole and scaled to one tier (3 m): its
    straight vertical side is its RIGHT edge, where it meets the face (the game mirrors it for an east end). A
    FOOT strip is scaled to FOOT_M and made to repeat: it lies along the seam where a face stands on what is
    under it, so that seam is plants, not a ruled line."""
    out = {}
    for sheet_id, (end_stem, foot_stem, end_what, foot_what) in ENDS.items():
        sheet = A_rgba(src / f"{sheet_id}.png")
        alpha = sheet[..., 3] > 0.08
        h = sheet.shape[0]
        rows = solid_runs(~alpha.any(axis=1), 4)
        gaps = [g for g in rows if g[0] > h // 4 and g[1] < h - 8]
        y_split = sum(max(gaps, key=lambda g: g[1] - g[0])) // 2          # between the two heaps and the strip
        top, bottom = sheet[:y_split], sheet[y_split:]
        cols = (top[..., 3] > 0.08).any(axis=0)
        xs = np.nonzero(cols)[0]
        inner = [g for g in solid_runs(~cols, 4) if g[0] > xs.min() and g[1] < xs.max()]
        x_split = sum(max(inner, key=lambda g: g[1] - g[0])) // 2
        for letter, part in (("a", top[:, :x_split]), ("b", top[:, x_split:])):
            box = C.alpha_bbox(part, 20.0 / 255.0)
            cut = part[box[1]:box[3], box[0]:box[2]]
            scale = TIER_M * PX / cut.shape[0]
            img = np.clip(C.resize(cut, int(round(cut.shape[1] * scale)), int(TIER_M * PX)), 0.0, 1.0)
            out[f"{end_stem}_{letter}"] = (img, dict(sheet=sheet_id, what=f"How a face ends: {end_what}, its straight side on "
                                                     "the right (the side that meets the face), one tier tall."))
        box = C.alpha_bbox(bottom, 20.0 / 255.0)
        cut = bottom[box[1]:box[3], box[0]:box[2]]
        scale = FOOT_M * PX / cut.shape[0]
        strip = np.clip(C.resize(cut, int(round(cut.shape[1] * scale)), int(round(FOOT_M * PX))), 0.0, 1.0)
        over = int(1.0 * PX)
        period = strip.shape[1] - over
        period -= period % PX
        out[foot_stem] = (A.wrap(strip, period, over, seed=617, hard_from=0),
                          dict(sheet=sheet_id, what=f"What grows along a face's foot: {foot_what}. It repeats sideways."))
    return out


# ------------------------------------------------------------------ figures

# figures that stand in the band on dry ground: their straight base line is faded out over this many metres,
# so a tuft grows out of the sand instead of standing on it like a cut-out
SOFT_FOOT = {"deco.vkf_dune_grass": 0.22}

# sheet -> its pieces in reading order: (tile, name, the art's width in metres, subject)
FIGURES = {
    "VKF-VK-BEACH-FIGS": [
        ("deco.vkf_beach_boulders", "Shore boulders", 9.0, "Dark rounded boulders in the evening shade with dune grass between them."),
        ("deco.vkf_beach_reef", "Reef and surf", 11.0, "A low reef of dark rounded rocks with white surf breaking round its foot."),
        ("deco.vkf_driftwood", "Driftwood", 4.6, "A weathered driftwood log with a starfish and two shells."),
        ("deco.vkf_dune_grass", "Dune grass", 3.0, "A clump of tall spiky dune grass."),
    ],
    "VKF-VK-HILL-FIGS": [
        ("deco.vkf_hibiscus", "Dark leaves and red flowers", 9.0, "Big dark leaves with red and small white flowers."),
        ("deco.vkf_boulder_moss", "Mossy boulder", 4.0, "One big grey boulder, moss on top, white flowers at its foot."),
        ("deco.vkf_boulders_three", "Three boulders", 6.5, "Three smaller boulders with grass and red flowers between them."),
        ("deco.vkf_white_bush", "White-flowered bush", 5.0, "A low dark bush dotted with small white flowers."),
    ],
    "VKF-VK-GARDEN-FIGS": [
        ("deco.vkf_roses_a", "Rose bush A", 7.5, "A rose bush: dark leaves with large cream, coral and orange roses."),
        ("deco.vkf_roses_b", "Rose bush B", 7.5, "A second rose bush, another shape, coral and cream roses."),
        ("deco.vkf_urn", "Flower urn", 1.8, "A carved pale stone urn on a short pedestal, overflowing with flowers."),
        ("deco.vkf_box_hedge", "Box hedge", 8.0, "A long low clipped box hedge with small coral flowers along its foot."),
    ],
    "VKF-VK-CITY-FIGS": [
        ("deco.vkf_orange_leaves", "Dark leaves and oranges", 8.0, "Big dark leaves with ripe oranges."),
        ("deco.vkf_rowboat", "Rowing boat", 5.6, "A moored wooden rowing boat, dull red and blue."),
        ("deco.vkf_mooring_posts", "Mooring posts", 2.4, "Three weathered wooden mooring posts, a rope round the tallest."),
        ("deco.vkf_white_leaves", "Dark leaves and white flowers", 7.5, "Dark fan-shaped leaves with small white flowers."),
    ],
}


def even_up(v: float) -> float:
    return float(max(2, int(np.ceil(v / 2.0 - 1e-6)) * 2))


def pieces_of(sheet: np.ndarray, count: int):
    """A 2 x 2 free sheet's four pieces in reading order. A piece may be several things that stand together
    (three mooring posts), so the sheet is split, not labelled: into two rows at its emptiest band of rows
    near the middle, and each row into two at its widest empty run of columns."""
    if count != 4:
        raise ValueError("a figure sheet is 2 x 2")
    alpha = sheet[..., 3] > 0.08
    h, w = alpha.shape

    def widest_gap(filled: np.ndarray, lo: int, hi: int) -> int:
        gaps = [g for g in solid_runs(~filled, 4) if g[0] >= lo and g[1] <= hi]
        if not gaps:
            raise ValueError("no gap between the pieces")
        a, b = max(gaps, key=lambda g: g[1] - g[0])
        return (a + b) // 2

    def box(mask: np.ndarray, ox: int, oy: int):
        ys, xs = np.nonzero(mask)
        return (ox + int(xs.min()), oy + int(ys.min()), ox + int(xs.max()) + 1, oy + int(ys.max()) + 1)

    split_y = widest_gap(alpha.any(axis=1), h // 4, 3 * h // 4)
    boxes = []
    for y0, y1 in ((0, split_y), (split_y, h)):
        row = alpha[y0:y1]
        cols = row.any(axis=0)
        xs = np.nonzero(cols)[0]
        split_x = widest_gap(cols, int(xs.min()), int(xs.max()) + 1)
        boxes.append(box(row[:, :split_x], 0, y0))
        boxes.append(box(row[:, split_x:], split_x, y0))
    return boxes


def stand(cut: np.ndarray, width_m: float):
    """A cut-out scaled so its paint is `width_m` wide, standing on the bottom edge of a canvas of whole
    even metres, centred. Returns (canvas, (w_m, h_m))."""
    box = C.alpha_bbox(cut, 20.0 / 255.0)
    cut = cut[box[1]:box[3], box[0]:box[2]]
    scale = width_m * PX / cut.shape[1]
    w, h = max(1, int(round(cut.shape[1] * scale))), max(1, int(round(cut.shape[0] * scale)))
    art = np.clip(C.resize(cut, w, h), 0.0, 1.0)
    size = (even_up(w / PX), even_up(h / PX))
    canvas = C.new(int(size[1] * PX), int(size[0] * PX))
    x, y = (canvas.shape[1] - w) // 2, canvas.shape[0] - h
    canvas[y:y + h, x:x + w] = art
    # where the paint lies in the canvas, metres from its left and top: the map builder stands a figure by its paint
    return canvas, size, (round(x / PX, 3), round(y / PX, 3), round((x + w) / PX, 3), round(size[1], 3))


def dark_rocks():
    """The harbour concept's dark rounded rocks (the Town set's `deco.vkt_fore_rocks`, VKC-VK-TOWN-FORE-B), cut
    again: that piece carries a stray line of paint over the rocks, a metre above them, which shows as a dash
    on the water. The tallest band of painted rows is the rocks; the rest goes."""
    piece = A_rgba(C.TILES_ROOT / REALM / "Backdrop" / "Town" / "vkt_fore_rocks.png")
    rows = solid_runs((piece[..., 3] > 0.2).any(axis=1), 2)
    y0, y1 = max(rows, key=lambda r: r[1] - r[0])
    return piece[y0:y1]


def figures(src: Path):
    """(tile, name, canvas, size_m, art box, subject, sheet) for every figure."""
    out = []
    canvas, size, art = stand(dark_rocks(), 5.2)
    out.append(("deco.vkf_dark_rocks", "Dark rocks", canvas, size, art,
                "Dark rounded rocks standing in the water.", "VKC-VK-TOWN-FORE-B"))
    for sheet_id, rows in FIGURES.items():
        sheet = A_rgba(src / f"{sheet_id}.png")
        for (tile, name, width_m, subject), box in zip(rows, pieces_of(sheet, len(rows))):
            x0, y0, x1, y1 = box
            pad = 6
            cut = sheet[max(0, y0 - pad):y1 + pad, max(0, x0 - pad):x1 + pad]
            canvas, size, art = stand(cut, width_m)
            if tile in SOFT_FOOT:
                rows = int(round(SOFT_FOOT[tile] * PX))
                canvas[-rows:, :, 3] *= np.linspace(1.0, 0.0, rows, dtype=np.float32)[:, None] ** 0.8
            out.append((tile, name, canvas, size, art, subject, sheet_id))
    return out


# ------------------------------------------------------------------ writing

def export(src: Path) -> dict:
    FACE_DIR.mkdir(parents=True, exist_ok=True)
    notes = {}
    for stem, (img, meta) in faces(src).items():
        path = FACE_DIR / f"{stem}.png"
        C.to_pil(np.clip(img, 0.0, 1.0)).save(path, optimize=True)
        notes[stem] = dict(meta, sizeMeters=[img.shape[1] / PX, img.shape[0] / PX], **provenance(meta["sheet"]))
        print(f"  face {stem:20s} {img.shape[1]}x{img.shape[0]}  period {img.shape[1] / PX:g} m x {img.shape[0] / PX:g} m")
    (FACE_DIR / "faces.json").write_text(json.dumps({
        "about": "The Vanilla Kingdom's ground faces (Tools/realm_art/vk_front.py wrote them; `GroundFaces` names them; "
                 "`GroundFace` draws them on solid ground under a walking line). Each strip is one period wide at 64 px "
                 "per metre and repeats sideways; a tier repeats downwards too.",
        "faces": notes}, indent=1, ensure_ascii=False) + "\n", encoding="utf-8")

    bd = B.Backdrop(REALM, SET, "vkf", CLASS, 0.0, CANVAS, provenance, area=AREA)
    sizes = {}
    for tile, name, canvas, size, art, subject, sheet in figures(src):
        bd.kit_piece(tile, name, canvas, size, (0.0, 0.0), subject, sheet, layer="Foreground", artBox=list(art))
        sizes[tile] = dict(canvas=size, artBox=list(art))
    bd.export("Vanilla Kingdom look C, a foreground figure: a thing that stands before the fighters, under the walking "
              "line, painted from its area's concept (`Docs/Art/RealmStyleBible.md` §2.9).")
    return dict(faces=notes, figures=sizes)


def look(out: Path, src: Path) -> None:
    """Preview sheets: every face twice side by side on the realm's canvas colour, and every figure, each with
    a 2 m mark."""
    out.mkdir(parents=True, exist_ok=True)
    bg = np.array(C.rgb(CANVAS), np.float32)

    def flat(img):
        return img[..., :3] * img[..., 3:4] + bg * (1.0 - img[..., 3:4])

    def mark(rgb, x, y):
        rgb[y - 2 * PX:y, x:x + 6] = (0.9, 0.15, 0.15)
        return rgb

    for stem, (img, _) in faces(src).items():
        two = flat(np.concatenate([img, img], axis=1))
        pic = np.full((two.shape[0] + 3 * PX, two.shape[1], 3), bg, np.float32)
        pic[3 * PX:] = two
        mark(pic, 4 * PX, 3 * PX)
        Image.fromarray((np.clip(pic, 0, 1) * 255).astype(np.uint8)).save(out / f"face_{stem}.jpg", quality=88)
    figs = figures(src)
    width = sum(f[2].shape[1] + 24 for f in figs[:8])
    for part, group in (("a", figs[:8]), ("b", figs[8:])):
        width = sum(f[2].shape[1] + 24 for f in group)
        height = max(f[2].shape[0] for f in group) + 16
        pic = np.full((height, width, 3), bg, np.float32)
        x = 12
        for _, _, canvas, _, _, _, _ in group:
            h, w = canvas.shape[:2]
            pic[height - 8 - h:height - 8, x:x + w] = flat(canvas)
            mark(pic, x, height - 8)
            x += w + 24
        Image.fromarray((np.clip(pic, 0, 1) * 255).astype(np.uint8)).save(out / f"figures_{part}.jpg", quality=88)


if __name__ == "__main__":
    src = Path(sys.argv[sys.argv.index("--src") + 1]) if "--src" in sys.argv else A.ORIGINALS
    if "--look" in sys.argv:
        look(Path(sys.argv[sys.argv.index("--look") + 1]), src)
        sys.exit(0)
    if "--export" in sys.argv:
        print(json.dumps(export(src), indent=1))
        sys.exit(0)
    print(__doc__)
