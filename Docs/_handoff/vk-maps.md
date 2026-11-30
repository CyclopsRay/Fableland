# Hand-off — `vk-maps` (the Vanilla Kingdom's ten designed maps, with their art)

Branch `claude/vk-maps-5e5338`, cut from the integrator at `f2b9a44` and fast-forwarded to v0.14.5
(`798b952`) before anything moving was built. Commits are unversioned, one map per commit; the
integrator applies the version trio, `KNOWLEDGE.md`, `Migration.md`, `HANDOFF.md` from this file.
The task (owner, 2026-11-30): "let's put our map design into the game … Make sure all the maps from
Vanilla kingdom is no longer my previous handcraft maps."

## How it is built

`python3 Tools/realm_maps/build_vk_maps.py [S1 H1 … | vk_sunset_beach …]` writes `Maps/vk_<name>.json`
(use `/opt/homebrew/bin/python3`: numpy). One function per map, read top to bottom as the design:
terrain on the 1 m grid (`ground`), the art objects in draw order, motion and behaviours, markers,
events. Every goal, nest and perch stands on what the art holds — a kind's socket (`at_socket`) or a
collider's measured top (`span`) — never on a number typed beside it. Open questions Q1–Q5 of
`VanillaKingdomMaps.gdd` §7 are taken as proposed (columns are screens; tsunami after 25 s of calm;
2/3/3/2; fruit hurts foes only; the castle maps are built for BOSS PumpKing's perch rule).

Two things the builder does that the earlier builders did not:
- **Backdrop pieces are objects** on their parallax layers (`lay_backdrop`), placed where
  `backdrops.lay` would put their tiles. A tile cannot start left of its layer's west edge, so a
  plate composed around a spawn less than ~19.5 m from the west edge was pushed east and the screen's
  west part showed the bare canvas; an object needs only its pivot inside the layer. `WaterFx` comes
  along (an adapter is drawn as its tile).
- **Hidden helpers:** a greybox shape with `Props {"draw": "none"}` collides but is not drawn in play
  (`MapObjectArt.IsHiddenHelper`; the editor still draws it; `render_map_preview.py` skips it unless
  `--colliders`). For water under a painted sea, a seabed, an exact slope under painted ground.

Pictures: `MapObjectShots` (40-QA.md) — overview plain and with colliders, the start screen and the
key reaches — gathered per map in `Docs/VanillaKingdomMaps/maps/<id>.jpg` and sent to the owner.

## Maps

| # | Map | Band | State |
|---|---|---|---|
| S1 | Sunset Beach `vk_sunset_beach` | sea-level | **landed** |
| H1 | Windmill Hill `vk_windmill_hill` | high-ground | building |
| L1 | Fishermen's Row | low-ground | — |
| B1 | Castle Sea Wall | boss | — |
| S2, L2, L3, H2, H3, B2 | | | — |

### S1 · Sunset Beach (72 × 30 m, sea-level, crab 60 / gull 40)
Beach backdrop set; `ground.vk_sand` to the waterline (x 63), the sea's shelf stepping down a metre at
a time under a hidden water volume (surface −0.8 m), foam strips, the harbour's mirror water on a
front layer ("Near water"), the breakwater on the seabed. Dune rocks, sandcastles A and B (big),
three loungers (crab-safe seats 1.41 m), two umbrellas (canopies 3.2 m), the campfire between two log
benches, three leaning palms (crowns 6–10 m), the lifeguard tower (deck 6.0, roof 10.6 — above the
wave's 9 m line), five clouds drifting ±2 m over 10 s, each out of step, holding a body 1.5 s.
Tsunami on 25 s of calm or 5 s at the waterline, from the east, safe above 9 m, 20 s cooldown.
Claim: tower roof, lounger 1, palm A's crown top, sandcastle B's top, above cloud 3 · Protect: the
tower deck · Destroy: both sandcastles, under umbrella 2. Spawn moved nothing: (11, 0) as designed.

## Checks (scratch HOME, after each map)

| After | build | content | run | boss | testing | editor |
|---|---|---|---|---|---|---|
| v0.14.5 baseline (`f2b9a44` before the fast-forward) | 0 warn | 2932 | — | — | — | — |
| S1 | 0 warn | 3267 | 2140 | 298 | 90 | 87 |

## Caveats (for KNOWLEDGE.md: symptom → rule → why)

- **A backdrop laid as tiles is pushed east when the spawn is near the west edge.** Symptom: S1's
  sky and sea filled only the east two-thirds of the screen; the west showed the canvas colour.
  Rule: lay backdrop pieces as objects (`build_vk_maps.lay_backdrop`), or keep the spawn at least
  half a screen plus the plate's margin (~19.5 m) from the west edge. Why: a plate is authored where
  it lands on the start screen, which for a spawn near the edge is left of the layer's origin;
  `backdrops.lay` clamps a negative column to 0, and at parallax 0.02 the error never scrolls away.
- **A greybox shape is drawn in play.** Symptom: water and solids under painted art showed as flat
  role-coloured polygons. Rule: a helper under art carries `draw: none`. Why: a kind without a
  picture is drawn from its colliders so greyboxes can be played; art maps need the opposite.

## Open questions for the owner

- (none yet beyond the GDD's Q1–Q5, taken as proposed)
