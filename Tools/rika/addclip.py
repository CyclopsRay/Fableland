#!/opt/homebrew/bin/python3
"""A Rika clip, added to a fighter whose AnimationPlayer library is written by hand.

    addclip.py build <character> <job>   write the clip into the fighter's scene
    addclip.py check <character> <job>   exit 1 if the scene is not what `build` would write
    addclip.py sway <character> <job>    print the collar's place on every frame (a `neck` job)

`animator.py` writes a whole library from data (Pixolotl). PumpKing's and Sifu Pangda's were
written by hand, as Unity's were ported; this adds one clip to such a library and leaves the
rest of the scene as it found it. What it writes is the job's `scene` table in
`jobs/<character>.json`, and nothing else:

  * the clip's sheet (one ext_resource) and the clip (one Animation), keyed the way the
    fighter's other clips are: `"cut": "atlas"` is one AtlasTexture per frame (PumpKing),
    `"cut": "grid"` is the whole sheet with hframes, vframes and frame (Sifu Pangda). Every id
    it writes starts with "<job>_": the next build replaces those blocks whole;
  * the clip's line in the library;
  * in every other clip, a key for each of `rest_keys` the clip does not key yet: a player
    does not put back a track the next clip lacks, so a property this clip moves (the size
    ratio, the collar) must be keyed at rest by every other clip (KNOWLEDGE, v0.12.25).

The size ratio (`SpriteFit`) is the job's `compare.character_height` over its reference's
`character_height`: how many times larger than the scene's sprite scale the clip is drawn so
the body stands at the idle's size. A `neck` table measures where the collar is on every
frame (the frame-0 box, found again on each frame) and keys it, in pixels of the reference
sheet, on the property the kit's head rides on (PumpKing's `NeckSway`).
"""

import json
import re
import sys
from pathlib import Path

import numpy as np
from PIL import Image

from animator import attribute, num, sections

ROOT = Path(__file__).resolve().parents[2]
HERE = Path(__file__).resolve().parent


def fail(text):
    sys.exit(f"addclip: {text}")


def load(character, job):
    path = HERE / "jobs" / f"{character}.json"
    if not path.is_file():
        fail(f"no job file {path.relative_to(ROOT)}")
    spec = json.loads(path.read_text())
    if job not in spec["jobs"] or "scene" not in spec["jobs"][job]:
        fail(f"{character}: job '{job}' has no scene table")
    return spec, spec["jobs"][job]


def record_of(spec, job):
    clip_png = ROOT / spec["clip_path"].format(job=job, Job=job.capitalize())
    record_path = clip_png.with_suffix(".json")
    if not record_path.is_file():
        fail(f"no record {record_path.relative_to(ROOT)}: run sheet.py build first")
    return clip_png, json.loads(record_path.read_text())


def fit_of(spec, record):
    return spec["compare"]["character_height"] / record["character_height_px"]


# ── the collar ───────────────────────────────────────────────────────────────────────

def frames_of(clip_png, record):
    w, h = record["frame"]
    cols = record["columns"]
    sheet = np.array(Image.open(clip_png).convert("RGBA")).astype(np.float32)
    return [sheet[(i // cols) * h:(i // cols + 1) * h, (i % cols) * w:(i % cols + 1) * w]
            for i in range(record["frames"])]


def sway(spec, job_spec, clip_png, record):
    """Where the frame-0 box is found again on every frame, in the clip's own pixels: the
    shift with the least colour difference where both are opaque, searched within a radius."""
    neck = job_spec["scene"]["neck"]
    x0, y0, x1, y1 = neck["box"]
    radius = int(neck["search"])
    frames = frames_of(clip_png, record)
    patch = frames[0][y0:y1, x0:x1]
    solid = patch[..., 3] > 127
    if solid.sum() < 50:
        fail(f"the neck box {neck['box']} holds almost nothing on frame 0")
    out = []
    for frame in frames:
        best = (float("inf"), 0, 0)
        for dy in range(-radius, radius + 1):
            for dx in range(-radius, radius + 1):
                if y0 + dy < 0 or x0 + dx < 0 or y1 + dy > frame.shape[0] or x1 + dx > frame.shape[1]:
                    continue
                there = frame[y0 + dy:y1 + dy, x0 + dx:x1 + dx]
                both = solid & (there[..., 3] > 127)
                if both.sum() < 0.8 * solid.sum():
                    continue           # the box must be found whole, not a corner of it
                cost = float((np.abs(there[..., :3] - patch[..., :3]).sum(-1)[both]).mean())
                cost += 255.0 * (1.0 - both.sum() / solid.sum())
                if cost < best[0]:
                    best = (cost, dx, dy)
        out.append((best[1], best[2], best[0]))
    return out


def sway_keys(spec, job_spec, clip_png, record):
    """The collar's place per frame of the clip, in pixels of the reference sheet."""
    fit = fit_of(spec, record)
    found = sway(spec, job_spec, clip_png, record)
    frames = record["frames"]
    if job_spec["scene"].get("cut", "atlas") == "atlas" and len(found) != frames:
        fail("the sway was not measured on every frame")
    return [(round(dx * fit, 1), round(dy * fit, 1)) for dx, dy, _ in found]


# ── the generated blocks ─────────────────────────────────────────────────────────────

def value_track(index, path, times, values):
    return [f'tracks/{index}/type = "value"',
            f'tracks/{index}/path = NodePath("{path}")',
            f"tracks/{index}/keys = {{",
            f'"times": PackedFloat32Array({", ".join(num(round(t, 4)) for t in times)}),',
            f'"transitions": PackedFloat32Array({", ".join("1" for _ in times)}),',
            '"update": 1,',
            f'"values": [{", ".join(values)}]',
            "}"]


def real(value):
    text = num(value)
    return text if "." in text else text + ".0"


def vector(v):
    return f"Vector2({num(v[0])}, {num(v[1])})"


def generated(spec, job, job_spec):
    """(the sheet's ext_resource line, the sub_resource blocks, the library line)."""
    scene = job_spec["scene"]
    clip_png, record = record_of(spec, job)
    mark = f"{job}_"
    sprite = scene.get("sprite_node", "Sprite2D")
    fps = float(record["fps"])
    count = record["frames"]
    times = [i / fps for i in range(count)]
    ext = (f'[ext_resource type="Texture2D" path="res://{clip_png.relative_to(ROOT).as_posix()}" '
           f'id="{mark}sheet"]')
    blocks, tracks = [], []
    w, h = record["frame"]
    cols = record["columns"]
    if scene.get("cut", "atlas") == "atlas":
        ids = []
        for i in range(count):
            ids.append(f"{mark}{i:02d}")
            blocks.append("\n".join([f'[sub_resource type="AtlasTexture" id="{ids[-1]}"]',
                                     f'atlas = ExtResource("{mark}sheet")',
                                     f"region = Rect2({(i % cols) * w}, {(i // cols) * h}, {w}, {h})"]))
        tracks.append((f"{sprite}:texture", times, [f'SubResource("{i}")' for i in ids]))
    elif scene["cut"] == "grid":
        rows = -(-count // cols)
        tracks += [(f"{sprite}:texture", [0.0], [f'ExtResource("{mark}sheet")']),
                   (f"{sprite}:hframes", [0.0], [str(cols)]),
                   (f"{sprite}:vframes", [0.0], [str(rows)]),
                   (f"{sprite}:frame", times, [str(i) for i in range(count)])]
    else:
        fail(f"unknown cut '{scene['cut']}'")
    tracks.append((".:SpriteFit", [0.0], [real(round(fit_of(spec, record), 6))]))
    if "neck" in scene:
        keys = sway_keys(spec, job_spec, clip_png, record)
        tracks.append((f".:{scene['neck']['property']}", times, [vector(k) for k in keys]))
    lines = [f'[sub_resource type="Animation" id="{mark}clip"]',
             f'resource_name = "{job}"',
             f"length = {num(round(count / fps, 4))}"]
    if record["loop"]:
        lines.append("loop_mode = 1")
    for index, (path, t, values) in enumerate(tracks):
        lines += value_track(index, path, t, values)
    blocks.append("\n".join(lines))
    return ext, blocks, f'"{job}": SubResource("{mark}clip")'


# ── the scene ────────────────────────────────────────────────────────────────────────

def with_rest_keys(body, rest_keys):
    """A hand-written Animation's lines, with a key at 0 for each rest property it lacks."""
    paths = set(re.findall(r'^tracks/\d+/path = NodePath\("([^"]+)"\)$', "\n".join(body), re.M))
    used = [int(n) for n in re.findall(r"^tracks/(\d+)/", "\n".join(body), re.M)]
    index = max(used) + 1 if used else 0
    out = list(body)
    for path, value in rest_keys.items():
        if path in paths:
            continue
        out += value_track(index, path, [0.0], [value])
        index += 1
    return out


def build_text(spec, job, job_spec):
    scene = job_spec["scene"]
    scene_path = ROOT / scene["path"]
    parts = sections(scene_path.read_text())
    ext_line, sub_blocks, library_line = generated(spec, job, job_spec)
    mark = f"{job}_"
    rest_keys = scene.get("rest_keys", {})

    head = parts[0][0]
    if not head.startswith("[gd_scene"):
        fail(f"{scene['path']} does not start with [gd_scene")
    exts, subs, rest = [], [], []
    library_seen = False
    # A clip already in the scene is rewritten where it stands, so a fighter with several
    # added clips (Pomegraknight's tornado_in, _loop and _out) builds and checks each one
    # without moving the others; a new clip goes last, its frames before the library.
    ext_placed = subs_placed = False
    for header, body in parts[1:]:
        kind = header[1:].split(" ", 1)[0]
        marked = (attribute(header, "id") or "").startswith(mark)
        if kind == "ext_resource":
            if not marked:
                exts.append(header)
            elif not ext_placed:
                exts.append(ext_line)
                ext_placed = True
        elif kind == "sub_resource":
            if marked:
                if not subs_placed:
                    subs += sub_blocks
                    subs_placed = True
                continue
            kind_of = attribute(header, "type")
            if kind_of == "Animation":
                body = with_rest_keys(body, rest_keys)
            if kind_of == "AnimationLibrary":
                if library_seen:
                    fail(f"{scene['path']} has more than one AnimationLibrary")
                library_seen = True
                entries = [line.rstrip(",") for line in body[1:-1] if line.strip()]
                mine = [i for i, e in enumerate(entries) if e.startswith(f'"{job}":')]
                if mine:
                    entries[mine[0]] = library_line
                    entries = [e for i, e in enumerate(entries) if i not in mine[1:]]
                else:
                    entries.append(library_line)
                body = [body[0]] + [e + ("," if i < len(entries) - 1 else "") for i, e in enumerate(entries)] + ["}"]
                if not subs_placed:
                    subs += sub_blocks      # the clip and its frames, before the library that names them
                    subs_placed = True
            subs.append("\n".join([header] + body))
        else:
            rest.append("\n".join([header] + body))
    if not library_seen:
        fail(f"{scene['path']} has no AnimationLibrary")
    if not ext_placed:
        exts.append(ext_line)
    head = re.sub(r"load_steps=\d+", f"load_steps={len(exts) + len(subs) + 1}", head)
    return scene_path, "\n\n".join([head, "\n".join(exts)] + subs + rest) + "\n"


def main(argv):
    if len(argv) != 4 or argv[1] not in ("build", "check", "sway"):
        sys.exit(__doc__)
    command, character, job = argv[1:]
    spec, job_spec = load(character, job)
    if command == "sway":
        clip_png, record = record_of(spec, job)
        fit = fit_of(spec, record)
        for i, (dx, dy, cost) in enumerate(sway(spec, job_spec, clip_png, record)):
            print(f"frame {i:2d}: collar ({dx:+3d}, {dy:+3d}) px of the clip = "
                  f"({dx * fit:+5.1f}, {dy * fit:+5.1f}) of the reference   (difference {cost:5.1f})")
        return
    path, text = build_text(spec, job, job_spec)
    same = path.read_text() == text
    if command == "check":
        print(f"{job_spec['scene']['path']}: " + ("as the data says" if same else "NOT what build would write"))
        sys.exit(0 if same else 1)
    if not same:
        path.write_text(text)
    print(f"{job_spec['scene']['path']}: '{job}' written" + ("" if not same else " (unchanged)"))


if __name__ == "__main__":
    main(sys.argv)
