"""Cut the colour-ink Wulin layers, then run Tools/realm_maps/build_wulin_maps.py.

Uses the realm manifest and full-size originals, just like the VK/KH kits. Measurements
are metres from the left edge and up from the foot of each cut, not map positions.
"""
import json
import math
import sys
from pathlib import Path

import numpy as np

import vk_objects as V
import vk_front as front
from vk_objects import A, PPM, ROOT, art_originals

sys.path.insert(0, str(ROOT / "Tools" / "map_objects"))
import objectkit

V.OUT = OUT = ROOT / "Assets/Objects/BambooMaze"
HOME = ROOT / "Docs/Art/Realms/BambooMaze"
SOURCES = {r["id"]: r for r in json.loads((HOME / "manifest.json").read_text())["images"]}
AREAS = {"S1": "望月楼", "L1": "吟竹阁", "H1": "怀松观"}


def sheet(sid):
    rgb = A.load_rgb(art_originals.find("BM-" + sid))
    if sid.endswith("-sky"):
        return np.dstack((rgb, np.ones(rgb.shape[:2], np.float32)))
    cut = A.key(rgb, soft=True, hue=.95)
    if sid in ("L1-wind", "L1-mist", "L1-shoots", "L1-fringe", "L1-leaffall"):
        # A yellow-green tip mixed with the key can read as coral even after
        # the standard grey-edge despill. Unmix the remaining magenta on foliage.
        leaves = cut[:int(len(cut) * .9)] if sid != "L1-leaffall" else cut
        spill = np.maximum(0, leaves[..., 0] - leaves[..., 1] - .025)
        keep = 1 - spill
        leaves[..., :3] = np.clip((leaves[..., :3] - spill[..., None] * (1, 0, 1))
                                   / keep[..., None], 0, 1)
        leaves[..., 3] *= keep
    return cut


def piece(sid, name, w=None, h=None, box=None, index=1, pivot=None, mirror=False, line_row=None):
    """Cut one piece. Give its height OR its width: the other follows the painting, one scale
    (a stretched painting is forbidden, v0.22.15). Both is the old two-scale fit, kept only for
    the 吟竹阁 and 怀松观 cuts until they are traced again. `mirror` turns the cut, so that every
    house of 望月楼 keeps its white gable on its left. `line_row` is the box row of the walking
    line when the cut reaches below it (the bridge's footing)."""
    row = SOURCES["BM-" + sid]
    src = sheet(sid)
    # Two tips cross the centre gutter at different heights on this sheet.
    if sid == "L1-wind":
        if index == 1:
            src[800:, 412:, 3] = 0
        else:
            src[:800, :452, 3] = 0
    x, y, r, b = box or (0, 0, src.shape[1], src.shape[0])
    cut = src[y:b, x:r]
    if mirror:
        cut = cut[:, ::-1]
    if w is not None and h is not None:
        img = A.resize(cut, w * PPM, h * PPM)
        pivot = (w * PPM / 2, h * PPM if pivot is None else pivot * PPM)
        scale, scale_x = h * PPM / (b-y), w * PPM / (r-x)
    else:
        if w is None:
            w = h * (r - x) / (b - y)
        else:
            h = w * (b - y) / (r - x)
        img = A.resize(cut, w * PPM, h * PPM)
        rows, cols = img.shape[:2]
        scale, scale_x = rows / (b-y), cols / (r-x)
        pivot = (cols / 2, rows if line_row is None else round(line_row * scale, 1))
    prov = dict(sheet=row["id"], piece=index, boxInSheet=[x, y, r, b],
                scale=round(scale, 5), scaleX=round(scale_x, 5), **({"mirrored": True} if mirror else {}),
                input=row["input"], model=row["model"], time=row["generated"],
                prompt=row["prompt"], source=row["source"], pipeline="Tools/realm_art/bm_objects.py")
    return V.Obj(sid[:2], name, "bm." + name, img, prov, pivot=pivot)


def roof(obj, tag, x0, x1, under=None, step=.25, sink=1/16, keep=.06):
    """A one-way top laid ON the painted roof from x0 to x1 m (from the cut's left edge): in each
    column the first paint under `under` m (the top of the cut when None) that has air above it,
    `sink` below that edge, so the feet stand on the tiles. Points closer than `keep` m to a
    straight run are dropped. Measured, never typed: a recut at another size keeps the line on
    its roof, and a house that is mirrored or substituted keeps its own eave (v0.22.15)."""
    a = obj.img[..., 3] > .5
    rows, cols = a.shape
    start = 0 if under is None else max(0, int(round(obj.pivot[1] - under * PPM)))
    pts = []
    n = max(1, round((x1 - x0) / step))
    for i in range(n + 1):
        xm = x0 + (x1 - x0) * i / n
        c = int(round(xm * PPM))
        col = a[:, max(0, c - 2):min(cols, c + 3)].any(axis=1)
        edge = col[start:].copy()
        edge[1:] &= ~col[start:-1]
        if start > 0:
            edge[0] &= not col[start - 1]
        if not edge.any():
            raise ValueError(f"{obj.name}: no painted top under {under} m at x {xm:.2f}")
        hit = start + int(np.argmax(edge))
        pts.append((xm, (obj.pivot[1] - hit) / PPM - sink))

    def simplify(run):
        if len(run) < 3:
            return run
        (ax, ay), (bx, by) = run[0], run[-1]
        far, at = 0.0, 0
        for k, (px, py) in enumerate(run[1:-1], 1):
            d = abs((by - ay) * px - (bx - ax) * py + bx * ay - by * ax) / math.hypot(bx - ax, by - ay)
            if d > far:
                far, at = d, k
        return simplify(run[:at + 1])[:-1] + simplify(run[at:]) if far > keep else [run[0], run[-1]]

    pts = [(round(x, 3), round(h, 3)) for x, h in simplify(pts)]
    line(obj, tag, *pts)
    return pts


def line(obj, tag, *points):
    obj.line("oneway", [(x*PPM, obj.pivot[1]-y*PPM) for x, y in points], [tag])


def climb(obj, tag, *points):
    obj.poly("soft", [(x*PPM, obj.pivot[1]-y*PPM) for x, y in points], [tag],
             tuning="softvolume.bm_" + ("pine" if obj.kit == "H1" else "bamboo_tall"),
             soft={"medium": True})


def crossing():
    yield piece("S1-sky", "moonrise", 40, 23, pivot=11.5)
    yield piece("S1-village", "far_village", w=37, box=(108, 232, 2048, 480))

    # One scale per piece (v0.22.15): each house is as tall as its storeys, about 5 m a floor, and
    # as wide as its painting then makes it. Every white gable faces west: the east bank's three
    # houses were painted facing the other way, so they are mirrored here, never in a map.
    # Each landing is traced on its own painted roof, so it moves, mirrors and substitutes with it.
    # A white wall's flat cap between its turned ends is a ledge, the same on every house.
    tower = piece("S1-watch", "tea_tower", h=28, box=(4, 10, 880, 1750))
    # The open gallery under the top roof stands on its floor beam at 20 m (the rail at 20.85 m
    # is not a floor), west of the middle post; the crown is the top roof's east skirt.
    line(tower, "balcony", (1.6, 20), (7, 20))
    roof(tower, "rooftop", 10.75, 13)
    yield tower

    stall = piece("S1-homes", "tea_stall", h=6.5, box=(46, 315, 625, 678))
    roof(stall, "rooftop", 2.75, 7.75)
    yield stall
    gallery = piece("S1-homes", "gallery_house", h=11.5, box=(736, 162, 1486, 678), index=2)
    roof(gallery, "ledge", .6, 2.4)
    roof(gallery, "rooftop", 3.4, 10.25)
    roof(gallery, "rooftop", 13.25, 15.75)               # the porch's own roof over its posts
    yield gallery
    gable = piece("S1-homes", "high_gable", h=19.5, box=(1644, 43, 2084, 678), index=3)
    roof(gable, "ledge", .6, 2.8)
    roof(gable, "ledge", 3.7, 4.6)
    roof(gable, "rooftop", 5.75, 11.25)
    yield gable

    balcony = piece("S1-east", "river_balcony", h=13.25, box=(52, 176, 638, 688), mirror=True)
    roof(balcony, "ledge", 1.2, 3.7)
    roof(balcony, "rooftop", 5, 13.5)
    yield balcony
    court = piece("S1-east", "east_court", h=16, box=(716, 20, 1399, 688), index=2, mirror=True)
    roof(court, "ledge", 1.3, 3.5)
    roof(court, "ledge", 4.4, 6)
    roof(court, "rooftop", 6.9, 10.25)
    roof(court, "rooftop", 10.75, 15.75)
    yield court
    shop = piece("S1-east", "bowl_shop", h=6.2, box=(1456, 266, 2100, 688), index=3, mirror=True)
    roof(shop, "rooftop", 1.75, 7.25)
    yield shop
    yield piece("S1-trees", "spring_tree", h=14, box=(9, 28, 705, 975))
    yield piece("S1-trees", "lantern_willow", h=10.5, box=(785, 28, 1530, 975), index=2)

    # The stone below the walking line extends one metre into the water.
    # Fit by the deck's length; the arch takes the height the painter gave it (crest 4.3 m).
    bridge = piece("S1-bridge", "moon_bridge", w=22, box=(16, 72, 2156, 650), line_row=473)
    rise = bridge.prov["scale"] / PPM                    # metres per painted row
    line(bridge, "deck", *[(x, round(row * rise, 3)) for x, row in [
        (0, 0), (1.5, 0), (3, 63), (5, 142), (7, 257), (9, 378), (10, 410), (11, 420),
        (12, 410), (13, 378), (15, 257), (17, 142), (19, 63), (20.5, 0), (22, 0)]])
    yield bridge
    # The foreground lip covers the feet of the arch. Collision is the solid
    # terrain directly beneath, so no duplicate platform at the waterline.
    # 18 m of the sheet's paving at one scale (v0.22.15): the sheet runs on past the old box,
    # which was half as wide and stretched to fit.
    lip = piece("H1-front", "quay_lip", h=2, box=(0, 146, 1656, 330), line_row=0)
    lip.kit = "S1"
    yield lip


def clearing():
    yield piece("L1-sky", "jade_valley", 40, 36, pivot=18)
    pavilion = piece("L1-gazebo", "yinzhu_pavilion", 14, 17.5, (35, 3, 1090, 1376))
    # The gallery crosses behind the summit. Follow the timber floor and
    # the two roof sweeps, leaving the finials and upturned tips clear.
    line(pavilion, "balcony", (3.125, 1.875), (4.75, 2.125), (8.125, 2.5),
         (10.375, 2.875), (12.75, 2.125))
    line(pavilion, "rooftop", (.75, 7.625), (2.25, 7.75), (4.5, 8.5), (9.5, 9.625),
         (11.5, 8), (12.875, 7.5))
    line(pavilion, "rooftop", (1.875, 13.5), (3.5, 13.5), (6.625, 14.75),
         (8.875, 15.625), (10.5, 14.25), (12, 13.625), (12.875, 13.375))
    yield pavilion

    # Trace the sunlit dome at the foot, the mossy left shoulder and the
    # ochre seam below the pavilion. The intervening washes stay open.
    crag = piece("L1-crag", "jade_crag", 19, 21.75, (12, 31, 1110, 1386), pivot=21.375)
    line(crag, "rock", (10.375, 5), (11.625, 5.875), (13.875, 6.375), (15.5, 6.125))
    line(crag, "rock", (4.125, 9.625), (5.5, 10.625), (7.25, 11.5), (8.625, 12.5))
    line(crag, "rock", (9.125, 16.125), (10.875, 16.875), (12.875, 17.5), (13.75, 17.5))
    yield crag

    yield piece("L1-fringe", "distant_canes", 12, 45, (36, 21, 473, 1509))
    yield piece("L1-fringe", "distant_thicket", 11, 38, (519, 181, 1008, 1509), 2)

    # Trace the stems, leaving the drooping leaves outside the climbing area.
    reed = piece("L1-wind", "bamboo_reed", 8.5, 21.5, (17, 30, 440, 1492))
    line(reed, "rock", (1.625, .75), (2.5, 1), (3.375, .875))
    climb(reed, "crown", (.75, .875), (3, .875), (2.875, 14), (3.875, 17.5),
          (6.25, 20.5), (4.375, 20.5), (2, 18), (.625, 14))
    yield reed

    grove = piece("L1-wind", "bamboo_grove", 11.75, 29.5, (420, 30, 1007, 1492), 2)
    line(grove, "rock", (4.125, 1.25), (5.5, 1.875), (6.875, 1.375))
    climb(grove, "crown", (3.875, 1.25), (7.625, 1.25), (8.5, 21.5),
          (8.125, 28.25), (6.375, 28.25), (4.25, 19))
    yield grove

    old = piece("L1-mist", "bamboo_arch", 10, 32, (10, 33, 433, 1496))
    line(old, "rock", (3.75, 1.375), (5.25, 2.125), (6.875, 1.625))
    climb(old, "crown", (4, 1.875), (6.875, 1.875), (9, 15.75),
          (8.125, 24.25), (6.625, 29.75), (4.25, 29.75), (5.875, 24), (6.625, 16))
    yield old

    fan = piece("L1-mist", "young_grove", 8.5, 16.5, (464, 53, 1012, 1494), 2)
    line(fan, "rock", (1, .625), (2.25, 1), (3.25, .875))
    climb(fan, "crown", (.875, .875), (3.375, .875), (5, 10), (6.75, 15.125),
          (5.125, 15.125), (2.25, 10), (.75, 7.75))
    yield fan

    yield piece("L1-shoots", "bamboo_sprouts", 5.25, 2.875, (86, 109, 1046, 629))
    yield piece("L1-shoots", "bamboo_seedling", 3.75, 2.5, (1283, 99, 2060, 616), 2)


def loose_leaves():
    src = sheet("L1-leaffall")
    for i, (left, right) in enumerate([(131, 351), (544, 784), (1010, 1175), (1413, 1633)]):
        cut = src[102:785, left:right]
        leaf = A.resize(cut, round(96 * cut.shape[1] / cut.shape[0]), 96)
        V.save_png(leaf, ROOT / "Assets/Vfx/BambooMaze" / f"leaf_{i}.png")


def pine():
    # The falls recede vertically as the player climbs. The gate stays at the roots.
    yield piece("H1-sky", "silver_falls", 37, 48, pivot=24)
    gate = piece("H1-gate", "courtyard_gate", 26, 10, (64, 180, 1608, 756))
    line(gate, "terrace", (.75, 4.5), (6, 4.5), (12, 4.75))
    line(gate, "rooftop", (13, 7.75), (17, 7.75), (20, 8.25), (22, 7.75))
    yield gate

    tree = piece("H1-near", "ancient_pine", 36, 66)
    # Four boughs. The sun-facing bark gives three separate climbing stretches.
    line(tree, "ledge", (12, 18.5), (17, 19.75), (20, 19), (23, 20), (28.5, 18.75))
    line(tree, "ledge", (5, 32), (11, 34.75), (14, 34.75), (18.5, 33.25),
         (22, 35), (26.5, 36.25), (31, 35))
    line(tree, "ledge", (14, 55.5), (19, 53.5), (22, 54.5), (27, 51.25), (31.5, 51.5))
    line(tree, "ledge", (14, 63.75), (18, 64), (22, 63.25), (26, 64))
    climb(tree, "trunk", (27.75, 11), (31, 11), (33, 17), (33, 22), (30, 22), (28, 18))
    climb(tree, "trunk", (30, 25), (33, 25), (34.5, 33), (31, 36), (28, 35), (30, 32))
    climb(tree, "trunk", (30, 39), (33, 39), (35, 44), (35, 50), (31, 52), (32, 44))
    for x, h, rx, ry in [(18, 20.75, 5.75, 1.5), (7, 35.25, 6.75, 2),
                         (15, 38.25, 5.75, 2), (16, 56.5, 5.5, 1.75), (27, 59.25, 4, 1.5)]:
        tree.ellipse("soft", (x*PPM, (66-h)*PPM, rx*PPM, ry*PPM), ["crown"],
                     tuning="softvolume.bm_pine", soft={"medium": True})
    yield tree


def partition(obj):
    """MapObjects §14. Keep the pivot in the base slice, all collision in its original frame."""
    h, w = obj.img.shape[:2]
    limit = 2048
    if w <= limit and h <= limit:
        return
    nx, ny = (w+limit-1)//limit, (h+limit-1)//limit
    px, py = obj.pivot
    for row in range(ny):
        for col in range(nx):
            x, y = col*w//nx, row*h//ny
            tile = obj.img[y:(row+1)*h//ny, x:(col+1)*w//nx]
            if x <= px < x+tile.shape[1] and y <= py and (py < y+tile.shape[0] or row == ny-1):
                base = tile
                obj.pivot = (px-x, py-y)
            elif tile[..., 3].any():
                part = f"r{row}c{col}"
                sprite = f"{obj.name}_{part}.png"
                if obj.name == "ancient_pine" and row == col == 0:
                    sprite = "pine_crown.png"
                obj.parts.append(dict(name=part, sprite=sprite, img=tile,
                                      pivotPx=[0, 0], at=[x-px, y-py]))
    obj.img = base


def export(area):
    ids = []
    for obj in area():
        if obj.kit == "L1":
            for c in obj.colliders:
                if c["role"] == "soft":
                    c["behaviour"] = {"type": "bambooRustle"}
        partition(obj)
        obj.write()
        kind = objectkit.kind_from_art(OUT / (obj.name + ".art.json"), "bm", "BambooMaze")
        # objectkit carries inline soft overrides but omits the borrowed plant tuning.
        for raw, target in zip(obj.colliders, kind["colliders"], strict=True):
            if "tuning" in raw:
                target["tuning"] = raw["tuning"]
        kind["tags"] = ["background"]
        objectkit.write_kind(OUT / (obj.name + ".object.json"), kind)
        ids.append(kind["id"])
        print(kind["id"], flush=True)
    return dict(id=obj.kit.lower(), name=AREAS[obj.kit], maps=[obj.kit], kinds=ids)


def faces():
    src = sheet("H1-front")
    # Recut the painted paving as a shallow quay. Leave the lower apron open
    # for the same moving sheet of water as the pool between the two banks.
    paving = front.solid(front.periodic(A.resize(src[146:330], 36*PPM, 2*PPM)))
    quay = np.pad(paving, ((0, 4*PPM), (0, 0), (0, 0)))
    V.save_png(quay, front.C.TILES_ROOT / "BambooMaze/Face/quay.png")
    for name, top, bottom in [("stone", 166, 330), ("meadow", 486, 664)]:
        strip = A.resize(src[top:bottom], 36*PPM, 6*PPM)
        V.save_png(front.solid(front.periodic(strip)), front.C.TILES_ROOT / "BambooMaze/Face" / (name+".png"))


if __name__ == "__main__":
    faces()
    loose_leaves()
    book = dict(realm="bm", name="Wulin 武林", areas=[export(a) for a in (crossing, clearing, pine)])
    (OUT / "bm.catalogue.json").write_text(json.dumps(book, indent=2, ensure_ascii=False) + "\n")
