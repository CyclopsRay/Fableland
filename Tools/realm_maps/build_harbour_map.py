#!/usr/bin/env python3
"""The Vanilla Kingdom's harbour town as a fight map: the layered method in the game.

The approved concept VKC-VK-TOWN-A was generated one run per standard layer and cut into a
layer set and a kit (`Tools/realm_art/vk_town.py --export`, `Docs/Art/RealmRepaintPipeline.md`
§10). This lays it the way the concept stands it:

    far        the set's Sky, Far, Middle 1 and Middle 2 layers (`backdrops.lay`): the sea moves,
               every reflection ripples (`WaterFx`)
    near       the kit behind the fight, at the battlefield's parallax: the quay's far band, the
               buildings, what stands on the quay (overlapping pieces on further layers)
    field      the quay: one row of its stone wall to wall, a wall at each end (sealed: there is
               no kill plane), the markers
    front      the quay's cap and face, the near water's mirror, the foam along the waterline,
               then the set's Foreground

The start screen is the concept's frame: the frame's left edge is 2 m from the west wall
(`FRAME_X0_M`) and the walking line is 6 m above the map's bottom, as it is on the concept.

    /opt/homebrew/bin/python3 Tools/realm_maps/build_harbour_map.py [--ascii]
"""

from __future__ import annotations

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import backdrops  # noqa: E402
from mapkit import Map, REPO  # noqa: E402

REALM, AREA = "VanillaKingdom", "Town"
W, H, FLOOR = 28, 14, 11            # plan cells (2 m): 56 m x 28 m; the walking line is row 11's top (22 m)
MPC = 2.0                           # metres per plan cell
FRAME_X0_M = 2.0                    # the concept frame's left edge, metres from the west wall
SPAWN_X = 10                        # with a nudge of -1 m: the start camera's left edge is the frame's
GROUND = "ground.vkt_quay"
CANVAS = "#F4A89F"
OUT = REPO / "Maps" / "Dev" / "harbour_town.json"    # retired from the pool in v0.14 (S2 vk_harbour_quay is the port): a dev map if rebuilt


def lay_kit(m, kit, layer_names, role, name):
    return backdrops.lay_kit(m, kit, layer_names, role, name, FLOOR, FRAME_X0_M)


def build():
    data = backdrops.load(REALM, AREA)
    m = Map("harbour_town_vk", "Vanilla Kingdom · Harbour Town", "VK", W, H, CANVAS, terrain="*")
    m.spawn(SPAWN_X, FLOOR, nudge=(-2, 0))
    backdrops.lay(m, REALM, area=AREA)                      # Sky, Far, Middle 1, Middle 2
    lay_kit(m, data["kit"], ("Near",), "farview", "Near")   # the far band, the buildings, the props

    f = m.field()
    f.fill(GROUND, 0, FLOOR, W - 1, FLOOR)                  # the quay: one row, wall to wall
    f.fill(GROUND, 0, 0, 0, FLOOR - 1)                      # and a wall at each end, to the top row
    f.fill(GROUND, W - 1, 0, W - 1, FLOOR - 1)
    up = FLOOR - 1
    for x in (4, 24):
        f.put("spawn.respawn", x, up)
    for x in (14, 18, 22):
        f.put("spawn.enemy", x, up)
    for x in (6, 12, 16, 20, 25):
        f.put("goal.level", x, up)

    lay_kit(m, data["kit"], ("Battlefield", "Front"), "closeview", "Quay")   # its cap, then its face
    lay_kit(m, data["kit"], ("Mirror",), "closeview", "Near Water")         # mirrors what is drawn so far
    lay_kit(m, data["kit"], ("Foam",), "closeview", "Foam")
    backdrops.lay(m, REALM, front=True, area=AREA)          # the Foreground
    return m.finish()


def main():
    m = build()
    m.write(OUT)
    n = sum(len(layer.tiles) for layer in m.layers)
    print(f"{OUT.relative_to(REPO)}  {m.w}x{m.h}  {len(m.layers)} layers  {n} tiles  [{m.terrain}] {','.join(m.goals)}")
    for layer in m.layers:
        print(f"  {layer.role:11s} {layer.name:22s} parallax {layer.parallax}  {len(layer.tiles)} tiles")
    if "--ascii" in sys.argv:
        print(m.ascii())


if __name__ == "__main__":
    main()
