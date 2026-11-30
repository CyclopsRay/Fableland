namespace Fableland.MapCreation.Data;

using System;
using System.Collections.Generic;

/// <summary>A point in map pixels (x right, y down). The data layer's own vector: no Godot here.</summary>
public readonly record struct MapPoint(float X, float Y)
{
    public static readonly MapPoint Zero = new(0f, 0f);

    public static MapPoint operator +(MapPoint a, MapPoint b) => new(a.X + b.X, a.Y + b.Y);
    public static MapPoint operator -(MapPoint a, MapPoint b) => new(a.X - b.X, a.Y - b.Y);
    public static MapPoint operator *(MapPoint a, float k) => new(a.X * k, a.Y * k);

    public float Length => MathF.Sqrt(X * X + Y * Y);
    public float DistanceTo(MapPoint other) => (this - other).Length;

    /// <summary>Turned by <paramref name="degrees"/>, clockwise on screen (y down) — Godot's sense.</summary>
    public MapPoint Rotated(float degrees)
    {
        if (degrees == 0f) return this;
        double r = degrees * Math.PI / 180.0;
        float c = (float)Math.Cos(r), s = (float)Math.Sin(r);
        return new MapPoint(X * c - Y * s, X * s + Y * c);
    }

    public override string ToString() => $"({X:0.##}, {Y:0.##})";
}

/// <summary>Small exact geometry the sampler, the checks and the placement need. Pure C#.</summary>
public static class MapGeometry
{
    /// <summary>Signed area (positive = clockwise on screen, y down).</summary>
    public static float SignedArea(IReadOnlyList<MapPoint> polygon)
    {
        double sum = 0;
        for (int i = 0; i < polygon.Count; i++)
        {
            MapPoint a = polygon[i], b = polygon[(i + 1) % polygon.Count];
            sum += (double)a.X * b.Y - (double)b.X * a.Y;
        }
        return (float)(sum * 0.5);
    }

    /// <summary>True when no two non-adjacent edges of the closed polygon touch or cross.</summary>
    public static bool IsSimple(IReadOnlyList<MapPoint> polygon)
    {
        int n = polygon.Count;
        if (n < 3) return false;
        for (int i = 0; i < n; i++)
        {
            MapPoint a1 = polygon[i], a2 = polygon[(i + 1) % n];
            if (a1.DistanceTo(a2) < 0.01f) return false;      // a repeated point
            for (int j = i + 1; j < n; j++)
            {
                if (j == i || (j + 1) % n == i || (i + 1) % n == j) continue;   // neighbours share a point
                if (SegmentsTouch(a1, a2, polygon[j], polygon[(j + 1) % n])) return false;
            }
        }
        return true;
    }

    /// <summary>True when two segments share at least one point.</summary>
    public static bool SegmentsTouch(MapPoint p1, MapPoint p2, MapPoint q1, MapPoint q2)
    {
        float d1 = Cross(q1, q2, p1), d2 = Cross(q1, q2, p2), d3 = Cross(p1, p2, q1), d4 = Cross(p1, p2, q2);
        if (((d1 > 0 && d2 < 0) || (d1 < 0 && d2 > 0)) && ((d3 > 0 && d4 < 0) || (d3 < 0 && d4 > 0))) return true;
        const float eps = 1e-4f;
        return (MathF.Abs(d1) < eps && OnSegment(q1, q2, p1)) || (MathF.Abs(d2) < eps && OnSegment(q1, q2, p2)) ||
               (MathF.Abs(d3) < eps && OnSegment(p1, p2, q1)) || (MathF.Abs(d4) < eps && OnSegment(p1, p2, q2));
    }

    private static float Cross(MapPoint a, MapPoint b, MapPoint c) => (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);

    private static bool OnSegment(MapPoint a, MapPoint b, MapPoint p) =>
        p.X >= MathF.Min(a.X, b.X) - 1e-4f && p.X <= MathF.Max(a.X, b.X) + 1e-4f &&
        p.Y >= MathF.Min(a.Y, b.Y) - 1e-4f && p.Y <= MathF.Max(a.Y, b.Y) + 1e-4f;

    /// <summary>Is <paramref name="p"/> inside the closed polygon (even-odd)?</summary>
    public static bool Contains(IReadOnlyList<MapPoint> polygon, MapPoint p)
    {
        bool inside = false;
        for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
        {
            MapPoint a = polygon[i], b = polygon[j];
            if ((a.Y > p.Y) != (b.Y > p.Y) && p.X < (b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y) + a.X) inside = !inside;
        }
        return inside;
    }

    /// <summary>The slope of a segment against the horizontal, in degrees, 0..90.</summary>
    public static float SlopeDegrees(MapPoint a, MapPoint b)
    {
        float dx = MathF.Abs(b.X - a.X), dy = MathF.Abs(b.Y - a.Y);
        return dx < 1e-6f ? 90f : MathF.Atan(dy / dx) * 180f / MathF.PI;
    }

    /// <summary>Douglas–Peucker: the fewest points within <paramref name="tolerance"/> px of the
    /// line. The ends are kept. (The studio's Trace and Top edge use it, as does objectkit.py.)</summary>
    public static List<MapPoint> Simplify(IReadOnlyList<MapPoint> line, float tolerance)
    {
        var result = new List<MapPoint>();
        if (line == null || line.Count == 0) return result;
        if (line.Count < 3) { result.AddRange(line); return result; }
        var keep = new bool[line.Count];
        keep[0] = keep[line.Count - 1] = true;
        var stack = new Stack<(int, int)>();
        stack.Push((0, line.Count - 1));
        while (stack.Count > 0)
        {
            (int first, int last) = stack.Pop();
            float worst = -1f;
            int at = -1;
            for (int i = first + 1; i < last; i++)
            {
                float d = DistanceToSegment(line[i], line[first], line[last]);
                if (d > worst) { worst = d; at = i; }
            }
            if (at >= 0 && worst > tolerance)
            {
                keep[at] = true;
                stack.Push((first, at));
                stack.Push((at, last));
            }
        }
        for (int i = 0; i < line.Count; i++) if (keep[i]) result.Add(line[i]);
        return result;
    }

    public static float DistanceToSegment(MapPoint p, MapPoint a, MapPoint b)
    {
        MapPoint ab = b - a;
        float len2 = ab.X * ab.X + ab.Y * ab.Y;
        if (len2 < 1e-9f) return p.DistanceTo(a);
        float t = Math.Clamp(((p.X - a.X) * ab.X + (p.Y - a.Y) * ab.Y) / len2, 0f, 1f);
        return p.DistanceTo(a + ab * t);
    }

    /// <summary>Axis-aligned bounds of a point set: (minX, minY, maxX, maxY).</summary>
    public static (float MinX, float MinY, float MaxX, float MaxY) Bounds(IEnumerable<MapPoint> points)
    {
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        foreach (MapPoint p in points)
        {
            minX = MathF.Min(minX, p.X); minY = MathF.Min(minY, p.Y);
            maxX = MathF.Max(maxX, p.X); maxY = MathF.Max(maxY, p.Y);
        }
        return (minX, minY, maxX, maxY);
    }
}
