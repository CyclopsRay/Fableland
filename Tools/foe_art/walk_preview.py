#!/usr/bin/env python3
"""A foe's walk clip, moving across the beach beside Pomegraknight — the picture the owner
judges a walk by before it is wired into a scene.

The clip is a sheet of equal frames with its `.json` beside it (what `Tools/rika/sheet.py
build` writes). The stage is the capture `stage_foes.gd --do=clean` takes at twice the game's
zoom, so the top band of the GIF shows the foe at twice its size and the bottom band at the
size it has in the game. The foe crosses the floor at its real speed, so sliding feet show.

    /opt/homebrew/bin/python3 Tools/foe_art/walk_preview.py Assets/Sprites/Foes/Crab/crab_walk/crab_walk.png \
        --width-m 1.9 --speed 2.8125 --feet-row 190 --out <file.gif> [--loops 2] [--fps 12]
        [--rock 6 --rock-cycles 2 --rock-phase 4]     # a turn about the feet, as the scene's rotation track adds it:
                                                      # degrees x cos(2 pi x cycles x (frame - phase) / frames)
"""

from __future__ import annotations

import json
import math
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

REPO = Path(__file__).resolve().parents[2]
STAGE = REPO / "Docs" / "Art" / "StyleExploration" / "vkfoes" / "stage"
INK = (30, 49, 65)
FONTS = ["/System/Library/Fonts/Supplemental/Arial Bold.ttf", "/System/Library/Fonts/Helvetica.ttc"]


def font(size: int):
    for path in FONTS:
        if Path(path).is_file():
            return ImageFont.truetype(path, size)
    return ImageFont.load_default()


def frames_of(png: Path):
    rec = json.loads(png.with_suffix(".json").read_text(encoding="utf-8"))
    fw, fh = rec["frame"]
    sheet = Image.open(png).convert("RGBA")
    cols = rec.get("columns", sheet.width // fw)
    out = [sheet.crop(((i % cols) * fw, (i // cols) * fh, (i % cols + 1) * fw, (i // cols + 1) * fh))
           for i in range(rec["frames"])]
    return out, rec


def main() -> int:
    args = sys.argv[1:]
    if not args:
        print(__doc__)
        return 2

    def opt(name, default, cast=float):
        return cast(args[args.index(name) + 1]) if name in args else default

    png = Path(args[0]) if Path(args[0]).is_absolute() else REPO / args[0]
    frames, rec = frames_of(png)
    width_m = opt("--width-m", 1.9)
    speed = opt("--speed", 2.8125)                # metres a second
    feet_row = opt("--feet-row", rec["frame"][1] - 1, int)
    rock = opt("--rock", 0.0)                     # degrees to each side, about the feet
    cycles = opt("--rock-cycles", 1.0)            # rocks per pass of the clip
    phase = opt("--rock-phase", 0.0)              # the frame on which it leans furthest right
    loops = opt("--loops", 2, int)
    fps = opt("--fps", float(rec.get("fps", 12)))
    body_px = opt("--body-px", 0.0)               # the foe's width in the frame; measured on frame 0 when not given
    out = Path(args[args.index("--out") + 1])
    label = args[args.index("--label") + 1] if "--label" in args else png.stem

    info = json.loads((STAGE / "clean_2x.json").read_text())
    stage = Image.open(STAGE / "clean_2x.png").convert("RGB")
    px_per_m = info["pixelsPerMetre"] * info["zoom"]          # screen px per metre in the capture
    floor, x0 = info["floorY"], info["playerX"]
    if not body_px:
        box = frames[0].getbbox()
        body_px = box[2] - box[0]
    k = width_m * px_per_m / body_px                          # frame px -> capture px
    fw, fh = rec["frame"]

    band = (0, int(floor) - 215, stage.width, int(floor) + 45)        # the strip the foe walks in
    top = stage.crop(band)
    small = top.resize((top.width // 2, top.height // 2), Image.LANCZOS)
    canvas_h = top.height + small.height + 36
    n = len(frames) * loops
    start_m, out_frames = 2.2, []
    for i in range(n):
        f = frames[i % len(frames)]
        angle = rock * math.cos(2 * math.pi * cycles * ((i % len(frames)) - phase) / len(frames)) if rock else 0.0
        big = f.resize((round(fw * k), round(fh * k)), Image.LANCZOS)
        if angle:
            pivot = (big.width / 2, feet_row * k)
            big = big.rotate(-angle, resample=Image.BICUBIC, center=pivot)
        x_m = start_m + speed * i / fps
        cx = x0 + x_m * px_per_m
        frame = Image.new("RGB", (stage.width, canvas_h), (232, 226, 214))
        strip = top.copy()
        strip.paste(big, (round(cx - big.width / 2), round(floor - band[1] - feet_row * k)), big)
        frame.paste(strip, (0, 0))
        # the same strip at the game's own size
        half = strip.resize((strip.width // 2, strip.height // 2), Image.LANCZOS)
        frame.paste(half, ((stage.width - half.width) // 2, top.height + 30))
        d = ImageDraw.Draw(frame)
        d.text((12, 8), f"{label} - twice as close as the game shows it", fill=INK, font=font(18))
        d.text((12, top.height + 6), "the same, at the size it has in the game", fill=INK, font=font(16))
        out_frames.append(frame.quantize(colors=160, method=Image.MEDIANCUT, dither=Image.NONE))
    out.parent.mkdir(parents=True, exist_ok=True)
    out_frames[0].save(out, save_all=True, append_images=out_frames[1:], duration=round(1000 / fps), loop=0)
    print(f"{out}  {len(out_frames)} frames, {out.stat().st_size / 1e6:.1f} MB, foe {width_m} m wide = {body_px * k:.0f} px here")
    return 0


if __name__ == "__main__":
    sys.exit(main())
