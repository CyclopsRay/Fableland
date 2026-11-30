namespace Fableland.MapCreation.Data;

using System;
using System.Collections.Generic;
using System.Text.Json;

/// <summary>
/// MapObjects.gdd §10 — the editor's object arithmetic, kept pure so it is checked headless:
/// snapping, dropping an object onto the surface below it, picking by collider, copying.
/// </summary>
public static class ObjectEditing
{
    /// <summary>Snap steps in px: off · 1 px · ¼ m · ½ m · 1 m (§10).</summary>
    public static readonly float[] SnapSteps = { 0f, 1f, MapGrid.PixelsPerCell / 4f, MapGrid.PixelsPerCell / 2f, MapGrid.PixelsPerCell };
    public static readonly string[] SnapNames = { "off", "1 px", "¼ m", "½ m", "1 m" };

    public static float Snap(float value, int snapIndex)
    {
        float step = SnapSteps[Math.Clamp(snapIndex, 0, SnapSteps.Length - 1)];
        return step <= 0f ? MathF.Round(value * 100f) / 100f : MathF.Round(value / step) * step;
    }

    public static MapPoint Snap(MapPoint p, int snapIndex) => new(Snap(p.X, snapIndex), Snap(p.Y, snapIndex));

    /// <summary>A deep copy (through the map file's own serializer, so no field can be forgotten).</summary>
    public static PlacedObject Clone(PlacedObject o) =>
        JsonSerializer.Deserialize<PlacedObject>(JsonSerializer.Serialize(o));

    public static List<PlacedObject> CloneAll(IEnumerable<PlacedObject> objects)
    {
        var list = new List<PlacedObject>();
        if (objects != null) foreach (PlacedObject o in objects) list.Add(Clone(o));
        return list;
    }

    /// <summary>A fresh id not used on the layer.</summary>
    public static string NewId(MapLayerData layer)
    {
        var used = new HashSet<string>(StringComparer.Ordinal);
        if (layer?.Objects != null) foreach (PlacedObject o in layer.Objects) used.Add(o.Id);
        return MapObjectValidation.NextFreeId(used);
    }

    /// <summary>
    /// "Drop to surface" (§10, Shift while placing or moving): the y where an object's pivot — its
    /// base — first meets something to stand on below <paramref name="from"/> at x = from.X: a
    /// solid or one-way collider of another object on the layer, or the top of a solid tile cell.
    /// Null when nothing is below.
    /// </summary>
    public static float? SurfaceBelow(MapLayerData layer, MapPoint from, ICollection<PlacedObject> ignore = null)
    {
        float? best = null;
        void Consider(float y)
        {
            if (y >= from.Y - 0.5f && (best == null || y < best)) best = y;
        }

        if (layer?.Objects != null)
        {
            Dictionary<string, PlacedObject> index = ObjectPlacement.Index(layer);
            foreach (PlacedObject o in layer.Objects)
            {
                if (o == null || (ignore != null && ignore.Contains(o)) || !ObjectKindRegistry.TryGet(o.Kind, out ObjectKind kind)) continue;
                foreach ((SampledCollider c, _) in ObjectPlacement.WorldColliders(o, kind, index))
                {
                    if (!ColliderRoles.IsStandable(c.Role)) continue;
                    MapPoint[] outline = c.Outline();
                    int n = outline.Length;
                    int edges = c.IsClosed ? n : n - 1;
                    for (int i = 0; i < edges; i++)
                    {
                        MapPoint a = outline[i], b = outline[(i + 1) % n];
                        if (from.X < MathF.Min(a.X, b.X) || from.X > MathF.Max(a.X, b.X) || MathF.Abs(b.X - a.X) < 1e-4f) continue;
                        Consider(a.Y + (b.Y - a.Y) * (from.X - a.X) / (b.X - a.X));
                    }
                }
            }
        }

        if (layer?.Tiles != null)
        {
            float cell = MapGrid.PixelsPerCell;
            int column = (int)MathF.Floor(from.X / cell);
            foreach (PlacedTile t in layer.Tiles)
            {
                if (t == null || !TileRegistry.TryGet(t.DefId, out TileDef def)) continue;
                if (def.Category != TileCategory.Ground && def.Category != TileCategory.Platform) continue;
                if (column < t.X || column >= t.X + def.FootprintW) continue;
                (float _, float top) = TilePlacement.Origin(t, def);
                Consider(top);
            }
        }
        return best;
    }

    /// <summary>The objects whose colliders contain <paramref name="p"/> (or pass within
    /// <paramref name="slop"/> px of a line), topmost first (reverse list order). For picking with
    /// the collider overlay on; with it off the editor picks by opaque art.</summary>
    public static List<PlacedObject> PickByCollider(MapLayerData layer, MapPoint p, float slop)
    {
        var hits = new List<PlacedObject>();
        if (layer?.Objects == null) return hits;
        Dictionary<string, PlacedObject> index = ObjectPlacement.Index(layer);
        for (int i = layer.Objects.Count - 1; i >= 0; i--)
        {
            PlacedObject o = layer.Objects[i];
            if (o == null || !ObjectKindRegistry.TryGet(o.Kind, out ObjectKind kind)) continue;
            bool hit = false;
            if (kind.IsMarker)
                hit = ObjectPlacement.MarkerPoint(o, kind, index).DistanceTo(p) <= MapGrid.PixelsPerCell * 0.6f ||
                      ObjectPlacement.FrameOf(o, index).Origin.DistanceTo(p) <= slop * 2f;
            foreach ((SampledCollider c, _) in ObjectPlacement.WorldColliders(o, kind, index))
            {
                if (hit) break;
                MapPoint[] outline = c.Outline();
                if (c.IsClosed && outline.Length >= 3 && MapGeometry.Contains(outline, p)) hit = true;
                for (int k = 1; k < outline.Length + (c.IsClosed ? 1 : 0) && !hit; k++)
                    hit = MapGeometry.DistanceToSegment(p, outline[k - 1], outline[k % outline.Length]) <= slop;
            }
            if (hit) hits.Add(o);
        }
        return hits;
    }

    /// <summary>Headless guard for snapping and the surface finder.</summary>
    public static List<string> SelfTest()
    {
        var failures = new List<string>();
        void Check(bool ok, string what) { if (!ok) failures.Add(what); }

        Check(Snap(37.4f, 1) == 37f && Snap(37.4f, 2) == 32f && Snap(50f, 3) == 64f && Snap(100f, 4) == 128f && Snap(37.456f, 0) == 37.46f,
            "snap steps are off · 1 px · ¼ m · ½ m · 1 m");

        var layer = new MapLayerData { GridW = 20, GridH = 10, Objects = new List<PlacedObject>() };
        layer.Tiles.Add(new PlacedTile { DefId = "ground.stone", X = 4, Y = 8 });
        Check(SurfaceBelow(layer, new MapPoint(4.5f * 64f, 100f)) == 8 * 64f, "a ground tile's top is a surface");
        Check(SurfaceBelow(layer, new MapPoint(9.5f * 64f, 100f)) == null, "nothing below is no surface");

        if (ObjectKindRegistry.TryGet("core.grey_oneway", out _))
        {
            layer.Objects.Add(new PlacedObject { Id = "o1", Kind = "core.grey_oneway", X = 4.5f * 64f, Y = 300f });
            Check(SurfaceBelow(layer, new MapPoint(4.5f * 64f, 100f)) == 300f, "a one-way plank above the ground is the first surface");
            Check(SurfaceBelow(layer, new MapPoint(4.5f * 64f, 400f)) == 8 * 64f, "below the plank the ground is");
            Check(PickByCollider(layer, new MapPoint(4.5f * 64f + 20f, 302f), 6f).Count == 1, "a plank is picked within its slop");
        }
        return failures;
    }
}
