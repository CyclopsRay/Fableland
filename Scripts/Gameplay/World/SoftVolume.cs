using Godot;
using System.Collections.Generic;
using Fableland.Data;

/// <summary>
/// An enterable "go-inside" volume — the tree/bush/cloud/water archetype, as
/// opposed to the thin one-way <b>platform</b> you can only land on or cross.
///
/// A body falls directly into this Area2D; it has no standable one-way top. <b>A body is in the volume while its
/// ground point is inside the volume's shape, and not otherwise</b> (the ground point rule, 2026-12-14; the owner: "all
/// softvolumn should be like that, only check the ground point rather than any parts of the protagonist"): a volume over
/// the upper body alone does nothing. The engine's overlap (<c>BodyEntered</c> / <c>BodyExited</c>, the whole box) only
/// names the volumes the body is near; the body decides each tick which of them hold its ground point
/// (<see cref="SoftVolumeSet.Refresh"/>, <see cref="GroundPointRule"/>). What the volume then does depends on the body:
///
///   • A fighter <b>swims</b> in it (v0.11.1). Up and Down steer exactly as Left and Right
///     do — read, like them, through the body's <c>Controls</c>, so a BOSS swims on its
///     brain's pad and never on the player's keys — the volume's slow <i>drop</i> stands
///     in for gravity, and one resistance acts on both axes: velocity = the fighter's own
///     swimming + the drop. A jump inside is a stroke on top of that, as often as the
///     universal jump cooldown allows.
///     <see cref="SoftVolumeSet.SwimVertical"/>, <see cref="SoftVolumeSet.Swim"/>.
///   • A foe (<see cref="BaseFoe"/>) is <b>carried passively</b>, and so is a fighter in a kit volume that is not
///     <see cref="Swimmable"/>: normal movement, gravity and jumps continue and the volume
///     only resists them, as it has since v0.6.18. <see cref="Resist"/>.
///
/// Settings:
///
///   • StagnationIndex (scene fallback 0.5) — velocity is pulled toward index·maxSpeed,
///     never overwritten on entry. A map tile kind may override this before instantiation.
///   • GravityIndex (0.1) — index·maxSpeed is the <i>drop</i>: the downward speed a swimmer
///     settles on when it stops steering. For a passive body it is a drift added to the cap.
///   • GravityScale (1) — the share of gravity a body keeps inside. Water is well under 1:
///     the rest is buoyancy, and the two forces are simply added. For a swimmer it sets how
///     quickly a rise gives way to the drop.
///   • SinkSpeed (0 = off) — an absolute drop in px/s, the same for a fast body and a slow
///     one, replacing the GravityIndex one. Water sets it; a passive body is held to it too.
///   • Drag (1) — multiplies the resistance. At 1 the resistance is gentler than a body's
///     own acceleration, so a held direction outruns the cap: foliage slows a coast, not a
///     run — on either axis. Water uses about 5, which makes the cap the swimming speed.
///   • Flow (zero) — a steady carry velocity added to everything inside: a current, a
///     column of rising bubbles, falling water.
///   • IsMedium (true) — true for something a body is *in* (foliage, cloud, water): it
///     resists, and a fighter swims in it. False for a pure current: it carries and nothing
///     else, so a waterfall cannot be climbed and a current does not slow you.
///   • Swimmable (true) — false for a volume that belongs to a character's kit and must
///     keep the passive contract (Cleopastar's star).
///
/// A body may be inside several at once (a current inside a sea); <see cref="SoftVolumeSet"/>
/// adds them up, and both body types resolve everything through it.
/// </summary>
public partial class SoftVolume : Area2D
{
    [Export] public float StagnationIndex = 0.5f;
    [Export] public float GravityIndex = 0.1f;
    // Multiplies a body's external-velocity damping while inside — knockback still
    // shoves you in, but the viscosity eats it quickly.
    [Export] public float ExternalDampingMult = 3f;
    [Export] public float GravityScale = 1f;
    [Export] public float SinkSpeed = 0f;
    [Export] public float Drag = 1f;
    [Export] public Vector2 Flow = Vector2.Zero;

    /// <summary>MapObjects.gdd §7 — a volume that moves (a windmill's sail) carries what is inside
    /// with its own velocity at the body's point (px/s; for a turn, ω × r). Set by the map's motion
    /// pass; null for a volume that stays put.</summary>
    public System.Func<Vector2, Vector2> MotionCarry;

    /// <summary>What moves this volume, when it moves: one key for every volume of one moving frame (the four sails
    /// of a windmill turn as one), so a body in two of them is carried once (MapObjects.gdd §7a). Set with
    /// <see cref="MotionCarry"/>.</summary>
    public object MotionCarrier;

    /// <summary>MapObjects.gdd §7a — where this volume's picture stands in the map's drawing
    /// (<c>MapDrawRank</c>), or −1 for a volume the map did not draw: a kit's, a liquid's. Only a ranked volume
    /// takes part in the overlap rule.</summary>
    public long DrawRank = -1;
    [Export] public bool IsMedium = true;
    [Export] public bool Swimmable = true;

    private string _mediumKind;

    /// <summary>
    /// What this volume is, for feedback — the tag of the <c>world</c> cues
    /// <c>soft.enter</c> / <c>soft.exit</c> (<c>Docs/Feedback.gdd</c> §6). Whoever builds a
    /// volume may name it ("cloud", "swamp"); unnamed, it is what the volume's own tuning
    /// says: <c>water</c> when it has a sink speed, <c>current</c> when it only carries,
    /// <c>kit</c> for a character's own volume, else <c>foliage</c>. A cloud and a bush are
    /// tuned alike, so a cloud reads as foliage until its builder names it.
    /// </summary>
    public string MediumKind
    {
        get => _mediumKind ?? (!IsMedium ? "current" : !Swimmable ? "kit" : SinkSpeed > 0f ? "water" : "foliage");
        set => _mediumKind = string.IsNullOrWhiteSpace(value) ? null : value;
    }

    /// <summary>A body crossed between open air and a medium. Raised by the body — which
    /// knows every volume it is in — so a sea laid as forty tiles is entered once, not at
    /// every joint. Position is the body's, magnitude its speed in px/s.</summary>
    public static void RaiseCrossing(CharacterBody2D body, SoftVolume volume, bool entered)
    {
        if (body == null || volume == null || !body.IsInsideTree()) return;
        Vector2 velocity = body.Velocity;
        float speed = velocity.Length();
        var feedback = body as IFeedbackBody;
        CueBus.EmitAt(CueOwners.World, entered ? "soft.enter" : "soft.exit", body.GlobalPosition, body,
            feedback?.Side ?? CombatSide.Player, size: feedback?.FeedbackRadius ?? 0f, magnitude: speed,
            direction: speed > 1f ? velocity / speed : Vector2.Zero, tag: volume.MediumKind);
    }

    /// <summary>
    /// Configures an authored runtime tile before it enters the tree. The map
    /// orchestrator supplies collision shapes in this volume's local/world-stable space;
    /// gameplay receives only Godot shapes and therefore remains independent of map data.
    /// The sprite in this reusable scene is hidden because the map owns the parallaxed art.
    /// </summary>
    public void ConfigureRuntimeCollision(IReadOnlyList<Shape2D> shapes,
        IReadOnlyList<Vector2> shapePositions)
    {
        if (shapes == null || shapePositions == null || shapes.Count != shapePositions.Count)
        {
            GD.PushError("SoftVolume: runtime collision configuration is invalid.");
            return;
        }

        var interior = GetNodeOrNull<CollisionShape2D>("Interior");
        if (interior == null)
        {
            GD.PushError("SoftVolume: scene is missing Interior CollisionShape2D.");
            return;
        }

        // This scene is normally instantiated once, but cleanup keeps the setup
        // idempotent for editor-preview rebuilds.
        foreach (Node child in GetChildren())
            if (child.Name.ToString().StartsWith("RuntimeInterior")) child.Free();
        _shapes = null;

        if (shapes.Count == 0)
        {
            interior.Disabled = true;
        }
        else
        {
            interior.Disabled = false;
            interior.Shape = shapes[0];
            interior.Position = shapePositions[0];
            for (int i = 1; i < shapes.Count; i++)
            {
                var extra = new CollisionShape2D
                {
                    Name = "RuntimeInterior" + i,
                    Shape = shapes[i],
                    Position = shapePositions[i],
                };
                AddChild(extra);
            }
        }

        var sprite = GetNodeOrNull<Sprite2D>("Sprite2D");
        if (sprite != null) sprite.Visible = false;
    }

    public override void _Ready()
    {
        BodyEntered += OnBodyEntered;
        BodyExited += OnBodyExited;
    }

    public override void _Notification(int what)
    {
        if (what == NotificationChildOrderChanged) _shapes = null;   // a shape added or taken away: list them again
    }

    // The body's box touches this volume (the engine's overlap): the volume is NEAR the body, a candidate. Whether the
    // body is IN it is the body's own question, asked each tick of its ground point (SoftVolumeSet.Refresh).
    private void OnBodyEntered(Node2D body)
    {
        if (!AffectsBody(body)) return;
        if (body is CharacterController c) c.EnterSoftVolume(this);
        else if (body is BaseFoe e) e.EnterSoftVolume(this);
    }

    private void OnBodyExited(Node2D body)
    {
        if (!AffectsBody(body)) return;
        if (body is CharacterController c) c.ExitSoftVolume(this);
        else if (body is BaseFoe e) e.ExitSoftVolume(this);
    }

    /// <summary>Most SoftVolumes use the shared player-and-foe traversal contract.
    /// Specialized volumes may narrow their membership without duplicating the
    /// velocity-resistance implementation.</summary>
    protected virtual bool AffectsBody(Node2D body) => body is CharacterController or BaseFoe;

    // This volume's shapes, listed once (not a GetChildren a tick: SoftVolumeSet.Refresh asks every tick), with a convex
    // polygon's points read once (the engine hands out a fresh copy at every read).
    private sealed class ShapeEntry
    {
        public CollisionShape2D Node;
        public Shape2D Shape;        // the resource the points were read from
        public Vector2[] Points;     // a convex polygon's
    }

    private List<ShapeEntry> _shapes;

    private List<ShapeEntry> Shapes()
    {
        if (_shapes != null) return _shapes;
        _shapes = new List<ShapeEntry>();
        foreach (Node child in GetChildren())
            if (child is CollisionShape2D node) _shapes.Add(new ShapeEntry { Node = node });
        return _shapes;
    }

    /// <summary>The entry's shape, or null if it is gone or off; a convex polygon's points read again if its shape
    /// was swapped.</summary>
    private static Shape2D Live(ShapeEntry e)
    {
        if (!IsInstanceValid(e.Node) || e.Node.Disabled || e.Node.Shape == null) return null;
        Shape2D shape = e.Node.Shape;
        if (!ReferenceEquals(shape, e.Shape))
        {
            e.Shape = shape;
            e.Points = shape is ConvexPolygonShape2D polygon ? polygon.Points : null;
        }
        return shape;
    }

    /// <summary>True if this volume's interior contains a world point. A body is in the volume while it contains the
    /// body's ground point (<see cref="GroundPointRule"/>); a fighter also asks it about the top of its head: while that
    /// is under, Up still pushes; once it is out, the swimmer rests at the surface. The volume must be in the tree.</summary>
    public bool Covers(Vector2 globalPoint)
    {
        foreach (ShapeEntry e in Shapes())
        {
            Shape2D shape = Live(e);
            if (shape == null) continue;
            if (Contains(shape, e.Points, e.Node.GlobalTransform.AffineInverse() * globalPoint)) return true;
        }
        return false;
    }

    /// <summary>True if this volume's interior contains a world point or comes within <paramref name="margin"/> px of it:
    /// what keeps a body that is in the volume in it (<see cref="GroundPointRule.EdgeMarginPx"/>), so that a point on the
    /// edge two tiles share never falls out of both for a tick. A shape with no inside (a line) holds nothing.</summary>
    public bool Holds(Vector2 globalPoint, float margin)
    {
        if (margin <= 0f) return Covers(globalPoint);
        foreach (ShapeEntry e in Shapes())
        {
            Shape2D shape = Live(e);
            if (shape == null) continue;
            Transform2D toLocal = e.Node.GlobalTransform.AffineInverse();
            float m = toLocal.BasisXform(new Vector2(margin, 0f)).Length();   // the margin in the shape's own units
            if (DistanceOutside(shape, e.Points, toLocal * globalPoint) <= m) return true;
        }
        return false;
    }

    private static bool Contains(Shape2D shape, Vector2[] points, Vector2 point) => shape switch
    {
        RectangleShape2D box => Mathf.Abs(point.X) <= box.Size.X * 0.5f && Mathf.Abs(point.Y) <= box.Size.Y * 0.5f,
        CircleShape2D circle => point.LengthSquared() <= circle.Radius * circle.Radius,
        ConvexPolygonShape2D => points != null && points.Length >= 3 && Geometry2D.IsPointInPolygon(point, points),
        CapsuleShape2D capsule => DistanceOutside(capsule, null, point) <= 0f,
        // a line, or a concave polygon (its segments: hollow, as an Area2D reads it) has no inside to be in
        SegmentShape2D or ConcavePolygonShape2D => false,
        _ => shape.GetRect().HasPoint(point),   // any other shape: its bounding box
    };

    /// <summary>How far a point in a shape's own space is outside it (0 inside). Infinite for a shape with no inside.</summary>
    private static float DistanceOutside(Shape2D shape, Vector2[] points, Vector2 p)
    {
        switch (shape)
        {
            case RectangleShape2D box:
            {
                float dx = Mathf.Max(Mathf.Abs(p.X) - box.Size.X * 0.5f, 0f), dy = Mathf.Max(Mathf.Abs(p.Y) - box.Size.Y * 0.5f, 0f);
                return Mathf.Sqrt(dx * dx + dy * dy);
            }
            case CircleShape2D circle:
                return Mathf.Max(p.Length() - circle.Radius, 0f);
            case CapsuleShape2D capsule:
            {
                // Godot's capsule: Height is the whole length, caps included, along y
                float half = Mathf.Max(capsule.Height * 0.5f - capsule.Radius, 0f);
                var core = new Vector2(0f, Mathf.Clamp(p.Y, -half, half));
                return Mathf.Max(p.DistanceTo(core) - capsule.Radius, 0f);
            }
            case ConvexPolygonShape2D polygon:
            {
                Vector2[] pts = points ?? polygon.Points;
                if (pts.Length < 3) return float.PositiveInfinity;
                if (Geometry2D.IsPointInPolygon(p, pts)) return 0f;
                float best = float.PositiveInfinity;
                for (int i = 0; i < pts.Length; i++)
                    best = Mathf.Min(best, p.DistanceTo(Geometry2D.GetClosestPointToSegment(p, pts[i], pts[(i + 1) % pts.Length])));
                return best;
            }
            case SegmentShape2D or ConcavePolygonShape2D:
                return float.PositiveInfinity;
            default:
            {
                Rect2 r = shape.GetRect();
                float dx = Mathf.Max(Mathf.Max(r.Position.X - p.X, p.X - r.End.X), 0f), dy = Mathf.Max(Mathf.Max(r.Position.Y - p.Y, p.Y - r.End.Y), 0f);
                return Mathf.Sqrt(dx * dx + dy * dy);
            }
        }
    }

    /// <summary>This one volume's passive resistance, as if the body were in nothing else.
    /// Bodies go through <see cref="SoftVolumeSet"/>, which also handles overlaps.</summary>
    public Vector2 ApplyVelocityResistance(Vector2 velocity, float baseMaxSpeed, float delta) =>
        Resist(velocity, baseMaxSpeed, delta, StagnationIndex, GravityIndex, Drag, SinkSpeed);

    /// <summary>What a medium takes off a velocity that is outside its cap, per tick. It is
    /// derived from the physical gravity constant — <c>g × (1 − stagnation) × drag</c> — so
    /// the indices keep their designer-facing meaning.</summary>
    public static float ResistanceStep(float stagnation, float drag, float delta) =>
        Units.Gravity * Mathf.Clamp(1f - stagnation, 0f, 1f) * Mathf.Max(drag, 0f) * delta;

    /// <summary>
    /// The <b>passive</b> rule — foes, and a fighter in a kit volume. Gradually pulls a
    /// body's current intent velocity toward a medium's cap. Normal gravity and a jump
    /// launch happen first; this contributes a resistance delta-v rather than replacing
    /// either.
    ///
    /// Vertically there are two regimes. With no <paramref name="sinkSpeed"/> (foliage,
    /// cloud) the cap is ±stagnation·maxSpeed plus the GravityIndex drift, as it has been
    /// since v0.6.18. With one (water) the medium holds the sink at that absolute speed —
    /// the same for a fast body and a slow one.
    /// </summary>
    public static Vector2 Resist(Vector2 velocity, float baseMaxSpeed, float delta,
        float stagnation, float gravityIndex, float drag, float sinkSpeed)
    {
        float maxInside = stagnation * baseMaxSpeed;
        float step = ResistanceStep(stagnation, drag, delta);

        float targetY = sinkSpeed > 0f
            ? Mathf.Clamp(velocity.Y, -maxInside, sinkSpeed)
            : Mathf.Clamp(velocity.Y, -maxInside, maxInside) + gravityIndex * baseMaxSpeed;

        return new Vector2(
            Mathf.MoveToward(velocity.X, Mathf.Clamp(velocity.X, -maxInside, maxInside), step),
            Mathf.MoveToward(velocity.Y, targetY, step));
    }
}

/// <summary>
/// The ground point rule (2026-12-14; the owner: "all softvolumn should be like that, only check the ground point rather
/// than any parts of the protagonist"): a body is in a soft volume while its <b>ground point</b> is inside the volume's
/// shape, and not otherwise — what is seen under its feet decides.
///
/// The ground point, the same for every kind of body (a fighter on either side, a walking foe, a flyer): the middle of the
/// bottom edge of the body's collision box, in the world — where a walker stands, where a flyer would land — lifted into
/// the body by <c>insetM</c> (<c>Shared/SoftVolume.json</c>), so that a volume laid down on a floor (its bottom edge is
/// the floor's top, where the soles are) holds the body standing in it. Once in, a body stays in until its ground point
/// is <c>edgeMarginM</c> outside the shape (no blip at the edge two tiles share).
/// </summary>
public static class GroundPointRule
{
    private static GroundPointNumbers _numbers;
    private static GroundPointNumbers Numbers => _numbers ??= Balance.Load<SoftVolumeNumbers>(SoftVolumeNumbers.Path).GroundPoint;

    /// <summary>How far over the soles the ground point is, px.</summary>
    public static float InsetPx => Units.Px(Numbers.InsetM);
    /// <summary>How far past a volume's edge a body's ground point goes before the body is out, px.</summary>
    public static float EdgeMarginPx => Units.Px(Numbers.EdgeMarginM);

    /// <summary>The soles of a body whose box is <paramref name="shape"/>: the middle of the box's lowest edge, in the
    /// world (the box as it stands now: a body drawn larger has a larger box).</summary>
    public static Vector2 SolesOf(CollisionShape2D shape)
    {
        Rect2 r = shape.Shape.GetRect();
        Transform2D xf = shape.GlobalTransform;
        Vector2 a = xf * r.Position, b = xf * r.End, c = xf * new Vector2(r.End.X, r.Position.Y), d = xf * new Vector2(r.Position.X, r.End.Y);
        float left = Mathf.Min(Mathf.Min(a.X, b.X), Mathf.Min(c.X, d.X)), right = Mathf.Max(Mathf.Max(a.X, b.X), Mathf.Max(c.X, d.X));
        float bottom = Mathf.Max(Mathf.Max(a.Y, b.Y), Mathf.Max(c.Y, d.Y));
        return new Vector2((left + right) * 0.5f, bottom);
    }

    /// <summary>The ground point of a body whose box is <paramref name="shape"/>.</summary>
    public static Vector2 Of(CollisionShape2D shape) => FromSoles(SolesOf(shape));

    /// <summary>The ground point over a pair of soles.</summary>
    public static Vector2 FromSoles(Vector2 soles) => soles - new Vector2(0f, InsetPx);

    /// <summary>A body's box: its first collision shape that has a shape (the one the body moves and stands with).</summary>
    public static CollisionShape2D BoxOf(Node body)
    {
        if (body == null) return null;
        foreach (Node child in body.GetChildren())
            if (child is CollisionShape2D { Shape: not null } shape) return shape;
        return null;
    }
}

/// <summary>
/// The soft volumes one body is inside, and what they add up to. Players and foes each own
/// one, so both obey the same rule when volumes overlap — a current inside a sea, kelp in
/// water, a waterfall crossing mist. Of the media (the volumes a body is *in*):
///
///   • the lowest StagnationIndex sets the speed cap, and brings its GravityIndex drift;
///   • the highest Drag and ExternalDampingMult apply;
///   • the lowest GravityScale applies — the most buoyant medium wins;
///   • the lowest SinkSpeed among those that set one applies.
///
/// So the strictest of each wins, and kelp growing in the sea is never easier to cross than
/// the sea. <see cref="Flow"/> is the carry velocities added — currents included — with an
/// identical carry counted once, because one stream is laid as several tiles; <see cref="FlowAt"/>
/// adds the moving volumes' carries, one per moving frame (MapObjects.gdd §7a).
/// Outside any medium the set is inert: full gravity, no resistance, no jump support.
///
/// A volume the overlap rule leaves out for the body (<see cref="Omit"/>, <c>OverlapRule</c>: a
/// one-way drawn in front of it holds the body) stays a member and counts for nothing until it is
/// given back.
///
/// Membership is by the ground point (2026-12-14, <see cref="GroundPointRule"/>): the engine's events name the volumes
/// the body's box touches (<see cref="Near"/>: <see cref="Approach"/>, <see cref="Leave"/>), and the body's own tick
/// keeps <see cref="Inside"/> to those that hold its ground point (<see cref="Refresh"/>). <see cref="Enter"/> and
/// <see cref="Exit"/> set membership directly (a model's set, the self-test).
///
/// The set answers for both rules a body can be under (see <see cref="SoftVolume"/>): the
/// passive one (<see cref="Resist"/>) and, for a fighter, swimming
/// (<see cref="SwimVertical"/> then <see cref="Swim"/>, with <see cref="Covers"/> for the
/// surface).
///
/// Before v0.10.9 a body remembered a single volume, so leaving an inner one forgot the outer
/// one it was still standing in.
/// </summary>
public sealed class SoftVolumeSet
{
    private readonly List<SoftVolume> _inside = new();
    // The ground point rule: the volumes the body's box touches (the engine's overlap), of which it is in those that hold
    // its ground point.
    private readonly List<SoftVolume> _near = new();
    // MapObjects.gdd §7a: volumes the body is in whose rule is left out for it now (OverlapRule): they keep their
    // membership, and count for nothing — no medium, no carry, no surface.
    private readonly HashSet<SoftVolume> _omitted = new();
    private readonly List<object> _carriers = new();

    /// <summary>Every volume the body is in — its ground point inside (2026-12-14) — left out or not (the overlap rule
    /// reads them).</summary>
    public IReadOnlyList<SoftVolume> Inside => _inside;

    /// <summary>Every volume the body's box touches (the engine's overlap): the ones it may be in.</summary>
    public IReadOnlyList<SoftVolume> Near => _near;

    /// <summary>True if the body is in <paramref name="volume"/> (left out or not).</summary>
    public bool Contains(SoftVolume volume) => volume != null && _inside.Contains(volume);

    /// <summary>The engine says the body's box touches <paramref name="volume"/>: it may be in it, from the next
    /// <see cref="Refresh"/> on.</summary>
    public void Approach(SoftVolume volume)
    {
        if (volume != null && !_near.Contains(volume)) _near.Add(volume);
    }

    /// <summary>The engine says the body's box has left <paramref name="volume"/> (or the volume is gone or off): the body
    /// is not in it. True if it was.</summary>
    public bool Leave(SoftVolume volume)
    {
        _near.Remove(volume);
        if (!_inside.Remove(volume)) return false;
        Recompute();
        return true;
    }

    /// <summary>
    /// The ground point rule, once a tick: of the volumes the body's box touches, the body is in those whose shape holds
    /// <paramref name="groundPoint"/> — a member until the point is <paramref name="edgeMargin"/> px outside, a newcomer
    /// once it is inside. Fills <paramref name="entered"/> and <paramref name="exited"/> (cleared first) for the body's
    /// cues and its overlap rule. Exact for a volume that turns or moves: its shapes are read where they are now.
    /// </summary>
    public void Refresh(Vector2 groundPoint, float edgeMargin, List<SoftVolume> entered, List<SoftVolume> exited)
    {
        entered.Clear();
        exited.Clear();
        if (_near.Count == 0 && _inside.Count == 0) return;   // near no volume: nothing to ask
        for (int i = _inside.Count - 1; i >= 0; i--)
        {
            SoftVolume volume = _inside[i];
            if (!GodotObject.IsInstanceValid(volume)) continue;   // Prune's
            if (_near.Contains(volume) && volume.IsInsideTree() && volume.Holds(groundPoint, edgeMargin)) continue;
            _inside.RemoveAt(i);
            exited.Add(volume);
        }
        foreach (SoftVolume volume in _near)
        {
            if (!GodotObject.IsInstanceValid(volume) || !volume.IsInsideTree() || _inside.Contains(volume)) continue;
            if (!volume.Covers(groundPoint)) continue;
            _inside.Add(volume);
            entered.Add(volume);
        }
        if (entered.Count > 0 || exited.Count > 0) Recompute();
    }

    /// <summary>True if the overlap rule leaves this volume out for the body now.</summary>
    public bool IsOmitted(SoftVolume volume) => volume != null && _omitted.Contains(volume);

    /// <summary>The overlap rule (MapObjects.gdd §7a) leaves a volume out for this body, or gives it back. A left-out
    /// volume stays a member — the body is still where it is — but adds nothing up.</summary>
    public void Omit(SoftVolume volume, bool omitted)
    {
        if (volume == null) return;
        bool changed = omitted ? _omitted.Add(volume) : _omitted.Remove(volume);
        if (changed) Recompute();
    }

    /// <summary>True while the body is in at least one medium: it is resisted. A fighter's
    /// jump charges are kept full only while it also <see cref="Swims"/> (v0.12.4).</summary>
    public bool InMedium { get; private set; }
    /// <summary>True while at least one of those media is one a fighter swims in — every
    /// map volume is; a character's kit volume may not be.</summary>
    public bool Swims { get; private set; }
    public float StagnationIndex { get; private set; } = 1f;
    public float GravityIndex { get; private set; }
    public float Drag { get; private set; } = 1f;
    public float GravityScale { get; private set; } = 1f;
    public float SinkSpeed { get; private set; }
    public float ExternalDampingMult { get; private set; } = 1f;
    public Vector2 Flow { get; private set; }

    /// <summary>The carry at a body's point: the volumes' steady <see cref="Flow"/> plus, for each
    /// moving volume the body is in, that volume's own velocity there (MapObjects.gdd §7).</summary>
    public Vector2 FlowAt(Vector2 point)
    {
        Vector2 flow = Flow;
        _carriers.Clear();
        foreach (SoftVolume volume in _inside)
        {
            if (!GodotObject.IsInstanceValid(volume) || volume.MotionCarry == null || _omitted.Contains(volume)) continue;
            // The volumes of one moving frame (a windmill's four sails) are one rigid thing: a body in two of them
            // is carried once, as one stream laid as several tiles counts once (MapObjects.gdd §7a).
            object carrier = volume.MotionCarrier ?? volume;
            if (_carriers.Contains(carrier)) continue;
            _carriers.Add(carrier);
            flow += volume.MotionCarry(point);
        }
        return flow;
    }

    /// <summary>The downward speed a swimmer settles on when it stops steering: the medium's
    /// absolute SinkSpeed if it sets one (water), else GravityIndex × the body's top speed.</summary>
    public float Drop(float baseMaxSpeed) => SinkSpeed > 0f ? SinkSpeed : GravityIndex * baseMaxSpeed;

    public void Enter(SoftVolume volume)
    {
        if (volume == null || _inside.Contains(volume)) return;
        _inside.Add(volume);
        Recompute();
    }

    public void Exit(SoftVolume volume)
    {
        if (_inside.Remove(volume)) Recompute();
    }

    /// <summary>A volume the body is in and whose rule counts for it now (not left out by the overlap rule).</summary>
    private bool Counts(SoftVolume volume) => GodotObject.IsInstanceValid(volume) && !_omitted.Contains(volume);

    /// <summary>Drops volumes that were freed without an exit event (a map torn down under a
    /// body). Cheap enough to call every physics tick.</summary>
    public void Prune()
    {
        bool dropped = false;
        for (int i = _near.Count - 1; i >= 0; i--)
            if (!GodotObject.IsInstanceValid(_near[i])) _near.RemoveAt(i);
        for (int i = _inside.Count - 1; i >= 0; i--)
        {
            if (GodotObject.IsInstanceValid(_inside[i])) continue;
            _inside.RemoveAt(i);
            dropped = true;
        }
        if (_omitted.RemoveWhere(v => !GodotObject.IsInstanceValid(v)) > 0) dropped = true;
        if (dropped) Recompute();
    }

    /// <summary>The passive resistance of everything the body is in, for one physics tick.
    /// Call it after gravity, input and a jump launch have been applied to
    /// <paramref name="velocity"/>. Foes use this; so does a fighter that is not swimming.</summary>
    public Vector2 Resist(Vector2 velocity, float baseMaxSpeed, float delta) =>
        InMedium
            ? SoftVolume.Resist(velocity, baseMaxSpeed, delta, StagnationIndex, GravityIndex, Drag, SinkSpeed)
            : velocity;

    /// <summary>
    /// A swimmer's vertical intent for one tick — what stands in for gravity inside a medium.
    /// <paramref name="rise"/> is the held direction: −1 up, +1 down, 0 none.
    ///
    /// Held, it accelerates toward <c>±thrustSpeed + drop</c> exactly as a held Left or Right
    /// accelerates toward ±thrustSpeed: the body's own swimming, plus the drop. Thrust never
    /// brakes: a body already moving faster than its own swimming (a jump launch, a dive into
    /// the volume) is left to the medium, so holding Up cannot make a launch out-rise the air.
    ///
    /// Not held, the medium settles the body on its drop: gravity — the share the medium
    /// leaves of it — takes a rise away, and the body's own friction slows a faster sink.
    /// </summary>
    public float SwimVertical(float velocityY, float rise, float thrustSpeed, float baseMaxSpeed,
        float accel, float friction, float gravity, float delta)
    {
        float drop = Drop(baseMaxSpeed);
        if (rise < 0f)
        {
            float target = -thrustSpeed + drop;
            if (velocityY > target) return Mathf.Max(target, velocityY - accel * delta);
        }
        else if (rise > 0f)
        {
            float target = thrustSpeed + drop;
            if (velocityY < target) return Mathf.Min(target, velocityY + accel * delta);
        }

        float settle = velocityY < drop ? Mathf.Max(gravity * GravityScale, friction) : friction;
        return Mathf.MoveToward(velocityY, drop, settle * delta);
    }

    /// <summary>
    /// The resistance on a swimmer, for one physics tick: call it after input, a jump launch
    /// and <see cref="SwimVertical"/>. Horizontally it is the passive rule to the digit.
    /// Vertically it is the same rule around the drop — the cap is the body's own
    /// ±stagnation·maxSpeed carried down by the drop — so in water a held Up settles on
    /// swimming speed − drop, a held Down on swimming speed + drop.
    /// </summary>
    public Vector2 Swim(Vector2 velocity, float baseMaxSpeed, float delta)
    {
        if (!InMedium) return velocity;
        float maxInside = StagnationIndex * baseMaxSpeed;
        float drop = Drop(baseMaxSpeed);
        float step = SoftVolume.ResistanceStep(StagnationIndex, Drag, delta);
        return new Vector2(
            Mathf.MoveToward(velocity.X, Mathf.Clamp(velocity.X, -maxInside, maxInside), step),
            Mathf.MoveToward(velocity.Y, Mathf.Clamp(velocity.Y, -maxInside + drop, maxInside + drop), step));
    }

    /// <summary>True if a medium a body swims in reaches a world point. Asked about the
    /// top of a fighter's head: can it still swim up, or has it reached the surface? The
    /// head is not the ground point: a sea laid as tiles has the feet in one tile and the head
    /// in the one above, which the body is not IN (2026-12-14) — so every medium the body's box
    /// touches is asked, not only the ones it is in (a model's set, filled by <see cref="Enter"/>,
    /// has none near: its members are asked).</summary>
    public bool Covers(Vector2 globalPoint)
    {
        foreach (SoftVolume volume in _near)
        {
            if (!Counts(volume) || !volume.IsMedium || !volume.Swimmable || !volume.IsInsideTree()) continue;
            if (volume.Covers(globalPoint)) return true;
        }
        foreach (SoftVolume volume in _inside)
        {
            if (!Counts(volume) || !volume.IsMedium || !volume.Swimmable) continue;
            if (volume.Covers(globalPoint)) return true;
        }
        return false;
    }

    /// <summary>
    /// How far a jump rises inside this set's media before the body starts to sink — the
    /// model's own answer, integrated tick by tick the way a fighter integrates it: the
    /// launch tick only resists (a jump overrides what came before it); every later tick
    /// settles toward the drop, then resists. It is a jump with nothing held — a stroke
    /// in mid-volume or a push off the bottom, the same thing — in a medium deep enough that
    /// the body never leaves it. The content check holds a real character against this
    /// number, which is how a controller that dropped the share of gravity would be caught:
    /// the drag alone hides it.
    /// </summary>
    public float PredictJumpRise(float baseMaxSpeed, float jumpSpeed, float gravity, float friction, float delta = 1f / 60f)
    {
        float velocityY = -Mathf.Abs(jumpSpeed), rise = 0f;
        for (int tick = 0; tick < 600 && velocityY < 0f; tick++)
        {
            if (Swims)
            {
                if (tick > 0) velocityY = SwimVertical(velocityY, 0f, 0f, baseMaxSpeed, 0f, friction, gravity, delta);
                velocityY = Swim(new Vector2(0f, velocityY), baseMaxSpeed, delta).Y;
            }
            else
            {
                if (tick > 0) velocityY += gravity * GravityScale * delta;
                velocityY = Resist(new Vector2(0f, velocityY), baseMaxSpeed, delta).Y;
            }
            rise -= velocityY * delta;
        }
        return rise;
    }

    /// <summary>
    /// The vertical speed a swimmer settles on with a direction held (<paramref name="rise"/>:
    /// −1 up, +1 down, 0 none) — the model's own answer, integrated from rest tick by tick
    /// the way a fighter integrates it. The content check holds a real character against it,
    /// and asks it of every shipped kind: a medium nobody can swim up in is a trap.
    /// </summary>
    public float PredictSwimSpeed(float rise, float baseMaxSpeed, float accel, float friction, float gravity,
        float seconds = 3f, float delta = 1f / 60f)
    {
        float velocityY = 0f;
        for (int tick = Mathf.RoundToInt(seconds / delta); tick > 0; tick--)
        {
            velocityY = SwimVertical(velocityY, rise, baseMaxSpeed, baseMaxSpeed, accel, friction, gravity, delta);
            velocityY = Swim(new Vector2(0f, velocityY), baseMaxSpeed, delta).Y;
        }
        return velocityY;
    }

    /// <summary>One stream is laid as several tiles, and a body across the joint of two of
    /// them is in one stream, not two: an identical carry from an earlier volume counts once.</summary>
    private bool AlreadyCarrying(int before, Vector2 flow)
    {
        for (int i = 0; i < before; i++)
            if (Counts(_inside[i]) && _inside[i].Flow == flow) return true;
        return false;
    }

    private void Recompute()
    {
        InMedium = false;
        Swims = false;
        StagnationIndex = 1f;
        GravityIndex = 0f;
        Drag = 1f;
        GravityScale = 1f;
        SinkSpeed = 0f;
        ExternalDampingMult = 1f;
        Flow = Vector2.Zero;

        for (int i = 0; i < _inside.Count; i++)
        {
            SoftVolume volume = _inside[i];
            if (!Counts(volume)) continue;
            if (!AlreadyCarrying(i, volume.Flow)) Flow += volume.Flow;
            if (!volume.IsMedium) continue;

            if (!InMedium || volume.StagnationIndex < StagnationIndex)
            {
                StagnationIndex = volume.StagnationIndex;
                GravityIndex = volume.GravityIndex;
            }
            Drag = InMedium ? Mathf.Max(Drag, volume.Drag) : volume.Drag;
            ExternalDampingMult = InMedium
                ? Mathf.Max(ExternalDampingMult, volume.ExternalDampingMult)
                : volume.ExternalDampingMult;
            GravityScale = Mathf.Min(GravityScale, volume.GravityScale);
            if (volume.SinkSpeed > 0f)
                SinkSpeed = SinkSpeed > 0f ? Mathf.Min(SinkSpeed, volume.SinkSpeed) : volume.SinkSpeed;
            InMedium = true;
            Swims |= volume.Swimmable;
        }
    }

    /// <summary>
    /// Checks the arithmetic of overlapping volumes and the shape of both rules — passive and
    /// swimming — by integrating the same steps a body runs each tick. It builds a few
    /// detached volumes and frees them; nothing enters the tree. So <see cref="Covers"/>, which
    /// needs world transforms, is left to the map content check's probe, as are the shipped
    /// tiles' own numbers: both are measured there on a real character.
    /// </summary>
    public static List<string> SelfTest()
    {
        var failures = new List<string>();
        void Check(bool ok, string what) { if (!ok) failures.Add(what); }
        static bool Near(float a, float b, float tolerance = 0.01f) => Mathf.Abs(a - b) <= tolerance;

        // A typical fighter (CharacterController's defaults), and a slow walker.
        const float runSpeed = 10f * Units.PixelsPerMeter, slowSpeed = 2.8125f * Units.PixelsPerMeter;

        var cloud = new SoftVolume { StagnationIndex = 0.3f };
        var sea = new SoftVolume { StagnationIndex = 0.55f, GravityScale = 0.35f, Drag = 5f, SinkSpeed = Units.Px(3f) };
        // the same sea without buoyancy: all of gravity left
        var heavySea = new SoftVolume { StagnationIndex = 0.55f, GravityScale = 1f, Drag = 5f, SinkSpeed = Units.Px(3f) };
        var kelp = new SoftVolume { StagnationIndex = 0.3f };
        var star = new SoftVolume { StagnationIndex = 0.1f, Swimmable = false };
        var current = new SoftVolume
        {
            IsMedium = false, StagnationIndex = 1f, GravityIndex = 0f, ExternalDampingMult = 1f,
            Flow = new Vector2(Units.Px(4f), 0f),
        };
        // the next tile of the same stream, and a different stream crossing it
        var currentOn = new SoftVolume { IsMedium = false, StagnationIndex = 1f, GravityIndex = 0f, Flow = new Vector2(Units.Px(4f), 0f) };
        var bubbles = new SoftVolume { IsMedium = false, StagnationIndex = 1f, GravityIndex = 0f, Flow = new Vector2(0f, -Units.Px(7f)) };

        try
        {
            var set = new SoftVolumeSet();
            Vector2 moving = new(Units.Px(12.5f), Units.Px(9.375f));
            Check(!set.InMedium && !set.Swims && Near(set.GravityScale, 1f) && set.Flow == Vector2.Zero && Near(set.ExternalDampingMult, 1f),
                "an empty set must be inert: no medium, full gravity, no carry, ordinary damping");
            Check(set.Resist(moving, runSpeed, TestDt) == moving && set.Swim(moving, runSpeed, TestDt) == moving,
                "outside any medium nothing may resist a body");

            // The passive rule in foliage / cloud: the contract since v0.6.18, to the digit.
            set.Enter(cloud);
            Vector2 legacy = set.Resist(moving, runSpeed, TestDt);
            float legacyStep = Units.Gravity * 0.7f * TestDt;
            Check(Near(legacy.X, Units.Px(12.5f) - legacyStep) && Near(legacy.Y, Units.Px(9.375f) - legacyStep),
                "a plain medium must resist a passive body exactly as it did before water existed (g·(1−s) toward s·speed, plus the drift)");
            Check(set.Resist(moving, runSpeed, TestDt) == cloud.ApplyVelocityResistance(moving, runSpeed, TestDt),
                "a body in one volume must be resisted exactly as that volume resists");
            Check(Near(set.Resist(new Vector2(0f, Units.Px(1.25f)), runSpeed, TestDt).Y, Units.Px(1.25f) + legacyStep),
                "inside its cap a plain medium still adds the GravityIndex drift to a passive body");
            Check(set.Swims && Near(set.Swim(moving, runSpeed, TestDt).X, legacy.X),
                "a map volume is swum in, and a swimmer's horizontal resistance is the passive rule to the digit");
            set.Exit(cloud);
            Check(!set.InMedium && !set.Swims, "leaving the only medium must leave the set inert");

            // A kit volume resists but is not swum in; one swimmable medium beside it is enough.
            set.Enter(star);
            Check(set.InMedium && !set.Swims, "a volume that is not Swimmable must leave a fighter on the passive rule");
            set.Enter(cloud);
            Check(set.Swims, "one swimmable medium is enough to swim");
            set.Exit(cloud);
            set.Exit(star);

            // A current inside a sea carries; it does not change what the sea does.
            set.Enter(sea);
            set.Enter(current);
            set.Enter(current);
            Check(set.InMedium && set.Swims && Near(set.StagnationIndex, 0.55f) && Near(set.Drag, 5f) &&
                  Near(set.GravityScale, 0.35f) && Near(set.SinkSpeed, Units.Px(3f)),
                "a current must not change the medium it runs through");
            Check(set.Flow == new Vector2(Units.Px(4f), 0f), "entering the same current twice must not carry twice");
            set.Enter(currentOn);
            Check(set.Flow == new Vector2(Units.Px(4f), 0f),
                "a body across the joint of two tiles of one stream is in one stream: an identical carry must count once");
            set.Enter(bubbles);
            Check(set.Flow == new Vector2(Units.Px(4f), -Units.Px(7f)), "two different streams that cross must both carry");
            set.Exit(current);
            Check(set.Flow == new Vector2(Units.Px(4f), -Units.Px(7f)), "leaving one tile of a stream for the next must not drop its carry");
            set.Exit(bubbles);
            set.Exit(currentOn);
            set.Enter(current);

            // Kelp in the sea: the strictest of each wins.
            set.Enter(kelp);
            Check(Near(set.StagnationIndex, 0.3f) && Near(set.Drag, 5f) && Near(set.GravityScale, 0.35f) && Near(set.SinkSpeed, Units.Px(3f)),
                "overlapping media must combine strictest-first: lowest cap, highest drag, most buoyancy, slowest sink");
            set.Exit(kelp);
            Check(set.InMedium && Near(set.StagnationIndex, 0.55f) && Near(set.SinkSpeed, Units.Px(3f)),
                "leaving an inner volume must not forget the outer one the body is still in");

            set.Exit(sea);
            Check(!set.InMedium && !set.Swims && Near(set.GravityScale, 1f) && set.Flow == new Vector2(Units.Px(4f), 0f),
                "a current alone carries, and is not a medium: full gravity, nothing to swim in");
            Check(set.Resist(moving, runSpeed, TestDt) == moving && set.Swim(moving, runSpeed, TestDt) == moving,
                "a current alone must not resist");

            // Water, the passive rule: every body is held to the sink.
            set.Enter(sea);
            Check(Near(SettlePassive(set, runSpeed).Y, Units.Px(3f), Units.Px(0.015625f)) && Near(SettlePassive(set, slowSpeed).Y, Units.Px(3f), Units.Px(0.015625f)),
                "water must hold every passive body's sink at SinkSpeed, whatever its own top speed");

            // Water, swimming: the body's own 0.55 × speed on either axis, plus the drop.
            float cap = 0.55f * runSpeed;
            Check(Near(set.Drop(runSpeed), Units.Px(3f)) && Near(set.Drop(slowSpeed), Units.Px(3f)), "water's drop is its SinkSpeed, the same for a fast body and a slow one");
            Check(Near(Swum(set, runSpeed, 0f, 0f).Y, Units.Px(3f), Units.Px(0.015625f)), "a swimmer left alone in water must sink at the drop");
            Check(Near(Swum(set, runSpeed, 0f, -1f).Y, -cap + Units.Px(3f), Units.Px(0.015625f)), "swimming up in water must settle on swimming speed − drop");
            Check(Near(Swum(set, runSpeed, 0f, 1f).Y, cap + Units.Px(3f), Units.Px(0.015625f)), "swimming down in water must settle on swimming speed + drop");
            Vector2 across = Swum(set, runSpeed, 1f, 0f);
            Check(Near(across.X, cap, Units.Px(0.015625f)) && Near(across.Y, Units.Px(3f), Units.Px(0.015625f)),
                "swimming sideways must settle on the speed cap while the drop carries the body down");
            Vector2 upAndAcross = Swum(set, runSpeed, 1f, -1f);
            Check(Near(upAndAcross.X, cap, Units.Px(0.015625f)) && Near(upAndAcross.Y, -cap + Units.Px(3f), Units.Px(0.015625f)),
                "the two axes must not share one speed: up-and-across is the full speed on each");
            float push = set.PredictJumpRise(runSpeed, Units.JumpSpeed, Units.Gravity, TestAirFriction);
            float airJump = Units.JumpSpeed * Units.JumpSpeed / (2f * Units.Gravity);
            Check(push > 0.25f * airJump && push < 0.6f * airJump,
                $"a jump in water must be a stroke, well short of an air jump (rose {push:0} px of {airJump:0})");
            Check(NeverOutpacesTheAir(set, runSpeed), "a jump launched in water must never be faster than the same jump in the open, even with Up held");
            set.Exit(sea);
            set.Enter(heavySea);
            float heavyPush = set.PredictJumpRise(runSpeed, Units.JumpSpeed, Units.Gravity, TestAirFriction);
            Check(push > 1.15f * heavyPush,
                $"buoyancy must lengthen a jump in water: the share of gravity a medium leaves is what takes a swimmer's rise away (rose {push:0} px, {heavyPush:0} px with all of gravity)");
            set.Exit(heavySea);
            Check(Near(new SoftVolumeSet().PredictJumpRise(runSpeed, Units.JumpSpeed, Units.Gravity, TestAirFriction), Units.Px(8.265625f), Units.Px(0.03125f)),
                "outside any medium a predicted jump must be the plain ballistic one");

            // Foliage / cloud, swimming (Drag 1): a slow drop, and Up steers as Right does.
            set.Enter(cloud);
            float drift = 0.1f * runSpeed;
            Check(Near(set.Drop(runSpeed), drift), "a plain medium's drop is GravityIndex × the body's top speed");
            Check(Near(Swum(set, runSpeed, 0f, 0f).Y, drift, Units.Px(0.015625f)),
                "a swimmer left alone in a plain medium must float down at its drop, not fall");
            Vector2 held = Swum(set, runSpeed, 1f, -1f);
            Check(held.X > 0.9f * runSpeed,
                "at Drag 1 a held direction outruns the cap — foliage slows a coast, not a run (v0.6.18 behaviour)");
            Check(Near(drift - held.Y, held.X, Units.Px(0.015625f)), "Up must steer exactly as Right does: the same speed, carried down by the drop");
            Check(Near(Swum(set, runSpeed, 0f, 1f).Y - drift, held.X, Units.Px(0.015625f)), "Down must steer exactly as Right does");
            Check(NeverOutpacesTheAir(set, runSpeed), "a jump launched in foliage must never be faster than the same jump in the open, even with Up held");
            set.Exit(cloud);

            // A volume freed under the body (its map was torn down) is forgotten.
            set.Enter(current);
            current.Free();
            current = null;
            set.Prune();
            Check(set.Flow == Vector2.Zero, "a freed volume must stop carrying after Prune");
        }
        finally
        {
            cloud.Free();
            sea.Free();
            heavySea.Free();
            kelp.Free();
            star.Free();
            currentOn.Free();
            bubbles.Free();
            current?.Free();
        }
        return failures;

        // Two seconds from rest under the passive rule: gravity, then resistance.
        static Vector2 SettlePassive(SoftVolumeSet set, float speed)
        {
            Vector2 velocity = Vector2.Zero;
            for (int tick = 0; tick < 120; tick++)
            {
                velocity.Y += Units.Gravity * set.GravityScale * TestDt;
                velocity = set.Resist(velocity, speed, TestDt);
            }
            return velocity;
        }

        // Two seconds from rest as a swimmer, in the order a fighter runs them: the vertical
        // swim (rise: −1 up, +1 down), a held Right (across: 1) or none, then resistance.
        static Vector2 Swum(SoftVolumeSet set, float speed, float across, float rise)
        {
            Vector2 velocity = Vector2.Zero;
            for (int tick = 0; tick < 120; tick++)
            {
                velocity.Y = set.SwimVertical(velocity.Y, rise, speed, speed, TestAirAccel, TestAirFriction, Units.Gravity, TestDt);
                velocity.X = Mathf.MoveToward(velocity.X, across * speed, (across != 0f ? TestAirAccel : TestAirFriction) * TestDt);
                velocity = set.Swim(velocity, speed, TestDt);
            }
            return velocity;
        }

        // A jump launched inside the set with Up held, against the same jump in open air, for
        // the first fifth of a second: the medium may only ever slow it.
        static bool NeverOutpacesTheAir(SoftVolumeSet set, float speed)
        {
            float inside = -Units.JumpSpeed, open = -Units.JumpSpeed;
            for (int tick = 0; tick < 12; tick++)
            {
                if (tick > 0)
                {
                    inside = set.SwimVertical(inside, -1f, speed, speed, TestAirAccel, TestAirFriction, Units.Gravity, TestDt);
                    open += Units.Gravity * TestDt;
                }
                inside = set.Swim(new Vector2(0f, inside), speed, TestDt).Y;
                if (inside < open - 0.01f) return false;
            }
            return true;
        }
    }

    // CharacterController's default momentum, and one physics tick.
    private const float TestAirAccel = 59.375f * Units.PixelsPerMeter, TestAirFriction = 21.875f * Units.PixelsPerMeter, TestDt = 1f / 60f;
}
