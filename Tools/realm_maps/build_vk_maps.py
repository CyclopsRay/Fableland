#!/usr/bin/env python3
"""The Vanilla Kingdom's ten maps (`Docs/VanillaKingdomMaps.gdd`), built with the realm's art.

    python3 Tools/realm_maps/build_vk_maps.py [S1 H1 ... | vk_sunset_beach ...]

Writes `Maps/vk_<name>.json`: shipped maps, dealt to runs by their band (`sea-level`, `low-ground`,
`high-ground`; the castle maps serve `boss` at LV4). Each map starts from its blueprint
(`Docs/VanillaKingdomMaps/blueprints.json`, the greybox `build_vk_greyboxes.py` writes from it) and
is FITTED TO THE ART: every object is a rigged kind of `Assets/Objects/VanillaKingdom/`, placed where
the blueprint wants the thing, and every goal, nest and perch stands on what the art can hold — a
kind's own socket or collider top, never a number typed beside it. Where the art's measured heights
differ from the design's (`Docs/_handoff/vk-art-kit.md`), the map follows the art and the jump
budget of the GDD's §2.1 (a ground jump rises 8 m; 6 m lands clean; gaps ≤ 4 m unless something
carries you).

Layers, back to front: the area's backdrop set (`Assets/Sprites/Tiles/VanillaKingdom/Backdrop/<area>`,
laid by `backdrops.lay` on a 2 m plan and carried to the 1 m grid by the game's own rule), the
battlefield (terrain on the 1 m grid, then the objects in draw order), the set's front pieces.

Helpers under the art — a sea's water, a seabed, a bank's exact slope — are greybox shapes with
`draw: none` (`MapObjectArt.IsHiddenHelper`): they collide, the editor shows them, play does not.
"""

from __future__ import annotations

import json
import math
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(REPO / "Tools" / "realm_maps"))
import backdrops  # noqa: E402
import mapkit  # noqa: E402
from mapkit import Map, MapError, ObjectMap, PX, object_kinds  # noqa: E402

REALM = "VanillaKingdom"
CANVAS = "#F4A89F"              # the realm's sunset sky (the backdrop sets' canvas)
OUT_DIR = REPO / "Maps"
HIDDEN = {"draw": "none"}
ALL_GOALS = ("claim", "protect", "destroy", "slaughter")


# ------------------------------------------------------------------ the art's numbers

def kind(k):
    try:
        return object_kinds()[k]
    except KeyError:
        raise MapError(f"unknown kind '{k}'") from None


def sock(k, name, flip=False):
    """A kind's socket as (dx, dh) metres from its pivot (h up), mirrored with the copy."""
    for s in kind(k).get("sockets") or []:
        if s.get("name") == name:
            x, y = s["at"]
            return ((-x if flip else x) / PX, -y / PX)
    raise MapError(f"'{k}' has no socket '{name}'")


def _points(c):
    g = c.get("geometry") or c
    shape = g.get("shape")
    if shape in ("polyline", "polygon"):
        return [(float(x), float(y)) for x, y in g["points"]]
    cx, cy = g.get("center") or [0, 0]
    if shape == "ellipse":
        w, h = g["size"]
        return [(cx + w / 2 * math.cos(a / 16 * math.pi), cy + h / 2 * math.sin(a / 16 * math.pi)) for a in range(32)]
    if shape == "rect":
        w, h = g["size"]
        return [(cx - w / 2, cy - h / 2), (cx + w / 2, cy - h / 2), (cx + w / 2, cy + h / 2), (cx - w / 2, cy + h / 2)]
    if shape == "circle":
        r = g["radius"]
        return [(cx + r * math.cos(a / 16 * math.pi), cy + r * math.sin(a / 16 * math.pi)) for a in range(32)]
    raise MapError(f"no outline for shape '{shape}'")


def span(k, tag, flip=False, part=None):
    """(x0, x1, top) metres from the pivot of the first collider tagged `tag`: its width and its
    highest point (h up). `part` looks in a part's colliders, in the part's frame."""
    cols = kind(k).get("colliders") or []
    if part:
        cols = mapkit.kind_part(k, part).get("colliders") or []
    for c in cols:
        if tag in (c.get("tags") or []):
            pts = _points(c)
            xs = [(-x if flip else x) / PX for x, _ in pts]
            return (min(xs), max(xs), max(-y / PX for _, y in pts))
    raise MapError(f"'{k}' has no collider tagged '{tag}'")


# ------------------------------------------------------------------ the map and its layers

def lay_backdrop(m, area, spawn, front=False):
    """The area's backdrop layer set (`backdrops.load`; its front pieces with `front`), each piece an
    OBJECT on its parallax layer, where `backdrops.lay` would put its tile — on the start screen,
    composed around the spawn's marker point (the parallax anchor of the arena and the Playtest).

    Objects, not tiles: a tile cannot start left of its layer's west edge, so with a spawn less than
    half a screen from the west edge a plate laid as tiles is pushed east and the screen's west part
    shows the bare canvas (the old VK maps all spawned 19.5 m in). An object needs only its pivot
    inside the layer; its art may hang past the edge. The tile kinds' living water (`WaterFx`) comes
    with them (`MapObjectArt` draws an adapter as its tile)."""
    data = backdrops.load(REALM, area)
    vw, vh = data["viewMeters"]
    py = data["parallaxY"]
    ax, ay = float(spawn[0]), m.top_h - (float(spawn[1]) + 1.0)            # metres from the top left
    c0x = min(max(ax, vw / 2), max(vw / 2, m.w - vw / 2))                 # the camera at the start
    c0y = min(max(ay, vh / 2), max(vh / 2, m.h - vh / 2))
    tiles = mapkit.preview.load_tiles()
    for spec in data["layers"]:
        if bool(spec["front"]) != front or not spec["pieces"]:
            continue
        if spec["loopMeters"] > 0:
            raise MapError(f"{m.name}: backdrop layer '{spec['name']}' loops; lay it with backdrops.lay")
        px = spec["parallaxX"]
        grid_w = int(math.ceil(max(m.w, m.w * px))) + int(math.ceil(vw))
        grid_h = m.h + int(math.ceil(vh * 2))
        layer = mapkit.Layer(m, "closeview" if front else "farview", spec["name"], grid_w, grid_h,
                             (px, 1.0 if front else py), False, False, None, spec["opacity"],
                             (spec["driftMetersPerSecond"] * PX, 0.0))
        m.layers.append(layer)
        lpy = 1.0 if front else py
        for piece in spec["pieces"]:
            w, h = tiles[piece["tile"]]["w"], tiles[piece["tile"]]["h"]
            top = ay + (data["horizonMeters"] + piece["atMeters"][1] - vh / 2) + lpy * (c0y - ay)
            if "seenFromMeters" in piece:
                left = ax + px * (c0x + piece["seenFromMeters"] - ax) - w / 2.0
            else:
                left = ax + (piece["atMeters"][0] - vw / 2) + px * (c0x - ax)
            m.place(piece["tile"], round(left + w / 2.0, 3), round(m.top_h - (top + h), 3), layer=layer)


def new_map(map_id, name, band, w, h, bottom, crab, gull, area, spawn, front=True):
    """A sealed metre-mode map with its band's goals, its area's far backdrop and an empty field.
    `front`: lay the set's front pieces too (the Town set's were composed for the harbour's quay
    edge — a boat and a palm — and stand in a street's way)."""
    boss = band == "boss"
    m = ObjectMap(map_id, name, "VK", w, h, bottom=bottom, canvas=CANVAS, terrain="*" if boss else band,
                  goals=("boss",) if boss else ALL_GOALS, hardship=(4,) if boss else (), crab=crab, seagull=gull)
    m.area, m.spawn_at, m.front = area, spawn, front
    lay_backdrop(m, area, spawn)
    m.field()
    return m


def done(m):
    """The front backdrop pieces, the spawn marker, the checks mapkit makes; then the file."""
    m.marker("spawn", *m.spawn_at)
    if m.front:
        lay_backdrop(m, m.area, m.spawn_at, front=True)
    m.finish()
    path = OUT_DIR / f"{m.id}.json"
    doc = m.write(path)
    field = next(l for l in doc["Layers"] if l["Role"] == "battlefield")
    print(f"wrote {path.relative_to(REPO)}: {len(field.get('Objects', []))} objects, "
          f"{len(field['Tiles'])} terrain cells, {len(doc['Layers'])} layers")
    return doc


def ground(m, def_id, pts):
    """Terrain under a polyline of [x, h]: every 1 m cell wholly under it; where the line leaves the
    grid (a slope, a fractional floor) a hidden exact solid carries the walking line."""
    layer = m.battlefield
    for cx in range(layer.grid_w):
        lows = []
        for x in [cx + 1e-3, cx + 1 - 1e-3] + [p[0] for p in pts if cx < p[0] < cx + 1]:
            hs = [h0 + (x - x0) / (x1 - x0) * (h1 - h0) for (x0, h0), (x1, h1) in zip(pts, pts[1:])
                  if x0 != x1 and min(x0, x1) - 1e-6 <= x <= max(x0, x1) + 1e-6]
            if not hs:
                lows = None
                break
            lows.append(min(hs))
        if not lows:
            continue
        low = min(lows)
        for r in range(layer.grid_h):
            top = m.top_h - r
            if top - 1 >= m.bottom - 1e-6 and top <= low + 1e-6 and layer.free(cx, r):
                layer.put(def_id, cx, r)
    for (x0, h0), (x1, h1) in zip(pts, pts[1:]):
        if x0 == x1 or (h0 == h1 and float(h0).is_integer() and float(x0).is_integer() and float(x1).is_integer()):
            continue
        floor = max(math.floor(min(h0, h1) + 1e-6) - 1, m.bottom)
        m.grey("solid", pts=[[x0, h0], [x1, h1], [x1, floor], [x0, floor]], tags=["ground"], props=HIDDEN)


def goal(m, x, h, *what):
    """A goal marker whose FEET stand at (x, h) (its point is a metre above), for these missions."""
    return m.marker("goal", x, h, **{"for": ",".join(what)})


def at_socket(m, what, k, x, h, name, flip=False, dh=0.0, **props):
    """A marker standing on a kind's socket: the copy's pivot (x, h) plus the socket."""
    dx, sh = sock(k, name, flip)
    if what == "goal":
        return goal(m, x + dx, h + sh + dh, *props.pop("for_"))
    return m.marker(what, x + dx, h + sh + dh, **props)


MIRROR = "deco.vkt_mirror"          # the harbour's near water: mirrors the screen above its line (WaterFx)
MIRROR_LINE = 0.3438 * 4.0           # its line, metres below the sprite's top (`mirror top=0.3438`, 4 m tall)


def near_water(m, x0, x1, surface):
    """Living near water over a pool from x0 to x1 whose surface is at h `surface`: mirror pieces
    on a front layer of their own (the shader mirrors what is drawn before it), 8 m each."""
    layer = getattr(m, "near_layer", None)
    if layer is None:
        layer = m.near_layer = m.closeview("Near water")
    n = max(1, round((x1 - x0) / 8.0))
    step = (x1 - x0) / n
    for i in range(n):
        m.place(MIRROR, round(x0 + step * (i + 0.5), 3), surface + MIRROR_LINE - 4.0, layer=layer)


def drift(metres, period, mode="pingpong"):
    """A cloud's slow sideways drift: ±metres about its place, a whole swing per period."""
    d = metres * PX
    return {"Type": "path", "Points": [[-d, 0], [d, 0]], "PeriodSec": period, "Mode": mode, "Easing": "smooth"}


# ================================================================== S1 · Sunset Beach

def s1_sunset_beach():
    """Two fronts, and the calm that kills (sea-level, 72 x 30 m). The flat beach: crabs own the
    sand, gulls the sky; loungers lift you out of a crab's reach, palm crowns are slow perches, the
    clouds hold you a moment, the lifeguard tower is the one high ground; the campfire burns in the
    best landing ground; 25 s without a scratch and the sea comes for you (all below h 9)."""
    m = new_map("vk_sunset_beach", "Sunset Beach", "sea-level", 72, 30, -5, crab=60, gull=40,
                area="Beach", spawn=(11, 0))

    # The beach: sand at h 0 to the waterline (x 63), then the shelf under the sea, one metre a step.
    ground(m, "ground.vk_sand", [[0, 0], [63, 0], [63, -1], [65, -1], [65, -2], [67, -2], [67, -3], [72, -3]])
    # The sea: the backdrop paints it; a hidden volume makes it swimmable, foam marks its edge and
    # the near water (on a front layer) mirrors the shore over the shelf.
    m.grey("water", rect=[63, -3, 72, -0.8], tags=["water", "sea"], props=HIDDEN)
    for i, x in enumerate((64.6, 69.4)):
        m.place(f"deco.vkt_foam_strip_{i + 1}", x, -1.55)
    near_water(m, 63, 71, -0.8)

    # West: the dune rocks seal the west end; sandcastle A in front of them.
    m.place("vk.rocks_shore", 1.6, 0)
    m.place("vk.beach_grass", 5.3, 0)
    m.place("vk.sandcastle", 6.2, 0, oid="sandcastle_a")
    # Palm A leans east over the spawn; lounger 1 faces the sea, crab-safe.
    m.place("vk.palm_coconut_lean_r", 7.7, 0, oid="palm_a")
    m.place("vk.sun_lounger", 13.95, 0, oid="lounger_1")
    m.place("vk.beach_umbrella", 19.0, 0)
    # The fire ring: a bench either side of the campfire, the best landing ground.
    m.place("vk.log_bench", 21.0, 0)
    m.place("vk.campfire", 24.25, 0)
    m.place("vk.log_bench", 27.5, 0, flip=True)
    m.place("vk.sun_lounger", 31.4, 0, flip=True, oid="lounger_2")
    m.place("vk.sandcastle_big", 35.25, 0, oid="sandcastle_b")
    m.place("vk.palm_coconut_lean_l", 39.0, 0, oid="palm_b")
    m.place("vk.beach_grass", 42.3, 0, flip=True)
    # The lifeguard tower: deck 6 m (the protect point), roof 10.6 m (above the wave's line).
    m.place("vk.lifeguard_tower", 46.6, 0, oid="tower")
    m.place("vk.beach_umbrella", 51.5, 0, flip=True, oid="umbrella_2")
    m.place("vk.sun_lounger", 55.3, 0, oid="lounger_3")
    m.place("vk.palm_coconut_lean_r_b", 59.95, 0, oid="palm_c")
    m.place("vk.beach_grass", 61.6, 0)
    # East: the breakwater stands on the seabed and closes the sea.
    m.place("vk.breakwater", 70.7, -3)

    # Five clouds drift ±2 m over 10 s, each its own share out of step; a cloud holds a body 1.5 s.
    clouds = [("vk.cloud_m", 10.0, 12.0), ("vk.cloud_l", 20.0, 15.0), ("vk.cloud_m_b", 30.0, 12.0),
              ("vk.cloud_l_b", 40.0, 15.5), ("vk.cloud_s", 55.0, 13.0)]
    for i, (k, x, top) in enumerate(clouds):
        m.place(k, x, top - span(k, "cloud")[2], motion=drift(2, 10), phase=(0.0, 0.55, 0.25, 0.8, 0.4)[i],
                oid=f"cloud_{i + 1}")

    # Markers.
    m.marker("respawn", 4.0, 0)
    m.marker("respawn", 41.5, 0)
    m.marker("nest", 19.0, 0, foe="crab")
    m.marker("nest", 33.0, 0, foe="crab")
    m.marker("nest", 62.3, 0, foe="crab")          # crabs walk up out of the sea
    m.marker("nest", 12.0, 20, foe="gull")
    m.marker("nest", 60.0, 20, foe="gull")
    # Claim: the tower roof, lounger 1, palm A's crown top, sandcastle B's top, above cloud 3.
    at_socket(m, "goal", "vk.lifeguard_tower", 46.6, 0, "goal", for_=("claim",))
    at_socket(m, "goal", "vk.sun_lounger", 13.95, 0, "goal", for_=("claim",))
    at_socket(m, "goal", "vk.palm_coconut_lean_r", 7.7, 0, "goal", for_=("claim",))
    goal(m, 35.25, span("vk.sandcastle_big", "sandcastle")[2], "claim")
    goal(m, 30.0, 14.0, "claim")
    # Protect: the tower deck.
    at_socket(m, "goal", "vk.lifeguard_tower", 46.6, 0, "protect", for_=("protect",))
    # Destroy: both sandcastles and umbrella 2.
    at_socket(m, "goal", "vk.sandcastle", 6.2, 0, "destroy", for_=("destroy",), dh=0.8)
    at_socket(m, "goal", "vk.sandcastle_big", 35.25, 0, "destroy", for_=("destroy",), dh=0.8)
    goal(m, 51.5, 0, "destroy")

    # The tsunami on calm: 25 s without a protagonist taking damage, or 5 s lingering at the
    # waterline; the wave sweeps in from the sea (east) and hits everything below h 9.
    m.event("tsunami", From="east", SafeAboveM=9, CooldownSec=20,
            Trigger={"CalmSeconds": 25, "LingerZone": [62, 72], "LingerSeconds": 5})
    return done(m)


# ================================================================== H1 · Windmill Hill

def h1_windmill_hill():
    """Ride the wind (high-ground, 56 x 40 m, symmetric) — the owner's design. The big windmill keeps
    turning (clockwise, 20°/s); its four sails are soft volumes that carry you round, a claim point
    rides each sail's tip, the balcony under the hub is the place to stand still (and the wonder
    item's). Two cypresses on the plateau's edges are the lifts back up to the sails; gulls circle.

    Fitted to the art: the hill is two grass steps of 3 m (foot · terrace · plateau at 6 m; no
    slope art exists, and a 3 m step is one easy jump) rather than the blueprint's 1:2 slopes; the
    balcony is the art's, 10.3 m above the tower's foot (16.3 m), the hub 20.9 m as designed."""
    m = new_map("vk_windmill_hill", "Windmill Hill", "high-ground", 56, 40, -2, crab=35, gull=65,
                area="Hill", spawn=(8, 0))
    ground(m, "ground.grass", [[0, 0], [10, 0], [10, 3], [17, 3], [17, 6], [39, 6], [39, 3], [46, 3], [46, 0], [56, 0]])

    # The foot: a miller's hut each side, an umbrella pine beside it (hut roof → crown → terrace).
    m.place("vk.miller_hut", 4.5, 0)
    m.place("vk.miller_hut", 51.5, 0, flip=True)
    m.place("vk.umbrella_pine", 8.6, 0)
    m.place("vk.umbrella_pine", 47.4, 0, flip=True)
    # The terraces: the east one keeps the miller's cart.
    m.place("vk.hay_cart", 42.5, 3, flip=True, oid="cart")
    # The plateau: the mill, the grain sacks at its foot, a cypress on each edge (a lift to 21 m).
    mill = m.place("vk.windmill", 28, 6, oid="mill")
    m.place("vk.grain_sacks", 21.6, 6, oid="sacks_w")
    m.place("vk.grain_sacks", 34.4, 6, flip=True, oid="sacks_e")
    m.place("vk.cypress", 19.0, 6)
    m.place("vk.cypress", 37.0, 6, flip=True)

    # Markers.
    m.marker("respawn", 48.0, 0)
    m.marker("respawn", 24.0, 6)
    m.marker("nest", 13.0, 3, foe="crab")
    m.marker("nest", 43.0, 3, foe="crab")
    m.marker("nest", 7.0, 30, foe="gull")
    m.marker("nest", 49.0, 30, foe="gull")
    # Claim: the four sail tips (riding; h = -1 puts the goal's point on the tip) and the balcony.
    for deg in (45, 135, 225, 315):
        m.marker("goal", 0, -1, parent=mill, socket=f"sails/attach:sail_tip_{deg}", **{"for": "claim"})
    at_socket(m, "goal", "vk.windmill", 28, 6, "item", for_=("claim", "protect"))
    # Destroy: the two sack piles and the cart.
    at_socket(m, "goal", "vk.grain_sacks", 21.6, 6, "destroy", for_=("destroy",), dh=0.71)
    at_socket(m, "goal", "vk.grain_sacks", 34.4, 6, "destroy", flip=True, for_=("destroy",), dh=0.71)
    at_socket(m, "goal", "vk.hay_cart", 42.5, 3, "destroy", flip=True, for_=("destroy",), dh=0.17)
    return done(m)


# ================================================================== L1 · Fishermen's Row

def l1_fishermens_row():
    """Roofs or street: pick your enemy (low-ground, 60 x 24 m). Five one-storey cottages: the street
    belongs to the crabs, the rooftops to the gulls; every roof is one jump high (eaves 3.6-4.6 m,
    ridges 5.6-6.5 m), so you change lanes anywhere, at the cost of time in the air.

    Fitted to the art: the washing lines came with their own posts, so they stand in the street in
    the gaps between the houses — springboards (3 m) from the street up to the roof lane, their sheets
    screens to hide behind — and the roof lane is run by hopping roof to roof (gaps 3.5-4.5 m)."""
    m = new_map("vk_fishermens_row", "Fishermen's Row", "low-ground", 60, 24, -2, crab=65, gull=35,
                area="Town", spawn=(5.6, 0), front=False)   # the Town set's middle plate needs the spawn >= 5.5 m in
    ground(m, "ground.vkt_quay", [[0, 0], [60, 0]])

    # The row, west to east: pitched M, flat with a lemon tree, pitched L (the tallest), flat with the
    # pergola (the row's high point), pitched S. A washing line stands in each gap.
    houses = [("vk.cottage_pitched_m", 6.4, False, "c1"), ("vk.cottage_flat", 16.2, False, "c2"),
              ("vk.cottage_pitched_l", 29.1, False, "c3"), ("vk.cottage_flat_pergola", 42.4, False, "c4"),
              ("vk.cottage_pitched_s", 52.4, True, "c5")]
    for k, x, flip, oid in houses:
        m.place(k, x, 0, flip=flip, oid=oid)
    for k, x in (("vk.washing_line", 12.3), ("vk.washing_line_b", 20.5), ("vk.washing_line", 37.55),
                 ("vk.washing_line_b", 47.3)):
        m.place(k, x, 0)
    # The street: upturned boats (curved solid tops), drying nets (soft, slow), crab pots (the nests).
    m.place("vk.upturned_boat", 9.2, 0, oid="boat_1")
    m.place("vk.upturned_boat", 44.2, 0, flip=True)
    m.place("vk.net_frame", 25.2, 0)
    m.place("vk.net_frame", 51.2, 0, flip=True)
    pots = [("vk.crab_pot", 17.8), ("vk.crab_pot_small", 33.4), ("vk.crab_pot", 57.4)]
    for k, x in pots:
        m.place(k, x, 0)

    # Markers.
    m.marker("respawn", 34.6, 0)
    m.marker("respawn", 55.6, 0)
    for k, x in pots:
        at_socket(m, "nest", k, x, 0, "nest", foe="crab")
    m.marker("nest", 15, 10, foe="gull")       # gulls patrol just above the ridges
    m.marker("nest", 45, 10, foe="gull")
    # Claim: the three ridges, the pergola, upturned boat 1.
    at_socket(m, "goal", "vk.cottage_pitched_m", 6.4, 0, "goal", for_=("claim",))
    at_socket(m, "goal", "vk.cottage_pitched_l", 29.1, 0, "goal", for_=("claim",))
    at_socket(m, "goal", "vk.cottage_pitched_s", 52.4, 0, "goal", flip=True, for_=("claim",))
    x0, x1, top = span("vk.cottage_flat_pergola", "pergola")
    goal(m, 42.4 + (x0 + x1) / 2, top, "claim")
    goal(m, 9.2, span("vk.upturned_boat", "hull")[2], "claim")
    # Protect: the middle of the street under the tallest roof (it forces you down to the crabs).
    goal(m, 29.1, 0, "protect")
    # Destroy: the three crab pots.
    for k, x in pots:
        at_socket(m, "goal", k, x, 0, "destroy", for_=("destroy",), dh=span(k, "pot")[2] - sock(k, "destroy")[1])
    return done(m)


MAPS = {
    "S1": s1_sunset_beach,
    "H1": h1_windmill_hill,
    "L1": l1_fishermens_row,
}
IDS = {"S1": "vk_sunset_beach", "H1": "vk_windmill_hill", "L1": "vk_fishermens_row"}


def main(argv):
    wanted = set(argv)
    for code, build in MAPS.items():
        if wanted and code not in wanted and IDS[code] not in wanted:
            continue
        build()


if __name__ == "__main__":
    main(sys.argv[1:])
