#!/usr/bin/env python3
"""Cut Pixolotl's bubble art (v0.15) out of the Unity sheet she already had.

    /opt/homebrew/bin/python3 Tools/pixolotl/cut_bubbles.py

Source: Assets/Sprites/Protagonists/Pixolotl/Bubble/PixelBubble.png, Unity's bubble: six
frames in a 3 x 2 grid that touch one another — the whole bubble, two cracking, two
crumbling, and the droplets it bursts into. Nothing is painted here; the frames are cut,
centred on the bubble, and sized for the game:

  Bubble/pixo_bubble.png       64 px   the projectile (frame 0, filling the square)
  Bubble/pixo_shell.png        160 px  a bubble around a body (her arrival): frame 0 with a
                                       see-through middle, so the body shows inside
  Bubble/pixo_shell_time.png   160 px  the same, turned to her time cyan (the ultimate's seal)
  Assets/Vfx/pixel/pixo_bubble_pop.png  the pop: frames 1-5, a horizontal strip of square
  Assets/Vfx/pixel/pixo_arrival_pop.png (the same, for her arrival's row: VFX ids are unique)
  Assets/Vfx/pixel/pixo_seal_pop.png    frames for the VFX director (VFX.gdd section 8), pink
                                        and time cyan. A frame is POP_FRAME_SCALE bubble
                                        diameters across, so its row draws it with
                                        Scale = POP_FRAME_SCALE x the bubble's radius.

Every output is a pure function of the source: run it again after the source changes.
"""
import colorsys
import os
import sys

import numpy as np
from PIL import Image

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
ART = os.path.join(ROOT, "Assets", "Sprites", "Protagonists", "Pixolotl", "Bubble")
SOURCE = os.path.join(ART, "PixelBubble.png")
VFX = os.path.join(ROOT, "Assets", "Vfx", "pixel")

CELLS_X = [0, 192, 384, None]          # the sheet's columns (the last runs to the edge)
CELLS_Y = [0, 216, None]               # and rows
POP_FRAME_SCALE = 1.5                  # a pop frame is this many bubble diameters across
POP_FRAME_PX = 96                      # each square frame of the strip
BUBBLE_PX = 64
SHELL_PX = 160
TIME_HUE = 0.52                        # her E cyan (VfxTable's accent #3DF6FF is 0.507)


def cells(sheet):
    a = np.asarray(sheet)
    h, w = a.shape[:2]
    xs = [x if x is not None else w for x in CELLS_X]
    ys = [y if y is not None else h for y in CELLS_Y]
    for r in range(len(ys) - 1):
        for c in range(len(xs) - 1):
            yield a[ys[r]:ys[r + 1], xs[c]:xs[c + 1]], (xs[c], ys[r])


def body_box(cell, scatter=False):
    """The bubble's own box in a cell: rows and columns well filled, so the speckles a
    crack throws off do not move it. The droplets frame (scatter) is centred on its mass."""
    alpha = cell[:, :, 3] > 128
    if scatter:
        yy, xx = np.nonzero(alpha)
        return xx.mean(), yy.mean(), None
    cols, rows = alpha.sum(axis=0), alpha.sum(axis=1)
    keep_c = np.nonzero(cols > 0.15 * cols.max())[0]
    keep_r = np.nonzero(rows > 0.15 * rows.max())[0]
    x0, x1, y0, y1 = keep_c[0], keep_c[-1], keep_r[0], keep_r[-1]
    return (x0 + x1 + 1) / 2.0, (y0 + y1 + 1) / 2.0, max(x1 - x0 + 1, y1 - y0 + 1)


def square_around(cell, cx, cy, side):
    """A side x side square of the cell centred on (cx, cy), transparent where it overhangs."""
    out = Image.new("RGBA", (side, side), (0, 0, 0, 0))
    left, top = int(round(cx - side / 2.0)), int(round(cy - side / 2.0))
    out.paste(Image.fromarray(cell), (-left, -top))
    return out


def shell(bubble, size, hue=None):
    """A bubble to wrap a body in: the rim and the highlights stay, the middle goes see-through."""
    img = bubble.resize((size, size), Image.LANCZOS)
    a = np.asarray(img).astype(np.float32)
    yy, xx = np.mgrid[0:size, 0:size]
    r = np.hypot(xx + 0.5 - size / 2.0, yy + 0.5 - size / 2.0) / (size / 2.0)
    rim = np.clip((r - 0.74) / 0.2, 0.0, 1.0)                   # 0 inside, 1 on the rim
    light = a[:, :, :3].max(axis=2) / 255.0
    highlight = np.clip((light - 0.93) / 0.05, 0.0, 1.0)         # the white glints
    keep = np.maximum(0.07 + 0.93 * rim, 0.8 * highlight)        # the body inside must read
    a[:, :, 3] *= keep
    if hue is not None:
        a = recolour(a, hue)
    return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))


def recolour(a, hue):
    """Turn every pixel to one hue, keeping its lightness and most of its saturation."""
    out = a.copy()
    flat = out.reshape(-1, 4)
    for i in range(flat.shape[0]):
        if flat[i, 3] <= 0:
            continue
        h, l, s = colorsys.rgb_to_hls(*(flat[i, :3] / 255.0))
        r, g, b = colorsys.hls_to_rgb(hue, l, min(1.0, s * 1.1))
        flat[i, :3] = (r * 255, g * 255, b * 255)
    return out


def main():
    if not os.path.exists(SOURCE):
        sys.exit("no " + SOURCE)
    sheet = Image.open(SOURCE).convert("RGBA")
    frames = list(cells(sheet))
    if len(frames) != 6:
        sys.exit("expected six frames, found %d" % len(frames))

    first, _ = frames[0]
    cx, cy, diameter = body_box(first)
    bubble = square_around(first, cx, cy, diameter)
    os.makedirs(VFX, exist_ok=True)
    bubble.resize((BUBBLE_PX, BUBBLE_PX), Image.LANCZOS).save(os.path.join(ART, "pixo_bubble.png"))
    shell(bubble, SHELL_PX).save(os.path.join(ART, "pixo_shell.png"))
    shell(bubble, SHELL_PX, TIME_HUE).save(os.path.join(ART, "pixo_shell_time.png"))

    side = int(round(diameter * POP_FRAME_SCALE))
    pops = []
    for index, (cell, _) in enumerate(frames[1:], start=1):
        px, py, _ = body_box(cell, scatter=index == 5)
        pops.append(square_around(cell, px, py, side).resize((POP_FRAME_PX, POP_FRAME_PX), Image.LANCZOS))
    strip = Image.new("RGBA", (POP_FRAME_PX * len(pops), POP_FRAME_PX), (0, 0, 0, 0))
    for i, frame in enumerate(pops):
        strip.paste(frame, (i * POP_FRAME_PX, 0))
    strip.save(os.path.join(VFX, "pixo_bubble_pop.png"))
    strip.save(os.path.join(VFX, "pixo_arrival_pop.png"))   # her arrival's pop: same art, its own row id
    timed = Image.fromarray(np.clip(recolour(np.asarray(strip).astype(np.float32), TIME_HUE), 0, 255).astype(np.uint8))
    timed.save(os.path.join(VFX, "pixo_seal_pop.png"))
    print("bubble %d px across in the sheet; pop frames %d px; 5 frames" % (diameter, side))


if __name__ == "__main__":
    main()
