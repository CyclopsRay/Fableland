# Hand-off: `kh-merge` — HollowCastle retires into the Kingdom of Horror (v0.17, unversioned)

Built from `Docs/KingdomOfHorror.gdd` §1, §2, §9, §12, §13 and the lead's brief (`Docs/_handoff/lead/v017_horror_castle.md`
§2, §5) on branch `claude/kh-merge-850228`, commits `kh-merge (unversioned): …` on top of `ade1271` (v0.17.10). Nothing
here bumps the version or touches `VERSION`, `GameVersion.cs`, the HUD label, `KNOWLEDGE.md`, `Migration.md`,
`HANDOFF.md` or `CLAUDE.md`. Nothing under `Maps/kh_*`, `Tools/realm_maps/build_kh_maps.py` or `mapkit.py` was touched.

## 1. What changed, and where

| Piece | Where |
|---|---|
| The pool of seven | `WorldDef.Pool` (`Scripts/Map/MapData.cs`): SL, VK, TD, PL, BM, KH, TF — HollowCastle taken out, the others in their order |
| The retired world | `WorldDef.Retired` holds HollowCastle (`HC`, its name and grey) with `MergedInto = "KH"`. `ByAbbr` and `Resolve` find pool and retired worlds (a save's recorded pool regrows the same map); `InPool` finds only a world a new run can draw or start in; `DealtAs(abbr)` is the world whose maps a fight is dealt (`HC` → `KH`, any other → itself) |
| New runs start only in the pool | `RunState.StartNewRunInSlot` and `NewRun` ask `WorldDef.InPool` |
| A retired world's fights | `CombatMapCatalog.CandidatesIn` deals `WorldDef.DealtAs(world)`: an old save's HC nodes get the Kingdom's maps by altitude, its 4-1 `horror_pumpkings_castle`, and zone 6 wearing HC wears the Kingdom's maps (`CombatMapSelection.World` still says `HC`). Self-test: a retired world's high ground is its world's, a map tagged for it is dealt nowhere |
| The castle district | `TileSets.All`: `hc` now belongs to `KH` and is listed after `kh` (the primary realm), exactly as Cloud Court follows Loong's Nest. Both sets' `RealmName` is "Hollow Castle"; display names "Kingdom of Horror · Dark Wood" and "Kingdom of Horror · Castle (Dungeon)". Set ids and art folders unchanged |
| The castle's own theme | New `TileSets.Info.Medium` (data): the castle's is `"HC"`. `GameManager` tags a fight `MapRealm.Of(map)`'s medium, else the map's world, so a castle fight plays the Hollow Castle's theme (and its lit-realism effects and ambience) while the wood keeps the Kingdom's waltz. `FoeMix` still reads the map's world, so the castle spawns the Kingdom's crab 50 / soul 50 |
| `MapRealm.SelfTest` | pins the Kingdom's two realms (Dark Wood first), which a mostly-castle map belongs to, and that only the castle names a medium |
| Maps, through their builders | `Tools/realm_maps/build_band_maps.py`: realm rows may name their `shapes` and their id `key`; the Dark Wood builds sea level and low ground, the Dungeon (world `KH`, key `hc`) high ground only; `PITS` keyed by slug; the KH-only slope branch of the mesa removed (dead). `Tools/realm_maps/build_maps.py`: `dungeon_hollow_gaol` is `KH`, `high-ground`; `horror_hanging_wood` is `sea-level`. Deleted: `horror_high_ground`, `dungeon_sea_level`, `dungeon_low_ground`, `dungeon_boss_arena`. Every other map rebuilt byte for byte |
| The Kingdom's maps now | low ground `horror_low_ground` · sea level `horror_sea_level`, `horror_hanging_wood` · high ground (the castle) `dungeon_high_ground`, `dungeon_hollow_gaol` · boss `horror_pumpkings_castle` |
| Content check | `MapContentCheck`: a district's ordinary maps (a world's second set — Cloud Court, the castle) are authored for one band, the same for the whole set, never `*` (no ids named) |
| Editor | `ObjectPalettePanel.SelectRealmOfMap` opens a map on the realm it is built from (`MapRealm.Of`), so a castle map opens on the castle's objects |
| Tables that name the two worlds | The save book: `WorldPicker` never had an HC page; `BookInk` keeps "the Hollow Castle" for saves that hold it. The run map: `MapRenderModel` keeps HC's land for retired runs; its page art stays. Effects and sound: `VfxTable["HC"]` (realism), `MusicProfiles` HC (the Hollow Castle's theme), `MediaA` `LitRealism` and `SfxTable`'s HC ambience serve the castle district now. Testing's world list follows the pool (seven). Zone 6 borrows through `DealtAs` |
| Dictionary | `Realms/HollowCastle.json` folded into `Realms/KingdomOfHorror.json` (other names "Hollow Castle", "HollowCastle", "Dark Wood", "Dungeon"; the Hollow below, the Castle above); the crab's, seagull's and boss crab's habitats drop `HC`. `dictionary.py format`: the law holds |
| Checks | `RunWalkCheck` (below); `RecruitShelterCheck`'s world with nobody is TheDeserted (new runs never draw HC); `VfxGallery`'s default castle map is `dungeon_high_ground` |
| Docs | `MapGDD.md` §2 (seven, the retired world, a decision) and §2.2 (the Kingdom's two realms); `NODES.gdd` (recruits, 2.7 capitals a run); `10-DESIGN.md` TBD #70 (two worlds with nobody; #25 needed nothing); `IDEAS.md`; `TestingMode.gdd`; `MainPage.gdd` (zone 2's realm); `RealmStyleBible.md` table, §5 heading, §10 mapping; and every other line that named the pool of eight or a deleted map: `DEBUG_MODE.md`, `MapCreation.gdd`, `30-DATA-AND-BALANCE.md`, `40-QA.md` (run-check text and sample output), `BeachTileSet.md`, the soul's as-built note in `KingdomOfHorror.gdd` §4.1 |

**RunWalkCheck** plays the seven worlds (the Kingdom's high ground asserted to be tagged `HC`), pins today's pool of seven
for eight seeds (`OnThePoolOfSeven`), regrows the pool-of-eight signatures from the recorded pool (as a save made on it
does), checks the retired world's data, and in a new step 5 writes a version-4 slot file of seed `POOL5` on the pool of
eight, loads it and plays it: it wakes on `VK,HC,SL,KH,TF` node for node, keeps its pool through a save and a load, the
map opens on the torn pages, HC's low ground and sea level are dealt the wood (tagged `KH`), its high ground the castle
(`dungeon_hollow_gaol`, tagged `HC`), and its 4-1 is PumpKing's castle against the stand-in, nobody joining.

## 2. Decisions where the GDD left room

1. **How a world leaves the pool:** retired, never deleted — `WorldDef.Retired` with `MergedInto`, and the lookups split
   by purpose (`ByAbbr`/`Resolve` for anything a save names, `InPool` for a new run, `DealtAs` for map dealing). All data;
   nothing switches on `HC`.
2. **Where the retired world's maps are mapped:** inside `CombatMapCatalog.CandidatesIn`, the one rule every deal uses
   (outer nodes, Testing, zone 6, the content check). A map tagged `HC` is dealt nowhere, so none may ship.
3. **The castle's theme rides on its tile set, not on altitude** (`TileSets.Info.Medium`, read through `MapRealm.Of` —
   "a fight on a castle-district map", §2.5). The tag also picks effects and the realm's ambience, so a castle fight is
   drawn in lit realism like its kit. When the castle is repainted in gouache (§10) its medium may want effects of its
   own; that is one data line. A greybox map of shared tiles only counts as a castle map when its canvas is the castle's
   (`#0E0D12`) — `MapRealm.Of`'s existing rule — otherwise it plays the waltz until dressed.
4. **Names — superseded by the owner's follow-up (§6):** the naming scheme in `KingdomOfHorror.gdd` §2.1. The sets are
   "Hollow Castle: the Hollow" (`kh`) and "Hollow Castle: the Castle" (`hc`), the old maps "Hollow Castle · …"; ids,
   files and set ids unchanged (immutable keys, `_hc` included).
5. **`horror_hanging_wood` moved from `*` to `sea-level`.** §2.2 makes altitude the place, so a Dark Wood map may not be
   dealt on the castle's high ground; `KingdomOfHorrorMaps.gdd` §1 tags a showcase `sea-level`. Low ground keeps one map
   (`horror_low_ground`) until the new pool lands.
6. **`dungeon_hollow_gaol` moved from `*` to `high-ground`** (the brief: the Kingdom's high ground).
7. **The merged dictionary entry** keeps the Kingdom's foes list as the souls session wrote it.
8. **Palette order:** `hc` now sits after `kh`, so the editor lists the castle after the Dark Wood (order is data: the
   first set of a world is its primary realm).
9. **The GDD's status line and its "built vX" stamps** are left to the lead, who knows the version.

## 3. Caveats, for the lead to file (symptom → rule → why)

### A world leaves the pool by retiring, never by deletion (v0.17, kh-merge; designed in)
- **Symptom (avoided):** `WorldDef.Resolve` leaves out an abbreviation it does not know. Deleting HollowCastle from the
  pool would have made every save that recorded it regrow from seven worlds — different realms, every node id gone, the
  player back at the start — and `RunWalkCheck`'s pool-of-eight pins, generated from the default pool, would have
  "failed" for the wrong reason.
- **Rule:** a world that leaves goes to `WorldDef.Retired` (with `MergedInto` when another world takes its maps).
  `ByAbbr`/`Resolve` find it, `InPool` does not. Pins of an old pool generate from that pool explicitly
  (`MapGenerator.Generate(seed, home, WorldDef.Resolve(oldPool))`), never from the default.
- **Why:** a save stores its seed and its pool, not its map; the map is regrown from every world the pool names.

### "A world a save names" and "a world a new run may start in" are two lookups (v0.17, kh-merge; designed in)
- **Symptom (avoided):** `StartNewRunInSlot` and `NewRun` gated the home on `ByAbbr(home) != null`. Once a retired world
  resolves, a run could have started in HC: `MapGenerator.PickWorlds` would have put the pool's first world at home
  while the run recorded HC.
- **Rule:** a new run asks `WorldDef.InPool`; anything reading a saved node, a save or a map tag asks `ByAbbr`.
- **Why:** one lookup served both while the two sets of worlds were the same set.

### A builder branch keyed by a world code follows the world, not the kit (v0.17, kh-merge; caught before the first build)
- **Symptom (caught before it ran):** the band builder's mesa laid a Dark Wood slope when `realm["world"] == "KH"`.
  Retagging the Dungeon set to `KH` would have put a `ground.kh_slope` into the castle's high-ground map — two realm sets
  in one map — and the per-world `PITS` table and the boss-arena skip were keyed the same way.
- **Rule:** key a builder's per-kit choices by the kit (its slug, or data on its realm row: `shapes`, `key`), never by
  the world it is tagged for.
- **Why:** the world code was a proxy for the kit only while each world had one kit.

## 4. Checks

Build: `dotnet build Fableland.csproj` — 0 warnings, 0 errors. Headless, one at a time, under a scratch HOME, on the
content of commit `6621223` (the hand-off commit adds only this file):

| Check | Result |
|---|---|
| `Run/RunWalkCheck` | OK — 2118 checks, 7 worlds (the first run failed only its eight new `OnThePoolOfSeven` placeholders, which that run recorded) |
| `Run/FlowCheck` | OK — 100 |
| `Run/Zone6Check` | OK — 115 |
| `Run/RealmCheck` | OK — 44 |
| `Run/RecruitShelterCheck` | OK — 419 |
| `Testing/TestingCheck` | OK — 90 |
| `MapCreation/MapContentCheck` | OK — 4036 checks, 346 tile kinds; KH serves 39/39 kinds of node with its own map for 3/3 bands; 46 shipped maps, all dealt, none orphaned; districts `hc` high-ground · `pl` high-ground |
| `Dev/SaveBookCheck` | OK — 116 (its "could not read save slot 3" error is its own smudged-page test) |
| `Dev/MainPageCheck` | clean (its "could not read save slot 2" error is its own corrupt-slot test; nothing else) |
| `Dev/HudCheck` | OK — 35 |
| `Data/DictionaryCheck` | PASS — 49 entries (11 realms), 2357 checks, 0 errors, 0 warnings |
| `Data/BalanceCheck` | OK — 193 checks, 27 files |
| `Feedback/AudioCheck` | OK — 1236 |
| `Feedback/FeedbackCheck` | OK — 248 |
| `Feedback/VfxCheck` | OK — 1851 |
| `Obstacles/ObstacleCheck` | OK — 304 |
| `Foes/SoulCheck` | OK — 72 |
| `Bosses/BossFightCheck`, alone | OK — 492 checks, 13 bosses |

## 5. Open

- ~~The map browser showed two realm chips both reading "Hollow Castle".~~ Resolved by the naming scheme (§6).
- **Cloud Court fights play the Palace's medium** although a `CC` medium exists (`VfxTable`, `MusicProfiles`, `MediaB`).
  One data line (`Medium = "CC"` on its set) would give them their own. The owner: "don't need to implement other realms
  yet" — left as it is.
- **The Kingdom's dictionary entry lists the seagull among its foes**, but `Shared/FoeMix.json` gives KH no seagulls.
  Left as the souls session wrote it.
- **The new pool (`kh-greybox`):** its high-ground maps play the Hollow Castle's theme when built from the castle set or
  on its canvas colour. If every KH high-ground fight should play it whatever its kit, that is a band rule instead of a
  realm rule — ask before changing. The new maps must also keep the content check's district rule (castle maps on one
  band).
- **The GDD** (`KingdomOfHorror.gdd` status line, §2 "built vX") and `KNOWLEDGE.md` (the three caveats above) wait for the
  lead's version.

## 6. The owner's follow-up (2026-12-04, in this session)

*"Sure standardize the naming scheme and don't need to implement other realms yet. If we have credits try to fine
grainedly generate other assets."*

- **The naming scheme** is `KingdomOfHorror.gdd` §2.1's table: the world **Kingdom of Horror**; every fight labelled
  **Hollow Castle**; its districts **the Mire**, **the Wood** (together **the Hollow**), **the Castle** and **PumpKing's
  Castle**; the tile sets "Hollow Castle: the Hollow" (`kh`) and "Hollow Castle: the Castle" (`hc`), in the palette
  "Kingdom of Horror · the Hollow" / "· the Castle"; the six old maps "Hollow Castle · …" (through their builders: only
  their `Name` lines changed); designed maps keep bare titles, as `kh-greybox` named them; ids, files, set ids and art
  folders never move. MapContentCheck (4036) and TestingCheck (90) re-run green on the renamed maps.
- **Other realms:** untouched (Cloud Court keeps the Palace's medium).
- **The lead branch at v0.17.11 is merged into this one** (clean), so new pictures file beside the lead's manifest and
  ledger instead of conflicting with them.
- **Fine-grained assets:** Tripo had no credits left; the API had $3.74 of the $5. Seventeen free sheets for **$0.86**
  ($2.12 of the $5 spent in all, $2.88 left): `KingdomOfHorrorMaps.gdd` §4.3 lists them and why; recipe
  `Tools/realm_art/kh_pieces_prompts.json`; contact sheets `Docs/_handoff/kh-merge/kh-pieces-contact.jpg` and
  `kh-pieces-variants.jpg`. No refusal. None is cut into the kit: that is `kh-kit`'s, and the lead's to judge (`kept: null`).
  The soul's sheet was not retried (refused by moderation once, then stopped by the app's permission check: the owner's
  call).
