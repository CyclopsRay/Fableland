#!/usr/bin/env python3
"""Build the input image a fighter's mugshot sheet is generated from: a reference card.

GPT Image 2.5 redraws what it is shown. A card shows one fighter twice on plain light grey —
the whole figure as it stands in the game, and its head enlarged — both cut from art that is
already in the repository, so the model copies our design instead of inventing one. The card
is the `input` of the fighter's sheet in `mugshot_prompts.json`.

    /opt/homebrew/bin/python3 Tools/protagonist_art/reference_card.py [fighter ...] [--out DIR]

Cards are written to Docs/Art/StyleExploration/mugshots/ref/<Fighter>.jpg (tracked: they are
small, and they are what the model was given). Deterministic.
"""

from __future__ import annotations

import sys
from pathlib import Path

from PIL import Image

REPO = Path(__file__).resolve().parents[2]
ART = REPO / "Assets" / "Sprites" / "Protagonists"
OUT = REPO / "Docs" / "Art" / "StyleExploration" / "mugshots" / "ref"
W, H = 1536, 1024
GROUND = (232, 232, 228)

# fighter -> (file under Assets/Sprites/Protagonists, the head as fractions of the figure's
# painted box: x0, y0, x1, y1). `None` for the head: the picture is a head already.
CARDS = {
    "Pomegraknight": ("Pomegraknight/InGameStandard/ChatGPT_Image_Apr_20_2026_06_41_00_AM-removebg-preview-removebg-preview.png",
                      (0.0, 0.0, 1.0, 0.62)),
    "PumpKing": ("PumpKing/Pump_head/ChatGPT_Image_Apr_24_2026_01_39_23_AM.png", None),
    "Pixolotl": ("Pixolotl/Pixolotl_InGame.png", (0.0, 0.0, 1.0, 0.47)),
    "Cleopastar": ("Cleopastar/Cleo_standardImage/highres.png", (0.0, 0.0, 0.84, 0.56)),
    "Sifu Pangda": ("Sifu Pangda/unknown.png", (0.12, 0.0, 0.78, 0.36)),
}


def painted(im: Image.Image) -> Image.Image:
    """The picture cropped to its paint."""
    box = im.getchannel("A").point(lambda a: 255 if a > 16 else 0).getbbox()
    return im.crop(box) if box else im


def fit(im: Image.Image, w: int, h: int) -> Image.Image:
    s = min(w / im.width, h / im.height)
    return im.resize((max(1, round(im.width * s)), max(1, round(im.height * s))), Image.LANCZOS)


def card(name: str) -> Image.Image:
    path, head = CARDS[name]
    figure = painted(Image.open(ART / path).convert("RGBA"))
    out = Image.new("RGBA", (W, H), GROUND + (255,))
    pad = 48
    if head is None:
        big = fit(figure, W - 2 * pad, H - 2 * pad)
        out.alpha_composite(big, ((W - big.width) // 2, (H - big.height) // 2))
        return out.convert("RGB")
    x0, y0, x1, y1 = head
    close = figure.crop((round(x0 * figure.width), round(y0 * figure.height),
                         round(x1 * figure.width), round(y1 * figure.height)))
    whole = fit(figure, W // 2 - 2 * pad, H - 2 * pad)
    close = fit(painted(close), W // 2 - 2 * pad, H - 2 * pad)
    out.alpha_composite(whole, (W // 4 - whole.width // 2, (H - whole.height) // 2))
    out.alpha_composite(close, (3 * W // 4 - close.width // 2, (H - close.height) // 2))
    return out.convert("RGB")


def main() -> int:
    out = Path(sys.argv[sys.argv.index("--out") + 1]) if "--out" in sys.argv else OUT
    skip = {sys.argv[i + 1] for i, a in enumerate(sys.argv) if a == "--out" and i + 1 < len(sys.argv)}
    wanted = [a for a in sys.argv[1:] if not a.startswith("--") and a not in skip] or list(CARDS)
    out.mkdir(parents=True, exist_ok=True)
    for name in wanted:
        if name not in CARDS:
            print(f"unknown fighter '{name}' (have: {', '.join(CARDS)})", file=sys.stderr)
            return 2
        dst = out / f"{name.replace(' ', '')}.jpg"
        card(name).save(dst, quality=92, optimize=True)
        print(f"  {name}: {dst.relative_to(REPO) if dst.is_relative_to(REPO) else dst} ({dst.stat().st_size // 1024} KB)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
