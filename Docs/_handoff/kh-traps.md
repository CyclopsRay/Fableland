# kh-traps — the Kingdom of Horror's five trap maps (v0.18.3, 2026-12-11)

The owner (2026-12-11, the only message of the session): "The feature of this world is "Trap". There are haunted vines
and trees that hurts you, and lava machines that will turn the floor into lava pool, so you have to be careful of what
to touch and what to avoid. All other maps also follow this rule. Now, you may redesign new maps, and always apply
traps in it. Don't ask questions pending for my answer, just do as what's in your mind, and use gpt to generate image,
all allowed. In the end, we need 5 maps in total including the boss fight, all refreshing looks, and applied in the
game already. Foes also should be applied to the map, make all five of them playable."

Design: `Docs/KingdomOfHorrorMaps.gdd` §3c (the maps), `Docs/KingdomOfHorror.gdd` §5.8 (the machines),
`Docs/Liquids.gdd` §8.1 (machines as sources). Caveats: `KNOWLEDGE.md`, "The lava machines and the trap maps".

## 1. What the lead decided (no questions were to be asked)

- **"The one map made" is the Hollow Yard** (the owner's sketch, the Lava Dragon, v0.18 liquids): kept as it is.
- **One lava machine per map, set off a different way each**, as the map's main subject: L1 struck, S1 stepped on (glowing
  roots), X1 and B1 on a clock. Every fight map keeps its haunted tree(s) and Vine Zones on the low road, so both of the
  owner's traps are on every map.
- **Same ids, new names**: `kh_drowned_path` → The Witch's Cauldron, `kh_hanging_wood` → The Pumpkin Furnace,
  `kh_mire_to_gate` → The Lava Wheel (saves, the pool and the checks know the ids).
- **Exactly five KH maps in the pool**: the first ones (`horror_low_ground`, `horror_sea_level`, `horror_hanging_wood`,
  `dungeon_high_ground`, `dungeon_hollow_gaol`) are in `Maps/Retired/`. SoulCheck now plays a KH Slaughter on
  `kh_hanging_wood`; PumpKingShots and VfxGallery read the retired maps by path.
- **The boss map's battlefield is not moved** (the boss's perches and BossFightCheck rely on it): two gargoyles over the
  side courts (outer bailey, east court) half a turn apart; the inner bailey, the boss's arena, never burns; the castle's
  inside is rock now, only its walks paved.
- **Numbers tuned to the basins** (`Data/Balance/Obstacles`): the Furnace pours 5 s straight down (15 m², the floor
  holds 11.4); the Wheel 2 m²/s for 6 s (the moat clears about 8 s a turn); a Gargoyle 1.5 m²/s for 5 s every 25.5 s.
- **Machines and plates glow**: a machine pulses while it warns and burns bright while it pours; an idle trip root
  breathes like an ember (they are a hand high at play zoom), bright while pressed or while its machine is awake.

## 2. What was made

- Pictures (GPT Image, $0.57): concepts `KHG-KH-{L1,S1,X1,B1}-A`, parts `KHG-KH-{CAULDRON,FURNACE,WHEEL,GARGOYLE}-PARTS`
  and `KHG-KH-TRIP-ROOTS` (`Docs/Art/Realms/KingdomOfHorror/`, prompts `Tools/realm_art/khg_traps_prompts.json`).
- Kinds (`kh_objects.py traps`): `kh.witch_cauldron` (+ pot), `kh.pumpkin_furnace` (+ jaw, two limbs as ledges),
  `kh.lava_wheel` (+ wheel), `kh.lava_gargoyle` (+ jaw), `kh.trip_root`, `_b`, `_c`.
- Code (a forked helper of this session): `LavaTrapBehaviour.cs` (`lavaTrap`, `trapPlate`, `LavaTrapTarget`),
  `LavaTrapNumbers.cs`, four numeric files, four dictionary entries (`Data/Dictionary/Foes/`), `LavaTrapCheck`.
- Maps: `Tools/realm_maps/build_kh_redo.py` L1 S1 X1 B1. Pictures of all five in `kh-traps/maps/` (whole and at
  play zoom, the fight 22 s in: the wheel and the gate gargoyle pour); the four machines whole in `kh-traps/machines.jpg`,
  also the dictionary's pictures (`Assets/Sprites/Obstacles/LavaMachines/`).

## 2b. Checks (2026-12-11, all green)

`dotnet build` 0 errors 0 warnings; MapContentCheck 5355, KhMapsCheck 3391, LavaTrapCheck 71, LiquidCheck 42,
ObstacleCheck 332, SoulCheck 72, RunWalkCheck 2112 (7 worlds), FlowCheck 100, TestingCheck 90, BossFightCheck 492
(13 bosses), BalanceCheck 228, DictionaryCheck 2632. On the way: unknown collider tags (`machine`, `trap` → `hub`,
none) and Vine Zones that dealt one piece (their floors under objects) — both are caveats, in the topic skills
`fableland-maps` and `fableland-map-editor-objects` since v0.18.4.

## 3. Open for the owner

- How the five maps play: the machines' numbers are starting values (`Data/Balance/Obstacles/*.json`).
- The Pumpkin Furnace also wakes when a fighter jumps into its mouth (its own trigger); drop that collider if only
  the roots should wake it.
- Merged into main and pushed on the owner's "Merge and push" (2026-12-11): `main`, `LocalTimeScale` and origin
  at `cb99dee`.
