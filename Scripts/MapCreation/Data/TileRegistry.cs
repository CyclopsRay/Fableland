namespace Fableland.MapCreation.Data;

using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// GDD §2.2 (T20 registry pattern) — the code-defined table of tile kinds.
/// Adding a tile kind means adding an entry, never editing a switch (T00 rule 1).
/// Built once in the static constructor; read-only after boot. Pure C# — no Godot.
///
/// The table is this file's shared/beach list followed by one realm tile set per file
/// under `Data/TileSets/` (see <see cref="TileSets"/> and `Docs/Art/RealmStyleBible.md`).
/// The set list in the constructor is explicit and ordered: a realm's tiles are live only
/// once its `Defs()` is named there — still no scan-on-boot.
/// </summary>
public static class TileRegistry
{
    private static readonly List<TileDef> _order;
    private static readonly Dictionary<string, TileDef> _defs;
    private static readonly List<string> _duplicateIds = new();

    /// <summary>Ordered enumeration for the palette (GDD §7.1).</summary>
    public static IReadOnlyList<TileDef> All => _order;

    static TileRegistry()
    {
        // FOOTPRINTS ARE IN 1 m CELLS. Ground, autotiled fills and rule zones are one cell
        // and are painted cell by cell; every prop, platform, soft volume, hazard, marker and
        // piece of scenery from the kits drawn on the old 2 m cell is an even number of cells
        // each way (a marker is 2 x 2: the box of a 2 m body).
        _order = new List<TileDef>
        {
            // The beach's two grounds are strip atlases since the VK-B repaint (v0.12.16): the
            // gouache slab — a light cap over a course of rock — cut by `Tools/realm_art/beach.py`
            // into the layout every painted realm uses, so the cap shows in play and not only on
            // the editor canvas. Ids, groups and the swatch file names are the ones the maps and
            // the sidecar fixtures always had; the old 4x4 sheet and seamless fills are retired.
            RealmTiles.Ground(TileSets.VanillaKingdom, "VanillaKingdom", "ground.grass", "Grass", "#8FAE7A",
                "ground_grass_seamless", "terrain.coastal_grass"),
            RealmTiles.Ground(TileSets.VanillaKingdom, "VanillaKingdom", "ground.sand", "Beach Sand", "#F3C894",
                "ground_sand_seamless", "terrain.sand_hill"),
            new()
            {
                Id = "ground.stone", DisplayName = "Stone", Category = TileCategory.Ground,
                EditorColor = "#8D8D8D",
            },

            new()
            {
                Id = "platform.wood", DisplayName = "Wood Platform", Category = TileCategory.Platform,
                FootprintW = 2, FootprintH = 2,
                EditorColor = "#A0693D",
            },
            new()
            {
                Id = "platform.vine", DisplayName = "Vine Platform", Category = TileCategory.Platform,
                FootprintW = 2, FootprintH = 2,
                EditorColor = "#6B8E23",
            },
            new()
            {
                Id = "platform.bench", DisplayName = "Beach Bench", Category = TileCategory.Platform,
                TileSet = TileSets.VanillaKingdom,
                FootprintW = 4, FootprintH = 2, EditorColor = "#B88755",
                SpriteSlot = "res://Assets/Sprites/Tiles/VanillaKingdom/Platform/platform_bench.png",
            },
            new()
            {
                Id = "platform.sun_lounger", DisplayName = "Sun Lounger", Category = TileCategory.Platform,
                TileSet = TileSets.VanillaKingdom,
                FootprintW = 6, FootprintH = 2, EditorColor = "#C8A675",
                SpriteSlot = "res://Assets/Sprites/Tiles/VanillaKingdom/Platform/platform_sun_lounger.png",
            },
            new()
            {
                Id = "platform.lifeguard_tower", DisplayName = "Lifeguard Tower", Category = TileCategory.Platform,
                TileSet = TileSets.VanillaKingdom,
                FootprintW = 8, FootprintH = 16, EditorColor = "#4F9B9B",
                SpriteSlot = "res://Assets/Sprites/Tiles/VanillaKingdom/Platform/platform_lifeguard_tower.png",
            },

            new()
            {
                Id = "softvolume.bush1x1", DisplayName = "Bush", Category = TileCategory.SoftVolume,
                FootprintW = 2, FootprintH = 2,
                EditorColor = "#2E8B57",
            },
            new()
            {
                Id = "softvolume.cloud1x1", DisplayName = "Cloud (1x1)", Category = TileCategory.SoftVolume,
                FootprintW = 2, FootprintH = 2,
                TileSet = TileSets.VanillaKingdom,
                EditorColor = "#B0E0E6",
                SpriteSlot = "res://Assets/Sprites/Tiles/VanillaKingdom/SoftVolume/softvolume_cloud_small.png",
                SoftVolumeTuning = new SoftVolumeTuning { StagnationIndex = 0.3f },
            },
            new()
            {
                Id = "softvolume.cloud2x1", DisplayName = "Cloud (2x1)", Category = TileCategory.SoftVolume,
                TileSet = TileSets.VanillaKingdom,
                FootprintW = 4, FootprintH = 2, EditorColor = "#ADD8E6",
                SpriteSlot = "res://Assets/Sprites/Tiles/VanillaKingdom/SoftVolume/softvolume_cloud_medium.png",
                SoftVolumeTuning = new SoftVolumeTuning { StagnationIndex = 0.3f },
            },
            new()
            {
                Id = "softvolume.cloud3x2", DisplayName = "Cloud (3x2)", Category = TileCategory.SoftVolume,
                TileSet = TileSets.VanillaKingdom,
                FootprintW = 6, FootprintH = 4, EditorColor = "#A9D7E3",
                SpriteSlot = "res://Assets/Sprites/Tiles/VanillaKingdom/SoftVolume/softvolume_cloud_large.png",
                SoftVolumeTuning = new SoftVolumeTuning { StagnationIndex = 0.3f },
            },
            new()
            {
                Id = "softvolume.palm_tree", DisplayName = "Palm Tree", Category = TileCategory.SoftVolume,
                TileSet = TileSets.VanillaKingdom,
                FootprintW = 6, FootprintH = 8, EditorColor = "#4E9A51",
                SpriteSlot = "res://Assets/Sprites/Tiles/VanillaKingdom/SoftVolume/softvolume_palm_tree_v2.png",
                SoftVolumeTuning = new SoftVolumeTuning { StagnationIndex = 0.1f },
            },

            new()
            {
                Id = "hazard.bonfire", DisplayName = "Bonfire", Category = TileCategory.Hazard,
                TileSet = TileSets.VanillaKingdom,
                FootprintW = 4, FootprintH = 2, EditorColor = "#FF4500",
                SpriteSlot = "res://Assets/Sprites/Tiles/VanillaKingdom/Hazard/hazard_bonfire_flat.png",
                // Deliberately catches only the hot center, not the full 4 m art width.
                EffectArea = ShapeDef.Circle(MapGrid.ModulePx, MapGrid.ModulePx * 0.65f,
                    MapGrid.ModulePx * 0.35f),
                Props = new Dictionary<string, string> { [TileProps.Scene] = "res://Scenes/FireHazard.tscn" },
            },
            new()
            {
                Id = "hazard.freezepit", DisplayName = "Freeze Pit", Category = TileCategory.Hazard,
                FootprintW = 2, FootprintH = 2,
                EditorColor = "#66CCFF",
                EffectArea = ShapeDef.Rect(0f, 0f, MapGrid.ModulePx, MapGrid.ModulePx),
                Props = new Dictionary<string, string> { [TileProps.Scene] = "res://Scenes/FreezeHazard.tscn" },
            },
            new()
            {
                Id = "hazard.tsunami_trigger", DisplayName = "Tsunami Trigger", Category = TileCategory.Hazard,
                FootprintW = 2, FootprintH = 2,
                TileSet = TileSets.VanillaKingdom,
                EditorColor = "#287DB5",
                EffectArea = ShapeDef.Rect(0f, 0f, MapGrid.ModulePx, MapGrid.ModulePx),
                Props = new Dictionary<string, string>
                {
                    [TileProps.Scene] = "res://Scenes/TsunamiTrigger.tscn",
                    [TileProps.SpawnHazard] = "hazard.tsunami",
                },
            },

            new()
            {
                Id = "spawn.enemy", DisplayName = "Enemy Spawn", Category = TileCategory.EnemySpawn,
                FootprintW = 2, FootprintH = 2,
                EditorColor = "#B22222",
                Props = new Dictionary<string, string> { ["foeTable"] = "default" },
            },
            new()
            {
                Id = "spawn.respawn", DisplayName = "Respawn Point", Category = TileCategory.Respawn,
                FootprintW = 2, FootprintH = 2,
                EditorColor = "#FFD700",
            },
            new()
            {
                Id = "goal.level", DisplayName = "Level Goal", Category = TileCategory.LevelGoal,
                FootprintW = 2, FootprintH = 2,
                EditorColor = "#9932CC",
            },
            new()
            {
                Id = "spawn.character", DisplayName = "Character Spawn", Category = TileCategory.Character,
                FootprintW = 2, FootprintH = 2,
                EditorColor = "#1E90FF",
            },

            new()
            {
                Id = "deco.flower", DisplayName = "Flower", Category = TileCategory.Decoration,
                FootprintW = 2, FootprintH = 2,
                AllowedRoles = LayerRoleMask.Any, EditorColor = "#FF69B4",
            },
            new()
            {
                Id = "deco.rock", DisplayName = "Rock", Category = TileCategory.Decoration,
                FootprintW = 2, FootprintH = 2,
                AllowedRoles = LayerRoleMask.Any, EditorColor = "#708090",
            },
            new()
            {
                Id = "deco.caution_sign", DisplayName = "Caution Sign", Category = TileCategory.Decoration,
                TileSet = TileSets.VanillaKingdom,
                FootprintW = 2, FootprintH = 4, AllowedRoles = LayerRoleMask.Any,
                EditorColor = "#E66B42",
                SpriteSlot = "res://Assets/Sprites/Tiles/VanillaKingdom/Decoration/deco_caution_monkey.png",
            },
            new()
            {
                Id = "deco.sand_castle", DisplayName = "Sand Castle", Category = TileCategory.Decoration,
                TileSet = TileSets.VanillaKingdom,
                FootprintW = 4, FootprintH = 4, AllowedRoles = LayerRoleMask.Any,
                EditorColor = "#DDBB68",
                SpriteSlot = "res://Assets/Sprites/Tiles/VanillaKingdom/Decoration/deco_sand_castle.png",
            },
            new()
            {
                Id = "deco.sun", DisplayName = "Sun", Category = TileCategory.Decoration,
                TileSet = TileSets.VanillaKingdom,
                FootprintW = 4, FootprintH = 4, AllowedRoles = LayerRoleMask.Any,
                EditorColor = "#FFD24A",
                SpriteSlot = "res://Assets/Sprites/Tiles/VanillaKingdom/Decoration/deco_sun_chibi.png",
            },
            // The beach's far sky and sea (VK-B, v0.12.16): one looping strip, sixteen cells
            // wide. The sun and the clouds are pinned in front of it as tiles of their own.
            RealmTiles.Deco(TileSets.VanillaKingdom, "VanillaKingdom", "deco.vk_sky", "Vanilla Sky (far)", 32, 28,
                "#F4A89F", "deco_vk_sky"),
            // A tall foreground occluder for the closeview "hide-behind" band (GDD §1 rework):
            // a Roman-style column. No art yet — renders as its editorColor quad until one lands.
            new()
            {
                Id = "deco.column", DisplayName = "Roman Column", Category = TileCategory.Decoration,
                FootprintW = 2, FootprintH = 6, AllowedRoles = LayerRoleMask.Any,
                EditorColor = "#CFC7B0",
            },

            // GDD §6, v0.16.11 (the owner, 2026-12-04: the clouds are "important parts of the map to
            // interact, for those who can climb to the high place"): a zone deals the realm's cloud
            // OBJECTS — every size and variant, the small ones most — each a temporary one-way that
            // holds a body 1.5 s (MapObjects.gdd §8). It deals them anew for every fight
            // (RuleResolver.ForPlay). Until v0.16.11 it dealt the old beach's soft cloud tiles, and
            // only in the editor.
            new()
            {
                Id = "rule.cloudZone", DisplayName = "Cloud Zone (rule)", Category = TileCategory.Rule,
                TileSet = TileSets.VanillaKingdom,
                AllowedRoles = LayerRoleMask.Any,
                EditorColor = "#DDA0DD",
                RuleProps = new RuleProps
                {
                    SpawnTable = new List<(string DefId, int Weight)>
                    {
                        ("vk.cloud_s", 3),
                        ("vk.cloud_s_b", 3),
                        ("vk.cloud_m", 2),
                        ("vk.cloud_m_b", 2),
                        ("vk.cloud_l", 1),
                        ("vk.cloud_l_b", 1),
                    },
                    CountMin = 2,
                    CountMax = 4,
                    ReserveW = 9,
                    ReserveH = 4,
                    Tags = Array.Empty<string>(),
                },
            },
        };

        // The Vanilla Kingdom's backdrop layer set (look C): generated, sizes in metres.
        _order.AddRange(VanillaKingdomBackdropTileSet.Defs());
        // The Vanilla Kingdom's harbour town (one layer set per area, vk-kit): generated, metres.
        _order.AddRange(VanillaKingdomTownTileSet.Defs());
        // ... and its castle sea wall, with the realm's sea-thing variants (vk-kit).
        _order.AddRange(VanillaKingdomCastleTileSet.Defs());
        // ... and the v0.14 pool's four new areas (vk-art-kit): sky, far, middle; the beach's sand ground.
        _order.AddRange(VanillaKingdomBeachTileSet.Defs());
        _order.AddRange(VanillaKingdomHillTileSet.Defs());
        _order.AddRange(VanillaKingdomOrchardTileSet.Defs());
        _order.AddRange(VanillaKingdomGardenTileSet.Defs());
        // ... and its grass and terrace grounds, each with a 1:2 slope block (vk-art-kit, 2026-12-01).
        _order.AddRange(VanillaKingdomGroundTileSet.Defs());
        // ... and what stands before the fighters, under the walking line: the foreground's figures (v0.21).
        _order.AddRange(VanillaKingdomFrontTileSet.Defs());
        // The Kingdom of Horror's kit, cut from its painted districts (kh-kit, v0.17): the realm's one
        // sky, then one layer set and kit per district — grounds, one-way ledges, modules, liquids.
        _order.AddRange(KingdomOfHorrorSkyTileSet.Defs());
        _order.AddRange(KingdomOfHorrorCastleTileSet.Defs());
        _order.AddRange(KingdomOfHorrorMireTileSet.Defs());
        _order.AddRange(KingdomOfHorrorWoodTileSet.Defs());
        // Realm tile sets, in TileSets.All order.
        _order.AddRange(StarlandTileSet.Defs());
        _order.AddRange(WulinTileSet.Defs());
        _order.AddRange(DungeonTileSet.Defs());
        _order.AddRange(DesertedTileSet.Defs());
        _order.AddRange(LoongsNestTileSet.Defs());
        _order.AddRange(LoongTileSet.Defs());
        _order.AddRange(HorrorTileSet.Defs());
        _order.AddRange(ForgottenTileSet.Defs());

        // A duplicate id must not take the whole registry down with a type-initializer
        // exception (T00 rule 4): first registration wins, Validate() reports the rest.
        _defs = new Dictionary<string, TileDef>(_order.Count);
        for (int i = _order.Count - 1; i >= 0; i--)
        {
            TileDef def = _order[i];
            if (def == null || string.IsNullOrEmpty(def.Id)) { _order.RemoveAt(i); continue; }
        }
        for (int i = 0; i < _order.Count; i++)
        {
            if (_defs.TryAdd(_order[i].Id, _order[i])) continue;
            _duplicateIds.Add(_order[i].Id);
            _order.RemoveAt(i--);
        }
    }

    public static bool TryGet(string id, out TileDef def)
    {
        if (id == null)
        {
            def = null;
            return false;
        }
        return _defs.TryGetValue(id, out def);
    }

    /// <summary>Pure validation (no Godot): duplicate ids, unknown tile sets, hazards with no
    /// runtime scene, malformed strip-atlas tiles, footprints &gt;= 1, soft-volume tuning ranges,
    /// and that rule spawnTable defIds resolve with weights &gt; 0.</summary>
    public static List<string> Validate()
    {
        var problems = new List<string>();

        foreach (string id in _duplicateIds)
            problems.Add($"{id}: registered more than once; only the first definition is live");

        foreach (var def in _order)
        {
            if (def.FootprintW < 1 || def.FootprintH < 1)
                problems.Add($"{def.Id}: footprint must be >= 1x1 (got {def.FootprintW}x{def.FootprintH})");

            if (!TileSets.TryGet(def.TileSet, out _))
                problems.Add($"{def.Id}: unknown tile set '{def.TileSet}' (add it to TileSets.All)");

            // A hazard with no scene would paint in the editor and then do nothing in play.
            if (def.Category == TileCategory.Hazard &&
                (def.Props == null || !def.Props.TryGetValue(TileProps.Scene, out string scene) || string.IsNullOrWhiteSpace(scene)))
                problems.Add($"{def.Id}: Hazard tile declares no Props[\"{TileProps.Scene}\"] runtime scene");

            if (def.Props != null && def.Props.TryGetValue(TileProps.AutotileKind, out string kind) &&
                kind == HillAutotile.KindStrip)
            {
                if (def.FootprintW != 1 || def.FootprintH != 1)
                    problems.Add($"{def.Id}: a strip-atlas tile must be 1x1 (got {def.FootprintW}x{def.FootprintH})");
                if (string.IsNullOrEmpty(def.AutotileGroup))
                    problems.Add($"{def.Id}: a strip-atlas tile needs an AutotileGroup");
                if (!def.Props.ContainsKey(TileProps.ArtSource))
                    problems.Add($"{def.Id}: a strip-atlas tile needs Props[\"{TileProps.ArtSource}\"]");
                if (!def.Props.ContainsKey(TileProps.AutotileVariants))
                    problems.Add($"{def.Id}: a strip-atlas tile needs Props[\"{TileProps.AutotileVariants}\"]");
                if (def.Props.TryGetValue(TileProps.AutotileSpan, out string span) &&
                    (!int.TryParse(span, out int cells) || cells < 1 || cells > 8))
                    problems.Add($"{def.Id}: Props[\"{TileProps.AutotileSpan}\"] must be a whole number of cells, 1 to 8 (got '{span}')");
            }

            // A slope block (RealmTiles.Slope) is ground with a shaped top. It must say which
            // terrain it is part of, or the cells beside and under it draw a crest and a flank
            // against it; and its shape must fill its footprint's width, or blocks do not join.
            if (def.Category == TileCategory.Ground && def.EffectArea?.Kind == ShapeDef.KindPolygon)
            {
                if (string.IsNullOrEmpty(def.AutotileGroup))
                    problems.Add($"{def.Id}: a shaped Ground tile (a slope) needs the AutotileGroup of the terrain it belongs to");
                float[] pts = def.EffectArea.Points ?? System.Array.Empty<float>();
                float minX = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
                for (int i = 0; i + 1 < pts.Length; i += 2)
                {
                    minX = System.Math.Min(minX, pts[i]);
                    maxX = System.Math.Max(maxX, pts[i]);
                    maxY = System.Math.Max(maxY, pts[i + 1]);
                }
                float cellPx = MapGrid.PixelsPerCell;
                if (pts.Length < 6 || System.Math.Abs(minX) > 0.01f || System.Math.Abs(maxX - def.FootprintW * cellPx) > 0.01f ||
                    System.Math.Abs(maxY - def.FootprintH * cellPx) > 0.01f)
                    problems.Add($"{def.Id}: a shaped Ground tile's polygon must span its footprint's full width and reach its bottom");
            }

            if (def.SoftVolumeTuning != null)
            {
                if (def.Category != TileCategory.SoftVolume)
                    problems.Add($"{def.Id}: SoftVolumeTuning is valid only for SoftVolume tiles");

                if (def.SoftVolumeTuning.StagnationIndex.HasValue &&
                    (def.SoftVolumeTuning.StagnationIndex.Value < 0f ||
                     def.SoftVolumeTuning.StagnationIndex.Value > 1f))
                    problems.Add($"{def.Id}: SoftVolumeTuning.StagnationIndex must be within 0..1");
                if (def.SoftVolumeTuning.GravityScale is float gravityScale && (gravityScale < 0f || gravityScale > 1f))
                    problems.Add($"{def.Id}: SoftVolumeTuning.GravityScale must be within 0..1");
                if (!def.SoftVolumeTuning.Medium && def.SoftVolumeTuning.FlowX == 0f && def.SoftVolumeTuning.FlowY == 0f)
                    problems.Add($"{def.Id}: a SoftVolume that is not a medium must carry (FlowX / FlowY), or it does nothing");
                if (def.SoftVolumeTuning.Drag is float drag && (drag <= 0f || drag > 16f))
                    problems.Add($"{def.Id}: SoftVolumeTuning.Drag must be above 0 and at most 16");
                if (def.SoftVolumeTuning.SinkSpeed is float sinkSpeed)
                {
                    if (sinkSpeed <= 0f || sinkSpeed > 32f)
                        problems.Add($"{def.Id}: SoftVolumeTuning.SinkSpeed must be above 0 and at most 32 m/s");
                    if (!def.SoftVolumeTuning.Medium)
                        problems.Add($"{def.Id}: only a medium can hold a sink (SinkSpeed on a pure current does nothing)");
                    // The medium holds the sink only while its resistance, g·(1−s)·drag, is at
                    // least the gravity it lets through, g·scale. Otherwise bodies outrun the cap.
                    float hold = (1f - (def.SoftVolumeTuning.StagnationIndex ?? 0.5f)) * (def.SoftVolumeTuning.Drag ?? 1f);
                    if (hold < (def.SoftVolumeTuning.GravityScale ?? 1f))
                        problems.Add($"{def.Id}: SinkSpeed cannot hold — (1 − StagnationIndex) × Drag = {hold:0.##} is below GravityScale; raise Drag or lower GravityScale");
                }
            }

            if (def.Category != TileCategory.Rule) continue;

            if (def.RuleProps == null)
            {
                problems.Add($"{def.Id}: Rule-category tile has no RuleProps");
                continue;
            }

            string dealer = def.RuleProps.Dealer;
            if (dealer != null && !RuleResolver.IsDealer(dealer))
                problems.Add($"{def.Id}: unknown dealer '{dealer}'");
            foreach (var (spawnDefId, weight) in def.RuleProps.SpawnTable)
            {
                // A named dealer deals what it knows (the Vine Zone: obstacle kinds, KingdomOfHorror.gdd §7.2).
                if (dealer != null)
                {
                    if (RuleResolver.IsDealer(dealer) && !RuleResolver.Deals(dealer, spawnDefId))
                        problems.Add($"{def.Id}: its dealer '{dealer}' cannot deal '{spawnDefId}'");
                }
                // A zone deals tile kinds or object kinds (v0.16.11); either must have a footprint.
                else if (!_defs.ContainsKey(spawnDefId) && !RuleResolver.TryFootprint(spawnDefId, out _, out _))
                    problems.Add($"{def.Id}: spawnTable references unknown def '{spawnDefId}' (neither a tile kind nor an object kind with art)");
                if (weight <= 0)
                    problems.Add($"{def.Id}: spawnTable weight for '{spawnDefId}' must be > 0 (got {weight})");
            }
        }

        return problems;
    }
}
