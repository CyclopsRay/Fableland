namespace Fableland.MapCreation.Runtime;

using System;
using System.Collections.Generic;
using Godot;
using Fableland.MapCreation.Data;

/// <summary>
/// MapObjects.gdd §7 — moves a built map's moving pieces. Every piece is posed from ONE clock by
/// <see cref="ObjectPlacement"/> / <see cref="ObjectMotion"/> — a pure function of fight time — so a
/// seed replays it, a paused fight freezes it (this node pauses with the tree), and a check asks
/// where something is at 3.2 s by setting the time. The clock starts at the arena countdown's end
/// (<see cref="Start"/>); a realm or a local-time skill does not bend it.
///
/// Riders: a solid or one-way collider that moves is an AnimatableBody2D synced to physics, posed
/// before the bodies move (a low physics priority), so Godot carries whoever stands on it. A soft
/// volume that moves is given a carry (<see cref="SoftVolume.MotionCarry"/>): its material's velocity
/// at the body's point.
/// </summary>
public partial class MapObjectMotion : Node
{
    private sealed class Entry
    {
        public Node2D Node;
        public Func<double, ObjectFrame> Pose;
        public Func<double, float> Stretch;   // a flicker's art stretch along y (§7), or null
        public bool Mirror;   // art hosts take the frame's mirror as a scale; physics never does
    }

    private readonly List<Entry> _entries = new();

    /// <summary>When each struck object was last struck (fight time), by object id.</summary>
    private readonly Dictionary<string, double> _struck = new(StringComparer.Ordinal);

    /// <summary>Seconds of fight time.</summary>
    public double Time { get; private set; }
    public bool Running { get; private set; }

    /// <summary>Moving AnimatableBody2D colliders (§14: at most 16 per map).</summary>
    public int MovingBodies { get; private set; }

    public int Count => _entries.Count;

    public MapObjectMotion()
    {
        Name = "MapMotion";
        ProcessPhysicsPriority = -100;   // pose the pieces before any body moves this tick
    }

    /// <summary>Registers a node posed each tick: <paramref name="pose"/> gives its frame in its
    /// parent's space at a time.</summary>
    public void Add(Node2D node, Func<double, ObjectFrame> pose, bool mirror, Func<double, float> stretch = null)
    {
        if (node == null || pose == null) return;
        _entries.Add(new Entry { Node = node, Pose = pose, Mirror = mirror, Stretch = stretch });
        if (node is AnimatableBody2D) MovingBodies++;
        Apply(_entries[^1], Time);
    }

    /// <summary>Starts the clock (the arena calls this at the countdown's end; the Playtest at once).</summary>
    public void Start() => Running = true;

    /// <summary>Holds the clock (a tool that photographs a moment).</summary>
    public void Stop() => Running = false;

    /// <summary>Strikes an object (the bell's toll): its struck parts swing from now and settle
    /// (<see cref="ObjectMotion.IsStruck"/>). A second strike starts the swing again.</summary>
    public void Strike(string objectId)
    {
        if (string.IsNullOrEmpty(objectId)) return;
        _struck[objectId] = Time;
        foreach (Entry e in _entries) Apply(e, Time);
    }

    /// <summary>The time a struck motion of <paramref name="objectId"/> is posed at, at fight time
    /// <paramref name="t"/>: seconds since its last strike, or −1 (at rest) if it was never struck.</summary>
    public double SinceStrike(string objectId, double t) =>
        objectId != null && _struck.TryGetValue(objectId, out double at) ? t - at : -1.0;

    /// <summary>Puts every piece where it is at <paramref name="seconds"/> (checks, the editor's preview).</summary>
    public void SetTime(double seconds)
    {
        Time = seconds;
        foreach (Entry e in _entries) Apply(e, Time);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!Running || _entries.Count == 0) return;
        Time += delta;
        foreach (Entry e in _entries) Apply(e, Time);
    }

    private static void Apply(Entry e, double t)
    {
        if (!GodotObject.IsInstanceValid(e.Node)) return;
        ObjectFrame f = e.Pose(t);
        Vector2 scale = e.Mirror ? new Vector2(f.Flip ? -1f : 1f, 1f) : e.Node.Scale;
        if (e.Stretch != null) scale = new Vector2(scale.X, e.Stretch(t));
        // ONE transform write. A body synced to physics sends each write to the physics server and
        // snaps back to its last synced place, so a Position and then a Rotation sent its OLD place
        // again: moving solids and one-ways never moved (KNOWLEDGE.md, 2026-12-01). Its node shows
        // the new pose after the next physics step.
        e.Node.Transform = new Transform2D(Mathf.DegToRad(f.RotDeg), scale, 0f, new Vector2(f.Origin.X, f.Origin.Y));
    }

    /// <summary>The velocity (px/s) of the material point of a moving frame that is at
    /// <paramref name="world"/> now: what a volume moving with that frame carries a body by.</summary>
    public Vector2 VelocityAt(Func<double, ObjectFrame> pose, Vector2 world)
    {
        const double h = 1.0 / 240.0;
        ObjectFrame now = pose(Time);
        // The point in the frame's own terms (inverse of mirror → turn → move).
        MapPoint d = new MapPoint(world.X, world.Y) - now.Origin;
        MapPoint local = d.Rotated(-now.RotDeg);
        if (now.Flip) local = new MapPoint(-local.X, local.Y);
        MapPoint a = pose(Time - h).Apply(local), b = pose(Time + h).Apply(local);
        MapPoint v = (b - a) * (float)(1.0 / (2.0 * h));
        return Running ? new Vector2(v.X, v.Y) : Vector2.Zero;
    }
}
