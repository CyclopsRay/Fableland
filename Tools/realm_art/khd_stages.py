#!/usr/bin/env python3
"""The haunted plants' three growth stages, cut from their sheets: the haunted vine and its
family (the bush, the briar, the great vine), and the haunted tree.

Each plant is painted once, at three ages side by side at one scale
(`Tools/realm_art/khd_obstacles_prompts.json`; the vine's family, `khh_vines_prompts.json`). This
cuts the three, keeps their true relative sizes, and sets every stage on ONE canvas with its roots
at ONE point, so a stage can be swapped for the next without moving, and Rika can be asked to join
them (`Tools/rika/jobs/haunted<plant>.json`: stage 1 to 2, stage 2 to 3).

    /opt/homebrew/bin/python3 Tools/realm_art/khd_stages.py            # cut, write, print the measures
    /opt/homebrew/bin/python3 Tools/realm_art/khd_stages.py HauntedBush HauntedBriar   # only these
    /opt/homebrew/bin/python3 Tools/realm_art/khd_stages.py --sheet DIR  # and a contact sheet of what Rika is sent

It writes, per plant, under `Assets/Sprites/Obstacles/<Plant>/`:
  `<plant>_stage{1,2,3}.png`   the stills the game shows at rest, 64 px per metre at `full_m`
  `<plant>_stages.json`        the canvas, the root point, each stage's height and box, where it came from
  `_stages/stage{n}_256.png`   the same three on Rika's 256 px frame (not imported by Godot)

Deterministic: the same originals give the same bytes. It reads the originals where
`Tools/art_originals.py` finds them and never writes there.
"""

from __future__ import annotations

import argparse
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent
REPO = HERE.parent.parent
sys.path.insert(0, str(REPO / "Tools"))
import art_originals  # noqa: E402

PX_PER_M = 64
RIKA = 256            # Rika's largest frame side
RIKA_FULL = 240       # the full-grown stage's height in it
RIKA_FOOT = 250       # the row its lowest root rests on
RIKA_SIDE = 8         # clear pixels kept at the frame's sides: a plant wider than it is tall (the bush) is made smaller to keep them

# full_m: how tall the full-grown stage stands in the game at its largest (the still is drawn for
# that; a smaller one is scaled down, never up). The vine: 12 m, the longest a map may ask of a vine
# (it was the only vine until the family, and is the plant of lengths up to 7 m since). The tree: its 9 m trunk reaches the
# fork of its crown, and the claws of the crown stand above it.
# body_m: how much of that height the game's body covers. The vine's body is its whole length. The
# tree's is its trunk (Data/Balance/Obstacles/HauntedTree.json, trunk.heightM): 8 m of the 10.5,
# up to the fork of its crown; the claws above are picture.
# column: how the plant's own thickness is read off its full-grown stage (`column_share` in the
# sidecar: the game sizes its picture across by it). "bare", the default: the bare column between
# its thorns. "reach": a stem that leans (the briar) has no column over its root, so its body is
# what covers the stem WITH its thorns either side of the root.
PLANTS = {
    "HauntedVine": {"sheet": "KHF-KH-VINE-STAGES", "stem": "vine", "full_m": 12.0, "body_m": 12.0},
    "HauntedTree": {"sheet": "KHF-KH-TREE-STAGES", "stem": "tree", "full_m": 10.5, "body_m": 8.0},
    # The vine's family (fix-vines, 2026-12-13; KingdomOfHorror.gdd §5.2a): three more plants, each
    # drawn for the longest its own file lets it grow (body.maxLengthM of
    # Data/Balance/Obstacles/<Plant>.json; ObstacleCheck holds the two together). The vine above was
    # drawn for 12 m when it was the only one; it now grows to 7 m and is only ever scaled down.
    "HauntedBush": {"sheet": "KHH-KH-BUSH-STAGES", "stem": "bush", "full_m": 2.0, "body_m": 2.0},
    "HauntedBriar": {"sheet": "KHH-KH-BRIAR-STAGES", "stem": "briar", "full_m": 4.0, "body_m": 4.0, "column": "reach"},
    "HauntedGreatVine": {"sheet": "KHH-KH-GREATVINE-STAGES", "stem": "greatvine", "full_m": 12.0, "body_m": 12.0},
}
STAGES = ("sprout", "young", "grown")


def pieces(alpha: np.ndarray, cut: int = 40, min_w: int = 20) -> list[tuple[int, int, int, int]]:
    """The painted things of a sheet that stand side by side: boxes left to right."""
    cols = (alpha > cut).any(axis=0)
    runs, start = [], None
    for x, on in enumerate(cols):
        if on and start is None:
            start = x
        if not on and start is not None:
            runs.append((start, x))
            start = None
    if start is not None:
        runs.append((start, len(cols)))
    out = []
    for x0, x1 in runs:
        if x1 - x0 < min_w:
            continue
        rows = np.where((alpha[:, x0:x1] > cut).any(axis=1))[0]
        out.append((x0, int(rows.min()), x1, int(rows.max()) + 1))
    return out


def root_x(alpha: np.ndarray, share: float = 0.06) -> float:
    """Where a plant stands: the middle of the paint in its lowest rows (a leaning crown does not move it)."""
    h = alpha.shape[0]
    foot = alpha[int(h * (1 - share)):, :] > 40
    xs = np.where(foot.any(axis=0))[0]
    return (xs.min() + xs.max() + 1) / 2.0


def column_share(alpha: np.ndarray, lo: float = 0.2, hi: float = 0.6) -> float:
    """How thick a plant's stem is, as a share of its height: the bare column between its thorns or
    below its branches (the slimmer rows of the band from `lo` to `hi` of its height)."""
    h = alpha.shape[0]
    widths = []
    for y in range(int(h * (1 - hi)), int(h * (1 - lo))):
        xs = np.where(alpha[y] > 128)[0]
        if len(xs):
            runs = np.split(xs, np.where(np.diff(xs) > 1)[0] + 1)
            widths.append(max(len(r) for r in runs))
    return float(np.percentile(widths, 25)) / h if widths else 0.2


def column_reach(alpha: np.ndarray, root: float, lo: float = 0.2, hi: float = 0.6) -> float:
    """How thick a leaning plant's body is, as a share of its height: twice how far its stem and
    thorns reach from the middle of its roots, over the rows of the band from `lo` to `hi` of its
    height (the 90th percentile: one long thorn does not set it). The game's body is centred on
    the root, so this is the box that covers the stem where it leans."""
    h = alpha.shape[0]
    reach = []
    for y in range(int(h * (1 - hi)), int(h * (1 - lo))):
        xs = np.where(alpha[y] > 128)[0]
        if len(xs):
            reach.append(max(root - xs.min(), xs.max() + 1 - root))
    return 2.0 * float(np.percentile(reach, 90)) / h if reach else 0.3


def resize_rgba(img: Image.Image, scale: float) -> Image.Image:
    """Scaled with the colour premultiplied, so nothing of the clear surround leaks into an edge."""
    size = (max(1, round(img.width * scale)), max(1, round(img.height * scale)))
    arr = np.asarray(img).astype(np.float32)
    arr[..., :3] *= arr[..., 3:4] / 255.0
    small = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), "RGBA").resize(size, Image.LANCZOS)
    arr = np.asarray(small).astype(np.float32)
    a = arr[..., 3:4]
    arr[..., :3] = np.where(a > 0, arr[..., :3] * 255.0 / np.maximum(a, 1.0), 0)
    return Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), "RGBA")


def cut_plant(name: str, spec: dict) -> dict:
    src = art_originals.find(spec["sheet"])
    if not src:
        raise SystemExit(f"{spec['sheet']}: the original is not on this machine (Tools/art_originals.py)")
    sheet = Image.open(src).convert("RGBA")
    arr = np.asarray(sheet)
    alpha = arr[..., 3].copy()
    boxes = pieces(alpha)
    masks = None
    if len(boxes) != 3:
        # Two stages' branches reach over each other's columns (the settled look's tree, v0.17.23):
        # take the pieces that do not touch instead, each with its own mask.
        import vk_castle
        found = vk_castle.separate(alpha.astype(np.float32) / 255.0, min_px=3000)
        if len(found) != 3:
            raise SystemExit(f"{spec['sheet']}: {len(boxes)} column runs and {len(found)} pieces, not the three stages: {boxes}")
        masks = [m for m, _ in found]
        boxes = [b for _, b in found]
    # The model's opaque paint tops out at 250-254: stretch it to 255, so a still is not a ghost.
    top = float(np.percentile(alpha[alpha > 128], 90))
    full = arr.copy().astype(np.float32)
    full[..., 3] = np.clip(full[..., 3] * 255.0 / top, 0, 255)
    sheet = Image.fromarray(full.astype(np.uint8), "RGBA")

    cuts = [sheet.crop(b) for b in boxes]
    if masks is not None:
        for k, b in enumerate(boxes):
            a = np.asarray(cuts[k]).copy()
            a[..., 3] = a[..., 3] * masks[k][b[1]:b[3], b[0]:b[2]]
            cuts[k] = Image.fromarray(a, "RGBA")
    grown_h = boxes[2][3] - boxes[2][1]
    roots = [root_x(np.asarray(c)[..., 3]) for c in cuts]
    # One canvas for all three: wide enough for the widest reach either side of its roots.
    left = max(r for r in roots)
    right = max(c.width - r for c, r in zip(cuts, roots))

    out_dir = REPO / "Assets/Sprites/Obstacles" / name
    ref_dir = out_dir / "_stages"
    ref_dir.mkdir(parents=True, exist_ok=True)
    (ref_dir / ".gdignore").touch()

    game_scale = spec["full_m"] * PX_PER_M / grown_h
    pad = 4
    cw = int(np.ceil((left + right) * game_scale)) + 2 * pad
    ch = int(np.ceil(grown_h * game_scale)) + 2 * pad
    root_px = (round(left * game_scale) + pad, ch - pad)            # in the game canvas: x, the base row
    # Rika's frame: the full-grown stage RIKA_FULL tall, or smaller when the plant is so wide that
    # it would come within RIKA_SIDE of the frame's sides (the roots stand on the frame's middle).
    rika_scale = min(RIKA_FULL / grown_h, (RIKA / 2 - RIKA_SIDE) / max(left, right))
    grown_alpha = np.asarray(cuts[2])[..., 3]
    column = column_reach(grown_alpha, roots[2]) if spec.get("column") == "reach" else column_share(grown_alpha)
    record = {
        "plant": name, "sheet": spec["sheet"], "source_size": list(sheet.size), "full_m": spec["full_m"],
        "px_per_m": PX_PER_M, "canvas": [cw, ch], "root": list(root_px),
        "body_share": round(spec["body_m"] / spec["full_m"], 4),
        "column_share": round(column, 4),
        "rika": {"frame": [RIKA, RIKA], "full_px": round(grown_h * rika_scale), "root": [RIKA // 2, RIKA_FOOT]},
        "stages": [],
    }
    for i, (cut, box, rx) in enumerate(zip(cuts, boxes, roots), start=1):
        # the game's still
        g = resize_rgba(cut, game_scale)
        canvas = Image.new("RGBA", (cw, ch), (0, 0, 0, 0))
        at = (round(root_px[0] - rx * game_scale), root_px[1] - g.height)
        canvas.alpha_composite(g, at)
        still = out_dir / f"{spec['stem']}_stage{i}.png"
        canvas.save(still, optimize=True)
        # Rika's frame: the same stage, small, on a clear ground (the job sets it on the key colour)
        r = resize_rgba(cut, rika_scale)
        frame = Image.new("RGBA", (RIKA, RIKA), (0, 0, 0, 0))
        frame.alpha_composite(r, (round(RIKA / 2 - rx * rika_scale), RIKA_FOOT - r.height))
        frame.save(ref_dir / f"stage{i}_{RIKA}.png", optimize=True)
        h = box[3] - box[1]
        record["stages"].append({
            "stage": i, "name": STAGES[i - 1], "still": still.name, "box_in_sheet": list(box),
            "height_share": round(h / grown_h, 4), "height_m": round(h / grown_h * spec["full_m"], 3),
            "width_m": round((box[2] - box[0]) / grown_h * spec["full_m"], 3),
            "rika_height_px": r.height, "rika_width_px": r.width,
        })
    (out_dir / f"{spec['stem']}_stages.json").write_text(json.dumps(record, indent=2) + "\n", encoding="utf-8")
    print(f"{name}: canvas {cw}x{ch} px, root {root_px}; "
          + "; ".join(f"{s['name']} {s['height_m']} x {s['width_m']} m ({s['rika_width_px']}x{s['rika_height_px']} px for Rika)"
                      for s in record["stages"]))
    return record


def contact(dest: Path, names: list[str], key=(0, 255, 0)) -> None:
    """What Rika is sent: each plant's three frames on the key colour, twice their size, a row a plant."""
    cells = []
    for name in names:
        for i in (1, 2, 3):
            f = Image.open(REPO / "Assets/Sprites/Obstacles" / name / "_stages" / f"stage{i}_{RIKA}.png")
            a = np.asarray(f).copy()
            a[..., 3] = np.where(a[..., 3] >= 128, 255, 0)
            bg = Image.new("RGBA", f.size, key + (255,))
            bg.alpha_composite(Image.fromarray(a, "RGBA"))
            cells.append(bg.convert("RGB").resize((RIKA * 2, RIKA * 2), Image.NEAREST))
    out = Image.new("RGB", (RIKA * 2 * 3 + 16, RIKA * 2 * len(names) + 8 * (len(names) - 1)), (30, 30, 36))
    for n, c in enumerate(cells):
        out.paste(c, ((n % 3) * (RIKA * 2 + 8), (n // 3) * (RIKA * 2 + 8)))
    dest.mkdir(parents=True, exist_ok=True)
    out.save(dest / "khd_stages_for_rika.jpg", quality=90)
    print(f"wrote {dest / 'khd_stages_for_rika.jpg'}")


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("plants", nargs="*", help="HauntedVine, HauntedTree, HauntedBush, HauntedBriar, HauntedGreatVine (default: all)")
    ap.add_argument("--sheet", help="also write a contact sheet of Rika's frames into this folder")
    args = ap.parse_args()
    names = args.plants or list(PLANTS)
    for name in names:
        cut_plant(name, PLANTS[name])
    if args.sheet:
        contact(Path(args.sheet), names)
    return 0


if __name__ == "__main__":
    sys.exit(main())
