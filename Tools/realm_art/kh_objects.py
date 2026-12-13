#!/usr/bin/env python3
"""The Kingdom of Horror's objects (`Docs/_handoff/kh-art.md` §7; the method is the Vanilla
Kingdom's, `vk_objects.py`, whose cutting and measuring this script borrows).

Every object is a thing painted whole on a free sheet in the realm's SETTLED look:
  * the first round's free sheets (`KHC-KH-…`, 2026-12-04, GPT Image 2.5 Sunburst from the three
    district concepts) — until now cut into `deco.*` tiles that collided with nothing;
  * the assets designed again on 2026-12-09 (`KHF-KH-…`, `khf_objects_prompts.json`): the five
    maps' main subjects, each alone and large, and the things that make a road harder.
Each is cut, scaled to 64 px per metre at a size chosen against a 2 m fighter, and MEASURED:
what is stood on, what is a wall, what burns, what swings. Output per object:

    Assets/Objects/KingdomOfHorror/<name>.png          the sprite (its pixels ARE its size)
    Assets/Objects/KingdomOfHorror/<name>.art.json     the measuring, in the art's own words
    Assets/Objects/KingdomOfHorror/<name>.object.json  the kind the game loads (objectkit's `from-art`)

and `kh.catalogue.json`, the editor's library for the realm (MapObjects.gdd §10a).

A thing that hangs (the Great Lantern, the walkway on its ropes, the cage, a banner) has its
pivot at the TOP MIDDLE, the point it hangs from, so a map places the hook and a pendulum swings
it about that point. Everything else stands on the middle of its base.

Usage:
    /opt/homebrew/bin/python3 Tools/realm_art/kh_objects.py [kit ...] [--sheet DIR]

kits: subjects, roads, castle, yard, wood, mire, traps. `--sheet DIR` writes `kh_<kit>_objects.jpg` there: every
object of the kit at one scale beside a 2 m fighter with its colliders drawn (green one-way, blue
solid, red hazard).
"""
from __future__ import annotations

import json
import math
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path.insert(0, str(HERE))
sys.path.insert(0, str(ROOT / "Tools"))
sys.path.insert(0, str(ROOT / "Tools" / "map_objects"))
import vk_objects as V  # noqa: E402
import objectkit  # noqa: E402

REALM, REALM_DIR = "kh", "KingdomOfHorror"
OUT = ROOT / "Assets" / "Objects" / REALM_DIR
MANIFEST = ROOT / "Docs" / "Art" / "Realms" / REALM_DIR / "manifest.json"
PIPELINE = "Tools/realm_art/kh_objects.py"
MAGENTA_SHEETS = {"KHC-KH-CASTLE-PIECES"}          # the one free sheet painted on magenta
V.OUT, V.MANIFEST, V.PIPELINE = OUT, MANIFEST, PIPELINE

_rows = None
_vk_sheet = V.sheet


def manifest_row(sheet_id: str) -> dict:
    global _rows
    if _rows is None:
        _rows = {r["file"][:-4]: r for r in json.loads(MANIFEST.read_text(encoding="utf-8"))["images"]}
    return _rows.get(sheet_id, {})


def provenance(sheet_id: str, box, scale: float, piece: int) -> dict:
    row = manifest_row(sheet_id)
    return {"sheet": sheet_id, "piece": piece, "boxInSheet": [int(v) for v in box], "scale": round(scale, 4),
            "input": row.get("input", ""), "model": row.get("model", ""), "time": row.get("generated", ""),
            "usd": row.get("usd", 0), "credits": row.get("credits", 0), "prompt": row.get("prompt", ""),
            "source": row.get("source", ""), "pipeline": PIPELINE}


V.provenance = provenance
_keyed: dict = {}


def sheet(sheet_id: str, key: str = "green"):
    """A sheet as RGBA. The one sheet on magenta takes the first kit's STRICT key (`kh_kit.key_strict`:
    by distance to pure #FF00FF alone, its rim un-mixed): the Vanilla Kingdom's magenta key reads
    this realm's violet stone as key colour and leaves holes in it."""
    if sheet_id in MAGENTA_SHEETS:
        if sheet_id not in _keyed:
            import kh_kit
            _keyed[sheet_id] = kh_kit.keyed(sheet_id)
        return _keyed[sheet_id]
    return _vk_sheet(sheet_id, key)


V.sheet = sheet

# ── behaviours and motions, in the words objectkit turns into the engine's ─────────────
GIVES_WAY = lambda hold=0.6, back=4.0: {"behaviour": {"type": "temporary", "holdSeconds": hold, "reformSeconds": back}}  # noqa: E731
SPRING = lambda m: {"behaviour": {"type": "springboard", "launchM": m}}  # noqa: E731
SWINGS = lambda deg, period: ("motion", {"type": "pendulum", "amplitudeDeg": deg, "periodSec": period})  # noqa: E731
HANGS = ("pivot_top",)
SPIKES, FIRE, LAVA = {"scene": "SpikeHazard"}, {"scene": "FireHazard"}, {"scene": "LavaHazard"}
# A collider's tag is one the game knows (`ColliderTags.Known`, ObjectKindRegistry.cs; the content check refuses any
# other): what a body must land and stand on is a `deck` or a `ledge` (the landing probes drop one on each), a
# natural top is a `rock`, a `trunk`, an `arch`, a `step`, a `pillar` or a `cap`; `spikes` and `thorn` are this kit's.


def apply(o: "V.Obj", r) -> None:
    """This realm's few rules; every other rule is the Vanilla Kingdom's (`vk_objects.apply_rule`).
    Fractions are of the fitted sprite: x from its left edge, y from its top edge."""
    h, w = o.img.shape[:2]
    op = r[0]
    if op == "pivot_top":                      # it hangs: the pivot is the top middle
        o.pivot = (w / 2.0, 0.0)
    elif op == "flat":                         # a level top where the art says so: (tag, x0f, x1f, yf[, extra])
        _, tag, x0f, x1f, yf = r[:5]
        extra = dict(r[5]) if len(r) > 5 else {}
        y = yf * h
        o.line(extra.pop("role", "oneway"), [(x0f * w, y), (x1f * w, y)], [tag], heightM=o.height_of(y), **extra)
    elif op == "top":                          # a LEVEL top at the art's own height: (tag, x0f, x1f[, extra])
        # The Vanilla Kingdom's `top` follows the paint; here a platform's top is one level line at the
        # median height of its paint over the span, so feet do not climb bumps of moss and the realm's
        # reach check (KhMapsCheck: "the one-way is level") can walk it.
        import numpy as np
        _, tag, x0f, x1f = r[:4]
        extra = dict(r[4]) if len(r) > 4 else {}
        extra.pop("smooth", None)
        xa, xb = int(round(x0f * w)), int(round(x1f * w))
        prof = V.top_profile(o.img, xa, xb).astype(float)
        ok = prof >= 0
        y = float(np.median(prof[ok]))
        xs = np.nonzero(ok)[0]
        o.line(extra.pop("role", "oneway"), [(xa + int(xs.min()), y), (xa + int(xs.max()) + 1, y)], [tag],
               heightM=o.height_of(y), **extra)
    elif op == "lintel":                       # a wall over a passage: solid from y0f down to y1f, open beneath
        _, y0f, y1f = r[:3]
        x0f, x1f = r[3] if len(r) > 3 else (0.0, 1.0)
        o.poly("solid", [(x0f * w, y0f * h), (x1f * w, y0f * h), (x1f * w, y1f * h), (x0f * w, y1f * h)], ["wall"],
               heightM=o.height_of(y0f * h))
        o.notes.append(f"a wall over a passage {round((1 - y1f) * h / V.PPM, 2)} m high; its top is {o.height_of(y0f * h)} m up")
    else:
        V.apply_rule(o, r)


def run_sheet(kit: str, sid: str, specs: list, min_px: int = 2500) -> list:
    """`vk_objects.run_sheet` with this realm's rules: a spec is (name, family, category, fit, rules)."""
    rgba = V.sheet(sid)
    pcs = V.pieces(rgba, min_px=min_px)
    if len(pcs) < len(specs):
        raise SystemExit(f"{sid}: {len(pcs)} pieces for {len(specs)} specs")
    out = []
    for i, sp in enumerate(specs):
        if sp is None:
            continue
        name, family, cat, fspec, rules = sp
        img, s = V.fit_spec(V.cut(rgba, *pcs[i]), fspec)
        o = V.Obj(kit, name, family or f"{REALM}.{name}", V.clean(img), provenance(sid, pcs[i][1], s, i), category=cat)
        for r in rules:
            apply(o, r)
        out.append(o)
    return out


def D(name, fit, family=None, hangs=False):            # a picture: nothing collides
    return (name, family, "decoration", fit, [HANGS] if hangs else [])


def P(name, fit, family=None):                         # a plant that is picture (a tree without eyes)
    return (name, family, "plant", fit, [])


# ── the Hollow Yard as the owner drew it (2026-12-10, `Docs/_handoff/kh-art.md` §8) ─────
# The mechanism dragon (KingdomOfHorror.gdd §5.7). How it runs (its steps, its clock, its rest) is its numeric
# file's, `Data/Balance/Obstacles/LavaDragon.json`. Here are only the measures of ITS ART that the behaviour
# needs: which way the painted tail points from its hub, how long it is and where a blow lands on it, and the
# fall's picture.
# A background (`ObjectKind.BackgroundTag`): painted behind the fight, its body blocks nobody, and what a
# Vine Zone deals stands in front of it. The owner on the walls: "这个背景只有上面是可以踩人的，中间不会挡人".
# (v0.17.28 dropped this line with the dragon's numbers and the castle kit could not be cut again until 2026-12-14.)
BACKGROUND = ["background"]
# `tailCellsAt` (v0.22.1; the owner, 2026-12-13: "The dragon's tail's hitbox is too small"): the circles a blow
# lands on, fitted to the tail's picture — [along its line from the hub, to its side (a quarter turn clockwise
# of the line: positive), radius], in metres. They cover 99.6 % of `lava_dragon_tail.png`; the old row of
# `tailCells` circles of `tailRadiusM` down the middle covered 82 % (the tail curls, and its tip stands to one
# side). The row stays as what a kind without the list gets.
DRAGON = {"type": "lavaDragon",
          "axisDeg": -74.0, "tailLengthM": 5.0, "tailRadiusM": 1.1, "tailCells": 3, "hubRadiusM": 1.2,
          "tailCellsAt": [[0.0, 0.0, 1.45], [1.2, -0.1, 1.5], [2.3, 0.0, 1.3], [3.4, 0.1, 1.15], [4.4, -0.6, 1.5], [5.0, -1.6, 1.25]],
          "fallSprite": "res://Assets/Sprites/Tiles/KingdomOfHorror/Backdrop/Castle/khc_lavafall.png", "fallWidthM": 2.0}
DRAGON_PORTRAIT = ROOT / "Assets" / "Sprites" / "Obstacles" / "LavaDragon" / "lava_dragon.png"


def mechanism_dragon() -> "V.Obj":
    """The Lava Dragon as a mechanism: `KHF-KH-DRAGON-PARTS` holds the dragon without its tail and its
    tail alone, each with a toothed hub. The body is the kind's picture (9 m tall; its saddle and its neck
    are stood on, its jaws carry the spout); the tail is its part `tail`, pinned hub on hub, which the
    behaviour `lavaDragon` turns by steps. The hub is a trigger that carries the behaviour's numbers."""
    sid = "KHF-KH-DRAGON-PARTS"
    rgba = V.sheet(sid)
    pcs = sorted(V.pieces(rgba, min_px=2500), key=lambda t: int(t[0].sum()))
    if len(pcs) < 2:
        raise SystemExit(f"{sid}: {len(pcs)} pieces, wanted the tail and the body")
    tail_piece, body_piece = pcs[-2], pcs[-1]
    body, k = V.fit_spec(V.cut(rgba, *body_piece), ("h", 9.0))
    o = V.Obj("subjects", "lava_dragon", f"{REALM}.lava_dragon", V.clean(body), provenance(sid, body_piece[1], k, 1),
              category="structure")
    h, w = o.img.shape[:2]
    for r in (("flat", "ledge", 0.40, 0.625, 0.505), ("flat", "step", 0.705, 0.80, 0.415),
              ("socket", "attach:spout", 0.936, 0.733)):
        apply(o, r)
    hub = (0.095 * w, 0.675 * h)                         # the iron pin of the hub on its rump
    radius = DRAGON["hubRadiusM"] * V.PPM
    o.ellipse("trigger", (hub[0], hub[1], radius, radius), ["hub"], behaviour=dict(DRAGON))
    crop = V.cut(rgba, *tail_piece)
    tail = V.clean(V.A.resize(crop, crop.shape[1] * k, crop.shape[0] * k))   # the body's scale: the hubs are one size
    th, tw = tail.shape[:2]
    o.parts.append({"name": "tail", "sprite": "lava_dragon_tail.png", "img": tail,
                    "pivotPx": [round(0.433 * tw, 1), round(0.829 * th, 1)],      # the iron pin of the tail's hub
                    "at": V.rel([hub], o.pivot)[0],
                    "provenance": provenance(sid, tail_piece[1], k, 0)})
    o.notes.append("a mechanism (behaviour lavaDragon): its tail, the part `tail`, turns by steps about the hub; "
                   "picture but for its saddle and its neck; it pours from the spout when the tail is at its rightmost")
    # The whole dragon, its tail pinned as it is painted (its rightmost): the dictionary's picture.
    import numpy as np
    ax, ay = hub[0] - 0.433 * tw, hub[1] - 0.829 * th                 # the tail's corner in the body's picture
    x0, y0 = int(min(0, np.floor(ax))), int(min(0, np.floor(ay)))
    x1, y1 = int(max(w, np.ceil(ax + tw))), int(max(h, np.ceil(ay + th)))
    whole = np.zeros((y1 - y0, x1 - x0, 4), dtype=o.img.dtype)
    whole[-y0:-y0 + h, -x0:-x0 + w] = o.img
    ty, tx = int(round(ay)) - y0, int(round(ax)) - x0
    under = whole[ty:ty + th, tx:tx + tw]
    a = tail[..., 3:4]
    under[..., :3] = tail[..., :3] * a + under[..., :3] * (1 - a)
    under[..., 3:4] = a + under[..., 3:4] * (1 - a)
    DRAGON_PORTRAIT.parent.mkdir(parents=True, exist_ok=True)
    V.save_png(whole, DRAGON_PORTRAIT)
    return o


def viaduct_cuts(whole: "V.Obj", feet_m: float = 1.8) -> list:
    """Three walls out of the dragon's viaduct (the owner's sketch: "三个这样的背景墙吧，左右分别是半个"), all
    picture but for the walk:
      * `viaduct_west`, `viaduct_east`: the viaduct cut down the crown of its arch. `viaduct_west` stands
        against a map's WEST edge (the picture's east half: its arch runs off the map, its broken end points
        in), `viaduct_east` against the east edge; the cut edge goes on the map's edge.
      * `viaduct_mid`: the whole viaduct without the two lowest steps of its piers' feet (`feet_m`), which
        spread wider than the first dais (12 m): what is left of each foot, 4 m wide, stood on that dais, and
        its walk was 1.8 m under the halves'. No map uses it since 2026-12-14: the owner asked for one height
        ("中间的石柱比旁边的矮"), the dais was painted 16 m long (`dais`) and the Hollow Yard stands the WHOLE
        viaduct on it. It stays in the kit as a shorter length for a map that wants one."""
    h, w = whole.img.shape[:2]
    mid = w // 2
    deck = next(c for c in whole.colliders if c["role"] == "oneway")
    y = deck["points"][0][1] + whole.pivot[1]
    x0, x1 = (min(p[0] for p in deck["points"]) + whole.pivot[0], max(p[0] for p in deck["points"]) + whole.pivot[0])
    out = []
    for name, a, b, d0, d1 in (("viaduct_west", mid, w, 0.0, x1 - mid), ("viaduct_east", 0, mid, x0, float(mid))):
        o = V.Obj("castle", name, f"{REALM}.dragon_viaduct", whole.img[:, a:b].copy(),
                  dict(whole.prov, note=f"half of dragon_viaduct: its columns {a}..{b}"), category="structure")
        o.line("oneway", [(d0, y), (d1, y)], ["deck"], heightM=o.height_of(y))
        o.notes.append("half of the dragon's viaduct, cut at the crown of its arch: the cut edge goes on a map's edge")
        o.tags = BACKGROUND
        out.append(o)
    cut = int(round(feet_m * V.PPM))
    o = V.Obj("castle", "viaduct_mid", f"{REALM}.dragon_viaduct", whole.img[:h - cut].copy(),
              dict(whole.prov, note=f"dragon_viaduct without the lowest {cut} px of its feet"), category="structure")
    o.pivot = (w / 2.0, float(h - cut))
    o.line("oneway", [(x0, y), (x1, y)], ["deck"], heightM=o.height_of(y))
    o.notes.append(f"the dragon's viaduct to stand on its dais: the lowest {feet_m} m of its piers' feet are cut away")
    o.tags = BACKGROUND
    whole.tags = BACKGROUND
    out.append(o)
    return out


def _block(sid: str, top_m: float):
    """A long low block with a level top (a dais), fitted to the ground cells it is laid over: its level top is
    `top_m` long, to the pixel, at ONE scale (never stretched). How tall that leaves it is the painter's: the map
    stands it with its top on the cells' top, and what it has more than the ground is deep lies under the
    floor's line at its foot. Returns (picture, the top's row, its west and east ends in px, the sheet's box,
    the scale)."""
    import numpy as np
    rgba = V.sheet(sid)
    piece = max(V.pieces(rgba, min_px=2500), key=lambda t: int(t[0].sum()))
    crop = V.cut(rgba, *piece)
    y = V.first_wide_row(crop, 0.8)
    xs = np.nonzero(crop[y + 2, :, 3] > 0.5)[0]
    k = top_m * V.PPM / float(xs.max() + 1 - xs.min())
    img = V.clean(V.A.resize(crop, crop.shape[1] * k, crop.shape[0] * k))
    y = V.first_wide_row(img, 0.8)
    xs = np.nonzero(img[y + 2, :, 3] > 0.5)[0]
    x0 = int(xs.min())
    return img, y, x0, x0 + int(round(top_m * V.PPM)), piece[1], k


def _picture_block(o: "V.Obj", y: float, x0: float, x1: float, what: str) -> "V.Obj":
    """A block that is picture: the map lays ground cells behind it and its level top is their top."""
    o.sockets["attach:top_west"] = V.rel([(float(x0), float(y))], o.pivot)[0]
    o.sockets["attach:top_east"] = V.rel([(float(x1), float(y))], o.pivot)[0]
    o.notes.append(f"picture: the map lays ground cells behind it; its level top is {o.height_of(y)} m up and "
                   f"{round((x1 - x0) / V.PPM, 2)} m long; {what}")
    o.tags = BACKGROUND
    return o


def dais() -> "V.Obj":
    """The dais the dragon's viaduct stands on (the owner: "中间需要想想给个什么台子"): the house of the
    clockwork its tail winds, 4 m tall. Picture: the map lays ground cells behind it, and its level top is
    their top (sockets `attach:top_west` and `attach:top_east` are its ends).

    Since 2026-12-14 it is 16 m long (`KHI-KH-DAIS`, the first dais painted again a third longer; the first,
    `KHF-KH-DAIS`, was 12.4 m): the WHOLE viaduct stands on it, whose feet are 15.5 m wide, so the dragon's
    wall is as tall as the two halves at the map's edges (the owner: "中间的石柱比旁边的矮")."""
    sid = "KHI-KH-DAIS"
    img, y, x0, x1, box, k = _block(sid, 16.0)
    o = V.Obj("yard", "dragon_dais", f"{REALM}.dragon_dais", img, provenance(sid, box, k, 0), category="structure")
    return _picture_block(o, y, x0, x1, "sixteen cells of ground")


def side_bases() -> list:
    """The clockwork bases under the two half viaducts (the owner, 2026-12-13: "旁边的下面也应该像中间的一样是机关"):
    ONE block the dais's size, with another clockwork in it, cut in two down the middle of its top as the
    viaduct is cut down the crown of its arch. `yard_base_west` stands against a map's WEST edge (the
    picture's east half: its cut on the map's edge, its finished end toward the yard), `yard_base_east` against
    the east edge. Pictures: the map lays the banks' ground cells behind them."""
    sid = "KHI-KH-BASES"
    img, y, x0, x1, box, k = _block(sid, 16.0)
    mid = (x0 + x1) // 2
    out = []
    for name, a, b, t0, t1 in (("yard_base_west", mid, img.shape[1], 0, x1 - mid), ("yard_base_east", 0, mid, x0, mid)):
        o = V.Obj("yard", name, f"{REALM}.yard_base", img[:, a:b].copy(),
                  dict(provenance(sid, box, k, 0), note=f"half of the block: its columns {a}..{b}"), category="structure")
        out.append(_picture_block(o, y, t0, t1, "half of the side walls' base, cut down its middle: the cut edge goes on a map's edge"))
    return out


def long_cage(cage: "V.Obj", extra_m: float = 2.5) -> "V.Obj":
    """The hanging cage on a longer chain (the owner's sketch: a box hung from the end of the west wall):
    the cage's own picture with a whole number of its chain's links put in, so its roof hangs about
    `extra_m` lower under its hook. It swings through the same width as the short one."""
    import math
    import numpy as np
    img = cage.img
    deck = next(c for c in cage.colliders if c["role"] == "oneway")
    deck_y = deck["points"][0][1] + cage.pivot[1]
    rows = (img[..., 3] > 0.5).sum(axis=1).astype(float)
    a, b = 8, int(deck_y) - 30                            # the chain's rows, clear of its top ring and of the roof
    best, period = -1.0, 0
    for lag in range(14, (b - a) // 2):
        u, v = rows[a:b - lag] - rows[a:b].mean(), rows[a + lag:b] - rows[a:b].mean()
        score = float((u * v).sum() / (math.sqrt(float((u * u).sum()) * float((v * v).sum())) + 1e-9))
        if score > best + 0.02:                           # the shortest lag that repeats: one pair of links
            best, period = score, lag
    count = max(1, round(extra_m * V.PPM / period))
    y0 = a + (b - a - period) // 2
    strip = img[y0:y0 + period]
    longer = np.concatenate([img[:y0]] + [strip] * count + [img[y0:]], axis=0)
    added = count * period
    o = V.Obj("roads", "hanging_cage_long", f"{REALM}.hanging_cage", longer,
              dict(cage.prov, note=f"hanging_cage with {count} more pairs of chain links ({added} px)"),
              pivot=(longer.shape[1] / 2.0, 0.0), category="platform")
    xs = [p[0] + cage.pivot[0] for p in deck["points"]]
    o.line("oneway", [(min(xs), deck_y + added), (max(xs), deck_y + added)], ["deck"], heightM=o.height_of(deck_y + added))
    swing = cage.motion or {"type": "pendulum", "amplitudeDeg": 16, "periodSec": 3.6}
    reach = math.sin(math.radians(swing["amplitudeDeg"])) * deck_y
    o.motion = {"type": "pendulum", "amplitudeDeg": round(math.degrees(math.asin(reach / (deck_y + added))), 1),
                "periodSec": round(swing["periodSec"] * math.sqrt((deck_y + added) / deck_y), 1)}
    o.notes.append(f"its roof hangs {o.m(deck_y + added)} m under its hook; it swings as wide as the short cage")
    return o


# ── the five maps' main subjects, and what belongs to them ─────────────────────────────
def subjects() -> list:
    out = []
    # The Lava Dragon is a mechanism (v0.17.27, `mechanism_dragon`): its body and its tail are two pieces.
    out.append(mechanism_dragon())
    # The Grinning Gate: 14 m tall, picture; the map lays the wall behind it and its crown is that wall's top.
    out += run_sheet("subjects", "KHF-KH-GATE", [
        ("grinning_gate", None, "structure", ("h", 14.0),
         [("note", "picture: the map lays its wall as ground cells behind it, 6 m wide over a passage 6 m high "
                   "(the realm's reach check wants walls as tiles; `build_kh_redo.mire_to_gate`)")])])
    out += run_sheet("subjects", "KHF-KH-KEEP", [D("pumpkin_keep", ("w", 26.0))])
    out += run_sheet("subjects", "KHF-KH-GIANT", [P("hollow_giant", ("h", 20.0))])
    # The Great Lantern hangs (pivot: the chains' rings) and sways a little; its mossy top holds a fighter.
    out += run_sheet("subjects", "KHF-KH-LANTERN", [
        ("great_lantern", None, "structure", ("w", 7.0),
         [HANGS, ("flat", "cap", 0.22, 0.78, 0.475), SWINGS(3, 5.0)])])
    return out


# ── the roads: what is stood on, and what makes a road harder ──────────────────────────
def roads() -> list:
    out = []
    out += run_sheet("roads", "KHF-KH-SWING", [
        ("hanging_walkway", None, "platform", ("w", 7.2),
         [HANGS, ("flat", "deck", 0.14, 0.83, 0.755), SWINGS(13, 3.2)])])
    out += run_sheet("roads", "KHF-KH-TRAPS", [
        ("hanging_cage", None, "platform", ("h", 5.2), [HANGS, ("flat", "deck", 0.04, 0.96, 0.595), SWINGS(16, 3.6)]),
        ("iron_spikes", None, "hazard", ("w", 3.0), [("hazard_rect", "spikes", 0.03, 0.05, 0.97, 0.78, SPIKES)]),
        ("thorn_bramble", None, "hazard", ("w", 3.0), [("hazard_rect", "thorn", 0.05, 0.15, 0.95, 1.0, SPIKES)]),
        ("rotten_bridge", None, "platform", ("w", 4.0), [("top", "deck", 0.1, 0.9, dict(GIVES_WAY(), smooth=0.3))]),
    ])
    out.append(long_cage(next(o for o in out if o.name == "hanging_cage")))
    out += run_sheet("roads", "KHC-KH-PLATFORMS", [
        ("mossy_limb", None, "platform", ("w", 10.0), [("top", "ledge", 0.06, 0.94, {"smooth": 0.5})]),
        ("plank_walk", None, "platform", ("w", 10.0), [("top", "deck", 0.01, 0.99, {"smooth": 0.3})]),
        ("root_arch", None, "platform", ("w", 5.0), [("top", "arch", 0.12, 0.88, {"smooth": 0.4})]),
        ("stone_ledge", None, "platform", ("w", 3.0), [("top", "ledge", 0.04, 0.96, {"smooth": 0.3})]),
    ])
    return out


# ── the castle's pieces ────────────────────────────────────────────────────────────────
def castle() -> list:
    out = []
    WALL = [("solid", "wall")]
    out += run_sheet("castle", "KHC-KH-CASTLE-PIECES", [
        ("wall_block", "kh.wall_block", "structure", ("w", 4.0), WALL),
        ("low_gate", None, "structure", ("w", 5.0), [("lintel", 0.0, 0.30)]),
        D("cone_roof", ("w", 4.2)),
        D("battlement", ("w", 6.0)),
        D("slim_tower", ("h", 9.0)),
        ("hoarding", None, "platform", ("w", 5.0), [("top", "ledge", 0.03, 0.97, {"smooth": 0.3})]),
    ])
    out += run_sheet("castle", "KHC-KH-CASTLE-WALLS", [
        (f"wall_block_{c}", "kh.wall_block", "structure", ("w", 4.0), WALL) for c in "bcdefg"])
    out += run_sheet("castle", "KHC-KH-CASTLE-KEEP", [D("tower_keep", ("h", 16.0)), D("turret", ("h", 10.0))])
    out += run_sheet("castle", "KHC-KH-CASTLE-BRIDGE", [
        ("stone_bridge", None, "structure", ("w", 8.0), [("flat", "deck", 0.0, 1.0, 0.27)]),
        ("stone_pier", None, "structure", ("h", 5.0), [("top", "pillar", 0.08, 0.92, {"smooth": 0.3})]),   # a column: its top holds, its shaft is picture
        ("balcony", None, "platform", ("w", 4.5), [("flat", "balcony", 0.03, 0.97, 0.40)]),
    ])
    # The dragon's perch, painted as ONE building (v0.17.26): two tall piers, their arches and the wall-walk on
    # them, broken off at both ends. It replaced two bridge sections on six stacked column pieces, which the owner
    # called building blocks. Picture, but for its walk.
    out += run_sheet("castle", "KHF-KH-VIADUCT", [
        ("dragon_viaduct", None, "structure", ("w", 16.0), [("flat", "deck", 0.03, 0.97, 0.093)])])
    out += viaduct_cuts(out[-1])
    out += run_sheet("castle", "KHC-KH-CASTLE-BRIDGE", [                 # the same pier as picture: a column that holds nothing
        None, D("stone_column", ("h", 5.0), "kh.stone_pier"), None])
    out += run_sheet("castle", "KHC-KH-CASTLE-FIRE", [
        ("dragon_spout", None, "decoration", ("h", 5.0), [("socket", "attach:spout", 0.9, 0.55)]),
        D("dragon_mask", ("h", 5.0)),
        ("lava_cauldron", None, "hazard", ("w", 4.0), [HANGS, ("hazard_rect", "fire", 0.12, 0.60, 0.88, 0.80, LAVA)]),
        ("brazier", None, "hazard", ("h", 2.2), [("hazard_rect", "fire", 0.2, 0.0, 0.8, 0.5, FIRE)]),
    ])
    out += run_sheet("castle", "KHC-KH-CASTLE-HANGINGS", [
        D("banner", ("h", 5.0), "kh.banner", hangs=True), D("banner_b", ("h", 3.5), "kh.banner", hangs=True),
        D("wall_torch", ("h", 2.6), "kh.wall_torch"), D("wall_torch_b", ("h", 1.9), "kh.wall_torch"),
        D("chain_hook", ("h", 6.0), hangs=True),
    ])
    out += run_sheet("castle", "KHC-KH-CASTLE-WINDOWS", [
        D(f"window_{c}", ("h", hm), "kh.window") for c, hm in zip("abcde", (3.0, 2.0, 2.4, 2.0, 2.4))])
    return out


# ── the Hollow Yard's own: what its three walls stand on, and the tree's foot ──────────
ROOT_BED_WIDE_M = 7.0      # a little wider than the tree's own roots (5.8 m): its top carries them, its tips lie before the piers' feet
ROOT_BED_FOOT_M = (2.0, 1.0)   # what of it is a body: as wide as the tree's trunk and a metre high, under the trunk


def root_bed() -> "V.Obj":
    """The haunted tree's foot in the Hollow Yard (the owner, 2026-12-13: "中间的树没有在地上"): a bed of its own
    roots, a metre high where the trunk stands, their tips on the paving. The tree stood on a mound of two
    ground cells, narrower than its painted roots, which hung in the air either side of it.

    A map lays the bed on the floor and the tree on the bed (`attach:top`). It is picture but for the two
    metres under the trunk: a body as wide as the trunk, so nobody passes under the tree and the trunk tops
    out 9 m over the floor (too tall to hop), and no wider, so nobody stands beside the trunk a metre up.
    The body is an OBJECT's, not ground cells: a liquid's terrain is the ground cells alone (Liquids.gdd
    §4.2), so lava runs round the tree's foot and is not dammed by it (the mound of cells was a dam a spill
    had to climb, and at the floor's cap it stood out of the pool as a dry block)."""
    sid = "KHI-KH-ROOTS"
    rgba = V.sheet(sid)
    piece = max(V.pieces(rgba, min_px=2500), key=lambda t: int(t[0].sum()))
    img, k = V.fit_spec(V.cut(rgba, *piece), ("w", ROOT_BED_WIDE_M))
    o = V.Obj("yard", "tree_root_bed", f"{REALM}.tree_root_bed", V.clean(img), provenance(sid, piece[1], k, 0),
              category="structure")
    h, w = o.img.shape[:2]
    o.pivot = (w / 2.0, float(h))
    half, tall = ROOT_BED_FOOT_M[0] / 2 * V.PPM, ROOT_BED_FOOT_M[1] * V.PPM
    cx = w / 2.0
    # `wall`: of a kind's solids only a wall blocks (objectkit.walls_only); `trunk`: it is the tree's body
    o.poly("solid", [(cx - half, h - tall), (cx + half, h - tall), (cx + half, h), (cx - half, h)], ["wall", "trunk"],
           heightM=ROOT_BED_FOOT_M[1])
    o.sockets["attach:top"] = V.rel([(cx, h - tall)], o.pivot)[0]
    o.notes.append(f"the haunted tree's foot: picture {o.m(w)} m wide and {o.m(h)} m tall, a body {ROOT_BED_FOOT_M[0]:g} m "
                   f"wide and {ROOT_BED_FOOT_M[1]:g} m high under the trunk (an object's: a liquid runs round it); "
                   "the tree stands on `attach:top`")
    return o


def yard() -> list:
    """What the Hollow Yard's walls stand on (2026-12-14, `khi_yard_prompts.json`): the dragon's dais, as long
    as the whole viaduct's feet are wide, the two halves of the side walls' base, and the tree's foot."""
    return [dais()] + side_bases() + [root_bed()]


# ── the wood: trees without eyes, graves, lights, fallen wood ──────────────────────────
def wood() -> list:
    out = []
    out += run_sheet("wood", "KHC-KH-WOOD-TREES", [P(f"wood_tree_{c}", ("h", hm), "kh.wood_tree") for c, hm in zip("abc", (12.0, 8.5, 11.0))])
    out += run_sheet("wood", "KHC-KH-WOOD-TREES-B", [
        P(f"wood_tree_{c}", ("h", hm), "kh.wood_tree") for c, hm in zip("defghi", (6.4, 5.4, 6.4, 5.8, 5.6, 5.8))])
    out += run_sheet("wood", "KHC-KH-WILD-PIECES", [
        P("crooked_tree", ("h", 9.0)), P("moss_tree", ("h", 9.0)),
        ("stump", "kh.stump", "prop", ("w", 2.6), [("top", "trunk", 0.28, 0.72, {"smooth": 0.3})]),
        D("lantern_pole", ("h", 3.4), "kh.lantern"), D("mushrooms", ("w", 1.8), "kh.mushrooms"), D("gravestone", ("h", 1.9), "kh.gravestone"),
        ("lily_pads", "kh.lily_pads", "platform", ("w", 3.2), [("top", "step", 0.05, 0.95, dict(GIVES_WAY(0.8, 3.0), smooth=0.3))]),
    ])
    out += run_sheet("wood", "KHC-KH-STUMPS", [
        D("stump_b", ("h", 2.8), "kh.stump"), D("stump_c", ("w", 2.2), "kh.stump"),
        ("fallen_log", None, "prop", ("w", 3.6), [("top", "trunk", 0.1, 0.9, {"smooth": 0.4})]),
        ("root_arch_b", "kh.root_arch", "platform", ("w", 3.6), [("top", "arch", 0.2, 0.8, {"smooth": 0.4})]),
    ])
    out += run_sheet("wood", "KHC-KH-GRAVES", [
        D(f"gravestone_{c}", ("h", hm), "kh.gravestone") for c, hm in zip("bcdef", (1.9, 2.4, 1.2, 1.7, 2.1))])
    out += run_sheet("wood", "KHC-KH-GRAVES-B", [
        D(f"gravestone_{c}", ("h", hm), "kh.gravestone") for c, hm in zip("ghijkl", (2.0, 1.4, 2.2, 2.0, 1.7, 1.9))])
    out += run_sheet("wood", "KHC-KH-LANTERNS", [
        D(f"lantern_{c}", ("h", hm), "kh.lantern") for c, hm in zip("bcde", (4.4, 3.4, 2.7, 1.8))])
    return out


# ── the mire: its trees, stones to step on, reeds, the plants that help or fail you ────
def mire() -> list:
    out = []
    out += run_sheet("mire", "KHC-KH-MIRE-TREES", [P(f"mire_tree_{c}", ("h", hm), "kh.mire_tree") for c, hm in zip("abc", (12.0, 10.0, 6.0))])
    out += run_sheet("mire", "KHC-KH-MIRE-TREES-B", [
        P(f"mire_tree_{c}", ("h", hm), "kh.mire_tree") for c, hm in zip("defghi", (6.0, 3.6, 6.0, 5.6, 6.0, 5.5))])
    STONE = lambda name, fit, x0, x1: (name, "kh.mire_stone", "prop", fit, [("top", "rock", x0, x1, {"smooth": 0.3})])  # noqa: E731
    out += run_sheet("mire", "KHC-KH-MIRE-STONES", [
        STONE("mire_stone", ("w", 4.6), 0.06, 0.94), STONE("mire_stone_b", ("h", 2.6), 0.15, 0.85),
        STONE("mire_stone_c", ("w", 3.0), 0.12, 0.88), STONE("mire_stone_d", ("w", 3.6), 0.06, 0.94),
        STONE("mire_stone_e", ("h", 2.2), 0.2, 0.8), STONE("mire_stone_f", ("w", 3.4), 0.05, 0.6),
    ])
    out += run_sheet("mire", "KHC-KH-MIRE-REEDS", [
        P("reeds", ("h", 3.0), "kh.reeds"), P("reeds_b", ("h", 2.3), "kh.reeds"), P("reeds_c", ("h", 1.8), "kh.reeds"),
        STONE("mire_stone_g", ("w", 2.4), 0.08, 0.92), STONE("mire_stone_h", ("w", 2.2), 0.08, 0.92),
    ])
    out += run_sheet("mire", "KHC-KH-MIRE-PLANTS", [
        ("toadstool", None, "interactive", ("h", 2.8), [("top", "cap", 0.08, 0.92, dict(SPRING(11), smooth=0.3))]),
        D("mushrooms_b", ("h", 1.2), "kh.mushrooms"),
        ("lily_pads_b", "kh.lily_pads", "platform", ("w", 3.2), [("top", "step", 0.05, 0.95, dict(GIVES_WAY(0.8, 3.0), smooth=0.3))]),
        P("reeds_d", ("h", 2.8), "kh.reeds"),
        D("hanging_moss", ("h", 2.6), hangs=True),
    ])
    return out


# ── the lava machines (the trap round, 2026-12-11; `khg_traps_prompts.json`, KingdomOfHorror.gdd §5.8) ─────
# The owner: "lava machines that will turn the floor into lava pool, so you have to be careful of what to touch
# and what to avoid". Each machine is painted in two pieces on one sheet (its body and the part that moves) and
# cut at ONE scale, the part pinned hub on bearing as the dragon's tail is. How a machine runs (what sets it off,
# its warning, its pour) is its numeric file's (`Data/Balance/Obstacles/<numbers>.json`, behaviour `lavaTrap`);
# here are only the measures of its art: which part moves, how far, where it pours from, where a blow lands.
TRAP_SHEETS = ("KHG-KH-CAULDRON-PARTS", "KHG-KH-FURNACE-PARTS", "KHG-KH-WHEEL-PARTS", "KHG-KH-GARGOYLE-PARTS")


def _machine(sid: str, name: str, body_i: int, part_i: int, fit_ref: str, fit, part_name: str):
    """Cut a machine's two pieces at one scale: `fit_ref` ("body" or "part") is fitted to `fit`, the other
    piece is resized by the same factor. Returns (Obj with the body, the part's picture, the scale)."""
    rgba = V.sheet(sid)
    pcs = V.pieces(rgba, min_px=2500)
    if len(pcs) < 2:
        raise SystemExit(f"{sid}: {len(pcs)} pieces, wanted a body and its part")
    body_piece, part_piece = pcs[body_i], pcs[part_i]
    ref_piece, other_piece = (body_piece, part_piece) if fit_ref == "body" else (part_piece, body_piece)
    ref, k = V.fit_spec(V.cut(rgba, *ref_piece), fit)
    crop = V.cut(rgba, *other_piece)
    other = V.clean(V.A.resize(crop, crop.shape[1] * k, crop.shape[0] * k))
    body, part = (V.clean(ref), other) if fit_ref == "body" else (other, V.clean(ref))
    o = V.Obj("traps", name, f"{REALM}.{name}", body, provenance(sid, body_piece[1], k, body_i), category="structure")
    o.part_prov = provenance(sid, part_piece[1], k, part_i)
    o.part_name = part_name
    return o, part, k


def _pin(o, part, pivot_f, at_px) -> tuple:
    """Pin the part: its own point `pivot_f` (fractions of the part) onto `at_px` (px in the body's picture)."""
    ph, pw = part.shape[:2]
    pivot = (round(pivot_f[0] * pw, 1), round(pivot_f[1] * ph, 1))
    o.parts.append({"name": o.part_name, "sprite": f"{o.name}_{o.part_name}.png", "img": part,
                    "pivotPx": [pivot[0], pivot[1]], "at": V.rel([at_px], o.pivot)[0], "provenance": o.part_prov})
    return pivot


def _turned(at_px, part, pivot_px, point_f, deg):
    """Where a point of the part (fractions) lies in the body's picture once the part is turned by `deg`
    (Godot's sense: clockwise on screen)."""
    ph, pw = part.shape[:2]
    vx, vy = point_f[0] * pw - pivot_px[0], point_f[1] * ph - pivot_px[1]
    c, s = math.cos(math.radians(deg)), math.sin(math.radians(deg))
    return (at_px[0] + vx * c - vy * s, at_px[1] + vx * s + vy * c)


def _behaviour(o, centre_px, radius_m, params: dict, tags=("hub",)):
    """The machine's trigger (a circle where a blow lands or a body touches) carrying the behaviour's measures."""
    r = radius_m * V.PPM
    o.ellipse("trigger", (centre_px[0], centre_px[1], r, r), list(tags), behaviour=dict(params, hitRadiusM=radius_m))


def traps() -> list:
    out = []

    # The Witch's Cauldron (L1): a black-iron pot pinned by the hub on its side to the bearing on a squat post,
    # a fire pit at the post's foot. Struck, it tips (clockwise) and pours from its lip on the right.
    o, pot, k = _machine("KHG-KH-CAULDRON-PARTS", "witch_cauldron", 0, 1, "part", ("w", 7.0), "pot")
    h, w = o.img.shape[:2]
    bearing = (0.672 * w, 0.205 * h)
    pivot = _pin(o, pot, (0.231, 0.521), bearing)
    POUR = 50.0
    o.sockets["attach:spout"] = V.rel([_turned(bearing, pot, pivot, (0.99, 0.282), POUR)], o.pivot)[0]
    belly = _turned(bearing, pot, pivot, (0.45, 0.55), 0.0)
    _behaviour(o, belly, 2.6, {"type": "lavaTrap", "numbers": "WitchCauldron", "part": "pot", "restDeg": 0.0,
                               "pourDeg": POUR, "warnShakeDeg": 5.0, "spinDps": 0.0, "spinPourDps": 0.0, "turnSec": 0.7,
                               "spout": "attach:spout"})
    apply(o, ("hazard_rect", "fire", 0.30, 0.82, 0.86, 0.98, FIRE))
    o.notes.append(f"a mechanism (lavaTrap, WitchCauldron): the part `pot` ({o.m(pot.shape[1])} m wide) is pinned to the "
                   f"post's bearing {o.height_of(bearing[1])} m up and tips {POUR:g} degrees to pour from its lip; "
                   "a blow on its belly sets it off; the coals at the post's foot burn")
    out.append(o)

    # The Pumpkin Furnace (S1): a hollow dead tree grown round a carved pumpkin furnace; its iron jaw hangs
    # from a hinge at the mouth's top left and swings up to open it; the lava runs out of the mouth and down
    # the chute painted on the trunk, to the LEFT. Its limbs are stood on.
    o, jaw, k = _machine("KHG-KH-FURNACE-PARTS", "pumpkin_furnace", 0, 1, "body", ("h", 13.0), "jaw")
    h, w = o.img.shape[:2]
    hinge = (0.405 * w, 0.512 * h)
    pivot = _pin(o, jaw, (0.065, 0.168), hinge)
    o.sockets["attach:spout"] = V.rel([(0.415 * w, 0.705 * h)], o.pivot)[0]
    _behaviour(o, (0.50 * w, 0.62 * h), 1.4, {"type": "lavaTrap", "numbers": "PumpkinFurnace", "part": "jaw",
                                               "restDeg": 0.0, "pourDeg": -72.0, "warnShakeDeg": 3.0, "spinDps": 0.0,
                                               "spinPourDps": 0.0, "turnSec": 0.45, "spout": "attach:spout"})
    apply(o, ("flat", "ledge", 0.10, 0.33, 0.336))
    apply(o, ("flat", "ledge", 0.70, 0.93, 0.348))
    o.notes.append("a mechanism (lavaTrap, PumpkinFurnace): the part `jaw` swings up about its hinge to open the "
                   "mouth; the trip roots (kh.trip_root*) and a touch of its mouth wake it; its two limbs are ledges")
    out.append(o)

    # The Lava Wheel (X1): a wheel of buckets turning in an arched wall; on its clock it turns fast and its
    # buckets spill on the right.
    o, wheel, k = _machine("KHG-KH-WHEEL-PARTS", "lava_wheel", 0, 1, "body", ("h", 10.0), "wheel")
    WHEEL_SHARE = 0.75                       # painted a quarter too big for its arch: it turns inside it
    wheel = V.clean(V.A.resize(wheel, wheel.shape[1] * WHEEL_SHARE, wheel.shape[0] * WHEEL_SHARE))
    h, w = o.img.shape[:2]
    bearing = (0.523 * w, 0.593 * h)
    pivot = _pin(o, wheel, (0.50, 0.49), bearing)
    wr = 0.5 * wheel.shape[1]
    o.sockets["attach:spout"] = V.rel([(bearing[0] + 0.86 * wr, bearing[1] + 0.25 * wr)], o.pivot)[0]
    _behaviour(o, bearing, 1.2, {"type": "lavaTrap", "numbers": "LavaWheel", "part": "wheel", "restDeg": 0.0,
                                 "pourDeg": 0.0, "warnShakeDeg": 0.0, "spinDps": 14.0, "spinPourDps": 70.0,
                                 "turnSec": 0.5, "spout": "attach:spout"})
    o.notes.append(f"a mechanism (lavaTrap, LavaWheel): the part `wheel` ({o.m(wheel.shape[1])} m across) turns about "
                   f"the bearing {o.height_of(bearing[1])} m up, slowly at rest, fast while it spills on its right; "
                   "picture, it holds nobody")
    out.append(o)

    # The Lava Gargoyle (B1): a horned head on a bracket from a wall; its lower jaw drops open and it pours.
    o, gjaw, k = _machine("KHG-KH-GARGOYLE-PARTS", "lava_gargoyle", 0, 1, "body", ("h", 5.5), "jaw")
    h, w = o.img.shape[:2]
    knob = (0.49 * w, 0.56 * h)
    pivot = _pin(o, gjaw, (0.077, 0.19), knob)
    o.sockets["attach:spout"] = V.rel([(0.80 * w, 0.50 * h)], o.pivot)[0]
    _behaviour(o, (0.62 * w, 0.42 * h), 1.5, {"type": "lavaTrap", "numbers": "LavaGargoyle", "part": "jaw",
                                               "restDeg": -10.0, "pourDeg": 22.0, "warnShakeDeg": 3.0, "spinDps": 0.0,
                                               "spinPourDps": 0.0, "turnSec": 0.35, "spout": "attach:spout"})
    o.notes.append("a mechanism (lavaTrap, LavaGargoyle): the part `jaw` drops open on its clock and it pours from "
                   "its mouth; a blow on its head silences it a while; picture, it holds nobody")
    out.append(o)

    # The trip roots (S1): stepping on one wakes the Pumpkin Furnace (behaviour trapPlate; the map names the
    # machine in the placed root's prop `machine`). The glowing knot is the trigger: jump it, or step on the dull bark.
    roots = run_sheet("traps", "KHG-KH-TRIP-ROOTS", [
        (f"trip_root{s}", "kh.trip_root", "hazard", ("w", 4.2), []) for s in ("", "_b", "_c")])
    for r in roots:
        rh, rw = r.img.shape[:2]
        r.poly("trigger", [(0.32 * rw, -0.4 * V.PPM), (0.68 * rw, -0.4 * V.PPM), (0.68 * rw, rh), (0.32 * rw, rh)],
               [], behaviour={"type": "trapPlate", "sinkM": 0.06})
        r.notes.append("a trip root (trapPlate): a fighter stepping on its glowing knot wakes the machine the map names "
                       "in the prop `machine`")
    out += roots
    return out


KITS = {"subjects": subjects, "roads": roads, "castle": castle, "yard": yard, "wood": wood, "mire": mire, "traps": traps}
AREAS = [("subjects", "Main subjects", ["L1", "S1", "H1", "X1", "B1"]), ("roads", "Roads and traps", []),
         ("castle", "Castle", ["H1", "X1", "B1"]), ("yard", "The Hollow Yard", ["H1"]),
         ("wood", "Wood", ["S1", "X1"]), ("mire", "Mire", ["L1", "X1"]),
         ("traps", "Lava machines", ["L1", "S1", "X1", "B1"])]
SHEET_SCALE = {"subjects": 0.2, "roads": 0.375, "castle": 0.3, "yard": 0.3, "wood": 0.3, "mire": 0.3, "traps": 0.25}


def write_kinds(objs: list) -> None:
    for o in objs:
        o.write()
        sidecar = OUT / f"{o.name}.art.json"
        kind = objectkit.kind_from_art(sidecar, realm=REALM, realm_dir=REALM_DIR)
        if getattr(o, "tags", None):                                   # the kind's own tags (a background)
            prov = kind.pop("provenance")
            kind["tags"] = list(o.tags)
            kind["provenance"] = prov
        objectkit.write_kind(str(sidecar).replace(".art.json", ".object.json"), kind)


def write_catalogue(made: dict) -> None:
    """The library: this script's areas, with the obstacles' area kept as it stands."""
    path = OUT / f"{REALM}.catalogue.json"
    old = json.loads(path.read_text(encoding="utf-8")) if path.exists() else {"realm": REALM, "name": "Kingdom of Horror", "areas": []}
    kept = [a for a in old.get("areas", []) if a["id"] not in KITS]
    areas, families = [], {}
    for kit, name, maps in AREAS:
        objs = made.get(kit)
        if objs is None:                                              # not cut this run: keep what the file has
            areas += [a for a in old.get("areas", []) if a["id"] == kit]
            continue
        entries = []
        for o in objs:
            fam = o.kind if o.kind != f"{REALM}.{o.name}" else None
            entry = fam or f"{REALM}.{o.name}"
            if fam:
                families.setdefault(fam, []).append(f"{REALM}.{o.name}")
            if entry not in entries:
                entries.append(entry)
        areas.append({"id": kit, "name": name, **({"maps": maps} if maps else {}), "kinds": entries})
    fams = {f["id"]: f for f in old.get("families", [])}
    for fid, variants in families.items():
        fams[fid] = {"id": fid, "name": fid.split(".", 1)[1].replace("_", " ").title(), "variants": variants}
    data = {"realm": REALM, "name": old.get("name", "Kingdom of Horror"), "areas": areas + kept}
    if fams:
        data["families"] = list(fams.values())
    path.write_text(json.dumps(data, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")


def main() -> None:
    args = sys.argv[1:]
    sheet_dir = None
    if "--sheet" in args:
        i = args.index("--sheet")
        sheet_dir = Path(args[i + 1])
        args = args[:i] + args[i + 2:]
    kits = args or list(KITS)
    made = {}
    for kit in kits:
        objs = KITS[kit]()
        write_kinds(objs)
        made[kit] = objs
        print(f"{kit}: {len(objs)} objects")
        for o in objs:
            hh, ww = o.img.shape[:2]
            roles = ",".join(sorted({c['role'] for c in o.colliders})) or "picture"
            print(f"   {REALM}.{o.name:<18} {ww / V.PPM:5.1f} x {hh / V.PPM:5.1f} m  {o.category:<11} {roles}"
                  + ("  moves" if o.motion else ""))
        if sheet_dir:
            sheet_dir.mkdir(parents=True, exist_ok=True)
            V.contact(objs, sheet_dir / f"kh_{kit}_objects.jpg", kit, scale=SHEET_SCALE[kit])
    write_catalogue(made)


if __name__ == "__main__":
    main()
