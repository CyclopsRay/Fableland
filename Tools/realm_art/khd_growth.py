#!/usr/bin/env python3
"""The haunted plants' growth: Rika's two clips (stage 1 to 2, stage 2 to 3) joined into one run
of frames, measured frame by frame, and shown at the game's size. The haunted vine and its family
(the bush, the briar, the great vine), and the haunted tree.

    /opt/homebrew/bin/python3 Tools/rika/sheet.py build hauntedvine grow12 grow23     # key Rika's raw sheets first
    /opt/homebrew/bin/python3 Tools/realm_art/khd_growth.py [HauntedVine HauntedTree HauntedBush ...] [--show DIR]

Per plant it writes, under `Assets/Sprites/Obstacles/<Plant>/`:
  `<stem>_grow.png`    every frame of the growth in order, 8 columns of 256 px cells
  `<stem>_grow.json`   the frame count, the root point, the frame each stage rests on, and how
                       tall the plant stands in each frame (px, and as a share of the full-grown
                       one), so the game can show the frame that matches a body's length
and with `--show DIR` the pictures a person judges it by: every frame on a checker, and the
growth playing at the game's size beside a 2 m fighter, resting on the hand-painted still at each
stage (the still is 64 px per metre; Rika's frames are 256 px and are shown enlarged).
"""

from __future__ import annotations

import argparse
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

HERE = Path(__file__).resolve().parent
REPO = HERE.parent.parent
sys.path.insert(0, str(REPO / "Tools" / "rika"))
import sheet as S  # noqa: E402

PLANTS = {
    "HauntedVine": {"jobs": "hauntedvine", "stem": "vine", "show_m": 9.0, "label": "haunted vine, 9 m"},
    "HauntedTree": {"jobs": "hauntedtree", "stem": "tree", "show_m": 10.5, "label": "haunted tree, 10.5 m"},
    # The vine's family (fix-vines, 2026-12-13; KingdomOfHorror.gdd §5.2a), each shown at the middle of its span.
    "HauntedBush": {"jobs": "hauntedbush", "stem": "bush", "show_m": 1.5, "label": "haunted bush, 1.5 m"},
    "HauntedBriar": {"jobs": "hauntedbriar", "stem": "briar", "show_m": 3.0, "label": "haunted briar, 3 m"},
    "HauntedGreatVine": {"jobs": "hauntedgreatvine", "stem": "greatvine", "show_m": 9.5, "label": "great haunted vine, 9.5 m"},
}
CLIPS = ("grow12", "grow23")
COLUMNS = 8


def paint_top(frame: np.ndarray, floor: int = 8) -> int | None:
    """The first row that holds more than a speck of paint."""
    rows = np.where((frame[..., 3] > 0).sum(axis=1) >= floor)[0]
    return int(rows.min()) if len(rows) else None


def same(a: np.ndarray, b: np.ndarray) -> float:
    """How alike two frames' outlines are, 0 to 1."""
    ma, mb = a[..., 3] > 0, b[..., 3] > 0
    return float((ma & mb).sum()) / max(1, int((ma | mb).sum()))


def _shrink(mask: np.ndarray, n: int = 1) -> np.ndarray:
    for _ in range(n):
        m = mask.copy()
        m[1:, :] &= mask[:-1, :]
        m[:-1, :] &= mask[1:, :]
        m[:, 1:] &= mask[:, :-1]
        m[:, :-1] &= mask[:, 1:]
        mask = m
    return mask


def paint_stats(img: np.ndarray) -> tuple[np.ndarray, np.ndarray] | None:
    """Mean and spread of a plant's own colours, per channel (its edge pixels left out)."""
    inside = _shrink(img[..., 3] >= 128, 1)
    if inside.sum() < 60:
        inside = img[..., 3] >= 128
    if inside.sum() < 20:
        return None
    px = img[..., :3][inside].astype(np.float64)
    return px.mean(axis=0), px.std(axis=0)


def graded(frame: np.ndarray, want: tuple[np.ndarray, np.ndarray]) -> np.ndarray:
    """Rika repaints what it is sent hotter, lighter and flatter, and drifts as a clip runs. Each
    frame is brought back to the painted pictures: its colours' mean and spread, per channel, are
    set to those of the stage pictures at its place between them. The plant is one family of
    colours from sprout to full growth, so this holds every frame to the hand that painted the
    stills (the method's grade, `RealmRepaintPipeline.md` §10.4, frame by frame).
    """
    have = paint_stats(frame)
    if have is None:
        return frame
    out = frame.copy()
    for c in range(3):
        gain = float(np.clip(want[1][c] / max(have[1][c], 1.0), 0.6, 1.8))
        out[..., c] = np.clip((frame[..., c].astype(np.float32) - have[0][c]) * gain + want[0][c], 0, 255).astype(np.uint8)
    out[frame[..., 3] == 0, :3] = 0
    return out


def unspill(frame: np.ndarray) -> np.ndarray:
    """What is left of the green key in a magenta and plum plant: a thorn tip gone olive. Green is
    the weakest channel of every colour these plants own, so it is held to the weaker of the other two."""
    out = frame.copy()
    out[..., 1] = np.minimum(frame[..., 1], np.minimum(frame[..., 0], frame[..., 2]))
    return out


def mend_rim(frame: np.ndarray) -> np.ndarray:
    """The outermost pixel of a keyed frame is paint mixed with the key colour: pale against a night
    sky. It keeps its place and takes the colour of the paint just inside it."""
    solid = frame[..., 3] > 0
    inner = _shrink(solid, 1)
    rim = solid & ~inner
    if not rim.any():
        return frame
    rgb = frame[..., :3].astype(np.float32) * inner[..., None]
    count = inner.astype(np.float32)
    acc = np.zeros_like(rgb)
    n = np.zeros_like(count)
    for dy in (-1, 0, 1):
        for dx in (-1, 0, 1):
            if dy == 0 and dx == 0:
                continue
            acc += np.roll(np.roll(rgb, dy, axis=0), dx, axis=1)
            n += np.roll(np.roll(count, dy, axis=0), dx, axis=1)
    out = frame.copy()
    fix = rim & (n > 0)
    out[fix, :3] = (acc[fix] / n[fix][:, None]).astype(np.uint8)
    # A twig one or two pixels thin is all rim and has no paint inside it to take: it takes the
    # plant's own darker middle colour, never the pale mix.
    thin = rim & (n == 0)
    if thin.any() and inner.any():
        body = frame[..., :3][inner].astype(np.float32)
        dark = np.percentile(body, 35, axis=0)
        mixed = frame[..., :3][thin].astype(np.float32)
        out[thin, :3] = np.minimum(mixed, dark[None, :] * 1.15).astype(np.uint8)
    return out


def enlarge(img: Image.Image, k: float, how=Image.BILINEAR) -> Image.Image:
    """Scaled with the colour premultiplied, as the engine filters a texture."""
    arr = np.asarray(img.convert("RGBA")).astype(np.float32)
    arr[..., :3] *= arr[..., 3:4] / 255.0
    big = Image.fromarray(arr.astype(np.uint8), "RGBA").resize((max(1, round(img.width * k)), max(1, round(img.height * k))), how)
    arr = np.asarray(big).astype(np.float32)
    a = arr[..., 3:4]
    arr[..., :3] = np.where(a > 0, arr[..., :3] * 255.0 / np.maximum(a, 1.0), 0)
    return Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), "RGBA")


def growing(heights: list[int], end_h: int, frames: list[np.ndarray], slack: int = 10) -> list[int]:
    """The frames of one clip that are the plant growing from its start picture to its end picture.

    Rika pins the first and the last frame, and between them it is free: asked for a vine that
    "only ever gets taller", it still shot up to twice the end picture's height and sank back
    into it over the last six frames (the first vine clip: 46 px to 237, then 121). So a clip is
    read by height: every frame no taller than the end picture (within `slack`) is kept, in
    order - the rise to the end picture's height, then the last frames as it settles into the
    end pose - and the overshoot between them is left out. A clip that rises and stops (the
    tree) keeps everything but the frames in which nothing moves any more.
    """
    keep = [i for i, h in enumerate(heights) if h <= end_h + slack]
    out = []
    for i in keep:
        if out and i != keep[-1] and same(frames[out[-1]], frames[i]) > 0.985 and abs(heights[out[-1]] - heights[i]) <= 1:
            continue                        # a held pose: one frame of it is enough
        out.append(i)
    return out


def join(name: str) -> dict:
    p = PLANTS[name]
    spec = S.load_jobs(p["jobs"])
    out_dir = REPO / "Assets/Sprites/Obstacles" / name
    stages = json.loads((out_dir / f"{p['stem']}_stages.json").read_text(encoding="utf-8"))
    root_x, root_y = stages["rika"]["root"]
    frames, cuts, sources = [], [], []
    for n, clip in enumerate(CLIPS):
        png = S.clip_path(spec, clip)
        rec = json.loads(png.with_suffix(".json").read_text(encoding="utf-8"))
        got = [np.asarray(f) for f in S.load_clip_frames(png, tuple(rec["frame"]), rec["frames"])]
        ends = [paint_stats(np.asarray(Image.open(out_dir / "_stages" / f"stage{n + k}_256.png").convert("RGBA"))) for k in (1, 2)]
        last = max(1, len(got) - 1)
        got = [mend_rim(graded(unspill(f), tuple(ends[0][j] + (ends[1][j] - ends[0][j]) * (i / last) for j in (0, 1))))
               for i, f in enumerate(got)]
        raw_h = [0 if paint_top(f) is None else root_y - paint_top(f) for f in got]
        end_h = stages["stages"][n + 1]["rika_height_px"]
        pick = growing(raw_h, end_h, got)
        alike = same(frames[-1], got[pick[0]]) if frames else None
        if frames and alike > 0.93:            # the second clip opens on the picture the first ended on
            pick = pick[1:]
        cuts.append(len(frames))
        frames += [got[i] for i in pick]
        sources.append({"clip": clip, "frames_made": len(got), "frames_used": pick, "heights_made": raw_h,
                        "end_picture_px": end_h, "tallest_px": max(raw_h),
                        "gen_id": rec["rika"]["gen_id"], "credits": rec["rika"]["credits"],
                        "alike_to_previous_end": None if alike is None else round(alike, 3)})
    tops = [paint_top(f) for f in frames]
    heights = [0 if t is None else root_y - t for t in tops]
    full = heights[-1]
    drops = [i for i in range(1, len(heights)) if heights[i] < heights[i - 1] - 2]
    S.write_sheet(frames, COLUMNS, out_dir / f"{p['stem']}_grow.png")
    record = {
        "plant": name, "sheet": f"{p['stem']}_grow.png", "frame": [256, 256], "columns": COLUMNS, "frames": len(frames),
        "root": [root_x, root_y], "full_px": full,
        "stage_frames": {"1": 0, "2": cuts[1] - 1 if len(cuts) > 1 else None, "3": len(frames) - 1},
        "height_px": heights, "height_share": [round(h / full, 4) for h in heights],
        "shrinks_at": drops, "clips": sources,
    }
    (out_dir / f"{p['stem']}_grow.json").write_text(json.dumps(record, indent=1) + "\n", encoding="utf-8")
    print(f"{name}: {len(frames)} frames kept of {sum(c['frames_made'] for c in sources)}; stage 2 rests on frame {record['stage_frames']['2']}; "
          f"heights {heights[0]} -> {heights[record['stage_frames']['2']]} -> {full} px"
          + (f"; it sinks a little at frames {drops}" if drops else "; it never shrinks"))
    for c in sources:
        print(f"   {c['clip']}: made {c['frames_made']}, tallest {c['tallest_px']} px against an end picture of {c['end_picture_px']} px; used {c['frames_used']}")
    return record


# ── showing ────────────────────────────────────────────────────────────────────────────
SKY_TOP, SKY_LOW = (58, 38, 100), (66, 104, 116)
EARTH, MOSS = (52, 36, 66), (150, 198, 108)
PXM = 1920 / 36.0            # the game on a 1080p screen: 36 m across


def stage_ground(w: int, h: int, ground: int) -> Image.Image:
    img = Image.new("RGB", (w, h))
    px = np.zeros((h, w, 3), dtype=np.float32)
    t = np.clip(np.arange(h) / max(1, ground), 0, 1)[:, None] ** 1.6
    for c in range(3):
        px[..., c] = SKY_TOP[c] + (SKY_LOW[c] - SKY_TOP[c]) * t
    px[ground:, :] = EARTH
    px[ground:ground + 7, :] = MOSS
    return Image.fromarray(px.astype(np.uint8), "RGB")


def fighter(height_px: float) -> Image.Image:
    src = Image.open(REPO / "Assets/Sprites/Protagonists/Pomegraknight/pome_idle/idle1.png").convert("RGBA")
    box = src.getbbox()
    src = src.crop(box)
    s = height_px / src.height
    return src.resize((max(1, round(src.width * s)), max(1, round(src.height * s))), Image.LANCZOS)


def show(name: str, rec: dict, dest: Path, fps: int = 16) -> list[Path]:
    p = PLANTS[name]
    out_dir = REPO / "Assets/Sprites/Obstacles" / name
    stages = json.loads((out_dir / f"{p['stem']}_stages.json").read_text(encoding="utf-8"))
    frames = S.load_clip_frames(out_dir / rec["sheet"], (256, 256), rec["frames"])
    dest.mkdir(parents=True, exist_ok=True)
    made = [S.contact_sheet(frames, f"{name}: the growth, {rec['frames']} frames of 256 px (Rika, two clips joined)",
                            dest / f"{p['stem']}_grow_frames.png", columns=COLUMNS, zoom=0.75)]

    tall = p["show_m"]
    k_rika = tall * PXM / rec["full_px"]                       # Rika's frames, enlarged to the game's size
    k_still = tall / stages["full_m"] * PXM / stages["px_per_m"]
    stills = [Image.open(out_dir / s["still"]).convert("RGBA") for s in stages["stages"]]
    wide_m = max(s["width_m"] for s in stages["stages"]) * tall / stages["full_m"]
    w = int((wide_m + 5.0) * PXM)
    h = int((tall + 2.6) * PXM)
    ground = h - int(1.3 * PXM)
    plant_x = int((2.8 + wide_m / 2) * PXM)
    hero = fighter(2.0 * PXM)
    base = stage_ground(w, h, ground)
    base.paste(hero, (int(0.6 * PXM), ground - hero.height + 2), hero)

    def with_still(i: int, note: str) -> Image.Image:
        img = base.copy()
        s = stills[i]
        g = enlarge(s, k_still, Image.LANCZOS)
        img.paste(g, (round(plant_x - stages["root"][0] * k_still), round(ground - stages["root"][1] * k_still) + 2), g)
        ImageDraw.Draw(img).text((8, 6), f"{p['label']}  |  {note}", fill=(240, 240, 240))
        return img

    def with_frame(i: int) -> Image.Image:
        img = base.copy()
        f = frames[i]
        g = enlarge(f, k_rika)                                                          # the engine's own filter
        img.paste(g, (round(plant_x - rec["root"][0] * k_rika), round(ground - rec["root"][1] * k_rika) + 2), g)
        ImageDraw.Draw(img).text((8, 6), f"{p['label']}  |  growing: Rika frame {i + 1}/{rec['frames']} (256 px shown x{k_rika:.1f})",
                                 fill=(240, 240, 240))
        return img

    mid = rec["stage_frames"]["2"]
    seq = [with_still(0, "stage 1, the painted still")] * round(fps * 0.8)
    seq += [with_frame(i) for i in range(0, mid + 1)]
    seq += [with_still(1, "stage 2, the painted still")] * round(fps * 0.6)
    seq += [with_frame(i) for i in range(mid + 1, rec["frames"])]
    seq += [with_still(2, "stage 3, the painted still")] * round(fps * 1.6)
    strip = Image.new("RGB", (w, h * 6))
    for n, img in enumerate(seq[:: max(1, len(seq) // 6)][:6]):
        strip.paste(img, (0, n * h))
    palette = strip.quantize(colors=255, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)
    pal = [im.quantize(palette=palette, dither=Image.Dither.NONE) for im in seq]
    gif = dest / f"{p['stem']}_grow.gif"
    pal[0].save(gif, save_all=True, append_images=pal[1:], duration=round(1000 / fps), loop=0, optimize=False, disposal=1)
    made.append(gif)
    # one still picture of the three rests and two frames between, for a reader who cannot play a GIF
    picks = [with_still(0, "stage 1"), with_frame(mid // 2), with_still(1, "stage 2"),
             with_frame((mid + rec["frames"]) // 2), with_still(2, "stage 3")]
    row = Image.new("RGB", (w * len(picks) + 8 * (len(picks) - 1), h), (24, 24, 30))
    for n, img in enumerate(picks):
        row.paste(img, (n * (w + 8), 0))
    still_png = dest / f"{p['stem']}_grow_steps.jpg"
    row.save(still_png, quality=90)
    made.append(still_png)
    for m in made:
        print("  " + (str(m.relative_to(REPO)) if REPO in m.parents else str(m)))   # --show may point outside the repo
    return made


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("plants", nargs="*", help="HauntedVine, HauntedTree, HauntedBush, HauntedBriar, HauntedGreatVine (default: all)")
    ap.add_argument("--show", help="write the pictures a person judges it by into this folder")
    args = ap.parse_args()
    for name in (args.plants or list(PLANTS)):
        rec = join(name)
        if args.show:
            show(name, rec, REPO / args.show)
    return 0


if __name__ == "__main__":
    sys.exit(main())
