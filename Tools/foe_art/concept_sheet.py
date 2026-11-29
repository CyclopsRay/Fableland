#!/usr/bin/env python3
"""Turn a foe CONCEPT sheet into the two pictures the owner picks from.

A concept sheet is one generated image of several candidates on magenta
(`foe_prompts.json`, ids `VKF-…-CONCEPT`). An image model does not hold a size, cannot be
trusted with lettering, and has never seen Pomegraknight — so code does the rest:

  * `<id>_designs.jpg` — every candidate cut out, enlarged on a plain ground and lettered;
  * `<id>_in_game.jpg` — the same candidates laid on a real capture of the beach, at the size
    they would have in the game, beside the real Pomegraknight (the capture is taken at twice
    the game's zoom by `Docs/Art/StyleExploration/vkfoes/stage_foes.gd --do=clean`).

Nothing here enters the game: it is the review step before a pose sheet is generated.

    /opt/homebrew/bin/python3 Tools/foe_art/concept_sheet.py VKF-CRAB-CONCEPT --clean <dir with clean_2x.png/.json> --out <dir>
"""

from __future__ import annotations

import json
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent / "realm_art"))

import numpy as np  # noqa: E402
from PIL import Image, ImageDraw, ImageFont  # noqa: E402

import aikit as A  # noqa: E402
import common as C  # noqa: E402

INK = (30, 49, 65)
PAPER = (232, 226, 214)
FONTS = ["/System/Library/Fonts/Supplemental/Arial Bold.ttf", "/System/Library/Fonts/Helvetica.ttc",
         "/Library/Fonts/Arial.ttf"]

# What each cell of a concept sheet is: its letter, how wide it is in the game (metres), and
# where it goes on the stage — "ground" stands on the floor, a number is metres above it.
# `x_m` is metres to the right of Pomegraknight.
CONCEPTS = {
    "VKF-CRAB-CONCEPT": dict(
        title="The new crab - facing right, turned, one giant claw. Pick a row and a colour.",
        grid=(3, 2),
        rows=["A - the claw nearest YOU (the viewer) is the giant one",
              "B - the LEADING claw (toward the fighter it chases) is the giant one"],
        cells=[dict(label="A1", width_m=1.9, at="ground", x_m=2.2), dict(label="A2", width_m=1.9, at="ground", x_m=4.7),
               dict(label="A3", width_m=1.9, at="ground", x_m=7.2), dict(label="B1", width_m=1.9, at="ground", x_m=9.7),
               dict(label="B2", width_m=1.9, at="ground", x_m=12.2), dict(label="B3", width_m=1.9, at="ground", x_m=14.7)],
    ),
    "VKF-GULL-CONCEPT": dict(
        title="The seagull and its poop. Pick a gull (S1-S3) and a poop (white or brown).",
        grid=(4, 2),
        rows=["Seagull: S1 plump, S2 bully, S3 fluffball - and S1 diving", "Its poop: falling, then the puddle it leaves"],
        cells=[dict(label="S1", width_m=2.0, at=3.6, x_m=2.8), dict(label="S2", width_m=2.0, at=3.6, x_m=6.0),
               dict(label="S3", width_m=2.0, at=3.6, x_m=9.2), dict(label="S1 diving", width_m=2.0, at=4.3, x_m=11.6),
               dict(label="white", width_m=0.55, at=1.4, x_m=2.8), dict(label="white puddle", width_m=1.25, at="ground", x_m=4.6),
               dict(label="brown", width_m=0.55, at=1.4, x_m=7.6), dict(label="brown puddle", width_m=1.25, at="ground", x_m=9.4)],
        # the rest of the cast, borrowed from another sheet: the boss is the crab at twice the size
        extras=[dict(sheet="VKF-CRAB-CONCEPT", grid=(3, 2), cell=3, label="BOSS crab = your pick, x2",
                     width_m=3.8, at="ground", x_m=13.9)],
    ),
}


def font(size: int):
    for path in FONTS:
        if Path(path).is_file():
            return ImageFont.truetype(path, size)
    return ImageFont.load_default()


def cut(original: Path, grid):
    """The candidates, keyed off magenta, each trimmed to its own main piece's box."""
    rgba = A.key(A.load_rgb(original), despill="all", hue=0.30)
    boxes = A.split_grid(rgba[..., 3], *grid)
    crops = []
    for box in boxes:
        x0, y0, x1, y1 = A.trim(rgba[..., 3], box)
        crops.append(C.to_pil(rgba[y0:y1, x0:x1]))
    return crops


def designs(spec: dict, crops, out: Path) -> Path:
    cols, rows = spec["grid"]
    cell, pad, head, band = 420, 26, 64, 46
    w = cols * cell + pad * 2
    h = head + rows * (cell + band) + pad
    sheet = Image.new("RGB", (w, h), PAPER)
    draw = ImageDraw.Draw(sheet)
    draw.text((pad, 18), spec["title"], fill=INK, font=font(24))
    for i, crop in enumerate(crops[:cols * rows]):
        r, c = divmod(i, cols)
        x0, y0 = pad + c * cell, head + r * (cell + band)
        if c == 0:
            draw.text((x0, y0 + 6), spec["rows"][r], fill=INK, font=font(20))
        k = min((cell - 40) / crop.width, (cell - 40) / crop.height)
        big = crop.resize((max(1, round(crop.width * k)), max(1, round(crop.height * k))), Image.NEAREST if k >= 2 else Image.LANCZOS)
        px, py = x0 + (cell - big.width) // 2, y0 + band + (cell - big.height) // 2
        draw.ellipse((px + big.width * 0.12, py + big.height - 14, px + big.width * 0.88, py + big.height + 8), fill=(205, 197, 180))
        sheet.paste(big, (px, py), big)
        draw.text((x0 + 12, y0 + band + 8), spec["cells"][i]["label"], fill=INK, font=font(30))
    path = out / f"{spec['id']}_designs.jpg"
    sheet.save(path, quality=92)
    return path


def in_game(spec: dict, crops, clean: Path, out: Path) -> Path:
    info = json.loads((clean / "clean_2x.json").read_text())
    stage = Image.open(clean / "clean_2x.png").convert("RGB")
    px_per_m = info["pixelsPerMetre"] * info["zoom"]          # screen px per metre in the capture
    floor, x0 = info["floorY"], info["playerX"]
    draw = ImageDraw.Draw(stage)
    crops, cells = list(crops), list(spec["cells"])
    for extra in spec.get("extras", []):
        other = spec["src"] / f"{extra['sheet']}.png"
        if other.is_file():
            crops.append(cut(other, extra["grid"])[extra["cell"]])
            cells.append(extra)
    for crop, cell in zip(crops, cells):
        k = cell["width_m"] * px_per_m / crop.width
        small = crop.resize((max(1, round(crop.width * k)), max(1, round(crop.height * k))), Image.LANCZOS)
        cx = x0 + cell["x_m"] * px_per_m
        bottom = floor if cell["at"] == "ground" else floor - cell["at"] * px_per_m + small.height / 2
        left, top = round(cx - small.width / 2), round(bottom - small.height)
        stage.paste(small, (left, top), small)
        text = cell["label"]
        tw = draw.textlength(text, font=font(20))
        draw.text((cx - tw / 2, top - 28), text, fill=INK, font=font(20))
    draw.text((16, 12), "In the game, twice as close as the camera normally is. Pomegraknight is 2 m tall.", fill=INK, font=font(18))
    path = out / f"{spec['id']}_in_game.jpg"
    stage.save(path, quality=92)
    return path


def main() -> int:
    args = sys.argv[1:]
    if not args or args[0] not in CONCEPTS:
        print(f"usage: concept_sheet.py <{' | '.join(CONCEPTS)}> [--src DIR] [--file PNG] --clean DIR --out DIR")
        return 2
    spec = dict(CONCEPTS[args[0]], id=args[0])

    def opt(name, default=None):
        return Path(args[args.index(name) + 1]) if name in args else default

    src = opt("--src", C.REPO / "Docs" / "Art" / "StyleExploration" / "vkfoes" / "originals")
    original = opt("--file", src / f"{args[0]}.png")
    spec["src"] = src
    out = opt("--out", Path("."))
    clean = opt("--clean")
    if not original.is_file():
        print(f"no original {original}")
        return 1
    out.mkdir(parents=True, exist_ok=True)
    crops = cut(original, spec["grid"])
    print("designs:", designs(spec, crops, out))
    if clean:
        print("in game:", in_game(spec, crops, clean, out))
    return 0


if __name__ == "__main__":
    sys.exit(main())
