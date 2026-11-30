namespace Fableland.MapCreation.Data;

using System;
using System.Collections.Generic;

/// <summary>What the engine builds: the five forms every authored geometry comes down to.</summary>
public enum SampledForm
{
    Polygon,    // closed, simple, concave allowed (decomposed into convex pieces at build)
    Polyline,   // open chain: one segment shape per segment
    Circle,
    Rect,       // axis-aligned in its frame (a turned rect is a polygon)
    Capsule,    // upright in its frame (a turned capsule is a polygon)
}

/// <summary>
/// One collider after sampling (MapObjects.gdd §4): role, tags and an engine form, in the frame
/// the collider was authored in. Immutable; <see cref="Flipped"/> and <see cref="Transformed"/>
/// give new ones. The editor, the Playtest, the arena and the checks all build from these, so a
/// curve is the same polyline everywhere.
/// </summary>
public sealed class SampledCollider
{
    public ColliderDef Source { get; init; }
    public string Role { get; init; }
    public IReadOnlyList<string> Tags { get; init; } = Array.Empty<string>();
    public SampledForm Form { get; init; }
    public MapPoint[] Points { get; init; } = Array.Empty<MapPoint>();
    public MapPoint Center { get; init; }
    public float Radius { get; init; }
    public float Width { get; init; }
    public float Height { get; init; }

    public bool HasTag(string tag)
    {
        foreach (string t in Tags) if (t == tag) return true;
        return false;
    }

    /// <summary>Mirrored across the frame's y axis (x → −x). A polygon keeps its winding (its
    /// points are reversed as they are mirrored), as <see cref="EffectAreaTransform"/> does.</summary>
    public SampledCollider Flipped()
    {
        var points = new MapPoint[Points.Length];
        for (int i = 0; i < Points.Length; i++)
        {
            int from = Form == SampledForm.Polygon ? Points.Length - 1 - i : i;
            points[i] = new MapPoint(-Points[from].X, Points[from].Y);
        }
        return With(points, new MapPoint(-Center.X, Center.Y));
    }

    /// <summary>Moved by <paramref name="rotationDeg"/> about the frame's origin, then by
    /// <paramref name="offset"/>. A rect or capsule turned off its axis becomes a polygon.</summary>
    public SampledCollider Transformed(float rotationDeg, MapPoint offset)
    {
        if (rotationDeg != 0f && (Form == SampledForm.Rect || Form == SampledForm.Capsule))
            return AsPolygon().Transformed(rotationDeg, offset);
        var points = new MapPoint[Points.Length];
        for (int i = 0; i < Points.Length; i++) points[i] = Points[i].Rotated(rotationDeg) + offset;
        return With(points, Center.Rotated(rotationDeg) + offset);
    }

    /// <summary>The same area as a polygon (a rect's corners, a capsule's sampled outline).</summary>
    public SampledCollider AsPolygon() => Form switch
    {
        SampledForm.Rect => new SampledCollider
        {
            Source = Source, Role = Role, Tags = Tags, Form = SampledForm.Polygon,
            Points = ColliderSampling.RectCorners(Center, Width, Height, 0f),
        },
        SampledForm.Capsule => new SampledCollider
        {
            Source = Source, Role = Role, Tags = Tags, Form = SampledForm.Polygon,
            Points = ColliderSampling.CapsuleOutline(Center, Radius, Height, 0f),
        },
        SampledForm.Circle => new SampledCollider
        {
            Source = Source, Role = Role, Tags = Tags, Form = SampledForm.Polygon,
            Points = ColliderSampling.EllipseOutline(Center, Radius * 2f, Radius * 2f, 0f),
        },
        _ => this,
    };

    /// <summary>Points that show the collider: a polygon's or polyline's own, a circle's, rect's or
    /// capsule's outline. For drawing, bounds and picking.</summary>
    public MapPoint[] Outline() => Form switch
    {
        SampledForm.Circle => ColliderSampling.EllipseOutline(Center, Radius * 2f, Radius * 2f, 0f),
        SampledForm.Rect => ColliderSampling.RectCorners(Center, Width, Height, 0f),
        SampledForm.Capsule => ColliderSampling.CapsuleOutline(Center, Radius, Height, 0f),
        _ => Points,
    };

    /// <summary>True for forms with an inside.</summary>
    public bool IsClosed => Form != SampledForm.Polyline;

    private SampledCollider With(MapPoint[] points, MapPoint center) => new()
    {
        Source = Source, Role = Role, Tags = Tags, Form = Form, Points = points, Center = center,
        Radius = Radius, Width = Width, Height = Height,
    };
}

/// <summary>
/// MapObjects.gdd §4 — every authored geometry becomes a <see cref="SampledCollider"/> by ONE
/// rule, at load: a curve is split into segments of at most <see cref="MaxSegmentPx"/> px OR at
/// most <see cref="MaxTurnDeg"/>° of turn — whichever needs fewer — spaced evenly along its
/// parameter. Godot has no curve colliders; sampling once, by one rule, keeps the editor, the
/// Playtest, the arena and the checks identical (Decisions log, 2026-11-30). Pure C#.
/// </summary>
public static class ColliderSampling
{
    public const float MaxSegmentPx = 8f;
    public const float MaxTurnDeg = 6f;

    /// <summary>§14: the most vertices an authored polygon may have.</summary>
    public const int MaxPolygonVertices = 64;

    /// <summary>Samples one collider. <paramref name="role"/> overrides the def's own (a greybox
    /// instance's geometry takes its kind's role). Returns null with a reason when the geometry
    /// is not well-formed (§13): the caller reports it and builds nothing for it.</summary>
    public static SampledCollider Sample(ColliderDef def, string role, out string error)
    {
        error = null;
        if (def == null) { error = "missing collider"; return null; }
        role ??= def.Role;
        if (!ColliderRoles.IsKnown(role)) { error = $"unknown role '{role}'"; return null; }
        IReadOnlyList<string> tags = def.Tags != null ? def.Tags.ToArray() : Array.Empty<string>();

        SampledCollider Make(SampledForm form, MapPoint[] points = null, MapPoint center = default,
            float radius = 0f, float width = 0f, float height = 0f) => new()
        {
            Source = def, Role = role, Tags = tags, Form = form, Points = points ?? Array.Empty<MapPoint>(),
            Center = center, Radius = radius, Width = width, Height = height,
        };

        SampledCollider result;
        switch (def.Shape)
        {
            case ColliderShapes.Polygon:
            {
                MapPoint[] pts = PointsOf(def.Points);
                if (pts.Length < 3) { error = "a polygon needs three points"; return null; }
                if (pts.Length > MaxPolygonVertices) { error = $"a polygon has {pts.Length} points; at most {MaxPolygonVertices}"; return null; }
                result = Make(SampledForm.Polygon, pts);
                break;
            }
            case ColliderShapes.Polyline:
            {
                MapPoint[] pts = PointsOf(def.Points);
                if (pts.Length < 2) { error = "a polyline needs two points"; return null; }
                for (int i = 1; i < pts.Length; i++)
                    if (pts[i].DistanceTo(pts[i - 1]) < 0.5f) { error = $"a polyline repeats point {i}"; return null; }
                result = Make(SampledForm.Polyline, pts);
                break;
            }
            case ColliderShapes.Circle:
                if (def.Radius <= 0f) { error = "a circle needs a radius"; return null; }
                result = Make(SampledForm.Circle, center: Pt(def.Center), radius: def.Radius);
                break;
            case ColliderShapes.Rect:
            {
                (float w, float h) = Pair(def.Size);
                if (w <= 0f || h <= 0f) { error = "a rect needs a size"; return null; }
                MapPoint c = Pt(def.Center);
                result = def.Angle == 0f
                    ? Make(SampledForm.Rect, center: c, width: w, height: h)
                    : Make(SampledForm.Polygon, RectCorners(c, w, h, def.Angle));
                break;
            }
            case ColliderShapes.Capsule:
            {
                if (def.Radius <= 0f || def.Height < def.Radius * 2f) { error = "a capsule needs a radius and a height of at least two radii"; return null; }
                MapPoint c = Pt(def.Center);
                result = def.Angle == 0f
                    ? Make(SampledForm.Capsule, center: c, radius: def.Radius, height: def.Height)
                    : Make(SampledForm.Polygon, CapsuleOutline(c, def.Radius, def.Height, def.Angle));
                break;
            }
            case ColliderShapes.Ellipse:
            {
                (float w, float h) = Pair(def.Size);
                if (w <= 0f || h <= 0f) { error = "an ellipse needs a size"; return null; }
                result = Make(SampledForm.Polygon, EllipseOutline(Pt(def.Center), w, h, def.Angle));
                break;
            }
            case ColliderShapes.Arc:
                result = SampleArc(def, Make, out error);
                break;
            case ColliderShapes.Bezier:
                result = SampleBezier(def, Make, out error);
                break;
            case ColliderShapes.Function:
                result = SampleFunction(def, Make, out error);
                break;
            default:
                error = $"unknown shape '{def.Shape}'";
                return null;
        }
        if (result == null) return null;

        if (result.Form == SampledForm.Polygon)
        {
            if (!MapGeometry.IsSimple(result.Points)) { error = "the polygon crosses itself"; return null; }
            if (MathF.Abs(MapGeometry.SignedArea(result.Points)) < 1f) { error = "the polygon has no area"; return null; }
        }
        if (ColliderRoles.NeedsArea(role) && !result.IsClosed)
        {
            error = $"a {role} collider needs an inside, not an open {def.Shape}";
            return null;
        }
        return result;
    }

    /// <summary>How many even steps a curve of this length and turn is cut into (the one rule).</summary>
    public static int SegmentsFor(float lengthPx, float turnDeg)
    {
        int byLength = (int)MathF.Ceiling(lengthPx / MaxSegmentPx);
        int byTurn = (int)MathF.Ceiling(MathF.Abs(turnDeg) / MaxTurnDeg);
        return Math.Max(1, Math.Min(byLength, byTurn));
    }

    private static SampledCollider SampleArc(ColliderDef def, Func<SampledForm, MapPoint[], MapPoint, float, float, float, SampledCollider> make,
        out string error)
    {
        error = null;
        float sweep = def.EndDeg - def.StartDeg;
        if (def.Radius <= 0f) { error = "an arc needs a radius"; return null; }
        if (sweep == 0f || MathF.Abs(sweep) > 360f) { error = "an arc needs a sweep of up to 360°"; return null; }
        if (def.Thickness < 0f || def.Thickness >= def.Radius) { error = "an arc's thickness must be under its radius"; return null; }
        MapPoint c = Pt(def.Center);
        MapPoint[] outer = ArcPoints(c, def.Radius, def.StartDeg, def.EndDeg);
        if (def.Filled)
        {
            if (MathF.Abs(sweep) >= 360f) return make(SampledForm.Polygon, Drop(outer, 1), default, 0f, 0f, 0f);
            var pie = new List<MapPoint>(outer) { c };
            return make(SampledForm.Polygon, pie.ToArray(), default, 0f, 0f, 0f);
        }
        if (def.Thickness > 0f)
        {
            if (MathF.Abs(sweep) >= 360f) { error = "a full-circle band is not one polygon; use two arcs"; return null; }
            MapPoint[] inner = ArcPoints(c, def.Radius - def.Thickness, def.StartDeg, def.EndDeg);
            var band = new List<MapPoint>(outer);
            for (int i = inner.Length - 1; i >= 0; i--) band.Add(inner[i]);
            return make(SampledForm.Polygon, band.ToArray(), default, 0f, 0f, 0f);
        }
        return make(SampledForm.Polyline, outer, default, 0f, 0f, 0f);
    }

    private static SampledCollider SampleBezier(ColliderDef def, Func<SampledForm, MapPoint[], MapPoint, float, float, float, SampledCollider> make,
        out string error)
    {
        error = null;
        MapPoint[] p = PointsOf(def.Points);
        if (p.Length < 4 || (p.Length - 1) % 3 != 0) { error = "a bezier needs 3n+1 points (anchor, handle, handle, anchor, …)"; return null; }
        var line = new List<MapPoint> { p[0] };
        for (int s = 0; s + 3 < p.Length; s += 3)
        {
            MapPoint a = p[s], b = p[s + 1], c = p[s + 2], d = p[s + 3];
            MapPoint Eval(float t)
            {
                float u = 1f - t;
                return a * (u * u * u) + b * (3f * u * u * t) + c * (3f * u * t * t) + d * (t * t * t);
            }
            (float length, float turn) = Measure(Dense(Eval, 64));
            int n = SegmentsFor(length, turn);
            for (int i = 1; i <= n; i++) line.Add(Eval(i / (float)n));
        }
        if (def.Closed)
        {
            if (line.Count > 1 && line[^1].DistanceTo(line[0]) < 0.5f) line.RemoveAt(line.Count - 1);
            if (line.Count < 3) { error = "a closed bezier needs an area"; return null; }
            return make(SampledForm.Polygon, line.ToArray(), default, 0f, 0f, 0f);
        }
        return make(SampledForm.Polyline, line.ToArray(), default, 0f, 0f, 0f);
    }

    private static SampledCollider SampleFunction(ColliderDef def, Func<SampledForm, MapPoint[], MapPoint, float, float, float, SampledCollider> make,
        out string error)
    {
        if (!ColliderExpression.TryParse(def.Expr, out ColliderExpression f, out error)) { error = "function: " + error; return null; }
        if (!(def.X1 > def.X0)) { error = "a function needs x1 > x0"; return null; }
        MapPoint Eval(float t)
        {
            float x = def.X0 + (def.X1 - def.X0) * t;
            return new MapPoint(x, f.Evaluate(x));
        }
        int denseSteps = Math.Clamp((int)MathF.Ceiling((def.X1 - def.X0) / 2f), 8, 4096);
        List<MapPoint> dense = Dense(Eval, denseSteps);
        foreach (MapPoint q in dense)
            if (!float.IsFinite(q.Y)) { error = $"the function is not finite at x = {q.X:0.#}"; return null; }
        (float length, float turn) = Measure(dense);
        int n = SegmentsFor(length, turn);
        var line = new List<MapPoint>(n + 3);
        for (int i = 0; i <= n; i++) line.Add(Eval(i / (float)n));
        if (def.FillTo is float floor)
        {
            line.Add(new MapPoint(def.X1, floor));
            line.Add(new MapPoint(def.X0, floor));
            return make(SampledForm.Polygon, line.ToArray(), default, 0f, 0f, 0f);
        }
        return make(SampledForm.Polyline, line.ToArray(), default, 0f, 0f, 0f);
    }

    private static List<MapPoint> Dense(Func<float, MapPoint> eval, int steps)
    {
        var points = new List<MapPoint>(steps + 1);
        for (int i = 0; i <= steps; i++) points.Add(eval(i / (float)steps));
        return points;
    }

    /// <summary>Length and total turn (degrees) of a dense polyline.</summary>
    private static (float Length, float Turn) Measure(IReadOnlyList<MapPoint> line)
    {
        float length = 0f, turn = 0f;
        float? previousHeading = null;
        for (int i = 1; i < line.Count; i++)
        {
            MapPoint d = line[i] - line[i - 1];
            float len = d.Length;
            length += len;
            if (len < 1e-4f) continue;
            float heading = MathF.Atan2(d.Y, d.X) * 180f / MathF.PI;
            if (previousHeading is float prev)
            {
                float delta = heading - prev;
                while (delta > 180f) delta -= 360f;
                while (delta < -180f) delta += 360f;
                turn += MathF.Abs(delta);
            }
            previousHeading = heading;
        }
        return (length, turn);
    }

    /// <summary>Points along a circle from <paramref name="startDeg"/> to <paramref name="endDeg"/>,
    /// both ends included, cut by the one rule.</summary>
    public static MapPoint[] ArcPoints(MapPoint center, float radius, float startDeg, float endDeg)
    {
        float sweep = endDeg - startDeg;
        int n = SegmentsFor(MathF.Abs(sweep) * MathF.PI / 180f * radius, sweep);
        var points = new MapPoint[n + 1];
        for (int i = 0; i <= n; i++)
        {
            double a = (startDeg + sweep * i / n) * Math.PI / 180.0;
            points[i] = new MapPoint(center.X + radius * (float)Math.Cos(a), center.Y + radius * (float)Math.Sin(a));
        }
        return points;
    }

    public static MapPoint[] RectCorners(MapPoint center, float w, float h, float angleDeg)
    {
        float hw = w * 0.5f, hh = h * 0.5f;
        MapPoint[] corners = { new(-hw, -hh), new(hw, -hh), new(hw, hh), new(-hw, hh) };
        for (int i = 0; i < corners.Length; i++) corners[i] = corners[i].Rotated(angleDeg) + center;
        return corners;
    }

    /// <summary>A closed ellipse outline (the last point is not repeated), at least 8 points.</summary>
    public static MapPoint[] EllipseOutline(MapPoint center, float w, float h, float angleDeg)
    {
        float rx = w * 0.5f, ry = h * 0.5f;
        float perimeter = MathF.PI * (3f * (rx + ry) - MathF.Sqrt((3f * rx + ry) * (rx + 3f * ry)));
        int n = Math.Max(8, SegmentsFor(perimeter, 360f));
        var points = new MapPoint[n];
        for (int i = 0; i < n; i++)
        {
            double a = 2.0 * Math.PI * i / n;
            points[i] = new MapPoint(rx * (float)Math.Cos(a), ry * (float)Math.Sin(a)).Rotated(angleDeg) + center;
        }
        return points;
    }

    /// <summary>An upright capsule's outline (height includes the caps), turned by <paramref name="angleDeg"/>.</summary>
    public static MapPoint[] CapsuleOutline(MapPoint center, float radius, float height, float angleDeg)
    {
        float half = MathF.Max(0f, height * 0.5f - radius);
        var points = new List<MapPoint>();
        foreach (MapPoint p in ArcPoints(new MapPoint(0f, -half), radius, 180f, 360f)) points.Add(p);   // top cap, left to right
        foreach (MapPoint p in ArcPoints(new MapPoint(0f, half), radius, 0f, 180f)) points.Add(p);      // bottom cap, right to left
        var result = new MapPoint[points.Count];
        for (int i = 0; i < points.Count; i++) result[i] = points[i].Rotated(angleDeg) + center;
        return result;
    }

    private static MapPoint[] Drop(MapPoint[] points, int fromEnd)
    {
        var result = new MapPoint[Math.Max(0, points.Length - fromEnd)];
        Array.Copy(points, result, result.Length);
        return result;
    }

    public static MapPoint[] PointsOf(float[][] raw)
    {
        if (raw == null) return Array.Empty<MapPoint>();
        var points = new List<MapPoint>(raw.Length);
        foreach (float[] p in raw)
            if (p is { Length: >= 2 }) points.Add(new MapPoint(p[0], p[1]));
        return points.ToArray();
    }

    private static MapPoint Pt(float[] raw) => raw is { Length: >= 2 } ? new MapPoint(raw[0], raw[1]) : MapPoint.Zero;

    private static (float, float) Pair(float[] raw) => raw is { Length: >= 2 } ? (raw[0], raw[1]) : (0f, 0f);

    /// <summary>Headless guard: every geometry samples, the rule is the rule, flips and turns are exact.</summary>
    public static List<string> SelfTest()
    {
        var failures = new List<string>();
        void Check(bool ok, string what) { if (!ok) failures.Add(what); }
        static bool Near(float a, float b, float eps = 0.01f) => MathF.Abs(a - b) <= eps;

        SampledCollider S(ColliderDef d)
        {
            SampledCollider s = Sample(d, null, out string err);
            if (s == null) failures.Add($"{d.Shape}: {err}");
            return s;
        }

        // The rule: a half circle of radius 4 m is 30 six-degree steps, not 101 eight-pixel ones.
        Check(SegmentsFor(MathF.PI * 256f, 180f) == 30, "a 4 m dome must be cut into 30 six-degree steps");
        Check(SegmentsFor(40f, 2f) == 1, "a short gentle curve is one segment");
        Check(SegmentsFor(16f, 180f) == 2, "a tight 16 px curve is two eight-pixel segments");

        var dome = S(new ColliderDef { Role = ColliderRoles.Solid, Shape = ColliderShapes.Arc, Center = new[] { 0f, 0f }, Radius = 256f, StartDeg = 180f, EndDeg = 360f, Filled = true });
        Check(dome is { Form: SampledForm.Polygon } && dome.Points.Length == 32, "a filled half arc is its 31 rim points and its centre");
        var rim = S(new ColliderDef { Role = ColliderRoles.Solid, Shape = ColliderShapes.Arc, Center = new[] { 0f, 0f }, Radius = 128f, StartDeg = 180f, EndDeg = 360f, Thickness = 16f });
        Check(rim is { Form: SampledForm.Polygon }, "an arc with a thickness is a band polygon");
        var rope = S(new ColliderDef { Role = ColliderRoles.OneWay, Shape = ColliderShapes.Arc, Center = new[] { 0f, -200f }, Radius = 220f, StartDeg = 60f, EndDeg = 120f });
        Check(rope is { Form: SampledForm.Polyline } && rope.Points.Length == 11, "a 60° sag is ten six-degree steps");

        var wave = S(new ColliderDef { Role = ColliderRoles.OneWay, Shape = ColliderShapes.Function, Expr = "-16*sin(x/64*pi)", X0 = -256f, X1 = 256f });
        Check(wave is { Form: SampledForm.Polyline } && Near(wave.Points[0].X, -256f) && Near(wave.Points[^1].X, 256f), "a function is sampled across [x0, x1]");
        var again = S(new ColliderDef { Role = ColliderRoles.OneWay, Shape = ColliderShapes.Function, Expr = "-16*sin(x/64*pi)", X0 = -256f, X1 = 256f });
        Check(wave != null && again != null && wave.Points.Length == again.Points.Length, "sampling the same curve twice must give the same polyline");
        var hill = S(new ColliderDef { Role = ColliderRoles.Solid, Shape = ColliderShapes.Function, Expr = "-64 + abs(x)/4", X0 = -128f, X1 = 128f, FillTo = 0f });
        Check(hill is { Form: SampledForm.Polygon }, "a function with fillTo is a polygon");
        Check(!ColliderExpression.TryParse("system(1)", out _, out _), "an expression must not call what is not whitelisted");
        Check(ColliderExpression.TryParse("pow(x,2)/64 - max(x, 0)", out ColliderExpression e, out _) && Near(e.Evaluate(8f), 1f - 8f),
            "pow, max and the operators evaluate");

        var awning = S(new ColliderDef { Role = ColliderRoles.OneWay, Shape = ColliderShapes.Bezier,
            Points = new[] { new[] { -128f, 0f }, new[] { -64f, -40f }, new[] { 64f, -40f }, new[] { 128f, 0f } } });
        Check(awning is { Form: SampledForm.Polyline } && awning.Points.Length >= 3 && Near(awning.Points[^1].X, 128f), "a bezier is sampled to its end anchor");

        var concave = S(new ColliderDef { Role = ColliderRoles.Solid, Shape = ColliderShapes.Polygon,
            Points = new[] { new[] { 0f, 0f }, new[] { 64f, 0f }, new[] { 64f, -64f }, new[] { 32f, -16f }, new[] { 0f, -64f } } });
        Check(concave is { Form: SampledForm.Polygon }, "a concave polygon is allowed");
        Check(Sample(new ColliderDef { Role = ColliderRoles.Solid, Shape = ColliderShapes.Polygon,
            Points = new[] { new[] { 0f, 0f }, new[] { 64f, -64f }, new[] { 64f, 0f }, new[] { 0f, -64f } } }, null, out _) == null,
            "a bow-tie polygon must be refused");
        Check(Sample(new ColliderDef { Role = ColliderRoles.Soft, Shape = ColliderShapes.Polyline,
            Points = new[] { new[] { 0f, 0f }, new[] { 64f, 0f } } }, null, out _) == null, "a soft line has no inside and must be refused");
        Check(Sample(new ColliderDef { Role = "floaty", Shape = ColliderShapes.Circle, Radius = 4f }, null, out _) == null, "an unknown role must be refused");

        var box = S(new ColliderDef { Role = ColliderRoles.Solid, Shape = ColliderShapes.Rect, Center = new[] { 10f, -32f }, Size = new[] { 64f, 64f } });
        SampledCollider flipped = box?.Flipped();
        Check(flipped != null && Near(flipped.Center.X, -10f) && flipped.Form == SampledForm.Rect, "a flip mirrors a rect's centre");
        SampledCollider turned = box?.Transformed(90f, new MapPoint(100f, 0f));
        Check(turned is { Form: SampledForm.Polygon } && turned.Points.Length == 4, "a turned rect becomes a polygon");
        if (turned != null)
        {
            (float minX, float minY, float maxX, float maxY) = MapGeometry.Bounds(turned.Points);
            Check(Near(minX, 100f) && Near(maxX, 164f) && Near(minY, -22f) && Near(maxY, 42f), "a quarter turn is clockwise on screen, about the pivot");
        }
        SampledCollider mirrored = concave?.Flipped();
        Check(mirrored != null && MathF.Sign(MapGeometry.SignedArea(mirrored.Points)) == MathF.Sign(MapGeometry.SignedArea(concave.Points)),
            "a flip must keep a polygon's winding");
        return failures;
    }
}
