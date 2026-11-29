#!/usr/bin/env python3
"""Cut a fighter's mugshot set — one face per HP band — out of one sheet.

The HUD portrait swaps a fighter's face as its HP falls (`Scripts/Data/MugshotTable.cs`: full,
high, mid, low, critical, dead). The faces of a set are drawn together on one sheet, so they
are the same head in the same hand; this tool does what the model cannot — hold the frame. It
keys the sheet, finds the heads, gives every tear and sparkle to the head it belongs to, lays
every head over the first (same place, same size), and writes square files that can be swapped
without a jump:

    Assets/Sprites/Protagonists/<Id>/UI/Mugshot_<band>.png    256 x 256, RGBA
    Assets/Sprites/Protagonists/<Id>/UI/Mugshots.json         where they came from, what was measured

    /opt/homebrew/bin/python3 Tools/protagonist_art/build_mugshots.py                  # every fighter with a sheet
    /opt/homebrew/bin/python3 Tools/protagonist_art/build_mugshots.py pomegraknight --sheet /tmp/pome.png
    /opt/homebrew/bin/python3 Tools/protagonist_art/build_mugshots.py --prompts        # each prompt as typed

A sheet is `Docs/Art/StyleExploration/_originals/<sheet id>.png` (git-ignored; `--src DIR`
for another folder) — or, for a sheet that is already cut out, a file in the repository. A
fighter whose sheet is missing is skipped with a message, so a fresh clone still builds.
Deterministic: the same sheet gives the same bytes. Prompts: `mugshot_prompts.json`.
Pipeline and Tripo settings: `Docs/Art/RealmRepaintPipeline.md`; where the sets live and how
they are used: `Docs/Instructions/50-ART-AUDIO.md`.
"""

from __future__ import annotations

import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent / "realm_art"))
import aikit as A  # noqa: E402  — key, label; the one magenta matte
import common as C  # noqa: E402

REPO = C.REPO
RECIPE = HERE / "mugshot_prompts.json"
BANDS = ("full", "high", "mid", "low", "critical", "dead")   # MugshotTable.Name, best first
SIZE = 256            # a face file is SIZE x SIZE
MARGIN = 4            # clear pixels left round the paint
STEP = 2              # pieces are found on the sheet at 1/STEP
REACH = 0.12          # a loose piece belongs to a head within this share of the head's larger side

# One row per fighter. `layout`: the heads on the sheet in reading order, row by row — a band
# name, or any other word for a head that is drawn but not shipped as a band (it is still
# aligned, and saved beside the review sheet as an alternative). `ref`: the head every other
# is laid over. `keyed`: "magenta" for a generated sheet, "alpha" for one already cut out.
# The heads of a sheet, in reading order. The owner (2026-11-29): the critical band is the
# fighter at the end of its strength (Pomegraknight bawls), the dead band is knocked out; a
# wide-eyed panic face read wrong next to them and is not used.
#   SEVEN: the A sheets' shared seven faces, 4 + 3 (overjoyed, confident, wary, hurting, panic,
#          bawling, knocked out).
#   SIX:   a sheet of the six bands, 3 + 3, each fighter's faces in its own character (B sheets).
SEVEN = [["full", "high", "mid", "low"], ["panic", "critical", "dead"]]
SIX = [["full", "high", "mid"], ["low", "critical", "dead"]]

FIGHTERS = {
    "pomegraknight": {
        "folder": "Pomegraknight",
        "sheet": "MUG-POME-A",           # approved by the owner, 2026-11-29
        "keyed": "magenta",
        "pinks": False,                 # red, steel, brown, green, gold: any magenta is the background's
        "layout": SEVEN,
        "ref": "high",
    },
    "pumpking": {"folder": "PumpKing", "sheet": "MUG-PUMP-B", "keyed": "magenta", "layout": SIX, "ref": "high",
                 "pinks": False},        # orange, black, olive
    "pixolotl": {"folder": "Pixolotl", "sheet": "MUG-PIXO-B", "keyed": "magenta", "layout": SIX, "ref": "high",
                 "anchor": "gold"},     # she is pink; her gills carry her mood, so her face is pinned by its gold trim
    # TODO(owner, 2026-11-29): Cleopastar's art is to be reworked; redraw her set from the new art
    # then, in her own character (Docs/Cleopastar.gdd: condescending, never overreacts). Until then
    # she keeps MUG-CLEO-A as it is.
    "cleopastar": {"folder": "Cleopastar", "sheet": "MUG-CLEO-A", "keyed": "magenta", "layout": SEVEN, "ref": "high"},  # purple hair
    "sifu_pangda": {"folder": "Sifu Pangda", "sheet": "MUG-SIFU-B", "keyed": "magenta", "layout": SIX, "ref": "high",
                    "despill": "all"},   # white, black, brown, gold: a pink cast on white fur goes back to white
    "pomegraknight_unity": {
        "folder": "Pomegraknight",
        # The owner's own sheet from the Unity original (2026-03): six sticker faces, 2 x 3,
        # of which Unity wired five (grin >80 %, normal, holding tears, crying <20 %, dead)
        # and left the sixth, the blissful one, unused. Read here onto the six bands. It was
        # the stand-in before the redraw; built only when named.
        # The sheet left this repository on 2026-11-29 (the owner: the old mugshots can go); the
        # Unity project keeps the identical file, and so does git history before that day.
        "sheet": "unity:/Users/cyclops/GloryOfFableland/Assets/Sprites/Characters/Pomegraknight/UI/Mugshot.png",
        "keyed": "alpha",
        "layout": [["high", "mid"], ["low", "critical"], ["dead", "full"]],
        "ref": "high",
        "only_when_named": True,
    },
}


def recipe() -> dict:
    return json.loads(RECIPE.read_text(encoding="utf-8"))


def prompt(sheet_id: str) -> str:
    data = recipe()
    return data["sheets"][sheet_id]["prompt"].format(**data["blocks"])


# ------------------------------------------------------------------------ finding the heads

def load_sheet(path: Path, keyed: str, pinks: bool = True, despill: str = "edge") -> np.ndarray:
    """A sheet as float RGBA. A generated sheet is keyed off its flat magenta; `despill="edge"`
    because fighters own pinks and purples (KNOWLEDGE v0.11.4) — `"all"` only for a palette of
    neutrals and earth colours, where any magenta-hued paint is the background's and is pulled
    back to grey. A palette with red but no pink (`pinks=False`) is also cleared of the magenta
    the model paints into it as reflected light, back to red."""
    if keyed == "alpha":
        return np.asarray(Image.open(path).convert("RGBA")).astype(np.float32) / 255.0
    rgba = A.key(A.load_rgb(path), despill=despill)
    return rgba if pinks else unpink(rgba)


def unpink(rgba: np.ndarray) -> np.ndarray:
    """Turn paint that leans from red toward magenta back to red: where r > b > g, blue is
    pulled down to green by how far the hue has gone (t = (b - g) / (r - g): 0 is red, 1 is
    magenta). A blush or a tongue (t below 0.15) is untouched; a red hood lit pink by the
    background (t from 0.3 up) becomes red again. Blues, greys, golds and greens never have
    r > b > g."""
    r, g, b = rgba[..., 0], rgba[..., 1], rgba[..., 2]
    lean = (r > b) & (b > g)
    t = np.where(lean, (b - g) / np.maximum(r - g, 1e-4), 0.0)
    pull = 0.95 * C.smoothstep(0.12, 0.40, t)
    out = rgba.copy()
    out[..., 2] = np.where(lean, g + (b - g) * (1.0 - pull), b)
    return out


def pieces(alpha: np.ndarray):
    """Labels of the separate painted pieces at 1/STEP, their count, areas and boxes."""
    h, w = alpha.shape
    hh, ww = h // STEP, w // STEP
    small = (alpha[:hh * STEP, :ww * STEP] > 0.3).reshape(hh, STEP, ww, STEP).any(axis=(1, 3))
    labels, count = A._label(A.K._dilate(small))
    areas = np.bincount(labels.ravel(), minlength=count + 1)
    boxes = {}
    for k in range(1, count + 1):
        ys, xs = np.nonzero(labels == k)
        boxes[k] = (int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1)
    return labels, count, areas, boxes


def group(alpha: np.ndarray, layout: list[list[str]]):
    """The heads in reading order, each with the loose bits that belong to it.

    A head is one of the N largest pieces. A loose piece (a tear, a sparkle, a sweat drop)
    goes to the head whose box is nearest — if it is near: one further off than REACH of the
    head's larger side is a stray mark and is dropped (and named, so it is seen). Returns, per
    head: its own mask and the mask of everything that is its, both at full size, and the two
    boxes (x0, y0, x1, y1)."""
    labels, count, areas, boxes = pieces(alpha)
    n = sum(len(row) for row in layout)
    if count < n:
        raise ValueError(f"the sheet has {count} pieces, the layout names {n} heads")
    heads = sorted(range(1, count + 1), key=lambda k: -areas[k])[:n]
    # reading order: rows by height, then left to right inside a row
    heads.sort(key=lambda k: (boxes[k][1] + boxes[k][3]) / 2)
    ordered, at = [], 0
    for row in layout:
        ordered += sorted(heads[at:at + len(row)], key=lambda k: (boxes[k][0] + boxes[k][2]) / 2)
        at += len(row)
    owner = {k: k for k in ordered}
    speck = max(6, int(0.00002 * labels.size))
    for k in range(1, count + 1):
        if k in owner or areas[k] < speck:
            continue
        cx, cy = (boxes[k][0] + boxes[k][2]) / 2, (boxes[k][1] + boxes[k][3]) / 2

        def reach(head):
            x0, y0, x1, y1 = boxes[head]
            return (max(x0 - cx, 0, cx - x1) ** 2 + max(y0 - cy, 0, cy - y1) ** 2) ** 0.5

        nearest = min(ordered, key=reach)
        x0, y0, x1, y1 = boxes[nearest]
        if reach(nearest) > REACH * max(x1 - x0, y1 - y0):
            bx0, by0, bx1, by1 = (v * STEP for v in boxes[k])
            print(f"    dropped a stray mark at ({bx0}, {by0})-({bx1}, {by1}), {int(areas[k]) * STEP * STEP} px")
            continue
        owner[k] = nearest
    h, w = alpha.shape
    out = []
    for head in ordered:
        own = labels == head
        mine = np.isin(labels, [k for k, o in owner.items() if o == head])
        for _ in range(2):                       # take the soft rim the labels were too coarse for
            mine = A.K._dilate(mine)
        full = [np.zeros((h, w), bool), np.zeros((h, w), bool)]
        for dst, m in zip(full, (own, mine)):
            up = np.repeat(np.repeat(m, STEP, axis=0), STEP, axis=1)
            dst[:up.shape[0], :up.shape[1]] = up
        full[1] &= alpha > 0.0
        full[0] &= alpha > 0.3
        out.append({"head": full[0], "all": full[1], "head_box": _box(full[0]), "all_box": _box(full[1])})
    return out


def _box(mask: np.ndarray) -> tuple[int, int, int, int]:
    ys, xs = np.nonzero(mask)
    return int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1


# ------------------------------------------------------------------------ one frame for all

def best_shift(ref: np.ndarray, mov: np.ndarray) -> tuple[int, int, float]:
    """Where to put `mov`'s corner in `ref`'s frame so the two masks overlap most: (dx, dy)
    and the overlap as intersection over union. FFT correlation, exact to the pixel."""
    H, W = ref.shape[0] + mov.shape[0], ref.shape[1] + mov.shape[1]
    corr = np.fft.irfft2(np.fft.rfft2(ref.astype(np.float32), (H, W)) *
                         np.conj(np.fft.rfft2(mov.astype(np.float32), (H, W))), (H, W))
    dy, dx = divmod(int(np.argmax(corr)), W)
    inter = float(corr[dy, dx])
    if dy >= ref.shape[0]:
        dy -= H
    if dx >= ref.shape[1]:
        dx -= W
    union = float(ref.sum()) + float(mov.sum()) - inter
    return dx, dy, inter / max(union, 1.0)


def _scaled(mask: np.ndarray, s: float) -> np.ndarray:
    if s == 1.0:
        return mask
    w, h = max(1, round(mask.shape[1] * s)), max(1, round(mask.shape[0] * s))
    return np.asarray(Image.fromarray(mask.astype(np.uint8) * 255).resize((w, h), Image.BILINEAR)) > 127


def align(ref: np.ndarray, mov: np.ndarray) -> tuple[float, int, int, float]:
    """The size and place at which `mov`'s head covers `ref`'s best: (scale, dx, dy, overlap).
    The size is searched in 1 % steps on half-size masks and kept at 1 unless another is
    clearly better; the place is then found at full size."""
    half = lambda m: m[::2, ::2]
    scores = {}
    for step in range(-10, 11):
        s = 1.0 + step / 100.0
        scores[s] = best_shift(half(ref), _scaled(half(mov), s))[2]
    best = max(scores, key=lambda s: (scores[s], -abs(s - 1.0)))
    if scores[best] < scores[1.0] + 0.004:
        best = 1.0
    dx, dy, iou = best_shift(ref, _scaled(mov, best))
    return best, dx, dy, iou


def gold(rgba: np.ndarray) -> np.ndarray:
    """The gold paint of a cut-out: r > g > b, warm and bright (headbands, jewel settings, trim)."""
    r, g, b, a = rgba[..., 0], rgba[..., 1], rgba[..., 2], rgba[..., 3]
    return (a > 0.5) & (r > g) & (g > b) & (r - b > 0.25) & (g - b > 0.12) & (r > 0.45)


def build(spec: dict, sheet: np.ndarray):
    """Every head of the sheet on one SIZE x SIZE frame: {name: RGBA}, and what was measured.

    A head is laid over the reference by its silhouette — unless the fighter's silhouette is
    part of its mood (Pixolotl's gills rise and droop: `"anchor": "gold"`). Then it is laid
    over by its gold trim alone (headband, jewel settings, collar), which never moves on the
    head, at the size it was drawn, so the face stays put and only the gills change."""
    names = [n for row in spec["layout"] for n in row]
    faces = dict(zip(names, group(sheet[..., 3], spec["layout"])))
    ref = faces[spec["ref"]]
    rx0, ry0, rx1, ry1 = ref["head_box"]
    ref_mask = ref["head"][ry0:ry1, rx0:rx1]
    anchor = spec.get("anchor", "silhouette")

    def rigid(face):
        x0, y0, x1, y1 = face["head_box"]
        return gold(sheet[y0:y1, x0:x1]) & face["head"][y0:y1, x0:x1]

    placed = {}
    for name, f in faces.items():
        x0, y0, x1, y1 = f["head_box"]
        if f is ref:
            s, dx, dy, iou = 1.0, 0, 0, 1.0
        elif anchor == "gold":
            s = 1.0
            dx, dy, iou = best_shift(rigid(ref), rigid(f))
        else:
            s, dx, dy, iou = align(ref_mask, f["head"][y0:y1, x0:x1])
        ax0, ay0, ax1, ay1 = f["all_box"]
        # the head's box and the box of everything that is its, in the reference head's frame
        placed[name] = {
            "scale": s, "dx": dx, "dy": dy, "iou": iou,
            "head": (dx, dy, dx + (x1 - x0) * s, dy + (y1 - y0) * s),
            "all": (dx + (ax0 - x0) * s, dy + (ay0 - y0) * s, dx + (ax1 - x0) * s, dy + (ay1 - y0) * s),
        }

    # Frame: the heads' common box sits in the middle; the scale is the largest at which
    # everything of every shipped face still fits inside the margin.
    shipped = [n for n in names if n in BANDS]
    hx0 = min(placed[n]["head"][0] for n in shipped)
    hy0 = min(placed[n]["head"][1] for n in shipped)
    hx1 = max(placed[n]["head"][2] for n in shipped)
    hy1 = max(placed[n]["head"][3] for n in shipped)
    cx, cy = (hx0 + hx1) / 2, (hy0 + hy1) / 2
    reach = max(max(cx - placed[n]["all"][0], placed[n]["all"][2] - cx,
                    cy - placed[n]["all"][1], placed[n]["all"][3] - cy) for n in shipped)
    f = (SIZE / 2 - MARGIN) / reach
    half = SIZE / 2 / f                                 # the frame's half side, in reference pixels

    out, measured = {}, {}
    for name, face in faces.items():
        p = placed[name]
        x0, y0, _, _ = face["head_box"]
        # the square of the sheet that this face's frame shows
        sx0 = (cx - half - p["dx"]) / p["scale"] + x0
        sy0 = (cy - half - p["dy"]) / p["scale"] + y0
        side = 2 * half / p["scale"]
        out[name] = _render(sheet, face["all"], sx0, sy0, side)
        ys, xs = np.nonzero(out[name][..., 3] > 0.5)
        measured[name] = {
            "scale": round(p["scale"], 2), "overlap": round(p["iou"], 3),
            "sheet_px_per_px": round(side / SIZE, 3),
            "paint": [int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1],
        }
    return out, measured


def _render(sheet: np.ndarray, mask: np.ndarray, sx0: float, sy0: float, side: float) -> np.ndarray:
    """The square (sx0, sy0, side) of the sheet, only what `mask` owns, as SIZE x SIZE RGBA.
    Resampled once, in premultiplied alpha, with the window given to the filter in fractions
    of a pixel — so two faces are never half a pixel apart."""
    h, w = mask.shape
    pad = int(np.ceil(max(0.0, -sx0, -sy0, sx0 + side - w, sy0 + side - h))) + 2
    pm = np.zeros((h + 2 * pad, w + 2 * pad, 4), np.float32)
    a = sheet[..., 3] * mask
    pm[pad:pad + h, pad:pad + w, :3] = sheet[..., :3] * a[..., None]
    pm[pad:pad + h, pad:pad + w, 3] = a
    box = (sx0 + pad, sy0 + pad, sx0 + pad + side, sy0 + pad + side)
    chans = [np.asarray(Image.fromarray(pm[..., i], "F").resize((SIZE, SIZE), Image.LANCZOS, box=box), np.float32)
             for i in range(4)]
    out = np.stack(chans, axis=-1)
    alpha = np.clip(out[..., 3:4], 0.0, 1.0)
    out[..., :3] = np.where(alpha > 1e-4, out[..., :3] / np.maximum(alpha, 1e-4), 0.0)
    out[..., 3:4] = np.where(alpha < 2.5 / 255.0, 0.0, alpha)
    return np.clip(out, 0.0, 1.0)


# ------------------------------------------------------------------------ writing, reviewing

def source(spec: dict, src: Path) -> Path:
    sheet = spec["sheet"]
    return REPO / sheet.split(":", 1)[1] if ":" in sheet else src / f"{sheet}.png"


def export(name: str, src: Path, sheet_path=None, write=True) -> bool:
    spec = FIGHTERS[name]
    original = source(spec, src)
    if not original.is_file():
        print(f"  {name}: skipped — no sheet {original}")
        return False
    faces, measured = build(spec, load_sheet(original, spec["keyed"], spec.get("pinks", True), spec.get("despill", "edge")))
    ui = REPO / "Assets" / "Sprites" / "Protagonists" / spec["folder"] / "UI"
    if write:
        ui.mkdir(parents=True, exist_ok=True)
        for band in BANDS:
            C.to_pil(faces[band]).save(ui / f"Mugshot_{band}.png", optimize=True)
        generated = ":" not in spec["sheet"]
        meta = {
            "fighter": spec["folder"],
            "bands": {b: f"Mugshot_{b}.png" for b in BANDS},
            "size": SIZE,
            "identity": "high",
            "source": spec["sheet"],
            "layout": spec["layout"],
            "model": recipe()["model"] if generated else "none — drawn before this pipeline",
            "prompt": prompt(spec["sheet"]) if generated else "",
            "pipeline": "Tools/protagonist_art/build_mugshots.py (key, pieces, align on the reference head, one frame)",
            "measured": {b: measured[b] for b in BANDS},
        }
        (ui / "Mugshots.json").write_text(json.dumps(meta, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    line = ", ".join(f"{b} x{measured[b]['scale']:.2f} {measured[b]['overlap']:.2f}" for b in BANDS)
    print(f"  {name}: {len(BANDS)} faces {'-> ' + str(ui.relative_to(REPO)) if write else '(not written)'}; "
          f"1 px = {measured[spec['ref']]['sheet_px_per_px']} sheet px; size and overlap with '{spec['ref']}': {line}")
    if sheet_path:
        review(spec, faces).save(sheet_path)
        print("  review:", sheet_path)
        extra = [n for n in faces if n not in BANDS]
        for n in extra:
            alt = Path(sheet_path).with_name(f"{Path(sheet_path).stem}_{n}.png")
            C.to_pil(faces[n]).save(alt)
            print("  alternative:", alt)
    return True


NAVY = (0.086, 0.196, 0.290)     # the HUD's portrait disc (ui_ult_empty.svg)
WHEN = {"full": "full  100 %", "high": "high  above 70 %", "mid": "mid  above 50 %", "low": "low  above 20 %",
        "critical": "critical  above 0", "dead": "dead  0 HP"}


def review(spec: dict, faces: dict) -> Image.Image:
    """What a set must be judged on: each face at full size, each at the portrait's 84 px on
    the HUD's navy disc and at the Switch slot's 36 px, and every head laid over the others —
    a sharp pile means the swap will not jump."""
    names = [b for b in BANDS if b in faces] + [m for m in faces if m not in BANDS]   # best first, then the alternatives
    n = len(names)
    pad, top = 12, 34
    w = pad + n * (SIZE + pad)
    h = top + SIZE + pad + 132 + pad + SIZE + pad
    img = np.zeros((h, w, 4), np.float32)
    img[..., :3] = (0.36, 0.38, 0.44)
    img[..., 3] = 1.0
    yy, xx = np.mgrid[0:120, 0:120]
    disc = (((xx - 59.5) ** 2 + (yy - 59.5) ** 2) <= 60 ** 2).astype(np.float32)
    for i, name in enumerate(names):
        x = pad + i * (SIZE + pad)
        if name not in BANDS:                       # an alternative: marked by a lighter ground
            img[top:top + SIZE, x:x + SIZE, :3] = (0.46, 0.44, 0.40)
        C.over_img(img, faces[name], x=x, y=top)
        y2 = top + SIZE + pad
        C.over(img[y2:y2 + 120, x:x + 120], np.array(NAVY, np.float32), disc)
        C.over_img(img, A.resize(faces[name], 84, 84), x=x + 18, y=y2 + 18)
        C.over(img[y2 + 42:y2 + 78, x + 150:x + 186], np.array(NAVY, np.float32), np.ones((36, 36), np.float32))
        C.over_img(img, A.resize(faces[name], 36, 36), x=x + 150, y=y2 + 42)
    # the pile: all shipped heads at equal weight, then each against the reference
    y3 = top + SIZE + pad + 132 + pad
    shipped = [m for m in names if m in BANDS]
    pile = np.zeros((SIZE, SIZE, 4), np.float32)
    for m in shipped:
        pile[..., :3] += faces[m][..., :3] * faces[m][..., 3:4]
        pile[..., 3] += faces[m][..., 3]
    pile /= len(shipped)
    pile[..., :3] = np.where(pile[..., 3:4] > 1e-4, pile[..., :3] / np.maximum(pile[..., 3:4], 1e-4), 0.0)
    C.over_img(img, pile, x=pad, y=y3)
    ref = faces[spec["ref"]]
    k = 1
    for m in names:
        if m == spec["ref"] or k >= n:
            continue
        both = np.zeros((SIZE, SIZE, 4), np.float32)
        both[..., 0] = ref[..., 3]                  # the reference's shape in red
        both[..., 1] = faces[m][..., 3]             # this face's in green: yellow where they agree
        both[..., 3] = np.maximum(ref[..., 3], faces[m][..., 3])
        C.over_img(img, both, x=pad + k * (SIZE + pad), y=y3)
        k += 1
    out = C.to_pil(img).convert("RGB")
    draw = ImageDraw.Draw(out)
    font = ImageFont.load_default(size=17)
    for i, name in enumerate(names):
        draw.text((pad + i * (SIZE + pad) + 4, 8), WHEN.get(name, name + "  (alternative)"), fill=(240, 240, 235), font=font)
    draw.text((pad + 4, y3 - 2), "all six, piled", fill=(240, 240, 235), font=font)
    return out


def main() -> int:
    if "--prompts" in sys.argv:
        for sheet_id, sheet in recipe()["sheets"].items():
            print(f"== {sheet_id} [{sheet['aspect']}; input image: {sheet.get('input', 'none')}]\n{prompt(sheet_id)}\n")
        return 0
    src = Path(sys.argv[sys.argv.index("--src") + 1]) if "--src" in sys.argv else A.ORIGINALS
    sheet_path = sys.argv[sys.argv.index("--sheet") + 1] if "--sheet" in sys.argv else None
    skip = {sys.argv[i + 1] for i, a in enumerate(sys.argv) if a in ("--src", "--sheet") and i + 1 < len(sys.argv)}
    wanted = ([a for a in sys.argv[1:] if not a.startswith("--") and a not in skip]
              or [n for n, spec in FIGHTERS.items() if not spec.get("only_when_named")])
    for name in wanted:
        if name not in FIGHTERS:
            print(f"unknown fighter '{name}' (have: {', '.join(FIGHTERS)})", file=sys.stderr)
            return 2
        export(name, src, sheet_path, write="--dry" not in sys.argv)
    return 0


if __name__ == "__main__":
    sys.exit(main())
