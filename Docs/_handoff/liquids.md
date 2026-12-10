# Liquids (v0.18) — hand-off

The session `liquids` (branch `claude/liquids-v018-e411cc`) was started 2026-12-10 by the `kh-art` session on the
owner's word. The design is `Docs/Liquids.gdd`; this file is the record: the owner's decisions, what was built, and
what is open. **Finalized as v0.18.0 on 2026-12-11 (the owner: "定稿"). Nothing is pushed or merged: ask the owner
first.**

## 1. The owner's decisions (2026-12-10)

- **Two kinds of liquid:** "one is flooding liquids, one is static liquids. Static liquids can be regarded as soft
  volumn, yet flooding liquids usually add buff (or a delta v, damage, or both) on contact … Take this map as an
  example … After this, we'll push the version to 0.18".
- **The lead's four points (`kh-art.md` §9):** "这四点都挺好的", and "数值都先按这个做吧".
  1. The lava drains when the pour stops.
  2. A pool is a thick soft volume a fighter wades in, burning.
  3. About 25 s from the first pour until the lower floor is flooded.
  4. v0.18 does lava only.
- **No ribbon, particles only:** "我觉得粒子模拟就挺好的，为啥还要加一条条带呢？我们可以像小鳄鱼爱洗澡那种，给粒子加上毛毛的边和拖尾 … 粒子之间比较
  近的话就融合成一起。研究一下小鳄鱼爱洗澡怎么搞的。然后不同的液体凝滞力（… 粘度）不同，颜色和光泽不同，导致视觉效果不同。"

## 2. Choices of mine (open to the owner)

The owner finalized v0.18.0 without a word on these. They stay as built, open and tunable.

| Choice | Why |
|---|---|
| **Drain 1.5 m²/s**, half the pour (the lead suggested it). | The full yard (77.2 m²) is dry 52 s after the pour stops. |
| **A running spill climbs a step one cell high.** | The haunted tree's root mound (1 m, on the dais) would otherwise dam the spill. A true dam would flood the east half to h 1 before topping it, against the owner's order and cap. So the lava rolls over the roots (KNOWLEDGE v0.17.30). |
| **The liquid is drawn in front of the fighters.** | A body wades into the pool and the stream falls over it. |
| **A pool's splash is the water one.** | Its soft volume's medium is `water`; a lava cue is a follow-up. |
| **The flood times at 3 m²/s are 13.1 / 20.4 / 26.8 s**, a little over "about 25 s". | 3.3 m²/s would make it about 25 s, if the owner wants it exact. |

## 3. What was built

| Version | What |
|---|---|
| v0.17.29 `8ecc247` | Lava's numeric file, `LiquidNumbers`, its registry row. The push of v0.17.28 written down. |
| v0.17.30 `bab3607` | The rest, listed below. |
| v0.17.31 `0475772` | The look polished once (the owner: 先打磨): §5. Play unchanged. |
| v0.18.0 | The close (the owner: 定稿, 2026-12-11): the records, and every check green on the final state. |

What v0.17.30 holds:

- **The simulation, `LiquidWorld`:** particles and pools joined by volume, deterministic, 0 bytes a tick.
- **The map's side:** the basin marker `core.basin` (the editor marks it `B`) and `MapLiquids`.
- **The look, `LiquidView`:** metaball blobs and trails summed into an offscreen picture at a quarter of the map's
  pixels, then thresholded by a shader into a fused body with a fuzzy fringe, gloss, glow and a drifting crust.
- **The source:** the dragon's jaws pour lava (the placeholder `DragonPour` and its hazard column are gone).
- **The map:** the Hollow Yard's three basins.
- **The check:** `LiquidCheck`, with ObstacleCheck's dragon probe changed with the code.

Checks at v0.17.30:

| Check | Result |
|---|---|
| build | 0 warnings, 0 errors |
| LiquidCheck | 42 |
| BalanceCheck | 204 (29 files) |
| DictionaryCheck | 2411 |
| ObstacleCheck | 332 |
| KhMapsCheck | 3352 |
| MapContentCheck | 5425 |
| RunWalkCheck | 2142 |

Checks at v0.18.0, the final state:

| Check | Result |
|---|---|
| build | 0 warnings, 0 errors |
| MapContentCheck | 5425 (548 tile kinds) |
| BossFightCheck | 500 (13 bosses) |
| RunWalkCheck | 2142 (7 worlds) |
| TestingCheck | 90 |
| BalanceCheck | 204 (29 files) |
| DictionaryCheck | 2411 (50 entries) |
| HudCheck | 35 |
| ObstacleCheck | 332 |
| SoulCheck | 72 |
| KhMapsCheck | 3352 |
| LiquidCheck | 42 |
| ObjectEditorCheck | 111 |

## 4. Measured (LiquidCheck, the Hollow Yard)

- **Stages:** the east channel is full at 13.1 s, the west at 20.4 s, the lower floor at its cap at 26.8 s. Struck
  back, the floor is dry in 17.8 s and all is dry in 52.4 s.
- **Budget:** peak 236 particles (cap 320; T40 allows 512 in all). Nothing went past the cap. A step costs 82 µs on
  average (the slowest about 300 µs). 0 bytes a tick.
- **Burn:** a full stream 117 stacks/s (today's column is 120), a stream a tenth as thick 18, a pool 120.
- **Carry:** 7.5 m/s down under a stream, east in a sideways jet.

## 5. Pictures (sent to the owner 2026-12-10)

`Docs/_handoff/liquids/`, from `LiquidCheck -- --shots`, now the polished look (v0.17.31). The first look's pictures
(v0.17.30) are in `bab3607`.

- `1_pour.jpg`: the pour starts.
- `3_spill.jpg`: the east channel full, spilling across the dais.
- `3_spill_close.jpg`: the same at play zoom.
- `4_flooded.jpg`: the floor at its cap.
- `5_draining.jpg`: the tail struck back, draining.

Each round's GIF was sent and is not in git; make it again with the shots and a join of `frames/`.

**The polish (v0.17.31).** The owner's word on v0.17.30 was 先打磨. The lead's notes, weighed:

- flat orange paint, no hot centre, no light of its own;
- the pool's dark blotches read as dirt, not crust;
- the fall necks into beads where it thins;
- the sheet across the dais is 1 m thick;
- take the colours from the realm's painted lava.

All five were answered in `look` and `LiquidView` alone (`Liquids.gdd` §7). Play is unchanged.

## 6. Open

- **Merging into `main` and pushing are the owner's.** Nothing is pushed or merged.
- **My choices in §2**, kept as built until the owner's word.
- **Follow-ups:**
  - the sheet that crosses the dais is still a little thick and shows vertical bands (the lead's note, 2026-12-11);
  - a lava splash cue;
  - liquids that see object colliders and slopes;
  - the Mire's water as a second liquid file;
  - the dragon kind's now unused `fallSprite` and `fallWidthM` params.
