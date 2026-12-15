"""Build only the development layouts in Docs/WulinMaps/blueprints.json, in metres."""

import json
from pathlib import Path

from build_vk_greyboxes import lay_ground
from build_vk_maps import WATER, near_water
from mapkit import MapError, ObjectMap

ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT / "Docs" / "WulinMaps" / "blueprints.json"


def build(plan):
    m = ObjectMap(plan["id"] + "_study", plan["name"], "BM", *plan["size"],
                  bottom=plan["bottom"], canvas="#F0F5F2", terrain=plan["band"],
                  crab=plan["foes"]["crab"], seagull=plan["foes"]["gull"],
                  stamp="2026-12-15T00:00:00.0000000Z")
    m.field()
    for item in plan["items"]:
        role = item["t"]
        if role == "ground":
            lay_ground(m, item["kind"], item["pts"])
        elif role in ("spawn", "respawn", "nest", "goal"):
            m.marker(role, *item["at"], **{k: item[k] for k in ("for", "foe") if k in item})
        elif role == "water":
            left, _, right, surface = item["rect"]
            m.grey("water", rect=item["rect"], tags=["water", "canal"], props=WATER)
            near_water(m, left, right, surface)
        elif role in ("deco", "oneway", "soft"):
            shape = {k: item[k] for k in ("rect", "pts", "line", "ellipse", "tags") if k in item}
            if role == "soft":
                # An explicit medium borrows the plant's speed. Otherwise InstanceGeometry
                # inherits core.grey_soft's inline stagnation, which overrides tile tuning.
                shape.update(tuning=item["tuning"], soft={"Medium": True})
            m.grey(role, **shape)
        else:
            raise MapError(f"{m.id}: unknown blueprint item {role}")
    return m.finish()


if __name__ == "__main__":
    for plan in json.loads(SOURCE.read_text(encoding="utf-8"))["maps"]:
        study = build(plan)
        path = ROOT / "Maps" / "Dev" / f"{study.id}.json"
        study.write(path)
        print(path.relative_to(ROOT))
