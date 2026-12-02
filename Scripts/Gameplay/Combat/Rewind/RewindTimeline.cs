using System.Collections.Generic;
using System.Diagnostics;
using Godot;

/// <summary>
/// The field's tape (Pixolotl.gdd, Shift — RANIBOBER). While a fight runs it records, every
/// physics tick, where each <see cref="IRewindable"/> thing is and the few numbers that thing
/// adds about its own motion: fighters, foes, bosses and every projectile of either side,
/// whoever is on the field. A driver (Pixolotl's Shift) can then wind it back: every recorded
/// thing travels back along its own path, in step, at the driver's <see cref="Rate"/>, until the
/// driver lets go or its own tape runs out.
///
/// <b>A whole trail, not chosen timepoints.</b> One sample per tick per thing, in a ring that
/// holds <see cref="TapeSeconds"/>: 44 bytes a sample, 180 samples for the 3 s tape — under
/// 8 KB a thing, about 0.6 MB with a full field (64 shots, 12 foes, a boss, the player). The
/// rings are pooled, so a fight allocates nothing once it is warm (T40 §2). Sparse keys would
/// save two thirds of that memory and cost the corners: a bounce, a landing or a blink between
/// two keys is cut straight through, unless the recorder also learns to spot each kind of kink.
/// Between two ticks the tape interpolates, so it can run at any speed and stay smooth.
///
/// <b>Rules of the tape.</b>
/// <list type="bullet">
/// <item>Nothing goes back past its own first sample. A <see cref="RewindKind.Shot"/> is
/// unspawned there; a <see cref="RewindKind.Body"/> waits there. The driver's own first
/// sample — its show-up: its spawn, or the Tab switch that brought it in, which makes a new
/// body — ends the rewind for everything.</item>
/// <item>The tape holds motion, not outcomes. Damage dealt, hit registries, HP, deaths,
/// statuses, cooldowns and ammo stay as they are.</item>
/// <item>A rewinding thing does not act: its <c>_Process</c> and <c>_PhysicsProcess</c> are
/// off and an Area's monitoring with them, so nothing new happens while the tape runs back.
/// Something that comes to the field during a rewind waits, switched off, until it ends.</item>
/// <item>A jump too far to be motion (a realm transfer: the realms are 1250 m apart) cuts a
/// thing's tape: it is not dragged back across the gap. That holds during a rewind too —
/// a body a realm takes in or lets out while the tape holds it stays where the realm put it
/// and waits there; if it is the driver, the rewind ends on the spot.</item>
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

    private struct Sample
    {
        public Vector2 Pos;
        public float Rot;
        public RewindState State;
    }

    private sealed class Track
    {
        public Node2D Node;
        public IRewindable Thing;
        public ulong Id;
        public Sample[] Tape;
        public int Head = -1;     // index of the newest sample
        public int Count;
        public bool Whole = true; // the tape still holds this thing's first sample
        public bool Turns;        // its rotation has changed: worth writing back
        public bool Dead;         // left the tree: swept on the next tick
        // ── one rewind ──
        public bool Held;         // this rewind switched its processing off
        public bool Late;         // it came to the field while the tape ran back: it waits
        public bool Gone;         // unspawned by this rewind
        public bool WasProcess, WasPhysics, WasMonitoring;
        public Vector2 Placed;    // where the tape last put it: anything far from here was carried off
    }

    private static RewindTimeline _current;

    private readonly List<Track> _tracks = new();
    private readonly Dictionary<ulong, Track> _byId = new();
    private readonly Stack<Sample[]> _spare = new();
    private int _capacity = 3 * TicksPerSecond + 1;

    private bool _rewinding;
    private Node2D _anchor;
    private Track _anchorTrack;
    private float _cursor;        // ticks behind the newest sample
    private long _tick;           // recorded ticks; a rewind takes back what it wound

    /// <summary>The fight's tape, if there is one.</summary>
    public static RewindTimeline Current =>
        _current != null && IsInstanceValid(_current) && !_current.IsQueuedForDeletion() ? _current : null;

    /// <summary>How much the tape holds.</summary>
    public float TapeSeconds => (_capacity - 1) * TickSeconds;

    public bool Rewinding => _rewinding;

    /// <summary>Tape seconds wound back per second of play. The driver sets it as it likes
    /// while it rewinds; 0 holds the tape still.</summary>
    public float Rate { get; set; }

    /// <summary>Tape seconds this rewind has gone back so far.</summary>
    public float Rewound => _cursor * TickSeconds;

    /// <summary>The driver's own tape has run out: it is at its show-up, or at the tape's end.</summary>
    public bool Exhausted { get; private set; }

    /// <summary>The tick the field is showing: recorded ticks, less what a rewind has wound
    /// back. A mark made at a playhead is passed again when the tape returns to it.</summary>
    public float Playhead => _tick - _cursor;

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
        if (_rewinding) End();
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
        long bytes = System.GC.GetAllocatedBytesForCurrentThread();
        Sweep();
        if (_rewinding) StepRewind();
        else Record();
        StepBytes += System.GC.GetAllocatedBytesForCurrentThread() - bytes;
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
            _spare.Push(track.Tape);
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

    private void Record()
    {
        float cutSq = CutDistance * CutDistance;
        for (int i = 0; i < _tracks.Count; i++)
        {
            Track track = _tracks[i];
            if (track.Dead) continue;
            if (!track.Thing.RewindLive)
            {
                if (track.Count > 0 || !track.Whole) Clear(track, whole: true);
                continue;
            }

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

            ref Sample sample = ref track.Tape[track.Head];
            sample.Pos = pos;
            sample.Rot = rot;
            sample.State = default;
            track.Thing.CaptureRewind(ref sample.State);
        }
        _tick++;
    }

    // ── What a driver asks ───────────────────────────────────────────────────────────

    /// <summary>Tape seconds recorded behind <paramref name="node"/>: how far it could go back.</summary>
    public float Behind(Node2D node)
    {
        Track track = Find(node);
        return track == null || track.Count < 2 ? 0f : (track.Count - 1) * TickSeconds;
    }

    /// <summary>The field's tape stops recording and starts to run back, bounded by
    /// <paramref name="anchor"/>'s own tape. Nothing moves until <see cref="Rate"/> is set.
    /// False when the anchor has no tape to give.</summary>
    public bool Begin(Node2D anchor)
    {
        if (_rewinding) return false;
        Track track = Find(anchor);
        if (track == null || track.Count < 2) return false;
        _anchor = anchor;
        _anchorTrack = track;
        track.Placed = anchor.GlobalPosition;
        _cursor = 0f;
        Rate = 0f;
        Exhausted = false;
        _rewinding = true;
        CueBus.StartAt(CueOwners.World, "rewind", this, anchor.GlobalPosition,
            magnitude: (track.Count - 1) * TickSeconds);
        return true;
    }

    /// <summary>The tape stops where it is: every thing takes the state of the sample it
    /// stands on and goes on from there, what was wound back is dropped from the tape, and
    /// recording resumes. Returns the tape seconds dropped.</summary>
    public float End()
    {
        if (!_rewinding) return 0f;
        _rewinding = false;

        // The driver's own tape bounds how far back the field stands. A driver that is gone, or
        // was carried off mid-rewind (its tape is cut), bounds nothing: the field stops where
        // the cursor is, each thing within its own tape.
        bool anchorHere = _anchorTrack is { Dead: false, Count: > 0 } && IsInstanceValid(_anchor);
        int most = anchorHere ? _anchorTrack.Count - 1 : int.MaxValue;
        int back = Mathf.Clamp(Mathf.RoundToInt(_cursor), 0, most);

        for (int i = 0; i < _tracks.Count; i++)
        {
            Track track = _tracks[i];
            bool wound = track.Held || ReferenceEquals(track, _anchorTrack);
            if (!wound) continue;
            bool here = !track.Dead && IsInstanceValid(track.Node) && track.Node.IsInsideTree();
            // What ended while the tape held it (a bubble that met the ground) stays ended.
            if (here && !track.Late && !track.Gone && track.Count > 0 && track.Thing.RewindLive)
            {
                int drop = Mathf.Min(back, track.Count - 1);
                track.Head = ((track.Head - drop) % _capacity + _capacity) % _capacity;
                track.Count -= drop;
                ref Sample sample = ref track.Tape[track.Head];
                Place(track, sample.Pos, sample.Rot);
                track.Thing.RestoreRewind(in sample.State);
            }
            if (here && track.Held && !track.Gone) Release(track);
            track.Held = track.Late = track.Gone = false;
        }

        _tick -= back;
        _cursor = 0f;
        Rate = 0f;
        _anchor = null;
        _anchorTrack = null;
        CueBus.StopAt(CueOwners.World, "rewind", this);
        return back * TickSeconds;
    }

    /// <summary>The sample <paramref name="node"/> stands on now — the newest one, or during a
    /// rewind the one the tape has reached.</summary>
    public bool Peek(Node2D node, out Vector2 position, out RewindState state)
    {
        Track track = Find(node);
        if (track == null || track.Count == 0) { position = default; state = default; return false; }
        int age = _rewinding ? Mathf.Min(Mathf.RoundToInt(_cursor), track.Count - 1) : 0;
        ref Sample sample = ref At(track, age);
        position = sample.Pos;
        state = sample.State;
        return true;
    }

    /// <summary>The path behind <paramref name="node"/>, newest first, one point every
    /// <paramref name="stride"/> ticks, starting from where the tape stands. Fills
    /// <paramref name="into"/> and returns how many points it wrote. No allocation.</summary>
    public int CopyPath(Node2D node, Vector2[] into, int stride = 1)
    {
        Track track = Find(node);
        if (track == null || into == null || stride < 1) return 0;
        int from = _rewinding ? Mathf.CeilToInt(_cursor) : 0;
        int written = 0;
        for (int age = from; age < track.Count && written < into.Length; age += stride)
            into[written++] = At(track, age).Pos;
        return written;
    }

    private Track Find(Node2D node) =>
        node != null && IsInstanceValid(node) && _byId.TryGetValue(node.GetInstanceId(), out Track track) && !track.Dead
            ? track : null;

    private ref Sample At(Track track, int age) =>
        ref track.Tape[((track.Head - age) % _capacity + _capacity) % _capacity];

    // ── The rewind ──────────────────────────────────────────────────────────────────

    private void StepRewind()
    {
        // The driver is what bounds the rewind; without it the field must not stay held.
        if (_anchorTrack == null || _anchorTrack.Dead || !IsInstanceValid(_anchor) || !_anchor.IsInsideTree())
        {
            End();
            return;
        }

        float limit = _anchorTrack.Count - 1;
        _cursor = Mathf.Min(_cursor + Mathf.Max(0f, Rate), limit);
        Exhausted = _cursor >= limit - 0.0001f;
        int near = (int)_cursor;
        float between = _cursor - near;
        float cutSq = CutDistance * CutDistance;

        for (int i = 0; i < _tracks.Count; i++)
        {
            Track track = _tracks[i];
            if (track.Dead) continue;
            bool anchor = ReferenceEquals(track, _anchorTrack);
            if (!track.Held && !anchor)
            {
                if (!track.Thing.RewindLive)
                {
                    if (track.Count > 0) Clear(track, whole: true);
                    continue;
                }
                Hold(track);
                track.Late = track.Count == 0;
            }
            if (track.Late || track.Gone || track.Count == 0) continue;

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
                    End();
                    return;
                }
                track.Late = true;
                continue;
            }

            int last = track.Count - 1;
            if (near >= last)
            {
                if (!anchor && track.Whole && _cursor > last && track.Thing.RewindKind == RewindKind.Shot)
                {
                    Unspawn(track);
                    continue;
                }
                ref Sample first = ref At(track, last);
                Place(track, first.Pos, first.Rot);
                track.Thing.ScrubRewind(in first.State);
                continue;
            }

            ref Sample a = ref At(track, near);
            ref Sample b = ref At(track, near + 1);
            Place(track, a.Pos.Lerp(b.Pos, between), track.Turns ? Mathf.LerpAngle(a.Rot, b.Rot, between) : a.Rot);
            track.Thing.ScrubRewind(in a.State);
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
        track.Held = true;            // still this rewind's: End clears the flags
        Clear(track, whole: true);
        track.Thing.UnspawnRewind();
        CueBus.EmitAt(CueOwners.World, "rewind.unspawn", at, null);
    }
}
