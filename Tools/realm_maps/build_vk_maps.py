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
battlefield (terrain on the 1 m grid, then the objects in draw order), the near water's mirror, the
foreground.

THE FOREGROUND (v0.21, `Docs/Art/RealmStyleBible.md` §2.9). Every map's walking line stands 6 m over
its bottom edge, as in every concept (a map with a deeper basin stands higher). Under the line the
game draws the ground's FACE by itself, wherever the ground is solid (`GroundFace`: the strand, the
quay over the harbour's water, the city's bridge, a terrace's wall, the meadow) — nothing of it is
placed here. What this script places are the FIGURES (`figure`): things standing in that band
(`Front`, parallax 1) and the nearer dark clumps that slide past a fifth faster (`Foreground`,
parallax 1.2). A figure's paint stays under the walking line and off every water a body can swim in;
`figure` refuses one that does not.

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
VIEW_W = 36.0                   # one screen, metres
CANVAS = "#F4A89F"              # the realm's sunset sky (the backdrop sets' canvas)
OUT_DIR = REPO / "Maps"
HIDDEN = {"draw": "none"}
# a water volume: no greybox, drawn as the liquid Water at rest (the shared surface, Liquids.gdd §7a, v0.20): a
# clear body over what stands in it, a surface that runs in waves, a ring where a body crosses it
WATER = {"draw": "none", "liquid": "Water"}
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

def start_screen(m, area, spawn):
    """(set data, anchor x, anchor y, start camera x, y) in metres from the map's top left: the
    spawn's marker point (the parallax anchor of the arena and the Playtest) and the camera's centre
    when the fight starts (the spawn, clamped so the screen stays on the battlefield)."""
    data = backdrops.load(REALM, area)
    vw, vh = data["viewMeters"]
    ax, ay = float(spawn[0]), m.top_h - (float(spawn[1]) + 1.0)
    c0x = min(max(ax, vw / 2), max(vw / 2, m.w - vw / 2))
    c0y = min(max(ay, vh / 2), max(vh / 2, m.h - vh / 2))
    return data, ax, ay, c0x, c0y


def parallax_layer(m, name, px, py, role="farview", opacity=1.0, drift=0.0, extra_w=0):
    """A layer that holds objects at parallax (px, py), wide and tall enough for the camera's travel."""
    data_v = (36.0, 20.25)
    grid_w = int(math.ceil(max(m.w, m.w * px))) + int(math.ceil(data_v[0])) + extra_w
    grid_h = m.h + int(math.ceil(data_v[1] * 2))
    layer = mapkit.Layer(m, role, name, grid_w, grid_h, (px, py), False, False, None, opacity, (drift * PX, 0.0))
    m.layers.append(layer)
    return layer


def lay_backdrop(m, area, spawn, front=False):
    """The area's backdrop layer set (`backdrops.load`; its front pieces with `front`), each piece an
    OBJECT on its parallax layer, where `backdrops.lay` would put its tile — on the start screen,
    composed around the spawn's marker point (the parallax anchor of the arena and the Playtest).

    Objects, not tiles: a tile cannot start left of its layer's west edge, so with a spawn less than
    half a screen from the west edge a plate laid as tiles is pushed east and the screen's west part
    shows the bare canvas (the old VK maps all spawned 19.5 m in). An object needs only its pivot
    inside the layer; its art may hang past the edge. The tile kinds' living water (`WaterFx`) comes
    with them (`MapObjectArt` draws an adapter as its tile)."""
    data, ax, ay, c0x, c0y = start_screen(m, area, spawn)
    vw, vh = data["viewMeters"]
    tiles = mapkit.preview.load_tiles()
    for spec in data["layers"]:
        if bool(spec["front"]) != front or not spec["pieces"]:
            continue
        if spec["loopMeters"] > 0:
            raise MapError(f"{m.name}: backdrop layer '{spec['name']}' loops; lay it with backdrops.lay")
        px = spec["parallaxX"]
        lpy = 1.0 if front else data["parallaxY"]
        layer = parallax_layer(m, spec["name"], px, lpy, "closeview" if front else "farview",
                               spec["opacity"], spec["driftMetersPerSecond"])
        places = []
        for piece in spec["pieces"]:
            w, h = tiles[piece["tile"]]["w"], tiles[piece["tile"]]["h"]
            top = ay + (data["horizonMeters"] + piece["atMeters"][1] - vh / 2) + lpy * (c0y - ay)
            if "seenFromMeters" in piece:
                left = ax + px * (c0x + piece["seenFromMeters"] - ax) - w / 2.0
            else:
                left = ax + (piece["atMeters"][0] - vw / 2) + px * (c0x - ax)
            places.append((piece["tile"], left + w / 2.0, m.top_h - (top + h)))
        # A piece whose middle falls west of the layer (a spawn close to the west edge, a nearer
        # layer) cannot be placed: the whole layer moves east as one, so pairs (a piece and its
        # reflection) stay together; at the far layers' parallax the start screen hardly shows it.
        shift = max(0.0, -min(x for _, x, _ in places))
        if shift:
            print(f"  {m.id}: backdrop layer '{spec['name']}' composed {shift:.2f} m east of the start screen's frame")
        for tile, x, hh in places:
            m.place(tile, round(x + shift, 3), round(hh, 3), layer=layer)


def stand_variant(m, layer, tile, x_m, waterline_m):
    """A library variant (`backdrops.stand`) on a far layer: its middle `x_m` from the start screen's
    left edge, its waterline `waterline_m` from the screen's top, its reflection right under it."""
    data, ax, ay, c0x, c0y = start_screen(m, m.area, m.spawn_at)
    vw, vh = data["viewMeters"]
    px, py = layer.parallax
    tiles = mapkit.preview.load_tiles()
    left_mid = ax + (x_m - vw / 2) + px * (c0x - ax)
    line = ay + (waterline_m - vh / 2) + py * (c0y - ay)
    m.place(tile, round(left_mid, 3), round(m.top_h - line, 3), layer=layer)
    if tile + "_refl" in tiles:
        m.place(tile + "_refl", round(left_mid, 3), round(m.top_h - line - tiles[tile + "_refl"]["h"], 3), layer=layer)


def new_map(map_id, name, band, w, h, bottom, crab, gull, area, spawn, front=False, far=None):
    """A sealed metre-mode map with its band's goals, its area's far backdrop and an empty field.
    `front`: lay the set's own front pieces too — none does since v0.21: they were composed for one
    concept's frame and rise over the walking line; the foreground is `figure`'s now. `far(m)` adds
    the map's own far layers (behind the battlefield, in front of the set's)."""
    boss = band == "boss"
    m = ObjectMap(map_id, name, "VK", w, h, bottom=bottom, canvas=CANVAS, terrain="*" if boss else band,
                  goals=("boss",) if boss else ALL_GOALS, hardship=(4,) if boss else (), crab=crab, seagull=gull)
    m.area, m.spawn_at, m.front_set = area, spawn, front
    m.figures, m.waters, m.tanks = [], [], []   # the foreground (lay_figures); the waters a body can swim in, (x0, x1)
    m.slopes = []                               # exact slopes over stepped terrain (`slope`), laid when the map is done
    lay_backdrop(m, area, spawn)
    if far:
        far(m)
    m.field()
    return m


def done(m):
    """The front backdrop pieces, the spawn marker, the checks mapkit makes; then the file."""
    m.marker("spawn", *m.spawn_at)
    if m.front_set:
        lay_backdrop(m, m.area, m.spawn_at, front=True)
    lay_figures(m)
    m.finish()
    path = OUT_DIR / f"{m.id}.json"
    doc = m.write(path)
    field = next(l for l in doc["Layers"] if l["Role"] == "battlefield")
    print(f"wrote {path.relative_to(REPO)}: {len(field.get('Objects', []))} objects, "
          f"{len(field['Tiles'])} terrain cells, {len(doc['Layers'])} layers")
    return doc


def ground(m, def_id, pts, down_to=None):
    """Terrain under a polyline of [x, h]: every 1 m cell wholly under it, down to the map's bottom
    (or to h `down_to`: a walk on arches); where the line leaves the grid (a slope, a fractional
    floor) a hidden exact solid carries the walking line."""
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
            if top - 1 >= (m.bottom if down_to is None else down_to) - 1e-6 and top <= low + 1e-6 and layer.free(cx, r):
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


QUAY_WATER = -2.6                   # where the water stands before a quay on a map with no pool (`GroundFaces`: vk.quay)
EMBANK_WATER = -3.0                 # ... and before the city's bridge (vk.embank)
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


def slope(m, pts):
    """The exact line of ground that goes down between whole cells — a beach into its sea — over terrain laid as
    steps under it: a hidden solid whose upper edge is the line ([[x, h], ...], a closed outline, metres), tagged
    `ground`. Bodies walk the slope, and the game cuts the ground's face along it (`GroundFacePlan`: a face
    follows its ground down a slope). Its turns go on whole metres (the game reads the line at every column's
    edge), the cells under it fit wholly under the line, and the outline is a real polygon with depth (one whose
    bottom touches its top is refused when the map loads). Laid when the map is done, so no object's id moves."""
    m.slopes.append(pts)


def water_front(m, x0, x1, surface, foam=True, align="west"):
    """The water before a quay or a bridge, from x0 to x1 at h `surface` (the level the game lays its
    liquid at: the map's pool, else the face's own depth): the screen's mirror in whole 8 m pieces, so
    the wall, the stalls and the fighters lie on it, and (`foam`) the realm's foam along the wall's
    waterline. `align`: the pieces start at x0 ("west") or end at x1 ("east": beside a pool whose own
    mirror starts there). Laid when the map is done, after everything the map already holds, so no
    object's id moves."""
    m.waters.append((float(x0), float(x1), float(surface), foam, align))


# ------------------------------------------------------------------ the foreground (RealmStyleBible §2.9)

FORE_PX = 1.2        # the Foreground slides a fifth faster than the fight: it is nearer
FORE_CLEAR = 0.3     # a figure's paint stays this far under the walking line, metres
FORE_SINK = 10       # the figure layers reach this far under the map's bottom edge: a tall clump is sunk into it
FOAM_BASE = 0.42     # a foam strip's base line, metres under its canvas's top (the strip is 6 x 2 m)

# The paint of the older foreground pieces inside their canvases: (x0, top, x1, bottom), metres from the
# canvas's left and top. The Front set's figures carry theirs (`artBox` in its backdrop.json).
OLD_ART = {
    "deco.vkt_fore_leaves": (0.45, 0.16, 13.94, 7.75),
    "deco.vkc_leaves_a": (0.09, 0.09, 9.09, 8.09),
    "deco.vkc_leaves_b": (0.22, 0.11, 8.38, 6.61),
}
_ART = {}


def art_box(tile):
    if not _ART:
        _ART.update(OLD_ART)
        for piece in backdrops.load(REALM, "Front")["kit"]:
            if "artBox" in piece:
                _ART[piece["tile"]] = tuple(piece["artBox"])
    try:
        return _ART[tile]
    except KeyError:
        raise MapError(f"no paint box for figure '{tile}'") from None


def figure(m, tile, x, base=None, top=None, flip=False, near=False, wet=False):
    """A foreground figure: its PAINT's middle at x metres, its paint's foot at h `base` (or its paint's top
    at h `top`). On the Front layer it is a thing standing in the band under the walking line; with `near`
    it is on the Foreground layer, and x is where it stands when the camera is over it; with `wet` it stands
    IN the water before a quay (a boat, mooring posts): it lies on the battlefield, behind the water's sheet,
    which tints what is under its surface and draws its line across the hull, and the mirror shows it.
    It is laid when the map is done. Refused: paint within FORE_CLEAR of the walking line (h 0: the lowest
    line a fighter stands on), or over water a body can swim in (`m.tanks`), anywhere the camera can carry
    it."""
    m.figures.append(dict(tile=tile, x=float(x), base=base, top=top, flip=flip, near=near, wet=wet))


def lay_figures(m):
    """The figures that stand in the water (on the battlefield, under the water's sheet), the water fronts'
    mirrors, then their foam lines and the other figures: Front (parallax 1), then Foreground (parallax 1.2)."""
    for pts in m.slopes:
        m.grey("solid", pts=pts, tags=["ground"], props=HIDDEN)
    if not (m.figures or m.waters):
        return
    tiles = mapkit.preview.load_tiles()
    m.figures.sort(key=lambda f: not f["wet"])              # the wet ones first: the mirror shows what is drawn before it
    for x0, x1, surface, _, align in m.waters:
        layer = getattr(m, "near_layer", None)
        if layer is None:
            layer = m.near_layer = m.closeview("Near water")
        n = int(math.ceil((x1 - x0) / 8.0 - 1e-6))
        for i in range(n):
            x = x0 + 4.0 + 8.0 * i if align == "west" else x1 - 4.0 - 8.0 * i
            if 0.0 <= x <= m.w:                             # a pivot stays inside its layer
                m.place(MIRROR, round(x, 3), surface + MIRROR_LINE - 4.0, layer=layer)
    front = fore = None

    def front_layer():
        nonlocal front
        if front is None:
            front = mapkit.Layer(m, "closeview", "Front", m.w, m.h + FORE_SINK, (1.0, 1.0), False, False)
            m.layers.append(front)
        return front

    for i, (x0, x1, surface, foam, _) in enumerate(m.waters):
        x, k = x0 + 3.0, i
        while foam and x + 3.0 <= x1 + 1e-6:                # whole 6 m strips, none past the water front's end
            for t0x, t1x in m.tanks:
                if x - 3.0 < t1x and x + 3.0 > t0x:
                    raise MapError(f"{m.id}: a foam strip at x {x} reaches over the water at {t0x}..{t1x} m")
            m.place(f"deco.vkt_foam_strip_{k % 3 + 1}", round(x, 3), round(surface + FOAM_BASE - 2.0, 3), layer=front_layer())
            x, k = x + 6.0, k + 1
    _, ax, _, _, _ = start_screen(m, m.area, m.spawn_at)
    lo_cam, hi_cam = VIEW_W / 2, max(VIEW_W / 2, m.w - VIEW_W / 2)
    for f in m.figures:
        tile = f["tile"]
        x0, t0, x1, b0 = art_box(tile)
        cw, ch = tiles[tile]["w"], tiles[tile]["h"]
        tall, half = b0 - t0, (x1 - x0) / 2.0
        top = f["top"] if f["top"] is not None else f["base"] + tall
        if top > -FORE_CLEAR + 1e-6:
            raise MapError(f"{m.id}: figure '{tile}' at x {f['x']} reaches h {top:.2f}: a figure stays {FORE_CLEAR} m under the walking line")
        off = (x0 + x1) / 2.0 - cw / 2.0                    # the paint's middle from the canvas's
        cx = f["x"] - (-off if f["flip"] else off)
        lo, hi = f["x"] - half, f["x"] + half               # the paint's reach along the map
        layer = None
        cam = min(max(f["x"], lo_cam), hi_cam)
        near_cx = cx + (FORE_PX - 1.0) * (cam - ax)         # authored so it stands at x when the camera is over it
        if f["near"] and near_cx < 0:
            # a pivot cannot lie west of its layer (a spawn at the map's east end pulls a west figure there):
            # it stands at parallax 1 instead
            print(f"  {m.id}: near figure '{tile}' at x {f['x']} stands on the Front layer (its near place is {near_cx:.1f} m)")
        elif f["near"]:
            if fore is None:
                fore = parallax_layer(m, "Foreground", FORE_PX, 1.0, "closeview")
            layer, cx = fore, near_cx
            lo -= (FORE_PX - 1.0) * (hi_cam - cam)          # ... and where the camera's travel carries it
            hi += (FORE_PX - 1.0) * (cam - lo_cam)
        for t0x, t1x in m.tanks:
            if lo < t1x and hi > t0x:
                raise MapError(f"{m.id}: figure '{tile}' at x {f['x']} reaches {lo:.1f}..{hi:.1f} m, over the water at {t0x}..{t1x} m")
        if f["wet"]:
            layer = m.battlefield
        m.place(tile, round(cx, 3), round(top + t0 - ch, 3), flip=f["flip"], layer=layer or front_layer())


def cloud_zones(m, *bands):
    """The sky's cloud zones (the owner, 2026-12-04: the clouds are "important parts of the map to
    interact, for those who can climb to the high place"): each band (x0, x1, h0, h1) in metres is
    a rule zone where every fight deals two to four of the realm's clouds anew. A band starts within
    a ground jump (8 m) of the map's high places — roofs, crowns, towers, a springboard's throw — and
    the next band up within a jump of the one below."""
    for x0, x1, h0, h1 in bands:
        m.rule_zone(x0, x1, h0, h1)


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
    m = new_map("vk_sunset_beach", "Sunset Beach", "sea-level", 72, 31, -6, crab=60, gull=40,
                area="Beach", spawn=(11, 0))

    # The beach: sand at h 0 to x 62, then it goes DOWN INTO THE SEA, gently to the shore (x 65, where it meets the
    # sea's level, h -0.8) and steeper under the water to the sea bed (h -3 at x 69) — not a tank (the owner,
    # 2026-12-12: "the water level gradually drop into the sea in a slope, rather than current water tank"). The
    # terrain under the slope is cells, a metre a step; the exact line is `slope`'s, its turns on whole metres
    # (the game reads the line column by column).
    SEA, DIP, SHORE, DEEP = -0.8, 62, 65, 69
    ground(m, "ground.vk_sand", [[0, 0], [DIP, 0], [DIP, -1], [SHORE, -1], [SHORE, -2], [67, -2], [67, -3], [72, -3]])
    slope(m, [[DIP, 0], [SHORE, SEA], [DEEP, -3], [DIP, -3]])
    # The sea: a hidden volume makes it swimmable. The game draws it as the strand's own sea (a pool on a strand's
    # slope: the wave's edge sweeps up to the shore and the sea lies over the sunken sand); foam lies on its
    # surface from the shore out.
    m.grey("water", rect=[63, -3, 72, SEA], tags=["water", "sea"], props=WATER)
    for i, x in enumerate((SHORE + 3.0, 70.2)):
        m.place(f"deco.vkt_foam_strip_{i + 1}", x, round(SEA + FOAM_BASE - 2.0, 3))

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
    m.place("vk.beach_grass", 61.1, 0)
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
    m.marker("nest", 61.5, 0, foe="crab")          # crabs walk up out of the sea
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
    # Above the drifting clouds (12-15.5 m): a band dealt anew every fight.
    cloud_zones(m, (4, 35, 16, 21), (37, 68, 16, 21))
    # The foreground. The strand is the sand's own face (the game draws it, with its wave). On it lie dune
    # grass and driftwood; the reef and its surf close the beach before the sea; dark boulders stand nearer.
    m.tanks = [(DIP, 72)]       # no figure before the sand that goes down, nor before the sea: bodies are there
    figure(m, "deco.vkf_dune_grass", 3.4, base=-2.0)
    figure(m, "deco.vkf_driftwood", 25.0, base=-1.9)
    figure(m, "deco.vkf_dune_grass", 45.0, base=-2.1, flip=True)
    figure(m, "deco.vkf_beach_reef", 56.4, base=-3.8)
    figure(m, "deco.vkf_beach_boulders", 5.0, base=-6.3, near=True)
    figure(m, "deco.vkf_beach_boulders", 36.5, base=-6.6, near=True, flip=True)
    return done(m)


# ================================================================== H1 · Windmill Hill

def h1_windmill_hill():
    """Ride the wind (high-ground, 56 x 40 m, symmetric) — the owner's design. The big windmill keeps
    turning (clockwise, 20°/s); its four sails are soft volumes that carry you round, a claim point
    rides each sail's tip, the balcony under the hub is the place to stand still (and the wonder
    item's). Two cypresses on the plateau's edges are the lifts back up to the sails; gulls circle.

    The hill is the blueprint's: a flat foot each side, 1:2 slopes up to a plateau at 6 m (v0.21.2; the
    owner, 2026-12-12: "Yes, real slopes". Until then it climbed in two steps of 3 m, for want of slope
    art: the ground's face is cut along a slope now). Fitted to the art: the balcony is the art's, 10.3 m
    above the tower's foot (16.3 m), the hub 20.9 m as designed. What stands on the ground stands where
    it is level: objects are drawn before the ground's face, so a foot on a slope shows — and a thing
    with a top to stand on cannot be turned to a slope either (its tilted top would be a wall for whoever
    walks up into its low end: `ObjectMap.place` refuses it). So the blueprint's "east slope's cart"
    stands at the east slope's foot, before the hut."""
    W, RISE = 56, 6
    FOOT, TOP = 7, 19           # where the west slope starts and where it reaches the plateau; the east side mirrors them
    m = new_map("vk_windmill_hill", "Windmill Hill", "high-ground", W, 44, -6, crab=35, gull=65,
                area="Hill", spawn=(FOOT, 0))         # at the slope's foot (the Hill set: spawn >= 6.9 m in)
    ground(m, "ground.vk_grass", [[0, 0], [FOOT, 0], [TOP, RISE], [W - TOP, RISE], [W - FOOT, 0], [W, 0]])

    def hill(x):
        """The ground's height at x."""
        x = min(x, W - x)
        return 0.0 if x <= FOOT else RISE if x >= TOP else (x - FOOT) * RISE / (TOP - FOOT)

    # The foot: an umbrella pine where the slope starts (its roots end where the ground turns up; its crown a
    # perch over the hut and the slope's foot), and before its outer roots a miller's hut, each side. The
    # miller's cart stands at the east slope's foot, before the hut and the pine's roots (drawn after them):
    # bed, then the hut's roof, then the pine's crown.
    m.place("vk.umbrella_pine", 5.5, 0)
    m.place("vk.umbrella_pine", W - 5.5, 0, flip=True)
    m.place("vk.miller_hut", 2.7, 0)
    m.place("vk.miller_hut", W - 2.7, 0, flip=True)
    CART_X = 52.2
    m.place("vk.hay_cart", CART_X, 0, flip=True, oid="cart")
    # The plateau: the mill, the grain sacks at its foot, a cypress on each edge (a lift to 21 m).
    mill = m.place("vk.windmill", 28, RISE, oid="mill")
    m.place("vk.grain_sacks", 21.6, RISE, oid="sacks_w")
    m.place("vk.grain_sacks", 34.4, RISE, flip=True, oid="sacks_e")
    m.place("vk.cypress", 20.0, RISE)
    m.place("vk.cypress", W - 20.0, RISE, flip=True)

    # Markers. The crabs' nests are on the slopes, half way up: they climb to the mill or run down to the huts.
    m.marker("respawn", W - 1.2, 0)
    m.marker("respawn", 24.0, RISE)
    m.marker("nest", 13.0, hill(13.0), foe="crab")
    m.marker("nest", 43.0, hill(43.0), foe="crab")
    m.marker("nest", 7.0, 30, foe="gull")
    m.marker("nest", 49.0, 30, foe="gull")
    # Claim: the four sail tips (riding; h = -1 puts the goal's point on the tip) and the balcony.
    for deg in (45, 135, 225, 315):
        m.marker("goal", 0, -1, parent=mill, socket=f"sails/attach:sail_tip_{deg}", **{"for": "claim"})
    at_socket(m, "goal", "vk.windmill", 28, RISE, "item", for_=("claim", "protect"))
    # Destroy: the two sack piles and the cart.
    at_socket(m, "goal", "vk.grain_sacks", 21.6, RISE, "destroy", for_=("destroy",), dh=0.71)
    at_socket(m, "goal", "vk.grain_sacks", 34.4, RISE, "destroy", flip=True, for_=("destroy",), dh=0.71)
    at_socket(m, "goal", "vk.hay_cart", CART_X, 0, "destroy", flip=True, for_=("destroy",), dh=0.17)
    # Clear of the sails' circle: over each pine (crowns 14 m) and up to the cap's height.
    cloud_zones(m, (1, 15, 14, 21), (1, 15, 24, 30), (41, 55, 14, 21), (41, 55, 24, 30))
    # The foreground: the hill is the concept's pile of boulders — its raised ground the grass's own face (the
    # pile, one mass from the foot over the top, cut along the slopes, a crest of sunlit grass along them), and
    # under the walking line the map asks for the same pile, 6 m of it (the owner, 2026-12-12: "why don't you use
    # what's in the concept figure, the pile of stone?"). Before it, as the concept frames the hill, dark leaves
    # in the corners.
    m.front = {"Apron": "vk.rocks", "Shift": 5}
    figure(m, "deco.vkf_hibiscus", 4.6, base=-6.3, near=True)
    figure(m, "deco.vkf_white_bush", 27.5, base=-6.1, near=True)
    figure(m, "deco.vkf_white_leaves", 52.0, base=-6.3, near=True, flip=True)
    return done(m)


# ================================================================== L1 · Fishermen's Row

def l1_fishermens_row():
    """Roofs or street: pick your enemy (low-ground, 60 x 24 m). Five one-storey cottages: the street
    belongs to the crabs, the rooftops to the gulls; every roof is one jump high (eaves 3.6-4.6 m,
    ridges 5.6-6.5 m), so you change lanes anywhere, at the cost of time in the air.

    Fitted to the art: the washing lines came with their own posts, so they stand in the street in
    the gaps between the houses — springboards (3 m) from the street up to the roof lane, their sheets
    screens to hide behind — and the roof lane is run by hopping roof to roof (gaps 3.5-4.5 m)."""
    m = new_map("vk_fishermens_row", "Fishermen's Row", "low-ground", 60, 28, -6, crab=65, gull=35,
                area="Town", spawn=(5.6, 0))   # the Town set's middle plate needs the spawn >= 5.5 m in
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
    # Over the roofs (5-6 m).
    cloud_zones(m, (3, 29, 8, 13), (31, 57, 8, 13))
    # The foreground: the quay's stone face over the harbour's water (the quay's own face); the row's boats
    # and mooring posts stand in it; dark leaves and rocks nearer.
    water_front(m, 0, 60, QUAY_WATER)
    figure(m, "deco.vkf_rowboat", 13.0, base=QUAY_WATER - 0.55, wet=True)
    figure(m, "deco.vkf_mooring_posts", 31.0, base=QUAY_WATER - 0.9, wet=True)
    figure(m, "deco.vkf_rowboat", 49.5, base=QUAY_WATER - 0.55, flip=True, wet=True)
    figure(m, "deco.vkf_hibiscus", 4.4, base=-6.3, near=True)
    figure(m, "deco.vkf_dark_rocks", 25.0, base=-6.2, near=True)
    figure(m, "deco.vkf_white_leaves", 55.5, base=-6.2, near=True, flip=True)
    return done(m)


# ================================================================== B1 · Castle Sea Wall

def b1_castle_sea_wall():
    """Hold the wall (boss, 60 x 30 m). VKC-VK-CASTLE-A rebuilt with objects (the v0.13.2 art, now
    rigged kinds): a long, straight, exposed wall walk between two strong points. The gatehouse is
    yours; the sea tower is the boss's — he holds its balcony, and the annex below it is the step
    that brings you to him. Two potted pomegranate trees are the only cover on the walk.

    Fitted to the art: the tower's balcony is 7.9 m (designed 9), the annex top 6.2 m, one hop
    apart; the castle stays solid (a wall map). Built for the stand-in BOSS PumpKing (Q5)."""
    def sea_things(m):
        """The library's variants on a nearer sea layer: they come into view as the camera travels."""
        sea = parallax_layer(m, "Sea Things", 0.6, backdrops.load(REALM, "Castle")["parallaxY"])
        for tile, x_m in (("deco.vkv_boat_1", 26.0), ("deco.vkv_waterhouse_1", 31.0), ("deco.vkv_boat_5", 36.5)):
            stand_variant(m, sea, tile, x_m, 12.0)

    m = new_map("vk_castle_sea_wall", "Castle Sea Wall", "boss", 60, 30, -6, crab=50, gull=50,
                area="Castle", spawn=(13, 0), far=sea_things)
    # The walk, wall to wall, 2 m thick: the arches under it open on the sea.
    ground(m, "ground.vkc_walk", [[0, 0], [60, 0]], down_to=-2)
    for x in (10, 30, 50):
        m.place("deco.vkc_parapet", x, 0)
    # The gatehouse (yours), the two tub trees on the walk, the annex, the sea tower (the boss's).
    m.place("vk.castle_gatehouse", 4.4, 0, oid="gatehouse")
    m.place("vk.castle_tub_tree", 18.0, 0)
    m.place("vk.castle_tub_tree", 38.0, 0, flip=True)
    m.place("vk.castle_annex", 46.5, 0, oid="annex")
    m.place("vk.castle_tower", 53.5, 0, oid="tower")
    # Under the walk, in front: the arcade (its third copy hangs past the east edge, unseen).
    arcade = mapkit.Layer(m, "closeview", "Arcade", m.w + 24, m.h, (1.0, 1.0), False, False)
    m.layers.append(arcade)
    for left in (0, 28, 56):
        m.place("deco.vkc_arcade", left + 14, -6, layer=arcade)

    # Markers: two respawns on the walk; helper nests on the gatehouse top and over the walk;
    # the perches, the tower balcony first (farthest from the spawn), then the annex top.
    m.marker("respawn", 22.0, 0)
    m.marker("respawn", 34.0, 0)
    at_socket(m, "nest", "vk.castle_gatehouse", 4.4, 0, "goal", foe="crab")
    m.marker("nest", 30.0, 8, foe="gull")
    at_socket(m, "perch", "vk.castle_tower", 53.5, 0, "goal")
    m.marker("perch", 46.5, span("vk.castle_annex", "rooftop")[2])
    # Over the walk, between the gatehouse and the annex (tops at 6 m).
    cloud_zones(m, (10, 26, 9, 15), (28, 44, 9, 15))
    # The foreground: the concept's two clumps of leaves and pomegranates, sunk under the walk's line (until
    # v0.21 they rose a metre over it, before the fighters).
    figure(m, "deco.vkc_leaves_a", 4.0, top=-1.0, near=True)
    figure(m, "deco.vkc_leaves_b", 56.0, top=-1.4, near=True)
    return done(m)


# ================================================================== L3 · Pomegranate Orchard

def l3_pomegranate_orchard():
    """The harvest falls (low-ground, 60 x 24 m). Pomegraknight's home ground: a flat orchard of four
    pomegranate trees around a farmhouse. Inside a crown the gulls cannot see you (sky cover); hit a
    trunk and three fruit fall on whoever is below (15 s a tree). Low stone walls pen the crabs into
    three fields (a crab turns at a wall).

    Fitted to the art: the farmhouse brings its own tree on its west side, so the four orchard trees
    stand two each side of it; its pitched roof 6.6 m, the terrace wing 4.3 m, the dovecote 8.5 m."""
    m = new_map("vk_pomegranate_orchard", "Pomegranate Orchard", "low-ground", 60, 28, -6, crab=55, gull=45,
                area="Orchard", spawn=(11, 0))
    ground(m, "ground.vk_grass", [[0, 0], [60, 0]])
    m.place("vk.hay_cart", 3.3, 0, oid="hay_cart")
    trees = [("vk.pomegranate_tree_tall", 8.0, False, "tree_1"), ("vk.pomegranate_tree", 18.2, False, "tree_2"),
             ("vk.pomegranate_tree", 43.6, True, "tree_3"), ("vk.pomegranate_tree_tall", 53.0, True, "tree_4")]
    for k, x, flip, oid in trees:
        m.place(k, x, 0, flip=flip, oid=oid)
    m.place("vk.stone_wall_low_short", 14.3, 0)
    m.place("vk.farmhouse", 31.0, 0, oid="farmhouse")
    m.place("vk.stone_wall_low_short", 48.6, 0, flip=True, oid="wall_e")
    m.place("vk.well", 57.6, 0, oid="well")

    # Markers.
    m.marker("respawn", 23.0, 0)
    m.marker("respawn", 41.0, 0)
    m.marker("nest", 6.0, 0, foe="crab")
    m.marker("nest", 33.0, 0, foe="crab")
    m.marker("nest", 55.0, 0, foe="crab")
    m.marker("nest", 14.0, 11, foe="gull")         # gulls patrol just over the crowns
    m.marker("nest", 46.0, 11, foe="gull")
    # Claim: tree 1's crown, the dovecote top, tree 3's crown, the well's roof, the east wall's top.
    for k, x, flip, _ in (trees[0], trees[2]):
        cx0, cx1, ctop = span(k, "crown", flip=flip)
        goal(m, round(x + (cx0 + cx1) / 2, 2), round(ctop - 2.5, 2), "claim")      # inside, under its top
    at_socket(m, "goal", "vk.farmhouse", 31.0, 0, "goal", for_=("claim",))
    wx0, wx1, wtop = span("vk.well", "rooftop")
    goal(m, 57.6 + (wx0 + wx1) / 2, wtop, "claim")
    goal(m, 48.6, span("vk.stone_wall_low_short", "wall")[2], "claim")
    # Protect: the farmhouse yard. Destroy: the hay cart, the well, the terrace wing's door.
    goal(m, 31.0, 0, "protect")
    at_socket(m, "goal", "vk.hay_cart", 3.3, 0, "destroy", for_=("destroy",), dh=0.17)
    at_socket(m, "goal", "vk.well", 57.6, 0, "destroy", for_=("destroy",), dh=-0.34)
    goal(m, 31.0 + 5.4, 0, "destroy")
    # Over the crowns and the chapel (8 m).
    cloud_zones(m, (3, 29, 10, 16), (31, 57, 10, 16))
    # The foreground: the meadow is the grass's own face (17 m along its strip: four maps share it, and each
    # opens on another stretch); before it the orchard's own fruit in dark leaves, and the boulders the
    # concept sets in its grass.
    m.front = {"Shift": 17}
    figure(m, "deco.vkc_leaves_b", 4.4, top=-1.9, near=True, flip=True)
    figure(m, "deco.vkf_boulders_three", 22.0, base=-6.3, near=True)
    figure(m, "deco.vkf_boulder_moss", 40.5, base=-6.2, near=True, flip=True)
    figure(m, "deco.vkf_hibiscus", 55.2, base=-6.4, near=True, flip=True)
    return done(m)


# ================================================================== H3 · Arcade & Canal

def h3_arcade_canal():
    """Hide in the colonnade, strike across the water (high-ground, 60 x 35 m). From VKC-VK-CITY-A: a
    colonnade on the west, tall houses on the east, a canal between them crossed by one bridge. The
    colonnade's columns are screens — a place to lose your pursuers and ambush them; the houses'
    balconies across the water are the long sight lines; the protect point sits on the bridge.

    Fitted to the art: the colonnade is one storey (gallery 4.8 m, its balustrade 5.9 m) — the west is
    the low hiding side, two orange trees in pots stand on it; the east is the tall side (the
    3-storey house: balconies 4.5 and 8.6 m, flat roof 14 m; the pitched house: balcony 5.1 m, ridge
    13.9 m). The canal is 16 m wide with the 12 m bridge in its middle: the 2 m left open at each
    end is where you fall in and, up two steps, climb out."""
    W, SURFACE, BED = 60, -3, -6
    m = new_map("vk_arcade_canal", "Arcade & Canal", "high-ground", W, 35, -7, crab=45, gull=55,
                area="Hill", spawn=(7.6, 0))         # in the colonnade (the Hill set: spawn >= 6.9 m in)
    ground(m, "ground.vkc_walk", [[0, 0], [22, 0], [22, -1], [23, -1], [23, -2], [24, -2], [24, BED], [36, BED],
                                  [36, -2], [37, -2], [37, -1], [38, -1], [38, 0], [W, 0]])
    m.grey("water", rect=[22, BED, 38, SURFACE], tags=["water", "canal"], props=WATER)
    m.tanks = [(22, 38)]                     # the canal and the steps down to it
    near_water(m, 22, 38, SURFACE)
    # West: the colonnade, two 3-bay modules, its columns screens; orange trees in pots on its gallery.
    m.place("vk.colonnade_3bay", 6.3, 0, oid="colonnade_w")
    m.place("vk.colonnade_3bay", 16.8, 0, oid="colonnade_e")
    gallery = span("vk.colonnade_3bay", "gallery")[2]
    m.place("vk.orange_pot", 4.2, gallery, oid="pot_1")
    m.place("vk.orange_pot", 14.6, gallery, flip=True, oid="pot_2")
    # The bridge: its deck flush with the plazas, its arch in the canal.
    deck = span("vk.bridge_canal", "deck")[2]
    m.place("vk.bridge_canal", 30.0, -deck, oid="bridge")
    # East: the third orange tree on the bank, the 3-storey house, the pitched 2-storey house.
    m.place("vk.orange_pot", 39.4, 0, oid="pot_3")
    m.place("vk.house_3storey", 44.5, 0, oid="house_1")
    m.place("vk.house_2storey_pitched", 54.7, 0, oid="house_2")

    # Markers.
    m.marker("respawn", W - 2.0, 0)
    m.marker("respawn", 9.0, gallery)
    m.marker("nest", 9.0, 0, foe="crab")
    m.marker("nest", 51.0, 0, foe="crab")
    m.marker("nest", 15.0, 18, foe="gull")         # gulls patrol 16-20 m and lose you in the colonnade
    m.marker("nest", 46.0, 18, foe="gull")
    # Claim: the colonnade's top, the gallery, the high balcony, the pitched roof's ridge, the bridge.
    goal(m, 20.0, span("vk.colonnade_3bay", "rail")[2], "claim")
    goal(m, 10.5, gallery, "claim")
    hx0, hx1, high = span("vk.house_3storey", "balcony")
    goal(m, 44.5 + (hx0 + hx1) / 2, high, "claim")
    rx0, rx1, ridge = span("vk.house_2storey_pitched", "rooftop")
    goal(m, 54.7 + (rx0 + rx1) / 2, ridge, "claim")
    goal(m, 30.0, 0, "claim", "protect")           # protect: the middle of the bridge
    # Destroy: the three potted orange trees.
    tub = span("vk.orange_pot", "tub")[2]
    goal(m, 4.2, gallery + tub, "destroy")
    goal(m, 14.6, gallery + tub, "destroy")
    goal(m, 39.4, tub, "destroy")
    # Over the arcade (7 m) and the canal; higher, over the houses' roofs (16 m).
    cloud_zones(m, (3, 37, 10, 16), (18, 56, 18, 24))
    # The foreground: the city's bridge is the walk's own face, over the canal's water; boats and mooring
    # posts stand in it either side of the canal; dark leaves and oranges nearer, at the map's ends.
    m.front = {"Shift": 12}                                       # another stretch of the bridge than Market Day's
    water_front(m, 0, 22, SURFACE, foam=False, align="east")      # one sheet with the canal's own mirror
    water_front(m, 38, W, SURFACE, foam=False)
    figure(m, "deco.vkf_rowboat", 10.5, base=SURFACE - 0.55, wet=True)
    figure(m, "deco.vkf_mooring_posts", 18.6, base=SURFACE - 0.9, wet=True)
    figure(m, "deco.vkf_mooring_posts", 41.4, base=SURFACE - 0.9, flip=True, wet=True)
    figure(m, "deco.vkf_rowboat", 51.0, base=SURFACE - 0.55, flip=True, wet=True)
    figure(m, "deco.vkf_orange_leaves", 3.6, base=-7.3, near=True)
    figure(m, "deco.vkf_white_leaves", 56.2, base=-7.2, near=True, flip=True)
    return done(m)


# ================================================================== S2, L2, H2, B2 at the design's sizes
# The four maps that first grew to fit the art got edited copies at the design's size ("For map you
# may copy and edit. Keep all the variants then I'll choose."); the owner chose all four compact copies
# (2026-12-01; landed in v0.18.4, its first commit `4081caa` had stayed on a side branch), so these are
# the maps and the larger builds are gone (git history: v0.18.3 holds them last). Big pieces come as
# downscaled copies of their kinds (`Tools/map_objects/scale_kind.py`).

def s2_harbour_quay():
    """S2 at the design's 64 m: the same quay, crane and boats; the lighthouse is `vk.lighthouse_small`
    (a 75 % copy: rock 9 m wide) on a rock shelf 3 m under the quay, so its rock top (5.7 m) and gallery
    (8.1 m) stand about where the full-size one's do, in 3 m less of the harbour's mouth."""
    W, SURFACE, BED, SHELF = 64, -1.2, -6, -3
    m = new_map("vk_harbour_quay", "Harbour Quay", "sea-level", W, 32, -7, crab=50, gull=50,
                area="Town", spawn=(6, 0))
    m.tanks = [(32, W)]                      # the landing step and the harbour
    ground(m, "ground.vkt_quay", [[0, 0], [32, 0], [32, -1], [33, -1], [33, BED], [54, BED], [54, SHELF], [W, SHELF]])
    m.grey("water", rect=[33, BED, W, SURFACE], tags=["water", "sea"], props=WATER)   # over the shelf too
    m.place("vk.house_harbour", 5.4, 0, oid="house")
    m.place("vk.market_stall", 13.7, 0, oid="stall_1")
    m.place("vk.market_stall_b", 19.2, 0, oid="stall_2")
    m.place("vk.crate_stack", 22.9, 0, oid="crates")
    m.place("vk.barrels", 31.0, 0)
    crane = 26.0
    loop = dict(kind("vk.crane")["parts"][1]["motion"], periodSec=20, holdSec=1.5)
    m.place("vk.crane", crane, 0, oid="crane", part_motions={"net": loop})
    m.place("vk.bollard", 29.4, 0, oid="bollard")
    fishing_deck = span("vk.boat_fishing", "deck")[2]
    boats = [("vk.boat_fishing", crane + 9.02, -1.5 - fishing_deck, 0.5, "boat_fishing"),
             ("vk.boat_rowing", 41.5, -1.4 - span("vk.boat_rowing", "deck")[2] + 0.07, 0.0, "boat_rowing"),
             ("vk.boat_sail", 49.5, -1.26 - span("vk.boat_sail", "deck")[2], 0.25, "boat_sail")]
    for k, x, h, phase, oid in boats:
        m.place(k, round(x, 3), round(h, 3), phase=phase, oid=oid)
    LH = 59.4
    m.place("vk.lighthouse_small", LH, SHELF, oid="lighthouse")
    for i, x in enumerate((36.5, 46.0)):
        m.place(f"deco.vkt_foam_strip_{i + 2}", x, SURFACE - 0.75)
    near_water(m, 33, W, SURFACE)
    rock = SHELF + span("vk.lighthouse_small", "rock")[2]
    m.marker("respawn", 16.4, 0)
    m.marker("respawn", LH - 0.9, rock)
    m.marker("nest", 9.6, 0, foe="crab")
    m.marker("nest", 27.6, 0, foe="crab")
    m.marker("nest", LH - 1.8, rock, foe="crab")
    at_socket(m, "nest", "vk.lighthouse_small", LH, SHELF, "nest", foe="gull")
    m.marker("nest", 47.0, 15.0, foe="gull")
    x0, x1, jib = span("vk.crane", "jib")
    goal(m, crane + x1 - 0.6, jib, "claim")
    nx0, nx1, nest_top = span("vk.boat_sail", "crowsNest")
    m.marker("goal", (nx0 + nx1) / 2, nest_top, parent="boat_sail", **{"for": "claim"})
    gx0, gx1, gallery = span("vk.lighthouse_small", "gallery")
    goal(m, LH + (gx0 + gx1) / 2, SHELF + gallery, "claim")
    goal(m, 5.4, span("vk.house_harbour", "rooftop")[2], "claim")
    cx0, cx1, cabin = span("vk.boat_fishing", "cabinRoof")
    m.marker("goal", (cx0 + cx1) / 2, cabin, parent="boat_fishing", **{"for": "claim"})
    goal(m, 16.4, 0, "protect")
    at_socket(m, "goal", "vk.market_stall", 13.7, 0, "destroy", for_=("destroy",), dh=-0.06)
    at_socket(m, "goal", "vk.crate_stack", 22.9, 0, "destroy", for_=("destroy",), dh=0.89)
    at_socket(m, "goal", "vk.bollard", 29.4, 0, "destroy", for_=("destroy",), dh=0.44)
    cloud_zones(m, (8, 30, 12, 19), (32, 50, 12, 19))
    # The foreground: the quay's stone face behind the harbour's own water; mooring posts before it; dark
    # leaves and rocks nearer, well west of the harbour.
    m.front = {"Shift": 17}                               # another stretch of the quay than Fishermen's Row's
    water_front(m, 0, 32.875, SURFACE, align="east")      # one sheet with the harbour's own mirror (it starts there)
    figure(m, "deco.vkf_mooring_posts", 13.5, base=SURFACE - 2.2, wet=True)
    figure(m, "deco.vkf_hibiscus", 4.4, base=-7.3, near=True)
    figure(m, "deco.vkf_dark_rocks", 21.0, base=-7.2, near=True)
    return done(m)


def l2_market_day():
    """L2 at the design's 56 m: the same plaza, no piece made smaller — the stalls stand shoulder to
    shoulder, each tub tree between a pair, and the east house is the narrow one."""
    W = 56
    m = new_map("vk_market_day", "Market Day", "low-ground", W, 30, -6, crab=50, gull=50,
                area="Town", spawn=(6, 0))
    ground(m, "ground.vkc_walk", [[0, 0], [W, 0]])
    m.place("vk.house_2storey", 4.2, 0, oid="house_w")
    m.place("vk.house_2storey_b", 52.6, 0, flip=True, oid="house_e")
    stalls = [("vk.awning_stall", 10.6, False), ("vk.awning_stall_b", 18.4, False),
              ("vk.awning_stall_b", 37.6, True), ("vk.awning_stall", 45.4, True)]
    for i, (k, x, flip) in enumerate(stalls):
        m.place(k, x, 0, flip=flip, oid=f"stall_{i + 1}")
    m.place("vk.castle_tub_tree", 14.6, 0)
    m.place("vk.castle_tub_tree", 41.4, 0, flip=True)
    m.place("vk.fountain", 28.0, 0, oid="fountain")
    m.marker("respawn", 48.9, 0)
    m.marker("respawn", 22.1, 0)
    m.marker("nest", 10.6, 0, foe="crab")
    m.marker("nest", 45.4, 0, foe="crab")
    m.marker("nest", 18.4, 17, foe="gull")
    m.marker("nest", 37.6, 17, foe="gull")
    at_socket(m, "goal", "vk.fountain", 28.0, 0, "goal", for_=("claim",), dh=-1.0)
    dx0, dx1, dish = span("vk.fountain", "dish")
    goal(m, 28.0 + (dx0 + dx1) / 2, dish, "claim", "protect")
    bx0, bx1, balcony = span("vk.house_2storey", "balcony")
    goal(m, 4.2 + (bx0 + bx1) / 2, balcony, "claim")
    ex0, ex1, east_balcony = span("vk.house_2storey_b", "balcony", flip=True)
    goal(m, 52.6 + (ex0 + ex1) / 2, east_balcony, "claim")
    goal(m, 4.2, span("vk.house_2storey", "rooftop")[2], "claim")
    at_socket(m, "goal", "vk.awning_stall_b", 18.4, 0, "destroy", for_=("destroy",), dh=-0.39)
    at_socket(m, "goal", "vk.awning_stall_b", 37.6, 0, "destroy", flip=True, for_=("destroy",), dh=-0.37)
    goal(m, 4.2 - 0.6, 0, "destroy")
    cloud_zones(m, (8, 26, 10, 18), (30, 48, 10, 18))
    # The foreground: the square stands on the city's bridge (the walk's own face) over the water; market
    # boats and mooring posts before it; dark leaves and oranges nearer.
    water_front(m, 0, W, EMBANK_WATER, foam=False)
    figure(m, "deco.vkf_rowboat", 16.5, base=EMBANK_WATER - 0.55, wet=True)
    figure(m, "deco.vkf_mooring_posts", 21.0, base=EMBANK_WATER - 0.9, wet=True)
    figure(m, "deco.vkf_rowboat", 43.0, base=EMBANK_WATER - 0.55, flip=True, wet=True)
    figure(m, "deco.vkf_orange_leaves", 3.8, base=-6.3, near=True)
    figure(m, "deco.vkf_white_leaves", 29.0, base=-6.5, near=True)
    figure(m, "deco.vkf_orange_leaves", 52.5, base=-6.4, near=True, flip=True)
    return done(m)


def h2_bell_terraces():
    """H2 at the design's 56 x 38 m with a shorter bell tower: `vk.bell_tower_small` (a 60 % copy, 16 m:
    belfry ledge 10 m, eave ring 13.4 m, dome top 16.2 m above the piazza). No cypress lifts: the well
    beside the tower is the step — from its roof (12.5 m) one jump reaches the belfry (19 m). The
    cypresses stand at the foot of each side, as designed; gulls circle the tower at 20-26 m."""
    W = 56
    m = new_map("vk_bell_terraces", "Bell Terraces", "high-ground", W, 42, -6, crab=50, gull=50,
                area="Hill", spawn=(8.0, 3))
    steps = [[0, 0], [6, 0], [6, 3], [13, 3], [13, 6], [19, 6], [19, 9], [37, 9], [37, 6], [43, 6], [43, 3],
             [50, 3], [50, 0], [W, 0]]
    ground(m, "ground.vk_terrace", steps)
    sx0, sx1, _ = span("vk.stair_40", "stair")
    for side, flip in ((0, False), (W, True)):
        def x(v, flip=flip):
            return W - v if flip else v
        m.place("vk.cypress", x(1.0), 0, flip=flip)
        m.place("vk.stair_40", x(6.0 - sx1), 0, flip=flip)
        m.place("vk.pergola", x(10.6), 3, flip=flip, oid=f"pergola_{'e' if flip else 'w'}")
        m.place("vk.cottage_flat", x(16.0), 6, flip=flip, oid=f"house_{'e' if flip else 'w'}")
    TOWER, WELL = 28.0, 25.6
    m.place("vk.well", WELL, 9, oid="well")
    m.place("vk.bell_tower_small", TOWER, 9, oid="bell_tower")
    m.place("vk.orange_pot_small", 33.4, 9)
    m.marker("respawn", W - 2.5, 0)
    m.marker("respawn", 35.0, 9)
    m.marker("nest", 7.5, 3, foe="crab")
    m.marker("nest", W - 7.5, 3, foe="crab")
    m.marker("nest", 12.0, 22, foe="gull")
    m.marker("nest", W - 12.0, 22, foe="gull")
    lx0, lx1, ledge = span("vk.bell_tower_small", "ledge")
    goal(m, TOWER + lx0 + 0.6, 9 + ledge, "claim")
    goal(m, TOWER, 9 + span("vk.bell_tower_small", "dome")[2], "claim")
    px0, px1, vines = span("vk.pergola", "vines")
    goal(m, 10.6 + (px0 + px1) / 2, 3 + vines, "claim")
    goal(m, W - 10.6 - (px0 + px1) / 2, 3 + vines, "claim")
    wx0, wx1, wtop = span("vk.well", "rooftop")
    goal(m, WELL + (wx0 + wx1) / 2, 9 + wtop, "claim")
    goal(m, 31.0, 9, "protect")
    at_socket(m, "goal", "vk.well", WELL, 9, "destroy", for_=("destroy",), dh=-0.34)
    goal(m, 16.0, 6, "destroy")
    goal(m, W - 16.0, 6, "destroy")
    cloud_zones(m, (3, 20, 14, 21), (3, 20, 23, 28), (36, 53, 14, 21), (36, 53, 23, 28))
    # The foreground: the terraces' walls are the stone's own face, tier on tier. Under the lowest line the map
    # asks for the meadow (the stone's own apron is 6 m more of the same wall: under four tiers it is too much
    # stone): the town's terraces rise from the flowering slope, as the concept plants their foot.
    m.front = {"Apron": "vk.meadow", "Shift": 9}
    figure(m, "deco.vkf_hibiscus", 4.6, base=-6.3, near=True)
    figure(m, "deco.vkf_boulders_three", 19.5, base=-6.3, near=True)
    figure(m, "deco.vkf_white_bush", 30.0, base=-6.1, near=True, flip=True)
    figure(m, "deco.vkf_boulder_moss", 40.0, base=-6.2, near=True, flip=True)
    figure(m, "deco.vkf_white_leaves", 52.0, base=-6.3, near=True, flip=True)
    return done(m)


def b2_royal_garden():
    """B2 at the design's 52 m with the design's 5 m terraces — and its sides swapped: the player's
    terrace is the EAST one, the boss holds the west terrace and the west rose arch. (The Garden set's
    castle headland is composed for a spawn at least 8.6 m in from the west edge; a spawn on a 5 m west
    terrace would have shown its cut edge.)"""
    W, T = 52, 5
    m = new_map("vk_royal_garden", "The Royal Garden", "boss", W, 34, -6, crab=50, gull=50,
                area="Garden", spawn=(W - 2.5, 6))
    ground(m, "ground.vk_grass", [[0, 6], [T, 6], [T, 0], [W - T, 0], [W - T, 6], [W, 6]])
    for side, flip in ((0, False), (W, True)):
        def x(v, flip=flip):
            return W - v if flip else v
        m.place("vk.balustrade", x(T - 0.9), 6, flip=flip)
        m.place("vk.topiary_small", x(1.8), 6, flip=flip)
        m.place("vk.garden_fountain", x(T + 2.4), 0, flip=flip)
        m.place("vk.hedge_short", x(T + 7.4), 0, flip=flip, oid=f"hedge_{'e' if flip else 'w'}")
        m.place("vk.rose_arch", x(T + 12.0), 0, flip=flip, oid=f"arch_{'e' if flip else 'w'}")
        m.place("vk.topiary", x(T + 15.4), 0, flip=flip)
    m.place("vk.gazebo", W / 2, 0, oid="gazebo")
    m.marker("respawn", W - T - 7.4, span("vk.hedge_short", "hedge")[2])
    m.marker("respawn", W / 2 + 2.0, span("vk.gazebo", "ring")[2])
    m.marker("nest", W / 2, span("vk.gazebo", "plinth")[2], foe="crab")
    m.marker("nest", T + 7.4, 10, foe="gull")
    m.marker("perch", T - 2.5, 6)                                         # the west terrace, first
    m.marker("perch", T + 12.0, span("vk.rose_arch", "arch")[2])         # then the west rose arch
    cloud_zones(m, (8, 24, 12, 19), (27, 44, 12, 19))
    # The foreground: the lawn's flowers are the grass's own face; the two terraces' walls are dressed stone,
    # not a field's dry stone (the map's own say); a clipped box border runs along the bed with two urns before
    # it, rose bushes nearer.
    m.front = {"Riser": "vk.wall_tier", "Shift": 26}
    for i, x in enumerate((10, 18, 26, 34, 42)):          # one clipped border, end to end, between the terraces
        figure(m, "deco.vkf_box_hedge", x, base=-2.3, flip=i % 2 == 1)
    figure(m, "deco.vkf_urn", 14.0, base=-3.3)
    figure(m, "deco.vkf_urn", 38.0, base=-3.3, flip=True)
    figure(m, "deco.vkf_roses_a", 4.2, base=-6.3, near=True)
    figure(m, "deco.vkf_roses_b", 48.0, base=-6.4, near=True)
    return done(m)


MAPS = {
    "S1": s1_sunset_beach,
    "H1": h1_windmill_hill,
    "L1": l1_fishermens_row,
    "B1": b1_castle_sea_wall,
    "S2": s2_harbour_quay,
    "L2": l2_market_day,
    "L3": l3_pomegranate_orchard,
    "H2": h2_bell_terraces,
    "H3": h3_arcade_canal,
    "B2": b2_royal_garden,
}
IDS = {"S1": "vk_sunset_beach", "H1": "vk_windmill_hill", "L1": "vk_fishermens_row", "B1": "vk_castle_sea_wall",
       "S2": "vk_harbour_quay", "L2": "vk_market_day", "L3": "vk_pomegranate_orchard", "H2": "vk_bell_terraces",
       "H3": "vk_arcade_canal", "B2": "vk_royal_garden"}


def main(argv):
    wanted = set(argv)
    for code, build in MAPS.items():
        if wanted and code not in wanted and IDS[code] not in wanted:
            continue
        build()


if __name__ == "__main__":
    main(sys.argv[1:])
