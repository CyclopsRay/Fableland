#!/usr/bin/env python3
"""The save book's art for the game (Docs/MainPage.gdd §5b), cut from the concept's full-size
originals into Assets/Sprites/UI/SaveBook/, sized for a 1376 x 768 stage (the book's own pixels):

  book_lit.jpg, book_dark.jpg   SB-A-CLEAN and SB-A-DARK (Endless darkness), which line up
  quill_lit.png, quill_dark.png the quill leaning on the post, cut out of each by one mask, so
                                the game can grey it out where it lay while it is in the hand
  quill_cursor.png              the quill redrawn standing, for the cursor (nib at the bottom)
  arrow.png                     SB-A's painted page arrow (it points left; the right one is it
                                mirrored), keyed off the paper
  page_<VK,SL,BM,TF,KH,CC>.png  the six world pages of a new game
  bubble.png                    the new game's thought bubble (the concept's cloud, stage size)
  seal.png                      the red wax seal of a locked world page
  dark_light.png                how Endless darkness relights the book: dark / lit per channel,
                                blurred, halved (0.5 = unchanged) — ink on a page is multiplied
                                by it, so the writing darkens with the paper it is on

Usage:  python3 Tools/mainpage/build_savebook.py          (writes the folder above)
        python3 Tools/mainpage/build_savebook.py --check  (also writes quill_mask_check.png
                                                          and arrow_check.png to $TMPDIR)
"""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))
ORIG = "/Users/cyclops/fableland/ArtOriginals/MainPage"
LAYERS = os.path.join(REPO, "Docs", "Art", "MainPage", "layers")
OUT = os.path.join(REPO, "Assets", "Sprites", "UI", "SaveBook")
W, H = 1376, 768

# The quill on the post, in the book's pixels: a loose outline round the feather; inside it the
# feather is what is light and grey (the post behind it is dark brown, the void darker still).
QUILL_HULL = [(1168, 90), (1170, 120), (1190, 190), (1222, 285), (1262, 372), (1302, 432),
              (1326, 472), (1340, 502), (1362, 507), (1366, 420), (1362, 370), (1342, 280),
              (1306, 182), (1262, 108), (1225, 84)]
QUILL_BOX = (1160, 80, 1376, 520)          # what quill_*.png cover (left, top, right, bottom)

WORLDS = ["VK", "SL", "BM", "TF", "KH", "CC"]


def load(name):
    return Image.open(os.path.join(ORIG, name)).convert("RGB")


def quill_mask(lit):
    a = np.asarray(lit, np.float32) / 255.0
    lum = a @ np.array([0.299, 0.587, 0.114], np.float32)
    mx, mn = a.max(axis=2), a.min(axis=2)
    sat = np.where(mx > 1e-3, (mx - mn) / np.maximum(mx, 1e-3), 0.0)
    hull = Image.new("L", (W, H), 0)
    ImageDraw.Draw(hull).polygon(QUILL_HULL, fill=255)
    inside = np.asarray(hull) > 0
    m = inside & (lum > 0.36) & (sat < 0.42)
    # the dark bands near the tip are grey-blue, darker than the rest of the vane
    ys = np.arange(H)[:, None]
    m |= inside & (ys < 150) & (lum > 0.20) & (sat < 0.30)
    mask = Image.fromarray((m * 255).astype(np.uint8), "L")
    # Close the gaps between the barbs, drop specks, fill the dark markings the vane encloses,
    # then soften the edge by a pixel.
    mask = mask.filter(ImageFilter.MaxFilter(7)).filter(ImageFilter.MinFilter(7))
    mask = mask.filter(ImageFilter.MinFilter(3)).filter(ImageFilter.MaxFilter(3))
    b = np.asarray(mask) > 127
    x0, y0, x1, y1 = QUILL_BOX
    sub = b[y0:y1, x0:x1]
    outside = largest_component(np.pad(~sub, 1, constant_values=True))[1:-1, 1:-1]
    filled = np.zeros_like(b)
    filled[y0:y1, x0:x1] = largest_component(~outside & sub | ~outside)   # the feather alone, no specks of post
    mask = Image.fromarray(((filled & inside) * 255).astype(np.uint8), "L")
    return mask.filter(ImageFilter.GaussianBlur(0.9))


def cut(image, mask, box):
    piece = image.crop(box).convert("RGBA")
    piece.putalpha(mask.crop(box))
    return piece


def largest_component(m):
    """The biggest 4-connected blob of a boolean array (a small flood fill; no scipy here)."""
    h, w = m.shape
    seen = np.zeros_like(m, bool)
    best = []
    for y in range(h):
        for x in range(w):
            if not m[y, x] or seen[y, x]:
                continue
            stack, blob = [(y, x)], []
            seen[y, x] = True
            while stack:
                cy, cx = stack.pop()
                blob.append((cy, cx))
                for ny, nx in ((cy + 1, cx), (cy - 1, cx), (cy, cx + 1), (cy, cx - 1)):
                    if 0 <= ny < h and 0 <= nx < w and m[ny, nx] and not seen[ny, nx]:
                        seen[ny, nx] = True
                        stack.append((ny, nx))
            if len(blob) > len(best):
                best = blob
    out = np.zeros_like(m, bool)
    for y, x in best:
        out[y, x] = True
    return out


def arrow():
    """SB-A's left page arrow, keyed off the paper: rust and dark brown stay, paper and the grey
    leaf drawings go. Scaled to the clean book's size (SB-A is 1792 wide)."""
    sba = load("SB-A.png")
    crop = sba.crop((296, 704, 434, 808))
    a = np.asarray(crop, np.float32)
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    lum = 0.299 * r + 0.587 * g + 0.114 * b
    m = ((r - b) > 38) & (lum < 175) | (lum < 95) & ((r - b) > 8)
    m = largest_component(m)
    mask = Image.fromarray((m * 255).astype(np.uint8), "L")
    mask = mask.filter(ImageFilter.MaxFilter(3)).filter(ImageFilter.MinFilter(3))
    # fill the holes a glint leaves inside the body: anything the outside cannot reach
    inv = largest_component(np.pad(np.asarray(mask) == 0, 1, constant_values=True))[1:-1, 1:-1]
    mask = Image.fromarray(((~inv) * 255).astype(np.uint8), "L").filter(ImageFilter.GaussianBlur(0.7))
    piece = crop.convert("RGBA")
    piece.putalpha(mask)
    piece = piece.crop(mask.point(lambda v: 255 if v > 20 else 0).getbbox())
    scale = W / 1792.0
    return piece.resize((round(piece.width * scale), round(piece.height * scale)), Image.LANCZOS)


def bubble():
    """The concept's thought bubble (Tools/mainpage/build_round2.py bubble_demo), at stage size:
    a cream cloud with a thin ink rim and its trail of two small puffs at the bottom left."""
    k = W / 1792.0
    shape = Image.new("L", (W, H), 0)
    d = ImageDraw.Draw(shape)
    for cx, cy, rx, ry in [(896, 500, 760, 420), (420, 230, 330, 200), (1370, 230, 330, 200), (896, 140, 420, 150),
                           (330, 720, 300, 220), (1460, 720, 300, 220), (896, 860, 560, 150)]:
        d.ellipse(((cx - rx) * k, (cy - ry) * k, (cx + rx) * k, (cy + ry) * k), fill=255)
    for cx, cy, r in [(170, 930, 34), (110, 985, 20)]:
        d.ellipse(((cx - r) * k, (cy - r) * k, (cx + r) * k, (cy + r) * k), fill=255)
    shape = shape.filter(ImageFilter.GaussianBlur(1.6))
    ring = shape.filter(ImageFilter.MaxFilter(7))
    out = Image.new("RGBA", (W, H), (60, 54, 72, 0))
    out.putalpha(ring)
    paper = Image.new("RGBA", (W, H), (246, 241, 229, 0))
    paper.putalpha(shape.point(lambda v: v * 246 // 255))
    out.alpha_composite(paper)
    return out


def seal(size=112):
    s = 4
    big = Image.new("RGBA", (size * s, size * s), (0, 0, 0, 0))
    d = ImageDraw.Draw(big)
    c, r = size * s / 2, size * s / 2 - 3 * s
    # a wax blob: a slightly uneven rim, a darker ring, a pressed centre
    pts = []
    for i in range(48):
        t = i / 48 * 2 * np.pi
        rr = r * (1.0 + 0.035 * np.sin(5 * t + 0.7) + 0.02 * np.sin(11 * t))
        pts.append((c + rr * np.cos(t), c + rr * np.sin(t)))
    d.polygon(pts, fill=(150, 28, 32, 255), outline=(92, 14, 18, 255))
    d.ellipse((c - r * 0.70, c - r * 0.70, c + r * 0.70, c + r * 0.70), outline=(98, 16, 22, 255), width=5 * s)
    d.ellipse((c - r * 0.62, c - r * 0.62, c + r * 0.62, c + r * 0.62), fill=(168, 36, 40, 255))
    d.ellipse((c - r * 0.55, c - r * 0.55, c + r * 0.55, c + r * 0.55), outline=(205, 82, 82, 255), width=3 * s)
    d.arc((c - r * 0.86, c - r * 0.86, c + r * 0.86, c + r * 0.86), 200, 290, fill=(214, 110, 104, 200), width=3 * s)
    return big.resize((size, size), Image.LANCZOS)


def dark_light(lit, dark):
    """dark / lit per channel, smoothed so it carries the light and not the brush strokes."""
    small = (W // 8, H // 8)
    l = np.asarray(lit.resize(small, Image.BOX).filter(ImageFilter.GaussianBlur(2.5)), np.float32) + 6.0
    d = np.asarray(dark.resize(small, Image.BOX).filter(ImageFilter.GaussianBlur(2.5)), np.float32) + 6.0
    ratio = np.clip(d / l, 0.0, 1.99)
    return Image.fromarray(np.round(ratio * 127.5).astype(np.uint8), "RGB")


def main():
    os.makedirs(OUT, exist_ok=True)
    lit = load("SB-A-CLEAN.png")
    dark = load("SB-A-DARK.png")
    assert lit.size == (W, H) and dark.size == (W, H), (lit.size, dark.size)
    lit.save(os.path.join(OUT, "book_lit.jpg"), "JPEG", quality=92)
    dark.save(os.path.join(OUT, "book_dark.jpg"), "JPEG", quality=92)

    mask = quill_mask(lit)
    cut(lit, mask, QUILL_BOX).save(os.path.join(OUT, "quill_lit.png"), optimize=True)
    cut(dark, mask, QUILL_BOX).save(os.path.join(OUT, "quill_dark.png"), optimize=True)

    q = Image.open(os.path.join(LAYERS, "quill_cursor.png")).convert("RGBA")
    q.resize((round(q.width * 340 / q.height), 340), Image.LANCZOS).save(os.path.join(OUT, "quill_cursor.png"), optimize=True)

    for code in WORLDS:
        p = Image.open(os.path.join(LAYERS, "page_%s.png" % code)).convert("RGBA")
        p.thumbnail((440, 340), Image.LANCZOS)
        p.save(os.path.join(OUT, "page_%s.png" % code), optimize=True)

    arrow().save(os.path.join(OUT, "arrow.png"), optimize=True)
    bubble().save(os.path.join(OUT, "bubble.png"), optimize=True)
    seal().save(os.path.join(OUT, "seal.png"), optimize=True)
    dark_light(lit, dark).save(os.path.join(OUT, "dark_light.png"), optimize=True)

    if "--check" in sys.argv:
        tmp = os.environ.get("TMPDIR", "/tmp")
        over = lit.convert("RGBA")
        red = Image.new("RGBA", (W, H), (255, 0, 0, 0))
        red.putalpha(mask.point(lambda v: v * 150 // 255))
        over.alpha_composite(red)
        over.crop(QUILL_BOX).resize(((QUILL_BOX[2] - QUILL_BOX[0]) * 2, (QUILL_BOX[3] - QUILL_BOX[1]) * 2)).save(
            os.path.join(tmp, "quill_mask_check.png"))
        a = arrow()
        bg = Image.new("RGBA", (a.width * 4, a.height * 4), (235, 225, 205, 255))
        bg.alpha_composite(a.resize((a.width * 4, a.height * 4)))
        bg.save(os.path.join(tmp, "arrow_check.png"))
        print("checks in", tmp)
    print("wrote", OUT)


if __name__ == "__main__":
    main()
