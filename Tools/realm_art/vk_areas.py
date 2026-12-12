#!/usr/bin/env python3
"""The Vanilla Kingdom's four new areas (v0.14) as backdrop layer sets: Beach, Hill, Orchard, Garden.

Each approved area concept (`VKC-VK-BEACH-A`, `-HILL-A`, `-ORCHARD-A`, `-GARDEN-A`) was separated
in place, one run per layer (`Docs/Art/RealmRepaintPipeline.md` §10; prompts in
`vk_objects_prompts.json`): a SKY plate (sky, sun, open sea — nothing cut out), a FAR run (clouds,
far mountains, a far sail) and a MIDDLE run (the town, hills or castle across the water). The
playable things of these maps are OBJECTS (`vk_objects.py`), so a set here holds only what lies
behind the fight — the lean form of `vk_town.py` / `vk_castle.py`, one recipe for all four:

* **Sky** (parallax 0.02): the plate, graded row by row to its concept where the concept shows sky
  or sea; below the horizon the game draws the sea itself (`WaterFx ocean`: the generated sea).
* **Far** (0.06): every far piece, each with a reflection piece of its own if it stands in the
  sea (`WaterFx ripple`); far land lying flat on the horizon goes with the Sky.
* **Middle** (0.2): the town / hills / castle across the water, with its reflection.
* The Beach also gets the ground `ground.vk_sand` (a strip atlas from the SAND run's top band).

Usage:
    /opt/homebrew/bin/python3 Tools/realm_art/vk_areas.py [beach hill orchard garden] [--export] [--sheet DIR]

Without `--export` it only builds and prints; `--sheet DIR` writes `<area>_backdrop.jpg`, the set
composed at the start screen beside its concept.
"""
from __future__ import annotations

import sys
from pathlib import Path

import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
sys.path.insert(0, str(HERE.parents[1] / "Tools"))
import aikit as A  # noqa: E402
import art_originals  # noqa: E402
import backdrop as B  # noqa: E402
import common as C  # noqa: E402
import vk_castle as V  # noqa: E402
import vk_objects as O  # noqa: E402

REALM, SET = "VanillaKingdom", "vk"
AREAS = {
    "beach": dict(area="Beach", code="vks", cls="VanillaKingdomBeachTileSet", concept="VKC-VK-BEACH-A",
                  sky="VKC-VK-BEACH-SKY", far="VKC-VK-BEACH-FAR-B", mid="VKC-VK-BEACH-MIDDLE",
                  what="Vanilla Kingdom sunset beach"),
    "hill": dict(area="Hill", code="vkh", cls="VanillaKingdomHillTileSet", concept="VKC-VK-HILL-A",
                 sky="VKC-VK-HILL-SKY", far="VKC-VK-HILL-FAR", mid="VKC-VK-HILL-MIDDLE",
                 what="Vanilla Kingdom windmill hill above the city"),
    "orchard": dict(area="Orchard", code="vko", cls="VanillaKingdomOrchardTileSet", concept="VKC-VK-ORCHARD-A",
                    sky="VKC-VK-ORCH-SKY", far="VKC-VK-ORCH-FAR", mid="VKC-VK-ORCH-MIDDLE",
                    what="Vanilla Kingdom pomegranate orchard"),
    "garden": dict(area="Garden", code="vkg", cls="VanillaKingdomGardenTileSet", concept="VKC-VK-GARDEN-A",
                   sky="VKC-VK-GARD-SKY", far="VKC-VK-GARD-FAR", mid="VKC-VK-GARD-MIDDLE",
                   what="Vanilla Castle's royal garden"),
}


def src_dir(sheet_id: str) -> Path:
    p = art_originals.find(sheet_id)
    if p is None:
        raise SystemExit(f"{sheet_id}: original not found")
    return p.parent


def keyed(sheet_id: str, strict: bool) -> np.ndarray:
    """A layer run on magenta — or its own alpha when GPT Image returned it transparent."""
    im = Image.open(src_dir(sheet_id) / f"{sheet_id}.png")
    if im.mode == "RGBA" and (np.asarray(im.getchannel("A")) == 0).mean() > 0.2:
        return O.sheet(sheet_id)
    return (V.magenta_strict if strict else V.magenta)(src_dir(sheet_id), sheet_id)


def horizon_of(sky: np.ndarray) -> int:
    """The plate's strongest level edge between rows 200 and 750, away from the sun's columns."""
    lum = sky[..., :3] @ np.array([0.3, 0.59, 0.11], np.float32)
    sun_x = int(np.argmax(lum[100:700].max(axis=0)))
    cols = np.array([x for x in range(40, V.FW - 40) if abs(x - sun_x) > 220])
    grad = np.abs(np.diff(lum[200:750, cols], axis=0)).mean(axis=1)
    return 200 + int(np.argmax(grad)) + 1


def provenance(sheet_id: str) -> dict:
    s = O.recipe_sheet(sheet_id)
    return {"prompt": s["prompt"], "sourceImage": sheet_id, "model": "GPT Image 2.5 (Tripo Studio web)",
            "pipeline": "Tools/realm_art/vk_areas.py"}


def build(key: str):
    a = AREAS[key]
    concept = V.opaque(src_dir(a["concept"]), a["concept"])
    if concept.shape[:2] != (V.FH, V.FW):
        concept = np.clip(C.resize(concept, V.FW, V.FH), 0, 1)
    sky = V.opaque(src_dir(a["sky"]), a["sky"])
    far = keyed(a["far"], strict=True)
    mid = keyed(a["mid"], strict=False)
    horizon_y = horizon_of(sky)
    far[min(V.FH, horizon_y + 40):, :, 3] = 0.0              # far things end at the horizon (and their foot)
    if key == "orchard":
        # the orchard's Middle run painted the sun and a strip of its sea beside the hills: east of
        # x 1250 only land stays (greener than it is red, or dark)
        rgb = mid[..., :3]
        land = (rgb[..., 1] >= 0.8 * rgb[..., 0]) | (rgb.mean(axis=2) < 0.5)
        mid[:, 1250:, 3] = np.where(land[:, 1250:], mid[:, 1250:, 3], 0.0)
    # where the concept shows its background: it agrees with the sky plate there
    agree = np.abs(concept[..., :3] - sky[..., :3]).mean(axis=2) < 0.09
    covered = V.dilate((far[..., 3] > 0.2) | (mid[..., 3] > 0.2), 8)
    vis = agree & ~covered
    horizon_m = V.screen_y(horizon_y)
    bd = B.Backdrop(REALM, SET, "VK", a["cls"], horizon_m, V.CANVAS, provenance=provenance, area=a["area"])
    for name, px in (("Sky", 0.02), ("Far", 0.06), ("Middle", 0.2)):
        bd.layer(name, px)
    code = a["code"]
    ripple = set()

    def piece(tile, name, layer, img, box, subject, sheet, edge=False, pad_m=0.25):
        canvas, (xm, ym), size = V.inplace(img, box, edge=edge, pad_m=pad_m)
        bd.piece(tile, name, layer, canvas, size, (xm, ym - horizon_m), subject, sheet)

    sk = V.grade_rows(sky, concept, vis) if vis.sum() > 5000 else sky
    piece(f"deco.{code}_sky", f"{a['area']} Sky and Sea", "Sky", sk,
          (-1.0 * V.FPX, V.frame_y(-0.75), V.FW + 1.0 * V.FPX, V.frame_y(21.5)),
          "The evening sky, the low sun and its glow, the calm sea with the sun's path, down to the bottom.",
          a["sky"], edge=True, pad_m=0.0)

    def with_reflection(tile, name, layer, part, box, subject, sheet):
        V.trim_foot(part, sk)
        piece(tile, name, layer, part, box, subject, sheet)
        if box[3] >= horizon_y - 4:                          # it stands in the sea: it mirrors
            r = V.reflect(part, sk, horizon_y)
            if r is not None and (r[..., 3] > 0.05).sum() > 300:
                piece(tile + "_refl", name + " (reflection)", layer, r, V.alpha_box(r[..., 3], 0.02),
                      "Its reflection in the sea, made by code: mirrored about its waterline, fading, tinted.", sheet)
                ripple.add(tile + "_refl")

    fg = V.grade(far, concept, vis & (far[..., 3] > 0.9)) if (vis & (far[..., 3] > 0.9)).sum() > 2000 else far
    n = 0
    for mask, box in V.separate(fg[..., 3]):
        x0, y0, x1, y1 = box
        n += 1
        distant = abs(y1 - horizon_y) < 16 and (y1 - y0) < 0.4 * (x1 - x0) and y0 > 250
        with_reflection(f"deco.{code}_far_{n}", f"Far {n}", "Sky" if distant else "Far", fg * mask[..., None], box,
                        "A far thing of the view: a cloud, the hazy mountains, a far sail.", a["far"])
    mg = V.grade(mid, concept, vis & (mid[..., 3] > 0.9)) if (vis & (mid[..., 3] > 0.9)).sum() > 2000 else mid
    n = 0
    for mask, box in V.separate(mg[..., 3], min_px=1500):
        n += 1
        with_reflection(f"deco.{code}_mid_{n}", f"Middle {n}", "Middle", mg * mask[..., None], box,
                        "The land across the water: a town on its cliffs, green hills, the castle.", a["mid"])
    for p in bd.pieces:
        if p["tile"] == f"deco.{code}_sky":
            p["fx"] = B.ocean_fx(p)                          # the generated sea, the sun's path under the sun
        elif p["tile"] in ripple:
            p["fx"] = "ripple"
    return bd, concept, horizon_y


def sand_ground(bd) -> str:
    """`ground.vk_sand`: a strip atlas from the SAND run's top band over a streaked sand body."""
    sid = "VKC-VK-BEACH-SAND"
    sand = V.magenta(src_dir(sid), sid)
    rows = np.nonzero((sand[..., 3] > 0.5).mean(axis=1) > 0.9)[0]
    top = int(rows.min())
    slab = A.flatten_top(sand[top:top + 80, 40:V.FW - 40])
    grain = sand[top + 4:top + 20, 40:V.FW - 40]
    grain = grain[grain[..., 3] > 0.9][:, :3]
    base = np.median(grain, axis=0) * 0.9
    hexc = lambda c: "#%02X%02X%02X" % tuple(int(round(min(max(v, 0.0), 1.0) * 255)) for v in c)  # noqa: E731
    body = A.streaked(4, hexc(base), [(hexc(base * 0.92), 0.22), (hexc(base * 1.05), 0.12)], 1707, length=230.0, width=9.0)
    atlas = A.slab_atlas(slab, body, seed=1711, shade=C.rgb(hexc(base * 0.6)), reach=25, hard_from=40)
    atlas_path = C.save_fill(atlas, REALM, "Ground", "ground_vk_sand_atlas")
    path = C.save_fill(atlas[0:C.CELL, C.CELL:2 * C.CELL], REALM, "Ground", "ground_vk_sand")
    C.write_manifest(path, "ground.vk_sand", "Sunset Sand", "Ground", 1, 1,
                     "Vanilla Kingdom sunset beach sand in look C, cut from the SAND run (VKC-VK-BEACH-SAND) by "
                     "Tools/realm_art/vk_areas.py: its light top band over a streaked sand body.", fill=True,
                     autotile_group="terrain.vk_sand", autotile_kind="layered_hill_strip",
                     art_source="res://" + atlas_path.relative_to(C.REPO).as_posix(),
                     extra=dict(provenance(sid), autotileVariants=4, autotileSpan=2, tileSet=SET))
    bd.extra_defs.append('yield return RealmTiles.Ground(Set, Dir, "ground.vk_sand", "Sunset Sand", "%s", "ground_vk_sand", '
                         '"terrain.vk_sand");' % hexc(base))
    return hexc(base)


def main() -> None:
    args = sys.argv[1:]
    keys = [k for k in args if k in AREAS] or list(AREAS)
    out_dir = Path(args[args.index("--sheet") + 1]) if "--sheet" in args else None
    for key in keys:
        bd, concept, horizon_y = build(key)
        extra = ""
        if key == "beach" and "--export" in args:
            extra = " sand " + sand_ground(bd)
        print(f"{key:8} horizon row {horizon_y}  pieces {len(bd.pieces)}: " +
              ", ".join(f"{p['tile'].split('.', 1)[1]}@{p['layer']}" for p in bd.pieces) + extra)
        if "--export" in args:
            bd.export(f"{AREAS[key]['what']} at golden hour, mid-century gouache: one run per standard layer from the "
                      f"approved concept {AREAS[key]['concept']} (GPT Image 2.5, image-to-image), cut by Tools/realm_art/vk_areas.py.")
        if out_dir:
            out_dir.mkdir(parents=True, exist_ok=True)
            comp = bd.compose(camera_m=0.0, scale=32)
            rgb = comp[..., :3] if comp.shape[-1] == 4 else comp
            a = Image.fromarray((np.clip(rgb, 0, 1) * 255).astype(np.uint8))
            c = Image.fromarray((np.clip(concept[..., :3], 0, 1) * 255).astype(np.uint8)).resize(a.size)
            sheet = Image.new("RGB", (a.width * 2 + 16, a.height), (40, 40, 40))
            sheet.paste(c, (0, 0))
            sheet.paste(a, (a.width + 16, 0))
            sheet.save(out_dir / f"{key}_backdrop.jpg", quality=85)


if __name__ == "__main__":
    main()
