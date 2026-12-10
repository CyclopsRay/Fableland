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

kits: subjects, roads, castle, wood, mire. `--sheet DIR` writes `kh_<kit>_objects.jpg` there: every
object of the kit at one scale beside a 2 m fighter with its colliders drawn (green one-way, blue
solid, red hazard).
"""
from __future__ import annotations

import json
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
DRAGON = {"type": "lavaDragon",
          "axisDeg": -74.0, "tailLengthM": 5.0, "tailRadiusM": 1.1, "tailCells": 3, "hubRadiusM": 1.2,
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
        spread wider than the dais it stands on: what is left of each foot, 4 m wide, stands on the dais."""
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


def dais() -> "V.Obj":
    """The dais the dragon's viaduct stands on (the owner: "中间需要想想给个什么台子"): the house of the
    clockwork its tail winds, 4 m tall. Picture: the map lays ground cells behind it, and its level top is
    their top (sockets `attach:top_west` and `attach:top_east` are its ends)."""
    import numpy as np
    sid = "KHF-KH-DAIS"
    rgba = V.sheet(sid)
    piece = max(V.pieces(rgba, min_px=2500), key=lambda t: int(t[0].sum()))
    img, k = V.fit_spec(V.cut(rgba, *piece), ("widetop", 0.8, 4.0))
    o = V.Obj("castle", "dragon_dais", f"{REALM}.dragon_dais", V.clean(img), provenance(sid, piece[1], k, 0), category="structure")
    y = V.first_wide_row(o.img, 0.8)
    xs = np.nonzero(o.img[y + 2, :, 3] > 0.5)[0]
    o.sockets["attach:top_west"] = V.rel([(float(xs.min()), float(y))], o.pivot)[0]
    o.sockets["attach:top_east"] = V.rel([(float(xs.max() + 1), float(y))], o.pivot)[0]
    o.notes.append(f"picture: the map lays ground cells behind it; its level top is {o.height_of(y)} m up and "
                   f"{round((xs.max() + 1 - xs.min()) / V.PPM, 2)} m long")
    o.tags = BACKGROUND
    return o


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
    out.append(dais())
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


KITS = {"subjects": subjects, "roads": roads, "castle": castle, "wood": wood, "mire": mire}
AREAS = [("subjects", "Main subjects", ["L1", "S1", "H1", "X1", "B1"]), ("roads", "Roads and traps", []),
         ("castle", "Castle", ["H1", "X1", "B1"]), ("wood", "Wood", ["S1", "X1"]), ("mire", "Mire", ["L1", "X1"])]
SHEET_SCALE = {"subjects": 0.2, "roads": 0.375, "castle": 0.3, "wood": 0.3, "mire": 0.3}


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
