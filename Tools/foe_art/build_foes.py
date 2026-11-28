#!/usr/bin/env python3
"""Turn a foe's AI-made pose sheet into its sprite sheet and its scene.

Foes are characters. They are drawn in the fighters' one house style in every world —
chibi pixel art, a bold dark outline, glossy cel shading (the owner's call, 2026-11-28;
`Docs/Instructions/50-ART-AUDIO.md` §3) — never in a realm's medium, so a foe reads as an
actor on any map. The pose sheet comes from Tripo Studio (prompt in `foe_prompts.json`,
original git-ignored under `Docs/Art/StyleExploration/_originals/`); this tool does what the
model cannot:

  * keys the sheet off its magenta ground and cuts the 4 x 4 grid;
  * stands every pose on ONE ground line and centres it on its own feet, at the sheet's
    own pixels (no resampling — the fighters' sheets are kept the same way);
  * writes `Assets/Sprites/Foes/<Foe>/<foe>_sheet.png` and `<foe>_sheet.json` (frames,
    clips, prompt, provenance);
  * writes the foe's scene: one `AtlasTexture` per pose and one `Animation` per clip, each
    key naming its pose (KNOWLEDGE v0.6.0-anim: never count spans by hand).

The clip table below is the animation order form: what a state is called, which poses it
shows and when. The foe's script picks a clip in `UpdateAnimator` (`BaseFoe`).

    /opt/homebrew/bin/python3 Tools/foe_art/build_foes.py            # every foe with an original
    /opt/homebrew/bin/python3 Tools/foe_art/build_foes.py crab --sheet /tmp/crab.png
    /opt/homebrew/bin/python3 Tools/foe_art/build_foes.py --prompts
"""

from __future__ import annotations

import json
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent / "realm_art"))

import numpy as np  # noqa: E402

import aikit as A  # noqa: E402
import common as C  # noqa: E402

REPO = C.REPO
RECIPE = HERE / "foe_prompts.json"

# One size rule for every character sheet: a fighter's cell is drawn at 64/227 of its pixels
# (Pomegraknight.tscn; KNOWLEDGE v0.6.0-anim). A foe drawn at the same scale has the same
# pixel density on screen, which is half of "the same style".
HOUSE_SCALE = 0.2819

FOES = {
    "crab": dict(
        sheet="FOE-VK-CRAB", grid=(4, 4), flip=False,
        cell=(256, 224),            # px on the sheet
        foot_offset=22.0,           # game px from the body's centre to its feet (CrabFoe.FootOffset)
        png="Assets/Sprites/Foes/Crab/crab_sheet.png",
        scene="Scenes/Foes/CrabFoe.tscn", script="res://Scripts/Foes/CrabFoe.cs", root="CrabFoe",
        collision=(44, 44), layer=2, mask=12,
        poses=["walk0", "walk1", "walk2", "walk3",
               "angry0", "angry1", "angry2", "angry3",
               "crouch", "spring", "apex", "land",
               "dead", "shell", "ball", "pop"],
        # clip -> (loop, length s, [(time s, pose), ...]). FOES.gdd §3; 50-ART-AUDIO §3.
        clips={
            "patrol": (True, 0.56, [(0.0, "walk0"), (0.14, "walk1"), (0.28, "walk2"), (0.42, "walk3")]),
            "aggro": (True, 0.36, [(0.0, "angry0"), (0.09, "angry1"), (0.18, "angry2"), (0.27, "angry3")]),
            "jump": (False, 0.40, [(0.0, "crouch"), (0.06, "spring")]),      # holds "spring" while it rises
            "fall": (False, 0.20, [(0.0, "apex")]),
            "land": (False, 0.14, [(0.0, "land")]),
            "death": (False, 0.60, [(0.0, "dead"), (0.20, "shell")]),        # played by the husk (BaseFoe)
            "spawn_burst": (False, 0.32, [(0.0, "ball"), (0.14, "pop")]),    # a crab born of a dead one
        },
        rest="walk0",
    ),
}


def recipe():
    return json.loads(RECIPE.read_text(encoding="utf-8"))


def prompt(sheet_id: str) -> str:
    data = recipe()
    return data["sheets"][sheet_id]["prompt"].format(**data["blocks"])


def build_sheet(name: str, spec: dict, src: Path):
    rgba = A.key(A.load_rgb(src / f"{spec['sheet']}.png"), despill="all", hue=0.30)
    cols, rows = spec["grid"]
    boxes = A.split_grid(rgba[..., 3], cols, rows)
    cw, ch = spec["cell"]
    baseline = int(round(ch / 2 + spec["foot_offset"] / HOUSE_SCALE))
    sheet, _, measured = A.frames(rgba, boxes, cw, ch, baseline, flip=spec["flip"], nudge=spec.get("nudge"))
    return sheet, baseline, measured


def write_scene(name: str, spec: dict) -> Path:
    """The foe's scene, written whole: script, collision, sprite, clips. Node names and types
    are the ones `BaseFoe` asks for (`Sprite2D`, `AnimationPlayer`)."""
    cw, ch = spec["cell"]
    cols = spec["grid"][0]
    poses = spec["poses"]
    lines = []
    emit = lines.append
    steps = 2 + 1 + len(poses) + (len(spec["clips"]) + 1) + 1 + 1
    emit(f"[gd_scene load_steps={steps} format=3]")
    emit("")
    emit(f'[ext_resource type="Script" path="{spec["script"]}" id="1"]')
    emit(f'[ext_resource type="Texture2D" path="res://{spec["png"]}" id="2"]')
    emit("")
    emit('[sub_resource type="RectangleShape2D" id="shape"]')
    emit(f"size = Vector2({spec['collision'][0]}, {spec['collision'][1]})")
    emit("")
    for i, pose in enumerate(poses):
        emit(f'[sub_resource type="AtlasTexture" id="pose_{pose}"]')
        emit('atlas = ExtResource("2")')
        emit(f"region = Rect2({(i % cols) * cw}, {(i // cols) * ch}, {cw}, {ch})")
        emit("")

    def animation(clip, loop, length, keys):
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
        emit("")

    animation("RESET", False, 0.001, [(0.0, spec["rest"])])
    for clip, (loop, length, keys) in spec["clips"].items():
        unknown = [pose for _, pose in keys if pose not in poses]
        if unknown or keys[0][0] != 0.0 or keys[-1][0] >= length:
            raise ValueError(f"{name}/{clip}: bad keys {keys} (unknown {unknown}; first must be 0, last under {length})")
        animation(clip, loop, length, keys)
    emit('[sub_resource type="AnimationLibrary" id="clips"]')
    emit("_data = {")
    names = ["RESET"] + list(spec["clips"])
    for k, clip in enumerate(names):
        emit(f'"{clip}": SubResource("clip_{clip}")' + ("," if k + 1 < len(names) else ""))
    emit("}")
    emit("")
    emit(f'[node name="{spec["root"]}" type="CharacterBody2D"]')
    emit(f"collision_layer = {spec['layer']}")
    emit(f"collision_mask = {spec['mask']}")
    emit('script = ExtResource("1")')
    emit("")
    emit('[node name="CollisionShape2D" type="CollisionShape2D" parent="."]')
    emit('shape = SubResource("shape")')
    emit("")
    emit('[node name="Sprite2D" type="Sprite2D" parent="."]')
    emit(f'texture = SubResource("pose_{spec["rest"]}")')
    emit(f"scale = Vector2({HOUSE_SCALE}, {HOUSE_SCALE})")
    emit("")
    emit('[node name="AnimationPlayer" type="AnimationPlayer" parent="."]')
    emit("libraries = {")
    emit('"": SubResource("clips")')
    emit("}")
    path = REPO / spec["scene"]
    path.write_text("\n".join(lines) + "\n", encoding="utf-8")
    return path


def export(name: str, src: Path, sheet_path=None) -> bool:
    spec = FOES[name]
    original = src / f"{spec['sheet']}.png"
    if not original.is_file():
        print(f"  {name}: skipped — no original {original.name} in {src} (pass --src DIR)")
        return False
    sheet, baseline, measured = build_sheet(name, spec, src)
    png = REPO / spec["png"]
    png.parent.mkdir(parents=True, exist_ok=True)
    C.to_pil(sheet).save(png, optimize=True)
    cw, ch = spec["cell"]
    meta = {
        "foe": name,
        "cell": {"w": cw, "h": ch},
        "columns": spec["grid"][0],
        "baseline": baseline,
        "spriteScale": HOUSE_SCALE,
        "restWidthPx": measured,
        "restWidthInGame": round(measured * HOUSE_SCALE, 1),
        "poses": spec["poses"],
        "clips": {clip: {"loop": loop, "length": length, "keys": [[t, pose] for t, pose in keys]}
                  for clip, (loop, length, keys) in spec["clips"].items()},
        "style": "house (the fighters' chibi pixel art) — never a realm's medium",
        "source": spec["sheet"],
        "model": recipe()["model"],
        "pipeline": "Tools/foe_art/build_foes.py (aikit: key, split_grid, frames)",
        "prompt": prompt(spec["sheet"]),
    }
    side = png.with_suffix(".json")
    side.write_text(json.dumps(meta, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    scene = write_scene(name, spec)
    print(f"  {name}: {sheet.shape[1]}x{sheet.shape[0]} -> {png.relative_to(REPO)}; rest pose {measured} px "
          f"= {measured * HOUSE_SCALE:.1f} px in game; baseline {baseline}; scene {scene.relative_to(REPO)}")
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


def main() -> int:
    if "--prompts" in sys.argv:
        for sheet_id in recipe()["sheets"]:
            print(f"== {sheet_id} [{recipe()['sheets'][sheet_id]['aspect']}]\n{prompt(sheet_id)}\n")
        return 0
    src = Path(sys.argv[sys.argv.index("--src") + 1]) if "--src" in sys.argv else A.ORIGINALS
    sheet_path = sys.argv[sys.argv.index("--sheet") + 1] if "--sheet" in sys.argv else None
    skip = {sys.argv[i + 1] for i, a in enumerate(sys.argv) if a in ("--src", "--sheet") and i + 1 < len(sys.argv)}
    wanted = [a for a in sys.argv[1:] if not a.startswith("--") and a not in skip] or list(FOES)
    for name in wanted:
        if name not in FOES:
            print(f"unknown foe '{name}' (have: {', '.join(FOES)})", file=sys.stderr)
            return 2
        export(name, src, sheet_path)
    return 0


if __name__ == "__main__":
    sys.exit(main())
