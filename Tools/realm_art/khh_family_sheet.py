#!/usr/bin/env python3
"""The haunted vine's family on one sheet, for a person to judge it by (fix-vines, 2026-12-13;
`Docs/KingdomOfHorror.gdd` §5.2a; the owner: "生成几种高矮不同的haunted vine，以及对应的动画，不要用一个翻来覆去的做").

    /opt/homebrew/bin/python3 Tools/realm_art/khh_family_sheet.py DIR

It writes into DIR:
  `family_stills.jpg`   every plant's three stills (sprout, young, grown) side by side on one base
                        line at ONE scale, each plant at the middle of its span, beside a 2 m
                        fighter, with its span and its numbers under it
  `family_growth.jpg`   a strip of frames of each plant's two growth clips (stage 1 to 2, stage 2
                        to 3) as the game holds them: keyed, graded to the stills, in order

It reads what the game reads: the plants and their order from the numeric files
(`Data/Balance/Obstacles/Haunted*.json`, `basedOn` resolved), the stills and the growth from
`Assets/Sprites/Obstacles/<Plant>/` and their two sidecars. Nothing about a plant is typed here but
its file's name and its pictures' stem.
"""

from __future__ import annotations

import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

HERE = Path(__file__).resolve().parent
REPO = HERE.parent.parent
sys.path.insert(0, str(HERE))
import khd_growth as G  # noqa: E402

# Smallest first: the family's order (Scripts/Data/Numbers/Obstacles/HauntedVineFamily.cs).
FAMILY = [("HauntedBush", "bush", "Haunted Bush"), ("HauntedBriar", "briar", "Haunted Briar"),
          ("HauntedVine", "vine", "Haunted Vine"), ("HauntedGreatVine", "greatvine", "Great Haunted Vine")]
STAGES = ("sprout", "young", "grown")
PXM = 56.0            # the sheet's one scale, px per metre
STRIP = 8             # frames shown of each clip
INK = (240, 240, 244)
DIM = (176, 172, 196)


def numbers(name: str) -> dict:
    """A numeric file as the game reads it: `basedOn` merged under it, notes dropped."""
    d = json.loads((REPO / "Data/Balance/Obstacles" / f"{name}.json").read_text(encoding="utf-8"))
    if "basedOn" in d:
        base = numbers(d["basedOn"].split("/")[-1])

        def merge(a, b):
            out = dict(a)
            for k, v in b.items():
                out[k] = merge(a[k], v) if isinstance(v, dict) and isinstance(a.get(k), dict) else v
            return out
        d = merge(base, d)
    return d


def font(size: int):
    for path in ("/System/Library/Fonts/Helvetica.ttc", "/System/Library/Fonts/Supplemental/Arial.ttf"):
        try:
            return ImageFont.truetype(path, size)
        except OSError:
            continue
    return ImageFont.load_default()


def num(v) -> str:
    return f"{v:g}"


def stills_sheet(dest: Path) -> Path:
    gap, group_gap, left = 0.5, 1.6, 3.6                      # metres between stills, between plants, before the first
    plants = []
    x = left
    tallest = 0.0
    for name, stem, label in FAMILY:
        n = numbers(name)
        body = n["body"]
        show_m = (body["minLengthM"] + body["maxLengthM"]) / 2
        folder = REPO / "Assets/Sprites/Obstacles" / name
        st = json.loads((folder / f"{stem}_stages.json").read_text(encoding="utf-8"))
        k = show_m / st["full_m"] * PXM / st["px_per_m"]
        items = []
        x0 = x
        for s in st["stages"]:
            img = Image.open(folder / s["still"]).convert("RGBA")
            w_m = s["width_m"] * show_m / st["full_m"]
            items.append((img, k, st["root"], x + w_m / 2))
            x += w_m + gap
        x += group_gap - gap
        tallest = max(tallest, show_m)
        plants.append((label, n, show_m, items, x0, x - group_gap))
    w = int(x * PXM)
    text_h = 118
    h = int((tallest + 1.6) * PXM) + text_h
    ground = h - text_h - int(0.5 * PXM)
    sheet = G.stage_ground(w, h - text_h, ground).convert("RGBA")
    hero = G.fighter(2.0 * PXM)
    sheet.alpha_composite(hero, (int(1.2 * PXM), ground - hero.height + 2))
    for label, n, show_m, items, x0, x1 in plants:
        for img, k, root, at_m in items:
            g = G.enlarge(img, k, Image.LANCZOS)
            sheet.alpha_composite(g, (round(at_m * PXM - root[0] * k), round(ground - root[1] * k) + 2))
    out = Image.new("RGB", (w, h), (30, 26, 44))
    out.paste(sheet.convert("RGB"), (0, 0))
    d = ImageDraw.Draw(out)
    big, small = font(19), font(14)
    d.text((int(0.5 * PXM), h - text_h + 8), "a 2 m fighter", fill=DIM, font=small)
    d.text((int(0.5 * PXM), h - text_h + 28), f"one scale: {PXM:g} px a metre", fill=DIM, font=small)
    d.text((int(0.5 * PXM), h - text_h + 48), "each plant at the", fill=DIM, font=small)
    d.text((int(0.5 * PXM), h - text_h + 66), "middle of its span", fill=DIM, font=small)
    for label, n, show_m, items, x0, x1 in plants:
        body, touch, grow = n["body"], n["touch"], n["growth"]
        px0 = int(x0 * PXM)
        d.line([(px0, h - text_h + 2), (int(x1 * PXM), h - text_h + 2)], fill=(226, 60, 140), width=2)
        d.text((px0, h - text_h + 8), f"{label}   {num(body['minLengthM'])}–{num(body['maxLengthM'])} m (here {num(show_m)} m)", fill=INK, font=big)
        d.text((px0, h - text_h + 34), "sprout · young · grown", fill=DIM, font=small)
        d.text((px0, h - text_h + 54), f"{num(body['hp'])} HP · rests {num(body['restSec'])} s", fill=INK, font=small)
        d.text((px0, h - text_h + 72), f"touch {num(touch['damage'])}, {num(touch['knockbackMps'])} m/s, {num(touch['stunSec'])} s", fill=INK, font=small)
        d.text((px0, h - text_h + 90), f"grows {num(grow['slowMps'])} / {num(grow['mediumMps'])} / {num(grow['fastMps'])} m/s", fill=INK, font=small)
    path = dest / "family_stills.jpg"
    out.save(path, quality=92)
    return path


def growth_sheet(dest: Path) -> Path:
    cell = 132
    label_w = 250
    rows = []
    for name, stem, label in FAMILY:
        folder = REPO / "Assets/Sprites/Obstacles" / name
        rec = json.loads((folder / f"{stem}_grow.json").read_text(encoding="utf-8"))
        frames = G.S.load_clip_frames(folder / rec["sheet"], tuple(rec["frame"]), rec["frames"])
        young = rec["stage_frames"]["2"]
        for clip, (a, b), what in (("stage 1 to 2", (0, young), "sprout to young"), ("stage 2 to 3", (young + 1, rec["frames"] - 1), "young to grown")):
            pick = [round(a + (b - a) * i / (STRIP - 1)) for i in range(STRIP)]
            made = next((c for c in rec["clips"] if c["clip"] == ("grow12" if a == 0 else "grow23")), None)
            note = f"frames {a}–{b} of {rec['frames']}" + (f" ({len(made['frames_used'])} of Rika's {made['frames_made']} kept)" if made else "")
            rows.append((f"{label}", f"{clip}: {what}", note, [(i, frames[i]) for i in pick]))
    w = label_w + STRIP * cell + 12
    h = len(rows) * (cell + 8) + 40
    out = Image.new("RGB", (w, h), (30, 26, 44))
    d = ImageDraw.Draw(out)
    big, small = font(17), font(13)
    d.text((10, 10), "The haunted vine's family: each plant's own two growth clips (Rika, 256 px frames; keyed, graded to the stills)", fill=INK, font=big)
    checker = G.S._checker(cell, cell, 12) if hasattr(G.S, "_checker") else Image.new("RGB", (cell, cell), (70, 70, 84))
    for r, (label, clip, note, picks) in enumerate(rows):
        y = 40 + r * (cell + 8)
        d.text((10, y + 30), label, fill=INK, font=big)
        d.text((10, y + 56), clip, fill=DIM, font=small)
        d.text((10, y + 74), note, fill=DIM, font=small)
        for c, (index, frame) in enumerate(picks):
            tile = checker.convert("RGBA").copy()
            tile.alpha_composite(frame.convert("RGBA").resize((cell, cell), Image.LANCZOS))
            out.paste(tile.convert("RGB"), (label_w + c * cell, y))
            d.text((label_w + c * cell + 4, y + 2), str(index), fill=INK, font=small)
    path = dest / "family_growth.jpg"
    out.save(path, quality=90)
    return path


def main() -> int:
    if len(sys.argv) != 2:
        print(__doc__)
        return 2
    dest = Path(sys.argv[1])
    dest.mkdir(parents=True, exist_ok=True)
    for made in (stills_sheet(dest), growth_sheet(dest)):
        print(f"wrote {made}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
