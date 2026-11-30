#!/usr/bin/env python3
"""Showcase maps of the Vanilla Kingdom's object kinds: every rigged kind of one kit stood side by
side on a floor, so the art can be seen and played in the engine at its real size.

    python3 Tools/map_objects/build_vk_showcase.py [kit ...]

Writes `Maps/Dev/vk_kit_<kit>.json` (dev maps: the content check builds and probes them, runs
never deal them). Open one in the editor's Playtest, or picture it with `MapObjectShots`
(40-QA.md). Kits group the kinds by name, as `Docs/Art/Realms/VanillaKingdom/objects_at_scale.jpg`
does. Kinds with moving parts move (the windmill's sails turn).
"""

from __future__ import annotations

import json
import sys
from pathlib import Path

from PIL import Image

REPO = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(REPO / "Tools" / "realm_maps"))
from mapkit import ObjectMap  # noqa: E402

KINDS_DIR = REPO / "Assets" / "Objects" / "VanillaKingdom"
OUT_DIR = REPO / "Maps" / "Dev"
PX = 64.0
GAP = 1.5            # metres between neighbours
CANVAS = "#F4A89F"

KITS = [
    ("shore", "ground.vk_sand", ["sun_lounger", "beach_umbrella", "lifeguard_tower", "palm", "campfire",
                                 "log_bench", "sandcastle", "cloud", "rocks", "breakwater", "beach_grass"]),
    ("harbour", "ground.vkt_quay", ["house_harbour", "market_stall", "crate", "bollard", "barrels", "crane",
                                    "boat", "lighthouse"]),
    ("lower_town", "ground.vkt_quay", ["cottage", "house_2storey_b", "house_2storey_pitched", "house_2storey",
                                       "washing_line", "upturned_boat", "net_frame", "crab_pot", "awning_stall",
                                       "fountain"]),
    ("orchard", "ground.grass", ["pomegranate", "farmhouse", "stone_wall", "hay_cart", "well"]),
    ("hill_city", "ground.vkc_walk", ["windmill", "umbrella_pine", "cypress", "miller_hut", "grain_sacks",
                                      "bell_tower", "house_3storey", "colonnade", "pergola", "orange_pot",
                                      "bridge_canal", "stair"]),
    ("garden", "ground.grass", ["gazebo", "hedge", "topiary", "rose_arch", "garden_fountain", "balustrade"]),
]


def kit_of(name):
    for kit, _, prefixes in KITS:
        if any(name.startswith(p) for p in prefixes):
            return kit
    return None


def sprite_size(res_path):
    return Image.open(REPO / res_path.replace("res://", "")).size


def extents(kind):
    """(left, right, top) in metres from the kind's pivot: its art and every part's art."""
    w, h = sprite_size(kind["art"]["sprite"])
    px, py = kind["art"]["pivot"]
    left, right, top = px / PX, (w - px) / PX, py / PX
    for part in kind.get("parts") or []:
        if "art" not in part:
            continue
        pw, ph = sprite_size(part["art"]["sprite"])
        ppx, ppy = part["art"]["pivot"]
        ax, ay = part["at"]
        left = max(left, (ppx - ax) / PX)
        right = max(right, (ax + pw - ppx) / PX)
        top = max(top, (ppy - ay) / PX)
    return left, right, top


def kinds_by_kit():
    out = {}
    for path in sorted(KINDS_DIR.glob("*.object.json")):
        name = path.name[: -len(".object.json")]
        if name.startswith("castle_"):
            continue                      # rigged and shown in v0.14.2 (the objects demo)
        kit = kit_of(name)
        if kit:
            out.setdefault(kit, []).append(json.loads(path.read_text()))
    return out


def build(kit, ground, kinds):
    spans = [(k, extents(k)) for k in kinds]
    width = 6 + sum(l + r + GAP for _, (l, r, _) in spans) + 6
    height = max(t for _, (_, _, t) in spans) + 8
    w, h = int(width + 0.999), int(height + 0.999)
    m = ObjectMap(f"vk_kit_{kit}", f"VK kit · {kit.replace('_', ' ')}", "VK", w, h, bottom=-2,
                  canvas=CANVAS, terrain="*", goals=("claim",))
    m.field()
    m.fill_under(ground, [[0, 0], [w, 0]])
    x = 6.0
    for kind, (left, right, _) in spans:
        m.place(kind["id"], round(x + left, 3), 0)
        x += left + right + GAP
    m.marker("spawn", 2.5, 0)
    m.marker("respawn", 4, 0)
    m.marker("nest", w - 2, 0, foe="crab")
    m.marker("goal", 3, 0, **{"for": "claim"})
    m.finish()
    return m


def main(argv):
    wanted = set(argv)
    grounds = {kit: ground for kit, ground, _ in KITS}
    for kit, kinds in kinds_by_kit().items():
        if wanted and kit not in wanted:
            continue
        m = build(kit, grounds[kit], kinds)
        path = OUT_DIR / f"vk_kit_{kit}.json"
        doc = m.write(path)
        print(f"wrote {path.relative_to(REPO)}: {len(kinds)} kinds, {doc['Layers'][0]['GridW']} x "
              f"{doc['Layers'][0]['GridH']} m")


if __name__ == "__main__":
    main(sys.argv[1:])
