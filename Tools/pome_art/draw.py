#!/opt/homebrew/bin/python3
"""Pomegraknight's small pictures, drawn in code (v0.15): her seed, its burning look, and the
fire a burning seed leaves on the ground.

    /opt/homebrew/bin/python3 Tools/pome_art/draw.py            # write the three PNGs
    /opt/homebrew/bin/python3 Tools/pome_art/draw.py --preview  # and a contact sheet in Docs/_handoff/pomo

Everything is drawn four times larger and shrunk (anti-aliasing), in her palette
(Pomegraknight.gdd: deep ruby body, pale cream flesh, orange-yellow fire; VfxTable's look for
her: ruby wash cf3f5c, deep rim 8e1f3c, cream fff1d2). Deterministic: no randomness is drawn
from anything but the fixed seeds below, so a rerun writes the same bytes.

  * `pome_seed.png` (128 x 64): a pomegranate aril - a plump faceted kernel of ruby juice with
    the pale seed inside it - pointing right (+X), as the projectile turns to its travel.
  * `pome_seed_burning.png` (128 x 64): the same kernel gone ember-hot, a flame streaming
    back from it to the left. Both keep the kernel at the canvas centre, which is the seed's.
  * `pome_fire_patch.png` (512 x 64): four frames (128 x 64) of a low fire on scattered
    glowing arils, feet on the bottom row, for PomeFirePatch to flicker through.
"""

import math
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets/Sprites/Protagonists/Pomegraknight/Seed"
SS = 4  # supersampling

RUBY = (207, 63, 92)
RUBY_DEEP = (142, 31, 60)
RUBY_DARK = (92, 14, 38)
CREAM = (255, 241, 210)
EMBER = (255, 112, 40)
FLAME = (255, 168, 52)
GOLD = (255, 222, 120)


def canvas(w, h):
    return Image.new("RGBA", (w * SS, h * SS), (0, 0, 0, 0))


def shrink(im, w, h):
    return im.resize((w, h), Image.LANCZOS)


def kernel_outline(cx, cy, length, height, point=0.38, steps=64):
    """A plump teardrop pointing right: round at the front (+X), drawn to a soft point at the
    back. Faceted a little (an aril is a juice sac pressed by its neighbours)."""
    pts = []
    for i in range(steps):
        t = i / steps * 2 * math.pi
        x = math.cos(t)
        y = math.sin(t)
        # the back half narrows toward a point
        if x < 0:
            y *= (1 + x * point) ** 1.15
        r = 1 + 0.045 * math.cos(5 * t + 0.6)        # facets
        pts.append((cx + x * length / 2 * r, cy + y * height / 2 * r))
    return pts


def draw_kernel(im, cx, cy, length, height, body, rim, hot=False):
    d = ImageDraw.Draw(im)
    out = kernel_outline(cx, cy, length, height)
    d.polygon(out, fill=rim + (255,))
    inner = kernel_outline(cx + length * 0.02, cy - height * 0.02, length * 0.86, height * 0.80)
    d.polygon(inner, fill=body + (255,))
    # the juice glows toward the front-top; a darker belly below
    glow = Image.new("RGBA", im.size, (0, 0, 0, 0))
    g = ImageDraw.Draw(glow)
    g.ellipse([cx - length * 0.10, cy - height * 0.36, cx + length * 0.38, cy + height * 0.10],
              fill=((255, 150, 90) if hot else (240, 98, 120)) + (170,))
    glow = glow.filter(ImageFilter.GaussianBlur(length * 0.10))
    mask = Image.new("L", im.size, 0)
    ImageDraw.Draw(mask).polygon(inner, fill=255)
    im.paste(Image.alpha_composite(im, glow), (0, 0), mask)
    # the pale seed inside, toward the back
    d = ImageDraw.Draw(im)
    sx, sy = cx - length * 0.16, cy + height * 0.06
    seed = kernel_outline(sx, sy, length * 0.30, height * 0.34, point=0.5)
    d.polygon(seed, fill=(CREAM if not hot else GOLD) + (215,))
    # the shine: one bright crescent on the front-top, one small dot
    d.ellipse([cx + length * 0.10, cy - height * 0.33, cx + length * 0.30, cy - height * 0.18],
              fill=(255, 255, 255, 235))
    d.ellipse([cx - length * 0.05, cy - height * 0.30, cx + length * 0.02, cy - height * 0.22],
              fill=(255, 255, 255, 180))


def flame_tongue(d, x, base, w, h, lean, colour, alpha):
    """One flame: a teardrop standing on `base`, tip leaning by `lean` (fraction of h)."""
    pts = []
    for i in range(41):
        t = i / 40
        # left edge up, then right edge down
        side = -1 if t <= 0.5 else 1
        u = t * 2 if t <= 0.5 else (1 - t) * 2           # 0 at the tip ... 1 at the base
        u = 1 - u
        half = w / 2 * math.sin(math.pi * min(1.0, (1 - u) * 0.95 + 0.05)) ** 0.8 * (1 - u) ** 0.35
        y = base - h * u
        cx = x + lean * h * u * u
        pts.append((cx + side * half, y))
    d.polygon(pts, fill=colour + (alpha,))


def draw_seed(burning):
    w, h = 128, 64
    im = canvas(w, h)
    cx, cy = w / 2 * SS, h / 2 * SS
    L, H = 46 * SS, 32 * SS
    if burning:
        # the flame streams back (left) from the kernel, in three nested tongues lying down
        fire = Image.new("RGBA", im.size, (0, 0, 0, 0))
        fd = ImageDraw.Draw(fire)
        for scale, colour, alpha in ((1.0, EMBER, 200), (0.78, FLAME, 225), (0.52, GOLD, 240)):
            length = 62 * SS * scale
            half = 15 * SS * scale
            pts = []
            for i in range(33):
                t = i / 32                                 # 0 at the kernel, 1 at the tail's tip
                wob = math.sin(t * 9 + scale * 3) * 2.2 * SS * t
                rad = half * (1 - t) ** 0.9
                pts.append((cx - L * 0.20 - length * t, cy - rad + wob))
            for i in range(32, -1, -1):
                t = i / 32
                wob = math.sin(t * 9 + scale * 3) * 2.2 * SS * t
                rad = half * (1 - t) ** 0.9
                pts.append((cx - L * 0.20 - length * t, cy + rad * 0.85 + wob))
            fd.polygon(pts, fill=colour + (alpha,))
        halo = fire.filter(ImageFilter.GaussianBlur(5 * SS))
        im = Image.alpha_composite(im, halo)
        im = Image.alpha_composite(im, fire.filter(ImageFilter.GaussianBlur(1.2 * SS)))
        # a hot rim of glow round the kernel itself
        ring = Image.new("RGBA", im.size, (0, 0, 0, 0))
        ImageDraw.Draw(ring).polygon(kernel_outline(cx, cy, L * 1.18, H * 1.22), fill=FLAME + (170,))
        im = Image.alpha_composite(im, ring.filter(ImageFilter.GaussianBlur(4 * SS)))
        draw_kernel(im, cx, cy, L, H, body=(238, 84, 58), rim=(150, 30, 24), hot=True)
    else:
        shadow = Image.new("RGBA", im.size, (0, 0, 0, 0))
        ImageDraw.Draw(shadow).polygon(kernel_outline(cx, cy, L * 1.08, H * 1.12), fill=RUBY_DARK + (150,))
        im = Image.alpha_composite(im, shadow.filter(ImageFilter.GaussianBlur(1.5 * SS)))
        draw_kernel(im, cx, cy, L, H, body=RUBY, rim=RUBY_DEEP)
    return shrink(im, w, h)


def draw_patch_frame(index):
    w, h = 128, 64
    im = canvas(w, h)
    base = (h - 3) * SS
    rng = np.random.default_rng(1500)            # the same layout for every frame
    tongues = [(x, rng.uniform(0.55, 1.0), rng.uniform(0, 6.28)) for x in np.linspace(14, 114, 7)]
    fire = Image.new("RGBA", im.size, (0, 0, 0, 0))
    fd = ImageDraw.Draw(fire)
    phase = index * math.pi / 2
    for layer, colour, alpha, hs, ws in ((0, EMBER, 190, 1.0, 1.0), (1, FLAME, 215, 0.72, 0.68), (2, GOLD, 235, 0.42, 0.40)):
        for x, tall, ph in tongues:
            flick = 0.78 + 0.22 * math.sin(phase + ph + layer * 0.7)
            height = 44 * tall * flick * hs * SS
            width = 24 * ws * SS * (0.9 + 0.1 * math.cos(phase + ph))
            lean = 0.18 * math.sin(phase * 1.0 + ph * 2)
            flame_tongue(fd, x * SS, base, width, height, lean, colour, alpha)
    glow = fire.filter(ImageFilter.GaussianBlur(4 * SS))
    im = Image.alpha_composite(im, glow)
    im = Image.alpha_composite(im, fire.filter(ImageFilter.GaussianBlur(0.8 * SS)))
    # a bed of embers along the ground, and the arils that fell, still glowing
    bed = Image.new("RGBA", im.size, (0, 0, 0, 0))
    bd = ImageDraw.Draw(bed)
    bd.rounded_rectangle([6 * SS, base - 5 * SS, (w - 6) * SS, base + 2 * SS], radius=4 * SS, fill=(150, 30, 24, 230))
    im = Image.alpha_composite(im, bed.filter(ImageFilter.GaussianBlur(1.5 * SS)))
    rng = np.random.default_rng(77)
    for k, x in enumerate(np.linspace(18, 110, 6)):
        ax = (x + rng.uniform(-5, 5)) * SS
        hot = 0.5 + 0.5 * math.sin(phase + k * 1.3)
        body = tuple(int(a + (b - a) * hot) for a, b in zip(RUBY, (255, 120, 70)))
        draw_kernel(im, ax, base - 3.5 * SS, 11 * SS, 7.5 * SS, body=body, rim=RUBY_DEEP, hot=hot > 0.6)
    return shrink(im, w, h)


def main(argv):
    OUT.mkdir(parents=True, exist_ok=True)
    seed = draw_seed(False)
    hot = draw_seed(True)
    seed.save(OUT / "pome_seed.png", optimize=True)
    hot.save(OUT / "pome_seed_burning.png", optimize=True)
    frames = [draw_patch_frame(i) for i in range(4)]
    sheet = Image.new("RGBA", (128 * 4, 64), (0, 0, 0, 0))
    for i, f in enumerate(frames):
        sheet.paste(f, (i * 128, 0))
    sheet.save(OUT / "pome_fire_patch.png", optimize=True)
    print("wrote", ", ".join(p.name for p in sorted(OUT.glob("*.png"))))
    if "--preview" in argv:
        dest = ROOT / "Docs/_handoff/pomo"
        dest.mkdir(parents=True, exist_ok=True)
        zoom = 3
        bg = (112, 116, 124, 255)
        prev = Image.new("RGBA", (128 * 4 * zoom // 2 + 20, 64 * zoom + 40), bg)
        prev.alpha_composite(seed.resize((128 * zoom // 2 * 1, 64 * zoom // 2 * 1), Image.NEAREST), (10, 10))
        prev.alpha_composite(hot.resize((128 * zoom // 2, 64 * zoom // 2), Image.NEAREST), (20 + 128 * zoom // 2, 10))
        for i, f in enumerate(frames):
            prev.alpha_composite(f.resize((128 * zoom // 2, 64 * zoom // 2), Image.NEAREST),
                                 (10 + i * (128 * zoom // 2 + 0), 30 + 64 * zoom // 2))
        prev.convert("RGB").save(dest / "seed_and_fire_patch_sprites.png", optimize=True)
        print("preview", (dest / "seed_and_fire_patch_sprites.png").relative_to(ROOT))


if __name__ == "__main__":
    main(sys.argv)
