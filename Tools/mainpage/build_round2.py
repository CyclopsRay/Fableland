#!/usr/bin/env python3
"""Round 2 of the main-page concept (2026-11-30): inputs for Tripo and the layer cut.

  --inputs   Docs/Art/MainPage/ref/vk_ref.jpg        the typhoon of bg_rest, the style for the VOID king
             Docs/Art/MainPage/ref/savebook_board.jpg the owner's save-book sketch (left), the main
                                                       page's look (MP-D2, right top) and the five
                                                       fighters' faces (right bottom), no text
  --vk SRC   cuts the VOID king (painted on flat white) into a layer: darkness becomes opacity, the red
             of the eyes and grin stays opaque -> Docs/Art/MainPage/layers/<name>.png (--out NAME)

Needs Pillow and numpy (/opt/homebrew/bin/python3).
"""
import os, sys
from PIL import Image, ImageOps

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
MP = os.path.join(ROOT, "Docs", "Art", "MainPage")
REF = os.path.join(MP, "ref")
ART = os.path.join(ROOT, "Assets", "Sprites", "Protagonists")
FACES = ["Pomegraknight", "Pixolotl", "Sifu Pangda", "Cleopastar", "PumpKing"]


def fit(im, w, h):
    s = min(w / im.width, h / im.height)
    return im.resize((max(1, int(im.width * s)), max(1, int(im.height * s))), Image.LANCZOS)


def clean_sketch(path, box):
    im = Image.open(path).convert("RGB").crop(box)
    lum = ImageOps.grayscale(im)
    lum = lum.point([0 if v < 95 else 255 if v > 175 else int((v - 95) * 255 / 80) for v in range(256)])
    return Image.composite(Image.new("RGB", im.size, (255, 255, 255)), Image.new("RGB", im.size, (22, 34, 110)), lum)


def inputs():
    bg = Image.open(os.path.join(MP, "layers", "bg_rest.jpg")).convert("RGB")
    bg.crop((450, 0, 1350, 620)).save(os.path.join(REF, "vk_ref.jpg"), "JPEG", quality=90)
    W, H = 1792, 1024
    b = Image.new("RGB", (W, H), (242, 240, 236))
    sk = fit(clean_sketch(os.path.join(MP, "owner_sketch_savebook.jpg"), (140, 255, 1430, 1225)), 1090, 1000)
    b.paste(sk, (16, (H - sk.height) // 2))
    d2 = fit(Image.open(os.path.join(MP, "MP-D2.jpg")).convert("RGB"), 640, 400)
    b.paste(d2, (1136, 40))
    x = 1136
    for name in FACES:
        p = os.path.join(ART, name, "UI", "Mugshot_full.png")
        f = Image.open(p).convert("RGBA")
        f = fit(f.crop(f.getbbox()), 120, 150)
        b.paste(f, (x + (124 - f.width) // 2, 560 + (150 - f.height) // 2), f)
        x += 128
    b.save(os.path.join(REF, "savebook_board.jpg"), "JPEG", quality=88)
    print("vk_ref.jpg, savebook_board.jpg")


def cut_vk(src, out):
    """A dark figure painted on white -> RGBA on the same canvas: opacity from darkness, the red parts kept opaque."""
    import numpy as np
    a = np.asarray(Image.open(src).convert("RGB"), np.float32)
    r, g, bl = a[..., 0], a[..., 1], a[..., 2]
    lum = 0.299 * r + 0.587 * g + 0.114 * bl
    alpha = np.clip((250 - lum) / 230, 0, 1)                         # white paper -> clear, black -> opaque
    red = np.clip((r - np.maximum(g, bl) - 40) / 80, 0, 1)            # the glowing eyes / grin
    alpha = np.maximum(alpha, red)
    alpha[alpha < 0.06] = 0                                           # paper that is not quite white
    rgb = np.where(red[..., None] > 0, a, np.zeros_like(a) + 12)      # the body: near-black; the red: as painted
    rgba = np.dstack([rgb, alpha * 255]).astype(np.uint8)
    im = Image.fromarray(rgba, "RGBA")                               # uncropped: rest and smile share a canvas
    im.save(os.path.join(MP, "layers", out), optimize=True)
    from PIL import ImageFilter
    pad = Image.new("RGBA", (im.width + 80, im.height + 80), (12, 12, 12, 0))
    pad.paste(im, (40, 40))
    pad.filter(ImageFilter.GaussianBlur(6)).save(os.path.join(MP, "layers", out.replace(".png", "_blur.png")), optimize=True)
    print(out, im.size, "and", out.replace(".png", "_blur.png"))


def colour_background(boost=1.45, blur=8):
    """The background in colour, what a hovered zone switches to, made without a generation (two Tripo
    edits of bg_rest failed, 2026-11-30): bg_rest's light and shade (Y) with MP-L1's colours (Cb, Cr),
    blurred so that the two paintings' small misalignments do not show, and a little strengthened."""
    from PIL import ImageFilter
    rest = Image.open(os.path.join(MP, "layers", "bg_rest.jpg")).convert("YCbCr")
    l1 = Image.open("/Users/cyclops/fableland/ArtOriginals/MainPage/MP-L1.png").convert("RGB").resize(rest.size, Image.LANCZOS)
    y = rest.split()[0]
    _, cb, cr = l1.convert("YCbCr").split()
    stretch = [max(0, min(255, int(128 + (v - 128) * boost))) for v in range(256)]
    cb = cb.filter(ImageFilter.GaussianBlur(blur)).point(stretch)
    cr = cr.filter(ImageFilter.GaussianBlur(blur)).point(stretch)
    out = Image.merge("YCbCr", (y, cb, cr)).convert("RGB")
    out.save(os.path.join(MP, "layers", "bg_colour.jpg"), "JPEG", quality=90, optimize=True)
    out.save("/Users/cyclops/fableland/ArtOriginals/MainPage/layers/bg_colour.png")
    print("bg_colour.jpg")


# The new-game "thought bubble" (the owner, 2026-11-30): six worlds, each on its culture's paper.
WORLDS = [("VK", "VK-B"), ("SL", "SL-A"), ("BM", "BM-A"),      # top row: Vanilla Kingdom, Starland, Banboo Maze
          ("TF", "TF-B"), ("KH", "KH-C"), ("CC", "CC-B")]      # bottom row: the Forgotten, Kingdom of Horror, Cloud Court


def world_inputs():
    """The six worlds' picked concept art in the same 3 x 2 grid as the pages, and a crop of SB-A's quill."""
    W, H = 1792, 1024
    b = Image.new("RGB", (W, H), (242, 240, 236))
    cw, ch = W // 3, H // 2
    for k, (code, pick) in enumerate(WORLDS):
        im = Image.open("/Users/cyclops/fableland/ArtOriginals/%s.png" % pick).convert("RGB")
        im = ImageOps.fit(im, (520, 390), Image.LANCZOS)                       # 4:3, as the pages
        b.paste(im, ((k % 3) * cw + (cw - 520) // 2, (k // 3) * ch + (ch - 390) // 2))
    b.save(os.path.join(REF, "worlds_board.jpg"), "JPEG", quality=88)
    Image.open(os.path.join(MP, "SB-A-CLEAN.jpg")).convert("RGB").resize((1376, 768)).crop((1130, 0, 1376, 620)).save(
        os.path.join(REF, "quill_ref.jpg"), "JPEG", quality=90)
    print("worlds_board.jpg, quill_ref.jpg")


def despill(rgba):
    """Take the magenta tint out of the half-transparent edge pixels a key leaves behind."""
    import numpy as np
    from PIL import ImageFilter
    a = np.asarray(rgba, np.int16).copy()
    clear = Image.fromarray(((a[..., 3] < 250) * 255).astype(np.uint8), "L")
    edge = np.asarray(clear.filter(ImageFilter.MaxFilter(13))) > 0                 # a 6 px band along every edge
    edge &= (np.minimum(a[..., 0], a[..., 2]) - a[..., 1]) > 30                    # and only where it is pink
    g = a[..., 1]
    for c in (0, 2):
        a[..., c] = np.where(edge, np.minimum(a[..., c], g + 25), a[..., c])
    return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8), "RGBA")


def cut_new_game():
    """WP-SHEET's six pages (one per grid cell) and QUILL, keyed off their magenta into layers."""
    sys.path.insert(0, HERE)
    from build_layers import key_magenta
    L = os.path.join(MP, "layers")
    sheet = Image.open("/Users/cyclops/fableland/ArtOriginals/MainPage/WP-SHEET.png").convert("RGB")
    cw, ch = sheet.width // 3, sheet.height // 2
    for k, (code, _) in enumerate(WORLDS):
        cell = despill(key_magenta(sheet.crop(((k % 3) * cw, (k // 3) * ch, (k % 3 + 1) * cw, (k // 3 + 1) * ch))))
        a = cell.getchannel("A").point(lambda v: 255 if v > 40 else 0)
        cell.crop(a.getbbox()).save(os.path.join(L, "page_%s.png" % code), optimize=True)
    q = despill(key_magenta(Image.open("/Users/cyclops/fableland/ArtOriginals/MainPage/QUILL.png").convert("RGB")))
    q.crop(q.getchannel("A").point(lambda v: 255 if v > 40 else 0).getbbox()).save(os.path.join(L, "quill_cursor.png"), optimize=True)
    print("page_*.png x6, quill_cursor.png")


# each world's name and colour (Scripts/Map/MapData.cs WorldDef; the Cloud Court: its silk's purple, not in the pool yet)
NAMES = {"VK": ("the Vanilla Kingdom", (242, 140, 191)), "SL": ("Starland", (242, 140, 38)),
         "BM": ("the Banboo Maze", (51, 122, 71)), "TF": ("the Forgotten", (26, 168, 158)),
         "KH": ("the Kingdom of Horror", (199, 51, 61)), "CC": ("the Cloud Court", (74, 70, 140))}   # the purple of its silk (the owner), lightened to read


def bubble_demo(picked=None, locked=(), out_name="newgame_bubble_demo.jpg"):
    """The new-game thought bubble over the dimmed book: the opening line and the six world pages;
    with `picked`, that page lifted and its name under the line, in its colour, with a question
    mark; `locked` pages dimmed and sealed."""
    from PIL import ImageDraw, ImageFilter, ImageFont, ImageEnhance
    L = os.path.join(MP, "layers")
    W, H = 1792, 1024
    book = Image.open(os.path.join(MP, "SB-A-CLEAN.jpg")).convert("RGB").resize((W, H), Image.LANCZOS)
    out = ImageEnhance.Brightness(book).enhance(0.42).convert("RGBA")
    shape = Image.new("L", (W, H), 0)
    d = ImageDraw.Draw(shape)
    for cx, cy, rx, ry in [(896, 500, 760, 420), (420, 230, 330, 200), (1370, 230, 330, 200), (896, 140, 420, 150),
                           (330, 720, 300, 220), (1460, 720, 300, 220), (896, 860, 560, 150)]:
        d.ellipse((cx - rx, cy - ry, cx + rx, cy + ry), fill=255)
    for cx, cy, r in [(170, 930, 34), (110, 985, 20)]:                          # the bubble's trail
        d.ellipse((cx - r, cy - r, cx + r, cy + r), fill=255)
    shape = shape.filter(ImageFilter.GaussianBlur(2))
    ring = shape.filter(ImageFilter.MaxFilter(9))
    ink = Image.new("RGBA", (W, H), (60, 54, 72, 0)); ink.putalpha(ring)
    out.alpha_composite(ink)
    paper = Image.new("RGBA", (W, H), (246, 241, 229, 0)); paper.putalpha(shape.point(lambda v: v * 245 // 255))
    out.alpha_composite(paper)
    font = None
    for f in ("/System/Library/Fonts/Supplemental/Georgia Italic.ttf", "/System/Library/Fonts/Supplemental/Times New Roman Italic.ttf"):
        if os.path.exists(f):
            font = ImageFont.truetype(f, 46)
            break
    text = "A long, long time ago, there was a kingdom called……"
    dd = ImageDraw.Draw(out)
    tw = dd.textlength(text, font=font) if font else 600
    dd.text(((W - tw) / 2, 120), text, fill=(52, 44, 60, 255), font=font)
    if picked:
        name, colour = NAMES[picked]
        big = ImageFont.truetype(font.path, 62) if font else None
        label = name[0].upper() + name[1:] + "?"
        lw = dd.textlength(label, font=big) if big else 300
        dd.text(((W - lw) / 2, 178), label, fill=colour + (255,), font=big, stroke_width=1, stroke_fill=(60, 50, 40, 255))
    pw, ph = 420, 315
    xs, ys = [896 - 470, 896, 896 + 470], [420, 760]
    for k, (code, _) in enumerate(WORLDS):
        pg = Image.open(os.path.join(L, "page_%s.png" % code)).convert("RGBA")
        pg.thumbnail((pw, ph), Image.LANCZOS)
        if code == picked:                                                     # the picked page lifts
            pg = pg.resize((round(pg.width * 1.1), round(pg.height * 1.1)), Image.LANCZOS)
        if code in locked:                                                     # a locked page: dimmed, sealed
            a = pg.getchannel("A")
            pg = ImageEnhance.Brightness(ImageEnhance.Color(pg.convert("RGB")).enhance(0.1)).enhance(0.6).convert("RGBA")
            pg.putalpha(a)
            sd = ImageDraw.Draw(pg)
            cx, cy, r = pg.width // 2, pg.height // 2, 46
            sd.ellipse((cx - r, cy - r, cx + r, cy + r), fill=(150, 28, 32, 255), outline=(95, 15, 20, 255), width=5)
            sd.ellipse((cx - r + 14, cy - r + 14, cx + r - 14, cy + r - 14), outline=(205, 80, 80, 255), width=3)
        sh = Image.new("RGBA", (pg.width + 24, pg.height + 24), (0, 0, 0, 0))
        sh.paste(Image.new("RGBA", pg.size, (30, 24, 20, 90)), (12, 16), pg.getchannel("A"))
        sh = sh.filter(ImageFilter.GaussianBlur(7))
        x, y = xs[k % 3] - pg.width // 2, ys[k // 3] - pg.height // 2
        out.alpha_composite(sh, (x - 12, y - 12))
        out.alpha_composite(pg, (x, y))
    q = Image.open(os.path.join(L, "quill_cursor.png")).convert("RGBA")
    q = q.resize((round(q.width * 170 / q.height), 170), Image.LANCZOS)
    k = [c for c, _ in WORLDS].index(picked) if picked else 0
    out.alpha_composite(q, (xs[k % 3] + 150, ys[k // 3] - 60))                # the quill cursor over the page
    out.convert("RGB").save(os.path.join(L, out_name), "JPEG", quality=88)
    print(out_name)


# zone 5's land on the background (a rough outline, for the demo only; the build draws real zone shapes)
ZONE5 = [(760, 450), (1040, 450), (1180, 640), (1420, 1024), (420, 1024), (600, 640)]
EYES_ON_BG = (896, 162)            # where the typhoon's two red eyes sit on bg_rest
VK_HEIGHT = 430                    # the VOID king's height on the background


def red_centroid(im, box=None):
    import numpy as np
    a = np.asarray(im.convert("RGB").crop(box) if box else im.convert("RGB"), np.int32)
    m = (a[..., 0] - np.maximum(a[..., 1], a[..., 2])) > 90
    ys, xs = np.nonzero(m)
    ox, oy = (box[0], box[1]) if box else (0, 0)
    return (xs.mean() + ox, ys.mean() + oy) if len(xs) else None


def demo():
    """The layers put together, two hovers side by side: zone 5 (its land in colour) and zone 6 (the smile)."""
    import json
    from PIL import ImageDraw, ImageFilter
    L = os.path.join(MP, "layers")
    rest = Image.open(os.path.join(L, "bg_rest.jpg")).convert("RGB")
    colour = Image.open(os.path.join(L, "bg_colour.jpg")).convert("RGB")
    lay = json.load(open(os.path.join(L, "layout.json")))

    sharp = Image.open(os.path.join(L, "void_king.png"))                  # rest, smile and blur share its canvas
    eyes = red_centroid(sharp, (0, 0, sharp.width, sharp.height // 3))
    box = sharp.getbbox()
    scale = VK_HEIGHT / (box[3] - box[1])

    def vk_layer(name):
        v = Image.open(os.path.join(L, name))
        pad = 40 if name.endswith("_blur.png") else 0                         # the blurred copies are padded
        g = v.resize((round(v.width * scale), round(v.height * scale)), Image.LANCZOS)
        return g, (round(EYES_ON_BG[0] - (eyes[0] + pad) * scale), round(EYES_ON_BG[1] - (eyes[1] + pad) * scale))

    def frame(zone):
        bg = rest.copy()
        if zone == 5:
            m = Image.new("L", rest.size, 0)
            ImageDraw.Draw(m).polygon(ZONE5, fill=255)
            bg = Image.composite(colour, bg, m.filter(ImageFilter.GaussianBlur(18)))
        out = bg.convert("RGBA")
        g, pos = vk_layer("void_king_smile.png" if zone == 6 else "void_king_blur.png")
        if zone != 6:
            g.putalpha(g.getchannel("A").point(lambda v: v * 55 // 100))    # at rest: half lost in the storm
        out.alpha_composite(g, pos)
        for f in lay["fighters"]:
            im = Image.open(os.path.join(L, f["file"]))
            h = f["height"]
            im = im.resize((max(1, round(im.width * h / im.height)), h), Image.LANCZOS)
            lift = -14 if f["zone"] == zone else 0                               # the hovered one floats up
            out.alpha_composite(im, (round(f["centre"][0] - im.width / 2), round(f["centre"][1] - im.height / 2) + lift))
        return out.convert("RGB")

    a, b = frame(5), frame(6)
    sheet = Image.new("RGB", (a.width, a.height * 2 + 16), (255, 255, 255))
    sheet.paste(a, (0, 0))
    sheet.paste(b, (0, a.height + 16))
    sheet.resize((1200, round(sheet.height * 1200 / sheet.width)), Image.LANCZOS).save(os.path.join(L, "hover_demo.jpg"), "JPEG", quality=86)
    print("hover_demo.jpg")


if __name__ == "__main__":
    if "--inputs" in sys.argv:
        inputs()
    if "--cut-new" in sys.argv:
        cut_new_game()
    if "--bubble" in sys.argv:
        bubble_demo()
    if "--bubble-pick" in sys.argv:
        bubble_demo("SL", ("KH", "CC"), "newgame_bubble_pick_demo.jpg")
    if "--worlds-inputs" in sys.argv:
        world_inputs()
    if "--demo" in sys.argv:
        demo()
    if "--colour" in sys.argv:
        colour_background()
    if "--vk" in sys.argv:
        src = sys.argv[sys.argv.index("--vk") + 1]
        cut_vk(src, sys.argv[sys.argv.index("--out") + 1] if "--out" in sys.argv else "void_king.png")
