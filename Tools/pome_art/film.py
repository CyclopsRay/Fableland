#!/opt/homebrew/bin/python3
"""PomeCheck's pictures (`-- --shots=<dir>`) made into what the hand-off shows.

    /opt/homebrew/bin/python3 Tools/pome_art/film.py <shots dir> [<out dir>]   # default Docs/_handoff/pomo

Each state's screens (1152 x 648, the camera at twice the world's rest zoom, so a metre is
64 screen pixels) are cropped round where she stands, halved, and joined into a GIF, small
enough to commit: `spin_run_jump.gif`, `landing.gif`, `ult.gif`; the stills `seed_arc.png`,
`fire_patch.png` and `fire_patch_sides.png` are copied cropped; `tornado_clip.gif` is the spin's
three clips on their own. A contact sheet of each GIF's frames (`*_frames.png`) is written beside
it for a quick look (too large to commit: delete them). The seeds' white arcs in the pictures are
the check's trails, drawn only with --shots; the game draws none.
"""

import sys
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]


def frames(shots: Path, state: str):
    return [Image.open(p).convert("RGB") for p in sorted(shots.glob(f"{state}_[0-9][0-9].png"))]


def crop(im, box):
    return im.crop(box)


def gif(images, dest: Path, ms: int, scale: float):
    small = [im.resize((int(im.width * scale), int(im.height * scale)), Image.LANCZOS) for im in images]
    pal = [s.convert("P", palette=Image.ADAPTIVE, colors=128) for s in small]
    pal[0].save(dest, save_all=True, append_images=pal[1:], duration=ms, loop=0, optimize=True)
    cols = 8
    w, h = small[0].size
    rows = -(-len(small) // cols)
    sheet = Image.new("RGB", (cols * w, rows * h), (40, 40, 44))
    for i, s in enumerate(small):
        sheet.paste(s, ((i % cols) * w, (i // cols) * h))
    sheet.save(dest.with_name(dest.stem + "_frames.png"), optimize=True)


def clip_gif(out: Path):
    """The Fire Tornado's three clips as the spin plays them: tornado_in, tornado_loop twice,
    tornado_out, on the previews' neutral ground, at the take's own 192 px."""
    tornado = ROOT / "Assets/Sprites/Protagonists/Pomegraknight/Pome_tornado"
    seq = []
    for name, repeat, ms in (("tornado_in", 1, 66), ("tornado_loop", 2, 66), ("tornado_out", 1, 83)):
        sheet = Image.open(tornado / f"Pome_{name}.png").convert("RGBA")
        cells = [sheet.crop(((i % 4) * 192, (i // 4) * 192, (i % 4 + 1) * 192, (i // 4 + 1) * 192))
                 for i in range((sheet.width // 192) * (sheet.height // 192))]
        cells = [c for c in cells if c.getbbox()]
        for _ in range(repeat):
            for c in cells:
                ground = Image.new("RGBA", c.size, (112, 116, 124, 255))
                seq.append((Image.alpha_composite(ground, c).convert("RGB"), ms))
    pal = [im.convert("P", palette=Image.ADAPTIVE, colors=128) for im, _ in seq]
    pal[0].save(out / "tornado_clip.gif", save_all=True, append_images=pal[1:],
                duration=[ms for _, ms in seq], loop=0, optimize=True)


def main(argv):
    shots = Path(argv[1])
    out = Path(argv[2]) if len(argv) > 2 else ROOT / "Docs/_handoff/pomo"
    out.mkdir(parents=True, exist_ok=True)
    # The camera follows her, so she is always at the screen's middle, 2.5 m (160 px) below it.
    around = (276, 124, 876, 604)                        # 600 x 480: 9.4 m x 7.5 m round her
    gif([crop(f, around) for f in frames(shots, "spin")], out / "spin_run_jump.gif", 66, 0.5)
    gif([crop(f, around) for f in frames(shots, "landing")], out / "landing.gif", 100, 0.5)
    gif([crop(f, (126, 54, 1026, 624)) for f in frames(shots, "ult")], out / "ult.gif", 66, 0.5)
    for name, src, box in (("seed_arc.png", "arc_end.png", (76, 40, 1076, 600)),
                           ("fire_patch.png", "patch_150.png", (76, 300, 1076, 600)),
                           ("fire_patch_sides.png", "patch_sides.png", (176, 300, 976, 600))):
        p = shots / src
        if p.exists():
            Image.open(p).convert("RGB").crop(box).save(out / name, optimize=True)
    clip_gif(out)
    for p in sorted(out.iterdir()):
        print(f"{p.name}  {p.stat().st_size // 1024} KB")


if __name__ == "__main__":
    main(sys.argv)
