namespace Fableland.MapCreation.Runtime;

using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using Fableland.Liquids;
using Fableland.Map;
using Fableland.MapCreation.Data;
using Fableland.Presentation.Liquids;

/// <summary>
/// Liquids.gdd §5, §7 — a map's liquids, built ONCE for the editor Playtest and the arena alike (inside
/// <see cref="MapObjectPhysics.Build"/>): the basins its battlefield marks (the marker kind <c>core.basin</c>), the
/// ground cells a stream meets, and the view that draws them. Built only on a map that has a basin or an object
/// whose behaviour pours (<see cref="SourceBehaviours"/>); null on every other map.
/// </summary>
public static class MapLiquids
{
    /// <summary>Behaviours that are a source of the map's liquids.</summary>
    public static readonly string[] SourceBehaviours = { LavaDragonBehaviour.Type, LavaTrapBehaviour.Type, SpoutBehaviour.Type };

    public static LiquidWorld Build(MapDocument document, Node2D physics, MapObjectMotion motion, MapFight fight, string logTag)
    {
        MapLayerData field = MapDocumentQueries.Battlefield(document);
        if (field == null || physics == null) return null;
        var basins = new List<LiquidBasinSpec>();
        bool source = false;
        if (field.Objects != null)
            foreach (PlacedObject o in field.Objects)
            {
                if (o == null || !ObjectKindRegistry.TryGet(o.Kind, out ObjectKind kind)) continue;
                if (kind.Marker == ObjectMarkers.Basin)
                {
                    LiquidBasinSpec spec = SpecOf(o, logTag);
                    if (spec != null) basins.Add(spec);
                }
                else if (kind.Behaviours != null)
                    foreach (BehaviourDef def in kind.Behaviours)
                        if (Array.IndexOf(SourceBehaviours, def.Type) >= 0) source = true;
            }
        if (basins.Count == 0 && !source) return null;

        DetRandom rng = fight?.Rng?.Sub("liquids") ?? new DetRandom((document.Id ?? "map") + ":liquids");
        var world = new LiquidWorld(TerrainOf(field), basins, rng, logTag);
        if (motion != null) world.Running = () => GodotObject.IsInstanceValid(motion) && motion.Running;
        physics.AddChild(world);
        physics.AddChild(new LiquidView(world));
        return world;
    }

    /// <summary>A basin marker: its pivot the west end of its bed; its width, depth and links its props.</summary>
    public static LiquidBasinSpec SpecOf(PlacedObject o, string logTag)
    {
        float width = Metres(o, ObjectMarkers.PropWidth), depth = Metres(o, ObjectMarkers.PropDepth);
        if (!(width > 0f) || !(depth > 0f))
        {
            GD.PushError($"[{logTag}] basin '{o.Id}': it needs a width ('{ObjectMarkers.PropWidth}') and a depth ('{ObjectMarkers.PropDepth}') in metres.");
            return null;
        }
        string side = o.Prop(ObjectMarkers.PropSide)?.Trim().ToLowerInvariant();
        var over = new List<string>();
        foreach (string id in (o.Prop(ObjectMarkers.PropOver) ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            over.Add(id);
        string spill = o.Prop(ObjectMarkers.PropSpill)?.Trim();
        string liquid = o.Prop(ObjectMarkers.PropLiquid)?.Trim();
        return new LiquidBasinSpec
        {
            Id = o.Id,
            Liquid = string.IsNullOrEmpty(liquid) ? Fableland.Data.LiquidNumbers.LavaId : liquid,
            X0 = o.X,
            X1 = o.X + Units.Px(width),
            BedY = o.Y,
            RimY = o.Y - Units.Px(depth),
            SpillTo = string.IsNullOrEmpty(spill) ? null : spill,
            SpillSide = side == "east" ? 1 : -1,
            Over = over.ToArray(),
            Fill = float.IsNaN(Metres(o, ObjectMarkers.PropFill)) ? 0f : Mathf.Clamp(Metres(o, ObjectMarkers.PropFill), 0f, 1f),
        };
    }

    private static float Metres(PlacedObject o, string key) =>
        float.TryParse(o.Prop(key), NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : float.NaN;

    /// <summary>The cells of whole solid ground a stream meets (a ramp is not one: the liquids have no slopes yet).</summary>
    public static LiquidTerrain TerrainOf(MapLayerData field)
    {
        var terrain = new LiquidTerrain(field.GridW, field.GridH, MapGrid.PixelsPerCell);
        if (field.Tiles == null) return terrain;
        foreach (PlacedTile tile in field.Tiles)
        {
            if (tile == null || !TileRegistry.TryGet(tile.DefId, out TileDef def) || def.Category != TileCategory.Ground || def.EffectArea != null)
                continue;
            for (int dy = 0; dy < def.FootprintH; dy++)
                for (int dx = 0; dx < def.FootprintW; dx++)
                    terrain.Set(tile.X + dx, tile.Y + dy, true);
        }
        return terrain;
    }
}
