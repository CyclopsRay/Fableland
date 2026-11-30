#!/usr/bin/env python3
"""The Vanilla Kingdom's castle sea wall as a boss arena: the approved concept VKC-VK-CASTLE-A,
separated and standardised (`Tools/realm_art/vk_castle.py --export`), laid as the concept
stands it, with live water and the realm's sea-thing variants where the camera has room.

    far        the set's Sky (sky, sun, far ranges, the sea — it moves), Far (clouds, the
               lighthouse islet, two boats) and Middle (the sea stack, the headland town, the
               rocks the arches look out on); every thing standing in the sea has a reflection
               that ripples (`WaterFx`)
    sea things the library's variants (`vk_variants`: islands, lighthouses, boats and kayaks,
               houses on stilts — the owner: "let it draw more for substitution"), on a nearer
               sea layer east of the opening frame: they come into view as the camera travels
    near       the kit behind the fight: the parapet's copies, the gatehouse and its potted tree,
               the sea tower and its annex
    field      the walk: one row of its stone wall to wall, a wall at each end; one-way platforms
               on the tops the kit paints (`backdrop.json` "ledges"): the gatehouse top and the
               annex top at 6 m, the balcony's rail at 9 m. Perches (`goal.level`): the annex top
               first, where the boss opens, then the balcony
    front      the arcade under the walk, then the near leaves

The opening screen is the concept's frame: the frame's left edge is 2 m from the west wall and
the walking line 6 m above the map's bottom, as on the concept.

    /opt/homebrew/bin/python3 Tools/realm_maps/build_castle_wall.py [--ascii]
"""

from __future__ import annotations

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import backdrops  # noqa: E402
from mapkit import Map, REPO  # noqa: E402

REALM, AREA = "VanillaKingdom", "Castle"
W, H, FLOOR = 28, 14, 11            # plan cells (2 m): 56 m x 28 m; the walking line is row 11's top (22 m)
MPC = 2.0
FRAME_X0_M = 2.0                    # the concept frame's left edge, metres from the west wall
SPAWN_X = 10                        # with a nudge of -1 m: the start camera's left edge is the frame's
GROUND = "ground.vkc_walk"
CANVAS = "#F4A89F"
OUT = REPO / "Maps" / "Dev" / "castle_sea_wall.json"    # retired from the pool in v0.14 (B1 vk_castle_sea_wall reuses its art): a dev map if rebuilt

# the variants on the near sea layer: (tile, middle x on the start screen, m) — east of the frame
# (36 m), where the camera's 20 m of travel brings 12 m in at parallax 0.6
SEA_THINGS_PX = 0.6
SEA_THINGS_WATERLINE_M = 12.0       # from the start screen's top: in the parapet's crenels
SEA_THINGS = (("deco.vkv_boat_1", 37.5), ("deco.vkv_waterhouse_1", 42.5), ("deco.vkv_boat_5", 47.5))


def ledge(f, ledges, tile):
    """Put a ledge's platform where the export measured it; returns (col, row, sub_x, sub_y)."""
    lg = ledges[tile]
    col, sub_x = backdrops._quarter((lg["leftMeters"] + FRAME_X0_M) / MPC)
    row, sub_y = backdrops._quarter(FLOOR - lg["upMeters"] / MPC)
    f.put(tile, col, row, nudge=(sub_x, sub_y))
    return col, row, sub_x, sub_y


def build():
    data = backdrops.load(REALM, AREA)
    m = Map("castle_sea_wall_vk", "Vanilla Kingdom · Castle Sea Wall", "VK", W, H, CANVAS,
            goals=("boss",), hardship=(4,))
    m.spawn(SPAWN_X, FLOOR, nudge=(-2, 0))
    backdrops.lay(m, REALM, area=AREA)                      # Sky, Far, Middle
    sea = backdrops.sea_layer(m, REALM, "Sea Things", SEA_THINGS_PX, area=AREA)
    for tile, x_m in SEA_THINGS:
        backdrops.stand(sea, tile, x_m, SEA_THINGS_WATERLINE_M, REALM, area=AREA)
    # the parapet's 20 m module ends its third copy 4 m past the east edge: the Near layers reach that far
    backdrops.lay_kit(m, data["kit"], ("Near",), "farview", "Near", FLOOR, FRAME_X0_M, spill_m=8.0)

    f = m.field()
    f.fill(GROUND, 0, FLOOR, W - 1, FLOOR)                  # the walk: one row, wall to wall
    f.fill(GROUND, 0, 0, 0, FLOOR - 1)                      # and a wall at each end, to the top row
    f.fill(GROUND, W - 1, 0, W - 1, FLOOR - 1)
    ledges = data["ledges"]
    gate = ledge(f, ledges, "platform.vkc_gate_top")
    annex = ledge(f, ledges, "platform.vkc_annex_top")
    balcony = ledge(f, ledges, "platform.vkc_balcony")
    # perches, the annex top first: the boss opens there, by the tower, and leaves for the balcony
    f.put("goal.level", annex[0], annex[1] - 1, nudge=(annex[2], annex[3]))
    f.put("goal.level", balcony[0] + 1, balcony[1] - 1, nudge=(balcony[2], balcony[3]))
    up = FLOOR - 1
    for x in (4, 7):
        f.put("spawn.respawn", x, up)
    for x in (14, 22):
        f.put("spawn.enemy", x, up)
    f.put("spawn.enemy", gate[0] + 1, gate[1] - 1, nudge=(gate[2], gate[3]))    # a helper's nest on the gatehouse

    backdrops.lay_kit(m, data["kit"], ("Front",), "closeview", "Arcade", FLOOR, FRAME_X0_M)
    backdrops.lay(m, REALM, front=True, area=AREA)          # the near leaves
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
