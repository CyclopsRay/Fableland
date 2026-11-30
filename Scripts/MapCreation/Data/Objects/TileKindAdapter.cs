namespace Fableland.MapCreation.Data;

using System;
using System.Collections.Generic;

/// <summary>
/// MapObjects.gdd §12 — every existing <see cref="TileDef"/> as an object kind, so old art can be
/// placed freely at once: its art is the tile's own look (drawn through the tile pipeline, fitted
/// to its footprint and standing on its base, as in a format-3 map), its colliders are its effect
/// area, and its pivot is the middle of its footprint's base. A kind rigged in the studio that
/// `replaces` the tile id takes its place (<see cref="ObjectKindRegistry.TryGet"/>).
///
/// The effect area follows the tile's rules exactly (`MapCollision.BuildSpecs`), painted sub-cell
/// masks included — so an adapter collides as that tile does in a format-3 map. That painted store
/// lives in `user://` and does not ship: rig the kind to ship its collision (§11). Pure C#.
/// </summary>
public static class TileKindAdapter
{
    public static ObjectKind Create(TileDef def)
    {
        float cell = MapGrid.PixelsPerCell;
        float w = def.FootprintW * cell, h = def.FootprintH * cell;
        var pivot = new MapPoint(w * 0.5f, h);    // the middle of the footprint's base

        var kind = new ObjectKind
        {
            Id = def.Id,
            DisplayName = def.DisplayName ?? def.Id,
            Realm = string.IsNullOrEmpty(def.TileSet) ? TileSets.Core : def.TileSet,
            Category = CategoryOf(def.Category),
            AdapterTile = def,
            Colliders = new List<ColliderDef>(),
            Tags = new List<string> { "tile" },
        };

        string marker = MarkerOf(def.Category);
        if (marker != null)
        {
            kind.Marker = marker;
            // TilePlacement.Marker: the footprint's centre, a metre above its floor.
            kind.Sockets = new List<SocketDef> { new() { Name = ObjectMarkers.PointSocket, At = new[] { 0f, -Units.Px(1f) } } };
            return kind;
        }

        string role = RoleOf(def);
        if (role == null) return kind;

        foreach (ColliderDef shape in EffectShapes(def))
        {
            shape.Role = role;
            Shift(shape, pivot);
            if (role == ColliderRoles.Soft) shape.Tuning = def.Id;
            if (role == ColliderRoles.Hazard) shape.Scene = SceneOf(def);
            kind.Colliders.Add(shape);
        }
        return kind;
    }

    private static string CategoryOf(TileCategory c) => c switch
    {
        TileCategory.Ground => ObjectCategories.Structure,
        TileCategory.Platform => ObjectCategories.Platform,
        TileCategory.SoftVolume => ObjectCategories.Plant,
        TileCategory.Hazard => ObjectCategories.Hazard,
        TileCategory.Decoration => ObjectCategories.Decoration,
        TileCategory.Character or TileCategory.Respawn or TileCategory.EnemySpawn or TileCategory.LevelGoal => ObjectCategories.Marker,
        _ => ObjectCategories.Prop,
    };

    private static string MarkerOf(TileCategory c) => c switch
    {
        TileCategory.Character => ObjectMarkers.Spawn,
        TileCategory.Respawn => ObjectMarkers.Respawn,
        TileCategory.EnemySpawn => ObjectMarkers.Nest,
        TileCategory.LevelGoal => ObjectMarkers.Goal,
        _ => null,
    };

    /// <summary>The collider role of a tile category; null for one that builds nothing. An event
    /// trigger tile (the tsunami) is a map event in format 4 (§9), not an object.</summary>
    private static string RoleOf(TileDef def) => def.Category switch
    {
        TileCategory.Ground => ColliderRoles.Solid,
        TileCategory.Platform => ColliderRoles.OneWay,
        TileCategory.SoftVolume => ColliderRoles.Soft,
        TileCategory.Hazard when def.Props == null || !def.Props.ContainsKey(TileProps.SpawnHazard) => ColliderRoles.Hazard,
        _ => null,
    };

    private static string SceneOf(TileDef def) =>
        def.Props != null && def.Props.TryGetValue(TileProps.Scene, out string scene) ? scene : null;

    /// <summary>The tile's effect area in its footprint frame (px from the footprint's top-left), as
    /// collider geometry. A painted mask's on sub-cells are joined into one rect per row run.</summary>
    private static List<ColliderDef> EffectShapes(TileDef def)
    {
        float cell = MapGrid.PixelsPerCell;
        var shapes = new List<ColliderDef>();
        if (TileEffectStore.HasOverride(def.Id) || def.EffectArea?.Kind == ShapeDef.KindSubcellMask)
        {
            int[] masks = TileEffectStore.OpeningMasksFor(def);
            float sub = cell / ShapeDef.SubcellsPerAxis;
            int cols = def.FootprintW * ShapeDef.SubcellsPerAxis, rows = def.FootprintH * ShapeDef.SubcellsPerAxis;
            bool On(int col, int row)
            {
                int index = row / ShapeDef.SubcellsPerAxis * def.FootprintW + col / ShapeDef.SubcellsPerAxis;
                int bit = row % ShapeDef.SubcellsPerAxis * ShapeDef.SubcellsPerAxis + col % ShapeDef.SubcellsPerAxis;
                return index < masks.Length && (masks[index] & (1 << bit)) != 0;
            }
            for (int row = 0; row < rows; row++)
            {
                for (int col = 0; col < cols; col++)
                {
                    if (!On(col, row)) continue;
                    int start = col;
                    while (col + 1 < cols && On(col + 1, row)) col++;
                    float x0 = start * sub, x1 = (col + 1) * sub, y0 = row * sub;
                    shapes.Add(Rect(x0, y0, x1 - x0, sub));
                }
            }
            return shapes;
        }

        ShapeDef effect = def.EffectArea;
        if (effect == null)
        {
            shapes.Add(Rect(0f, 0f, def.FootprintW * cell, def.FootprintH * cell));
            return shapes;
        }
        switch (effect.Kind)
        {
            case ShapeDef.KindRect:
                shapes.Add(Rect(effect.OffsetX, effect.OffsetY, effect.W, effect.H));
                break;
            case ShapeDef.KindCircle:
                shapes.Add(new ColliderDef { Shape = ColliderShapes.Circle, Center = new[] { effect.OffsetX, effect.OffsetY }, Radius = Math.Max(effect.Radius, 1f) });
                break;
            case ShapeDef.KindPolygon when effect.Points is { Length: >= 6 }:
            {
                var points = new float[effect.Points.Length / 2][];
                for (int i = 0; i < points.Length; i++) points[i] = new[] { effect.Points[i * 2], effect.Points[i * 2 + 1] };
                shapes.Add(new ColliderDef { Shape = ColliderShapes.Polygon, Points = points });
                break;
            }
            default:
                shapes.Add(Rect(0f, 0f, def.FootprintW * cell, def.FootprintH * cell));
                break;
        }
        return shapes;
    }

    private static ColliderDef Rect(float x, float y, float w, float h) =>
        new() { Shape = ColliderShapes.Rect, Center = new[] { x + w * 0.5f, y + h * 0.5f }, Size = new[] { w, h } };

    /// <summary>Moves a footprint-frame shape into the pivot frame.</summary>
    private static void Shift(ColliderDef c, MapPoint pivot)
    {
        if (c.Center != null) c.Center = new[] { c.Center[0] - pivot.X, c.Center[1] - pivot.Y };
        if (c.Points != null)
            for (int i = 0; i < c.Points.Length; i++)
                c.Points[i] = new[] { c.Points[i][0] - pivot.X, c.Points[i][1] - pivot.Y };
    }
}
