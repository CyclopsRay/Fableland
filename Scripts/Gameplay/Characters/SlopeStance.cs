using Godot;
using System.Collections.Generic;

/// <summary>
/// How a body is DRAWN on a slope (v0.21.2; both kinds of body hold one: <c>CharacterController</c>, <c>BaseFoe</c>).
///
/// A body's collision box does not turn. On a slope it rests on its uphill bottom corner, and the middle of its
/// base hangs over the ground by half its width times the slope: 0.375 m for a 1.5 m fighter on a slope of 1 in 2.
/// Drawn where it collides, it floats — a fighter walking down Windmill Hill had the sea under its feet. So the
/// body's pictures are drawn that much lower: the middle of its feet is on the ground's line, its uphill foot a
/// little in the grass, its downhill foot a little over it.
///
/// Only the pictures move, by their own draw offset (<c>Sprite2D.Offset</c>): the body, its hit boxes, its camera
/// and everything measured from it stay where the physics has them, so no reach, no range and no check changes.
///
///   • <see cref="Measure"/>, once a physics tick after the body moved: how far the ground lies under the middle of
///     the body's base — read with one ray, not worked out from the floor's angle, because at a slope's foot and
///     at its top the box rests on the slope while its middle is still (or already) over level ground, and the
///     angle alone would sink the picture into the floor there. It counts only where the floor the box rests on,
///     or the ground under its middle, is TILTED: a body half over the edge of a bench or a ledge keeps its
///     picture on the bench (level under the box, level under the middle: that gap is a step, not a slope).
///   • <see cref="Tick"/>, once a frame: eases the pictures to that place (a body that jumps off a slope does not
///     pop) and writes the offsets. A body that is not on a slope is not touched at all.
///
/// A clip that animates a sprite's `offset` would fight this; none does (the clips move frames, not offsets).
/// </summary>
public sealed class SlopeStance
{
    /// <summary>How fast the pictures move to their place, px a second: the whole of a fighter's drop on the
    /// steepest authored slope (24 px) in a sixteenth of a second.</summary>
    private static readonly float EasePxPerSecond = Units.Px(6f);
    /// <summary>The steepest floor a body stands on, as rise over run (45°): the most a picture is ever lowered is
    /// half the body's width times this.</summary>
    private const float SteepestTan = 1f;
    /// <summary>A floor is tilted from here on, as rise over run (about 3°).</summary>
    private const float TiltedTan = 0.05f;
    /// <summary>The ray starts this far over the base (a floor exactly at the feet is found) and the drop may be
    /// this much more than the slope's own figure, px.</summary>
    private const float SlackPx = 2f;

    private readonly Dictionary<ulong, Vector2> _rest = new();     // a lowered sprite's own offset, by instance
    private float _want;

    /// <summary>How far down the body's pictures are drawn right now, px.</summary>
    public float DropPx { get; private set; }

    /// <summary>How far the ground lies under the middle of the body's base, if the body stands on a slope (px;
    /// 0 anywhere else). Call it in the physics tick.</summary>
    public void Measure(CharacterBody2D body)
    {
        _want = 0f;
        if (body == null || !body.IsInsideTree() || !body.IsOnFloor() || !TryBase(body, out Vector2 feet, out float halfWidth)) return;
        float reach = halfWidth * SteepestTan + SlackPx;
        var query = PhysicsRayQueryParameters2D.Create(feet - new Vector2(0f, SlackPx), feet + new Vector2(0f, reach), body.CollisionMask);
        query.Exclude = new Godot.Collections.Array<Rid> { body.GetRid() };
        Godot.Collections.Dictionary hit = body.GetWorld2D().DirectSpaceState.IntersectRay(query);
        if (hit.Count == 0) return;                                     // nothing under the middle: an edge, not a slope
        float tan = Mathf.Max(TanOf(body.GetFloorNormal()), TanOf(hit["normal"].AsVector2()));
        if (tan <= TiltedTan) return;                                   // level under the box and under its middle: a step
        float gap = hit["position"].AsVector2().Y - feet.Y;
        _want = Mathf.Clamp(gap, 0f, halfWidth * Mathf.Min(tan, SteepestTan) + SlackPx);
    }

    /// <summary>Eases the body's pictures to their place and writes their offsets. Call it once a frame.</summary>
    public void Tick(Node2D body, float delta)
    {
        if (body == null) return;
        DropPx = Mathf.MoveToward(DropPx, _want, EasePxPerSecond * Mathf.Max(delta, 0f));
        if (DropPx <= 0f && _rest.Count == 0) return;                   // never lowered, or put back: nothing to write
        foreach (Node child in body.GetChildren())
        {
            if (child is not (Sprite2D or AnimatedSprite2D)) continue;
            var sprite = (Node2D)child;
            if (sprite.TopLevel) continue;
            ulong id = sprite.GetInstanceId();
            if (!_rest.TryGetValue(id, out Vector2 rest))
            {
                if (DropPx <= 0f) continue;
                _rest[id] = rest = OffsetOf(sprite);
            }
            // straight down on the screen, in the sprite's own terms (its offset is drawn through its scale and turn)
            Transform2D to = sprite.GlobalTransform;
            float det = to.X.X * to.Y.Y - to.X.Y * to.Y.X;
            Vector2 down = Mathf.Abs(det) < 1e-6f ? Vector2.Zero : to.AffineInverse().BasisXform(new Vector2(0f, DropPx));
            SetOffset(sprite, rest + down);
        }
        if (DropPx <= 0f) _rest.Clear();                                // back at rest: the next slope reads the offsets anew
    }

    /// <summary>A floor's tilt as rise over run, from its normal (0 for a level floor, and for none).</summary>
    private static float TanOf(Vector2 normal) => normal.Y > -0.01f ? 0f : Mathf.Abs(normal.X / normal.Y);

    /// <summary>The middle of the body's base and half its width, from its box (world px). False for a body whose
    /// base is round (it rides a slope on its curve and hardly hangs) or that has no shape.</summary>
    private static bool TryBase(CharacterBody2D body, out Vector2 feet, out float halfWidth)
    {
        feet = default;
        halfWidth = 0f;
        foreach (Node child in body.GetChildren())
        {
            if (child is not CollisionShape2D { Disabled: false, Shape: RectangleShape2D box } node) continue;
            Vector2 scale = node.GlobalScale;
            halfWidth = box.Size.X * 0.5f * Mathf.Abs(scale.X);
            feet = node.GlobalPosition + new Vector2(0f, box.Size.Y * 0.5f * Mathf.Abs(scale.Y));
            return halfWidth > 0f;
        }
        return false;
    }

    private static Vector2 OffsetOf(Node2D sprite) => sprite is Sprite2D still ? still.Offset : ((AnimatedSprite2D)sprite).Offset;

    private static void SetOffset(Node2D sprite, Vector2 offset)
    {
        if (sprite is Sprite2D still) still.Offset = offset;
        else ((AnimatedSprite2D)sprite).Offset = offset;
    }
}
