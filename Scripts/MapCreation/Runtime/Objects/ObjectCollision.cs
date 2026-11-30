namespace Fableland.MapCreation.Runtime;

using System.Collections.Generic;
using Godot;
using Fableland.MapCreation.Data;

/// <summary>
/// A sampled collider (MapObjects.gdd §4) → engine shapes, in the frame it is given in. A polygon
/// is cut into convex pieces (<c>Geometry2D.DecomposePolygonInConvex</c> — what a
/// CollisionPolygon2D does inside, done here so soft volumes and hazards can take the pieces too);
/// a polyline is one segment per segment; circles, rects and capsules are themselves.
/// </summary>
public static class ObjectCollision
{
    public static List<MapCollisionSpec> Specs(SampledCollider c)
    {
        var specs = new List<MapCollisionSpec>();
        if (c == null) return specs;
        switch (c.Form)
        {
            case SampledForm.Polygon:
            {
                Vector2[] polygon = ToVectors(c.Points);
                foreach (Vector2[] piece in Geometry2D.DecomposePolygonInConvex(polygon))
                {
                    if (piece.Length < 3) continue;
                    specs.Add(new MapCollisionSpec(new ConvexPolygonShape2D { Points = piece }, Vector2.Zero, BoundsOf(piece)));
                }
                break;
            }
            case SampledForm.Polyline:
                for (int i = 1; i < c.Points.Length; i++)
                {
                    Vector2 a = ToVector(c.Points[i - 1]), b = ToVector(c.Points[i]);
                    specs.Add(new MapCollisionSpec(new SegmentShape2D { A = a, B = b }, Vector2.Zero, BoundsOf(new[] { a, b })));
                }
                break;
            case SampledForm.Circle:
            {
                Vector2 center = ToVector(c.Center);
                var r = new Vector2(c.Radius, c.Radius);
                specs.Add(new MapCollisionSpec(new CircleShape2D { Radius = c.Radius }, center, new Rect2(center - r, r * 2f)));
                break;
            }
            case SampledForm.Rect:
            {
                Vector2 center = ToVector(c.Center), size = new(c.Width, c.Height);
                specs.Add(new MapCollisionSpec(new RectangleShape2D { Size = size }, center, new Rect2(center - size * 0.5f, size)));
                break;
            }
            case SampledForm.Capsule:
            {
                Vector2 center = ToVector(c.Center), size = new(c.Radius * 2f, c.Height);
                specs.Add(new MapCollisionSpec(new CapsuleShape2D { Radius = c.Radius, Height = c.Height }, center,
                    new Rect2(center - size * 0.5f, size)));
                break;
            }
        }
        return specs;
    }

    public static Vector2 ToVector(MapPoint p) => new(p.X, p.Y);

    public static Vector2[] ToVectors(IReadOnlyList<MapPoint> points)
    {
        var result = new Vector2[points.Count];
        for (int i = 0; i < points.Count; i++) result[i] = ToVector(points[i]);
        return result;
    }

    private static Rect2 BoundsOf(Vector2[] points)
    {
        var r = new Rect2(points[0], Vector2.Zero);
        for (int i = 1; i < points.Length; i++) r = r.Expand(points[i]);
        return r;
    }
}
