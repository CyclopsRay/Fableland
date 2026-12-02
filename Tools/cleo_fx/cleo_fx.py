#!/usr/bin/env python3
"""Cleopastar's effect sprites, drawn in code (v0.15, Docs/Cleopastar.gdd "Art").

    /opt/homebrew/bin/python3 Tools/cleo_fx/cleo_fx.py            # writes Assets/Sprites/Protagonists/Cleopastar/Fx/

- cleo_star.png  (128 x 128) a star-fruit slice: five rounded points in her gold, a deeper
                 rim, a pale heart, the five seeds. Its tips reach 46 % of the width from the
                 centre (CleoStar scales by that).
- cleo_sun.png   (256 x 256) the Eye of Ra's disc: white-hot heart, gold, an amber limb and
                 a soft corona. The disc's edge is at 34 % of the width (CleoSun scales by it);
                 the corona fades out by 50 %.
- cleo_star_sheet.png  a contact sheet of both on light, mid and dark grounds, for the hand-off.

Everything is drawn 4x and reduced, so edges are smooth. Colours are her look's
(VfxTable: gold fbe08a, deep gold d9a441, teal 35b3a8).
"""
import math
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "Assets", "Sprites", "Protagonists", "Cleopastar", "Fx")

GOLD = (251, 224, 138)
DEEP = (217, 164, 65)
RIM = (156, 104, 30)
CREAM = (255, 249, 222)
TEAL = (53, 179, 168)
SEED = (96, 62, 30)


def star_radius(theta, r_out, r_in, sharp=1.25):
    """A star-fruit contour: rounded points (a raised cosine, not a polygon)."""
    k = (1.0 + math.cos(5.0 * (theta + math.pi / 2.0))) * 0.5
    return r_in + (r_out - r_in) * (k ** sharp)


def polygon(cx, cy, r_out, r_in, n=720, sharp=1.25, turn=0.0):
    pts = []
    for i in range(n):
        t = i / n * math.tau
        r = star_radius(t - turn, r_out, r_in, sharp)
        pts.append((cx + math.cos(t) * r, cy + math.sin(t) * r))
    return pts


def draw_star(size=128, ss=4):
    s = size * ss
    c = s / 2.0
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    r_out = s * 0.46
    r_in = r_out * 0.56
    # The rim, then the flesh a little inside it.
    d.polygon(polygon(c, c, r_out, r_in), fill=RIM + (255,))
    d.polygon(polygon(c, c, r_out - s * 0.025, r_in - s * 0.02), fill=DEEP + (255,))
    # Flesh: a radial gradient from cream to gold, masked by an inner star.
    mask = Image.new("L", (s, s), 0)
    ImageDraw.Draw(mask).polygon(polygon(c, c, r_out - s * 0.045, r_in - s * 0.035), fill=255)
    yy, xx = np.mgrid[0:s, 0:s]
    dist = np.sqrt((xx - c) ** 2 + (yy - c) ** 2) / r_out
    t = np.clip(dist / 0.6, 0.0, 1.0)[..., None]      # full gold by 60 % of the way out
    flesh = np.array(CREAM) * (1 - t) ** 1.6 + np.array(GOLD) * (1 - (1 - t) ** 1.6)
    flesh_img = Image.fromarray(np.dstack([flesh.astype(np.uint8), np.full((s, s), 255, np.uint8)]), "RGBA")
    img.paste(flesh_img, (0, 0), mask)
    d = ImageDraw.Draw(img)
    # The pale heart: a small star, and a vein from it to each point.
    d.polygon(polygon(c, c, s * 0.15, s * 0.085, sharp=1.0), fill=CREAM + (255,))
    for i in range(5):
        a = -math.pi / 2 + i * math.tau / 5
        x0, y0 = c + math.cos(a) * s * 0.12, c + math.sin(a) * s * 0.12
        x1, y1 = c + math.cos(a) * r_out * 0.80, c + math.sin(a) * r_out * 0.80
        d.line([(x0, y0), (x1, y1)], fill=CREAM + (190,), width=int(s * 0.018))
    # The seeds, between the points, around the heart.
    for i in range(5):
        a = -math.pi / 2 + (i + 0.5) * math.tau / 5
        x, y = c + math.cos(a) * s * 0.17, c + math.sin(a) * s * 0.17
        rx, ry = s * 0.028, s * 0.045
        seed = Image.new("RGBA", (int(rx * 4), int(ry * 4)), (0, 0, 0, 0))
        ImageDraw.Draw(seed).ellipse([rx, ry, rx * 3, ry * 3], fill=SEED + (235,))
        seed = seed.rotate(-math.degrees(a) + 90, resample=Image.BICUBIC, expand=True)
        img.alpha_composite(seed, (int(x - seed.width / 2), int(y - seed.height / 2)))
    # Her teal: a glint on the top point.
    gx, gy = c + s * 0.03, c - r_out * 0.66
    d.ellipse([gx - s * 0.03, gy - s * 0.05, gx + s * 0.03, gy + s * 0.05], fill=(220, 255, 250, 200))
    d.ellipse([gx - s * 0.012, gy - s * 0.02, gx + s * 0.012, gy + s * 0.02], fill=TEAL + (255,))
    return img.resize((size, size), Image.LANCZOS)


def draw_sun(size=256, ss=4):
    s = size * ss
    c = s / 2.0
    yy, xx = np.mgrid[0:s, 0:s]
    r = np.sqrt((xx - c) ** 2 + (yy - c) ** 2) / s       # 0 at the centre, 0.5 at the edge
    disc = 0.34
    rgba = np.zeros((s, s, 4), np.float64)
    # The corona: a warm glow fading out by 50 %.
    glow = np.clip(1.0 - (r - disc) / (0.5 - disc), 0.0, 1.0) ** 2.2
    rgba[..., :3] = np.array(DEEP) * 0.6 + np.array(GOLD) * 0.4
    rgba[..., 3] = glow * 150
    # The disc: white-hot heart, gold, an amber limb darkening to the edge (limb darkening).
    inside = r <= disc
    u = np.clip(r / disc, 0.0, 1.0)
    heart = np.array((255, 253, 240))
    gold = np.array(GOLD)
    amber = np.array((236, 150, 40))
    col = np.where((u < 0.45)[..., None], heart + (gold - heart) * (u / 0.45)[..., None] ** 1.5,
                   gold + (amber - gold) * np.clip((u - 0.45) / 0.55, 0.0, 1.0)[..., None] ** 1.8)
    rgba[inside, :3] = col[inside]
    edge_alpha = np.clip((disc - r) * s / 6.0, 0.0, 1.0)      # a soft 6-px edge at 4x
    rgba[..., 3] = np.maximum(rgba[..., 3], edge_alpha * 255 * inside)
    img = Image.fromarray(rgba.clip(0, 255).astype(np.uint8), "RGBA")
    # A thin deep-gold ring at the limb.
    d = ImageDraw.Draw(img)
    rr = disc * s
    d.ellipse([c - rr, c - rr, c + rr, c + rr], outline=RIM + (200,), width=int(s * 0.008))
    return img.resize((size, size), Image.LANCZOS)


def sheet(star, sun):
    grounds = [(238, 232, 214), (120, 128, 140), (18, 20, 34)]
    w = 3 * 300
    out = Image.new("RGBA", (w, 300), (0, 0, 0, 255))
    for i, g in enumerate(grounds):
        tile = Image.new("RGBA", (300, 300), g + (255,))
        tile.alpha_composite(sun, (22, 22))
        tile.alpha_composite(star.resize((96, 96), Image.LANCZOS), (190, 190))
        tile.alpha_composite(star.resize((40, 40), Image.LANCZOS), (200, 140))
        out.paste(tile, (i * 300, 0))
    return out


def main():
    os.makedirs(OUT, exist_ok=True)
    star = draw_star()
    sun = draw_sun()
    star.save(os.path.join(OUT, "cleo_star.png"))
    sun.save(os.path.join(OUT, "cleo_sun.png"))
    if len(sys.argv) > 1:
        sheet(star, sun).convert("RGB").save(sys.argv[1])
    print("wrote", OUT)


if __name__ == "__main__":
    main()
