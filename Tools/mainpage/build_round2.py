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
    if "--demo" in sys.argv:
        demo()
    if "--colour" in sys.argv:
        colour_background()
    if "--vk" in sys.argv:
        src = sys.argv[sys.argv.index("--vk") + 1]
        cut_vk(src, sys.argv[sys.argv.index("--out") + 1] if "--out" in sys.argv else "void_king.png")
