#!/usr/bin/env python3
"""The tsunami's picture (`Docs/Gameplay.gdd` §A.6.1): one painted wave, cut and measured.

The model painted it (`VKC-VK-BEACH-TSUNAMI` in `vk_objects_prompts.json`: GPT Image 2.5 through
OpenAI's API, image-to-image from the approved beach concept `VKC-VK-BEACH-A` and a capture of the
game's generated sea, transparent sheet); this script owns everything the game relies on:

- **The box.** The picture is cropped to the wave's main body: its front (the face, the side it
  travels toward), its back (the end of its wash), its top (the crest) and its base (the level line
  it stands on). Spray outside that box is dropped; the game throws its own (particles). The box IS
  the hit envelope above the floor: the game draws the picture over [safe line, floor] and the top of
  the crest is the safe line, so a fighter above the line looks as safe as it is.
- **The silhouette.** The top of the body, column by column (alpha over a half, specks ignored by a
  running median over about 0.4 m), simplified: `top` in the sidecar, as shares of the box (u from the face, 0, to the
  wash's end, 1; v from the crest, 0, to the base, 1). The game closes it along the base and on
  down to the map's bottom edge (a swimmer in the sea is hit as well): that polygon is the wave's
  hitbox, so what is hit is what the water covers.
- **Where the foam is.** `lip` (the front-most point of the crest: where the spray leaves) and
  `crest` (the top) for the particles; `foamShare`, how much of the picture is foam.

Output:

    Assets/Sprites/Tiles/VanillaKingdom/Hazard/hazard_tsunami.png        the picture (its face on its LEFT)
    Assets/Sprites/Tiles/VanillaKingdom/Hazard/hazard_tsunami.wave.json  its measures and provenance

Usage:
    /opt/homebrew/bin/python3 Tools/realm_art/vk_tsunami.py [--sheet DIR]

`--sheet DIR` writes `tsunami_cut.png` there: the original, the box and the silhouette drawn on it,
and the cut picture on the realm's sky colour.
"""
from __future__ import annotations

import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path.insert(0, str(HERE))
sys.path.insert(0, str(ROOT / "Tools"))
import aikit as A  # noqa: E402
import vk_objects as VO  # noqa: E402

SHEET = "VKC-VK-BEACH-TSUNAMI"
OUT = ROOT / "Assets" / "Sprites" / "Tiles" / "VanillaKingdom" / "Hazard"
PICTURE = "hazard_tsunami.png"
SIDECAR = "hazard_tsunami.wave.json"
WIDTH_PX = 1024              # the picture's width: 16 m drawn at 32 screen px a metre is 512 px, so twice that
SKY = (244, 168, 159)        # the realm's canvas, #F4A89F


def main_body(rgba: np.ndarray) -> np.ndarray:
    """The wave alone: the largest painted region (specks of spray that do not touch it are not it)."""
    found = VO.VC.separate(rgba[..., 3], min_px=20000, step=4)
    if not found:
        raise SystemExit(f"{SHEET}: nothing painted")
    mask, _box = max(found, key=lambda t: t[0].sum())
    return mask


def measure(rgba: np.ndarray, body: np.ndarray):
    a = rgba[..., 3] * body
    solid = a > 0.5
    h, w = solid.shape
    rows = np.nonzero(solid.any(axis=1))[0]
    base = int(rows.max())                                    # the level line it stands on
    # the top of each column, specks ignored: a running median over 41 columns (about 0.4 m)
    top = np.full(w, -1.0)
    for x in range(w):
        ys = np.nonzero(solid[:, x])[0]
        if len(ys):
            top[x] = ys.min()
    cols = np.nonzero(top >= 0)[0]
    smooth = VO.running_median(top[cols], 41)
    # the body's columns: those whose paint reaches down to the base (a speck of spray does not)
    reach = np.array([solid[max(0, base - 6):base + 1, x].any() for x in cols])
    keep = cols[reach]
    front, back = int(keep.min()), int(keep.max())
    prof = {int(x): float(y) for x, y in zip(cols, smooth)}
    crest_y = min(prof[x] for x in range(front, back + 1) if x in prof)
    box = (front, int(np.floor(crest_y)), back + 1, base + 1)
    return box, prof


def silhouette(prof: dict, box) -> list:
    """The top of the body as shares of the box, from the face (u 0) to the wash's end (u 1)."""
    x0, y0, x1, y1 = box
    w, h = x1 - x0, y1 - y0
    pts = [(float(x - x0), prof[x] - y0) for x in range(x0, x1) if x in prof]
    simple = VO.simplify(pts, tol=h / 90.0)
    out = []
    for px, py in simple:
        out.append([round(min(max(px / (w - 1), 0.0), 1.0), 4), round(min(max(py / h, 0.0), 1.0), 4)])
    out[0][0], out[-1][0] = 0.0, 1.0
    return out


def main() -> None:
    sheet_dir = None
    if "--sheet" in sys.argv:
        sheet_dir = Path(sys.argv[sys.argv.index("--sheet") + 1])
    rgba = VO.sheet(SHEET)
    body = main_body(rgba)
    box, prof = measure(rgba, body)
    x0, y0, x1, y1 = box
    crop = rgba[y0:y1, x0:x1].copy()
    crop[..., 3] = np.where(crop[..., 3] < 0.03, 0.0, crop[..., 3])
    scale = WIDTH_PX / (x1 - x0)
    pic = A.resize(crop, WIDTH_PX, (y1 - y0) * scale)
    pic[..., 3] = np.where(pic[..., 3] < 0.03, 0.0, pic[..., 3])
    top = silhouette(prof, box)

    # the lip (the crest's front-most point near the top) and the crest (the top)
    crest = min(top, key=lambda p: p[1])
    lip = min((p for p in top if p[1] < 0.45), key=lambda p: p[0])
    rgb = pic[..., :3]
    lum = rgb.mean(axis=2)
    foam = ((lum > 0.78) & (pic[..., 3] > 0.5)).sum() / max((pic[..., 3] > 0.5).sum(), 1)

    OUT.mkdir(parents=True, exist_ok=True)
    VO.save_png(pic, OUT / PICTURE)
    s = VO.recipe_sheet(SHEET)
    row = next((r for r in json.loads(VO.MANIFEST.read_text(encoding="utf-8"))["images"] if r.get("id") == SHEET), {})
    sidecar = {
        "_about": "The tsunami's picture, measured (Tools/realm_art/vk_tsunami.py; Gameplay.gdd §A.6.1). The picture's face is on its LEFT: the game flips it for a wave that runs east. The game draws it over the wave's box above the floor (front to back, safe line to floor); top is the silhouette's top edge as shares of that box (u from the face, v from the crest), which the game closes along the base and down to the map's bottom edge: the hitbox. lip and crest place the spray.",
        "picture": PICTURE,
        "faces": "left",
        "sizePx": [int(pic.shape[1]), int(pic.shape[0])],
        "top": top,
        "lip": lip,
        "crest": crest,
        "foamShare": round(float(foam), 3),
        "provenance": {
            "sheet": SHEET, "boxInSheet": [int(v) for v in box], "scale": round(scale, 4),
            "input": s.get("input", ""), "model": row.get("model", "GPT Image 2.5 (OpenAI API, sunburst, high)"),
            "time": row.get("generated", ""), "usd": row.get("usd", None), "prompt": s["prompt"],
            "pipeline": "Tools/realm_art/vk_tsunami.py",
        },
    }
    (OUT / SIDECAR).write_text(json.dumps(sidecar, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    print(f"{SHEET}: box {box} in the sheet ({x1 - x0} x {y1 - y0} px, aspect {(x1 - x0) / (y1 - y0):.3f}), "
          f"picture {pic.shape[1]} x {pic.shape[0]}, silhouette {len(top)} points, crest {crest}, lip {lip}, foam {foam:.2f}")

    if sheet_dir:
        sheet_dir.mkdir(parents=True, exist_ok=True)
        orig = Image.fromarray((np.clip(rgba, 0, 1) * 255).astype(np.uint8), "RGBA")
        bg = Image.new("RGBA", orig.size, SKY + (255,))
        bg.alpha_composite(orig)
        d = ImageDraw.Draw(bg)
        d.rectangle([x0, y0, x1 - 1, y1 - 1], outline=(255, 255, 0, 255), width=3)
        pts = [(x0 + u * (x1 - x0 - 1), y0 + v * (y1 - y0)) for u, v in top]
        d.line(pts + [(x1 - 1, y1), (x0, y1), pts[0]], fill=(255, 0, 0, 255), width=3)
        cut = Image.fromarray((np.clip(pic, 0, 1) * 255).astype(np.uint8), "RGBA")
        cbg = Image.new("RGBA", cut.size, SKY + (255,))
        cbg.alpha_composite(cut)
        W = max(bg.width, cbg.width)
        out = Image.new("RGB", (W, bg.height + cbg.height + 20), (40, 40, 40))
        out.paste(bg.convert("RGB"), (0, 0))
        out.paste(cbg.convert("RGB"), (0, bg.height + 20))
        out.save(sheet_dir / "tsunami_cut.png")
        print(f"wrote {sheet_dir / 'tsunami_cut.png'}")


if __name__ == "__main__":
    main()
