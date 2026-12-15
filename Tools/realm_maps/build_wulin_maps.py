"""Compose Wulin's three painted arenas in metres. Recut with bm_objects.py after art changes.

h=0 is the walking line. Only scenery moves in parallax. All playable surfaces and
climbing volumes belong to the objects, so a move in the editor carries their collision.
"""
from build_vk_greyboxes import lay_ground
from build_vk_maps import HIDDEN, WATER, near_water
from mapkit import ObjectMap, REPO


def scene(name, title, size, band, air, sky, anchor, drift, apron="stone"):
    m = ObjectMap("bm_"+name, title, "BM", *size, bottom=-6, canvas="#FFFCFA",
                  terrain=band, crab=100-air, seagull=air, stamp="2026-12-15T00:00:00.0000000Z")
    m.front = {"Apron": "bm."+apron}
    m.place("bm."+sky, *anchor, layer=m.farview("Sky", drift))
    return m


def cast(m, start, returns, walkers, flyers, claim, protect, destroy):
    m.marker("spawn", *start)
    for point in returns:
        m.marker("respawn", *point)
    for foe, points in [("crab", walkers), ("gull", flyers)]:
        for point in points:
            m.marker("nest", *point, foe=foe)
    for goal, points in [("claim", claim), ("protect", [protect]), ("destroy", destroy)]:
        for point in points:
            m.marker("goal", *point, **{"for": goal})
    return m.finish()


def wangyue():
    # 68 m (v0.22.15): every house at one scale with its white gable to the west, and the willow
    # given its own air at the east end. The canal stays 8 m and the arch spans it.
    m = scene("wangyue_lou", "望月楼", (68, 36), "sea-level", 60, "moonrise", (24, 4.5), (.02, .02), "quay")
    m.place("bm.far_village", 23, -2.1, layer=m.farview("Middle", (.23, 1), opacity=.62))
    m.field()
    lay_ground(m, "ground.bm_rock", [(0, 0), (20, 0), (20, -6), (28, -6), (28, 0), (68, 0)])
    # West bank, rear to front: the tower, the spring tree, the high gable, the gallery house and
    # the tea stall at the water. The landings alternate sides as they climb: the stall's roof
    # (river side), the gallery's main roof (west), the gable's roof (river side), its two wall
    # caps up to the tower's gallery (west) and the tower's east skirt (river side).
    m.place("bm.tea_tower", 8.5, 0)
    m.place("bm.spring_tree", 4, 0)
    m.place("bm.high_gable", 13, 0)
    m.place("bm.gallery_house", 8.86, 0)
    m.place("bm.tea_stall", 14.7, 0)
    # East bank: the court's stepped white gables face the water and take the second jump from the
    # gable's roof (12 m apart at 15.4 m). The river house stands behind the court's eave, the
    # bowl shop in front of it, and the willow keeps two metres of air on the bank to the east.
    m.place("bm.river_balcony", 48.6, 0)
    m.place("bm.east_court", 36.43, 0)
    m.place("bm.bowl_shop", 50.5, 0)
    m.place("bm.lantern_willow", 62.5, 0)
    m.place("bm.moon_bridge", 24, 0)
    m.place("bm.quay_lip", 11, 0)
    m.place("bm.quay_lip", 37, 0, flip=True)
    # A submerged solid stops swimmers. Keep it out of the terrain face so
    # the continuous moving water also covers the bottom metre of the picture.
    m.grey("solid", rect=[20, -6, 28, -5], tags=["bed"], props=HIDDEN)
    # Only the opening is swimmable. The quay continues its surface in front
    # of both banks. Nine contiguous 8 m mirrors overhang the map by 2 m each.
    m.grey("water", rect=[20, -6, 28, -1], tags=["water", "canal"], props=WATER)
    near_water(m, -2, 70, -1)
    return cast(m, (24, 4.5), [(13, 5.875), (50.5, 6)],
                [(1.5, 0), (66.5, 0), (10, 10), (43.3, 10.25), (13.5, 24.75)],
                [(1, 9), (2, 27), (20, 24), (24, 15), (40, 20), (58, 14), (66, 27)],
                [(5.5, 20), (13.4, 24.75), (30.6, 15.625), (37, 13), (49, 11.5)],
                (16, 5.875), [(4.5, 10), (15.5, 15.375), (6, 20), (36.5, 13), (51.5, 6)])


def yinzhu():
    m = scene("yinzhu_ge", "吟竹阁", (48, 48), "low-ground", 55, "jade_valley",
              (24, 4), (.12, .17), "meadow")
    fringe = m.farview("Distant bamboo", (.94, 1), opacity=.48)
    m.place("bm.distant_canes", 4.125, -.25, layer=fringe)
    m.place("bm.distant_thicket", 44, -.25, layer=fringe)
    m.field()
    lay_ground(m, "ground.bm_rock", [(0, 0), (48, 0)])
    # Keep the tall inner grove on the west and the oldest, bowed cane on the east.
    m.place("bm.bamboo_reed", 5.875, 0)
    m.place("bm.bamboo_arch", 41.5, 0)
    m.place("bm.bamboo_grove", 10.75, 0)
    m.place("bm.young_grove", 37.5, 0)
    m.place("bm.bamboo_seedling", 7, 0)
    m.place("bm.bamboo_sprouts", 39, 0)
    # Let the summit hide the shorter posts behind the rock.
    m.place("bm.yinzhu_pavilion", 24.75, 18.125)
    m.place("bm.jade_crag", 24, 0)
    return cast(m, (24, 0), [(10.375, 1.875), (35.5, 1)],
                [(5, 0), (44, 0), (20, 10.625), (29.5, 20.566), (21.25, 31.625)],
                [(7, 13), (39, 11), (15, 23), (33, 29), (24, 36)],
                [(4, 15), (28.375, 6.375), (22.5, 20.25), (43.75, 24), (26.625, 33.75)],
                (23.25, 20.333), [(10.375, 1.875), (35.5, 1), (27.375, 17.5),
                                  (20, 25.875), (29.75, 31.75)])


def huaisong():
    m = scene("huaisong_guan", "怀松观", (36, 72), "high-ground", 70, "silver_falls",
              (10.8, 13), (.10, .44))
    m.field()
    lay_ground(m, "ground.bm_rock", [(0, 0), (36, 0)])
    m.place("bm.courtyard_gate", 19, 0)
    m.place("bm.ancient_pine", 18, 0)
    return cast(m, (10, 0), [(15, 4.625), (23, 20), (24, 35.55)],
                [(2, 0), (33, 0), (14, 19), (18, 33.42), (27, 51.25)],
                [(7, 7), (32, 15), (6, 24), (25, 29), (10, 43), (32, 47), (9, 54), (30, 62)],
                [(8, 4.5), (25, 19.5), (6, 32.5), (31, 51.5), (18, 61)],
                (24, 35.55), [(21, 7.75), (23, 20), (11, 34.75), (22, 54.5), (29, 51.4)])


if __name__ == "__main__":
    for build in (wangyue, yinzhu, huaisong):
        arena = build()
        arena.write(REPO / "Maps" / (arena.id + ".json"))
        print(arena.id, arena.w, arena.h)
