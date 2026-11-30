#!/usr/bin/env python3
"""The 2 m grid -> 1 m grid rules, as pure functions.

On 2026-11-28 the game went from 32 px per metre on a 2 m map grid to 64 px per metre on
a 1 m grid ("everything is more fine-grained"). Nothing changed in metres: every old cell
became 2 x 2 cells. This module is that rule for the three kinds of data that count cells
or pixels, and nothing else:

  * a map document (`Maps/*.json`, format version 2 -> 3): `upgrade_map`;
  * a tile sidecar (`*.tile.json`): `upgrade_sidecar`;
  * the numbers of a Godot scene (`*.tscn`): `upgrade_scene_text`.

`Scripts/MapCreation/Data/MapGridUpgrade.cs` is `upgrade_map` in C# (the game runs it on any
older map it opens). The two are held to one answer by `fixtures/grid2m.json` ->
`fixtures/grid1m.json`: this module writes the pair (`scale64.py fixture`), the game's
content check upgrades the first and compares it with the second.

`scale64.py` is the command line; `Tools/realm_maps/mapkit.py` and
`Tools/realm_art/common.py` write through `upgrade_map` / `upgrade_sidecar`, so the map
scripts and the art scripts keep their own numbers (they compose on the 2 m module).
"""

from __future__ import annotations

import json
import re

FACTOR = 2                 # old cell -> FACTOR x FACTOR cells; old px -> FACTOR px
MAP_VERSION = 3            # the first map format on the 1 m grid
SUBCELLS = 4               # nudge steps per cell (TilePlacement.SubcellsPerCell)
MAX_NUDGE = SUBCELLS - 1
CELL_METERS = 1            # what a converted sidecar says its footprint counts
PPM_MARK = "metadata/pixels_per_meter"   # on a converted scene's root node
PPM = 64

# ------------------------------------------------------------------ sidecars


def sidecar_is_terrain(data) -> bool:
    """A kind that is painted cell by cell: ground, an autotiled fill (lava), a rule zone
    (`TilePlacement.IsGridLocked`)."""
    role = str(data.get("role", "")).lower()
    return role in ("ground", "rule") or bool(data.get("autotileGroup"))


def upgrade_sidecar(data) -> bool:
    """Bring one sidecar dict onto the 1 m grid, in place. Returns False when it already is.

    A one-cell terrain kind stays one cell (its placements are split instead); every other
    footprint doubles. A strip atlas painted on the 2 m cell says so: `autotileSpan` 2.
    Key order is kept, new keys go beside the ones they belong to.
    """
    if data.get("cellMeters") == CELL_METERS:
        return False
    fp = dict(data.get("footprint") or {})
    w, h = int(fp.get("w", 1)), int(fp.get("h", 1))
    if not (sidecar_is_terrain(data) and w == 1 and h == 1):
        w, h = w * FACTOR, h * FACTOR
    out = {}
    for key, value in data.items():
        if key in ("cellMeters", "autotileSpan"):
            continue
        out[key] = {"w": w, "h": h} if key == "footprint" else value
        if key == "footprint":
            out["cellMeters"] = CELL_METERS
        if key == "autotileVariants" and data.get("autotileKind") == "layered_hill_strip":
            out["autotileSpan"] = FACTOR
    if "footprint" not in data:
        out["footprint"] = {"w": w, "h": h}
        out["cellMeters"] = CELL_METERS
    if data.get("autotileKind") == "layered_hill_strip" and "autotileSpan" not in out:
        out["autotileSpan"] = FACTOR
    data.clear()
    data.update(out)
    return True


# ---------------------------------------------------------------------- maps


def _nudge_range(cell, span, grid):
    lo = max(-MAX_NUDGE, -cell * SUBCELLS)
    hi = min(MAX_NUDGE, (grid - cell - span) * SUBCELLS)
    return min(lo, 0), max(hi, 0)


def _carry(old_quarters):
    """An old nudge (quarters of a 2 m cell) as whole new cells + quarters of a 1 m cell."""
    steps = abs(old_quarters) * FACTOR
    sign = (old_quarters > 0) - (old_quarters < 0)
    return sign * (steps // SUBCELLS), sign * (steps % SUBCELLS)


def _clamp(v, lo, hi):
    return max(lo, min(hi, v))


def upgrade_map(doc, tiles, strict=True) -> bool:
    """Bring a map document (a dict as loaded from JSON) onto the 1 m grid, in place.
    Returns False when it already is (Version >= 3).

    `tiles`: tile id -> dict(w, h, locked) with the footprint in 1 m CELLS
    (`render_map_preview.load_tiles()`). With `strict` an unknown id is an error; otherwise
    the tile is kept at twice its coordinates, which is what the game does.
    """
    if int(doc.get("Version", 1)) >= MAP_VERSION:
        return False

    rules = doc.get("FoeSpawnRules")
    if isinstance(rules, dict):
        if rules.get("CrabMaxCellY") is not None:
            rules["CrabMaxCellY"] = rules["CrabMaxCellY"] * FACTOR + (FACTOR - 1)
        if rules.get("SeagullMinCellY") is not None:
            rules["SeagullMinCellY"] = rules["SeagullMinCellY"] * FACTOR

    for layer in doc.get("Layers") or []:
        old_w, old_h = int(layer["GridW"]), int(layer["GridH"])
        out = []
        for tile in layer.get("Tiles") or []:
            info = tiles.get(tile["DefId"])
            if info is None and strict:
                raise KeyError(f"{doc.get('Id')}: unknown tile '{tile['DefId']}' "
                               f"(no sidecar and not in render_map_preview.LEGACY)")
            x, y = int(tile["X"]), int(tile["Y"])
            rest = {k: v for k, v in tile.items() if k not in ("DefId", "X", "Y", "SubX", "SubY")}
            locked = info is not None and bool(info.get("locked"))

            if locked and info["w"] == 1 and info["h"] == 1:
                for dy in range(FACTOR):
                    for dx in range(FACTOR):
                        out.append({"DefId": tile["DefId"], "X": x * FACTOR + dx, "Y": y * FACTOR + dy, **rest})
                continue

            sub_x, sub_y = int(tile.get("SubX") or 0), int(tile.get("SubY") or 0)
            if info is None:
                sub_x, sub_y = _clamp(sub_x, -MAX_NUDGE, MAX_NUDGE), _clamp(sub_y, -MAX_NUDGE, MAX_NUDGE)
            elif locked:
                sub_x = sub_y = 0
            else:
                old_span_w, old_span_h = max(1, -(-info["w"] // FACTOR)), max(1, -(-info["h"] // FACTOR))
                sub_x = _clamp(sub_x, *_nudge_range(x, old_span_w, old_w))
                sub_y = _clamp(sub_y, *_nudge_range(y, old_span_h, old_h))
            (cells_x, quarters_x), (cells_y, quarters_y) = _carry(sub_x), _carry(sub_y)
            new = {"DefId": tile["DefId"], "X": x * FACTOR + cells_x, "Y": y * FACTOR + cells_y}
            if quarters_x:
                new["SubX"] = quarters_x
            if quarters_y:
                new["SubY"] = quarters_y
            new.update(rest)
            out.append(new)

        layer["Tiles"] = out
        layer["GridW"], layer["GridH"] = old_w * FACTOR, old_h * FACTOR
        for key in ("SwayAmplitudePx", "AutoScrollX", "AutoScrollY"):
            if key in layer and layer[key] is not None:
                layer[key] = layer[key] * FACTOR

    doc["Version"] = MAP_VERSION
    return True


def map_text(doc) -> str:
    """A map document as text, in the layout the map kit has always written: one line per
    document field, per layer field and per tile, so a map diff is a design diff."""
    lines = ["{"]
    keys = [k for k in doc.keys() if k != "Layers"]
    for k in keys:
        lines.append(f"  {json.dumps(k)}: {json.dumps(doc[k], ensure_ascii=False)},")
    lines.append('  "Layers": [')
    layers = doc.get("Layers") or []
    for li, layer in enumerate(layers):
        lines.append("    {")
        for k, v in layer.items():
            if k not in ("Tiles", "Objects"):
                lines.append(f"      {json.dumps(k)}: {json.dumps(v, ensure_ascii=False)},")
        # Tiles, then (a format-4 map, MapObjects.gdd) Objects: one line each.
        lists = ["Tiles"] + (["Objects"] if layer.get("Objects") else [])
        for n, key in enumerate(lists):
            lines.append(f'      "{key}": [')
            tl = layer.get(key) or []
            for ti, t in enumerate(tl):
                lines.append("        " + json.dumps(t, ensure_ascii=False) + ("," if ti < len(tl) - 1 else ""))
            lines.append("      ]" + ("," if n < len(lists) - 1 else ""))
        lines.append("    }" + ("," if li < len(layers) - 1 else ""))
    lines.append("  ]")
    lines.append("}")
    return "\n".join(lines) + "\n"


# -------------------------------------------------------------------- scenes

# Exported script properties that hold pixels (a hazard's box, a spawn point). A scene's
# other exported numbers are not lengths; a new pixel-valued export is added here.
PIXEL_EXPORTS = {"BoxSize", "SpawnPosition"}
# Exported numbers known not to be lengths, so the converter does not ask about them.
PLAIN_EXPORTS = {"MaxHP", "FireStack", "Knockback", "TickInterval", "Damage", "DebugMission", "DebugNodeLevel"}
SHAPE_FIELDS = {
    "RectangleShape2D": ("size",),
    "CircleShape2D": ("radius",),
    "CapsuleShape2D": ("radius", "height"),
    "SegmentShape2D": ("a", "b"),
    "SeparationRayShape2D": ("length",),
    "WorldBoundaryShape2D": ("distance",),
    "ConvexPolygonShape2D": ("points",),
    "ConcavePolygonShape2D": ("segments",),
}
SPRITES = {"Sprite2D", "AnimatedSprite2D"}
CONTROLS = {"Control", "ColorRect", "TextureRect", "Panel", "Label", "NinePatchRect"}
_NUM = re.compile(r"-?\d+(?:\.\d+)?(?:e-?\d+)?")


def _scale_number(text, factor):
    value = float(text) * factor
    if re.fullmatch(r"-?\d+", text):
        return str(int(round(value))) if float(value).is_integer() else repr(value)
    out = repr(round(value, 6))
    return out[:-2] if out.endswith(".0") and "." not in text else out


def _scale_value(value, factor):
    """Every number of a tscn value (`Vector2(1, 2)`, `12.5`, a packed array) times factor."""
    head = re.match(r"\s*[A-Za-z0-9_]*\(", value)
    if head:
        return value[:head.end()] + _NUM.sub(lambda m: _scale_number(m.group(0), factor), value[head.end():])
    return _NUM.sub(lambda m: _scale_number(m.group(0), factor), value)


def upgrade_scene_text(text, name="scene"):
    """Bring a scene's pixel numbers from 32 to 64 px per metre.

    Returns (new_text, notes): notes are the lines a person should read — what was left
    alone on purpose, and anything the rules do not cover. A scene already converted (its
    root carries `metadata/pixels_per_meter = 64`), or a scene that is interface and not
    world (its root is a Control or a CanvasLayer), comes back unchanged with one note.

    The rules, for a scene of the world:
      * a collision shape's size doubles (the shape resource, never a node's scale);
      * a node's `position` doubles, unless it sits under a sprite whose scale doubled;
      * a Sprite2D's `scale` doubles (2 when it had none): the texture stays, the body grows;
      * a Camera2D's limits double; a camera without a script also gets zoom 0.5 (a
        ShakeCamera2D sets its own, from `Units.ViewZoom`);
      * a Control drawn in the world (not under a CanvasLayer) has its offsets doubled;
      * exported pixel properties double (`PIXEL_EXPORTS`);
      * an instanced child keeps its scale: its own scene is converted by its own file.
    """
    notes = []
    blocks = re.split(r"(?m)^(?=\[)", text)
    head = [b for b in blocks if b.startswith("[node ")]
    if not head:
        return text, [f"{name}: no nodes; left alone"]
    root = head[0]
    if re.search(rf"(?m)^{re.escape(PPM_MARK)} = ", root):
        return text, [f"{name}: already at {PPM} px/m; left alone"]
    root_type = (re.match(r'\[node name="[^"]*" type="([^"]+)"', root) or [None, None])[1]
    if root_type in ("Control", "CanvasLayer") or (root_type or "").endswith("Container"):
        return text, [f"{name}: interface scene ({root_type}); left alone"]

    scripted = {}          # ext_resource id -> path, for telling a ShakeCamera2D
    for m in re.finditer(r'\[ext_resource type="Script" path="([^"]+)" id="([^"]+)"\]', text):
        scripted[m.group(2)] = m.group(1)

    node_types, doubled_sprites, canvas_layers = {}, set(), set()
    out = []
    for block in blocks:
        header = block.split("\n", 1)[0]
        sub = re.match(r'\[sub_resource type="([^"]+)"', header)
        if sub:
            fields = SHAPE_FIELDS.get(sub.group(1), ())
            def fix(m, fields=fields):
                return f"{m.group(1)} = {_scale_value(m.group(2), FACTOR)}" if m.group(1) in fields else m.group(0)
            block = re.sub(r"(?m)^(\w+) = (.*)$", fix, block)
            if sub.group(1) == "Animation":
                for path in re.findall(r'tracks/\d+/path = NodePath\("([^"]*)"\)', block):
                    prop = path.rsplit(":", 1)[-1]
                    if prop in ("position", "scale", "offset", "size", "global_position"):
                        notes.append(f"{name}: an animation moves '{path}' — its keys are pixels and were NOT converted; check by hand")
            out.append(block)
            continue

        node = re.match(r'\[node name="([^"]*)"(?: type="([^"]+)")?(?: parent="([^"]*)")?', header)
        if not node:
            out.append(block)
            continue
        nname, ntype, parent = node.group(1), node.group(2), node.group(3)
        path = nname if parent in (None, ".") else f"{parent}/{nname}"
        is_root = parent is None
        if is_root:
            path = "."
        instanced = ntype is None and "instance=" in header
        node_types[path] = ntype
        ancestors = [] if is_root else [p for p in (["."] + ["/".join(path.split("/")[:i]) for i in range(1, path.count("/") + 1)])]
        under_sprite = any(a in doubled_sprites for a in ancestors)
        under_layer = any(a in canvas_layers for a in ancestors)
        if ntype == "CanvasLayer":
            canvas_layers.add(path)

        body = block.split("\n")
        props = {m.group(1): i for i, line in enumerate(body) if (m := re.match(r"^([A-Za-z_/0-9]+) = ", line))}

        def scale_prop(key, factor=FACTOR):
            if key in props:
                i = props[key]
                k, v = body[i].split(" = ", 1)
                body[i] = f"{k} = {_scale_value(v, factor)}"
                return True
            return False

        def insert_after_header(line):
            body.insert(1, line)
            for k in list(props):
                if props[k] >= 1:
                    props[k] += 1

        if under_layer or ntype == "CanvasLayer":
            pass                                          # interface inside a world scene
        elif under_sprite:
            pass                                          # the sprite's doubled scale carries it
        else:
            scale_prop("position")
            if ntype in SPRITES:
                if not scale_prop("scale"):
                    if "texture" in props or "sprite_frames" in props:
                        # keep the property order Godot writes: scale goes after texture
                        at = props.get("texture", props.get("sprite_frames"))
                        body.insert(at + 1, "scale = Vector2(2, 2)")
                        notes.append(f"{name}: {path} had no scale; now 2 (art drawn at 32 px per metre)")
                    else:
                        notes.append(f"{name}: {path} has no texture in the scene — its script sizes it; check the script")
                doubled_sprites.add(path)
            elif ntype == "Camera2D":
                for key in ("limit_left", "limit_top", "limit_right", "limit_bottom", "offset"):
                    scale_prop(key)
                script = re.search(r'(?m)^script = ExtResource\("([^"]+)"\)', block)
                if script is None:
                    if not scale_prop("zoom", 1.0 / FACTOR):
                        body.insert(len(body) - (1 if body[-1] == "" else 0), "zoom = Vector2(0.5, 0.5)")
                    notes.append(f"{name}: {path} is a plain Camera2D; zoom set to 0.5 in the scene")
            elif ntype in CONTROLS or (ntype or "").endswith("Container"):
                changed = [scale_prop(k) for k in ("offset_left", "offset_top", "offset_right", "offset_bottom", "custom_minimum_size")]
                if any(changed):
                    notes.append(f"{name}: {path} is a {ntype} drawn in the world; its offsets doubled (font sizes, if any, were not)")
            elif instanced and "scale" in props:
                notes.append(f"{name}: {path} is an instance with its own scale ({body[props['scale']].split(' = ', 1)[1]}); kept — its scene is converted by its own file")
            elif ntype in ("Line2D", "Polygon2D", "CollisionPolygon2D", "Path2D"):
                for key in ("points", "polygon", "width", "offset"):
                    scale_prop(key)
            elif ntype in ("GPUParticles2D", "CPUParticles2D", "Light2D", "PointLight2D", "TileMap", "TileMapLayer", "NavigationRegion2D"):
                notes.append(f"{name}: {path} is a {ntype}; the converter has no rule for it — convert by hand")
            for key in list(props):
                if key in PIXEL_EXPORTS:
                    scale_prop(key)
                elif key[:1].isupper() and key not in PLAIN_EXPORTS and re.search(r"\d", body[props[key]].split(" = ", 1)[1]) \
                        and not body[props[key]].split(" = ", 1)[1].startswith(("ExtResource", "SubResource", "NodePath", '"', "&")):
                    notes.append(f"{name}: {path}.{key} = {body[props[key]].split(' = ', 1)[1]} — an exported number the converter does not know; "
                                 f"if it is pixels, double it and add it to PIXEL_EXPORTS")
        if is_root:
            end = len(body) - 1
            while end > 0 and body[end] == "":
                end -= 1
            body.insert(end + 1, f"{PPM_MARK} = {PPM}")
        out.append("\n".join(body))
    return "".join(out), notes
