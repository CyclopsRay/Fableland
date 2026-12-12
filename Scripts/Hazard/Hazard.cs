using Godot;
using System.Collections.Generic;

/// <summary>
/// Base for a stationary, always-on environmental hazard box: while a player or
/// foe body overlaps it, <see cref="ApplyTick"/> fires immediately on contact and
/// then every <see cref="TickInterval"/> seconds for as long as they stay inside.
/// The collision shape is built from <see cref="BoxSize"/> at ready time — the
/// same field the debug telegraph draws from — so the two can never drift apart.
/// </summary>
public abstract partial class Hazard : Area2D
{
    [Export] public Vector2 BoxSize = new Vector2(Units.Px(2f), Units.Px(2f));
    [Export] public float TickInterval = 0.25f;
    /// <summary>What this hazard is, for feedback — the tag of its <c>hazard</c>/<c>tick</c>
    /// cue ("lava", "spike"). Empty takes the class's own kind (<see cref="DefaultCueKind"/>):
    /// one script serves several scenes, and the scene is what knows which it is.</summary>
    [Export] public string CueKind = "";

    /// <summary>The kind a hazard of this class is when its scene names none.</summary>
    protected virtual string DefaultCueKind => "damage";

    /// <summary>The tag this hazard's cues carry.</summary>
    public string Kind => string.IsNullOrEmpty(CueKind) ? DefaultCueKind : CueKind;

    private readonly Dictionary<Node2D, float> _timers = new();
    private IReadOnlyList<Shape2D> _runtimeShapes;
    private IReadOnlyList<Vector2> _runtimeShapePositions;
    private Rect2 _runtimeDebugBounds;

    /// <summary>
    /// Optional pre-Ready setup used by an orchestration-owned map runtime. It preserves the
    /// existing simple <see cref="BoxSize"/> contract for scene-authored hazards while allowing
    /// an authored map effect area (including a circle, polygon, or sub-cell mask) to remain
    /// exact at runtime. This API intentionally accepts only engine collision data, never map
    /// definitions, so Hazard stays in the GAMEPLAY layer.
    /// </summary>
    public void ConfigureRuntimeCollision(IReadOnlyList<Shape2D> shapes,
        IReadOnlyList<Vector2> shapePositions, Rect2 debugBounds)
    {
        if (shapes == null || shapePositions == null || shapes.Count == 0 || shapes.Count != shapePositions.Count)
        {
            GD.PushError("Hazard: runtime collision configuration is invalid.");
            return;
        }
        _runtimeShapes = shapes;
        _runtimeShapePositions = shapePositions;
        _runtimeDebugBounds = debugBounds;
        BoxSize = debugBounds.Size;
    }

    public override void _Ready()
    {
        SetCollisionLayerValue(Units.LayerHazard, true);
        SetCollisionMaskValue(Units.LayerPlayer, true);
        SetCollisionMaskValue(Units.LayerFoes, true);

        if (_runtimeShapes == null)
        {
            AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = BoxSize } });
        }
        else
        {
            for (int i = 0; i < _runtimeShapes.Count; i++)
                AddChild(new CollisionShape2D { Shape = _runtimeShapes[i], Position = _runtimeShapePositions[i] });
        }

        BodyEntered += OnBodyEntered;
        BodyExited += OnBodyExited;
        QueueRedraw();
    }

    private void OnBodyEntered(Node2D body)
    {
        if (body is not CharacterController && body is not BaseFoe) return;
        if (body is BaseFoe { FeelsTheMap: false }) return;   // the soul: no terrain, no tick, no tick cue
        _timers[body] = 0f;   // tick immediately on first contact
    }

    private void OnBodyExited(Node2D body) => _timers.Remove(body);

    public override void _PhysicsProcess(double delta)
    {
        if (_timers.Count == 0) return;
        float dt = (float)delta;

        var bodies = new List<Node2D>(_timers.Keys);
        foreach (Node2D body in bodies)
        {
            if (!IsInstanceValid(body)) { _timers.Remove(body); continue; }
            float t = _timers[body] - dt;
            if (t <= 0f)
            {
                t += TickInterval;
                ApplyTick(body);
            }
            _timers[body] = t;
        }
    }

    /// <summary>Apply this hazard's effect to a body that's due for a tick.</summary>
    protected abstract void ApplyTick(Node2D body);

    /// <summary>Route an effect to whichever target type it is. Hazard ticks bypass
    /// combat i-frames (see CharacterController.ApplyHazard) since they reapply
    /// every <see cref="TickInterval"/>, faster than the post-hit invuln window.
    /// Each delivered tick raises one <c>hazard</c>/<c>tick</c> cue at the victim.</summary>
    protected void Deliver(Node2D body, float damage, Vector2 knockback,
                           float fireStack = 0f, float frozenStack = 0f, float toxicStack = 0f)
    {
        if (body is CharacterController c)
        {
            if (damage > 0f || knockback != Vector2.Zero) c.ApplyHazard(damage, knockback);
            if (fireStack > 0f) c.AddFireStack(fireStack);
            if (frozenStack > 0f) c.AddFrozenStack(frozenStack);
            if (toxicStack > 0f) c.AddToxicStack(toxicStack);
        }
        else if (body is BaseFoe e)
        {
            if (damage > 0f || knockback != Vector2.Zero) e.ApplyHazard(damage, knockback);
            if (fireStack > 0f) e.AddFireStack(fireStack);
            if (frozenStack > 0f) e.AddFrozenStack(frozenStack);
            if (toxicStack > 0f) e.AddToxicStack(toxicStack);
        }
        else return;
        RaiseTickCue(body, damage > 0f ? damage : fireStack + frozenStack + toxicStack);
    }

    /// <summary>The cue for one tick on one body: owner <c>hazard</c>, action <c>tick</c>,
    /// tag = <see cref="Kind"/>, at the victim, magnitude = the damage (or the status points)
    /// the tick applies. A hazard that does not go through <see cref="Deliver"/> calls this
    /// itself. A tick stops nobody: it is not a hit.</summary>
    protected void RaiseTickCue(Node2D body, float magnitude)
    {
        if (body == null || !body.IsInsideTree()) return;
        CueBus.EmitAt(CueOwners.Hazard, "tick", body.GlobalPosition, this,
            (body as IFeedbackBody)?.Side ?? CombatSide.Player, size: Mathf.Max(BoxSize.X, BoxSize.Y) * 0.5f, magnitude: magnitude, tag: Kind,
            extents: BoxSize * 0.5f);
    }

    /// <summary>True when a subclass shows a picture of its own (the seagull's puddle): the
    /// tinted box below is the look of a hazard that has none, and would paint over it.</summary>
    protected virtual bool HasOwnArt => false;

    public override void _Draw()
    {
        if (HasOwnArt) return;
        if (_runtimeShapes == null)
        {
            // Scene-authored hazard with no art of its own: the tinted box IS its look.
            var box = new Rect2(-BoxSize / 2f, BoxSize);
            DrawRect(box, TintFill);
            DrawRect(box, TintEdge, false, Units.ViewPx(3f));
            return;
        }

        // Map-authored hazard: the tile's sprite is drawn by the map, so a filled box would
        // paint over the art it describes. Keep the telegraph as an outline only — still the
        // true hit bounds, from the same shapes the collision uses.
        DrawRect(_runtimeDebugBounds, TintEdge, false, Units.ViewPx(2f));
    }

    protected abstract Color TintFill { get; }
    protected abstract Color TintEdge { get; }
}
