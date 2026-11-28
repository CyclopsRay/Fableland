#!/usr/bin/env python3
"""Beach tile set — the Vanilla Kingdom's realm (VK), in its picked direction **VK-B**.

Art language: a mid-century gouache picture book. A mark is a flat opaque shape of chalky
matte paint whose edge runs dry; a form is two or three such shapes (light, mid, one deep
navy shadow). No outline, no gradient, no glow. Golden hour, lit from straight above, so a
piece may be mirrored. The style lock — palette, what is forbidden, the light cap on every
walkable top, how a wall and a roof are painted — is `Docs/Art/BeachTileSet.md`.

Unlike the other realm modules this one does not paint from nothing. *The image model
paints, code cuts*: the marks come from sheets generated in Tripo Studio (prompts in
`vkb_prompts.json`, originals not in git — `Tools/art_originals.py` finds them),
and this script keys them, cuts them, fits each piece on its footprint canvas, turns the
painted slab of ground into strip atlases and paints the one thing that has to tile over
sixteen cells — the sky — itself. Same originals in, same bytes out. `aikit.py` holds the
steps another realm would reuse; `Docs/Art/RealmRepaintPipeline.md` is the recipe.

Usage:  /opt/homebrew/bin/python3 Tools/realm_art/beach.py [--sheet out.png] [--src DIR] [--prompts]
"""

from __future__ import annotations

import json
import sys
from pathlib import Path

import numpy as np

import aikit as A
import common as C
from common import CELL, rgb

REALM = "VanillaKingdom"
SET = "vk"
RECIPE = Path(__file__).with_name("vkb_prompts.json")

# ---------------------------------------------------------------------- palette
# Sampled from the picked concept (Docs/Art/Realms/VanillaKingdom/concept/VK-B.jpg). The lock is in
# BeachTileSet.md; these are the swatches code paints with.
VANILLA = "#F4A89F"      # sky, top — also the realm's canvas colour
BLUSH = "#F7AE9C"
PEACH = "#FAB59A"
MELON = "#FBC3A0"
APRICOT = "#FBD2AA"      # the glow along the horizon
CREAM = "#FCE8C2"        # the sun, foam, every light cap
MAUVE = "#B9A3B6"        # far land and the sea's far edge
LAGOON = "#83B5B5"
TURQUOISE = "#739FB4"    # the sea
TIDE = "#628DA6"
SLATE = "#39414E"        # rock, lit
NAVY = "#1E3141"         # THE shadow colour; never black
ROCK = "#3A4960"         # the deep body of every cliff: one flat slate...
ROCK_DRAG = [("#42526A", 0.07), ("#334158", 0.06)]   # ...dragged with a few lighter and darker streaks

BRIEF = ("Mid-century gouache picture-book game sprite on a transparent ground: flat opaque shapes of chalky matte "
         "paint, dry-brush texture kept inside the shapes, no outlines, no ink lines, no gradients, no glow; every "
         "form built from two or three flat shapes (light, mid, one deep navy shadow), lit softly from directly "
         "above. A beach at golden hour: vanilla pink, peach, apricot, cream, warm sand, ochre, umber, turquoise, "
         "slate navy; never pure black. Orthographic side view, no cast shadow, no text.")

# What each generated sheet holds, in reading order: (tile id, name, role, w, h, folder, file stem, fit, subject).
SHEETS = {
    "VKB-VK-WIDE": [
        ("platform.sun_lounger", "Sun Lounger", "Platform", 3, 1, "Platform", "platform_sun_lounger", "deck",
         "A long low sun lounger lying flat: a coral-and-cream striped mattress — its top is the walking line — on a "
         "sun-bleached frame, a towel over one end."),
        ("platform.bench", "Beach Bench", "Platform", 2, 1, "Platform", "platform_bench", "deck",
         "A low driftwood bench: one thick pale plank — its top is the walking line — on two stubby legs."),
        ("hazard.bonfire", "Bonfire", "Hazard", 2, 1, "Hazard", "hazard_bonfire_flat", "stand",
         "A small campfire in a ring of slate-navy stones, flat flame shapes in apricot, coral and cream. Only the "
         "heart of the fire burns."),
    ],
    "VKB-VK-SKY": [
        ("deco.sun", "Sun", "Decoration", 2, 2, "Decoration", "deco_sun_chibi", "float",
         "A low evening sun: a plain cream disc. No face, no rays. (The sheet drew a thin ring round it; in the "
         "game the ring read as a target on whatever stood in front, and is cut away.)"),
        ("softvolume.cloud3x2", "Cloud (3x2)", "SoftVolume", 3, 2, "SoftVolume", "softvolume_cloud_large", "float",
         "A large flat bank of cloud, cream above an apricot underside. Enterable."),
        ("softvolume.cloud2x1", "Cloud (2x1)", "SoftVolume", 2, 1, "SoftVolume", "softvolume_cloud_medium", "float",
         "A long thin cloud, cream above an apricot underside. Enterable."),
        ("softvolume.cloud1x1", "Cloud (1x1)", "SoftVolume", 1, 1, "SoftVolume", "softvolume_cloud_small", "float",
         "A small round puff of cloud. Enterable."),
    ],
}
MAIN_ONLY = {"deco.sun"}     # pieces that keep only their largest part
GROUND = "VKB-VK-GROUND"     # two slabs, top to bottom: the beach, the grassy bank
SLAB_SCALE = 0.5             # sheet px -> atlas px: the cap is a quarter of a cell thick (0.5 m), stones about a metre


def recipe():
    return json.loads(RECIPE.read_text(encoding="utf-8"))


def prompt(sheet_id: str) -> str:
    data = recipe()
    return data["sheets"][sheet_id]["prompt"].format(**data["blocks"])


def original(src: Path, sheet_id: str) -> np.ndarray:
    return A.key(A.load_rgb(src / f"{sheet_id}.png"), despill="all", hue=0.30)


# ----------------------------------------------------------------------- ground

def body(seed: int) -> np.ndarray:
    """The bedrock under both slabs: one flat slate, dragged with a few dry streaks. It
    repeats down a whole cliff, so it carries almost nothing — the slab above it is where
    the eye goes. (Facets were tried first and read as wallpaper on a wall nineteen rows high.)"""
    return A.streaked(4, ROCK, ROCK_DRAG, seed, length=230.0, width=9.0)


def ground_atlases(src: Path):
    """(sand atlas, grass atlas) from the material sheet's two slabs."""
    sheet = original(src, GROUND)
    runs = A.bands(sheet[..., 3])
    if len(runs) != 2:
        raise ValueError(f"{GROUND}: expected two slabs, found {len(runs)} at rows {runs}")
    out = []
    for k, (y0, y1) in enumerate(runs):
        slab = A.flatten_top(sheet[y0:y1])
        out.append(A.slab_atlas(slab, body(101), seed=311 + 40 * k, shade=rgb(NAVY), reach=14, hard_from=56, scale=SLAB_SCALE))
    return out


# -------------------------------------------------------------------------- sky

def sky(seed: int = 7) -> np.ndarray:
    """`deco.vk_sky`, 16 x 14: the vanilla sky in five flat bands over a flat sea, painted at
    64 px a cell (it is far, and nothing in it is small). The bands meet along dry-brushed
    edges, never in a gradient; the glints on the water are short dashes of the sky's own
    apricot. It tiles in x, carries its sea colour to the bottom of the canvas (a far layer
    sinks as the camera climbs) and holds nothing that could be seen twice on one screen —
    the sun and the clouds are pinned pieces of their own."""
    px = CELL // 2
    wc, hc, horizon = 16, 14, 8.2
    H, W = hc * px, wc * px
    xx, yy = C.grid(H, W)
    img = C.new(H, W)
    img[..., :3] = rgb(VANILLA)
    img[..., 3] = 1.0

    def brushed(row, colour, k, reach=20.0, sway=14.0):
        """Lay `colour` below `row` (cells), its upper edge dragged out in dry bristle streaks."""
        swell = (C.field(H, W, 1.0, seed + 3 * k, octaves=2, period_px=(W, 0), stretch=(W / 3.0, 9000.0)) - 0.5) * sway
        streak = C.field(H, W, 1.0, seed + 3 * k + 1, octaves=3, period_px=(W, 0), stretch=(96.0, 2.4))
        edge = row * px + swell + (streak - 0.5) * reach
        C.over(img, rgb(colour), C.smoothstep(-0.8, 0.8, yy - edge))

    for k, (row, colour) in enumerate([(3.2, BLUSH), (4.9, PEACH), (6.2, MELON), (7.3, APRICOT)]):
        brushed(row, colour, k)
    # the sea: its far edge takes the haze, then three flat bands of water, darkest at the foot
    C.over(img, rgb(MAUVE), C.smoothstep(-0.7, 0.7, yy - horizon * px))
    for k, (row, colour) in enumerate([(horizon + 0.16, LAGOON), (horizon + 0.75, TURQUOISE), (horizon + 2.6, TIDE)]):
        brushed(row, colour, 10 + k, reach=12.0, sway=5.0)
    # glints: dashes of evening light lying on the water, thinning toward the viewer
    # (they stop well above the ground line: the band the fighters stand against stays flat)
    dash = C.field(H, W, 1.0, seed + 71, octaves=2, period_px=(W, 0), stretch=(44.0, 1.6))
    depth = (yy - (horizon + 0.14) * px) / (1.25 * px)
    lit = C.smoothstep(0.0, 0.10, depth) * (1.0 - C.smoothstep(0.30, 1.0, depth))
    C.over(img, rgb(APRICOT), C.smoothstep(0.72, 0.76, dash) * lit * 0.9)
    C.over(img, rgb(CREAM), C.smoothstep(0.82, 0.85, dash) * lit * 0.8)
    return img


# ----------------------------------------------------------------------- export

def _provenance(sheet_id: str) -> dict:
    return {"tileSet": SET, "source": sheet_id, "model": recipe()["model"],
            "pipeline": "Tools/realm_art/beach.py (aikit: key, cut, fit)"}


def build(src: Path):
    """[(tile id, name, role, w, h, folder, stem, image, subject, extra), ...]"""
    out = []
    sand, grass = ground_atlases(src)
    edges = {"top": "open-air-ok", "right": "same-fill", "bottom": "same-fill", "left": "same-fill"}
    out.append(("ground.sand", "Beach Sand", "Ground", 1, 1, "Ground", "ground_sand_seamless", sand,
                "The beach in cross-section: pale cream-and-peach sand in long dry strokes over an ochre rim and a "
                "course of faceted rock, on deep navy bedrock. The sand is the light cap: where you can stand.",
                dict(fill=True, group="terrain.sand_hill", sheet=GROUND, edges=edges)))
    out.append(("ground.grass", "Grass", "Ground", 1, 1, "Ground", "ground_grass_seamless", grass,
                "A grassy bank in cross-section: chalky sage turf with a paler top edge over dark earth and the same "
                "faceted rock, on deep navy bedrock. Cliffs, terraces and the arena's walls are built of it.",
                dict(fill=True, group="terrain.coastal_grass", sheet=GROUND, edges=edges)))
    for sheet_id, pieces in SHEETS.items():
        sheet = original(src, sheet_id)
        boxes = A.objects(sheet[..., 3])
        if len(boxes) != len(pieces):
            raise ValueError(f"{sheet_id}: expected {len(pieces)} pieces, found {len(boxes)}: {boxes}")
        for box, (tid, name, role, w, h, folder, stem, fit, subject) in zip(boxes, pieces):
            x0, y0, x1, y1 = A.trim(sheet[..., 3], box)
            crop = sheet[y0:y1, x0:x1]
            if tid in MAIN_ONLY:
                crop = A.main_only(crop)
            img = A.place(crop, w, h, mode=fit)
            if fit == "deck":
                A.light_cap(img, CREAM)          # the lock: every walkable top carries a light cap
            out.append((tid, name, role, w, h, folder, stem, img, subject,
                        dict(sheet=sheet_id, walk=6 if fit == "deck" else None)))
    out.append(("deco.vk_sky", "Vanilla Sky (far)", "Decoration", 16, 14, "Decoration", "deco_vk_sky", sky(),
                "The evening sky in five flat bands, vanilla pink down to an apricot glow, over a flat turquoise sea "
                "with dashes of light on it. Bands meet along dry-brushed edges. Tiles horizontally; solid to the "
                "bottom. Painted by code (beach.py, sky()).", dict(painted=True)))
    return out


def export(sheet_path=None, src: Path | None = None):
    src = Path(src) if src else A.ORIGINALS
    wanted = [GROUND] + list(SHEETS)
    missing = [s for s in wanted if not (src / f"{s}.png").is_file()]
    if missing:
        # The originals are 1-2 MB each and are not in git. Without them there is nothing to
        # cut; the assets already in the repository stay as they are.
        print(f"  skipped: no originals for {', '.join(missing)} in {src} (pass --src DIR)")
        return
    review = []
    for (tid, name, role, w, h, folder, stem, img, subject, extra) in build(src):
        if extra.get("fill"):
            atlas_path = C.save_fill(img, REALM, folder, stem + "_atlas")
            path = C.save_fill(img[0:CELL, CELL:2 * CELL], REALM, folder, stem)
            note = dict(_provenance(extra["sheet"]), autotileVariants=4, edges=extra["edges"])
            note["pipeline"] = "Tools/realm_art/beach.py (aikit: key, flatten, wrap, slab_atlas)"
            C.write_manifest(path, tid, name, role, w, h, prompt(extra["sheet"]) + " SUBJECT: " + subject, fill=True,
                             autotile_group=extra["group"], autotile_kind="layered_hill_strip",
                             art_source="res://" + atlas_path.relative_to(C.REPO).as_posix(), extra=note)
            review.append((tid, img, 16, 4))
        elif extra.get("painted"):
            path = C.save_fill(img, REALM, folder, stem)
            C.write_manifest(path, tid, name, role, w, h, BRIEF + " SUBJECT: " + subject, extra={"tileSet": SET})
            review.append((tid, img, w, h))
        else:
            path = C.save_sprite(img, REALM, folder, stem, walk_top=extra.get("walk"))
            C.write_manifest(path, tid, name, role, w, h, prompt(extra["sheet"]) + " SUBJECT: " + subject,
                             extra=_provenance(extra["sheet"]))
            review.append((tid, img, w, h))
        print(f"  {tid:28s} {img.shape[1]}x{img.shape[0]}  -> {path.relative_to(C.REPO)}")
    if sheet_path:
        C.contact_sheet(review, sheet_path, bg=(244, 168, 159), cell_px=56, cols_px=1700)
        print("sheet:", sheet_path)


if __name__ == "__main__":
    if "--prompts" in sys.argv:
        for sheet_id in recipe()["sheets"]:
            print(f"== {sheet_id} [{recipe()['sheets'][sheet_id]['aspect']}]\n{prompt(sheet_id)}\n")
        sys.exit(0)
    export(sys.argv[sys.argv.index("--sheet") + 1] if "--sheet" in sys.argv else None,
           sys.argv[sys.argv.index("--src") + 1] if "--src" in sys.argv else None)
