#!/usr/bin/env python3
"""A tiny authoring kit for writing combat maps as code.

`Maps/*.json` is the game's map format (`Scripts/MapCreation/Data/MapDocument.cs`).
The realm maps are composed here, in Python, rather than clicked together by hand,
because a map is a design argument ("Starfield is wide and empty so snipers rule") and
code keeps that argument legible, reviewable and repeatable: the same script always
writes the same bytes, so a map diff is a design diff.

The kit enforces the editor's own rules while you compose, so a script cannot write a
map the editor would refuse or silently repair on load:
  * one tile per cell per layer (multi-cell footprints included);
  * every footprint inside its layer's grid;
  * tile ids that actually exist (read from the `.tile.json` sidecars);
  * a sub-cell nudge only where the editor allows one (`nudge=` on `put` / `stand` / `spawn`):
    whole quarter cells, -3..3, never on terrain, never pushing a tile out of its grid.

Parallax helper: a far layer is authored in *parallax space* — see `Layer.at_camera`.

THE PLAN GRID. The game's map grid is 1 m since 2026-11-28; every map script written
before that composes on 2 m squares, and so does this kit: a "cell" in this file and in
the build scripts is a PLAN cell, `PLAN` = 2 map cells = 2 m, the module the realm kits
were drawn on. `Map.write` puts the plan on the 1 m grid as it writes (`Tools/scale64/grid.py`,
the rule the game itself applies to an older map), so a script's numbers, and what they
mean in metres, did not change. A map that needs 1 m steps is not expressible on the plan;
give the kit a `plan=1` mode when the first one is wanted.
"""

from __future__ import annotations

import json
import math
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(REPO / "Tools"))
import render_map_preview as preview  # noqa: E402  (tile metadata + the offline renderer)
from render_map_preview import metre_grid  # noqa: E402  (the 2 m -> 1 m rules)

PLAN = metre_grid.FACTOR                            # map cells per plan cell
VIEW_W, VIEW_H = preview.VIEW_W / PLAN, preview.VIEW_H / PLAN     # one screen, in plan cells (18 x 10.125)
MARKERS = {"spawn.character", "spawn.respawn", "spawn.enemy", "goal.level"}
STAMP = "2026-11-13T00:00:00.0000000Z"             # fixed: regenerating must not churn the file

_TILES = None


def tiles():
    """Tile id -> metadata with the footprint in PLAN cells. Ground and rule zones are one
    plan cell (four map cells when written); every other kind's footprint is halved from
    the registry's — a kind with an odd footprint was drawn for the 1 m grid and cannot be
    placed on the plan."""
    global _TILES
    if _TILES is None:
        _TILES = {}
        for tid, info in preview.load_tiles().items():
            plan = dict(info)
            if not (info.get("locked") and info["w"] == 1 and info["h"] == 1):
                if info["w"] % PLAN or info["h"] % PLAN:
                    continue
                plan["w"], plan["h"] = info["w"] // PLAN, info["h"] // PLAN
            _TILES[tid] = plan
    return _TILES


class MapError(Exception):
    pass


class Layer:
    def __init__(self, owner, role, name, grid_w, grid_h, parallax=(1.0, 1.0), loop=False,
                 collision=False, tint=None, opacity=1.0, autoscroll=(0.0, 0.0)):
        self.owner = owner
        self.role, self.name = role, name
        self.grid_w, self.grid_h = int(grid_w), int(grid_h)
        self.parallax = (float(parallax[0]), float(parallax[1]))
        self.loop, self.collision = bool(loop), bool(collision)
        self.tint, self.opacity = tint, float(opacity)
        self.autoscroll = (float(autoscroll[0]), float(autoscroll[1]))
        self.tiles = []
        self._occ = {}

    # ------------------------------------------------------------ placement

    def put(self, def_id, x, y, flip=False, nudge=(0, 0)):
        """Place a tile by its top-left cell.

        `nudge` slides what the tile shows and does - art, collision, a marker's point - by
        whole quarter plan cells (0.5 m), each of -3..3, without changing the cells it
        owns (MapCreation.gdd 2.3). Terrain cannot be nudged."""
        info = self.owner.tile_table().get(def_id)
        if info is None:
            raise MapError(f"{self.owner.name}/{self.name}: unknown tile '{def_id}'")
        x, y = int(x), int(y)
        w, h = info["w"], info["h"]
        if x < 0 or y < 0 or x + w > self.grid_w or y + h > self.grid_h:
            raise MapError(f"{self.owner.name}/{self.name}: '{def_id}' at ({x},{y}) size {w}x{h} "
                           f"leaves the {self.grid_w}x{self.grid_h} grid")
        sub_x, sub_y = self._check_nudge(def_id, info, x, y, nudge)
        for dy in range(h):
            for dx in range(w):
                other = self._occ.get((x + dx, y + dy))
                if other is not None:
                    raise MapError(f"{self.owner.name}/{self.name}: '{def_id}' at ({x},{y}) overlaps "
                                   f"'{other}' at cell ({x + dx},{y + dy})")
        for dy in range(h):
            for dx in range(w):
                self._occ[(x + dx, y + dy)] = def_id
        tile = {"DefId": def_id, "X": x, "Y": y}
        if sub_x:                       # written only when non-zero, like the editor's own saves
            tile["SubX"] = sub_x
        if sub_y:
            tile["SubY"] = sub_y
        if flip:
            tile["FlipX"] = True
        self.tiles.append(tile)
        return self

    def _check_nudge(self, def_id, info, x, y, nudge):
        """The editor's nudge rules (`TilePlacement`), enforced here so a script cannot write
        a nudge that `MapJson.Load` would repair with a warning."""
        sub_x, sub_y = nudge
        where = f"{self.owner.name}/{self.name}: '{def_id}' at ({x},{y})"
        if sub_x != int(sub_x) or sub_y != int(sub_y):
            raise MapError(f"{where}: a nudge is a whole number of quarter cells, got {nudge}")
        sub_x, sub_y = int(sub_x), int(sub_y)
        if sub_x == 0 and sub_y == 0:
            return 0, 0
        limit = preview.MAX_NUDGE
        if abs(sub_x) > limit or abs(sub_y) > limit:
            raise MapError(f"{where}: nudge {nudge} is outside -{limit}..{limit} quarter cells "
                           f"(move the tile a whole cell instead)")
        if preview.grid_locked(def_id, info):
            raise MapError(f"{where}: terrain and rule zones stay on the grid and cannot be nudged")
        n = preview.SUBCELLS
        if (x * n + sub_x < 0 or y * n + sub_y < 0 or
                (x + info["w"]) * n + sub_x > self.grid_w * n or (y + info["h"]) * n + sub_y > self.grid_h * n):
            raise MapError(f"{where}: nudge {nudge} pushes it out of the {self.grid_w}x{self.grid_h} grid")
        return sub_x, sub_y

    def stand(self, def_id, x, floor_y, flip=False, nudge=(0, 0)):
        """Place a tile so it STANDS on row `floor_y` (its bottom edge on that row's top)."""
        return self.put(def_id, x, floor_y - self.owner.tile_table()[def_id]["h"], flip, nudge)

    def fill(self, def_id, x0, y0, x1, y1):
        """Fill the inclusive cell rectangle with a 1x1 tile; cells already taken are skipped
        so overlapping rectangles compose (a wall crossing a floor, a pool cut into rock)."""
        for y in range(int(y0), int(y1) + 1):
            for x in range(int(x0), int(x1) + 1):
                if (x, y) not in self._occ:
                    self.put(def_id, x, y)
        return self

    def carve(self, x0, y0, x1, y1):
        """Remove whatever 1x1 tiles lie in the inclusive rectangle."""
        box = {(x, y) for y in range(int(y0), int(y1) + 1) for x in range(int(x0), int(x1) + 1)}
        keep = []
        for t in self.tiles:
            info = self.owner.tile_table()[t["DefId"]]
            if info["w"] == 1 and info["h"] == 1 and (t["X"], t["Y"]) in box:
                del self._occ[(t["X"], t["Y"])]
            else:
                keep.append(t)
        self.tiles = keep
        return self

    def row(self, def_id, y, xs):
        for x in xs:
            self.put(def_id, x, y)
        return self

    def slope(self, def_id, x, surface_row, steps, fill=None, floor=None):
        """Lay `steps` slope blocks into ONE straight ramp rising to the right.

        The ramp starts on the walking surface of row `surface_row` at column `x` (the top
        of that row, where level ground would be) and climbs one row per block. A slope
        block is `run` cells wide and two rows tall - the ramp crosses its upper row, its
        lower row is solid (`RealmTiles.Slope`, MapCreation.gdd 2.2b) - so block i sits at
        column x + run*i, one row higher than the one before.

        With `fill` (a 1x1 ground kind) everything under the ramp is packed solid down to
        row `floor` (default: the bottom of the layer), so nothing can get beneath it.
        Returns (column where the ramp ends, row whose top is the summit): lay the plateau
        from there. For a ramp rising to the left, place the blocks yourself with flip=True."""
        info = self.owner.tile_table().get(def_id)
        if info is None:
            raise MapError(f"{self.owner.name}/{self.name}: unknown tile '{def_id}'")
        run = info["w"]
        bottom = self.grid_h - 1 if floor is None else int(floor)
        for i in range(int(steps)):
            bx, by = int(x) + run * i, int(surface_row) - 1 - i
            self.put(def_id, bx, by)
            if fill:
                self.fill(fill, bx, by + info["h"], bx + run - 1, bottom)
        return int(x) + run * int(steps), int(surface_row) - int(steps)

    def tile_x(self, def_id, y, x0=0, x1=None, flip_alternate=False):
        """Lay a tiling sprite end to end across the layer (looping horizons, mist, walls)."""
        w = self.owner.tile_table()[def_id]["w"]
        x1 = self.grid_w if x1 is None else x1
        i = 0
        x = x0
        while x + w <= x1:
            self.put(def_id, x, y, flip=flip_alternate and i % 2 == 1)
            x += w
            i += 1
        return self

    def free(self, x, y):
        return (int(x), int(y)) not in self._occ

    # ------------------------------------------------------------- parallax

    def at_camera(self, cam_x, cam_y):
        """Where to author a point on this layer so that it sits at the CENTRE of the screen
        when the camera is centred on (cam_x, cam_y), in cells.

        The game draws a layer at `authored + (camera - anchor) * (1 - parallax)`, where the
        anchor is the character spawn point (MapCreation.gdd §1). So a far thing meant to be
        seen from camera C is authored at `anchor + parallax * (C - anchor)`: far layers are
        painted compressed toward the spawn, and unfold as the camera travels.
        """
        ax, ay = self.owner.anchor()
        return (ax + self.parallax[0] * (cam_x - ax), ay + self.parallax[1] * (cam_y - ay))

    def srow(self, screen_row):
        """Authored row that lands on `screen_row` of the START screen (0 = top edge,
        VIEW_H = bottom edge). The spawn sits near the floor while the camera is clamped
        inside the map, so even at spawn a far layer is not drawn at its authored rows;
        composing a sky in screen rows keeps that arithmetic in one place.
        As the camera climbs by N cells a layer sinks on screen by `parallax_y * N`."""
        _, ay = self.owner.anchor()
        _, c0y = self.owner.start_camera()
        return ay + (screen_row - VIEW_H / 2.0) + self.parallax[1] * (c0y - ay)

    def scol(self, screen_col):
        """Authored column that lands on `screen_col` of the START screen (0 = left edge)."""
        ax, _ = self.owner.anchor()
        c0x, _ = self.owner.start_camera()
        return ax + (screen_col - VIEW_W / 2.0) + self.parallax[0] * (c0x - ax)

    def pin(self, def_id, screen_col, screen_row, flip=False):
        """Place a tile by its top-left corner on the START screen. For a near-zero parallax
        layer that is where it stays for the whole fight — compose it like a picture frame."""
        return self.put(def_id, round(self.scol(screen_col)), round(self.srow(screen_row)), flip)

    def seen_from(self, def_id, cam_x, base_screen_row, flip=False):
        """Stand a far tile so it is centred on screen when the camera's centre reaches column
        `cam_x`, with its base on `base_screen_row` of the start screen. Far layers hold fewer
        things than you expect: at parallax p, a tile W cells wide uses up W / p cells of travel."""
        _, c0y = self.owner.start_camera()
        x, _ = self.at_camera(cam_x, c0y)
        info = self.owner.tile_table()[def_id]
        return self.put(def_id, round(x - info["w"] / 2.0), round(self.srow(base_screen_row)) - info["h"], flip)

    def to_json(self):
        return {
            "Role": self.role, "Name": self.name,
            "ParallaxX": self.parallax[0], "ParallaxY": self.parallax[1],
            "Loop": self.loop, "Collision": self.collision, "Tint": self.tint, "Opacity": self.opacity,
            "SwayAmplitudePx": 0.0, "SwayPeriodSec": 4.0,
            "AutoScrollX": self.autoscroll[0], "AutoScrollY": self.autoscroll[1],
            "GridW": self.grid_w, "GridH": self.grid_h,
            "Tiles": self.tiles,
        }


class Map:
    # `terrain` defaults to "*" (every altitude band), not the editor's "sea-level": the
    # overworld gives each combat node low-ground / sea-level / high-ground from its altitude,
    # and a realm that ships ONE map must serve all three or two nodes in three fall back to
    # the legacy arena (`CombatMapCatalog`). Pass a specific band only once a realm has a map
    # per band. `MapContentCheck` fails a realm that leaves a band uncovered.
    def __init__(self, map_id, name, world, w, h, canvas, terrain="*",
                 goals=("claim", "protect", "destroy", "slaughter"), hardship=(), crab=50, seagull=50):
        self.id, self.name, self.world = map_id, name, world
        self.w, self.h = int(w), int(h)
        self.canvas, self.terrain = canvas, terrain
        self.goals, self.hardship = list(goals), list(hardship)
        self.crab, self.seagull = crab, seagull
        self.layers = []
        self.battlefield = None
        self._spawn = None
        self._spawn_nudge = (0, 0)
        self._metre_edits = []

    # layers are appended back to front; add farviews, then the battlefield, then closeviews
    def farview(self, name, parallax, loop=False, grid=None, tint=None, opacity=1.0, autoscroll=(0.0, 0.0),
                collision=False):
        """`collision=True` (non-looping layers only) makes the layer's SoftVolume tiles real,
        fixed-world volumes - how a sea is laid over a whole map without taking the
        battlefield's cells (`MapCreation.gdd` section 3)."""
        gw, gh = grid or ((16 if loop else self.w), self.h)
        layer = Layer(self, "farview", name, gw, gh, parallax, loop, bool(collision) and not loop, tint, opacity, autoscroll)
        self.layers.append(layer)
        return layer

    def field(self):
        self.battlefield = Layer(self, "battlefield", "Battlefield", self.w, self.h, (1.0, 1.0), False, True)
        self.layers.append(self.battlefield)
        return self.battlefield

    def closeview(self, name="Foreground", tint=None, opacity=1.0):
        layer = Layer(self, "closeview", name, self.w, self.h, (1.0, 1.0), False, False, tint, opacity)
        self.layers.append(layer)
        return layer

    def spawn(self, x, floor_y, nudge=(0, 0)):
        """Character spawn standing on row `floor_y`. Must be set before any far layer uses
        `at_camera`, because the spawn is the parallax anchor. `nudge` (quarter cells, see
        `Layer.put`) moves the spawn point - and with it the anchor - off the cell centre."""
        self._spawn = (int(x), int(floor_y) - 1)
        self._spawn_nudge = (int(nudge[0]), int(nudge[1]))
        return self

    def anchor(self):
        """The parallax anchor, in cells: the spawn marker point the game hands to every art
        layer (`CombatMapBuild.AnchorParallax`) — the middle of the spawn cell, plus the
        spawn's nudge (`TilePlacement.Marker`)."""
        if self._spawn is None:
            raise MapError(f"{self.name}: call spawn() before composing far layers")
        return (self._spawn[0] + 0.5 + self._spawn_nudge[0] / preview.SUBCELLS,
                self._spawn[1] + 0.5 + self._spawn_nudge[1] / preview.SUBCELLS)

    def start_camera(self):
        """Camera centre when the fight starts: the spawn, clamped so the screen stays inside
        the battlefield (Camera2D limits = the battlefield rectangle)."""
        ax, ay = self.anchor()
        clamp = lambda v, lo, hi: min(max(v, lo), max(lo, hi))
        return (clamp(ax, VIEW_W / 2, self.w - VIEW_W / 2), clamp(ay, VIEW_H / 2, self.h - VIEW_H / 2))

    def finish(self):
        bf = self.battlefield
        if bf is None:
            raise MapError(f"{self.name}: no battlefield")
        if self._spawn is None:
            raise MapError(f"{self.name}: no character spawn")
        bf.put("spawn.character", *self._spawn, nudge=self._spawn_nudge)
        counts = {m: sum(1 for t in bf.tiles if t["DefId"] == m) for m in MARKERS}
        for need in ("spawn.respawn", "spawn.enemy", "goal.level"):
            if counts[need] == 0:
                raise MapError(f"{self.name}: needs at least one {need}")
        return self

    def to_json(self):
        """The plan as a format-2 document (2 m cells). `write` is what puts it on the 1 m grid."""
        return {
            "Version": 2, "Id": self.id, "Name": self.name,
            "World": self.world, "Worlds": [self.world],
            "HardshipLevels": self.hardship, "Goals": self.goals, "Terrain": self.terrain,
            "FoeCompositions": [{"Level": 0, "CrabWeight": self.crab, "SeagullWeight": self.seagull}],
            "FoeSpawnRules": {"CrabMaxCellY": None, "SeagullMinCellY": None},
            "CreatedUtc": STAMP, "ModifiedUtc": STAMP,
            "Canvas": {"Type": "solidColor", "Color": self.canvas, "ModeId": None},
            "Layers": [layer.to_json() for layer in self.layers],
        }

    def metres(self, edit):
        """An edit on the game's 1 m grid, made after the plan is carried over: `edit(doc)` gets the
        written document. For what a 2 m plan cannot say — a height in odd metres, an object with
        its settings (`metre_layer`, `metre_fill`, `metre_carve`, `metre_put`, `metre_object`)."""
        self._metre_edits.append(edit)
        return self

    def write(self, path):
        """Write the map on the game's 1 m grid: the plan (`to_json`, format 2) is carried
        over by the same rule the game applies to an older map, then the 1 m edits. A map with
        objects is format 4. Returns the written document."""
        doc = self.to_json()
        metre_grid.upgrade_map(doc, preview.load_tiles())
        for edit in self._metre_edits:
            edit(doc)
        if any(layer.get("Objects") for layer in doc.get("Layers") or []):
            doc["Version"] = max(int(doc.get("Version", 3)), 4)
        Path(path).write_text(metre_grid.map_text(doc), encoding="utf-8")
        return doc

    def tile_table(self):
        """Tile metadata in this map's cells: PLAN cells (2 m)."""
        return tiles()

    def ascii(self):
        """The battlefield as text — one character per cell — for review in a terminal."""
        bf = self.battlefield
        sym = {"ground": "#", "platform": "=", "softvolume": ":", "hazard": "^", "deco": "'",
               "spawn.character": "P", "spawn.respawn": "r", "spawn.enemy": "E", "goal.level": "G"}
        g = [["." for _ in range(bf.grid_w)] for _ in range(bf.grid_h)]
        for t in bf.tiles:
            info = tiles()[t["DefId"]]
            ch = sym.get(t["DefId"]) or sym.get(t["DefId"].split(".")[0], "?")
            ramp = t["DefId"].endswith("_slope")            # a slope block: its top row is the ramp
            for dy in range(info["h"]):
                for dx in range(info["w"]):
                    g[t["Y"] + dy][t["X"] + dx] = ("\\" if t.get("FlipX") else "/") if ramp and dy == 0 else ch
        return "\n".join(f"{y:3d} " + "".join(row) for y, row in enumerate(g))


# ======================================================================== format 4, in metres

OBJECTS_DIR = REPO / "Assets" / "Objects"
PX = 64                                   # px per metre (Units.PixelsPerMeter); a map cell is 1 m
MARKER_KINDS = {"spawn": "core.spawn", "respawn": "core.respawn", "nest": "core.nest",
                "goal": "core.goal", "perch": "core.perch"}
GREY_KINDS = {"solid": "core.grey_solid", "oneway": "core.grey_oneway", "soft": "core.grey_soft",
              "water": "core.grey_water", "current": "core.grey_current", "screen": "core.grey_screen",
              "hazard": "core.grey_hazard", "trigger": "core.grey_trigger", "deco": "core.grey_deco"}
_KINDS = None


# -- edits on the 1 m grid (Map.metres) ----------------------------------------------------

def metre_layer(doc, name):
    """A written layer by its name ("Battlefield" for the field)."""
    for layer in doc["Layers"]:
        if layer["Name"] == name:
            return layer
    raise MapError(f"{doc.get('Id')}: no layer '{name}'")


def metre_carve(layer, x0, y0, x1, y1, def_prefix=None):
    """Take away the tiles anchored in the 1 m cells x0..x1, y0..y1 (inclusive), or only those
    whose id starts with `def_prefix`."""
    layer["Tiles"] = [t for t in layer["Tiles"]
                      if not (x0 <= t["X"] <= x1 and y0 <= t["Y"] <= y1 and (def_prefix is None or t["DefId"].startswith(def_prefix)))]


def metre_put(layer, def_id, x, y, **extra):
    """A tile anchored at the 1 m cell (x, y)."""
    layer["Tiles"].append({"DefId": def_id, "X": int(x), "Y": int(y), **extra})


def metre_fill(layer, def_id, x0, y0, x1, y1):
    """A block of 1 m tiles, x0..x1 by y0..y1 inclusive."""
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            metre_put(layer, def_id, x, y)


def metre_object(layer, oid, kind, x_m, y_m, props=None, geometry=None):
    """An object with its pivot at (x_m, y_m) metres; `geometry` (a greybox copy's own shape) in
    metres from the pivot as dict(center=(x, y), size=(w, h))."""
    o = {"Id": oid, "Kind": kind, "X": num(x_m * PX), "Y": num(y_m * PX)}
    if props:
        o["Props"] = {k: v for k, v in props.items()}
    if geometry:
        o["Geometry"] = {"Shape": "rect", "Center": [num(c * PX) for c in geometry["center"]],
                         "Size": [num(v * PX) for v in geometry["size"]]}
    layer.setdefault("Objects", []).append(o)
    return o


def vine_props(direction="up", length_m=4, thickness_m=1, speed="medium", grown=False):
    """A haunted vine's settings as a copy carries them (`ObstacleSpec.ToProps`), and the shape the
    editor draws of it: its body at full length from its root (KingdomOfHorror.gdd §5.2).
    The length decides which plant of the vine's family the copy is in play (§5.2a: 1-2 m the haunted bush,
    over 2 to 4 m the haunted briar, over 4 to 7 m the haunted vine, over 7 to 12 m the great haunted vine),
    whichever of the four kinds it is placed as."""
    props = {"direction": direction, "lengthM": f"{length_m:g}", "thicknessM": f"{thickness_m:g}",
             "speed": speed, "grown": "true" if grown else "false"}
    half = thickness_m / 2
    x0, y0, x1, y1 = {"up": (-half, -length_m, half, 0), "down": (-half, 0, half, length_m),
                      "left": (-length_m, -half, 0, half), "right": (0, -half, length_m, half)}[direction]
    return props, {"center": ((x0 + x1) / 2, (y0 + y1) / 2), "size": (x1 - x0, y1 - y0)}


def object_kinds():
    """Object kind id -> its kind file (dict), from `Assets/Objects/**/*.object.json`."""
    global _KINDS
    if _KINDS is None:
        _KINDS = {}
        for f in sorted(OBJECTS_DIR.rglob("*.object.json")):
            d = json.loads(f.read_text(encoding="utf-8"))
            _KINDS[d["id"]] = d
    return _KINDS


def num(v):
    """A number as the game writes it: whole values without a decimal point."""
    r = round(float(v), 3)
    return int(r) if r == int(r) else r


def norm_deg(d):
    """A turn as the loader keeps it: within (-180, 180] (`MapObjectValidation.NormalizeDegrees`)."""
    d = float(d) % 360.0
    if d > 180.0:
        d -= 360.0
    return 0 if d == 0 else num(d)


# A motion's fields (`MotionDef`): a kind file names them in camelCase, a map file in PascalCase.
MOTION_FIELDS = ("type", "degPerSec", "phaseDeg", "amplitudeDeg", "periodSec", "phase", "amplitude", "points",
                 "speed", "mode", "holdSec", "easing", "follows", "axis", "settleSec", "stretch")


def _camel(m):
    return {k[0].lower() + k[1:]: v for k, v in (m or {}).items()}


def map_motion(m):
    """A motion in the map file's names (PascalCase: `PlacedObject.Motion`, `PartMotions`), from a
    kind file's (camelCase) or the map's own, in the order given; None stays None (a still part).
    S2 can take the crane's loop from its kind file, change its numbers and give it to a copy."""
    if m is None:
        return None
    for k in m:
        if k[0].lower() + k[1:] not in MOTION_FIELDS:
            raise MapError(f"unknown motion field '{k}' (one of {', '.join(MOTION_FIELDS)})")
    if not _camel(m).get("type"):
        raise MapError(f"a motion needs a type: {m}")
    return {k[0].upper() + k[1:]: v for k, v in m.items()}


def motion_period(m):
    """A motion's period in seconds (`ObjectMotion.PeriodOf`), in either naming; 0 when it has none."""
    m = _camel(m)
    t = m.get("type")
    if t == "rotate":
        d = float(m.get("degPerSec", 0))
        return 0.0 if d == 0 else 360.0 / abs(d)
    if t == "pendulum" and float(m.get("settleSec", 0)) > 0:
        return float(m["settleSec"])
    if t in ("pendulum", "bob", "flicker"):
        return max(0.0, float(m.get("periodSec", 0)))
    if t == "path":
        pts = m.get("points") or []
        if len(pts) < 2:
            return 0.0
        ping = m.get("mode") == "pingpong"
        length = sum(math.dist(pts[i], pts[i - 1]) for i in range(1, len(pts)))
        length = length * 2 if ping else length + math.dist(pts[-1], pts[0])
        legs = (len(pts) - 1) * 2 if ping else len(pts)
        hold = max(0.0, float(m.get("holdSec", 0)))
        if float(m.get("periodSec", 0)) > 0:
            travel = max(0.0, float(m["periodSec"]) - legs * hold)
        elif float(m.get("speed", 0)) > 0:
            travel = length / float(m["speed"])
        else:
            travel = 0.0
        return 0.0 if travel <= 0 else travel + legs * hold
    return 0.0


def is_struck(m):
    """A struck motion keeps the time since its strike (the bell): no copy's clock moves it."""
    m = _camel(m)
    return m.get("type") == "pendulum" and float(m.get("settleSec", 0)) > 0


def kind_part(kind, path):
    """A kind's part (dict) at a path from its root (`net`, `arm/net`), or None."""
    part, level = None, object_kinds().get(kind, {}).get("parts")
    for name in path.split("/"):
        part = next((q for q in level or [] if q.get("name") == name), None)
        if part is None:
            return None
        level = part.get("parts")
    return part


def copy_motions(kind, motion=None, part_motions=None):
    """Every motion a placed copy runs on its clock (struck ones left out), as `CopyMotion` gives them:
    the whole object's (the copy's own, else the kind's) and each part's (the copy's own for that path,
    else the kind's; a follower takes its leader's as the copy has it). [(path or None, motion)]."""
    k = object_kinds().get(kind, {})
    pm = part_motions or {}
    out = []
    whole = motion or k.get("motion")
    if whole and not is_struck(whole):
        out.append((None, whole))

    def walk(parts, prefix):
        for q in parts or []:
            path = prefix + q["name"]
            m = pm[path] if path in pm else q.get("motion")
            lead = _camel(m).get("follows") if m else None
            if lead:
                lead_path = prefix + lead
                m = pm[lead_path] if lead_path in pm else (kind_part(kind, lead_path) or {}).get("motion")
            if m and not is_struck(m):
                out.append((path, m))
            walk(q.get("parts"), path + "/")

    walk(k.get("parts"), "")
    return out


class ObjectMap:
    """A map in MapObjects.gdd's format 4, composed in METRES: terrain on the 1 m grid (the
    `Layer` methods, in 1 m cells), everything else as objects placed anywhere.

    Coordinates are the blueprints' (VanillaKingdomMaps.gdd §2.2): `x` metres from the map's
    west edge, `h` metres ABOVE THE MAIN FLOOR (h = 0), up positive. `bottom` is the h of the
    map's bottom edge (e.g. -5: the map reaches 5 m below its floor), so the floor line is
    `h_total + bottom` metres below the top. The kit checks what the loader would repair
    (an object's pivot inside its layer, unique ids, known kinds, parents that exist) and
    raises instead, so a script cannot write a map the game would silently change.

        m = ObjectMap("vk_sunset_beach", "Sunset Beach", "VK", 72, 30, bottom=-5, terrain="sea-level")
        m.field()
        m.grey("solid", rect=[0, 0, 2, 3])                     # a solid box, metres
        m.grey("oneway", line=[[13, 1.4], [16.5, 1.4]], tags=["crabSafe"])
        m.grey("soft", ellipse=[9.5, 7.8, 3, 2.2], tags=["crown"])
        m.place("vk.castle_tub_tree", 20, 0, flip=True)        # a rigged kind, its pivot at (20 m, h 0)
        m.marker("spawn", 11, 0); m.marker("goal", 46.25, 9.5, **{"for": "claim"})
        m.event("tsunami", From="east", SafeAboveM=9, CooldownSec=20,
                Trigger={"CalmSeconds": 25, "LingerZone": [62, 72], "LingerSeconds": 5})
        m.write(REPO / "Maps" / "vk_sunset_beach.json")
    """

    def __init__(self, map_id, name, world, w, h, bottom=0.0, canvas="#87CEEB", terrain="*",
                 goals=("claim", "protect", "destroy", "slaughter"), hardship=(), crab=50, seagull=50,
                 bounds="sealed", stamp=STAMP):
        self.id, self.name, self.world = map_id, name, world
        self.w, self.h = int(w), int(h)
        if self.w != w or self.h != h:
            raise MapError(f"{name}: a map is whole metres wide and tall (the terrain grid), got {w} x {h}")
        self.bottom = float(bottom)
        self.canvas, self.terrain = canvas, terrain
        self.goals, self.hardship = list(goals), list(hardship)
        self.crab, self.seagull = crab, seagull
        self.bounds = bounds
        self.stamp = stamp
        self.layers = []
        self.battlefield = None
        self.events = []
        self.front = None        # the map's own say over its ground faces (MapCreation.gdd §1.3): {"Riser": ...}
        self._objects = {}       # layer -> list of object dicts
        self._ids = set()

    # ---------------------------------------------------------------- frame

    def tile_table(self):
        """Tile metadata in this map's cells: 1 m."""
        return preview.load_tiles()

    @property
    def top_h(self):
        """The h of the map's top edge."""
        return self.bottom + self.h

    def px(self, x, h):
        """Layer pixels of the point x metres east, h metres above the floor."""
        return (float(x) * PX, (self.top_h - float(h)) * PX)

    def row(self, h):
        """The terrain row whose TOP is at height h (a floor at h stands on this row)."""
        r = self.top_h - float(h)
        if r != int(r):
            raise MapError(f"{self.name}: terrain is on the 1 m grid; h = {h} is not a whole metre")
        return int(r)

    # ---------------------------------------------------------------- layers

    def farview(self, name, parallax, loop=False, grid=None, tint=None, opacity=1.0, autoscroll=(0.0, 0.0),
                collision=False):
        gw, gh = grid or ((32 if loop else self.w), self.h)
        layer = Layer(self, "farview", name, gw, gh, parallax, loop, bool(collision) and not loop, tint, opacity, autoscroll)
        self.layers.append(layer)
        return layer

    def field(self):
        self.battlefield = Layer(self, "battlefield", "Battlefield", self.w, self.h, (1.0, 1.0), False, True)
        self.layers.append(self.battlefield)
        return self.battlefield

    def closeview(self, name="Foreground", tint=None, opacity=1.0):
        layer = Layer(self, "closeview", name, self.w, self.h, (1.0, 1.0), False, False, tint, opacity)
        self.layers.append(layer)
        return layer

    def fill_under(self, def_id, pts, layer=None, down_to=None):
        """Terrain: fill every 1 m cell whose centre lies under the polyline `pts` ([[x, h], ...],
        metres), down to the map's bottom (or to height `down_to`). A slope becomes a staircase on
        the grid — draw the exact slope as a `grey("solid", pts=...)` or a slope kind on top."""
        layer = layer or self.battlefield
        lo = self.bottom if down_to is None else float(down_to)
        for cx in range(layer.grid_w):
            xm = cx + 0.5
            top = _height_at(pts, xm)
            if top is None:
                continue
            for r in range(layer.grid_h):
                hm = self.top_h - (r + 0.5)        # the cell centre's height
                if lo <= hm <= top and layer.free(cx, r):
                    layer.put(def_id, cx, r)
        return layer

    def rule_zone(self, x0, x1, h0, h1, rule="rule.cloudZone", layer=None):
        """A rule zone (MapCreation.gdd §6): `rule` painted over every free 1 m cell of the layer
        from x0 to x1 metres east and h0 to h1 metres up — sky where every fight deals its clouds
        anew (`RuleResolver.ForPlay`: 2-4 of the realm's clouds a zone, never into terrain or into
        an object's art). Two zones apart deal apart: leave a cell between them. Returns the cells."""
        layer = layer or self.battlefield
        n = 0
        for r in range(self.row(h1), self.row(h0)):
            for cx in range(int(x0), int(x1)):
                if 0 <= cx < layer.grid_w and 0 <= r < layer.grid_h and layer.free(cx, r):
                    layer.put(rule, cx, r)
                    n += 1
        return n

    # ---------------------------------------------------------------- objects

    def _new_id(self, oid):
        if oid is None:
            n = len(self._ids) + 1
            while f"o{n}" in self._ids:
                n += 1
            oid = f"o{n}"
        if oid in self._ids:
            raise MapError(f"{self.name}: object id '{oid}' is used twice")
        self._ids.add(oid)
        return oid

    def place(self, kind, x, h, rot=0, flip=False, props=None, geometry=None, oid=None,
              parent=None, socket=None, motion=None, layer=None, phase=None, phase_sec=None, part_motions=None):
        """Place an object of `kind` with its pivot (the middle of its base) at (x, h) metres.
        For a child (`parent` = another object's id), (x, h) is an offset in metres from the
        parent's socket, in the parent's frame (h up). Returns the object's id.

        A copy's say over its kind's motion (MapObjects.gdd §7):
          motion=       the whole object's own motion (replaces the kind's: a cloud's drift)
          part_motions= {part path: motion} — a part's own motion in this copy (the crane's `net`
                        loop; its trolley follows it); None stops that part. Either naming (see
                        `map_motion`); written in the map's.
          phase_sec=    seconds this copy runs ahead of the fight clock (`PhaseSec`), every motion
                        of it but a struck one (the bell keeps the time of its strike)
          phase=        the same as a share of the copy's period (0.5 = half a swell out of step) —
                        refused when its motions run on different periods (give phase_sec)"""
        layer = layer or self.battlefield
        if layer is None:
            raise MapError(f"{self.name}: call field() before placing objects")
        if kind not in object_kinds() and kind not in self.tile_table():
            raise MapError(f"{self.name}: unknown object kind '{kind}'")
        objs = self._objects.setdefault(layer, [])
        if parent is not None:
            if parent not in {o["Id"] for o in objs}:
                raise MapError(f"{self.name}: parent '{parent}' is not on layer '{layer.name}'")
            X, Y = float(x) * PX, -float(h) * PX
        else:
            X, Y = self.px(x, h)
            if not (0 <= X <= layer.grid_w * PX and 0 <= Y <= layer.grid_h * PX):
                raise MapError(f"{self.name}: '{kind}' at ({x}, {h}) has its pivot outside the layer")
        o = {"Id": self._new_id(oid), "Kind": kind, "X": num(X), "Y": num(Y)}
        if norm_deg(rot):
            # A one-way top turns with its copy, and a tilted one-way is a WALL for whoever walks up into its low
            # end (the engine takes a contact within 45° of the top's own axis for a landing): a cart turned to a
            # 1:2 slope stopped every body that climbed the slope from below. Stand such a thing level.
            tops = [c for c in (object_kinds().get(kind, {}).get("colliders") or []) if c.get("role") == "oneway"]
            if tops and geometry is None:
                raise MapError(f"{self.name}: '{kind}' has a top to stand on ({', '.join(' '.join(c.get('tags') or ['oneway']) for c in tops)}) and "
                               f"cannot be turned ({rot}°): its tilted top would wall off whoever walks up into its low end")
            o["Rot"] = norm_deg(rot)
        if flip:
            o["FlipX"] = True
        if parent is not None:
            o["Parent"] = parent
        if socket is not None:
            o["Socket"] = socket
        if motion:
            o["Motion"] = map_motion(motion)
        if part_motions:
            for path in part_motions:
                if kind_part(kind, path) is None:
                    raise MapError(f"{self.name}: '{kind}' has no part '{path}' to give a motion")
        if phase is not None:
            if phase_sec is not None:
                raise MapError(f"{self.name}: '{kind}': give phase or phase_sec, not both")
            periods = sorted({round(motion_period(m), 6) for _, m in copy_motions(kind, motion, part_motions)} - {0.0})
            if not periods:
                raise MapError(f"{self.name}: nothing of '{kind}' runs on the clock, so a phase is a share of "
                               "nothing (a struck part keeps the time of its strike)")
            if len(periods) > 1:
                raise MapError(f"{self.name}: '{kind}' runs motions of {periods} s; a phase of which? Give phase_sec")
            phase_sec = float(phase) * periods[0]
        if phase_sec:
            o["PhaseSec"] = num(phase_sec)
        if part_motions:
            o["PartMotions"] = {path: map_motion(m) for path, m in part_motions.items()}
        if props:
            o["Props"] = {str(k): str(v) for k, v in props.items()}
        if geometry:
            if not object_kinds().get(kind, {}).get("greybox"):
                raise MapError(f"{self.name}: '{kind}' is not a greybox kind; only those take a geometry")
            o["Geometry"] = geometry
        objs.append(o)
        return o["Id"]

    def grey(self, what, rect=None, pts=None, line=None, ellipse=None, dome=None, circle=None,
             tags=None, tuning=None, soft=None, layer=None, oid=None, motion=None, props=None):
        """A greybox shape (MapObjects.gdd phase 1), in metres: `what` is solid, oneway, soft,
        water, current, screen, hazard, trigger or deco (the `core.grey_*` kinds).

          rect=[x0, h0, x1, h1]       a box
          pts=[[x, h], ...]           a polygon (concave is fine)
          line=[[x, h], ...]          a polyline (a one-way plank, a sloped roof)
          ellipse=[cx, ch, rx, rh]    an ellipse (a crown, a cloud)
          circle=[cx, ch, r]          a circle
          dome=[cx, h, rx, rh]        the top half of an ellipse standing on h (a dome, a rim)

        The pivot is the middle of the shape's base; the geometry is written relative to it."""
        kind = GREY_KINDS.get(what)
        if kind is None:
            raise MapError(f"{self.name}: no greybox kind '{what}' (one of {', '.join(GREY_KINDS)})")
        g, (px_, ph) = _grey_geometry(rect, pts, line, ellipse, dome, circle)
        if tags:
            g["Tags"] = list(tags)
        if tuning:
            g["Tuning"] = tuning
        if soft:
            g["Soft"] = soft
        return self.place(kind, px_, ph, geometry=g, layer=layer, oid=oid, motion=motion, props=props)

    def marker(self, what, x, h, oid=None, parent=None, socket=None, **props):
        """A marker object: spawn, respawn, nest (foe=crab|gull), goal (for="claim,protect"),
        perch. Its feet stand at (x, h); its point is a metre above. With `parent` (and
        `socket`), (x, h) is an offset from that socket and the marker rides its parent."""
        kind = MARKER_KINDS.get(what)
        if kind is None:
            raise MapError(f"{self.name}: no marker '{what}' (one of {', '.join(MARKER_KINDS)})")
        props = {k: (",".join(v) if isinstance(v, (list, tuple)) else v) for k, v in props.items() if v is not None}
        return self.place(kind, x, h, props=props or None, oid=oid, parent=parent, socket=socket)

    def event(self, type_, **fields):
        """A map rule (MapObjects.gdd §9), fields as the map file names them (PascalCase)."""
        e = {"Type": type_}
        e.update(fields)
        self.events.append(e)
        return self

    # ---------------------------------------------------------------- output

    def finish(self):
        bf = self.battlefield
        if bf is None:
            raise MapError(f"{self.name}: no battlefield")
        kinds = [o["Kind"] for o in self._objects.get(bf, [])]
        need = {"spawn": "core.spawn", "respawn": "core.respawn", "nest": "core.nest"}
        for what, kind in need.items():
            tile = {"spawn": "spawn.character", "respawn": "spawn.respawn", "nest": "spawn.enemy"}[what]
            if kind not in kinds and not any(t["DefId"] == tile for t in bf.tiles):
                raise MapError(f"{self.name}: needs a {what} marker")
        if kinds.count("core.spawn") + sum(1 for t in bf.tiles if t["DefId"] == "spawn.character") != 1:
            raise MapError(f"{self.name}: needs exactly one spawn")
        wants_goal = any(g != "slaughter" for g in self.goals)
        if wants_goal and not ({"core.goal", "core.perch"} & set(kinds)) and not any(t["DefId"] == "goal.level" for t in bf.tiles):
            raise MapError(f"{self.name}: needs a goal (or perch) marker")
        return self

    def to_json(self):
        doc = {
            "Version": 4 if (self.bounds or self.events or any(self._objects.values())) else 3,
            "Id": self.id, "Name": self.name, "World": self.world, "Worlds": [self.world] if self.world else [],
            "HardshipLevels": self.hardship, "Goals": self.goals, "Terrain": self.terrain,
            "FoeCompositions": [{"Level": 0, "CrabWeight": self.crab, "SeagullWeight": self.seagull}],
            "FoeSpawnRules": {"CrabMaxCellY": None, "SeagullMinCellY": None},
            "CreatedUtc": self.stamp, "ModifiedUtc": self.stamp,
            "Canvas": {"Type": "solidColor", "Color": self.canvas, "ModeId": None},
        }
        if self.bounds:
            doc["Bounds"] = self.bounds
        if self.events:
            doc["Events"] = self.events
        if self.front:
            doc["Front"] = self.front
        doc["Layers"] = []
        for layer in self.layers:
            d = layer.to_json()
            objs = self._objects.get(layer)
            if objs:
                d["Objects"] = objs
            doc["Layers"].append(d)
        return doc

    def write(self, path):
        """Write the map as the game reads it (format 4 when it has objects, events or bounds)."""
        doc = self.to_json()
        Path(path).parent.mkdir(parents=True, exist_ok=True)
        Path(path).write_text(metre_grid.map_text(doc), encoding="utf-8")
        return doc


def _height_at(pts, x):
    """The height of a polyline [[x, h], ...] at x (None outside it)."""
    for (x0, h0), (x1, h1) in zip(pts, pts[1:]):
        if min(x0, x1) <= x <= max(x0, x1):
            if x1 == x0:
                return max(h0, h1)
            return h0 + (h1 - h0) * (x - x0) / (x1 - x0)
    return None


def _grey_geometry(rect, pts, line, ellipse, dome, circle):
    """(geometry dict in px from the pivot, (pivot x, pivot h) in metres) for `ObjectMap.grey`."""
    given = [g for g in (rect, pts, line, ellipse, dome, circle) if g is not None]
    if len(given) != 1:
        raise MapError("a greybox shape takes exactly one of rect, pts, line, ellipse, dome, circle")
    if rect is not None:
        x0, h0, x1, h1 = map(float, rect)
        x0, x1 = min(x0, x1), max(x0, x1)
        h0, h1 = min(h0, h1), max(h0, h1)
        w, hh = (x1 - x0) * PX, (h1 - h0) * PX
        return {"Shape": "rect", "Center": [0, num(-hh / 2)], "Size": [num(w), num(hh)]}, ((x0 + x1) / 2, h0)
    if ellipse is not None:
        cx, ch, rx, rh = map(float, ellipse)
        return {"Shape": "ellipse", "Center": [0, num(-rh * PX)], "Size": [num(2 * rx * PX), num(2 * rh * PX)]}, (cx, ch - rh)
    if circle is not None:
        cx, ch, r = map(float, circle)
        return {"Shape": "circle", "Center": [0, num(-r * PX)], "Radius": num(r * PX)}, (cx, ch - r)
    if dome is not None:
        cx, h, rx, rh = map(float, dome)
        n = 24
        ring = [[num(rx * PX * math.cos(math.pi * (1 + i / n))), num(rh * PX * math.sin(math.pi * (1 + i / n)))] for i in range(n + 1)]
        return {"Shape": "polygon", "Points": ring}, (cx, h)
    pl = pts if pts is not None else line
    xs = [float(p[0]) for p in pl]
    hs = [float(p[1]) for p in pl]
    pivot = ((min(xs) + max(xs)) / 2, min(hs))
    rel = [[num((float(x) - pivot[0]) * PX), num(-(float(h) - pivot[1]) * PX)] for x, h in pl]
    if pts is not None:
        if len(rel) < 3:
            raise MapError("a polygon needs three points")
        return {"Shape": "polygon", "Points": rel}, pivot
    if len(rel) < 2:
        raise MapError("a line needs two points")
    return {"Shape": "polyline", "Points": rel}, pivot


GREY_KINDS.update({"cloud": "core.grey_cloud", "springboard": "core.grey_springboard", "bell": "core.grey_bell",
                   "fruit_tree": "core.grey_fruit_tree", "breakable": "core.grey_breakable"})
