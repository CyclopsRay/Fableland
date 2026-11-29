#!/usr/bin/env python3
"""Lay the captures of stage_bands.gd side by side: per fighter one row, per HP band the HUD's
HP bar and portrait cluster cut out of the real frame (enlarged), and one whole frame for scale.

    /opt/homebrew/bin/python3 Docs/Art/StyleExploration/mugshots/hud_strip.py <shots dir> <out.png> [Fighter ...]

A shot is <Fighter>_<band>.png, 1152 x 648, as stage_bands.gd saves it.
"""
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

BANDS = ("full", "high", "mid", "low", "critical", "dead")
WHEN = {"full": "full: 100 %", "high": "high: above 70 %", "mid": "mid: above 50 %", "low": "low: above 20 %",
        "critical": "critical: above 0", "dead": "dead: 0 HP"}
BAR = (0, 0, 200, 46)             # the HP bar, top left of the frame
CLUSTER = (0, 462, 186, 648)      # the portrait and its slots, bottom left
ZOOM = 1.5
GROUND = (36, 38, 48)


def cell(shot: Image.Image) -> Image.Image:
    bar = shot.crop(BAR)
    cluster = shot.crop(CLUSTER)
    cluster = cluster.resize((round(cluster.width * ZOOM), round(cluster.height * ZOOM)), Image.LANCZOS)
    bar = bar.resize((cluster.width, round(bar.height * cluster.width / bar.width)), Image.LANCZOS)
    out = Image.new("RGB", (cluster.width, bar.height + 6 + cluster.height), GROUND)
    out.paste(bar, (0, 0))
    out.paste(cluster, (0, bar.height + 6))
    return out


def main() -> int:
    shots, out = Path(sys.argv[1]), Path(sys.argv[2])
    fighters = sys.argv[3:] or sorted({p.stem.rsplit("_", 1)[0] for p in shots.glob("*_full.png")})
    font = ImageFont.load_default(size=17)
    rows = []
    for fighter in fighters:
        cells = [cell(Image.open(shots / f"{fighter}_{band}.png").convert("RGB")) for band in BANDS]
        gap, top = 12, 30
        row = Image.new("RGB", (gap + len(cells) * (cells[0].width + gap), top + cells[0].height + gap), GROUND)
        draw = ImageDraw.Draw(row)
        for i, (band, c) in enumerate(zip(BANDS, cells)):
            x = gap + i * (c.width + gap)
            row.paste(c, (x, top))
            draw.text((x + 2, 6), (fighter + " | " if i == 0 else "") + WHEN[band], fill=(240, 240, 235), font=font)
        rows.append(row)
    whole = Image.open(shots / f"{fighters[0]}_low.png").convert("RGB")
    whole = whole.resize((rows[0].width, round(whole.height * rows[0].width / whole.width)), Image.LANCZOS)
    sheet = Image.new("RGB", (rows[0].width, sum(r.height for r in rows) + whole.height), GROUND)
    y = 0
    for r in rows:
        sheet.paste(r, (0, y))
        y += r.height
    sheet.paste(whole, (0, y))
    sheet.save(out)
    print("strip:", out, sheet.size)
    return 0


if __name__ == "__main__":
    sys.exit(main())
