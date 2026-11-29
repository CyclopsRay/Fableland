#!/usr/bin/env python3
"""Build the input pictures (reference boards) for the main-page concept art in Tripo Studio.

Tripo's image generator takes one input picture per job, so everything the model should see —
the owner's layout sketch, the five protagonists as drawn, a swatch of each realm's picked art
style — goes onto one board. Two boards, no text on either:

  Docs/Art/MainPage/ref/board_sheet.jpg    the sketch (left) + each protagonist over a swatch of
                                           its realm, arranged as the zones are (right)
  Docs/Art/MainPage/ref/board_collage.jpg  a rough collage laid out like the page itself: the
                                           sketch's dividing lines, the protagonists at their
                                           zones in full colour, their realms below them pale,
                                           a hooded shadow with red eyes on a vortex in the centre

Zones (the concept session's reading of the sketch, to be confirmed by the owner):
  1 top-left Pixolotl / TF-B   2 top-right PumpKing / KH-C   3 left Cleopastar / SL-A
  4 right Sifu Pangda / BM-A   5 bottom Pomegraknight / VK (VKC-VK-TOWN-A)   6 centre the VOID king

Usage: build_boards.py [--originals /Users/cyclops/fableland/ArtOriginals]
Needs Pillow (/opt/homebrew/bin/python3 on the dev Mac).
"""
import math, os, sys
from PIL import Image, ImageDraw, ImageEnhance, ImageFilter, ImageOps

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
ART = os.path.join(ROOT, "Assets", "Sprites", "Protagonists")
OUT = os.path.join(ROOT, "Docs", "Art", "MainPage", "ref")
SKETCH = os.path.join(ROOT, "Docs", "Art", "MainPage", "owner_sketch.jpg")
ORIG = sys.argv[sys.argv.index("--originals") + 1] if "--originals" in sys.argv else "/Users/cyclops/fableland/ArtOriginals"

FIGURES = {
    "Pixolotl": "Pixolotl/Pixolotl_InGame.png",
    "Cleopastar": "Cleopastar/Cleo_standardImage/highres.png",
    "Sifu Pangda": "Sifu Pangda/unknown.png",
    "Pomegraknight": "Pomegraknight/InGameStandard/ChatGPT_Image_Apr_20_2026_06_41_00_AM-removebg-preview-removebg-preview.png",
}
REALMS = {"Pixolotl": "TF-B.png", "PumpKing": "KH-C.png", "Cleopastar": "SL-A.png",
          "Sifu Pangda": "BM-A.png", "Pomegraknight": "VKC-VK-TOWN-A.png"}
PAPER = (242, 240, 236)


def cut(path):
    im = Image.open(path).convert("RGBA")
    return im.crop(im.getbbox())


def pumpking():
    """His card is a head only: put the head on his tailcoat body for a full figure."""
    head = cut(os.path.join(ART, "PumpKing/Pump_head/ChatGPT_Image_Apr_24_2026_01_39_23_AM.png"))
    body = cut(os.path.join(ART, "PumpKing/Pump_body/Pump_body_standard_new.png"))
    hw = int(body.width * 0.8)
    head = head.resize((hw, int(head.height * hw / head.width)), Image.LANCZOS)
    overlap = int(head.height * 0.12)
    im = Image.new("RGBA", (body.width, head.height - overlap + body.height), (0, 0, 0, 0))
    im.alpha_composite(body, (0, head.height - overlap))
    im.alpha_composite(head, ((body.width - hw) // 2, 0))
    return im


def figures():
    f = {name: cut(os.path.join(ART, p)) for name, p in FIGURES.items()}
    f["PumpKing"] = pumpking()
    return f


def fit(im, w, h):
    s = min(w / im.width, h / im.height)
    return im.resize((max(1, int(im.width * s)), max(1, int(im.height * s))), Image.LANCZOS)


def clean_sketch():
    """The photo of the sketch, cropped to its frame, paper to white, ink kept dark blue."""
    im = Image.open(SKETCH).convert("RGB").crop((300, 315, 1475, 1180))
    lum = ImageOps.grayscale(im)
    lut = [0 if v < 95 else 255 if v > 175 else int((v - 95) * 255 / 80) for v in range(256)]
    lum = lum.point(lut)
    ink = Image.new("RGB", im.size, (22, 34, 110))
    return Image.composite(Image.new("RGB", im.size, (255, 255, 255)), ink, lum)


def pale(im, sat=0.22, white=0.45):
    im = ImageEnhance.Color(im.convert("RGB")).enhance(sat)
    return Image.blend(im, Image.new("RGB", im.size, (236, 234, 230)), white)


def feather(size, blur):
    m = Image.new("L", size, 0)
    ImageDraw.Draw(m).ellipse((blur, blur, size[0] - blur, size[1] - blur), fill=255)
    return m.filter(ImageFilter.GaussianBlur(blur / 2))


def board_sheet(figs):
    W, H = 2048, 1152
    b = Image.new("RGB", (W, H), PAPER)
    sk = fit(clean_sketch(), 940, 1100)
    b.paste(sk, (28, (H - sk.height) // 2))
    # the pairs, placed as their zones are: 1 | 2 / 3 | 4 / 5
    x0, cw, ch = 1000, 520, 376
    cells = {"Pixolotl": (0, 0), "PumpKing": (1, 0), "Cleopastar": (0, 1), "Sifu Pangda": (1, 1),
             "Pomegraknight": (0.5, 2)}
    for name, (cx, cy) in cells.items():
        x, y = int(x0 + cx * cw), int(cy * ch)
        sw = fit(Image.open(os.path.join(ORIG, REALMS[name])).convert("RGB"), 300, 172)
        b.paste(sw, (x + cw - sw.width - 14, y + ch - sw.height - 16))
        fg = fit(figs[name], 220, ch - 24)
        b.paste(fg, (x + 14 + (220 - fg.width) // 2, y + 12 + (ch - 24 - fg.height)), fg)
    return b


def void_king(d, cx, top, bottom):
    """A tall hooded coat, black, faceless, two red eyes; a dark vortex under it."""
    w = (bottom - top) * 0.62
    hood = [(cx, top), (cx + w * 0.16, top + 40), (cx + w * 0.2, top + 120), (cx + w * 0.36, top + 170),
            (cx + w * 0.5, bottom - 20), (cx + w * 0.3, bottom), (cx + w * 0.12, bottom - 25), (cx, bottom - 5),
            (cx - w * 0.12, bottom - 25), (cx - w * 0.3, bottom), (cx - w * 0.5, bottom - 20),
            (cx - w * 0.36, top + 170), (cx - w * 0.2, top + 120), (cx - w * 0.16, top + 40)]
    d.polygon(hood, fill=(14, 12, 16))
    for ex in (-17, 17):
        d.ellipse((cx + ex - 9, top + 78, cx + ex + 9, top + 90), fill=(230, 24, 30))


def vortex(d, cx, cy, rx, ry):
    for i in range(9, 0, -1):
        k = i / 9
        g = int(30 + 120 * (1 - k))
        d.ellipse((cx - rx * k, cy - ry * k, cx + rx * k, cy + ry * k), outline=(g, g, g + 6), width=6)
    for a in range(0, 360, 30):
        pts = []
        for t in range(0, 40):
            r = 1 - t / 40
            ang = math.radians(a + t * 9)
            pts.append((cx + rx * r * math.cos(ang), cy + ry * r * math.sin(ang)))
        d.line(pts, fill=(20, 20, 24), width=4)


def board_collage(figs):
    W, H = 1920, 1080
    b = Image.new("RGB", (W, H), (233, 231, 227))
    # the realms, pale and small, at the foot of each zone (the bottom-left corner left empty)
    realms = {"Pixolotl": (40, 250, 620, 400), "PumpKing": (1320, 250, 1900, 410),
              "Cleopastar": (0, 640, 430, 900), "Sifu Pangda": (1480, 700, 1920, 980),
              "Pomegraknight": (560, 820, 1380, 1080)}
    for name, (x1, y1, x2, y2) in realms.items():
        sw = Image.open(os.path.join(ORIG, REALMS[name])).convert("RGB")
        sw = ImageOps.fit(sw, (x2 - x1, y2 - y1), Image.LANCZOS).filter(ImageFilter.GaussianBlur(1.2))
        b.paste(pale(sw), (x1, y1), feather(sw.size, 40))
    d = ImageDraw.Draw(b)
    # the sketch's dividing lines
    lines = [((690, 440), (560, 0)), ((1230, 440), (1300, 0)), ((690, 450), (0, 420)),
             ((1230, 450), (1920, 440)), ((760, 500), (250, 1080)), ((1160, 500), (1560, 1080))]
    for p, q in lines:
        d.line((p, q), fill=(150, 146, 140), width=5)
    # a dark haze creeping into every realm from the centre
    haze = Image.new("L", (W, H), 0)
    hd = ImageDraw.Draw(haze)
    hd.ellipse((560, 260, 1360, 640), fill=150)
    haze = haze.filter(ImageFilter.GaussianBlur(90))
    b = Image.composite(Image.new("RGB", (W, H), (40, 38, 44)), b, haze)
    d = ImageDraw.Draw(b)
    vortex(d, 960, 450, 250, 70)
    void_king(d, 960, 70, 430)
    # the protagonists, in full colour, large, in the sky of their zones
    spots = {"Pixolotl": (330, 30, 300), "PumpKing": (1600, 25, 300), "Cleopastar": (250, 380, 330),
             "Sifu Pangda": (1690, 400, 330), "Pomegraknight": (960, 560, 360)}
    for name, (cx, top, h) in spots.items():
        fg = fit(figs[name], h * 0.9, h)
        b.paste(fg, (int(cx - fg.width / 2), top), fg)
    return b


# The six zones as drawn in MP-A (on its 1600 x 914 preview), the hover areas of the review page's
# try-it view (the same numbers are in Docs/Art/MainPage/review.html).
ZONES = {
    1: [(0, 0), (600, 0), (650, 200), (620, 360), (300, 300), (0, 255)],
    2: [(1000, 0), (1600, 0), (1600, 250), (1300, 330), (960, 380), (940, 200)],
    3: [(0, 255), (300, 300), (620, 360), (640, 470), (430, 690), (300, 914), (0, 914)],
    4: [(960, 380), (1300, 330), (1600, 250), (1600, 780), (1250, 620), (900, 480)],
    5: [(640, 470), (760, 520), (900, 480), (1250, 620), (1600, 780), (1600, 914), (300, 914), (430, 690)],
    6: [(600, 0), (1000, 0), (940, 200), (960, 380), (900, 480), (760, 520), (640, 470), (620, 360), (650, 200)],
}


def zones_diagram():
    """MP-A with the zone outlines and numbers: Docs/Art/MainPage/zones.jpg."""
    src = os.path.join(ROOT, "Docs", "Art", "MainPage", "MP-A.jpg")
    im = Image.open(src).convert("RGB")
    over = Image.new("RGBA", im.size, (0, 0, 0, 0))
    d = ImageDraw.Draw(over)
    for n, pts in ZONES.items():
        d.line(pts + [pts[0]], fill=(255, 255, 255, 235), width=7)
        d.line(pts + [pts[0]], fill=(20, 20, 30, 255), width=3)
        cx = sum(p[0] for p in pts) / len(pts)
        cy = sum(p[1] for p in pts) / len(pts)
        d.ellipse((cx - 34, cy - 34, cx + 34, cy + 34), fill=(20, 20, 30, 225), outline=(255, 255, 255, 255), width=4)
        digit(d, n, cx, cy)
    im = Image.alpha_composite(im.convert("RGBA"), over).convert("RGB")
    path = os.path.join(ROOT, "Docs", "Art", "MainPage", "zones.jpg")
    im.save(path, "JPEG", quality=86, optimize=True)
    print("wrote", os.path.relpath(path, ROOT), im.size)


def digit(d, n, cx, cy):
    """A digit 1-6 drawn with strokes (no font file needed)."""
    s = 16
    segs = {  # seven-segment style: a top, b upper right, c lower right, d bottom, e lower left, f upper left, g middle
        1: "bc", 2: "abged", 3: "abgcd", 4: "fgbc", 5: "afgcd", 6: "afgedc"}[n]
    pts = {"a": ((-1, -2), (1, -2)), "b": ((1, -2), (1, 0)), "c": ((1, 0), (1, 2)), "d": ((-1, 2), (1, 2)),
           "e": ((-1, 0), (-1, 2)), "f": ((-1, -2), (-1, 0)), "g": ((-1, 0), (1, 0))}
    for k in segs:
        (x1, y1), (x2, y2) = pts[k]
        d.line(((cx + x1 * s * 0.6, cy + y1 * s * 0.6), (cx + x2 * s * 0.6, cy + y2 * s * 0.6)), fill=(255, 255, 255, 255), width=6)


def main():
    if "--zones" in sys.argv:
        zones_diagram()
        return
    os.makedirs(OUT, exist_ok=True)
    figs = figures()
    for name, img in (("board_sheet.jpg", board_sheet(figs)), ("board_collage.jpg", board_collage(figs))):
        path = os.path.join(OUT, name)
        img.save(path, "JPEG", quality=88, optimize=True)
        print("wrote", os.path.relpath(path, ROOT), img.size, os.path.getsize(path) // 1024, "KB")


if __name__ == "__main__":
    main()
