using Godot;
using System;

/// <summary>
/// A pressure-plate request for the arena's <see cref="ArenaEnvironmentController"/>.
/// It owns only player contact, its collision box and where its wave will run (<see cref="Course"/>); the controller
/// owns the tsunami's warning, presentation, wind, wave spawn, restoration, and cooldown.
/// </summary>
public partial class TsunamiTrigger : Area2D
{
    /// <summary>Raised once when an armed player contact requests the tsunami event.
    /// The arena controller subscribes and must call <see cref="SetArmed"/> after its
    /// own cooldown finishes. Scene-bound trigger → arena wiring is the intended edge
    /// for this C# event; the controller unsubscribes in its _ExitTree.</summary>
    public event Action<TsunamiTrigger> Activated;

    [Export] public PackedScene TsunamiScene;

    /// <summary>The plate. A trigger tile's is its tile's footprint (<c>TsunamiTriggers.ForTile</c>); the legacy
    /// arena's button keeps this one.</summary>
    [Export] public Vector2 BoxSize = new(Units.Px(1f), Units.Px(1f));

    /// <summary>Where its wave runs: from which side, across what, on which floor, up to which safe line. Set by
    /// whoever builds the trigger — a map's event (<c>MapEventRunner</c>), a trigger tile (<c>TsunamiTriggers</c>),
    /// the legacy arena (<c>GameManager</c>). Without one the storm rises and no wave comes (an error says so).</summary>
    public TsunamiCourse? Course { get; set; }

    private bool _armed = true;

    public override void _Ready()
    {
        SetCollisionLayerValue(Units.LayerHazard, true);
        SetCollisionMaskValue(Units.LayerPlayer, true);
        AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = BoxSize } });
        BodyEntered += OnBodyEntered;
        QueueRedraw();
        // A trigger a map's builder placed joins the arena's storm by itself (in a run as in the Playtest); one the
        // arena or the Playtest registered already is left as it is.
        CallDeferred(MethodName.JoinArena);
    }

    private void JoinArena()
    {
        if (!IsInsideTree() || Activated != null) return;
        if (GetTree().GetFirstNodeInGroup("arena_environment") is ArenaEnvironmentController env) env.RegisterTsunamiTrigger(this);
    }

    private void OnBodyEntered(Node2D body)
    {
        if (!_armed || body is not CharacterController || TsunamiScene == null) return;
        if (Activated == null)
        {
            GD.PushError("TsunamiTrigger: activated without an ArenaEnvironmentController subscriber.");
            return;
        }

        _armed = false;
        Activated.Invoke(this);
        QueueRedraw();
    }

    /// <summary>Controller-only arming gate. The trigger never owns duration/cooldown data.</summary>
    public void SetArmed(bool armed) { _armed = armed; QueueRedraw(); }

    /// <summary>Whether the environment has armed it (calm, not sweeping, not recovering).</summary>
    public bool Armed => _armed;

    /// <summary>True once an arena's storm listens to it.</summary>
    public bool Joined => Activated != null;

    /// <summary>Starts the tsunami without a body walking in: a map event fires it (MapObjects.gdd
    /// §9 — the calm and linger triggers). Does nothing while disarmed.</summary>
    public bool Fire()
    {
        if (!_armed || TsunamiScene == null || Activated == null) return false;
        _armed = false;
        Activated.Invoke(this);
        QueueRedraw();
        return true;
    }

    public override void _Draw()
    {
        var rect = new Rect2(-BoxSize / 2f, BoxSize);
        Color fill = _armed ? new Color(0.9f, 0.75f, 0.1f, 0.9f) : new Color(0.35f, 0.35f, 0.35f, 0.65f);
        Color edge = _armed ? new Color(1f, 0.9f, 0.3f, 1f) : new Color(0.65f, 0.65f, 0.65f, 0.85f);
        DrawRect(rect, fill);
        DrawRect(rect, edge, false, Units.ViewPx(3f));
    }
}
