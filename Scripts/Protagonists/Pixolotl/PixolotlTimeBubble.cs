using Godot;
using System.Collections.Generic;
using Fableland.Data;

/// <summary>
/// Pixolotl's ultimate (v0.15; the owner's design of 2026-12-02 — Pixolotl.gdd, Ultimate).
/// The rewind of everything, which her Shift no longer is.
///
/// <list type="number">
/// <item><b>The cast, 1.5 s.</b> A wave runs out from her to 8 m at once: this is where it will
/// land. A bubble then grows from her body to that edge. Both stay centred on her — she moves
/// and fights through the cast, and the bubble forms where she is when it is full.</item>
/// <item><b>The catch.</b> Everything inside that is not hers is caught: a body takes 20 and
/// is stunned 0.5 s; a shot hangs where it is. She gets back half the HP she lost over the
/// last 3 s.</item>
/// <item><b>The rewind.</b> What was caught is wound back along its own path, 3 s of it (or
/// to its beginning — a shot wound past its launch is unspawned), on the field's tape at
/// Shift's pace. It cannot move or act. A body's HP follows the tape DOWN only: a heal it got
/// in those seconds is taken back, a wound is not given back. And its HP is held: whatever
/// hits or heals it meanwhile is banked and lands, all at once, when the rewind ends.</item>
/// </list>
///
/// Everything else plays on: her, her bubbles, her team's shots, and whatever was outside.
/// Dead things are not on the tape and nothing comes back to life.
///
/// A node of the arena, not of her body: a Tab switch or her death mid-way strands nothing —
/// the bubble finishes where it is, and <see cref="_ExitTree"/> hands back whatever it holds.
/// It draws its own wave and bubble (a placeholder, like her garland); the trails and the
/// paper-cut figures of what it winds back are presentation's (<c>RewindEchoView</c>).
/// </summary>
public partial class PixolotlTimeBubble : Node2D
{
    public enum Phase { Casting, Caught, Rewinding, Over }

    public const string CueOwner = "pixolotl";
    private const float FadeSeconds = 0.45f;

    private sealed class Catch
    {
        public Node2D Node;
        public IHpHold Hold;
        public PixolotlShell Shell;
        public bool Banking;
    }

    private readonly List<Catch> _caught = new();
    private readonly List<Node2D> _bodies = new();
    private Pixolotl _owner;
    /// <summary>The numbers of the Pixolotl who cast it, kept from <see cref="Begin"/>: it
    /// finishes on them even when a Tab has taken her off the field.</summary>
    private PixolotlNumbers _n;
    private CombatSide _side;
    private float _radius;
    private float _damageMultiplier = 1f;
    private float _age;            // since the press
    private float _phaseAge;       // since this phase began
    private float _fade = 1f;
    private RewindTimeline _tape;
    private RewindTimeline.Run _run;

    public Phase Stage { get; private set; } = Phase.Casting;
    /// <summary>The radius it lands with, in world pixels.</summary>
    public float Radius => _radius;
    /// <summary>The bubble's radius now: growing through the cast, full from the catch on.</summary>
    public float GrownRadius
    {
        get
        {
            if (Stage != Phase.Casting || _n == null) return _radius;
            float t = Mathf.Clamp(_age / Mathf.Max(0.0001f, _n.Ult.CastSec), 0f, 1f);
            float body = Units.Px(1f);
            return Mathf.Lerp(body, _radius, 1f - (1f - t) * (1f - t));     // quick off her body, easing to the edge
        }
    }
    /// <summary>The bodies it caught (a shot it caught is on the run's list, not here).</summary>
    public IReadOnlyList<Node2D> CaughtBodies => _bodies;
    /// <summary>The rewind of what it caught, once the bubble has formed.</summary>
    public RewindTimeline.Run Run => _run;
    /// <summary>Everything it caught, bodies and shots (checks read it).</summary>
    public int CaughtCount => _run?.Members.Count ?? 0;
    /// <summary>Whether this bubble also catches what is of her side — never herself. The
    /// game's switch is her file's (<see cref="PixoUlt.TakesHerSide"/>: no); a check or
    /// a debug page may throw it on one bubble before it forms.</summary>
    public bool TakesHerSide { get => _takesHerSide ?? (_n != null && _n.Ult.TakesHerSide); set => _takesHerSide = value; }
    private bool? _takesHerSide;

    public void Begin(Pixolotl owner, float damageMultiplier)
    {
        _owner = owner;
        _n = owner.Numbers;
        _side = owner.Side;
        _radius = Units.Px(_n.Ult.RadiusM);
        _damageMultiplier = damageMultiplier;
        _tape = RewindTimeline.Ensure(owner, _n.Passive.Tape.LengthSec);
        GlobalPosition = owner.FeedbackCenter;
        CueBus.Emit(owner, "ult.cast", size: _radius, magnitude: _n.Ult.CastSec);
    }

    private bool OwnerHere => _owner != null && IsInstanceValid(_owner) && _owner.IsInsideTree() && !_owner.IsDefeated;

    public override void _PhysicsProcess(double delta)
    {
        if (_n == null) return;        // not begun: nothing to grow
        float dt = (float)delta;
        _age += dt;
        _phaseAge += dt;

        switch (Stage)
        {
            case Phase.Casting:
                // Always centred on her. If she has left the field it finishes where it is.
                if (OwnerHere) GlobalPosition = _owner.FeedbackCenter;
                if (_age >= _n.Ult.CastSec) Form();
                break;
            case Phase.Caught:
                if (_run == null || !_run.Active) { Finish(); break; }
                if (_phaseAge >= _n.Ult.CatchStunSec) Roll();
                break;
            case Phase.Rewinding:
                if (_run == null || !_run.Active || _run.Exhausted) { Finish(); break; }
                _run.Rate = Pixolotl.ReelRate(_n.Skill1, _phaseAge);
                break;
            case Phase.Over:
                _fade = Mathf.Max(0f, 1f - _phaseAge / FadeSeconds);
                if (_fade <= 0f) QueueFree();
                break;
        }
    }

    public override void _Process(double delta) => QueueRedraw();

    private void Enter(Phase phase)
    {
        Stage = phase;
        _phaseAge = 0f;
    }

    /// <summary>The bubble is full: it catches what is inside it, here.</summary>
    private void Form()
    {
        Vector2 centre = GlobalPosition;
        Enter(Phase.Caught);

        // The tape takes them now and holds them still (Rate 0) through the stun.
        _run = _tape != null && IsInstanceValid(_tape)
            ? _tape.Begin(new RewindOrder { Owner = this, MaxSeconds = _n.Ult.RewindSec, WindsHp = true, Takes = Takes })
            : null;

        Node2D striker = OwnerHere ? _owner : null;
        if (_run != null)
        {
            foreach (Node2D node in _run.Members)
            {
                if (node is not ICombatTarget body) continue;
                // The stun is the tape's: it holds them still for those 0.5 s before it rolls. The
                // hit itself lays none — a held body's clocks stand, so a stun timer set now
                // would still be waiting, whole, when the rewind lets it go.
                float dealt = body.TakeHit(new HitInfo(_n.Ult.CatchDamage * _damageMultiplier, Vector2.Zero, 0f)
                    .FromRanged(CueOwner, "ult.catch", striker), centre);
                if (dealt > 0f && OwnerHere) _owner.ReportDamageDealt(dealt);
                if (!IsInstanceValid(node) || body.CurrentHp <= 0f) continue;     // the catch itself finished it
                Vector2 at = node is IFeedbackBody shown ? shown.FeedbackCenter : node.GlobalPosition;
                float diameter = Mathf.Max(Units.Px(1.4f), body.HitRadius * 2.4f);
                _caught.Add(new Catch { Node = node, Hold = node as IHpHold, Shell = PixolotlShell.Wrap(node, at, diameter, time: true) });
                _bodies.Add(node);
            }
        }

        // Only herself is not affected — and she gets back half of what those seconds cost her.
        if (OwnerHere && _tape != null && IsInstanceValid(_tape))
        {
            _tape.PeekBack(_owner, _n.Ult.RewindSec, out _, out RewindState then);
            float owed = _n.Ult.HealShare * Mathf.Max(0f, then.F0 - _owner.CurrentHP);
            if (owed > 0f) _owner.Heal(owed);
        }

        CueBus.EmitAt(CueOwner, "ult.catch", centre, this, _side, variant: CaughtCount, size: _radius,
            magnitude: _n.Ult.CatchStunSec, ownerClass: CueOwners.Fighter);
    }

    /// <summary>What the bubble catches: whatever is on the tape, inside it, and not hers.</summary>
    private bool Takes(Node2D node, IRewindable thing)
    {
        if (ReferenceEquals(node, _owner)) return false;                          // only herself is not affected
        if (!TakesHerSide && thing.RewindSide == _side) return false;             // nor what is hers
        float reach = 0f;
        if (node is ICombatTarget body)
        {
            if (body.Invincible || body.CurrentHp <= 0f) return false;
            reach = body.HitRadius;
        }
        // Another realm's space is 1250 m off: the distance alone keeps it out.
        return node.GlobalPosition.DistanceTo(GlobalPosition) - reach <= _radius;
    }

    /// <summary>The stun is over: the tape starts to roll, and their HP is held from here.</summary>
    private void Roll()
    {
        Enter(Phase.Rewinding);
        foreach (Catch caught in _caught)
        {
            if (!IsInstanceValid(caught.Node) || caught.Hold == null) continue;
            caught.Hold.BeginHpHold();
            caught.Banking = true;
        }
        CueBus.StartAt(CueOwner, "ult.rewind", this, GlobalPosition, _side, variant: _caught.Count, size: _radius,
            magnitude: _n.Ult.RewindSec, ownerClass: CueOwners.Fighter);
    }

    /// <summary>The rewind is over: everything goes on from where it stands, and what was
    /// banked lands.</summary>
    private void Finish()
    {
        if (Stage == Phase.Over) return;
        bool rolled = Stage == Phase.Rewinding;
        float wound = _run?.Rewound ?? 0f;
        LetGo();
        Enter(Phase.Over);
        if (rolled) CueBus.StopAt(CueOwner, "ult.rewind", this, ownerClass: CueOwners.Fighter);
        CueBus.EmitAt(CueOwner, "ult.release", GlobalPosition, this, _side, variant: _caught.Count, size: _radius,
            magnitude: wound, ownerClass: CueOwners.Fighter);
    }

    /// <summary>Hand back everything this node holds: the tape's things first (they take their
    /// state and tick again), then each body's HP (the bank lands, and may end it), then the
    /// shells.</summary>
    private void LetGo()
    {
        if (_run is { Active: true } && _tape != null && IsInstanceValid(_tape)) _tape.End(_run);
        foreach (Catch caught in _caught)
        {
            bool here = IsInstanceValid(caught.Node);
            if (here && caught.Shell != null && IsInstanceValid(caught.Shell))
            {
                CueBus.EmitAt(CueOwner, "ult.shell.pop", caught.Shell.GlobalPosition, null, _side,
                    size: caught.Shell.Diameter * 0.5f, ownerClass: CueOwners.Projectile);
                caught.Shell.QueueFree();
            }
            if (caught.Banking && here) caught.Hold.EndHpHold();
            caught.Banking = false;
            caught.Shell = null;
        }
    }

    public override void _ExitTree()
    {
        // The arena is closing, or this node was freed mid-way: nothing stays held.
        bool rolled = Stage == Phase.Rewinding;
        LetGo();
        if (rolled) CueBus.StopAt(CueOwner, "ult.rewind", this, ownerClass: CueOwners.Fighter);
        Stage = Phase.Over;
    }

    // ── Drawn here until it has art: the first wave, the growing bubble, the caught ring ──
    private static readonly Color TimeCyan = new("3df6ff");
    private static readonly Color HerPink = new("ff8fcf");

    public override void _Draw()
    {
        if (_n == null) return;
        float stroke = Units.ViewPx(3f);

        if (Stage == Phase.Casting)
        {
            // The first wave: out to the edge almost at once, then the edge stays marked.
            float wave = Mathf.Clamp(_age / Mathf.Max(0.0001f, _n.Ult.WaveSec), 0f, 1f);
            float waveRadius = _radius * wave;
            float settle = Mathf.Clamp((_age - _n.Ult.WaveSec) / 0.25f, 0f, 1f);
            DrawArc(Vector2.Zero, waveRadius, 0f, Mathf.Tau, 72, new Color(TimeCyan, Mathf.Lerp(0.95f, 0.45f, settle)),
                Mathf.Lerp(stroke * 2.5f, stroke, settle));

            float r = GrownRadius;
            DrawCircle(Vector2.Zero, r, new Color(TimeCyan, 0.20f));
            DrawArc(Vector2.Zero, r, 0f, Mathf.Tau, 72, new Color(HerPink, 0.95f), stroke * 1.6f);
            DrawArc(Vector2.Zero, r * 0.94f, 0f, Mathf.Tau, 72, new Color(Colors.White, 0.5f), stroke * 0.7f);
            return;
        }

        // Formed: the bubble stands where it caught, its rim turning backwards, and thins out.
        float left = Stage == Phase.Over ? _fade
            : Stage == Phase.Rewinding && _run != null ? 1f - 0.5f * Mathf.Clamp(_run.Rewound / _n.Ult.RewindSec, 0f, 1f)
            : 1f;
        DrawCircle(Vector2.Zero, _radius, new Color(TimeCyan, 0.17f * left));
        DrawArc(Vector2.Zero, _radius, 0f, Mathf.Tau, 72, new Color(TimeCyan, 0.9f * left), stroke * 1.6f);
        const int Teeth = 36;
        float turn = -_age * 1.6f;                       // counter-clockwise: the reel runs back
        for (int i = 0; i < Teeth; i++)
        {
            float a = turn + i * Mathf.Tau / Teeth;
            var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            DrawLine(dir * (_radius - Units.ViewPx(14f)), dir * _radius, new Color(HerPink, 0.85f * left), stroke);
        }
    }
}
