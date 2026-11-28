#!/usr/bin/env python3
"""Turn a foe's AI-made pose sheet into its sprite sheet and its scene.

Foes are characters. They are drawn in the fighters' one house style in every world —
chibi pixel art, a bold dark outline, glossy cel shading (the owner's call, 2026-11-28;
`Docs/Instructions/50-ART-AUDIO.md` §3) — never in a realm's medium, so a foe reads as an
actor on any map. The pose sheet comes from Tripo Studio (prompt in `foe_prompts.json`,
original git-ignored under `Docs/Art/StyleExploration/_originals/`); this tool does what the
model cannot:

  * keys the sheet off its magenta ground and cuts the grid;
  * stands every pose on ONE ground line and centres it on its own feet (a flyer: on its
    own body), at the sheet's own pixels (no resampling — the fighters' sheets are kept the
    same way);
  * writes `Assets/Sprites/Foes/<Foe>/<foe>_sheet.png` and `<foe>_sheet.json` (frames,
    clips, prompt, provenance);
  * writes the foe's scene(s): one `AtlasTexture` per pose and one `Animation` per clip,
    each key naming its pose (KNOWLEDGE v0.6.0-anim: never count spans by hand).

Sizes are in METRES here, and pixels come from `Units.PixelsPerMeter`, read out of
`Scripts/Foundation/Units.cs`: when the game's scale changes, run the tool again and every
foe scene is rewritten at the new scale — no number in this file moves.

The clip table is the animation order form: what a state is called, which poses it shows
and when, and how the sprite rocks while it plays. The foe's script picks a clip in
`UpdateAnimator` (`BaseFoe`).

    /opt/homebrew/bin/python3 Tools/foe_art/build_foes.py            # every foe with an original
    /opt/homebrew/bin/python3 Tools/foe_art/build_foes.py crab --sheet /tmp/crab.png
    /opt/homebrew/bin/python3 Tools/foe_art/build_foes.py --scenes   # the scenes only, from the sidecars
    /opt/homebrew/bin/python3 Tools/foe_art/build_foes.py --prompts
"""

from __future__ import annotations

import json
import math
import re
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent / "realm_art"))

import numpy as np  # noqa: E402

import aikit as A  # noqa: E402
import common as C  # noqa: E402

REPO = C.REPO
RECIPE = HERE / "foe_prompts.json"

# Where a foe's generated original is looked for: the tracked home of this line's own sheets
# first, then the git-ignored folder the pilot's sheets were fetched into.
FOE_ORIGINALS = REPO / "Docs" / "Art" / "StyleExploration" / "vkfoes" / "originals"


def find_original(sheet_id: str, src: Path | None = None) -> Path | None:
    legacy = A.ORIGINALS if isinstance(A.ORIGINALS, Path) else None
    for folder in ([src] if src else [FOE_ORIGINALS, legacy]):
        if folder and (Path(folder) / f"{sheet_id}.png").is_file():
            return Path(folder) / f"{sheet_id}.png"
    return None


def _pixels_per_metre() -> float:
    text = (REPO / "Scripts" / "Foundation" / "Units.cs").read_text(encoding="utf-8")
    found = re.search(r"PixelsPerMeter\s*=\s*([0-9.]+)f?\s*;", text)
    if not found:
        raise SystemExit("build_foes: Units.cs no longer says `PixelsPerMeter = <n>f;`")
    return float(found.group(1))


PPM = _pixels_per_metre()

# One size rule for every character sheet: a fighter is 2 m tall and its cell is 227 sheet px
# (Pomegraknight.tscn; KNOWLEDGE v0.6.0-anim), so the house density is 113.5 sheet px per metre.
# A foe drawn at that density and shown at HOUSE_SCALE has the fighters' pixel density on
# screen, which is half of "the same style". (0.2819 at 32 px/m, 0.5639 at 64.)
HOUSE_SHEET_PX_PER_M = 227.0 / 2.0
HOUSE_SCALE = round(PPM / HOUSE_SHEET_PX_PER_M, 4)


def sway(length: float, degrees: float, beats: int = 4, first: int = 1):
    """Rock keys for a looping clip: `beats` evenly spaced keys that go right, level, left,
    level (…), `degrees` to each side. Positive is clockwise, as Godot turns a node."""
    cycle = [1, 0, -1, 0]
    return [(round(length * k / beats, 4), degrees * first * cycle[k % 4]) for k in range(beats)]


# clip -> (loop, length s, [(time s, pose), ...], extras). FOES.gdd §3 / §4; 50-ART-AUDIO §3.
# extras: rock=[(time s, degrees), ...] turns the sprite about its feet (a flyer: its centre);
#         smooth=True glides between the rock keys, False steps with the poses;
#         turn="script" leaves the turn to the foe's script while the clip plays (the seagull's
#         dive is aimed in code) — every other clip of that foe then stands it level again.
FOES = {
    "crab": dict(
        sheet="FOE-VK-CRAB", grid=(4, 4), flip=False,
        cell=(256, 224),            # px on the sheet
        anchor="feet",
        foot_m=0.6875,              # the body's centre to its feet (CrabFoe.FootOffset)
        body_m=(1.375, 1.375),      # the collision box
        png="Assets/Sprites/Foes/Crab/crab_sheet.png",
        layer=2, mask=12,
        scenes=[
            dict(scene="Scenes/Foes/CrabFoe.tscn", script="res://Scripts/Foes/CrabFoe.cs", root="CrabFoe"),
            # The boss is this crab enlarged (the owner, 2026-11-28): the same sheet, the same
            # clips, the same body. BossCrab.cs doubles the whole node — sprite, collision,
            # reach and hit circle together.
            dict(scene="Scenes/Missions/BossCrab.tscn", script="res://Scripts/Missions/BossCrab.cs", root="BossCrab"),
        ],
        poses=["walk0", "walk1", "walk2", "walk3",
               "angry0", "angry1", "angry2", "angry3",
               "crouch", "spring", "apex", "land",
               "dead", "shell", "ball", "pop"],
        clips={
            "patrol": (True, 0.56, [(0.0, "walk0"), (0.14, "walk1"), (0.28, "walk2"), (0.42, "walk3")],
                       dict(rock=sway(0.56, 7.0), smooth=True)),
            "aggro": (True, 0.36, [(0.0, "angry0"), (0.09, "angry1"), (0.18, "angry2"), (0.27, "angry3")],
                      dict(rock=sway(0.36, 9.0), smooth=True)),
            "jump": (False, 0.40, [(0.0, "crouch"), (0.06, "spring")], {}),      # holds "spring" while it rises
            "fall": (False, 0.20, [(0.0, "apex")], {}),
            "land": (False, 0.14, [(0.0, "land")], {}),
            "death": (False, 0.60, [(0.0, "dead"), (0.20, "shell")], {}),        # played by the husk (BaseFoe)
            "spawn_burst": (False, 0.32, [(0.0, "ball"), (0.14, "pop")], {}),    # a crab born of a dead one
        },
        rest="walk0",
    ),
}


def recipe():
    return json.loads(RECIPE.read_text(encoding="utf-8"))


def prompt(sheet_id: str) -> str:
    data = recipe()
    return data["sheets"][sheet_id]["prompt"].format(**data["blocks"])


def num(v: float) -> str:
    """A number as a scene file writes it: 44, 0.2819, -78."""
    v = round(float(v), 4)
    return str(int(v)) if v == int(v) else repr(v)


def sheet_scale(spec: dict, rest_px: float | None = None) -> float:
    """What `Sprite2D.scale` shows the sheet at. The house density unless the foe names its
    width in metres — then the rest pose is exactly that wide in the game."""
    if spec.get("width_m") and rest_px:
        return round(spec["width_m"] * PPM / rest_px, 4)
    return HOUSE_SCALE


def baseline_of(spec: dict, scale: float) -> int:
    """The sheet row every pose stands on. A cell is shown centred on the body, so the feet
    are `foot_m` below the cell's middle — in sheet pixels, which no game scale changes."""
    ch = spec["cell"][1]
    return int(round(ch / 2 + spec["foot_m"] * PPM / scale))


def build_sheet(name: str, spec: dict, original: Path):
    rgba = A.key(A.load_rgb(original), despill="all", hue=0.30)
    cols, rows = spec["grid"]
    boxes = A.split_grid(rgba[..., 3], cols, rows)
    cw, ch = spec["cell"]
    if spec.get("width_m"):
        # the rest pose's width decides the scale, and the scale the ground line
        x0, y0, x1, y1 = A.trim(rgba[..., 3], boxes[spec["poses"].index(spec["rest"])])
        mx0, _, mx1, _ = A.main_piece(rgba[y0:y1, x0:x1, 3])
        scale = sheet_scale(spec, mx1 - mx0)
    else:
        scale = HOUSE_SCALE
    baseline = baseline_of(spec, scale)
    measure = spec["poses"].index(spec["rest"])
    sheet, _, measured = A.frames(rgba, boxes, cw, ch, baseline, measure=measure, flip=spec["flip"],
                                  nudge=spec.get("nudge"))
    return sheet, baseline, measured, scale


def write_scene(name: str, spec: dict, variant: dict, baseline: int, scale: float) -> Path:
    """One of the foe's scenes, written whole: script, collision, sprite, clips. Node names
    and types are the ones `BaseFoe` asks for (`Sprite2D`, `AnimationPlayer`).

    The sprite's node sits on the ground line (a flyer's: on its centre) and its picture is
    offset back up, so the cell is drawn where a centred sprite would draw it and a turn of
    the node rocks the foe about its own feet."""
    cw, ch = spec["cell"]
    cols = spec["grid"][0]
    poses = spec["poses"]
    extra = variant.get("ext", spec.get("ext", []))          # [(type, path), ...] -> ids "3", "4", …
    props = variant.get("props", spec.get("props", []))      # raw lines for the root node
    rocks = any(extras.get("rock") or extras.get("turn") == "script" for _, _, _, extras in spec["clips"].values())
    lines = []
    emit = lines.append
    steps = 2 + len(extra) + 1 + len(poses) + (len(spec["clips"]) + 1) + 1 + 1
    emit(f"[gd_scene load_steps={steps} format=3]")
    emit("")
    emit(f'[ext_resource type="Script" path="{variant["script"]}" id="1"]')
    emit(f'[ext_resource type="Texture2D" path="res://{spec["png"]}" id="2"]')
    for k, (kind, path) in enumerate(extra):
        emit(f'[ext_resource type="{kind}" path="{path}" id="{3 + k}"]')
    emit("")
    emit('[sub_resource type="RectangleShape2D" id="shape"]')
    emit(f"size = Vector2({num(spec['body_m'][0] * PPM)}, {num(spec['body_m'][1] * PPM)})")
    emit("")
    for i, pose in enumerate(poses):
        emit(f'[sub_resource type="AtlasTexture" id="pose_{pose}"]')
        emit('atlas = ExtResource("2")')
        emit(f"region = Rect2({(i % cols) * cw}, {(i // cols) * ch}, {cw}, {ch})")
        emit("")

    def animation(clip, loop, length, keys, extras):
        emit(f'[sub_resource type="Animation" id="clip_{clip}"]')
        emit(f'resource_name = "{clip}"')
        emit(f"length = {length}")
        if loop:
            emit("loop_mode = 1")
        emit('tracks/0/type = "value"')
        emit('tracks/0/path = NodePath("Sprite2D:texture")')
        emit("tracks/0/keys = {")
        emit('"times": PackedFloat32Array(' + ", ".join(repr(float(t)) for t, _ in keys) + "),")
        emit('"transitions": PackedFloat32Array(' + ", ".join("1" for _ in keys) + "),")
        emit('"update": 1,')
        emit('"values": [' + ", ".join(f'SubResource("pose_{pose}")' for _, pose in keys) + "]")
        emit("}")
        if rocks and extras.get("turn") != "script":
            # Every clip of a foe that rocks keys the turn, so a still clip stands it upright
            # again — the husk's `death` too, whatever the walk left it at.
            rock = extras.get("rock") or [(0.0, 0.0)]
            smooth = bool(extras.get("smooth")) and len(rock) > 1
            emit('tracks/1/type = "value"')
            emit('tracks/1/path = NodePath("Sprite2D:rotation")')
            emit(f"tracks/1/interp = {2 if smooth else 1}")
            emit("tracks/1/loop_wrap = true")
            emit("tracks/1/keys = {")
            emit('"times": PackedFloat32Array(' + ", ".join(repr(float(t)) for t, _ in rock) + "),")
            emit('"transitions": PackedFloat32Array(' + ", ".join("1" for _ in rock) + "),")
            emit(f'"update": {0 if smooth else 1},')
            emit('"values": [' + ", ".join(repr(round(math.radians(d), 5)) for _, d in rock) + "]")
            emit("}")
        emit("")

    animation("RESET", False, 0.001, [(0.0, spec["rest"])], {})
    for clip, (loop, length, keys, extras) in spec["clips"].items():
        unknown = [pose for _, pose in keys if pose not in poses]
        if unknown or keys[0][0] != 0.0 or keys[-1][0] >= length:
            raise ValueError(f"{name}/{clip}: bad keys {keys} (unknown {unknown}; first must be 0, last under {length})")
        rock = extras.get("rock")
        if rock and (rock[0][0] != 0.0 or rock[-1][0] >= length):
            raise ValueError(f"{name}/{clip}: bad rock keys {rock} (first must be 0, last under {length})")
        animation(clip, loop, length, keys, extras)
    emit('[sub_resource type="AnimationLibrary" id="clips"]')
    emit("_data = {")
    names = ["RESET"] + list(spec["clips"])
    for k, clip in enumerate(names):
        emit(f'"{clip}": SubResource("clip_{clip}")' + ("," if k + 1 < len(names) else ""))
    emit("}")
    emit("")
    emit(f'[node name="{variant["root"]}" type="CharacterBody2D"]')
    emit(f"collision_layer = {spec['layer']}")
    emit(f"collision_mask = {spec['mask']}")
    emit('script = ExtResource("1")')
    for line in props:
        emit(line)
    emit("")
    emit('[node name="CollisionShape2D" type="CollisionShape2D" parent="."]')
    emit('shape = SubResource("shape")')
    emit("")
    emit('[node name="Sprite2D" type="Sprite2D" parent="."]')
    lift = baseline - ch // 2                      # sheet px from the cell's middle down to the ground line
    if lift:
        emit(f"position = Vector2(0, {num(lift * scale)})")
    emit(f"scale = Vector2({num(scale)}, {num(scale)})")
    emit(f'texture = SubResource("pose_{spec["rest"]}")')
    if lift:
        emit(f"offset = Vector2(0, {num(-lift)})")
    emit("")
    emit('[node name="AnimationPlayer" type="AnimationPlayer" parent="."]')
    emit("libraries = {")
    emit('"": SubResource("clips")')
    emit("}")
    path = REPO / variant["scene"]
    path.write_text("\n".join(lines) + "\n", encoding="utf-8")
    return path


def write_scenes(name: str, spec: dict, baseline: int, scale: float) -> list[Path]:
    return [write_scene(name, spec, variant, baseline, scale) for variant in spec["scenes"]]


def clips_meta(spec: dict) -> dict:
    out = {}
    for clip, (loop, length, keys, extras) in spec["clips"].items():
        entry = {"loop": loop, "length": length, "keys": [[t, pose] for t, pose in keys]}
        if extras.get("rock"):
            entry["rockDegrees"] = [[t, d] for t, d in extras["rock"]]
            entry["rockSmooth"] = bool(extras.get("smooth"))
        out[clip] = entry
    return out


def export(name: str, src: Path | None, sheet_path=None) -> bool:
    spec = FOES[name]
    original = find_original(spec["sheet"], src)
    if original is None:
        print(f"  {name}: skipped — no original {spec['sheet']}.png in {src or FOE_ORIGINALS} (pass --src DIR)")
        return False
    sheet, baseline, measured, scale = build_sheet(name, spec, original)
    png = REPO / spec["png"]
    png.parent.mkdir(parents=True, exist_ok=True)
    C.to_pil(sheet).save(png, optimize=True)
    cw, ch = spec["cell"]
    meta = {
        "foe": name,
        "cell": {"w": cw, "h": ch},
        "columns": spec["grid"][0],
        "baseline": baseline,
        "sheetPxPerMetre": round(PPM / scale, 2),
        "restWidthPx": measured,
        "restWidthM": round(measured * scale / PPM, 3),
        "bodyM": list(spec["body_m"]),
        "footM": spec["foot_m"],
        "builtAtPixelsPerMetre": PPM,
        "spriteScale": scale,
        "poses": spec["poses"],
        "clips": clips_meta(spec),
        "scenes": [variant["scene"] for variant in spec["scenes"]],
        "style": "house (the fighters' chibi pixel art) — never a realm's medium",
        "source": spec["sheet"],
        "model": recipe()["model"],
        "pipeline": "Tools/foe_art/build_foes.py (aikit: key, split_grid, frames)",
        "prompt": prompt(spec["sheet"]),
    }
    side = png.with_suffix(".json")
    side.write_text(json.dumps(meta, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    scenes = write_scenes(name, spec, baseline, scale)
    print(f"  {name}: {sheet.shape[1]}x{sheet.shape[0]} -> {png.relative_to(REPO)}; rest pose {measured} px "
          f"= {measured * scale / PPM:.2f} m ({measured * scale:.1f} px at {PPM:g} px/m, scale {scale}); "
          f"baseline {baseline}; scenes {', '.join(str(s.relative_to(REPO)) for s in scenes)}")
    if sheet_path:
        # the review sheet: every pose on a mid-tone, its cell, its ground line and its centre drawn in
        back = np.zeros_like(sheet)
        back[..., :3] = C.rgb("#6DB8D8")
        back[..., 3] = 1.0
        for r in range(sheet.shape[0] // ch):
            back[r * ch + baseline, :, :3] = C.rgb("#C0392B")
            back[r * ch, :, :3] = 1.0
        for c in range(sheet.shape[1] // cw):
            back[:, c * cw + cw // 2, :3] *= 0.8
            back[:, c * cw, :3] = 1.0
        C.over_img(back, sheet)
        C.to_pil(back).convert("RGB").save(sheet_path)
        print("  review:", sheet_path)
    return True


def rescene(name: str) -> bool:
    """Rewrite a foe's scenes from its committed sheet's sidecar — no original needed. This is
    what follows a change of `Units.PixelsPerMeter`, or of a clip table."""
    spec = FOES[name]
    side = (REPO / spec["png"]).with_suffix(".json")
    if not side.is_file():
        print(f"  {name}: skipped — no sidecar {side.name}")
        return False
    meta = json.loads(side.read_text(encoding="utf-8"))
    scale = sheet_scale(spec, meta["restWidthPx"])
    baseline = int(meta["baseline"])
    if baseline != baseline_of(spec, scale):
        raise SystemExit(f"{name}: the sheet stands on row {baseline}, the recipe now says {baseline_of(spec, scale)} — "
                         "rebuild the sheet from its original")
    meta.update({"builtAtPixelsPerMetre": PPM, "spriteScale": scale, "clips": clips_meta(spec),
                 "bodyM": list(spec["body_m"]), "footM": spec["foot_m"],
                 "scenes": [variant["scene"] for variant in spec["scenes"]]})
    side.write_text(json.dumps(meta, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    scenes = write_scenes(name, spec, baseline, scale)
    print(f"  {name}: scenes rewritten at {PPM:g} px/m (scale {scale}): "
          + ", ".join(str(s.relative_to(REPO)) for s in scenes))
    return True


def main() -> int:
    if "--prompts" in sys.argv:
        for sheet_id in recipe()["sheets"]:
            print(f"== {sheet_id} [{recipe()['sheets'][sheet_id]['aspect']}]\n{prompt(sheet_id)}\n")
        return 0
    src = Path(sys.argv[sys.argv.index("--src") + 1]) if "--src" in sys.argv else None
    sheet_path = sys.argv[sys.argv.index("--sheet") + 1] if "--sheet" in sys.argv else None
    skip = {sys.argv[i + 1] for i, a in enumerate(sys.argv) if a in ("--src", "--sheet") and i + 1 < len(sys.argv)}
    wanted = [a for a in sys.argv[1:] if not a.startswith("--") and a not in skip] or list(FOES)
    for name in wanted:
        if name not in FOES:
            print(f"unknown foe '{name}' (have: {', '.join(FOES)})", file=sys.stderr)
            return 2
        if "--scenes" in sys.argv:
            rescene(name)
        else:
            export(name, src, sheet_path)
    return 0


if __name__ == "__main__":
    sys.exit(main())
