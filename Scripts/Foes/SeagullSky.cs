using System.Collections.Generic;
using Godot;
using Fableland.Data;
using Fableland.Realms;

/// <summary>
/// Where a new seagull flies (FOES.gdd §4, Patrol): each gull keeps a height of its own. It is drawn
/// in a band over the gull's nest (<c>Foes/Seagull.json</c>'s <c>spawn</c>) and kept apart from the
/// height of every gull already flying, where the band allows. Where the air over the nest is too
/// short for the band — a ceiling, the map's top — the band slides down to fit under it. And no gull
/// is put down over another: where a gull's picture is already at its place, it starts beside it.
///
/// One draw decides it, and it is the draw the spawner always made for a gull's height: the
/// spawner's stream stays in step, so a seed deals the same foes at the same nests as before
/// (SeagullCheck pins three seeds).
/// </summary>
public static class SeagullSky
{
    /// <summary>How many gaps to either side a gull may start from its nest's column to be clear of
    /// the gulls already there. Past that it starts in the column, over another.</summary>
    public const int BesideSteps = 4;

    /// <summary>The place of a new gull over <paramref name="nest"/>. <paramref name="roll"/> is one
    /// draw in [0, 1); <paramref name="placing"/> is the gull being placed, which is already in the
    /// tree and has no height yet.</summary>
    public static Vector2 Above(Node2D world, Vector2 nest, double roll, Node placing = null)
    {
        SeagullSpawn n = Balance.Load<SeagullNumbers>(SeagullNumbers.Path).Spawn;
        (float foot, float top) = Band(world, nest, n);
        var taken = new List<float>();
        var flying = new List<Vector2>();
        foreach (Node node in world.GetTree().GetNodesInGroup("foe"))
            if (node is SeagullFoe gull && node != placing && !gull.IsQueuedForDeletion())
            {
                taken.Add(nest.Y - gull.PatrolHeightY);
                flying.Add(gull.GlobalPosition);
            }
        float apart = Units.Px(n.ApartM);
        Vector2 place = nest - new Vector2(0f, PickHeight(roll, foot, top, apart, taken));
        return Beside(world, place, apart, flying, placing as Node2D);
    }

    /// <summary>
    /// <paramref name="place"/> itself, or — when a gull is already there, its picture over the new
    /// one's (nearer than <paramref name="gap"/> both across and in height) — the nearest place beside
    /// it that is clear: one gap to one side, one to the other, two… Gulls of one level fly at one
    /// speed, so two put down in one spot flying one way would stay one over the other for good; put
    /// down beside each other they stay beside each other. A place beside counts only if it is on the
    /// map, with free air between it and the column and room for the gull's body.
    /// </summary>
    private static Vector2 Beside(Node2D world, Vector2 place, float gap, List<Vector2> flying, Node2D placing)
    {
        if (gap <= 0f || !Crowded(place, gap, flying)) return place;
        for (int step = 1; step <= BesideSteps; step++)
            foreach (float side in Sides)
            {
                Vector2 spot = place + new Vector2(side * step * gap, 0f);
                if (!Crowded(spot, gap, flying) && Open(world, place, spot, gap, placing)) return spot;
            }
        return place;
    }

    private static readonly float[] Sides = { 1f, -1f };

    private static bool Crowded(Vector2 spot, float gap, List<Vector2> flying)
    {
        foreach (Vector2 at in flying)
            if (Mathf.Abs(at.X - spot.X) < gap && Mathf.Abs(at.Y - spot.Y) < gap) return true;
        return false;
    }

    /// <summary>A place beside the column is open: on the map, nothing solid between the column and
    /// half a gap past it, and the gull's own body fits there.</summary>
    private static bool Open(Node2D world, Vector2 column, Vector2 spot, float gap, Node2D placing)
    {
        float half = gap * 0.5f, side = Mathf.Sign(spot.X - column.X);
        if (world.GetTree().GetFirstNodeInGroup(Realm.SpacesGroup) is IRealmSpaces spaces && spaces.MainBounds.Size != Vector2.Zero
            && (spot.X - half < spaces.MainBounds.Position.X || spot.X + half > spaces.MainBounds.End.X)) return false;
        PhysicsDirectSpaceState2D space = world.GetWorld2D()?.DirectSpaceState;
        if (space == null) return true;
        uint ground = 1u << (Units.LayerGround - 1);
        if (space.IntersectRay(PhysicsRayQueryParameters2D.Create(column, spot + new Vector2(side * half, 0f), ground)).Count > 0) return false;
        if (placing?.GetNodeOrNull<CollisionShape2D>("CollisionShape2D") is not { Shape: not null } shape) return true;
        var body = new PhysicsShapeQueryParameters2D { Shape = shape.Shape, Transform = new Transform2D(0f, spot + shape.Position), CollisionMask = ground };
        return space.IntersectShape(body, 1).Count == 0;
    }

    /// <summary>
    /// The band a gull of <paramref name="nest"/> flies in, px above the nest (under it: negative).
    /// With open sky it runs from the file's least height to its greatest. Its top keeps the file's
    /// clearance under whatever is over the nest, a ceiling or the map's top, and the band slides down
    /// with it — as far as its foot stays the least height over the ground under the nest, so a gull
    /// of a nest in the sky flies around its nest and a gull of a nest on the ground is never low.
    /// A band with no room left is one height.
    /// </summary>
    public static (float Foot, float Top) Band(Node2D world, Vector2 nest, SeagullSpawn n)
    {
        float least = Units.Px(n.MinHeightM), most = Units.Px(n.MaxHeightM), clear = Units.Px(n.ClearanceM);
        float reach = most + clear;   // farther than this, neither a ceiling nor the ground changes the band
        float top = Mathf.Min(most, Room(world, nest, Vector2.Up, reach) - clear);
        float foot = Mathf.Max(top - (most - least), least - Room(world, nest, Vector2.Down, reach));
        if (foot > top) foot = top = Mathf.Max(top, 0f);
        return (foot, top);
    }

    /// <summary>How far from <paramref name="nest"/> the air is free, up or down, to the first solid
    /// ground straight that way — and, upward, to the top of the map; infinity when it is free past
    /// <paramref name="reach"/>.</summary>
    private static float Room(Node2D world, Vector2 nest, Vector2 way, float reach)
    {
        float room = float.PositiveInfinity;
        if (way.Y < 0f && world.GetTree().GetFirstNodeInGroup(Realm.SpacesGroup) is IRealmSpaces spaces && spaces.MainBounds.Size != Vector2.Zero)
            room = nest.Y - spaces.MainBounds.Position.Y;
        PhysicsDirectSpaceState2D space = world.GetWorld2D()?.DirectSpaceState;
        if (space != null)
        {
            var ray = PhysicsRayQueryParameters2D.Create(nest, nest + way * reach, 1u << (Units.LayerGround - 1));
            Godot.Collections.Dictionary hit = space.IntersectRay(ray);
            if (hit.Count > 0) room = Mathf.Min(room, Mathf.Abs(nest.Y - hit["position"].AsVector2().Y));
        }
        return room;
    }

    /// <summary>
    /// A height in [<paramref name="low"/>, <paramref name="high"/>] for one <paramref name="roll"/> in
    /// [0, 1): anywhere in the band that is at least <paramref name="apart"/> from every height in
    /// <paramref name="taken"/>, each such height as likely as another; when no height of the band is
    /// that far from them all, the height of the band farthest from them (the roll chooses among
    /// equals). Any one unit throughout. Pure: the same inputs give the same height.
    /// </summary>
    public static float PickHeight(double roll, float low, float high, float apart, IReadOnlyList<float> taken)
    {
        if (high <= low) return low;
        roll = System.Math.Clamp(roll, 0.0, 1.0);

        // The band, less what lies nearer than `apart` to a flying gull: the free stretches.
        var shut = new List<(float From, float To)>();
        if (apart > 0f)
            foreach (float t in taken)
            {
                float from = Mathf.Max(low, t - apart), to = Mathf.Min(high, t + apart);
                if (to > from) shut.Add((from, to));
            }
        shut.Sort((a, b) => a.From.CompareTo(b.From));
        var free = new List<(float From, float To)>();
        float at = low, room = 0f;
        foreach ((float from, float to) in shut)
        {
            if (from > at) { free.Add((at, from)); room += from - at; }
            at = Mathf.Max(at, to);
        }
        if (high > at) { free.Add((at, high)); room += high - at; }

        if (room > 0f)
        {
            float x = (float)(roll * room);
            foreach ((float from, float to) in free)
            {
                if (x <= to - from) return from + x;
                x -= to - from;
            }
            return free[^1].To;
        }

        // The band is full: the height farthest from every flying gull. That is an end of the band or
        // the middle between two neighbours.
        var sorted = new List<float>(taken);
        sorted.Sort();
        var candidates = new List<float> { low, high };
        for (int i = 1; i < sorted.Count; i++)
        {
            float middle = (sorted[i - 1] + sorted[i]) * 0.5f;
            if (middle > low && middle < high) candidates.Add(middle);
        }
        candidates.Sort();
        float best = -1f;
        foreach (float c in candidates) best = Mathf.Max(best, Nearest(c, sorted));
        var equals = new List<float>();
        foreach (float c in candidates)
            if (Nearest(c, sorted) >= best - 0.001f * Mathf.Max(1f, apart)) equals.Add(c);
        return equals[Mathf.Min(equals.Count - 1, (int)(roll * equals.Count))];
    }

    private static float Nearest(float height, List<float> taken)
    {
        float nearest = float.PositiveInfinity;
        foreach (float t in taken) nearest = Mathf.Min(nearest, Mathf.Abs(height - t));
        return nearest;
    }
}
