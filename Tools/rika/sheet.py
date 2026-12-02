#!/usr/bin/env python3
"""What Rika's API leaves to the caller: the picture going in and the sheet coming out.

Going in (`build_references`): Rika wants an opaque PNG at exactly the size it will
animate (`pixel_size`, 256 x 256 at most), the character facing right, on one flat colour.
The web app paints that colour under a transparent sprite itself (dark teal by default,
which is a colour Pixolotl wears); the API does not, so this tool does it, with a colour
measured to be far from every colour of the character.

Coming out (`build_clip`): one PNG sheet, still on the flat colour. The web app's Player
removes it in the browser; here it is keyed per frame (what the border reaches, then what
is plainly the key colour anywhere), the frames are cut, optionally trimmed to a loop, and
written as the game's sheet (4 columns, like her older sheets) with a record beside it.

    /opt/homebrew/bin/python3 Tools/rika/sheet.py refs pixolotl hurt       # only build the reference
    /opt/homebrew/bin/python3 Tools/rika/sheet.py build pixolotl hurt      # raw sheet -> game sheet
    /opt/homebrew/bin/python3 Tools/rika/sheet.py build pixolotl --all
    /opt/homebrew/bin/python3 Tools/rika/sheet.py show pixolotl hurt       # contact sheet + GIF

Sizes, colours, tolerances, frame rates and which take is used are all data in the job
file; nothing here knows a character or a pixel size.
"""

from __future__ import annotations

import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

HERE = Path(__file__).resolve().parent
REPO = HERE.parent.parent

RESAMPLE = {"lanczos": Image.LANCZOS, "nearest": Image.NEAREST, "bicubic": Image.BICUBIC, "box": Image.BOX}


def colour(text: str) -> tuple[int, int, int]:
    text = text.lstrip("#")
    return int(text[0:2], 16), int(text[2:4], 16), int(text[4:6], 16)


def load_jobs(character: str) -> dict:
    return json.loads((HERE / "jobs" / f"{character}.json").read_text(encoding="utf-8"))


def job_of(spec: dict, name: str) -> dict:
    """A job with the file's defaults under it (one level deep for the nested tables)."""
    base = spec.get("defaults", {})
    own = spec["jobs"][name]
    out = {**base, **own}
    for table in ("params", "reference", "post", "clip"):
        out[table] = {**base.get(table, {}), **own.get(table, {})}
    if own.get("own_params"):                 # another endpoint: its parameters are not V2's
        out["params"] = dict(own["params"])
    # A prompt is written once per character and once per action: "{who} ...the action... {close}".
    out["params"]["prompt"] = out["params"]["prompt"].format(**spec.get("prompt_parts", {}))
    return out


def raw_dir(spec: dict, name: str) -> Path:
    """Where a job's raw sheets, references and frames live. A test job names its own folder."""
    template = spec["jobs"][name].get("raw_dir", spec["raw_dir"])
    return REPO / template.format(job=name, Job=name.capitalize())


def clip_path(spec: dict, name: str) -> Path:
    template = spec["jobs"][name].get("clip_path", spec["clip_path"])
    return REPO / template.format(job=name, Job=name.capitalize())


# ── going in ───────────────────────────────────────────────────────────────────────────
def _alpha_box(rgba: np.ndarray, threshold: int) -> tuple[int, int, int, int]:
    ys, xs = np.where(rgba[..., 3] >= threshold)
    return int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1


def reference_image(ref: dict, source: str | None = None) -> Image.Image:
    """One still, cut to the character, scaled to `character_height`, set on the key colour.

    `source` may name a cell of a sheet: {"sheet": path, "cell": [w, h], "index": n}
    (`"as_is": true` when it is already at size), or a cell of a raw Rika sheet:
    {"raw": path, "cell": [w, h], "index": n}, which is sent exactly as it came back.
    """
    src = source if source is not None else ref["source"]
    if isinstance(src, dict) and "raw" in src:
        # A frame of an earlier Rika sheet, still on its key colour: the way to start a clip
        # from a pose the character has no still of (a dazed face, a swimming body).
        sheet = Image.open(REPO / src["raw"]).convert("RGB")
        cw, ch = src["cell"]
        cols = sheet.width // cw
        cell = sheet.crop(((src["index"] % cols) * cw, (src["index"] // cols) * ch,
                           (src["index"] % cols + 1) * cw, (src["index"] // cols + 1) * ch))
        if list(cell.size) != list(ref["canvas"]):
            raise ValueError(f"raw cell is {cell.size}, the canvas is {ref['canvas']}")
        return cell
    if isinstance(src, dict):
        sheet = Image.open(REPO / src["sheet"]).convert("RGBA")
        cw, ch = src["cell"]
        col, row = src["index"] % (sheet.width // cw), src["index"] // (sheet.width // cw)
        img = sheet.crop((col * cw, row * ch, (col + 1) * cw, (row + 1) * ch))
        as_is = src.get("as_is", False)
    else:
        img = Image.open(REPO / src).convert("RGBA")
        as_is = False
    canvas_w, canvas_h = ref["canvas"]
    bg = colour(ref["background"])
    cut = ref.get("alpha_threshold", 128)
    if as_is:
        out = Image.new("RGBA", (canvas_w, canvas_h), bg + (255,))
        hard = np.array(img)
        hard[..., 3] = np.where(hard[..., 3] >= cut, 255, 0)
        img = Image.fromarray(hard)
        out.paste(img, ((canvas_w - img.width) // 2, (canvas_h - img.height) // 2), img)
        return out.convert("RGB")
    box = _alpha_box(np.array(img), cut)
    img = img.crop(box)
    scale = ref["character_height"] / img.height
    size = (max(1, round(img.width * scale)), max(1, round(img.height * scale)))
    # Premultiply before scaling so no colour from the transparent surround leaks into the edge.
    arr = np.array(img).astype(np.float32)
    arr[..., :3] *= arr[..., 3:4] / 255.0
    small = Image.fromarray(arr.astype(np.uint8), "RGBA").resize(size, RESAMPLE[ref.get("resample", "lanczos")])
    arr = np.array(small).astype(np.float32)
    alpha = arr[..., 3:4]
    arr[..., :3] = np.where(alpha > 0, arr[..., :3] * 255.0 / np.maximum(alpha, 1.0), 0)
    arr = np.clip(arr, 0, 255)
    arr[..., 3] = np.where(arr[..., 3] >= cut, 255, 0)  # a hard edge: no blend with the key colour
    small = Image.fromarray(arr.astype(np.uint8), "RGBA")
    if ref.get("flip"):
        small = small.transpose(Image.FLIP_LEFT_RIGHT)
    ax, ay = ref.get("anchor", [0.5, 0.5])
    x = round(canvas_w * ax - small.width / 2)
    y = round(canvas_h * ay - small.height / 2)
    out = Image.new("RGBA", (canvas_w, canvas_h), bg + (255,))
    out.paste(small, (x, y), small)
    return out.convert("RGB")


def build_references(spec: dict, j: dict, out_dir: Path, stem: str) -> list[Path]:
    """The 1–3 PNGs a job sends, in Rika's order: start, [middle], [end].

    `"end": "start"` asks for a loop (the web app's LOOP button does the same thing).
    """
    name = j.get("_name")
    ref = {**spec.get("defaults", {}).get("reference", {}), **j.get("reference", {})}
    params = {**spec.get("defaults", {}).get("params", {}), **j.get("params", {})}
    out_dir.mkdir(parents=True, exist_ok=True)
    paths = []
    start = reference_image(ref)
    p = out_dir / f"{stem}_start.png"
    start.save(p)
    paths.append(p)
    for slot, flag in (("mid", "use_mid_image"), ("end", "use_end_image")):
        want = ref.get(slot)
        if bool(want) != bool(params.get(flag, False)):
            raise ValueError(f"{name or stem}: reference.{slot} and params.{flag} must agree")
        if not want:
            continue
        img = start if want == "start" else reference_image(ref, want)
        p = out_dir / f"{stem}_{slot}.png"
        img.save(p)
        paths.append(p)
    return paths


# ── coming out ─────────────────────────────────────────────────────────────────────────
def _reach(candidate: np.ndarray) -> np.ndarray:
    """The part of `candidate` connected to the frame's border (4-neighbour flood)."""
    reach = np.zeros_like(candidate)
    reach[0, :], reach[-1, :], reach[:, 0], reach[:, -1] = candidate[0, :], candidate[-1, :], candidate[:, 0], candidate[:, -1]
    while True:
        grown = reach.copy()
        grown[1:, :] |= reach[:-1, :]
        grown[:-1, :] |= reach[1:, :]
        grown[:, 1:] |= reach[:, :-1]
        grown[:, :-1] |= reach[:, 1:]
        grown &= candidate
        if (grown == reach).all():
            return reach
        reach = grown


def _labels(mask: np.ndarray) -> list[np.ndarray]:
    """Connected pieces of a mask (8-neighbour), largest first. Small frames: plain flood."""
    left = mask.copy()
    pieces = []
    while left.any():
        y, x = np.argwhere(left)[0]
        piece = np.zeros_like(mask)
        piece[y, x] = True
        while True:
            grown = piece.copy()
            grown[1:, :] |= piece[:-1, :]
            grown[:-1, :] |= piece[1:, :]
            grown[:, 1:] |= piece[:, :-1]
            grown[:, :-1] |= piece[:, 1:]
            grown[1:, 1:] |= piece[:-1, :-1]
            grown[:-1, :-1] |= piece[1:, 1:]
            grown[1:, :-1] |= piece[:-1, 1:]
            grown[:-1, 1:] |= piece[1:, :-1]
            grown &= mask
            if (grown == piece).all():
                break
            piece = grown
        pieces.append(piece)
        left &= ~piece
    return sorted(pieces, key=lambda p: -int(p.sum()))


def key_frame(rgb: np.ndarray, post: dict) -> np.ndarray:
    """RGB frame on the key colour -> RGBA with a hard edge.

    `tolerance`: how far (RGB distance) from the frame's own ground colour still counts as
    ground when the border can reach it. `global_tolerance`: the tighter distance at which a
    pixel is ground wherever it is (the holes between arm and body). `fringe`: edge pixels
    that are a blend of the key colour and the outline are cut this many pixels deep when
    their key-colour share is above `fringe_share`. `speck`: loose pieces smaller than this
    many pixels are dropped (0 keeps everything). `key_excess`: see below.
    """
    key = np.array(colour(post["background"]), dtype=np.float32)
    f = rgb.astype(np.float32)
    border = np.concatenate([f[0, :], f[-1, :], f[:, 0], f[:, -1]])
    ground = np.median(border, axis=0)
    if np.linalg.norm(ground - key) > post.get("ground_drift", 80):
        ground = key  # the character covers the border: trust the colour that was sent
    dist = np.sqrt(((f - ground) ** 2).sum(-1))
    out = _reach(dist < post["tolerance"]) | (dist < post.get("global_tolerance", 0))
    excess = post.get("key_excess")
    if excess:
        # The key colour's family, whatever its brightness: how far the key's strong channels
        # stand above its weak ones (blue key: B - max(R, G)). The model's own shading of the
        # ground, and anything it paints in the ground's colour, falls here. Only what touches
        # the removed ground goes, so a blue-ish detail inside the body is safe.
        hi = [i for i in range(3) if key[i] >= 128]
        lo = [i for i in range(3) if key[i] < 128]
        lean = f[..., hi].min(-1) - f[..., lo].max(-1)
        family = lean > excess
        if post.get("key_excess_global"):
            # A hole the border cannot reach (between an earring and the neck) still shows the
            # ground; far enough into the key's family it cannot be the character anywhere.
            out |= lean > post["key_excess_global"]
        seed = out.copy()
        grown = seed | family
        # flood from the removed ground through the family
        reach = seed
        while True:
            more = reach.copy()
            more[1:, :] |= reach[:-1, :]
            more[:-1, :] |= reach[1:, :]
            more[:, 1:] |= reach[:, :-1]
            more[:, :-1] |= reach[:, 1:]
            more &= grown
            if (more == reach).all():
                break
            reach = more
        out = reach
    cut = post.get("cut_family")
    if cut:
        # A colour family that is none of the character's anywhere, cut wherever it is, at
        # any brightness. PumpKing's older sheets carry the website's dark teal ground in a
        # gap between coat and arm; Rika grew it into a bright cyan patch, which is ground.
        c = np.array(colour(cut["colour"]), dtype=np.float32)
        hi = [i for i in range(3) if c[i] >= 128]
        lo = [i for i in range(3) if c[i] < 128]
        out |= (f[..., hi].min(-1) - f[..., lo].max(-1)) > cut["excess"]
    for _ in range(int(post.get("fringe", 0))):
        # A pixel on the edge whose colour leans toward the key colour is a blend: cut it.
        solid = ~out
        edge = solid.copy()
        edge[1:, :] &= solid[:-1, :]
        edge[:-1, :] &= solid[1:, :]
        edge[:, 1:] &= solid[:, :-1]
        edge[:, :-1] &= solid[:, 1:]
        rim = solid & ~edge
        out |= rim & (dist < post.get("fringe_tolerance", post["tolerance"] * 1.6))
    alpha = np.where(out, 0, 255).astype(np.uint8)
    speck = int(post.get("speck", 0))
    if speck > 0 or post.get("main_only"):
        # `main_only`: nothing but the body survives - for a take where the model painted
        # sparkles or dust around her that no colour rule can tell from her own cream.
        pieces = _labels(alpha > 0)
        for piece in pieces[1:]:
            if post.get("main_only") or piece.sum() < speck:
                alpha[piece] = 0
    rgba = np.dstack([rgb, alpha])
    rgba[alpha == 0, :3] = 0
    return rgba


def cut_frames(raw: Image.Image, frame: tuple[int, int], count: int | None) -> list[np.ndarray]:
    fw, fh = frame
    cols, rows = raw.width // fw, raw.height // fh
    arr = np.array(raw.convert("RGB"))
    cells = [arr[r * fh:(r + 1) * fh, c * fw:(c + 1) * fw] for r in range(rows) for c in range(cols)]
    return cells[:count] if count else cells


def best_loop(frames: list[np.ndarray], lo: int, min_len: int) -> tuple[int, int, float]:
    """The run [a, b] (inclusive) whose frame after `b` looks most like frame `a`.

    A clip made from a standing start has a lead-in before the cycle; this finds the cycle.
    """
    small = [np.array(Image.fromarray(f).convert("RGBA").resize((64, 64), Image.BOX)).astype(np.float32) for f in frames]
    best = (lo, len(frames) - 1, float("inf"))
    for a in range(lo, len(frames) - min_len + 1):
        for b in range(a + min_len - 1, len(frames)):
            # closing the loop means b -> a must look like one ordinary step
            step = np.abs(small[b] - small[a]).mean()
            usual = np.mean([np.abs(small[i + 1] - small[i]).mean() for i in range(a, b)])
            score = step / max(usual, 1e-6)
            if score < best[2]:
                best = (a, b, score)
    return best


def write_sheet(frames: list[np.ndarray], columns: int, dest: Path) -> tuple[int, int]:
    fh, fw = frames[0].shape[:2]
    rows = -(-len(frames) // columns)
    sheet = Image.new("RGBA", (columns * fw, rows * fh), (0, 0, 0, 0))
    for i, f in enumerate(frames):
        sheet.paste(Image.fromarray(f, "RGBA"), ((i % columns) * fw, (i // columns) * fh))
    dest.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(dest, optimize=True)
    return sheet.size


def build_clip(character: str, name: str) -> dict:
    """Raw sheet (the take named by the job's `use`) -> keyed frames, game sheet, record."""
    spec = load_jobs(character)
    j = job_of(spec, name)
    take = j.get("use")
    # `raw_stem`: a take made outside this tool (the owner's own, in Rika's web app) that
    # several clips are cut from - an intro, a loop and an outro of one sheet.
    stem = j.get("raw_stem") or (name if not take else f"{name}_{take}")
    rdir = raw_dir(spec, name)
    raw_png = rdir / f"{stem}.png"
    if not raw_png.exists():
        raise FileNotFoundError(f"{raw_png.relative_to(REPO)}: run `rika.py run {character} {name}` first")
    call = json.loads((rdir / f"{stem}.json").read_text(encoding="utf-8"))
    post = {"background": j["reference"]["background"], **j["post"]}
    clip = j["clip"]
    px = j["params"]["pixel_size"]
    frame = (px["x"], px["y"]) if isinstance(px, dict) else (int(px), int(px))
    raw = Image.open(raw_png)
    cells = cut_frames(raw, frame, j["params"].get("output_frames"))
    keyed = [key_frame(c, post) for c in cells]
    # A stray the model painted (a gust, a spark) that no colour rule can tell from the
    # character is rubbed out by hand: {"<frame>": [[x0, y0, x1, y1], ...]} in frame pixels.
    for index, boxes in (post.get("erase") or {}).items():
        for x0, y0, x1, y1 in boxes:
            keyed[int(index)][y0:y1, x0:x1] = 0

    order = list(range(len(keyed)))
    if clip.get("frames"):                     # an explicit pick: [first, last] or a list
        pick = clip["frames"]
        order = list(range(pick[0], pick[1] + 1)) if len(pick) == 2 and clip.get("range", True) else list(pick)
    loop_note = None
    if clip.get("auto_loop"):
        a, b, score = best_loop(keyed, clip["auto_loop"].get("from", 0), clip["auto_loop"].get("min", 6))
        loop_note = {"first": a, "last": b, "seam_score": round(score, 3)}

    out_png = clip_path(spec, name)
    frames_dir = rdir / "frames"
    frames_dir.mkdir(parents=True, exist_ok=True)
    for old in frames_dir.glob(f"{name}_*.png"):
        old.unlink()
    for i, src in enumerate(order):
        Image.fromarray(keyed[src], "RGBA").save(frames_dir / f"{name}_{i:02d}.png", optimize=True)
    size = write_sheet([keyed[i] for i in order], clip.get("columns", 4), out_png)

    boxes = [_alpha_box(keyed[i], 1) for i in order]
    record = {
        "character": spec["character"], "clip": name, "sheet": out_png.name,
        "frame": list(frame), "columns": clip.get("columns", 4), "frames": len(order), "sheet_size": list(size),
        "fps": clip.get("fps", 12), "loop": clip.get("loop", False),
        "loop_from": clip.get("loop_from"), "ping_pong": clip.get("ping_pong", False),
        "auto_loop": loop_note,
        "source_frames": order,
        "character_height_px": j["reference"]["character_height"],
        "scale_note": spec.get("scale_note"),
        "content_box": [min(b[0] for b in boxes), min(b[1] for b in boxes), max(b[2] for b in boxes), max(b[3] for b in boxes)],
        "rika": {
            "endpoint": call["endpoint"], "gen_id": call["result"]["gen_id"], "take": take,
            "made": call["result"].get("created_at"), "seconds": call.get("seconds"),
            "credits": call["credits"]["spent"], "params": call["request"]["params"],
            "output_params": call["result"].get("output_params"),
            "raw": str((rdir / f"{stem}.png").relative_to(out_png.parent)),
        },
        "reference": j["reference"], "post": post,
    }
    out_png.with_suffix(".json").write_text(json.dumps(record, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    print(f"{name}: {len(order)} frames {frame[0]}x{frame[1]} -> {out_png.relative_to(REPO)} {size}"
          + (f"  best loop {loop_note}" if loop_note else ""))
    return record


# ── showing ────────────────────────────────────────────────────────────────────────────
GROUND = (112, 116, 124)      # the neutral ground of every preview
GROUND_ALT = (120, 124, 132)


def _checker(w: int, h: int, cell: int = 16) -> Image.Image:
    img = Image.new("RGB", (w, h), GROUND)
    d = ImageDraw.Draw(img)
    for y in range(0, h, cell):
        for x in range(0, w, cell):
            if (x // cell + y // cell) % 2:
                d.rectangle([x, y, x + cell - 1, y + cell - 1], fill=GROUND_ALT)
    return img


def load_clip_frames(png: Path, frame: tuple[int, int], count: int | None = None) -> list[Image.Image]:
    sheet = Image.open(png).convert("RGBA")
    fw, fh = frame
    out = []
    for r in range(sheet.height // fh):
        for c in range(sheet.width // fw):
            cell = sheet.crop((c * fw, r * fh, (c + 1) * fw, (r + 1) * fh))
            if cell.getchannel("A").getextrema()[1] > 0:
                out.append(cell)
    return out[:count] if count else out


def contact_sheet(frames: list[Image.Image], title: str, dest: Path, columns: int = 8, zoom: float = 1.0) -> Path:
    fw, fh = frames[0].size
    cw, ch = round(fw * zoom), round(fh * zoom)
    rows = -(-len(frames) // columns)
    pad, head = 6, 30
    sheet = Image.new("RGB", (columns * (cw + pad) + pad, head + rows * (ch + pad) + pad), (58, 60, 66))
    d = ImageDraw.Draw(sheet)
    d.text((pad + 2, 9), title, fill=(240, 240, 240))
    for i, f in enumerate(frames):
        x = pad + (i % columns) * (cw + pad)
        y = head + (i // columns) * (ch + pad)
        tile = _checker(cw, ch)
        g = f.resize((cw, ch), Image.NEAREST if zoom >= 1 else Image.LANCZOS) if zoom != 1 else f
        tile.paste(g, (0, 0), g)
        sheet.paste(tile, (x, y))
        d.text((x + 4, y + 3), str(i), fill=(255, 255, 255))
    dest.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(dest, optimize=True)
    return dest


def side_by_side_gif(panels: list[dict], dest: Path, fps: float = 12.0, zoom: float = 1.0, seconds: float | None = None) -> Path:
    """Moving preview on the neutral ground. Each panel: {frames, label, fps?, scale?, ping_pong?, loop_from?}.

    Panels keep their own frame rate; the GIF runs at `fps` and each panel shows the frame
    its own clock is on, so an existing 16-frame clip and a new 24-frame clip stay honest.
    """
    cell = max(max(p["frames"][0].size) * p.get("scale", 1.0) for p in panels)
    cw = ch = round(cell * zoom)
    pad, head = 10, 26
    width = len(panels) * (cw + pad) + pad
    height = head + ch + pad

    def sequence(p: dict) -> list[int]:
        n = len(p["frames"])
        lead = list(range(n))
        a = p.get("loop_from", 0) or 0
        if p.get("ping_pong"):
            return lead + list(range(n - 2, a, -1))
        if a:                                  # a lead-in played once, then the cycle
            return lead + list(range(a, n)) * p.get("cycles", 3)
        return lead

    seqs = [sequence(p) for p in panels]
    durations = [len(s) / p.get("fps", fps) for s, p in zip(seqs, panels)]
    total = seconds or max(durations)
    count = max(1, round(total * fps))
    out = []
    for k in range(count):
        t = k / fps
        img = Image.new("RGB", (width, height), (58, 60, 66))
        d = ImageDraw.Draw(img)
        for n, (p, seq) in enumerate(zip(panels, seqs)):
            x = pad + n * (cw + pad)
            tile = _checker(cw, ch)
            step = int(t * p.get("fps", fps))
            idx = seq[step % len(seq)] if p.get("repeat", True) else seq[min(step, len(seq) - 1)]
            f = p["frames"][idx]
            s = p.get("scale", 1.0) * zoom
            if s != 1.0:
                f = f.resize((round(f.width * s), round(f.height * s)), Image.LANCZOS)
            tile.paste(f, ((cw - f.width) // 2 + round(p.get("dx", 0) * zoom), (ch - f.height) // 2 + round(p.get("dy", 0) * zoom)), f)
            img.paste(tile, (x, head))
            d.text((x + 2, 7), p["label"], fill=(240, 240, 240))
        out.append(img)
    # One palette for the whole GIF, or the colours shimmer from frame to frame.
    strip = Image.new("RGB", (width, height * min(len(out), 12)))
    for i, img in enumerate(out[:: max(1, len(out) // 12)][:12]):
        strip.paste(img, (0, i * height))
    palette = strip.quantize(colors=255, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)
    pal = [im.quantize(palette=palette, dither=Image.Dither.NONE) for im in out]
    dest.parent.mkdir(parents=True, exist_ok=True)
    pal[0].save(dest, save_all=True, append_images=pal[1:], duration=round(1000 / fps), loop=0, optimize=False, disposal=1)
    return dest


def show_clip(character: str, name: str) -> list[Path]:
    """The two pictures a person judges a clip by: every frame, and the clip moving beside
    one of the character's older clips at the same body size."""
    spec = load_jobs(character)
    j = job_of(spec, name)
    png = clip_path(spec, name)
    rec = json.loads(png.with_suffix(".json").read_text(encoding="utf-8"))
    frames = load_clip_frames(png, tuple(rec["frame"]), rec["frames"])
    out_dir = REPO / spec["show_dir"]
    title = f"{spec['character']} / {name}: {rec['frames']} frames, {rec['frame'][0]} x {rec['frame'][1]}, {rec['fps']} fps" \
            + (", loops" if rec["loop"] else ", plays once") + f"  (Rika {rec['rika']['endpoint']}, job {rec['rika']['gen_id'][:8]})"
    made = [contact_sheet(frames, title, out_dir / f"{name}_frames.png", columns=spec.get("show_columns", 8))]
    cmp_spec = spec["compare"]
    old = load_clip_frames(REPO / cmp_spec["sheet"], tuple(cmp_spec["cell"]))
    grow = cmp_spec["character_height"] / rec["character_height_px"]   # show both at one body size
    panels = [
        {"frames": old, "label": cmp_spec["label"], "fps": cmp_spec["fps"]},
        {"frames": frames, "label": f"new: {name} (Rika)", "fps": rec["fps"], "scale": grow,
         "ping_pong": rec.get("ping_pong", False), "loop_from": rec.get("loop_from") or 0},
    ]
    length = None
    if rec["loop"] and not rec.get("loop_from"):
        # Whole cycles of the new clip, so the GIF's own wrap is not mistaken for a bad seam;
        # the older clip beside it is nudged to a whole number of its cycles too.
        period = len(frames) / rec["fps"]
        length = period * max(1, -(-2.0 // period))
        old_period = len(old) / cmp_spec["fps"]
        panels[0]["fps"] = len(old) * max(1, round(length / old_period)) / length
    if not rec["loop"]:
        length = max(len(frames) / rec["fps"] + 0.6, 2.0)                # a beat on the last frame, then again
        panels[1]["repeat"] = False
    made.append(side_by_side_gif(panels, out_dir / f"{name}.gif", fps=spec.get("show_fps", 12), seconds=length))
    for p in made:
        print("  " + str(p.relative_to(REPO)))
    return made


def main(argv: list[str]) -> int:
    if len(argv) < 3 or argv[1] in ("-h", "--help"):
        print(__doc__)
        return 0
    cmd, character = argv[1], argv[2]
    spec = load_jobs(character)
    names = list(spec["jobs"]) if "--all" in argv[3:] else [a for a in argv[3:] if not a.startswith("--")]
    for name in names:
        j = job_of(spec, name)
        if cmd == "refs":
            paths = build_references(spec, {**spec["jobs"][name], "_name": name}, raw_dir(spec, name) / "_refs", name)
            print(name, [str(p.relative_to(REPO)) for p in paths])
        elif cmd == "build":
            build_clip(character, name)
        elif cmd == "show":
            show_clip(character, name)
        else:
            print("unknown command", cmd, file=sys.stderr)
            return 1
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
