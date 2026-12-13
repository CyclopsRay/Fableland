using Godot;
using System.Collections.Generic;
using Fableland.Data;

/// <summary>
/// MapObjects.gdd §7a — the overlap rule, as one body feels it. The owner (2026-12-13): "if several block collide with
/// each other the one that is shown outside define the rule, and the blocked rule will be omitted during the time."
///
/// Where a body meets two of the map's blocks at once — it is inside a soft volume, and it stands on (or is about to
/// meet) a one-way — and at least one of the two MOVES, the block drawn in front decides for this body, and the covered
/// block's rule is left out for it while they meet and for a short grace after (<c>Shared/Overlap.json</c>):
///
///   • a volume in front (a windmill's sail over its balcony): the one-way is left out — the body neither stands on it
///     nor lands on it (a collision exception with its body) — so the body is in the volume alone: a fighter swims in it,
///     a foe is carried passively, and both go round with it;
///   • a one-way in front (grain sacks before a sail's tip, a boat's deck before the sea): the volume is left out for a
///     body standing on the one-way — no medium, no swimming, no carry from it.
///
/// Before this a body under a passing sail was held by the balcony and lifted by the sail's carry in turn, one tick each:
/// on the floor, off it, on it again — the trembling the owner saw.
///
/// What takes part is what the map drew: a one-way body or a soft volume carrying a draw rank (the map's builder stamps
/// it; gameplay knows nothing of maps, only the number). Two colliders of one picture are a tie and the rule leaves them
/// alone. Two volumes add up as by design (a current in a sea, kelp in water); a solid is never left out; and where
/// neither block moves nothing is decided: what stands still was laid together on purpose (a crown over a balcony, a
/// shell platform in the sea). A kit's volume, a liquid's pool and a sub-realm's walls carry no rank.
/// </summary>
public sealed class OverlapRule
{
    /// <summary>The meta on a one-way body holding where its picture stands among the map's (the map's builder writes
    /// it; a <see cref="SoftVolume"/> keeps its own in <see cref="SoftVolume.DrawRank"/>).</summary>
    public const string RankMeta = "map_draw_rank";

    private readonly Dictionary<ulong, (CollisionObject2D Node, float Left)> _platforms = new();
    private readonly Dictionary<SoftVolume, float> _volumes = new();
    private readonly List<ulong> _platformKeys = new();
    private readonly List<SoftVolume> _volumeKeys = new();
    private readonly HashSet<ulong> _metPlatforms = new();
    private readonly HashSet<SoftVolume> _metVolumes = new();
    private readonly List<SoftVolume> _deciding = new();
    private readonly List<CollisionObject2D> _found = new();
    private RectangleShape2D _probe;
    private PhysicsShapeQueryParameters2D _query;   // one per body, made at its first query

    /// <summary>The one-ways this body is kept out of now, because a volume drawn in front of them holds it.</summary>
    public IEnumerable<CollisionObject2D> OmittedPlatforms
    {
        get
        {
            foreach ((CollisionObject2D node, _) in _platforms.Values)
                if (GodotObject.IsInstanceValid(node)) yield return node;
        }
    }

    /// <summary>The volumes left out for this body now, because it stands on a one-way drawn in front of them.</summary>
    public IEnumerable<SoftVolume> OmittedVolumes
    {
        get
        {
            foreach (SoftVolume volume in _volumes.Keys)
                if (GodotObject.IsInstanceValid(volume)) yield return volume;
        }
    }

    /// <summary>Anything left out at all (the DBG overlay asks).</summary>
    public bool Any => _platforms.Count > 0 || _volumes.Count > 0;

    /// <summary>For the overlap check's before-and-after only (<c>OverlapRuleCheck</c>): with it set, no body leaves
    /// anything out, as before the rule. Nothing in the game sets it.</summary>
    public static bool SwitchedOff;

    /// <summary>Where a block's picture stands among the map's, or −1 for one the map did not draw.</summary>
    public static long RankOf(GodotObject block) => block switch
    {
        SoftVolume volume => volume.DrawRank,
        Node node when node.HasMeta(RankMeta) => node.GetMeta(RankMeta).AsInt64(),
        _ => -1,
    };

    /// <summary>True for a block that moves: a volume the map's motion carries things with, a one-way on a moving frame
    /// (an AnimatableBody2D: the map builds only a moving frame's colliders so).</summary>
    public static bool Moves(GodotObject block) => block switch
    {
        SoftVolume volume => volume.MotionCarry != null,
        AnimatableBody2D => true,
        _ => false,
    };

    /// <summary>
    /// One physics tick, before the body reads its volumes (their carry, its swimming) and before it moves: decides what
    /// is left out for it this tick. <paramref name="delta"/> is the world's tick (the grace is the world's time).
    /// </summary>
    public void Tick(CharacterBody2D body, SoftVolumeSet volumes, float delta)
    {
        if (body == null || volumes == null) return;
        if (SwitchedOff)
        {
            if (Any) Clear(body, volumes);
            return;
        }
        _metPlatforms.Clear();
        _metVolumes.Clear();
        // In no volume the map drew, and nothing left out: nothing to decide (the usual case, and no query).
        bool inRanked = false;
        foreach (SoftVolume volume in volumes.Inside)
            if (GodotObject.IsInstanceValid(volume) && volume.DrawRank >= 0) { inRanked = true; break; }
        if (!inRanked && !Any) return;
        float grace = Numbers.GraceSec;

        // 1. A one-way drawn in front of a volume, and the body stands on it: the volume is left out.
        CollisionObject2D floor = inRanked ? FloorOneWay(body) : null;
        if (floor != null)
        {
            long floorRank = RankOf(floor);
            bool floorMoves = Moves(floor);
            foreach (SoftVolume volume in volumes.Inside)
            {
                if (!GodotObject.IsInstanceValid(volume) || volume.DrawRank < 0 || volume.DrawRank >= floorRank) continue;
                if (!floorMoves && !Moves(volume)) continue;
                _metVolumes.Add(volume);
            }
        }

        // 2. A volume drawn in front of a one-way the body meets: the one-way is left out.
        _deciding.Clear();
        foreach (SoftVolume volume in volumes.Inside)
            if (GodotObject.IsInstanceValid(volume) && volume.DrawRank >= 0 && !_metVolumes.Contains(volume) && !_volumes.ContainsKey(volume))
                _deciding.Add(volume);
        if (_deciding.Count > 0)
            foreach (CollisionObject2D platform in OneWaysMet(body, delta))
            {
                long rank = RankOf(platform);
                if (rank < 0) continue;
                foreach (SoftVolume volume in _deciding)
                    if (volume.DrawRank > rank && (Moves(volume) || Moves(platform)))
                    {
                        _metPlatforms.Add(platform.GetInstanceId());
                        if (!_platforms.ContainsKey(platform.GetInstanceId()))
                        {
                            _platforms[platform.GetInstanceId()] = (platform, grace);
                            body.AddCollisionExceptionWith(platform);
                        }
                        break;
                    }
            }

        // 3. Hold what still meets; let the rest run out its grace, then give it back.
        _platformKeys.Clear();
        _platformKeys.AddRange(_platforms.Keys);
        foreach (ulong id in _platformKeys)
        {
            (CollisionObject2D node, float left) = _platforms[id];
            float now = _metPlatforms.Contains(id) ? grace : left - delta;
            if (now > 0f && GodotObject.IsInstanceValid(node))
            {
                _platforms[id] = (node, now);
                continue;
            }
            _platforms.Remove(id);
            if (GodotObject.IsInstanceValid(node)) body.RemoveCollisionExceptionWith(node);
        }

        _volumeKeys.Clear();
        _volumeKeys.AddRange(_volumes.Keys);
        foreach (SoftVolume volume in _volumeKeys)
        {
            if (_metVolumes.Contains(volume)) continue;
            float left = _volumes[volume] - delta;
            if (left > 0f && GodotObject.IsInstanceValid(volume))
            {
                _volumes[volume] = left;
                continue;
            }
            _volumes.Remove(volume);
            volumes.Omit(volume, false);
        }
        foreach (SoftVolume volume in _metVolumes)
        {
            if (!_volumes.ContainsKey(volume)) volumes.Omit(volume, true);
            _volumes[volume] = grace;
        }
    }

    /// <summary>A volume the body has just entered: if the body stands on a ranked one-way drawn in front of it (one of
    /// the two moving), the volume counts for nothing from this moment, before its crossing cue or any reader sees it.
    /// The next <see cref="Tick"/> holds it as usual.</summary>
    public void Admit(CharacterBody2D body, SoftVolumeSet volumes, SoftVolume volume)
    {
        if (SwitchedOff || body == null || volumes == null || volume == null || volume.DrawRank < 0) return;
        CollisionObject2D floor = FloorOneWay(body);
        if (floor == null || volume.DrawRank >= RankOf(floor) || (!Moves(floor) && !Moves(volume))) return;
        if (!_volumes.ContainsKey(volume)) volumes.Omit(volume, true);
        _volumes[volume] = Numbers.GraceSec;
    }

    /// <summary>Gives back everything left out (a body leaving the tree, a respawn).</summary>
    public void Clear(CharacterBody2D body, SoftVolumeSet volumes)
    {
        foreach ((CollisionObject2D node, _) in _platforms.Values)
            if (body != null && GodotObject.IsInstanceValid(node)) body.RemoveCollisionExceptionWith(node);
        _platforms.Clear();
        foreach (SoftVolume volume in _volumes.Keys) volumes?.Omit(volume, false);
        _volumes.Clear();
    }

    private static OverlapRuleNumbers _numbers;
    private static OverlapRuleNumbers Numbers => _numbers ??= Balance.Load<OverlapNumbers>(OverlapNumbers.Path).Rule;

    /// <summary>The ranked one-way the body stands on after its last move, or null. Asked of the space, not of the
    /// slide: a body held on a floor by the floor snap alone (a swimmer standing still has no fall to collide with) has
    /// no slide collision to say what it stands on.</summary>
    private CollisionObject2D FloorOneWay(CharacterBody2D body)
    {
        if (!body.IsOnFloor() || !BodyBox(body, out Rect2 box)) return null;
        // a band from just inside the feet to a snap's length under them
        var band = new Rect2(box.Position.X, box.End.Y - 2f, box.Size.X, 2f + body.FloorSnapLength + 2f);
        foreach (CollisionObject2D c in OneWaysIn(body, band))
            if (RankOf(c) >= 0 && !_platforms.ContainsKey(c.GetInstanceId())) return c;   // a left-out one-way holds nobody
        return null;
    }

    /// <summary>The one-ways the body's box reaches, grown down by what it may fall or be snapped this tick: what it
    /// stands on or is about to land on.</summary>
    private IEnumerable<CollisionObject2D> OneWaysMet(CharacterBody2D body, float delta)
    {
        if (!BodyBox(body, out Rect2 box)) return System.Array.Empty<CollisionObject2D>();
        float reach = Mathf.Max(body.FloorSnapLength, Mathf.Max(body.Velocity.Y, 0f) * delta) + 4f;
        return OneWaysIn(body, new Rect2(box.Position, box.Size + new Vector2(0f, reach)));
    }

    /// <summary>The body's own collision box, in the world.</summary>
    private static bool BodyBox(CharacterBody2D body, out Rect2 world)
    {
        world = default;
        if (!body.IsInsideTree()) return false;
        foreach (Node child in body.GetChildren())
        {
            if (child is not CollisionShape2D { Disabled: false, Shape: not null } shape) continue;
            Rect2 box = shape.Shape.GetRect();
            Transform2D xf = shape.GlobalTransform;
            Vector2 a = xf * box.Position, b = xf * box.End;
            world = new Rect2(new Vector2(Mathf.Min(a.X, b.X), Mathf.Min(a.Y, b.Y)), (b - a).Abs());
            return true;
        }
        return false;
    }

    /// <summary>The one-way bodies a world rectangle overlaps (one shape query on the Platform layer).</summary>
    private List<CollisionObject2D> OneWaysIn(CharacterBody2D body, Rect2 rect)
    {
        _found.Clear();
        if (_query == null)
        {
            _probe = new RectangleShape2D();
            _query = new PhysicsShapeQueryParameters2D
            {
                Shape = _probe,
                CollisionMask = 1u << (Units.LayerPlatform - 1),
                CollideWithBodies = true,
                CollideWithAreas = false,
                Exclude = new Godot.Collections.Array<Rid> { body.GetRid() },
            };
        }
        _probe.Size = rect.Size;
        _query.Transform = new Transform2D(0f, rect.GetCenter());
        foreach (Godot.Collections.Dictionary hit in body.GetWorld2D().DirectSpaceState.IntersectShape(_query, 8))
            if (hit["collider"].AsGodotObject() is CollisionObject2D c && !_found.Contains(c)) _found.Add(c);
        return _found;
    }
}
