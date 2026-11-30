namespace Fableland.MapCreation.Data;

using System;
using System.Collections.Generic;

/// <summary>
/// MapObjects.gdd §11 "From the art" — Top edge and Trace over a sprite's alpha, the C# twin of
/// `Tools/map_objects/objectkit.py` step for step (same scan order, same tie-breaks, doubles, the
/// same Douglas–Peucker and rounding), so the collider studio and the script write the same file
/// for the same picture and settings. Pure C#: the caller hands it the alpha bytes.
///
///   Top edge: column x of [x0, x1) gives (x + 0.5, top), top = the first row of [y0, y1) whose alpha
///   ≥ threshold; a column without one ends the line (or is skipped before it starts).
///   Trace: the outline of the largest opaque area on pixel corners, the opaque side on the right of
///   each step (clockwise on screen), simplified in two halves split at the point farthest from
///   the first.
/// </summary>
public static class ArtOutline
{
    public static List<(double X, double Y)> TopEdge(byte[] alpha, int w, int h, int x0, int x1, int y0, int y1,
        int threshold, double tolerance)
    {
        var line = new List<(double, double)>();
        for (int x = Math.Max(0, x0); x < Math.Min(w, x1); x++)
        {
            int top = -1;
            for (int y = Math.Max(0, y0); y < Math.Min(h, y1); y++)
                if (alpha[y * w + x] >= threshold) { top = y; break; }
            if (top < 0)
            {
                if (line.Count > 0) break;
                continue;
            }
            line.Add((x + 0.5, top));
        }
        return Simplify(line, tolerance);
    }

    public static List<(double X, double Y)> Trace(byte[] alpha, int w, int h, int threshold, double tolerance)
    {
        bool Solid(int x, int y) => x >= 0 && x < w && y >= 0 && y < h && alpha[y * w + x] >= threshold;
        var outEdges = new Dictionary<(int, int), List<(int, int)>>();
        void Edge((int, int) a, (int, int) b)
        {
            if (!outEdges.TryGetValue(a, out List<(int, int)> list)) outEdges[a] = list = new List<(int, int)>();
            list.Add(b);
        }
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            if (!Solid(x, y)) continue;
            if (!Solid(x, y - 1)) Edge((x, y), (x + 1, y));
            if (!Solid(x + 1, y)) Edge((x + 1, y), (x + 1, y + 1));
            if (!Solid(x, y + 1)) Edge((x + 1, y + 1), (x, y + 1));
            if (!Solid(x - 1, y)) Edge((x, y + 1), (x, y));
        }

        var starts = new List<(int X, int Y)>(outEdges.Keys);
        starts.Sort((a, b) => a.X != b.X ? a.X.CompareTo(b.X) : a.Y.CompareTo(b.Y));
        var used = new HashSet<((int, int), (int, int))>();
        List<(int, int)> best = null;
        double bestArea = -1;
        foreach ((int, int) start in starts)
        {
            foreach ((int, int) first in outEdges[start])
            {
                if (used.Contains((start, first))) continue;
                var loop = new List<(int, int)> { start };
                (int, int) a = start, b = first;
                while (!used.Contains((a, b)))
                {
                    used.Add((a, b));
                    if (b == start) break;
                    loop.Add(b);
                    (int, int)? next = null;
                    if (outEdges.TryGetValue(b, out List<(int, int)> outs))
                        foreach ((int, int) c in outs)
                            if (!used.Contains((b, c))) { next = c; break; }
                    if (next == null) break;
                    a = b;
                    b = next.Value;
                }
                if (loop.Count < 4) continue;
                double area = Math.Abs(Area(loop));
                if (area > bestArea) { bestArea = area; best = loop; }   // the first of equal largest, as max()
            }
        }
        if (best == null) return new List<(double, double)>();

        var pts = new List<(double X, double Y)>(best.Count);
        foreach ((int x, int y) in best) pts.Add((x, y));
        int far = 0;
        double farD = -1;
        for (int i = 0; i < pts.Count; i++)
        {
            double d = Hypot(pts[i].X - pts[0].X, pts[i].Y - pts[0].Y);
            if (d > farD) { farD = d; far = i; }
        }
        List<(double, double)> half1 = Simplify(pts.GetRange(0, far + 1), tolerance);
        var tail = pts.GetRange(far, pts.Count - far);
        tail.Add(pts[0]);
        List<(double, double)> half2 = Simplify(tail, tolerance);
        var result = new List<(double, double)>(half1.GetRange(0, half1.Count - 1));
        result.AddRange(half2.GetRange(0, half2.Count - 1));
        return result;
    }

    /// <summary>Trace within the §14 budget: the tolerance rises in 0.5 px steps until the outline
    /// has at most <paramref name="maxPoints"/> points (objectkit.py's `trace` does the same).
    /// Returns the outline and the tolerance it took.</summary>
    public static (List<(double X, double Y)> Points, double Tolerance) TraceWithinBudget(byte[] alpha, int w, int h,
        int threshold, double tolerance, int maxPoints = ColliderSampling.MaxPolygonVertices)
    {
        double tol = tolerance;
        List<(double, double)> pts = Trace(alpha, w, h, threshold, tol);
        while (pts.Count > maxPoints && tol < 64.0)
        {
            tol += 0.5;
            pts = Trace(alpha, w, h, threshold, tol);
        }
        return (pts, tol);
    }

    /// <summary>Douglas–Peucker as objectkit.py's `simplify` (doubles; the ends are kept).</summary>
    public static List<(double X, double Y)> Simplify(List<(double X, double Y)> points, double tol)
    {
        if (points.Count < 3) return new List<(double, double)>(points);
        var keep = new bool[points.Count];
        keep[0] = keep[^1] = true;
        var stack = new Stack<(int, int)>();
        stack.Push((0, points.Count - 1));
        while (stack.Count > 0)
        {
            (int first, int last) = stack.Pop();
            double worst = -1;
            int at = -1;
            for (int i = first + 1; i < last; i++)
            {
                double d = SegDist(points[i], points[first], points[last]);
                if (d > worst) { worst = d; at = i; }
            }
            if (at >= 0 && worst > tol)
            {
                keep[at] = true;
                stack.Push((first, at));
                stack.Push((at, last));
            }
        }
        var result = new List<(double, double)>();
        for (int i = 0; i < points.Count; i++) if (keep[i]) result.Add(points[i]);
        return result;
    }

    private static double SegDist((double X, double Y) p, (double X, double Y) a, (double X, double Y) b)
    {
        double dx = b.X - a.X, dy = b.Y - a.Y, l2 = dx * dx + dy * dy;
        if (l2 < 1e-12) return Hypot(p.X - a.X, p.Y - a.Y);
        double t = Math.Max(0.0, Math.Min(1.0, ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / l2));
        return Hypot(p.X - (a.X + t * dx), p.Y - (a.Y + t * dy));
    }

    private static double Hypot(double x, double y) => Math.Sqrt(x * x + y * y);

    private static double Area(List<(int X, int Y)> loop)
    {
        double s = 0;
        for (int i = 0; i < loop.Count; i++)
        {
            (int x1, int y1) = loop[i];
            (int x2, int y2) = loop[(i + 1) % loop.Count];
            s += (double)x1 * y2 - (double)x2 * y1;
        }
        return s / 2.0;
    }

    /// <summary>Sprite pixels → the kind's frame (px from the pivot), rounded as objectkit's `num`.</summary>
    public static float[][] ToKindFrame(List<(double X, double Y)> points, double pivotX, double pivotY)
    {
        var result = new float[points.Count][];
        for (int i = 0; i < points.Count; i++)
            result[i] = new[] { (float)Math.Round(points[i].X - pivotX, 2), (float)Math.Round(points[i].Y - pivotY, 2) };
        return result;
    }

    /// <summary>The default pivot (§3): the middle of the opaque area's width, at the bottom of its
    /// last opaque row (objectkit's `default_pivot`, threshold 128).</summary>
    public static (double X, double Y) DefaultPivot(byte[] alpha, int w, int h, int threshold = 128)
    {
        int left = w, right = -1, bottom = -1;
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            if (alpha[y * w + x] < threshold) continue;
            left = Math.Min(left, x);
            right = Math.Max(right, x);
            bottom = Math.Max(bottom, y);
        }
        if (right < 0) return (w / 2.0, h);
        return ((left + right + 1) / 2.0, bottom + 1);
    }
}
