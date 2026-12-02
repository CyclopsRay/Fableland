namespace Fableland.Realms;

using Godot;

/// <summary>
/// Putting a body somewhere it fits (T50 §5): the search PumpKing's blink has used since v0.12.11,
/// for any body — the nearest spot to a point, within a distance, where the body's collision shape
/// overlaps no solid ground: the point itself, then up, sideways, down.
/// </summary>
public static class BodyPlacement
{
    private const float Step = 8f;

    private static readonly Vector2[] Search =
    {
        Vector2.Up, Vector2.Left, Vector2.Right, new(-0.7071f, -0.7071f), new(0.7071f, -0.7071f), Vector2.Down,
    };

    /// <summary>The nearest free spot; the point itself when the body has no shape or world to ask;
    /// null when nothing within <paramref name="within"/> px is free.</summary>
    public static Vector2? FreeSpotNear(Node2D body, Vector2 point, float within)
    {
        CollisionShape2D shape = null;
        foreach (Node child in body.GetChildren())
        {
            if (child is CollisionShape2D { Shape: not null, Disabled: false } found) { shape = found; break; }
        }
        PhysicsDirectSpaceState2D space = body.IsInsideTree() ? body.GetWorld2D()?.DirectSpaceState : null;
        if (shape == null || space == null) return point;

        var query = new PhysicsShapeQueryParameters2D { Shape = shape.Shape, CollisionMask = 1u << (Units.LayerGround - 1) };
        Transform2D placed = shape.GlobalTransform;
        Vector2 offset = placed.Origin - body.GlobalPosition;
        for (float d = 0f; d <= within; d += Step)
        {
            foreach (Vector2 dir in Search)
            {
                Vector2 spot = point + dir * d;
                placed.Origin = spot + offset;
                query.Transform = placed;
                if (space.IntersectShape(query, 1).Count == 0) return spot;
                if (d == 0f) break;   // the point is one spot, not six
            }
        }
        return null;
    }

    /// <summary>Up, the sides and the upper diagonals: never down — below a floor is under the map.</summary>
    private static readonly Vector2[] NotDown =
    {
        Vector2.Up, Vector2.Left, Vector2.Right, new(-0.7071f, -0.7071f), new(0.7071f, -0.7071f),
    };

    /// <summary>
    /// Where a body coming out of a sub-realm lands (T50 §5; v0.15 review): in open air on the
    /// battlefield, never inside its ground and never under it. The point itself when the body fits
    /// there; else the nearest free spot within <paramref name="reach"/> px that is not below the
    /// point; else straight up to the first free spot — the terrain's surface over a floor however
    /// thick; else the same up the nearest column, a metre at a time either way, that has one (a
    /// map's edge can be solid to its top); else the nearest free spot within reach in any
    /// direction. Every candidate keeps the body's centre inside <paramref name="bounds"/> (the
    /// battlefield). A body with no shape or world to ask lands on the point.
    /// </summary>
    public static Vector2 OpenAirNear(Node2D body, Vector2 point, Rect2 bounds, float reach)
    {
        CollisionShape2D shape = null;
        foreach (Node child in body.GetChildren())
        {
            if (child is CollisionShape2D { Shape: not null, Disabled: false } found) { shape = found; break; }
        }
        PhysicsDirectSpaceState2D space = body.IsInsideTree() ? body.GetWorld2D()?.DirectSpaceState : null;
        if (shape == null || space == null) return point;

        var query = new PhysicsShapeQueryParameters2D { Shape = shape.Shape, CollisionMask = 1u << (Units.LayerGround - 1) };
        Transform2D placed = shape.GlobalTransform;
        Vector2 offset = placed.Origin - body.GlobalPosition;
        bool Fits(Vector2 spot)
        {
            if (!bounds.HasPoint(spot)) return false;
            placed.Origin = spot + offset;
            query.Transform = placed;
            return space.IntersectShape(query, 1).Count == 0;
        }

        if (Fits(point)) return point;
        for (float d = Step; d <= reach; d += Step)
            foreach (Vector2 dir in NotDown)
                if (Fits(point + dir * d)) return point + dir * d;
        for (float y = point.Y - Step; y >= bounds.Position.Y; y -= Step)
            if (Fits(new Vector2(point.X, y))) return new Vector2(point.X, y);
        float column = Units.Px(1f), rise = 2f * Step;
        for (float dx = column; dx <= bounds.Size.X; dx += column)
        {
            foreach (float x in new[] { point.X - dx, point.X + dx })
            {
                if (x < bounds.Position.X || x > bounds.End.X) continue;
                for (float y = point.Y; y >= bounds.Position.Y; y -= rise)
                    if (Fits(new Vector2(x, y))) return new Vector2(x, y);
            }
        }
        for (float d = Step; d <= reach; d += Step)
            foreach (Vector2 dir in Search)
                if (Fits(point + dir * d)) return point + dir * d;
        return point;
    }

    /// <summary>Moves a body, keeping its velocity (`Realms.gdd` §5: momentum is kept).</summary>
    public static void Teleport(Node2D body, Vector2 to)
    {
        body.GlobalPosition = to;
        body.ResetPhysicsInterpolation();
    }
}
