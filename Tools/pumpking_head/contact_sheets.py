#!/usr/bin/env python3
"""PumpKing's head on his body: every head stage on every body frame, as contact sheets.

    /opt/homebrew/bin/python3 Tools/pumpking_head/contact_sheets.py [--out Docs/_handoff/pumpking]

What the game does today (v0.15): the head is a sprite of its own (`NeckHead`), centred at one
point over the body (`(0, -96)` + the clip's `NeckSway` key), scaled ABOUT ITS CENTRE by
`HeadScales[stacks]`, one region of `pump_head_static_final.png` per stage. This script puts
it there on every frame of every clip in `Scenes/PumpKing.tscn` and measures, per frame:

  * the SOCKET — where the collar really is on that frame: the top of the body's silhouette
    in a band around the frame's middle (the collar is the highest thing on his body), and the
    middle of the collar's opening there;
  * the JAW — the lowest opaque row of the head as drawn (its stage region at its scale);
  * the error — how far the jaw sits from the socket compared with the reference (idle frame
    0, stage 0, the pose the head was placed for): + = the head floats above where it should,
    - = it sinks into the coat; and sideways.

Writes `head_<clip>.png` (rows = stages 0-5, columns = frames; cyan + = the head's anchor,
cyan line = its jaw, red line = the socket, red dot = the socket's middle), `head_summary.png`
(the worst cells, larger) and `head_measures.csv`. Reads only; never writes the scene.
"""
import argparse
import csv
import re
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[2]
SCENE = ROOT / "Scenes/PumpKing.tscn"
KIT = ROOT / "Scripts/Protagonists/PumpKing/PumpKing.cs"
CLIPS = ["idle", "walk", "jump", "soul", "stun"]
BG = (196, 196, 200, 255)


# ── the scene ────────────────────────────────────────────────────────────────────────

def res_path(p):
    return ROOT / p.replace("res://", "")


def parse_scene():
    text = SCENE.read_text()
    ext = {m.group(2): res_path(m.group(1)) for m in
           re.finditer(r'\[ext_resource type="Texture2D" path="([^"]+)" id="([^"]+)"\]', text)}
    atlas = {}
    for m in re.finditer(r'\[sub_resource type="AtlasTexture" id="([^"]+)"\]\s*\n'
                         r'atlas = ExtResource\("([^"]+)"\)\s*\nregion = Rect2\(([^)]+)\)', text):
        atlas[m.group(1)] = (m.group(2), tuple(float(v) for v in m.group(3).split(",")))
    clips = {}
    for block in re.split(r'\n(?=\[sub_resource type="Animation")', text):
        name = re.search(r'resource_name = "([^"]+)"', block)
        if not block.startswith('[sub_resource type="Animation"') or not name:
            continue
        tracks = {}
        for t in re.finditer(r'tracks/(\d+)/path = NodePath\("([^"]+)"\)\s*\n'
                             r'(?:tracks/\1/[a-z_]+ = [^\n]*\n)*?tracks/\1/keys = \{(.*?)\n\}', block, re.S):
            body = t.group(3)
            times = [float(v) for v in re.search(r'"times": PackedFloat32Array\(([^)]*)\)', body).group(1).split(",")]
            values = re.search(r'"values": \[(.*)\]', body).group(1)
            tracks[t.group(2)] = (times, values)
        clips[name.group(1)] = tracks

    def node(name, prop):
        m = re.search(r'\[node name="%s"[^\]]*\](.*?)(?=\n\[)' % name, text, re.S)
        v = re.search(r'%s = Vector2\(([^)]+)\)' % prop, m.group(1)) if m else None
        return tuple(float(x) for x in v.group(1).split(",")) if v else None

    return ext, atlas, clips, node("Sprite2D", "scale"), node("NeckHead", "position"), node("NeckHead", "scale")


def parse_kit():
    src = KIT.read_text()
    regions = [tuple(float(v.strip().rstrip("f")) for v in m.group(1).split(",")) for m in
               re.finditer(r"new Rect2\(([\d.f, ]+)\)", src.split("NeckRegions")[1].split("};")[0])]
    scales = [float(v.strip().rstrip("f")) for v in
              re.search(r"HeadScales = \{([^}]+)\}", src).group(1).split(",")]
    return regions, scales


def frames_of(clip, ext, atlas, clips):
    """[(texture id, SpriteFit, NeckSway)] at each texture key (discrete), duplicates kept once."""
    tracks = clips[clip]
    times, values = tracks["Sprite2D:texture"]
    ids = re.findall(r'SubResource\("([^"]+)"\)', values)
    fit_t, fit_v = tracks.get(".:SpriteFit", ([0.0], "1.0"))
    fits = [float(v) for v in fit_v.split(",")]
    sway_t, sway_v = tracks.get(".:NeckSway", ([0.0], "Vector2(0, 0)"))
    sways = [tuple(float(x) for x in v.split(",")) for v in re.findall(r"Vector2\(([^)]+)\)", sway_v)]

    def at(ts, vs, t):
        k = 0
        for i, ti in enumerate(ts):
            if ti <= t + 1e-4:
                k = i
        return vs[k]

    out, seen = [], set()
    for t, rid in zip(times, ids):
        fit, sway = at(fit_t, fits, t), at(sway_t, sways, t)
        key = (rid, fit, sway)
        if key in seen:
            continue
        seen.add(key)
        sheet, region = atlas[rid]
        out.append((t, ext[sheet], region, fit, sway))
    return out


# ── measures ─────────────────────────────────────────────────────────────────────────

def socket_of(frame):
    """The collar's top and middle on a body frame, in the frame's pixels (None if not found).
    The top of the silhouette in the middle 40 % of the frame's width; its middle is the centre
    of the opaque run 6 px below that top."""
    w, h = frame.size
    a = frame.getchannel("A").load()
    x0, x1 = int(w * 0.30), int(w * 0.70)
    for y in range(h):
        row = [x for x in range(x0, x1) if a[x, y] > 127]
        if len(row) >= max(4, w // 64):
            yy = min(h - 1, y + max(3, h // 40))
            run = [x for x in range(x0, x1) if a[x, yy] > 127]
            return y, (min(run) + max(run)) / 2 if run else sum(row) / len(row)
    return None


def head_box(head_sheet, region):
    x, y, w, h = (int(v) for v in region)
    crop = head_sheet.crop((x, y, x + w, y + h))
    l, t, r, b = crop.getchannel("A").point(lambda v: 255 if v > 127 else 0).getbbox()
    return crop, (l, t, r, b)


def collar_match(frame, fit, template):
    """Where idle frame 0's collar box is found again on this frame (the rule addclip.py's
    `sway` uses for the stun loop): the frame scaled to the reference sheet's pixels by its
    SpriteFit and centred on the reference frame, the shift with the least colour difference
    where both are opaque. Returns (dx, dy, cost) in reference pixels, or None."""
    patch, (x0, y0, x1, y1), ref_size = template
    if abs(fit - 1.0) > 1e-3:
        frame = frame.resize((round(frame.width * fit), round(frame.height * fit)), Image.LANCZOS)
    arr = np.asarray(frame, dtype=np.float32)
    ox, oy = (arr.shape[1] - ref_size[0]) / 2, (arr.shape[0] - ref_size[1]) / 2
    solid = patch[..., 3] > 127
    best = None
    radius = 36
    for dy in range(-radius, radius + 1, 2):
        for dx in range(-radius, radius + 1, 2):
            ya, xa = int(round(y0 + dy + oy)), int(round(x0 + dx + ox))
            if ya < 0 or xa < 0 or ya + patch.shape[0] > arr.shape[0] or xa + patch.shape[1] > arr.shape[1]:
                continue
            there = arr[ya:ya + patch.shape[0], xa:xa + patch.shape[1]]
            both = solid & (there[..., 3] > 127)
            if both.sum() < 0.75 * solid.sum():
                continue
            cost = float(np.abs(there[..., :3] - patch[..., :3]).sum(-1)[both].mean()) + 255.0 * (1 - both.sum() / solid.sum())
            if best is None or cost < best[2]:
                best = (dx, dy, cost)
    return best


# ── drawing ──────────────────────────────────────────────────────────────────────────

def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", default=str(ROOT / "Docs/_handoff/pumpking"))
    ap.add_argument("--zoom", type=float, default=1.0, help="sheet pixels per world pixel")
    ap.add_argument("--cells", default="", help="clip:frame:stage,... -> only head_summary.png, these cells in a row")
    args = ap.parse_args()
    picked = [tuple(c.split(":")) for c in args.cells.split(",") if c]
    picked = [(c, int(f), int(st)) for c, f, st in picked]
    chosen = {}
    out = Path(args.out)
    out.mkdir(parents=True, exist_ok=True)

    ext, atlas, clips, sprite_scale, neck_pos, neck_scale = parse_scene()
    regions, scales = parse_kit()
    head_sheet = Image.open(ext[atlas["125"][0]] if "125" in atlas else
                            ROOT / "Assets/Sprites/Protagonists/PumpKing/Pump_head/pump_head_static_final.png").convert("RGBA")
    heads = [head_box(head_sheet, r) for r in regions]
    rest = sprite_scale[0]
    z = args.zoom
    try:
        font = ImageFont.truetype("/System/Library/Fonts/Supplemental/Arial.ttf", max(10, int(11 * z)))
    except OSError:
        font = ImageFont.load_default()

    # The world box every cell shows: wide enough for the biggest head, tall enough for the
    # biggest head over the body's feet.
    left, right, top, bottom = -80, 80, -175, 70
    cw, ch = int((right - left) * z), int((bottom - top) * z) + 16
    cache = {}
    rows = []

    def world_to_cell(x, y):
        return (x - left) * z, (y - top) * z + 14

    idle0 = frames_of("idle", ext, atlas, clips)[0]
    f0img = Image.open(idle0[1]).convert("RGBA")
    rx, ry, rw, rh = (int(v) for v in idle0[2])
    f0 = f0img.crop((rx, ry, rx + rw, ry + rh))
    s0 = socket_of(f0)
    box = (int(s0[1] - 30), int(s0[0] - 2), int(s0[1] + 30), int(s0[0] + 26))
    template = (np.asarray(f0, dtype=np.float32)[box[1]:box[3], box[0]:box[2]], box, (rw, rh))
    sock_ref = ((s0[1] - rw / 2) * rest, (s0[0] - rh / 2) * rest)

    ref = None
    for clip in CLIPS:
        if clip not in clips:
            continue
        frames = frames_of(clip, ext, atlas, clips)
        sheet = Image.new("RGBA", (cw * len(frames), ch * len(scales) + 18), BG)
        d = ImageDraw.Draw(sheet)
        d.text((4, 2), f"{clip}: rows = head stage 0-5 (pumps), columns = frames; "
                       f"+ anchor, cyan = jaw, red = collar socket; numbers = jaw error vs idle-0 stage-0 (px, +float / -sink, sideways)",
               fill=(20, 20, 20, 255), font=font)
        for fi, (t, path, region, fit, sway) in enumerate(frames):
            if path not in cache:
                cache[path] = Image.open(path).convert("RGBA")
            x, y, w, h = (int(v) for v in region)
            frame = cache[path].crop((x, y, x + w, y + h))
            body_scale = rest * fit
            sock = socket_of(frame)
            sock_w, how = None, "silhouette"
            m = collar_match(frame, fit, template)
            if m and m[2] < 60:
                sock_w, how = (sock_ref[0] + m[0] * rest, sock_ref[1] + m[1] * rest), "match"
            elif sock:
                sock_w = ((sock[1] - w / 2) * body_scale, (sock[0] - h / 2) * body_scale)
            anchor = (neck_pos[0] + sway[0] * rest, neck_pos[1] + sway[1] * rest)
            for si, s in enumerate(scales):
                cell = Image.new("RGBA", (cw, ch), BG)
                cd = ImageDraw.Draw(cell)
                bw, bh = int(w * body_scale * z), int(h * body_scale * z)
                body = frame.resize((max(1, bw), max(1, bh)), Image.LANCZOS)
                bx, by = world_to_cell(-w * body_scale / 2, -h * body_scale / 2)
                cell.alpha_composite(body, (int(round(bx)), int(round(by))))
                crop, (hl, ht, hr, hb) = heads[si]
                hs = neck_scale[0] * s
                hw, hh = int(crop.width * hs * z), int(crop.height * hs * z)
                head = crop.resize((max(1, hw), max(1, hh)), Image.LANCZOS)
                hx, hy = world_to_cell(anchor[0] - crop.width * hs / 2, anchor[1] - crop.height * hs / 2)
                cell.alpha_composite(head, (int(round(hx)), int(round(hy))))
                jaw_y = anchor[1] + (hb - crop.height / 2) * hs
                jaw_x = anchor[0] + ((hl + hr) / 2 - crop.width / 2) * hs
                ax, ay = world_to_cell(*anchor)
                cd.line([(ax - 4 * z, ay), (ax + 4 * z, ay)], fill=(0, 200, 255, 255), width=1)
                cd.line([(ax, ay - 4 * z), (ax, ay + 4 * z)], fill=(0, 200, 255, 255), width=1)
                jx, jy = world_to_cell(jaw_x, jaw_y)
                cd.line([(jx - 22 * z, jy), (jx + 22 * z, jy)], fill=(0, 200, 255, 255), width=max(1, int(z)))
                err = None
                if sock_w:
                    sx, sy = world_to_cell(*sock_w)
                    cd.line([(sx - 26 * z, sy), (sx + 26 * z, sy)], fill=(230, 30, 40, 255), width=max(1, int(z)))
                    cd.ellipse([sx - 2.5 * z, sy - 2.5 * z, sx + 2.5 * z, sy + 2.5 * z], fill=(230, 30, 40, 255))
                    gap_y, gap_x = sock_w[1] - jaw_y, sock_w[0] - jaw_x
                    if ref is None:
                        ref = (gap_y, gap_x)        # idle frame 0, stage 0: the placed pose
                    err = (gap_y - ref[0], gap_x - ref[1])
                    tint = (20, 110, 20, 255) if abs(err[0]) <= 3 and abs(err[1]) <= 3 else \
                        (170, 110, 0, 255) if abs(err[0]) <= 8 and abs(err[1]) <= 8 else (200, 20, 20, 255)
                    cd.text((3, 1), f"{err[0]:+.0f} / {err[1]:+.0f}", fill=tint, font=font)
                cd.text((cw - 42 * z, 1), f"f{fi} s{si}{'' if how == 'match' else '?'}", fill=(60, 60, 60, 255), font=font)
                if (clip, fi, si) in picked:
                    chosen[(clip, fi, si)] = cell.copy()
                    ImageDraw.Draw(chosen[(clip, fi, si)]).text((3, ch - 14 * z), f"{clip} f{fi} stage {si}", fill=(20, 20, 20, 255), font=font)
                sheet.alpha_composite(cell, (fi * cw, 18 + si * ch))
                rows.append(dict(clip=clip, frame=fi, time=t, stage=si, scale=s, fit=fit,
                                 sway_x=sway[0], sway_y=sway[1],
                                 anchor_x=round(anchor[0], 1), anchor_y=round(anchor[1], 1),
                                 jaw_y=round(jaw_y, 1),
                                 socket_x=round(sock_w[0], 1) if sock_w else "", socket_y=round(sock_w[1], 1) if sock_w else "",
                                 float_px=round(err[0], 1) if err else "", side_px=round(err[1], 1) if err else "",
                                 socket_by=how, match_cost=round(m[2], 1) if m else ""))
        for c in range(1, len(frames)):
            d.line([(c * cw, 18), (c * cw, sheet.height)], fill=(150, 150, 155, 255))
        if picked:
            continue
        sheet.convert("RGB").quantize(colors=96, method=Image.Quantize.MEDIANCUT).save(out / f"head_{clip}.png", optimize=True)
        print(f"{clip}: {len(frames)} frames -> {out / f'head_{clip}.png'}")

    if picked:
        strip = Image.new("RGBA", (cw * len(picked), ch), BG)
        for i, k in enumerate(picked):
            if k in chosen:
                strip.alpha_composite(chosen[k], (i * cw, 0))
        strip.convert("RGB").save(out / "head_summary.png", optimize=True)
        print(f"summary -> {out / 'head_summary.png'}")
        return

    with open(out / "head_measures.csv", "w", newline="") as f:
        wr = csv.DictWriter(f, fieldnames=list(rows[0].keys()))
        wr.writeheader()
        wr.writerows(rows)
    print(f"{len(rows)} cells -> {out / 'head_measures.csv'}")


if __name__ == "__main__":
    main()
