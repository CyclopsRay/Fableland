#!/usr/bin/env python3
"""The Vanilla Kingdom's grass and terrace grounds: `ground.vk_grass`, `ground.vk_terrace`, and a
1:2 slope block of each (`ground.vk_grass_slope`, `ground.vk_terrace_slope`).

The owner (2026-12-01): "make the ground … make sure it can concatenate and have edge
performance, like tiles in those 2d scroll games". So each is a `layered_hill_strip` atlas in the
format of the realm's other grounds (`ground.vk_sand`, `ground.vkt_quay`, `ground.vkc_walk`;
`Docs/Art/RealmStyleBible.md` §2.3): rows L1 cap · L2 · L3 body · L4 underside, 4 groups ×
Left / Mid / Right / Peak, every group cut from ONE continuous slab so every seam matches
(`aikit.slab_atlas`), boundary-neutral rows, edges as overlays, the lightest value on the cap.
The slope block (§2.3a, like `ground.kh_slope`) is two rows of the same body with the cap
sheared up a 1:2 ramp; cap and body are made periodic over the block's width, so blocks chain
into one slope with no joints.

Each material is one GPT Image 2.5 sheet, image-to-image from an approved look-C concept
(`VKC-VK-GROUND-GRASS` from HILL-A, `VKC-VK-GROUND-TERRACE` from TOWN-B; prompts in
`vk_objects_prompts.json`): two side-on slabs that run off both edges of the picture.

Usage:
    /opt/homebrew/bin/python3 Tools/realm_art/vk_grounds.py [--export] [--sheet DIR]

`--export` writes the atlases, thumbnails, slope sprites and sidecars under
`Assets/Sprites/Tiles/VanillaKingdom/Ground/` and the registry class
`Scripts/MapCreation/Data/TileSets/VanillaKingdomGroundTileSet.cs`. `--sheet DIR` writes
`vk_grounds_test.jpg`: both grounds laid as the game lays them — stacks, ledges, edges, a peak,
two-row ledges, and a run of slope blocks.
"""
from __future__ import annotations

import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
sys.path.insert(0, str(HERE.parents[1] / "Tools"))
import aikit as A  # noqa: E402
import common as C  # noqa: E402
import vk_castle as V  # noqa: E402
import vk_objects as O  # noqa: E402

REALM, SET = "VanillaKingdom", "vk"
CELL = C.CELL                                   # 128 px = one 2 m atlas cell
MATS = {
    "grass": dict(sheet="VKC-VK-GROUND-GRASS", id="ground.vk_grass", name="Hill Grass", stem="ground_vk_grass",
                  group="terrain.vk_grass", slope="ground.vk_grass_slope", slope_name="Grass Slope", seed=2101,
                  subject="grassy earth: a sunlit grass lip rolling over warm ochre soil with a few pale stones"),
    "terrace": dict(sheet="VKC-VK-GROUND-TERRACE", id="ground.vk_terrace", name="Terrace Stone", stem="ground_vk_terrace",
                    group="terrain.vk_terrace", slope="ground.vk_terrace_slope", slope_name="Terrace Ramp", seed=2201,
                    subject="terrace stone: a whitewashed retaining wall under a pale limestone coping"),
}
hexc = lambda c: "#%02X%02X%02X" % tuple(int(round(min(max(v, 0.0), 1.0) * 255)) for v in c)  # noqa: E731
lum = lambda rgb: rgb[..., :3] @ np.array([0.3, 0.59, 0.11], np.float32)                       # noqa: E731


def slab(mat: dict) -> np.ndarray:
    """The sheet's top slab, keyed, its walking line on row 0, trimmed of its soft side edges."""
    sid = mat["sheet"]
    rgba = O.sheet(sid) if mat is MATS["terrace"] else V.magenta(O.art_originals.find(sid).parent, sid)
    bands = A.bands(rgba[..., 3])
    y0, y1 = bands[0]
    s = A.flatten_top(rgba[y0:min(rgba.shape[0], y1 + 6), 24:-24])
    rows = np.nonzero((s[..., 3] > 0.5).mean(axis=1) > 0.6)[0]
    return s[int(rows.min()):]


def atlas_of(mat: dict, s: np.ndarray):
    """The 16 x 4 strip atlas: the slab over a streaked body in its own deep colour."""
    solid = s[..., 3] > 0.9
    depth = int(np.nonzero(solid.any(axis=1))[0].max()) + 1
    lower = s[int(depth * 0.45):int(depth * 0.8)]
    base = np.median(lower[lower[..., 3] > 0.9][:, :3], axis=0) * 0.9
    body = A.streaked(4, hexc(base), [(hexc(base * 0.9), 0.22), (hexc(base * 1.06), 0.12)], mat["seed"],
                      length=230.0, width=9.0)
    # the cap must be the lightest thing in the wall: lift its top rows if the paint below outshines them
    cap = lum(s[:6][s[:6, :, 3] > 0.9]).mean() if (s[:6, :, 3] > 0.9).any() else 1.0
    below = np.percentile(lum(s[6:depth][s[6:depth, :, 3] > 0.9]), 95)
    if cap < below + 0.04:
        top = np.percentile(s[:10][s[:10, :, 3] > 0.9][:, :3], 90, axis=0)
        s = A.light_cap(s, hexc(np.clip(top * 1.12 + 0.04, 0, 1)), thickness=4, strength=0.85)
    atlas = A.slab_atlas(s, body, seed=mat["seed"] + 10, shade=C.rgb(hexc(base * 0.6)), reach=25, hard_from=40)
    return atlas, base


def slope_block(atlas: np.ndarray, seed: int) -> np.ndarray:
    """Two cells square: the cap sheared up a ramp rising to the right one cell in two across the
    upper row, over the material's own body; cap and body periodic over the block's width."""
    W = H = 2 * CELL
    cap = atlas[0:CELL, 0:16 * CELL].reshape(CELL, 4, 4, CELL, 4)[:, :, 1].reshape(CELL, 4 * CELL, 4)    # L1 Mids, groups 0-3
    body = atlas[2 * CELL:3 * CELL, 0:16 * CELL].reshape(CELL, 4, 4, CELL, 4)[:, :, 1].reshape(CELL, 4 * CELL, 4)
    cap = A.wrap(cap[:, :W + CELL], W, CELL, seed)[:, :W]
    body = A.wrap(body[:, :W + CELL], W, CELL, seed + 1)[:, :W]
    img = np.concatenate([body, body], axis=0).copy()
    walk = CELL - np.arange(W) * (CELL / W)                                   # the collider's ramp: (0, CELL) -> (W, 0)
    yy = np.arange(H)[:, None]
    for x in range(W):
        y0 = int(round(walk[x]))
        n = min(CELL, H - y0)
        col = cap[:n, x]
        a = col[:, 3:4]
        img[y0:y0 + n, x, :3] = col[:, :3] * a + img[y0:y0 + n, x, :3] * (1 - a)
    img[..., 3] *= (yy >= walk[None, :] - 0.5).astype(np.float32)
    return img


def export(key: str, mat: dict, atlas: np.ndarray, base, slope: np.ndarray) -> list:
    prov = dict(O.provenance(mat["sheet"], (0, 0, 0, 0), 1.0, 0), pipeline="Tools/realm_art/vk_grounds.py")
    prov.pop("piece"), prov.pop("boxInSheet"), prov.pop("scale")
    prov["sourcePrompt"] = prov.pop("prompt")            # the sidecar's own `prompt` is the tile's art brief
    atlas_path = C.save_fill(atlas, REALM, "Ground", mat["stem"] + "_atlas")
    path = C.save_fill(atlas[0:CELL, CELL:2 * CELL], REALM, "Ground", mat["stem"])
    C.write_manifest(path, mat["id"], mat["name"], "Ground", 1, 1,
                     f"Vanilla Kingdom {mat['subject']}, look C, cut from {mat['sheet']} by Tools/realm_art/vk_grounds.py.",
                     fill=True, autotile_group=mat["group"], autotile_kind="layered_hill_strip",
                     art_source="res://" + atlas_path.relative_to(C.REPO).as_posix(),
                     extra=dict(prov, autotileVariants=4, autotileSpan=2, tileSet=SET))
    sp = C.save_fill(slope, REALM, "Ground", mat["stem"] + "_slope")
    C.write_manifest(sp, mat["slope"], mat["slope_name"], "Ground", 4, 4,
                     f"A block of the same {mat['subject']} whose top is a ramp rising to the right, one cell in two, "
                     f"its cap sheared up the ramp; solid below. Joins end to end into one long slope.",
                     autotile_group=mat["group"], extra=dict(prov, cellMeters=1, tileSet=SET))
    hx = hexc(base)
    return [f'yield return RealmTiles.Ground(Set, Dir, "{mat["id"]}", "{mat["name"]}", "{hx}", "{mat["stem"]}", "{mat["group"]}");',
            f'yield return RealmTiles.Slope(Set, Dir, "{mat["slope"]}", "{mat["slope_name"]}", run: 4, rise: 2, solidRows: 2, '
            f'"{hx}", "{mat["stem"]}_slope", "{mat["group"]}");']


def write_registry(lines: list) -> Path:
    body = "\n".join("        " + ln for ln in lines)
    text = f'''namespace Fableland.MapCreation.Data;

using System.Collections.Generic;

/// <summary>
/// The Vanilla Kingdom's grass and terrace grounds (look C): two layered strip atlases and a 1:2
/// slope block of each. WRITTEN BY `Tools/realm_art/vk_grounds.py` — do not edit by hand; change
/// the recipe and run it. Method: `Docs/Art/RealmStyleBible.md` §2.3, §2.3a.
/// </summary>
internal static class VanillaKingdomGroundTileSet
{{
    private const string Set = TileSets.VanillaKingdom;
    private const string Dir = "VanillaKingdom";

    public static IEnumerable<TileDef> Defs()
    {{
{body}
    }}
}}
'''
    path = C.REPO / "Scripts" / "MapCreation" / "Data" / "TileSets" / "VanillaKingdomGroundTileSet.cs"
    path.write_text(text, encoding="utf-8")
    return path


# --------------------------------------------------------------------------- the test strip
def cell_of(atlas: np.ndarray, solid, cx: int, cy: int) -> np.ndarray:
    """The atlas cell the game picks (HillAutotile): depth from the top, edge from the sides,
    group = column mod 4; past the left, right and bottom edges the terrain continues."""
    h, w = len(solid), len(solid[0])
    at = lambda x, y: True if (x < 0 or x >= w or y >= h) else (False if y < 0 else solid[y][x])  # noqa: E731
    layer = 0 if not at(cx, cy - 1) else 3 if not at(cx, cy + 1) else 1 if not at(cx, cy - 2) else 2
    l, r = at(cx - 1, cy), at(cx + 1, cy)
    edge = 3 if (not l and not r) else 0 if not l else 2 if not r else 1
    col = (cx % 4) * 4 + edge
    return atlas[layer * CELL:(layer + 1) * CELL, col * CELL:(col + 1) * CELL]


def test_strip(atlas: np.ndarray, slope: np.ndarray, label: str) -> np.ndarray:
    """A 28 x 7 cell (56 x 14 m) scene: a two-row floor, a four-deep step, a one-cell peak, a
    floating one-row ledge and a two-row ledge (L1 straight on L4), then three slope blocks rising
    onto a plateau."""
    W, H = 28, 7
    g = [[False] * W for _ in range(H)]
    for x in range(W):
        g[5][x] = g[6][x] = True                       # the floor: two rows
    for x in range(2, 5):
        for y in range(2, 5):
            g[y][x] = True                             # a step four deep
    for y in range(1, 5):
        g[y][7] = True                                 # a one-cell peak
    for x in range(9, 12):
        g[2][x] = True                                 # a floating one-row ledge
    for x in range(13, 16):
        g[1][x] = g[2][x] = True                       # a two-row ledge: L1 on L4
    blocks = [(17, 4), (19, 3), (21, 2)]               # slope blocks (top-left cell, 2 x 2 cells): the first one's
    for bx, by in blocks:                              # solid row is the floor's top row, so its ramp starts on the floor
        for x in (bx, bx + 1):
            for y in range(by + 2, 5):
                g[y][x] = True                         # earth under the ramp's solid row
    for x in range(23, W):
        for y in range(2, 5):
            g[y][x] = True                             # the plateau the slope climbs to
    out = np.zeros((H * CELL, W * CELL, 4), np.float32)
    sky = np.array([0.96, 0.75, 0.70, 1.0], np.float32)
    out[:] = sky
    under = set()
    for bx, by in blocks:
        under.update({(bx, by), (bx + 1, by), (bx, by + 1), (bx + 1, by + 1)})
    solid = [[g[y][x] or (x, y) in under for x in range(W)] for y in range(H)]
    for y in range(H):
        for x in range(W):
            if g[y][x] and (x, y) not in under:
                c = cell_of(atlas, solid, x, y)
                a = c[..., 3:4]
                out[y * CELL:(y + 1) * CELL, x * CELL:(x + 1) * CELL, :3] = c[..., :3] * a + out[y * CELL:(y + 1) * CELL, x * CELL:(x + 1) * CELL, :3] * (1 - a)
    for bx, by in blocks:
        tgt = out[by * CELL:(by + 2) * CELL, bx * CELL:(bx + 2) * CELL]
        a = slope[..., 3:4]
        tgt[..., :3] = slope[..., :3] * a + tgt[..., :3] * (1 - a)
    return out


def main() -> None:
    args = sys.argv[1:]
    out_dir = Path(args[args.index("--sheet") + 1]) if "--sheet" in args else None
    lines, strips = [], []
    for key, mat in MATS.items():
        s = slab(mat)
        atlas, base = atlas_of(mat, s)
        slope = slope_block(atlas, mat["seed"] + 20)
        cap = lum(atlas[0:6, 0:16 * CELL][atlas[0:6, 0:16 * CELL, 3] > 0.9]).mean()
        wall = np.percentile(lum(atlas[CELL:3 * CELL][atlas[CELL:3 * CELL, ..., 3] > 0.9]), 95)
        print(f"{key:8} slab {s.shape[1]}x{s.shape[0]}  atlas {atlas.shape[1]}x{atlas.shape[0]}  body {hexc(base)}  "
              f"cap lum {cap:.2f} vs body p95 {wall:.2f}")
        if "--export" in args:
            lines += export(key, mat, atlas, base, slope)
        if out_dir:
            strips.append((mat["name"], test_strip(atlas, slope, mat["name"])))
    if "--export" in args:
        print("registry:", write_registry(lines).relative_to(C.REPO))
    if out_dir:
        out_dir.mkdir(parents=True, exist_ok=True)
        ims = [Image.fromarray((np.clip(st[..., :3], 0, 1) * 255).astype(np.uint8)) for _, st in strips]
        sheet = Image.new("RGB", (ims[0].width, sum(i.height for i in ims) + 40 * len(ims)), (40, 30, 50))
        d = ImageDraw.Draw(sheet)
        try:
            font = ImageFont.truetype("/System/Library/Fonts/Helvetica.ttc", 28)
        except OSError:
            font = ImageFont.load_default()
        y = 0
        for (name, _), im in zip(strips, ims):
            d.text((12, y + 6), f"{name}: a two-row floor, a four-deep step, a peak, a one-row and a two-row ledge, "
                                f"three 1:2 slope blocks onto a plateau (2 m cells, 64 px/m)", fill=(240, 230, 220), font=font)
            sheet.paste(im, (0, y + 40))
            y += im.height + 40
        sheet.save(out_dir / "vk_grounds_test.jpg", quality=88)
        print("sheet:", out_dir / "vk_grounds_test.jpg")


if __name__ == "__main__":
    main()
