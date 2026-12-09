#!/usr/bin/env python3
"""The Kingdom of Horror's maps, edited again from the realm's OBJECTS (`Docs/_handoff/kh-art.md` §7).

The owner on the concepts (2026-12-09): "这样的地图也没有什么挑战性… 我们需要重新设计很多assets，然后重新编辑地图。"
So a map here is built the Vanilla Kingdom's way: from object kinds with their own colliders
(`Assets/Objects/KingdomOfHorror/`, cut by `Tools/realm_art/kh_objects.py`) on a ground of terrain
cells, with one main subject and a quiet backdrop (the sky and its moon, nothing repeated), and
each road is made harder with things that swing, give way or burn.

These are DRAFTS: they are written to `Maps/Drafts/`, which no run is dealt from (the catalogue
reads `Maps/` itself only), so the pool, `KhMapsCheck` and `RunWalkCheck` are untouched until the
owner accepts a map and it takes its old map's place.

    /opt/homebrew/bin/python3 Tools/realm_maps/build_kh_redo.py [H1]

Coordinates as in `build_kh_maps.py`: x in metres from the west edge, h in metres above the main floor.
"""
from __future__ import annotations

import json
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import build_kh_maps as B  # noqa: E402
import kh_dress as kd  # noqa: E402

REPO = B.REPO
OUT_DIR = REPO / "Maps" / "Drafts"
KIND_DIR = REPO / "Assets" / "Objects" / "KingdomOfHorror"
PX = 64.0
_kinds: dict = {}


def kind(kid: str) -> dict:
    if kid not in _kinds:
        _kinds[kid] = json.loads((KIND_DIR / f"{kid.split('.', 1)[1]}.object.json").read_text(encoding="utf-8"))
    return _kinds[kid]


def top_of(kid: str, tag: str | None = None):
    """A kind's standable top (its first one-way, or the one tagged `tag`): (west end, east end, height),
    metres from the pivot, the height that of its highest point (negative under a hanging pivot)."""
    for c in kind(kid).get("colliders", []):
        if c["role"] == "oneway" and (tag is None or tag in (c.get("tags") or [])):
            xs = [p[0] for p in c["points"]]
            return min(xs) / PX, max(xs) / PX, -min(p[1] for p in c["points"]) / PX
    raise B.MapError(f"{kid}: no one-way top" + (f" tagged {tag}" if tag else ""))


def put_top(m, kid: str, x_west: float, h_top: float, tag: str | None = None, **kw):
    """Place a kind so its standable top starts at `x_west` and lies at `h_top`. Returns the top's
    (west, east) ends. No Vine Zone cell comes near it (as `build_kh_maps.ledge`)."""
    x0, x1, up = top_of(kid, tag)
    m.place(kid, round(x_west - x0, 3), round(h_top - up, 3), **kw)
    west, east = x_west, x_west + (x1 - x0)
    m.keep_clear.append((west - 1, east + 1, h_top - 1, h_top + 3))
    return west, east


def deco(m, kid: str, x: float, h: float, layer=None, **kw):
    return m.place(kid, x, h, layer=layer, **kw)


# ---------------------------------------------------------------------------- H1

def hollow_yard(m):
    """H1 The Hollow Yard — "Cross the lava or ride the dragon" (64 x 36 m).

    The subject: the Lava Dragon, asleep on a length of the wall-walk over the lava channel, pouring
    its fall of lava off the wall's east end. The wall-walk is BROKEN either side of it.

    Low road (short, and it costs): from the west yard a hop onto a column standing in the lava, the low
    bridge with the gate's vine on it (9 m, thick, fast: cut it), a rotten plank bridge that gives way
    under you, then through the lava's curtain to a second column and the east yard.
    High road (open, haunted by souls): up the west tower's hoardings to the wall-walk, over a row of
    spikes, across a rotten bridge onto the dragon's wall; onto its saddle and its neck, and a jump from
    the neck clears the lava it pours; or down to a cage swinging on its chain beside the fall. The
    columns under the dragon's wall are a third way up, 5 m at a time.
    """
    S = B.STONE
    B.ground(m, 0, 20, 0, S)                                      # the yard, either side of the channel
    B.ground(m, 44, 64, 0, S)
    B.ground(m, 20, 44, -2, S)                                    # the channel's rock bed
    B.lava(m, 20, 44, -2, -1)                                     # lava, its surface at h -1
    for x0 in (6, 52):                                            # two towers over their passages (5 m high)
        B.ground(m, x0, x0 + 4, 15, S, down_to=5)

    # --- the high road, west to east
    for h in (5, 10):
        put_top(m, "kh.hoarding", 10.2, h)                        # hoardings up the west tower's inner face
        put_top(m, "kh.hoarding", 47.2, h)                        # and the east tower's
    put_top(m, "kh.stone_bridge", 10, 15)                         # the wall-walk's west length: x 10-18
    m.place("kh.iron_spikes", 15.5, 15)                           # a row of spikes on it
    put_top(m, "kh.rotten_bridge", 18.3, 15)                      # it gives way: x 18.3-21.5
    put_top(m, "kh.stone_bridge", 22.5, 15)                       # the dragon's wall: x 22.5-38.5
    put_top(m, "kh.stone_bridge", 30.5, 15)
    dragon_x = 34.2
    m.place("kh.lava_dragon", dragon_x, 15, oid="dragon")         # saddle x 32.8-35.6 at h 19.5; neck at h 20.4
    spout = next(s["at"] for s in kind("kh.lava_dragon")["sockets"] if s["name"] == "attach:spout")
    fall_x, fall_h = dragon_x + spout[0] / PX, 15 - spout[1] / PX
    B.lava(m, fall_x - 0.5, fall_x + 0.5, -1, fall_h - 0.4)       # the fall: a burning curtain, wall-top to channel
    put_top(m, "kh.hanging_cage", 40.6, 15, oid="cage")           # a cage swinging on its chain: x 40.6-42.6 at rest
    put_top(m, "kh.stone_bridge", 44, 15)                         # the wall-walk's east length: x 44-52

    # --- the columns under the dragon's wall: picture, but each top holds (a third way up)
    for x in (22.6, 36.4):
        for h in (2.2, 7.2, 12.2):
            put_top(m, "kh.stone_pier", x, h)

    # --- the low road
    put_top(m, "kh.stone_bridge", 26, 0)                          # the low bridge: x 26-34
    B.vine(m, "bridge_vine", 30, 0, "up", 9, 3, "fast", grown=True)
    put_top(m, "kh.rotten_bridge", 34.4, 0)                       # x 34.4-37.6, and it gives way
    put_top(m, "kh.stone_pier", 40.6, 2.2)                        # a column east of the curtain
    m.place("kh.brazier", 11.6, 0)                                # a brazier burns in each yard
    m.place("kh.brazier", 48.6, 0)

    B.mark(m, "spawn", 2, 0)
    B.mark(m, "respawn", 4, 0)
    B.mark(m, "respawn", 60, 0)
    B.mark(m, "nest", 14, 0, foe="crab")
    B.mark(m, "nest", 51, 0, foe="crab")
    B.soul_nest(m, 20, 23)
    B.soul_nest(m, 46, 23)
    B.goal(m, 3, 0, "claim")
    B.goal(m, 61, 0, "claim")
    B.goal(m, 27.5, 0, "claim")
    B.goal(m, dragon_x, 19.5, "claim")                            # on the dragon's saddle
    B.goal(m, 48, 15, "claim")
    B.goal(m, 32.5, 0, "protect")
    B.goal(m, 17, 0, "destroy")
    B.goal(m, 46, 0, "destroy")
    B.goal(m, 12, 15, "destroy")

    B.vine_zone(m, 17, 20, 0, 6)                                  # the yard's corners by the channel
    B.vine_zone(m, 44, 47, 0, 6)

    # --- the look: the sky and its moon, nothing repeated; the towers' and the walk's trimmings
    spawn = (2.0, 0.0)
    m.canvas = kd.load("Sky")["canvas"]
    kd.back_sets(m, "Sky", spawn)
    back = kd.back_layer(m, "Castle Back")
    for x in (8, 54):
        deco(m, "kh.battlement", x, 15, back)                     # crenels on the towers' tops
        deco(m, "kh.window_a", x, 9.0)                            # on the towers' faces (pictures on the battlefield)
        deco(m, "kh.wall_torch", x - 1.3, 6.2)
        deco(m, "kh.wall_torch_b", x + 1.3, 12.0)
    deco(m, "kh.banner", 14, 12.2, back)                          # banners hang under the walk
    deco(m, "kh.banner_b", 48, 12.2, back)
    deco(m, "kh.chain_hook", 41.6, 24.1, back)                    # the cage's chain runs on up
    kd.swap_ground(m, lambda d, x, h: "ground.khc_walk" if d == S else None)
    kd.hide(m)
    lava = kd.front_layer(m, "Castle Lava")
    for x in (20.0, 28.0, 36.0):                                  # the channel's lava
        kd.put(m, "deco.khc_lava", x, -5.0, lava)
    kd.put(m, "deco.khc_lavafall_foot", fall_x - 1.0, -2.0, lava)
    h = 0.0
    while h + 4.0 <= fall_h - 1.5:
        kd.put(m, "deco.khc_lavafall", fall_x - 1.0, h, lava)
        h += 4.0
    kd.put(m, "deco.khc_lavafall_top", fall_x - 1.0, h, lava)
    kd.put(m, "deco.khc_splash", fall_x - 2.0, -1.6, lava)


MAPS = {
    "H1": ("kh_hollow_yard_redo", "The Hollow Yard (redo)", "high-ground", 64, 36, -4, hollow_yard),
}


def build(key):
    map_id, name, band, w, h, bottom, make = MAPS[key]
    m = B.KhMap(map_id, name, w, h, bottom, band)
    m.field()
    make(m)
    return m.finish()


def main(argv):
    wanted = [a.upper() for a in argv] or list(MAPS)
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    for key in wanted:
        m = build(key)
        path = OUT_DIR / f"{m.id}.json"
        doc = m.write(path)
        objs = sum(len(layer.get("Objects", [])) for layer in doc["Layers"])
        tiles = [t for layer in doc["Layers"] for t in layer.get("Tiles", [])]
        zone = sum(1 for t in tiles if t["DefId"] == B.ZONE)
        print(f"wrote {path.relative_to(REPO)}: {m.w} x {m.h} m, {objs} objects, "
              f"{len(tiles) - zone} terrain cells, {zone} Vine Zone cells, format {doc['Version']}")


if __name__ == "__main__":
    main(sys.argv[1:])
