#!/usr/bin/env python3
"""Round 1b of the main-page concept (the owner, 2026-11-29): a bird's-eye view over the whole
continent, painted in layers.

  --layout     Docs/Art/MainPage/ref/layout_continent.jpg — the input for the continent layer:
               a top-down map (five lands cut apart by chasms of void spreading from a central
               abyss) tilted into a steep perspective, the near lands at the bottom, the far ones
               shrinking toward a horizon near the top. Colour-coded, no text.
  --fighters   Docs/Art/MainPage/ref/fighters_ref.jpg — the five protagonists' designs in a row,
               the input for the sheet of new poses.
  --composite BG SHEET
               keys the sheet's flat magenta out, cuts the five figures and places them on the
               continent layer at their perspective sizes (near three large, far two small):
               Docs/Art/MainPage/ref/composite.jpg, the input for the unifying watercolour pass.

Map angles (degrees clockwise from "far"): TF 270-345, the void gulf 345-15, KH 15-90,
BM 90-160, VK 160-200, SL 200-270 — the owner's sketch read as a map seen from the south.
"""
import math, os, random, sys
from PIL import Image, ImageDraw, ImageFilter

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from build_boards import ROOT, figures, fit  # noqa: E402

REF = os.path.join(ROOT, "Docs", "Art", "MainPage", "ref")
W, H = 1792, 1024                 # Tripo's 16:9 output
M = 2048                          # the top-down map's side; the continent is the inscribed circle
LANDS = [  # (code, from deg, to deg, pale tint)
    ("TF", 270, 345, (150, 178, 160)), ("KH", 15, 90, (160, 154, 178)), ("BM", 90, 160, (200, 203, 196)),
    ("VK", 160, 200, (196, 196, 158)), ("SL", 200, 270, (222, 205, 168))]
CHASMS = [270, 90, 160, 200]      # cracks between lands; the gulf 345-15 is void to the rim
VOID = (12, 10, 18)


def polar(deg, r, c=M / 2):
    a = math.radians(deg)
    return (c + r * math.sin(a), c - r * math.cos(a))


def top_down():
    """The map seen from straight above: sea, five lands, chasms, the abyss, stars."""
    im = Image.new("RGB", (M, M), (176, 196, 204))                     # pale sea all round
    d = ImageDraw.Draw(im)
    R = M * 0.47
    for code, a0, a1, tint in LANDS:
        pts = [polar(0, 0)] + [polar(a0 + (a1 - a0) * k / 40, R * (0.96 + 0.04 * math.sin(k * 1.7))) for k in range(41)]
        d.polygon(pts, fill=tint)
    # the gulf at the far side: void out to the rim
    d.polygon([polar(0, 0)] + [polar(345 + 30 * k / 20, R * 1.02) for k in range(21)], fill=VOID)
    # the chasms: widest at the abyss, tapering to the rim
    for a in CHASMS:
        side = [polar(a - 11 * (1 - k / 30) ** 1.3, R * 0.12 + (R * 0.9) * k / 30) for k in range(31)]
        back = [polar(a + 11 * (1 - k / 30) ** 1.3, R * 0.12 + (R * 0.9) * k / 30) for k in range(31)][::-1]
        d.polygon(side + back, fill=VOID)
    # the abyss in the middle
    r0 = R * 0.17
    d.ellipse((M / 2 - r0, M / 2 - r0, M / 2 + r0, M / 2 + r0), fill=VOID)
    # VK's coastline: beyond a wavy coast the near side is sea; a road from the coast to the abyss
    coast = [polar(140 + 80 * k / 60, R * (0.56 + 0.05 * math.sin(k * 0.9) + 0.03 * math.sin(k * 2.3))) for k in range(61)]
    d.polygon(coast + [polar(220, R * 1.3), polar(140, R * 1.3)], fill=(176, 196, 204))
    d.line([polar(180, R * 0.55), polar(180, R * 0.22)], fill=(222, 214, 190), width=8)
    # stars in the void only
    rnd = random.Random(6)
    px = im.load()
    for _ in range(2600):
        x, y = rnd.randrange(M), rnd.randrange(M)
        if px[x, y] == VOID:
            s = rnd.choice((1, 1, 1, 2, 3))
            d.ellipse((x - s, y - s, x + s, y + s), fill=(235, 235, 250))
    return im


def homography(src, dst):
    """Coefficients for Image.transform(PERSPECTIVE): output point -> input point (8 unknowns)."""
    A, b = [], []
    for (x, y), (u, v) in zip(dst, src):
        A.append([x, y, 1, 0, 0, 0, -u * x, -u * y]); b.append(u)
        A.append([0, 0, 0, x, y, 1, -v * x, -v * y]); b.append(v)
    n = 8
    for i in range(n):                                   # Gauss-Jordan
        p = max(range(i, n), key=lambda r: abs(A[r][i]))
        A[i], A[p], b[i], b[p] = A[p], A[i], b[p], b[i]
        for r in range(n):
            if r != i:
                f = A[r][i] / A[i][i]
                A[r] = [A[r][k] - f * A[i][k] for k in range(n)]
                b[r] -= f * b[i]
    return [b[i] / A[i][i] for i in range(n)]


def layout():
    """The top-down map tilted into a steep bird's-eye view, a sky above the horizon."""
    horizon, far_half, near_half, near_y = 96, 760, 3500, 2050
    dst = [(W / 2 - far_half, horizon), (W / 2 + far_half, horizon),
           (W / 2 + near_half, near_y), (W / 2 - near_half, near_y)]
    src = [(0, 0), (M, 0), (M, M), (0, M)]
    plane = top_down().transform((W, H), Image.PERSPECTIVE, homography(src, dst), Image.BICUBIC,
                                 fillcolor=(226, 228, 232))
    # haze toward the horizon
    haze = Image.new("L", (W, H), 0)
    hd = ImageDraw.Draw(haze)
    for y in range(H):
        hd.line([(0, y), (W, y)], fill=int(max(0, 190 - (y - horizon) * 0.55)) if y >= horizon else 255)
    out = Image.composite(Image.new("RGB", (W, H), (226, 228, 232)), plane, haze)
    # the tornado rising from the abyss, and a dark figure on it (a placeholder for the VOID king)
    cx = W / 2
    cy = horizon + (near_y - horizon) * (far_half / (far_half + near_half))   # where the map's centre lands
    d = ImageDraw.Draw(out)
    for k in range(14):
        t = k / 13
        w = 150 - 105 * t
        y = cy - 20 - t * 170
        d.ellipse((cx - w, y - 14, cx + w, y + 14), outline=(20, 18, 26), width=5)
    top = cy - 200
    d.polygon([(cx, top - 150), (cx + 22, top - 120), (cx + 40, top - 60), (cx + 55, top), (cx - 55, top),
               (cx - 40, top - 60), (cx - 22, top - 120)], fill=(14, 12, 18))
    for ex in (-8, 8):
        d.ellipse((cx + ex - 4, top - 128, cx + ex + 4, top - 122), fill=(225, 30, 36))
    return out, (cx, cy)


def fighters_board():
    figs = figures()
    b = Image.new("RGB", (W, H), (232, 231, 235))
    order = ["Pixolotl", "PumpKing", "Cleopastar", "Sifu Pangda", "Pomegraknight"]
    cw = W // 5
    for i, name in enumerate(order):
        f = fit(figs[name], cw - 30, H - 120)
        b.paste(f, (i * cw + (cw - f.width) // 2, (H - f.height) // 2), f)
    return b


def key_magenta(sheet):
    """Sheet on flat #FF00FF -> RGBA; soft edge where the paint meets the magenta."""
    sheet = sheet.convert("RGB")
    px = sheet.load()
    a = Image.new("L", sheet.size, 255)
    ap = a.load()
    for y in range(sheet.height):
        for x in range(sheet.width):
            r, g, b_ = px[x, y]
            mag = min(r, b_) - g                                     # how magenta it is
            if mag > 150:
                ap[x, y] = 0
            elif mag > 90:
                ap[x, y] = int(255 * (150 - mag) / 60)
    out = sheet.convert("RGBA")
    out.putalpha(a)
    return out


def _components(img):
    """4-connected components of a mode-L image's non-zero pixels, as lists of points."""
    px, w, h = img.load(), img.width, img.height
    seen, comps = set(), []
    for y in range(h):
        for x in range(w):
            if px[x, y] and (x, y) not in seen:
                stack, pts = [(x, y)], []
                seen.add((x, y))
                while stack:
                    cx, cy = stack.pop()
                    pts.append((cx, cy))
                    for nx, ny in ((cx + 1, cy), (cx - 1, cy), (cx, cy + 1), (cx, cy - 1)):
                        if 0 <= nx < w and 0 <= ny < h and px[nx, ny] and (nx, ny) not in seen:
                            seen.add((nx, ny)); stack.append((nx, ny))
                comps.append(pts)
    return comps


def figures_from_sheet(sheet, n=5, min_pts=500):
    """The n figures of a sheet, left to right, each masked to its own pixels. Figures that
    touch are split: the mask is shrunk until n large parts separate, then each part grows
    back over the original mask (a breadth-first flood from all parts at once)."""
    rgba = key_magenta(sheet)
    alpha = rgba.getchannel("A").point(lambda v: 255 if v > 40 else 0)
    small = alpha.resize((alpha.width // 4, alpha.height // 4))
    seeds, probe = [], small
    for _ in range(12):
        big = [c for c in _components(probe) if len(c) >= (min_pts if probe is small else min_pts // 3)]
        if len(big) >= n:
            seeds = sorted(big, key=len, reverse=True)[:n]
            break
        probe = probe.filter(ImageFilter.MinFilter(3))
    if not seeds:
        raise SystemExit("could not find %d figures in the sheet" % n)
    sp, w, h = small.load(), small.width, small.height
    label = {}
    frontier = []
    for i, comp in enumerate(seeds):
        for pt in comp:
            label[pt] = i
            frontier.append(pt)
    while frontier:                                       # grow every part at the same pace
        nxt = []
        for x, y in frontier:
            for nx, ny in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
                if 0 <= nx < w and 0 <= ny < h and sp[nx, ny] and (nx, ny) not in label:
                    label[(nx, ny)] = label[(x, y)]
                    nxt.append((nx, ny))
        frontier = nxt
    out = []
    for i in range(len(seeds)):
        pts = [pt for pt, l in label.items() if l == i]
        m = Image.new("L", small.size, 0)
        mp = m.load()
        for x, y in pts:
            mp[x, y] = 255
        xs, ys = [p[0] for p in pts], [p[1] for p in pts]
        box = (min(xs) * 4, min(ys) * 4, (max(xs) + 1) * 4, (max(ys) + 1) * 4)
        m = m.resize(rgba.size, Image.NEAREST).filter(ImageFilter.MaxFilter(9))
        fig = rgba.copy()
        fig.putalpha(Image.composite(rgba.getchannel("A"), Image.new("L", rgba.size, 0), m))
        out.append((box[0], fig.crop(box)))
    return [f for _, f in sorted(out, key=lambda t: t[0])]


def composite(bg_path, sheet_path, spots):
    bg = Image.open(bg_path).convert("RGB").resize((W, H), Image.LANCZOS)
    figs = figures_from_sheet(Image.open(sheet_path))
    out = bg.convert("RGBA")
    for f, (cx, cy, h) in zip(figs, spots):
        g = f.resize((max(1, int(f.width * h / f.height)), h), Image.LANCZOS)
        out.alpha_composite(g, (int(cx - g.width / 2), int(cy - g.height / 2)))
    return out.convert("RGB")


ORIG = "/Users/cyclops/fableland/ArtOriginals/MainPage"
LAYERS = os.path.join(ROOT, "Docs", "Art", "MainPage", "layers")
# The owner's picks (2026-11-29): Pomegraknight from the first sheet (MP-L2; the corrected one's feet
# look odd), the other four from the corrected sheet (MP-L2F). Place = (centre x, centre y, height)
# on the 1792 x 1024 background; Cleopastar and Sifu Pangda a little smaller, as the owner asked.
FIGHTERS = [  # (name, zone, sheet, index in the sheet left to right, centre x, centre y, height)
    ("Pixolotl", 1, "MP-L2F", 0, 520, 205, 200),
    ("PumpKing", 2, "MP-L2F", 1, 1220, 200, 204),
    ("Cleopastar", 3, "MP-L2F", 2, 360, 520, 480),
    ("SifuPangda", 4, "MP-L2F", 3, 1490, 540, 395),
    ("Pomegraknight", 5, "MP-L2", 4, 880, 760, 512),
]
D2_SPOTS = [(520, 205, 200), (1220, 200, 204), (360, 520, 480), (1490, 540, 395), (880, 760, 512)]  # composite2


def split_layers(orig=ORIG):
    """The page as separate layers (the owner: the realm changes on hover, the fighter only floats):
    the background without fighters and one cut-out per fighter, plus layout.json and a preview."""
    import json
    import numpy as np
    from PIL import ImageChops
    os.makedirs(LAYERS, exist_ok=True)
    os.makedirs(os.path.join(orig, "layers"), exist_ok=True)
    sheets = {k: figures_from_sheet(Image.open(os.path.join(orig, k + ".png"))) for k in ("MP-L2", "MP-L2F")}
    layout = {"note": "Main page layers (concept, 2026-11-29). Positions and heights are in background pixels.",
              "background": {"rest": "bg_rest.jpg", "size": [W, H],
                             "made": "MP-D2 with the five fighters painted out: their areas filled from MP-L1, greyed and tone-matched (hidden behind the fighters)"},
              "fighters": []}
    for name, zone, sheet, idx, cx, cy, h in FIGHTERS:
        f = sheets[sheet][idx]
        f.save(os.path.join(LAYERS, "fighter_%s.png" % name), optimize=True)
        layout["fighters"].append({"name": name, "zone": zone, "file": "fighter_%s.png" % name, "from": sheet,
                                   "centre": [cx, cy], "height": h, "size": list(f.size)})
    # where MP-D2 has figures: the corrected figures as composite2 placed them, grown to cover the repaint's drift
    mask = Image.new("L", (W, H), 0)
    for f, (cx, cy, h) in zip(sheets["MP-L2F"], D2_SPOTS):
        g = f.resize((max(1, int(f.width * h / f.height)), h), Image.LANCZOS)
        tmp = Image.new("L", (W, H), 0)
        tmp.paste(g.getchannel("A"), (int(cx - g.width / 2), int(cy - g.height / 2)))
        mask = ImageChops.lighter(mask, tmp)
    small = mask.resize((W // 4, H // 4)).point(lambda v: 255 if v > 20 else 0)
    inner = small.filter(ImageFilter.MaxFilter(11))
    outer = inner.filter(ImageFilter.MaxFilter(9))
    m = np.asarray(inner.resize((W, H), Image.BILINEAR).filter(ImageFilter.GaussianBlur(10)), np.float32)[..., None] / 255
    ring = np.asarray(ImageChops.subtract(outer, inner).resize((W, H)), np.uint8) > 127
    a = np.asarray(Image.open(os.path.join(orig, "MP-D2.png")).convert("RGB"), np.float32)
    b = np.asarray(Image.open(os.path.join(orig, "MP-L1.png")).convert("RGB").resize((W, H)), np.float32)
    lum = lambda x: x @ np.array([0.299, 0.587, 0.114], np.float32)
    b = lum(b)[..., None] + (b - lum(b)[..., None]) * 0.35                       # MP-L1, greyed
    sa, sb = lum(a)[ring].std(), lum(b)[ring].std()
    b = (b - b[ring].mean(0)) * (sa / max(sb, 1e-3)) + a[ring].mean(0)            # tone-matched on the ring
    out = np.clip(a * (1 - m) + b * m, 0, 255).astype(np.uint8)
    bg = Image.fromarray(out)
    bg.save(os.path.join(orig, "layers", "bg_rest.png"))
    bg.save(os.path.join(LAYERS, "bg_rest.jpg"), "JPEG", quality=90, optimize=True)
    json.dump(layout, open(os.path.join(LAYERS, "layout.json"), "w"), indent=1)
    # a preview of the layers put together
    prev = bg.convert("RGBA")
    for fi in layout["fighters"]:
        f = Image.open(os.path.join(LAYERS, fi["file"]))
        h = fi["height"]
        g = f.resize((max(1, int(f.width * h / f.height)), h), Image.LANCZOS)
        prev.alpha_composite(g, (int(fi["centre"][0] - g.width / 2), int(fi["centre"][1] - g.height / 2)))
    prev.convert("RGB").resize((1600, 914), Image.LANCZOS).save(os.path.join(LAYERS, "preview.jpg"), "JPEG", quality=86)
    print("layers:", sorted(os.listdir(LAYERS)))


def main():
    os.makedirs(REF, exist_ok=True)
    if "--layout" in sys.argv:
        im, centre = layout()
        im.save(os.path.join(REF, "layout_continent.jpg"), "JPEG", quality=88)
        print("layout_continent.jpg, the abyss at", tuple(round(v) for v in centre))
    if "--fighters" in sys.argv:
        fighters_board().save(os.path.join(REF, "fighters_ref.jpg"), "JPEG", quality=88)
        print("fighters_ref.jpg")
    if "--split" in sys.argv:
        split_layers()
    if "--composite" in sys.argv:
        i = sys.argv.index("--composite")
        bg, sheet = sys.argv[i + 1], sys.argv[i + 2]
        # Pixolotl, PumpKing, Cleopastar, Sifu Pangda, Pomegraknight: (centre x, centre y, height)
        spots = [tuple(int(v) for v in s.split(",")) for s in sys.argv[i + 3].split(";")]
        name = sys.argv[sys.argv.index("--out") + 1] if "--out" in sys.argv else "composite.jpg"
        composite(bg, sheet, spots).save(os.path.join(REF, name), "JPEG", quality=90)
        print(name)


if __name__ == "__main__":
    main()
