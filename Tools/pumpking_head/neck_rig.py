#!/usr/bin/env python3
"""PumpKing's head on his body, built (v0.15 round 2; Docs/Art/PumpKingHead.md steps A–C).

    /opt/homebrew/bin/python3 Tools/pumpking_head/neck_rig.py jaws
    /opt/homebrew/bin/python3 Tools/pumpking_head/neck_rig.py keys [--dry]
    /opt/homebrew/bin/python3 Tools/pumpking_head/neck_rig.py preview [--out DIR] [--clips idle,walk,jump,stun]

`jaws`    each head stage's jaw — the middle of the still's lowest opaque row, in the still's own
          pixels from its region's top-left — as the C# table `PumpKing.NeckJaws`.
`keys`    the collar's place on every frame of idle, walk and jump, found by the stun loop's rule
          (idle frame 0's collar box found again, `contact_sheets.collar_match`) or, where the
          box is not found whole (the jump's tuck lifts and tilts the coat), the top of the
          body's silhouette over its middle; written into `Scenes/PumpKing.tscn` as each clip's
          `NeckSway` keys, one per frame key, discrete. Reference-sheet pixels, as the stun loop's.
          The soul is headless (Shift bursts the head) and keeps its single key at rest; the stun
          loop keeps the keys addclip.py measured.
`preview` the game's v0.15 placement drawn on every frame at stages 0, 3 and 5: the head by its
          jaw on the seat (A), the seat moved by the keys (B), and the collar's front drawn over
          the head's base (C), with the jaw-to-collar error printed per cell.

The model's numbers must match `PumpKing.cs` (`NeckSeatDepth`, `CollarBand*`).
"""
import argparse
import re
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

sys.path.insert(0, str(Path(__file__).resolve().parent))
import contact_sheets as cs  # noqa: E402

import numpy as np  # noqa: E402

ROOT = cs.ROOT
SCENE = cs.SCENE
KEYED = ("idle", "walk", "jump")

# ── the model (keep in step with PumpKing.cs) ────────────────────────────────────────
SEAT_DEPTH = 10.0          # reference px the jaw sits below the v0.15 seat: inside the collar
BAND_TOP = 9.0             # the collar's front starts this far below the collar's top (ref px)…
BAND_BOTTOM = 44.0         # …and runs to here…
BAND_HALF_W = 46.0         # …this far either side of the collar's middle
BAND_SOFT = 5.0            # its top edge fades over this many px


def jaw_of(head_sheet, region):
    x, y, w, h = (int(v) for v in region)
    crop = head_sheet.crop((x, y, x + w, y + h))
    a = np.asarray(crop.getchannel("A"))
    rows = np.where((a > 127).sum(axis=1) > 0)[0]
    bottom = int(rows.max())
    band = a[max(0, bottom - 3):bottom + 1] > 127
    xs = np.where(band.any(axis=0))[0]
    return (float(xs.min() + xs.max()) / 2.0, float(bottom) + 1.0)


def reference(ext, atlas, clips):
    idle0 = cs.frames_of("idle", ext, atlas, clips)[0]
    rx, ry, rw, rh = (int(v) for v in idle0[2])
    f0 = Image.open(idle0[1]).convert("RGBA").crop((rx, ry, rx + rw, ry + rh))
    s0 = cs.socket_of(f0)
    box = (int(s0[1] - 30), int(s0[0] - 2), int(s0[1] + 30), int(s0[0] + 26))
    template = (np.asarray(f0, dtype=np.float32)[box[1]:box[3], box[0]:box[2]], box, (rw, rh))
    # the collar's top in reference px from the frame's middle
    return template, ((s0[1] - rw / 2), (s0[0] - rh / 2))


def collar_offset(frame, fit, template, s0_mid):
    """The collar's place against idle frame 0's, reference px; and how it was found.
    The box found again is the stun loop's rule and the better measure while it holds (cost
    under 60). Past that, the top of the silhouette over the body's middle is asked too: where
    the two agree within 6 px the box stands (the silhouette reads a few px high on a breathing
    idle), where they do not the coat has turned and lifted (the jump's tuck, by eye on the
    frames) and the silhouette is the collar."""
    m = cs.collar_match(frame, fit, template)
    if m and m[2] < 60:
        return (float(m[0]), float(m[1])), "match"
    sock = cs.socket_of(frame)
    if not sock:
        return ((float(m[0]), float(m[1])), "match") if m else ((0.0, 0.0), "none")
    w, h = frame.size
    sil = ((sock[1] - w / 2) * fit - s0_mid[0], (sock[0] - h / 2) * fit - s0_mid[1])
    if m and abs(m[0] - sil[0]) <= 6 and abs(m[1] - sil[1]) <= 6:
        return (float(m[0]), float(m[1])), "match"
    return sil, "silhouette"


def key_times(clips, clip):
    times, values = clips[clip]["Sprite2D:texture"]
    return times, re.findall(r'SubResource\("([^"]+)"\)', values)


def cmd_jaws(args):
    ext, atlas, clips, *_ = cs.parse_scene()
    regions, _ = cs.parse_kit()
    sheet = Image.open(ROOT / "Assets/Sprites/Protagonists/PumpKing/Pump_head/pump_head_static_final.png").convert("RGBA")
    print("    private static readonly Vector2[] NeckJaws =\n    {")
    for r in regions:
        jx, jy = jaw_of(sheet, r)
        print(f"        new Vector2({jx:g}f, {jy:g}f),   // of a {r[2]:g} x {r[3]:g} still")
    print("    };")


def cmd_keys(args):
    ext, atlas, clips, *_ = cs.parse_scene()
    template, s0_mid = reference(ext, atlas, clips)
    text = SCENE.read_text()
    cache = {}
    for clip in KEYED:
        times, ids = key_times(clips, clip)
        values = []
        hows = {}
        for rid in ids:
            sheet_id, region = atlas[rid]
            path = ext[sheet_id]
            if path not in cache:
                cache[path] = Image.open(path).convert("RGBA")
            x, y, w, h = (int(v) for v in region)
            frame = cache[path].crop((x, y, x + w, y + h))
            (dx, dy), how = collar_offset(frame, 1.0, template, s0_mid)   # these clips draw at SpriteFit 1
            hows[how] = hows.get(how, 0) + 1
            values.append((round(dx, 1), round(dy, 1)))
        print(f"{clip}: {len(values)} keys ({', '.join(f'{k} {v}' for k, v in hows.items())}); "
              f"x {min(v[0] for v in values):+.1f}..{max(v[0] for v in values):+.1f}, "
              f"y {min(v[1] for v in values):+.1f}..{max(v[1] for v in values):+.1f}")
        block = re.search(r'resource_name = "%s"\n.*?(?=\n\[sub_resource)' % clip, text, re.S)
        track = re.search(r'(tracks/(\d+)/path = NodePath\("\.:NeckSway"\)\n(?:tracks/\2/[a-z_]+ = [^\n]*\n)*?tracks/\2/keys = \{)(.*?)(\n\})',
                          block.group(0), re.S)
        fmt = lambda v: f"Vector2({v[0]:g}, {v[1]:g})"
        keys = ("\n\"times\": PackedFloat32Array(" + ", ".join(f"{t:g}" for t in times) + "),\n"
                "\"transitions\": PackedFloat32Array(" + ", ".join("1" for _ in times) + "),\n"
                "\"update\": 1,\n"
                "\"values\": [" + ", ".join(fmt(v) for v in values) + "]")
        new_block = block.group(0)[:track.start(3)] + keys + block.group(0)[track.end(3):]
        text = text[:block.start()] + new_block + text[block.end():]
    if args.dry:
        print("(dry run: scene not written)")
        return
    SCENE.write_text(text)
    print(f"wrote {SCENE.relative_to(ROOT)}")


def cmd_preview(args):
    ext, atlas, clips, sprite_scale, neck_pos, neck_scale = cs.parse_scene()
    regions, scales = cs.parse_kit()
    head_sheet = Image.open(ROOT / "Assets/Sprites/Protagonists/PumpKing/Pump_head/pump_head_static_final.png").convert("RGBA")
    jaws = [jaw_of(head_sheet, r) for r in regions]
    rest = sprite_scale[0]
    base = neck_scale[0]
    template, s0_mid = reference(ext, atlas, clips)
    out = Path(args.out)
    out.mkdir(parents=True, exist_ok=True)
    font = ImageFont.truetype("/System/Library/Fonts/Supplemental/Arial.ttf", 11)
    z = args.zoom
    left, right, top, bottom = -70, 70, -190, 66
    cw, ch = int((right - left) * z), int((bottom - top) * z) + 14
    stages = [0, 3, 5]
    picked = [tuple(c.split(":")) for c in args.cells.split(",") if c]
    picked = [(c, int(f), int(st)) for c, f, st in picked]
    chosen = {}
    if picked:
        stages = sorted({st for _, _, st in picked})
    # the seat at rest (world px from his origin): the v0.15 stage-0 jaw, then deeper
    r0 = regions[0]
    seat_rest = (neck_pos[0] + (jaws[0][0] - r0[2] / 2) * base,
                 neck_pos[1] + (jaws[0][1] - r0[3] / 2) * base + SEAT_DEPTH * rest)
    # the collar's top at rest (world px)
    collar_rest = (s0_mid[0] * rest, s0_mid[1] * rest)
    for clip in (sorted({c for c, _, _ in picked}) if picked else args.clips.split(",")):
        frames = cs.frames_of(clip, ext, atlas, clips)
        sheet = Image.new("RGBA", (cw * len(frames), ch * len(stages) + 16), cs.BG)
        d = ImageDraw.Draw(sheet)
        d.text((4, 2), f"{clip} (v0.15 round 2): rows = stage 0, 3, 5 · the head by its jaw on the seat, the seat on the collar's keys, "
                       f"the collar's front over the head · number = jaw minus collar-seat (px)", fill=(20, 20, 20, 255), font=font)
        cache = {}
        for fi, (t, path, region, fit, sway) in enumerate(frames):
            if path not in cache:
                cache[path] = Image.open(path).convert("RGBA")
            x, y, w, h = (int(v) for v in region)
            frame = cache[path].crop((x, y, x + w, y + h))
            bs = rest * fit
            (cdx, cdy), _ = collar_offset(frame, fit, template, s0_mid)
            seat = (seat_rest[0] + sway[0] * rest, seat_rest[1] + sway[1] * rest)
            collar = (collar_rest[0] + cdx * rest, collar_rest[1] + cdy * rest)
            for si, st in enumerate(stages):
                cell = Image.new("RGBA", (cw, ch), cs.BG)
                ox, oy = -left * z, -top * z + 12
                body = frame.resize((max(1, int(w * bs * z)), max(1, int(h * bs * z))), Image.LANCZOS)
                bx, by = ox - w * bs * z / 2, oy - h * bs * z / 2
                cell.alpha_composite(body, (int(round(bx)), int(round(by))))
                r = regions[st]
                hs = base * scales[st]
                crop = head_sheet.crop((int(r[0]), int(r[1]), int(r[0] + r[2]), int(r[1] + r[3])))
                head = crop.resize((max(1, int(r[2] * hs * z)), max(1, int(r[3] * hs * z))), Image.LANCZOS)
                jx, jy = jaws[st]
                hx = seat[0] - jx * hs        # the still's top-left so its jaw lands on the seat
                hy = seat[1] - jy * hs
                cell.alpha_composite(head, (int(round(ox + hx * z)), int(round(oy + hy * z))))
                # C: the collar's front (the body's own pixels in a band under the collar's top)
                fx0 = (collar[0] - BAND_HALF_W * rest)
                fy0 = (collar[1] + BAND_TOP * rest)
                band = Image.new("L", body.size, 0)
                bd = ImageDraw.Draw(band)
                for yy in range(body.size[1]):
                    wy = (yy + by - oy) / z           # world y of this body row
                    if wy < fy0 or wy > collar[1] + BAND_BOTTOM * rest:
                        continue
                    a = 255 if wy >= fy0 + BAND_SOFT * rest else int(255 * (wy - fy0) / (BAND_SOFT * rest))
                    xa = int(round((fx0 - (bx - ox) / z) * z))
                    xb = int(round((collar[0] + BAND_HALF_W * rest - (bx - ox) / z) * z))
                    bd.line([(xa, yy), (xb, yy)], fill=a)
                front = body.copy()
                front.putalpha(Image.fromarray(np.minimum(np.asarray(body.getchannel("A")), np.asarray(band))))
                cell.alpha_composite(front, (int(round(bx)), int(round(by))))
                err = (seat[1] - SEAT_DEPTH * rest) - collar[1] - (seat_rest[1] - SEAT_DEPTH * rest - collar_rest[1])
                ImageDraw.Draw(cell).text((3, 1), f"{err:+.0f}  f{fi} s{st}", fill=(20, 110, 20, 255) if abs(err) <= 3 else (200, 20, 20, 255), font=font)
                if (clip, fi, st) in picked:
                    chosen[(clip, fi, st)] = cell.copy()
                sheet.alpha_composite(cell, (fi * cw, 16 + si * ch))
        if picked:
            continue
        name = out / f"head_{clip}.png"
        sheet.convert("RGB").quantize(colors=128, method=Image.Quantize.MEDIANCUT).save(name, optimize=True)
        print(f"{clip}: {len(frames)} frames -> {name}")
    if picked:
        strip = Image.new("RGBA", (cw * len(picked), ch), cs.BG)
        for i, k in enumerate(picked):
            if k in chosen:
                strip.alpha_composite(chosen[k], (i * cw, 0))
        name = out / (args.name or "head_after.png")
        strip.convert("RGB").save(name, optimize=True)
        print(f"cells -> {name}")


def main():
    ap = argparse.ArgumentParser()
    sub = ap.add_subparsers(dest="cmd", required=True)
    sub.add_parser("jaws")
    k = sub.add_parser("keys")
    k.add_argument("--dry", action="store_true")
    p = sub.add_parser("preview")
    p.add_argument("--out", default=str(ROOT / "Docs/_handoff/pumpking/r2"))
    p.add_argument("--clips", default="idle,walk,jump,stun")
    p.add_argument("--zoom", type=float, default=1.0)
    p.add_argument("--cells", default="", help="clip:frame:stage,... -> one strip of these cells")
    p.add_argument("--name", default="")
    args = ap.parse_args()
    {"jaws": cmd_jaws, "keys": cmd_keys, "preview": cmd_preview}[args.cmd](args)


if __name__ == "__main__":
    main()
