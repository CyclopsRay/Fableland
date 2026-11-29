#!/opt/homebrew/bin/python3
"""A fighter's AnimationPlayer, written into its scene from data.

    animator.py build <character>     write the clips of animators/<character>.json into the scene
    animator.py check <character>     exit 1 if the scene is not what `build` would write
    animator.py measure <character>   frame 0's body box in every sheet
    animator.py film <character> <dir>   join the frames the fighter's check saved in a window

What `build` writes, and nothing else in the scene:

  * one Texture2D per sheet, one AtlasTexture per frame, one Animation per clip, a RESET
    clip and one AnimationLibrary. Every id it writes starts with "anim_": the next build
    replaces those blocks whole and leaves the rest of the scene as it found it;
  * the AnimationPlayer node, and the sprite's `texture` (the rest frame).

It never writes the sprite's `scale`. That is the one number in world units, it belongs to
the reference clip, and a change of world scale changes it in the scene. A clip whose sheet
draws the body at another size keys a RATIO to it (the fighter's `SpriteFit`), and stands
where the reference clip stands through a margin on its frames: a margin mirrors with
`FlipH`, a sprite offset does not.
"""

import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
HERE = Path(__file__).resolve().parent
MARK = "anim_"          # every generated id starts with this


def fail(text):
    sys.exit(f"animator: {text}")


def load(character):
    path = HERE / "animators" / f"{character}.json"
    if not path.is_file():
        fail(f"no data file {path.relative_to(ROOT)}")
    return json.loads(path.read_text())


def num(value):
    """A number as Godot writes it: no trailing zeros, at most six decimals."""
    text = f"{value:.6f}".rstrip("0").rstrip(".")
    return "0" if text in ("", "-0") else text


# ── the clips, resolved ──────────────────────────────────────────────────────────────

def resolve(spec):
    """Every clip with its sheet, cell, keys, length, loop, body height and body centre."""
    art = ROOT / spec["art_root"]
    clips = {}
    for name, clip in spec["clips"].items():
        family = spec["families"][clip["family"]]
        out = {"name": name, "body_height": float(family["body_height"]),
               "body_centre": [float(v) for v in family["body_centre"]]}
        if "record" in clip:
            record_path = art / clip["record"]
            if not record_path.is_file():
                fail(f"{name}: no record {record_path.relative_to(ROOT)}")
            record = json.loads(record_path.read_text())
            out["sheet"] = record_path.parent / record["sheet"]
            out["cell"] = record["frame"]
            out["columns"] = record["columns"]
            if abs(record["character_height_px"] - out["body_height"]) > 0.01:
                fail(f"{name}: the record says {record['character_height_px']} px, "
                     f"the family {out['body_height']}")
            first, last = clip.get("frames", [0, record["frames"] - 1])
            if not 0 <= first <= last < record["frames"]:
                fail(f"{name}: frames {first}..{last} are not in the record's {record['frames']}")
            fps = float(clip.get("fps", record["fps"]))
            count = last - first + 1
            out["keys"] = [[i / fps, first + i] for i in range(count)]
            out["length"] = count / fps
            out["loop"] = bool(clip.get("loop", record["loop"]))
        else:
            out["sheet"] = art / clip["sheet"]
            out["cell"] = clip["cell"]
            out["columns"] = clip["columns"]
            out["keys"] = [[float(t), int(f)] for t, f in clip["keys"]]
            out["length"] = float(clip["length"])
            out["loop"] = bool(clip["loop"])
        if not out["sheet"].is_file():
            fail(f"{name}: no sheet {out['sheet'].relative_to(ROOT)}")
        times = [t for t, _ in out["keys"]]
        if times[0] != 0 or any(b <= a for a, b in zip(times, times[1:])):
            fail(f"{name}: key times must start at 0 and rise")
        if times[-1] >= out["length"]:
            fail(f"{name}: the last key ({times[-1]}) is not inside the length ({out['length']})")
        clips[name] = out
    reference = clips[spec["reference_clip"]]
    for clip in clips.values():
        # How many times larger than the reference clip this one must be drawn, and how far
        # (in its own pixels) its frames must be moved for the body to stand in one place.
        clip["fit"] = reference["body_height"] / clip["body_height"]
        clip["shift"] = [reference["body_centre"][i] / clip["fit"] - clip["body_centre"][i]
                         for i in (0, 1)]
    return clips


def sheet_frames(sheet, cell):
    from PIL import Image
    with Image.open(sheet) as image:
        width, height = image.size
    if width % cell[0] or height % cell[1]:
        fail(f"{sheet.name}: {width} x {height} is not whole cells of {cell[0]} x {cell[1]}")
    return width // cell[0], height // cell[1]


# ── the generated blocks ─────────────────────────────────────────────────────────────

def generated(spec):
    """(ext_resource lines, sub_resource blocks, the rest frame's id), all ids marked."""
    clips = resolve(spec)
    ext, sheet_id = [], {}
    atlas_blocks, atlas_id = [], {}

    def frame_id(clip, index):
        sheet = clip["sheet"]
        if sheet not in sheet_id:
            sheet_id[sheet] = f"{MARK}sheet_{sheet.stem}"
            ext.append(f'[ext_resource type="Texture2D" path="res://{sheet.relative_to(ROOT).as_posix()}" '
                       f'id="{sheet_id[sheet]}"]')
        key = (sheet, index)
        if key in atlas_id:
            return atlas_id[key]
        columns, rows = sheet_frames(sheet, clip["cell"])
        if columns != clip["columns"]:
            fail(f"{clip['name']}: the sheet has {columns} columns, the data says {clip['columns']}")
        if not 0 <= index < columns * rows:
            fail(f"{clip['name']}: frame {index} is not on the sheet")
        w, h = clip["cell"]
        lines = [f'[sub_resource type="AtlasTexture" id="{MARK}{sheet.stem}_{index:02d}"]',
                 f'atlas = ExtResource("{sheet_id[sheet]}")',
                 f"region = Rect2({(index % columns) * w}, {(index // columns) * h}, {w}, {h})"]
        dx, dy = clip["shift"]
        if abs(dx) >= 0.05 or abs(dy) >= 0.05:
            # The frame grows by twice the shift and is set at one edge of the room: its
            # middle moves by the shift, and the other way when the sprite is flipped.
            lines.append(f"margin = Rect2({num(abs(dx) + dx)}, {num(abs(dy) + dy)}, "
                         f"{num(2 * abs(dx))}, {num(2 * abs(dy))})")
        atlas_blocks.append("\n".join(lines))
        atlas_id[key] = f"{MARK}{sheet.stem}_{index:02d}"
        return atlas_id[key]

    def animation(name, keys, length, loop, fit):
        times = ", ".join(num(round(t, 4)) for t, _ in keys)
        ones = ", ".join("1" for _ in keys)
        values = ", ".join(f'SubResource("{v}")' for _, v in keys)
        lines = [f'[sub_resource type="Animation" id="{MARK}clip_{name}"]',
                 f'resource_name = "{name}"',
                 f"length = {num(round(length, 4))}"]
        if loop:
            lines.append("loop_mode = 1")
        lines += ['tracks/0/type = "value"',
                  f'tracks/0/path = NodePath("{spec["sprite_node"]}:texture")',
                  "tracks/0/keys = {",
                  f'"times": PackedFloat32Array({times}),',
                  f'"transitions": PackedFloat32Array({ones}),',
                  '"update": 1,',
                  f'"values": [{values}]',
                  "}",
                  'tracks/1/type = "value"',
                  f'tracks/1/path = NodePath(".:{spec["fit_property"]}")',
                  "tracks/1/keys = {",
                  '"times": PackedFloat32Array(0),',
                  '"transitions": PackedFloat32Array(1),',
                  '"update": 1,',
                  f'"values": [{num(fit) if "." in num(fit) else num(fit) + ".0"}]',
                  "}"]
        return "\n".join(lines)

    rest_clip = clips[spec["rest"]["clip"]]
    rest = frame_id(rest_clip, spec["rest"]["frame"])
    animations = [animation("RESET", [[0.0, rest]], 0.001, False, rest_clip["fit"])]
    for name, clip in clips.items():
        keys = [[t, frame_id(clip, f)] for t, f in clip["keys"]]
        animations.append(animation(name, keys, clip["length"], clip["loop"], clip["fit"]))

    names = ["RESET"] + list(clips)
    library = [f'[sub_resource type="AnimationLibrary" id="{MARK}library"]', "_data = {"]
    library += [f'"{n}": SubResource("{MARK}clip_{n}")' + ("," if n != names[-1] else "") for n in names]
    library.append("}")
    return ext, atlas_blocks + animations + ["\n".join(library)], rest


# ── the scene ────────────────────────────────────────────────────────────────────────

def sections(text):
    """The scene as its [header] sections, each with the lines under it."""
    out = []
    for line in text.splitlines():
        if line.startswith("[") and line.rstrip().endswith("]"):
            out.append([line.rstrip(), []])
        elif out:
            out[-1][1].append(line.rstrip())
    for section in out:
        while section[1] and not section[1][-1]:
            section[1].pop()
    return out


def attribute(header, name):
    found = re.search(rf'\b{name}="([^"]*)"', header)
    return found.group(1) if found else None


def build_text(spec):
    scene_path = ROOT / spec["scene"]
    parts = sections(scene_path.read_text())
    ext_lines, sub_blocks, rest = generated(spec)

    head = parts[0][0]
    if not head.startswith("[gd_scene"):
        fail(f"{spec['scene']} does not start with [gd_scene")
    kept_ext, kept_sub, nodes, tail = [], [], [], []
    for header, body in parts[1:]:
        kind = header[1:].split(" ", 1)[0]
        marked = (attribute(header, "id") or "").startswith(MARK)
        if kind == "ext_resource":
            if not marked:
                kept_ext.append(header)
        elif kind == "sub_resource":
            if not marked:
                kept_sub.append("\n".join([header] + body))
        elif kind == "node":
            if attribute(header, "name") != spec["player_node"]:
                nodes.append([header, body])
        else:
            tail.append("\n".join([header] + body))

    sprite = next((n for n in nodes if attribute(n[0], "name") == spec["sprite_node"]), None)
    if sprite is None:
        fail(f"{spec['scene']} has no node {spec['sprite_node']}")
    texture = f'texture = SubResource("{rest}")'
    sprite[1][:] = [texture] + [line for line in sprite[1] if not line.startswith("texture = ")]

    player = [f'[node name="{spec["player_node"]}" type="AnimationPlayer" parent="."]',
              ["libraries = {", f'"": SubResource("{MARK}library")', "}"]]
    before = next((i for i, n in enumerate(nodes) if attribute(n[0], "name") == spec.get("player_before")),
                  len(nodes))
    nodes.insert(before, player)

    # A texture the scene no longer names (the still the sprite showed) goes with it.
    rest_of_scene = "\n".join(kept_sub + ["\n".join([h] + b) for h, b in nodes] + tail)
    kept_ext = [line for line in kept_ext
                if attribute(line, "type") != "Texture2D"
                or f'ExtResource("{attribute(line, "id")}")' in rest_of_scene]

    all_ext = kept_ext + ext_lines
    all_sub = kept_sub + sub_blocks
    head = re.sub(r"load_steps=\d+", f"load_steps={len(all_ext) + len(all_sub) + 1}", head)
    blocks = [head, "\n".join(all_ext)] + all_sub + ["\n".join([h] + b) for h, b in nodes] + tail
    return scene_path, "\n\n".join(blocks) + "\n"


def measure(spec):
    from PIL import Image
    seen = set()
    for name, clip in resolve(spec).items():
        if clip["sheet"] in seen:
            continue
        seen.add(clip["sheet"])
        w, h = clip["cell"]
        with Image.open(clip["sheet"]) as image:
            frame = image.convert("RGBA").crop((0, 0, w, h))
        box = frame.getchannel("A").point(lambda a: 255 if a >= 128 else 0).getbbox()
        print(f"{clip['sheet'].stem:16s} cell {w:3d}  frame 0: {box[3] - box[1]:3d} px tall, "
              f"its middle ({(box[0] + box[2]) / 2 - w / 2:+.1f}, {(box[1] + box[3]) / 2 - h / 2:+.1f}) "
              f"from the cell's  |  data: {clip['body_height']:g} px, "
              f"({clip['body_centre'][0]:+g}, {clip['body_centre'][1]:+g}), fit {clip['fit']:.4f}")


def film(spec, shots):
    """The check's `state_NN.png` squares, joined: a GIF per group of states and one sheet."""
    from PIL import Image, ImageDraw
    plan, shots = spec["film"], Path(shots)
    out = ROOT / plan["out"]
    rows = []
    for name, states in plan["groups"].items():
        frames = []
        for state in states:
            files = sorted(shots.glob(f"{state}_[0-9][0-9].png"))
            if not files:
                fail(f"no frames of '{state}' in {shots}")
            stills = [Image.open(f).convert("RGB") for f in files]
            rows.append((state, stills))
            for still in stills:
                frame = still.copy()
                ImageDraw.Draw(frame).text((10, 8), state.replace("_", " "), fill=(255, 255, 255))
                frames.append(frame)
        # One palette for the whole GIF, taken from a strip of its frames: no flicker.
        sample = frames[:: max(1, len(frames) // 12)]
        strip = Image.new("RGB", (sample[0].width * len(sample), sample[0].height))
        for i, frame in enumerate(sample):
            strip.paste(frame, (i * frame.width, 0))
        palette = strip.quantize(colors=255, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)
        pal = [f.quantize(palette=palette, dither=Image.Dither.NONE) for f in frames]
        pal[0].save(out / f"{name}.gif", save_all=True, append_images=pal[1:], duration=plan["frame_ms"],
                    loop=0, optimize=False, disposal=1)
        print(f"{plan['out']}/{name}.gif: {len(frames)} frames")
    tile, across, label = plan["sheet_tile"], plan["sheet_across"], 96
    sheet = Image.new("RGB", (label + tile * across, tile * len(rows)), (40, 42, 48))
    draw = ImageDraw.Draw(sheet)
    for r, (state, stills) in enumerate(rows):
        draw.text((8, r * tile + tile // 2 - 6), state.replace("_", " "), fill=(240, 240, 240))
        picks = [stills[round(i * (len(stills) - 1) / (across - 1))] for i in range(across)]
        for c, still in enumerate(picks):
            sheet.paste(still.resize((tile, tile), Image.LANCZOS), (label + c * tile, r * tile))
    sheet.save(out / f"{plan['sheet']}.png")
    print(f"{plan['out']}/{plan['sheet']}.png: {len(rows)} states")


def main(argv):
    if len(argv) == 4 and argv[1] == "film":
        return film(load(argv[2]), argv[3])
    if len(argv) != 3 or argv[1] not in ("build", "check", "measure"):
        sys.exit(__doc__)
    spec = load(argv[2])
    if argv[1] == "measure":
        return measure(spec)
    path, text = build_text(spec)
    same = path.read_text() == text
    if argv[1] == "check":
        print(f"{spec['scene']}: " + ("as the data says" if same else "NOT what build would write"))
        sys.exit(0 if same else 1)
    if not same:
        path.write_text(text)
    clips = resolve(spec)
    print(f"{spec['scene']}: {len(clips)} clips, "
          f"{sum(len(c['keys']) for c in clips.values())} keys" + ("" if not same else " (unchanged)"))


if __name__ == "__main__":
    main(sys.argv)
