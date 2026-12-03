using System;
using System.Collections.Generic;
using System.Diagnostics;
using Godot;

/// <summary>What a driver asks of the field's tape when it starts a rewind
/// (<see cref="RewindTimeline.Begin"/>).</summary>
public struct RewindOrder
{
    /// <summary>The body whose own tape bounds the rewind, and which is wound back with it but
    /// keeps its own ticks (it has a button to read): Pixolotl in her Shift. Null for a rewind
    /// bounded by <see cref="MaxSeconds"/> alone.</summary>
    public Node2D Anchor;
    /// <summary>The rewind ends by itself when this node is gone (the anchor, when null).</summary>
    public Node Owner;
    /// <summary>Which things are wound back; null takes everything on the tape. Asked once,
    /// when the rewind begins.</summary>
    public Func<Node2D, IRewindable, bool> Takes;
    /// <summary>How far back at most; 0 for the whole tape.</summary>
    public float MaxSeconds;
    /// <summary>A thing that comes to the field meanwhile waits, switched off, until the rewind
    /// ends — for a rewind of the whole field, where nothing new may act.</summary>
    public bool HoldsNewcomers;
    /// <summary>Bodies' HP follows the tape too, downward only (<see cref="IRewindable.WindHpDown"/>).</summary>
    public bool WindsHp;
    /// <summary>The loop the timeline raises as the world for as long as it runs, or null.</summary>
    public string Cue;
}

/// <summary>
/// The field's tape (Pixolotl.gdd, Shift and Ultimate). While a fight runs it records, every
/// physics tick, where each <see cref="IRewindable"/> thing is and the few numbers that thing
/// adds about its own motion: fighters, foes, bosses and every projectile of either side,
/// whoever is on the field. A driver can then wind part of it back — a <see cref="Run"/>: the
/// things it takes travel back along their own paths, in step, at the driver's rate, while
/// everything it did not take plays on and goes on being recorded.
///
/// <b>A whole trail, not chosen timepoints.</b> One sample per tick per thing, in a ring that
/// holds <see cref="TapeSeconds"/>: 44 bytes a sample, 180 samples for the 3 s tape — under
/// 8 KB a thing, about 0.6 MB with a full field (64 shots, 12 foes, a boss, the player). The
/// rings are pooled, so recording allocates nothing once it is warm (T40 §2). Sparse keys
/// would save two thirds of that memory and cost the corners: a bounce, a landing or a blink
/// between two keys is cut straight through. Between two ticks the tape interpolates, so it
/// can run at any speed and stay smooth.
///
/// <b>Rules of the tape.</b>
/// <list type="bullet">
/// <item>Nothing goes back past its own first sample. A <see cref="RewindKind.Shot"/> is
/// unspawned there; a <see cref="RewindKind.Body"/> waits there. A run with an anchor ends
/// for all of its things when the anchor's own tape runs out — its show-up: its spawn, or the
/// Tab switch that brought it in, which makes a new body.</item>
/// <item>The tape holds motion, not outcomes. Damage dealt, hit registries, deaths, statuses,
/// cooldowns and ammo stay as they are. HP is recorded, and only a run that asks for it
/// winds it — downward (<see cref="RewindOrder.WindsHp"/>).</item>
/// <item>A thing being wound back does not act: its <c>_Process</c> and
/// <c>_PhysicsProcess</c> are off and an Area's monitoring with them. What a run did not take
/// acts as ever.</item>
/// <item>A jump too far to be motion (a realm transfer: the realms are 1250 m apart) cuts a
/// thing's tape: it is not dragged back across the gap. That holds during a rewind too — a
/// body a realm takes in or lets out while the tape holds it stays where the realm put it; if
/// it is the run's anchor, the run ends on the spot.</item>
/// <item>A thing is in one run at a time. What a run wound back is dropped from that thing's
/// tape, so a thing's tape is always its own path, even when it no longer lines up with the
/// clock of things that played on.</item>
/// </list>
///
/// One per fight, beside the scene's root (<see cref="Ensure"/>): the arena makes it when the
/// party has a fighter who rewinds, and that fighter's own body makes sure of it. It finds its
/// things by watching nodes enter the tree.
/// </summary>
public partial class RewindTimeline : Node2D
{
    public const int TicksPerSecond = 60;
    public const float TickSeconds = 1f / TicksPerSecond;
    /// <summary>A step longer than this in one tick is a transfer, not motion.</summary>
    public static readonly float CutDistance = Units.Px(300f);

    internal struct Sample
    {
        public Vector2 Pos;
        public float Rot;
        public RewindState State;
    }

    internal sealed class Track
    {
        public Node2D Node;
        public IRewindable Thing;
        public ulong Id;
        public Sample[] Tape;
        public int Head = -1;     // index of the newest sample
        public int Count;
        public long Serial;       // samples written, less what rewinds took back: a place on its own path
        public bool Whole = true; // the tape still holds this thing's first sample
        public bool Turns;        // its rotation has changed: worth writing back
        public bool Dead;         // left the tree: swept on the next tick
        // ── one run ──
        public Run Run;           // the rewind that has it, or null: free, and recorded
        public bool Held;         // that run switched its processing off
        public bool Late;         // it waits, it is not wound: a newcomer, or it ended or was carried off meanwhile
        public bool Gone;         // unspawned by that run
        public bool WasProcess, WasPhysics, WasMonitoring;
        public Vector2 Placed;    // where the tape last put it: anything far from here was carried off
    }

    /// <summary>A rewind in progress: some of the field's things winding back in step.</summary>
    public sealed class Run
    {
        internal readonly List<Track> Tracks = new();
        internal readonly List<Node2D> Nodes = new();
        internal Node2D Anchor;
        internal Track AnchorTrack;
        internal Node Owner;
        internal float Cursor;        // ticks behind where each thing stood when the run began
        internal float MaxTicks;
        internal bool HoldsNewcomers, WindsHp;
        internal string Cue;

        /// <summary>Tape seconds wound back per second of play. The driver sets it as it likes;
        /// 0 holds the run's things still.</summary>
        public float Rate { get; set; }
        /// <summary>False once it has ended — by its driver, or by itself.</summary>
        public bool Active { get; internal set; }
        /// <summary>It can go no further: its anchor is at its show-up, or it has wound its
        /// <see cref="RewindOrder.MaxSeconds"/>.</summary>
        public bool Exhausted { get; internal set; }
        /// <summary>Tape seconds wound back so far; once ended, what was dropped from the tape.</summary>
        public float Rewound => Active ? Cursor * TickSeconds : _dropped;
        /// <summary>The things this run took when it began, its anchor included.</summary>
        public IReadOnlyList<Node2D> Members => Nodes;

        internal float _dropped;
    }

    private static RewindTimeline _current;

    private readonly List<Track> _tracks = new();
    private readonly Dictionary<ulong, Track> _byId = new();
    private readonly Stack<Sample[]> _spare = new();
    private readonly List<Run> _runs = new();
    /// <summary>Samples a thing's ring holds: set by <see cref="Ensure"/> from the tape's
    /// length, which is Pixolotl's number (<c>passive.tape.lengthSec</c> in her file).</summary>
    private int _capacity = 2;

    /// <summary>The fight's tape, if there is one.</summary>
    public static RewindTimeline Current =>
        _current != null && IsInstanceValid(_current) && !_current.IsQueuedForDeletion() ? _current : null;

    /// <summary>How much the tape holds.</summary>
    public float TapeSeconds => (_capacity - 1) * TickSeconds;

    /// <summary>Some rewind is in progress.</summary>
    public bool Rewinding => _runs.Count > 0;

    /// <summary>Tape seconds the oldest rewind in progress has wound back (tools read it).</summary>
    public float Rewound => _runs.Count > 0 ? _runs[0].Rewound : 0f;

    /// <summary>Things on the tape now (checks read it).</summary>
    public int TrackCount => _tracks.Count;

    /// <summary>The longest one tick of this node has taken, in microseconds, since
    /// <see cref="ResetCost"/> (T40: measure against the budget).</summary>
    public double WorstStepMicros { get; private set; }
    /// <summary>Managed bytes this node's ticks have allocated since <see cref="ResetCost"/>:
    /// zero once the field is warm (T40 §2).</summary>
    public long StepBytes { get; private set; }
    public void ResetCost() { WorstStepMicros = 0.0; StepBytes = 0; }

    /// <summary>The fight's tape, made if there is none: a child of the scene
    /// <paramref name="from"/> is in, so it ends with that scene. Added deferred — a body asks
    /// from its <c>_Ready</c>, while its scene is still setting up (KNOWLEDGE v0.10.11).</summary>
    public static RewindTimeline Ensure(Node from, float tapeSeconds)
    {
        RewindTimeline now = Current;
        if (now != null) return now;
        if (from == null || !from.IsInsideTree()) return null;

        Node root = from.GetTree().Root;
        Node home = from;
        while (home.GetParent() != null && home.GetParent() != root) home = home.GetParent();

        var made = new RewindTimeline
        {
            Name = "RewindTimeline",
            _capacity = Mathf.Max(2, Mathf.RoundToInt(tapeSeconds * TicksPerSecond) + 1),
            // Before every body: a tick's samples are all taken at the same instant, the
            // state the last tick left.
            ProcessPhysicsPriority = -1000,
        };
        _current = made;
        home.CallDeferred(Node.MethodName.AddChild, made);
        return made;
    }

    public override void _EnterTree()
    {
        // Paired with _ExitTree: the tree outlives this node (T10 §1).
        GetTree().NodeAdded += OnNodeAdded;
        GetTree().NodeRemoved += OnNodeRemoved;
        Scan(GetTree().Root);
    }

    public override void _ExitTree()
    {
        GetTree().NodeAdded -= OnNodeAdded;
        GetTree().NodeRemoved -= OnNodeRemoved;
        for (int i = _runs.Count - 1; i >= 0; i--) End(_runs[i]);
        if (ReferenceEquals(_current, this)) _current = null;
    }

    private void Scan(Node node)
    {
        OnNodeAdded(node);
        foreach (Node child in node.GetChildren()) Scan(child);
    }

    private void OnNodeAdded(Node node)
    {
        if (node is not IRewindable thing || node is not Node2D body) return;
        ulong id = node.GetInstanceId();
        if (_byId.TryGetValue(id, out Track known))
        {
            if (!known.Dead) return;
            known.Dead = false;           // it left and came back within a tick
            Clear(known, whole: true);
            return;
        }
        var track = new Track
        {
            Node = body,
            Thing = thing,
            Id = id,
            Tape = _spare.Count > 0 ? _spare.Pop() : new Sample[_capacity],
        };
        _tracks.Add(track);
        _byId[id] = track;
    }

    private void OnNodeRemoved(Node node)
    {
        if (node is not IRewindable || !_byId.TryGetValue(node.GetInstanceId(), out Track track)) return;
        // Leaving while a rewind holds it: it goes as it was, in case it comes back to a tree.
        if (track.Held && !track.Gone) Release(track);
        track.Dead = true;
    }

    public override void _PhysicsProcess(double delta)
    {
        long started = Stopwatch.GetTimestamp();
        long bytes = GC.GetAllocatedBytesForCurrentThread();
        Sweep();
        for (int i = _runs.Count - 1; i >= 0; i--) Step(_runs[i]);
        Record();
        StepBytes += GC.GetAllocatedBytesForCurrentThread() - bytes;
        double micros = (Stopwatch.GetTimestamp() - started) * 1_000_000.0 / Stopwatch.Frequency;
        if (micros > WorstStepMicros) WorstStepMicros = micros;
    }

    /// <summary>Forget what left the tree; its ring goes back to the pool.</summary>
    private void Sweep()
    {
        for (int i = _tracks.Count - 1; i >= 0; i--)
        {
            Track track = _tracks[i];
            if (!track.Dead) continue;
            _byId.Remove(track.Id);
            if (track.Tape != null) _spare.Push(track.Tape);
            track.Tape = null;
            _tracks[i] = _tracks[^1];
            _tracks.RemoveAt(_tracks.Count - 1);
        }
    }

    private static void Clear(Track track, bool whole)
    {
        track.Head = -1;
        track.Count = 0;
        track.Whole = whole;
        track.Turns = false;
    }

    /// <summary>One sample for every thing no rewind has.</summary>
    private void Record()
    {
        float cutSq = CutDistance * CutDistance;
        for (int i = 0; i < _tracks.Count; i++)
        {
            Track track = _tracks[i];
            if (track.Dead || track.Run != null) continue;
            if (!track.Thing.RewindLive)
            {
                if (track.Count > 0 || !track.Whole) Clear(track, whole: true);
                continue;
            }

            Write(track, cutSq);
        }
    }

    /// <summary>One sample of where a thing is now, at the head of its tape.</summary>
    private void Write(Track track, float cutSq)
    {
        Transform2D pose = track.Node.GlobalTransform;
        Vector2 pos = pose.Origin;
        float rot = pose.Rotation;
        // Carried across a realm's gap: what came before is not a path to walk back.
        if (track.Count > 0 && pos.DistanceSquaredTo(track.Tape[track.Head].Pos) > cutSq)
            Clear(track, whole: false);

        if (track.Count > 0 && !track.Turns && Mathf.Abs(rot - track.Tape[track.Head].Rot) > 0.0005f)
            track.Turns = true;
        track.Head = (track.Head + 1) % _capacity;
        if (track.Count == _capacity) track.Whole = false;   // the oldest sample fell off
        else track.Count++;
        track.Serial++;

        ref Sample sample = ref track.Tape[track.Head];
        sample.Pos = pos;
        sample.Rot = rot;
        sample.State = default;
        track.Thing.CaptureRewind(ref sample.State);
    }

    // ── What a driver asks ───────────────────────────────────────────────────────────

    /// <summary>Tape seconds recorded behind <paramref name="node"/>: how far it could go back.</summary>
    public float Behind(Node2D node)
    {
        Track track = Find(node);
        return track == null || track.Count < 2 ? 0f : (track.Count - 1) * TickSeconds;
    }

    /// <summary>The things the rewind <paramref name="owner"/> drives took when it began (its
    /// anchor included), or null when it drives none. For whoever shows a rewind: it reads
    /// the list, it does not keep it.</summary>
    public IReadOnlyList<Node2D> WoundBy(Node owner)
    {
        for (int i = 0; i < _runs.Count; i++)
            if (ReferenceEquals(_runs[i].Owner, owner)) return _runs[i].Nodes;
        return null;
    }

    /// <summary>How far back, in ticks, the rewind <paramref name="owner"/> drives can carry
    /// <paramref name="node"/> in all: its own limit, or the thing's beginning if that is
    /// nearer. 0 when that rewind does not have it. For whoever shows a rewind.</summary>
    public float ReachOf(Node owner, Node2D node)
    {
        Track track = Find(node);
        if (track?.Run == null || track.Late || track.Gone || !ReferenceEquals(track.Run.Owner, owner)) return 0f;
        return Mathf.Min(track.Run.MaxTicks, Mathf.Max(0, track.Count - 1));
    }

    /// <summary>Whether a rewind is winding <paramref name="node"/> back now.</summary>
    public bool IsWinding(Node2D node)
    {
        Track track = Find(node);
        return track is { Run: not null, Late: false, Gone: false };
    }

    /// <summary>The place of <paramref name="node"/> on its own path, in ticks: it rises by one
    /// for every recorded tick and falls as a rewind winds the thing back. A mark made at a
    /// serial is passed again when the thing returns to it.</summary>
    public float SerialOf(Node2D node)
    {
        Track track = Find(node);
        if (track == null) return 0f;
        return track.Serial - Back(track);
    }

    /// <summary>Starts a rewind: the things it takes stop being recorded and are held, ready to
    /// wind back when <see cref="Run.Rate"/> is set. Null when the anchor has no tape to give,
    /// or is in a rewind already.</summary>
    public Run Begin(in RewindOrder order)
    {
        Track anchorTrack = null;
        if (order.Anchor != null)
        {
            anchorTrack = Find(order.Anchor);
            if (anchorTrack == null || anchorTrack.Count < 2 || anchorTrack.Run != null) return null;
        }

        float most = _capacity - 1;
        var run = new Run
        {
            Anchor = order.Anchor,
            AnchorTrack = anchorTrack,
            Owner = order.Owner ?? order.Anchor,
            MaxTicks = order.MaxSeconds > 0f ? Mathf.Min(most, order.MaxSeconds * TicksPerSecond) : most,
            HoldsNewcomers = order.HoldsNewcomers,
            WindsHp = order.WindsHp,
            Cue = order.Cue,
            Active = true,
        };

        float cutSq = CutDistance * CutDistance;
        for (int i = 0; i < _tracks.Count; i++)
        {
            Track track = _tracks[i];
            if (track.Dead || track.Run != null) continue;
            if (ReferenceEquals(track, anchorTrack))
            {
                track.Placed = track.Node.GlobalPosition;      // wound back, never switched off
            }
            else
            {
                if (track.Count == 0 || !track.Thing.RewindLive) continue;
                if (order.Takes != null && !order.Takes(track.Node, track.Thing)) continue;
                Hold(track);
            }
            // Its newest sample is from the start of the last tick, and it has moved since: one
            // more, of where it stands now, so that it is held exactly there and not a tick back.
            if (track.Thing.RewindLive) Write(track, cutSq);
            track.Run = run;
            track.Late = track.Gone = false;
            run.Tracks.Add(track);
            run.Nodes.Add(track.Node);
        }

        _runs.Add(run);
        if (run.Cue != null)
            CueBus.StartAt(CueOwners.World, run.Cue, this, order.Anchor?.GlobalPosition ?? GlobalPosition,
                magnitude: anchorTrack != null ? (anchorTrack.Count - 1) * TickSeconds : run.MaxTicks * TickSeconds);
        return run;
    }

    /// <summary>The run stops where it is: each of its things takes the state of the sample it
    /// stands on and goes on from there, what was wound back is dropped from its tape, and it
    /// is recorded again. Returns the tape seconds dropped.</summary>
    public float End(Run run)
    {
        if (run == null || !run.Active) return 0f;
        run.Active = false;
        _runs.Remove(run);

        // The anchor's own tape bounds how far back the run's things stand. An anchor that is
        // gone, or was carried off mid-rewind (its tape is cut), bounds nothing: they stop
        // where the cursor is, each within its own tape.
        bool anchorHere = run.AnchorTrack is { Dead: false, Count: > 0 } && IsInstanceValid(run.Anchor);
        int most = anchorHere ? run.AnchorTrack.Count - 1 : int.MaxValue;
        int back = Mathf.Clamp(Mathf.RoundToInt(run.Cursor), 0, Mathf.Min(most, Mathf.RoundToInt(run.MaxTicks)));

        for (int i = 0; i < run.Tracks.Count; i++)
        {
            Track track = run.Tracks[i];
            if (!ReferenceEquals(track.Run, run)) continue;
            bool here = !track.Dead && IsInstanceValid(track.Node) && track.Node.IsInsideTree();
            // What ended while the tape held it (a bubble that met the ground) stays ended.
            if (here && !track.Late && !track.Gone && track.Count > 0 && track.Thing.RewindLive)
            {
                int drop = Mathf.Min(back, track.Count - 1);
                track.Head = ((track.Head - drop) % _capacity + _capacity) % _capacity;
                track.Count -= drop;
                track.Serial -= drop;
                ref Sample sample = ref track.Tape[track.Head];
                Place(track, sample.Pos, sample.Rot);
                track.Thing.RestoreRewind(in sample.State);
            }
            if (here && track.Held && !track.Gone) Release(track);
            track.Held = track.Late = track.Gone = false;
            track.Run = null;
        }

        run._dropped = back * TickSeconds;
        run.Cursor = 0f;
        run.Rate = 0f;
        if (run.Cue != null) CueBus.StopAt(CueOwners.World, run.Cue, this);
        return run._dropped;
    }

    /// <summary>The sample <paramref name="node"/> stands on now — the newest one, or during a
    /// rewind the one the tape has reached.</summary>
    public bool Peek(Node2D node, out Vector2 position, out RewindState state)
    {
        Track track = Find(node);
        if (track == null || track.Count == 0) { position = default; state = default; return false; }
        ref Sample sample = ref At(track, Mathf.Min(Mathf.RoundToInt(Back(track)), track.Count - 1));
        position = sample.Pos;
        state = sample.State;
        return true;
    }

    /// <summary>The sample <paramref name="node"/> stood on <paramref name="seconds"/> ago, or
    /// its oldest if its tape is shorter. Returns how many tape seconds back that sample is.</summary>
    public float PeekBack(Node2D node, float seconds, out Vector2 position, out RewindState state)
    {
        Track track = Find(node);
        if (track == null || track.Count == 0) { position = default; state = default; return 0f; }
        int age = Mathf.Clamp(Mathf.RoundToInt(Back(track) + seconds * TicksPerSecond), 0, track.Count - 1);
        ref Sample sample = ref At(track, age);
        position = sample.Pos;
        state = sample.State;
        return age * TickSeconds;
    }

    /// <summary>The path behind <paramref name="node"/>, newest first, one point every
    /// <paramref name="stride"/> ticks, starting from where the tape stands. Fills
    /// <paramref name="into"/> and returns how many points it wrote. No allocation.</summary>
    public int CopyPath(Node2D node, Vector2[] into, int stride = 1)
    {
        Track track = Find(node);
        if (track == null || into == null || stride < 1) return 0;
        int written = 0;
        for (int age = Mathf.CeilToInt(Back(track)); age < track.Count && written < into.Length; age += stride)
            into[written++] = At(track, age).Pos;
        return written;
    }

    private Track Find(Node2D node) =>
        node != null && IsInstanceValid(node) && _byId.TryGetValue(node.GetInstanceId(), out Track track) && !track.Dead
            ? track : null;

    /// <summary>How many ticks a rewind has this thing behind its newest sample.</summary>
    private static float Back(Track track) =>
        track.Run != null && !track.Late && !track.Gone ? Mathf.Min(track.Run.Cursor, Mathf.Max(0, track.Count - 1)) : 0f;

    private ref Sample At(Track track, int age) =>
        ref track.Tape[((track.Head - age) % _capacity + _capacity) % _capacity];

    // ── A rewind's tick ─────────────────────────────────────────────────────────────

    private void Step(Run run)
    {
        // The driver is what bounds a rewind; without it its things must not stay held.
        if (run.Owner != null && (!IsInstanceValid(run.Owner) || !run.Owner.IsInsideTree()))
        {
            End(run);
            return;
        }
        if (run.Anchor != null && (run.AnchorTrack.Dead || !IsInstanceValid(run.Anchor) || !run.Anchor.IsInsideTree()))
        {
            End(run);
            return;
        }

        float limit = run.MaxTicks;
        if (run.AnchorTrack != null) limit = Mathf.Min(limit, run.AnchorTrack.Count - 1);
        run.Cursor = Mathf.Min(run.Cursor + Mathf.Max(0f, run.Rate), limit);
        run.Exhausted = run.Cursor >= limit - 0.0001f;
        int near = (int)run.Cursor;
        float between = run.Cursor - near;
        float cutSq = CutDistance * CutDistance;

        if (run.HoldsNewcomers) AdoptNewcomers(run);

        for (int i = 0; i < run.Tracks.Count; i++)
        {
            Track track = run.Tracks[i];
            if (track.Dead || !ReferenceEquals(track.Run, run)) continue;
            if (track.Late || track.Gone || track.Count == 0) continue;
            bool anchor = ReferenceEquals(track, run.AnchorTrack);

            // It ended while the tape held it: it is not moved any more.
            if (!anchor && !track.Thing.RewindLive)
            {
                Clear(track, whole: true);
                track.Late = true;
                continue;
            }
            // Carried across a realm's gap while the tape held it: the realm's word stands.
            if (track.Node.GlobalPosition.DistanceSquaredTo(track.Placed) > cutSq)
            {
                Clear(track, whole: false);
                if (anchor)
                {
                    End(run);
                    return;
                }
                track.Late = true;
                continue;
            }

            int last = track.Count - 1;
            if (near >= last)
            {
                if (!anchor && track.Whole && run.Cursor > last && track.Thing.RewindKind == RewindKind.Shot)
                {
                    Unspawn(track);
                    continue;
                }
                ref Sample first = ref At(track, last);
                Place(track, first.Pos, first.Rot);
                track.Thing.ScrubRewind(in first.State);
                if (run.WindsHp) track.Thing.WindHpDown(in first.State);
                continue;
            }

            ref Sample a = ref At(track, near);
            ref Sample b = ref At(track, near + 1);
            Place(track, a.Pos.Lerp(b.Pos, between), track.Turns ? Mathf.LerpAngle(a.Rot, b.Rot, between) : a.Rot);
            track.Thing.ScrubRewind(in a.State);
            if (run.WindsHp) track.Thing.WindHpDown(in a.State);
        }
    }

    /// <summary>A rewind of the whole field holds what comes to it meanwhile: it waits.</summary>
    private void AdoptNewcomers(Run run)
    {
        for (int i = 0; i < _tracks.Count; i++)
        {
            Track track = _tracks[i];
            if (track.Dead || track.Run != null || !track.Thing.RewindLive) continue;
            Hold(track);
            track.Run = run;
            track.Late = true;
            track.Gone = false;
            run.Tracks.Add(track);
        }
    }

    private static void Place(Track track, Vector2 pos, float rot)
    {
        track.Placed = pos;
        track.Node.GlobalPosition = pos;
        if (track.Turns) track.Node.GlobalRotation = rot;
    }

    private static void Hold(Track track)
    {
        Node2D node = track.Node;
        track.Held = true;
        track.Placed = node.GlobalPosition;
        track.WasProcess = node.IsProcessing();
        track.WasPhysics = node.IsPhysicsProcessing();
        node.SetProcess(false);
        node.SetPhysicsProcess(false);
        if (node is Area2D area)
        {
            track.WasMonitoring = area.Monitoring;
            area.Monitoring = false;
        }
    }

    private static void Release(Track track)
    {
        Node2D node = track.Node;
        track.Held = false;
        node.SetProcess(track.WasProcess);
        node.SetPhysicsProcess(track.WasPhysics);
        // Something that ended meanwhile keeps the monitoring its own ending set.
        if (node is Area2D area && track.Thing.RewindLive) area.Monitoring = track.WasMonitoring;
    }

    /// <summary>Wound back past its launch: it is handed back as it was before the rewind
    /// held it, and then leaves the field.</summary>
    private void Unspawn(Track track)
    {
        Vector2 at = At(track, track.Count - 1).Pos;
        Release(track);
        track.Gone = true;
        track.Held = true;            // still its run's: End clears the flags
        Clear(track, whole: true);
        track.Thing.UnspawnRewind();
        CueBus.EmitAt(CueOwners.World, "rewind.unspawn", at, null);
    }
}
