#!/usr/bin/env python3
"""A downscaled copy of an object kind, as a new kind beside it (the original is never touched).

    python3 Tools/map_objects/scale_kind.py vk.lighthouse 0.75 lighthouse_small ["Lighthouse (small)"]

Writes `Assets/Objects/<Realm>/<new>.object.json` and its art: the sprite (and every part's sprite,
`<new>_<part>.png`) resampled by the scale with premultiplied alpha (no dark fringes), and every
number measured in pixels scaled with it — the pivot, every collider's points / centre / size /
radius, every socket, every part's place and pivot, a motion's pixel amplitudes, path points and
speed. Angles, periods and behaviour numbers (metres of gameplay: a bell's reach) stay as they are.
The copy joins its original's family (`family`), so the palette shows it as a variant and the
realm's catalogue files it with no edit. Sizes are never typed (MapObjects.gdd §3): 64 px are a
metre, so a 0.75 copy is three quarters as big in the world.

Run `Godot --headless --path . --import` afterwards, so the new pictures load.
"""

from __future__ import annotations

import json
import sys
from pathlib import Path

from PIL import Image

REPO = Path(__file__).resolve().parents[2]
OBJECTS = REPO / "Assets" / "Objects"


def find_kind(kind_id):
    for f in OBJECTS.rglob("*.object.json"):
        d = json.loads(f.read_text(encoding="utf-8"))
        if d.get("id") == kind_id:
            return f, d
    raise SystemExit(f"no kind '{kind_id}' under {OBJECTS}")


def r(v):
    v = round(float(v), 1)
    return int(v) if v == int(v) else v


def pts(p, s):
    return [[r(x * s), r(y * s)] for x, y in p]


def scale_collider(c, s):
    c = dict(c)
    g = c.get("geometry")
    target = dict(g) if isinstance(g, dict) else c
    for key in ("points",):
        if key in target:
            target[key] = pts(target[key], s)
    for key in ("center", "size", "radii"):
        if key in target:
            target[key] = [r(v * s) for v in target[key]]
    for key in ("radius", "thickness", "width", "height"):
        if key in target and isinstance(target[key], (int, float)):
            target[key] = r(target[key] * s)
    if "segments" in target:                     # a bezier: points and handles alike
        target["segments"] = [pts(seg, s) for seg in target["segments"]]
    if isinstance(g, dict):
        c["geometry"] = target
    return c


def scale_motion(m, s):
    if not m:
        return m
    m = dict(m)
    if "amplitude" in m and isinstance(m["amplitude"], list):
        m["amplitude"] = [r(v * s) for v in m["amplitude"]]
    if "points" in m:
        m["points"] = pts(m["points"], s)
    if "speed" in m:
        m["speed"] = r(m["speed"] * s)
    return m


def scale_sprite(res_path, s, new_res):
    src = REPO / res_path.replace("res://", "")
    dst = REPO / new_res.replace("res://", "")
    im = Image.open(src).convert("RGBA")
    w, h = max(1, round(im.width * s)), max(1, round(im.height * s))
    im.convert("RGBa").resize((w, h), Image.LANCZOS).convert("RGBA").save(dst, optimize=True)
    return dst


def scale_art(art, s, new_res):
    art = dict(art)
    scale_sprite(art["sprite"], s, new_res)
    art["sprite"] = new_res
    art["pivot"] = [r(v * s) for v in art["pivot"]]
    return art


def scale_part(part, s, name, folder_res):
    part = dict(part)
    if "at" in part:
        part["at"] = [r(v * s) for v in part["at"]]
    if part.get("art"):
        part["art"] = scale_art(part["art"], s, f"{folder_res}/{name}_{part['name']}.png")
    if part.get("colliders"):
        part["colliders"] = [scale_collider(c, s) for c in part["colliders"]]
    if part.get("sockets"):
        part["sockets"] = [dict(k, at=[r(v * s) for v in k["at"]]) for k in part["sockets"]]
    if part.get("motion"):
        part["motion"] = scale_motion(part["motion"], s)
    if part.get("parts"):
        part["parts"] = [scale_part(p, s, f"{name}_{part['name']}", folder_res) for p in part["parts"]]
    return part


def main(argv):
    if len(argv) < 3:
        raise SystemExit(__doc__)
    kind_id, s, name = argv[0], float(argv[1]), argv[2]
    path, d = find_kind(kind_id)
    folder_res = "res://" + str(path.parent.relative_to(REPO))
    prefix = kind_id.split(".")[0]
    out = dict(d)
    out["id"] = f"{prefix}.{name}"
    out["displayName"] = argv[3] if len(argv) > 3 else f"{d.get('displayName', name)} ({round(s * 100)} %)"
    out["family"] = d.get("family") or kind_id
    if d.get("art"):
        out["art"] = scale_art(d["art"], s, f"{folder_res}/{name}.png")
    if d.get("colliders"):
        out["colliders"] = [scale_collider(c, s) for c in d["colliders"]]
    if d.get("sockets"):
        out["sockets"] = [dict(k, at=[r(v * s) for v in k["at"]]) for k in d["sockets"]]
    if d.get("parts"):
        out["parts"] = [scale_part(p, s, name, folder_res) for p in d["parts"]]
    if d.get("motion"):
        out["motion"] = scale_motion(d["motion"], s)
    out["provenance"] = {"scaledFrom": kind_id, "scale": s,
                         "note": f"A {round(s * 100)} % copy of {kind_id} (Tools/map_objects/scale_kind.py): the art "
                                 "resampled, every pixel measure scaled; the original is untouched.",
                         "original": d.get("provenance")}
    dst = path.parent / f"{name}.object.json"
    if dst.exists() and "--force" not in argv:
        raise SystemExit(f"{dst.relative_to(REPO)} exists (pass --force to rewrite it)")
    dst.write_text(json.dumps(out, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    print(f"wrote {dst.relative_to(REPO)} ({out['id']}, family {out['family']}, ×{s})")


if __name__ == "__main__":
    main(sys.argv[1:])
