namespace Fableland.MapCreation.Runtime;

using System;
using System.Collections.Generic;
using Godot;
using Fableland.Data;
using Fableland.Liquids;
using Fableland.MapCreation.Data;

/// <summary>
/// `lavaTrap` — a lava machine of the Kingdom of Horror (KingdomOfHorror.gdd §5.8; the owner, 2026-12-11: "lava
/// machines that will turn the floor into lava pool, so you have to be careful of what to touch and what to
/// avoid"). The Witch's Cauldron, the Pumpkin Furnace, the Lava Wheel and the Lava Gargoyle are each one kind with
/// this behaviour and one numeric file (<c>Data/Balance/Obstacles/&lt;numbers&gt;.json</c>, <see cref="LavaTrapNumbers"/>).
///
/// It runs <b>Idle → Warn → Pour → Cool → Idle</b>. What trips it out of Idle is its file's <c>trigger.mode</c>:
/// <list type="bullet">
/// <item><c>strike</c>: a blow of the player's side on it (its struck circle, <see cref="LavaTrapTarget"/>);</item>
/// <item><c>touch</c>: a fighter of the player's side in its own trigger collider, or on a plate linked to it
///   (<see cref="TrapPlateBehaviour"/>; any machine can be tripped by a plate);</item>
/// <item><c>clock</c>: idle <c>trigger.armSec</c> (its first wait plus the placed object's prop <c>delaySec</c>, so
///   two clocks on one map run out of step), then it trips itself.</item>
/// </list>
/// Warning, its moving part rocks and the machine glows; pouring, the part stands at its pour angle and its spout
/// (a socket of the kind) is a source of the map's liquids (Liquids.gdd §7), so the stream fills the basins under
/// it; cooling, it rights itself and cannot be tripped. A trip while it warns, pours or cools is ignored. With
/// <c>blow.stops</c>, a blow while it warns or pours stops it at once and it rests <c>blow.restSec</c> before its
/// clock runs again. A blow never hurts it.
///
/// The kind's behaviour entry carries the art's measures: <c>numbers</c> (its file's id; a placed object's prop
/// of that name overrides), <c>part</c>, <c>restDeg</c>, <c>pourDeg</c>, <c>warnShakeDeg</c>, <c>spinDps</c>,
/// <c>spinPourDps</c>, <c>turnSec</c>, <c>spout</c> (a socket, default <c>attach:spout</c>), <c>hitRadiusM</c>
/// and <c>collider</c> (its trigger). Angles are the part's own, as painted; a FlipX object mirrors its spout,
/// its stream and its struck circle, and its art host mirrors the part.
/// </summary>
public partial class LavaTrapBehaviour : Node
{
    public const string Type = "lavaTrap";
    /// <summary>Every machine on the map is in this group (a plate finds its machine here).</summary>
    public const string Group = "lava_traps";
    private const string DefaultSpout = "attach:spout";
    private const float WarnHz = 7f;          // how fast it rocks while it warns
    private const float GlowHz = 4f;          // how fast it pulses while it warns
    private static readonly Color PourGlow = new(1.3f, 1.12f, 0.92f);

    public enum Phase { Idle, Warn, Pour, Cool, Rest }

    private readonly MapBehaviourContext _ctx;
    private readonly HashSet<(ulong, string, string, int)> _hitsThisFrame = new();
    private ulong _hitFrame = ulong.MaxValue;
    private double _time, _lastBlow = double.NegativeInfinity;
    private int _source = -1;
    private Node2D _part, _host;
    private int _seeks;
    private Color _hostModulate = Colors.White;
    private bool _glowing;
    private float _spin;
    private Area2D _touch;
    private string _partName;
    private float _restDeg, _pourDeg, _shakeDeg, _spinDps, _spinPourDps, _turnSec;

    // ── What its file says ────────────────────────────────────────────────────────────────
    public LavaTrapNumbers N { get; private set; }
    /// <summary>Its numeric file under <c>res://Data/Balance/</c>, from its kind's <c>numbers</c>.</summary>
    public string NumbersPath { get; private set; }
    public LavaTrapMode Mode => N?.Trigger.Mode ?? LavaTrapMode.Clock;

    // ── State (read by the checks) ────────────────────────────────────────────────────────
    public string ObjectId => _ctx.Object.Id;
    /// <summary>The map's physics node it was built under (a plate looks for its machine under the same one).</summary>
    public Node Physics => _ctx.Physics;
    public Phase State { get; private set; } = Phase.Idle;
    /// <summary>Seconds left in its state (Idle: a clock's wait; 0 for a machine that waits to be tripped).</summary>
    public float Left { get; private set; }
    public bool Pouring => State == Phase.Pour;
    public int Trips { get; private set; }
    public int Pours { get; private set; }
    public int Stops { get; private set; }
    /// <summary>Trips while it warned, poured or cooled: nothing happened.</summary>
    public int Ignored { get; private set; }
    /// <summary>Blows that counted (one an attack, <c>trigger.gapSec</c> apart).</summary>
    public int Blows { get; private set; }
    /// <summary>What tripped it last: strike, touch, clock or plate:&lt;its id&gt;.</summary>
    public string LastTrip { get; private set; }
    /// <summary>Its source in the map's liquids (−1: none, a map with no liquids).</summary>
    public int Source => _source;
    public LiquidWorld Liquids => _ctx.Liquids;
    /// <summary>Its spout, world px: where its stream leaves.</summary>
    public Vector2 Spout { get; private set; }
    /// <summary>Where a blow lands on it (world px) and how far round, or none.</summary>
    public LavaTrapTarget Target { get; private set; }
    /// <summary>Its part's turn as drawn now (without the spin and the rock), degrees.</summary>
    public float ShownDeg { get; private set; }
    public Node2D PartNode => _part;
    /// <summary>The pour began (true) or stopped (false).</summary>
    public event Action<bool> PourChanged;
    public event Action<Phase> StateChanged;

    public LavaTrapBehaviour(MapBehaviourContext ctx)
    {
        _ctx = ctx;
        Name = ctx.Object.Id + "_lavaTrap";
    }

    private bool Open => _ctx.Motion == null || (IsInstanceValid(_ctx.Motion) && _ctx.Motion.Running);

    public override void _Ready()
    {
        AddToGroup(Group);
        string id = _ctx.Text("numbers", null)?.Trim();
        if (string.IsNullOrEmpty(id))
        {
            GD.PushError($"[{_ctx.LogTag}] {_ctx.Kind.Id}: lavaTrap names no numeric file ('numbers': an id under Data/Balance/{LavaTrapNumbers.Folder}).");
            SetPhysicsProcess(false);
            return;
        }
        NumbersPath = LavaTrapNumbers.PathOf(id);
        try { N = Balance.Load<LavaTrapNumbers>(NumbersPath); }
        catch (Exception e)
        {
            GD.PushError($"[{_ctx.LogTag}] {_ctx.Kind.Id}: lavaTrap's numbers '{NumbersPath}' do not read: {e.Message}");
            SetPhysicsProcess(false);
            return;
        }

        _partName = _ctx.Text("part", null);
        _restDeg = _ctx.Number("restDeg", 0f);
        _pourDeg = _ctx.Number("pourDeg", _restDeg);
        _shakeDeg = _ctx.Number("warnShakeDeg", 0f);
        _spinDps = _ctx.Number("spinDps", 0f);
        _spinPourDps = _ctx.Number("spinPourDps", _spinDps);
        _turnSec = Mathf.Max(0.01f, _ctx.Number("turnSec", 0.3f));
        ShownDeg = _restDeg;

        float side = _ctx.Object.FlipX ? -1f : 1f;
        var origin = new Vector2(_ctx.Object.X, _ctx.Object.Y);
        string spoutName = _ctx.Text("spout", DefaultSpout);
        SocketDef spout = _ctx.Kind.Sockets?.Find(s => s.Name == spoutName);
        if (spout == null) GD.PushError($"[{_ctx.LogTag}] {_ctx.Kind.Id}: lavaTrap needs a socket named '{spoutName}' (where it pours from).");
        Spout = origin + new Vector2((spout?.Point.X ?? 0f) * side, spout?.Point.Y ?? 0f);

        // What a blow lands on and what a touch is felt in: its trigger collider, if it has one.
        var trigger = _ctx.Target(ColliderRoles.Trigger);
        SampledCollider zone = trigger?.Collider;
        if (Mode == LavaTrapMode.Strike || N.Blow.Stops)
        {
            Vector2 centre;
            float fallback = Units.Px(1f);
            if (zone != null)
            {
                var (minX, minY, maxX, maxY) = MapGeometry.Bounds(zone.Outline());
                centre = new Vector2((minX + maxX) * 0.5f, (minY + maxY) * 0.5f);
                fallback = Mathf.Max(Units.Px(0.5f), Mathf.Max(maxX - minX, maxY - minY) * 0.5f);
            }
            else if (_ctx.Kind.Parts?.Find(p => p.Name == _partName) is PartDef part)
                centre = origin + new Vector2(part.Origin.X * side, part.Origin.Y);
            else centre = origin + new Vector2(0f, -fallback);
            float hit = _ctx.Number("hitRadiusM", float.NaN);
            Target = new LavaTrapTarget(this, _ctx.Object.Id + "_struck", float.IsNaN(hit) ? fallback : Units.Px(hit)) { Position = centre };
            _ctx.Physics.AddChild(Target);
        }
        if (Mode == LavaTrapMode.Touch && zone != null)
        {
            _touch = TouchArea(zone, _ctx.Object.Id + "_touch");
            _ctx.Physics.AddChild(_touch);
        }

        // Its spout: a source of the map's liquids, off until it pours.
        if (_ctx.Liquids != null)
        {
            float down = Mathf.DegToRad(N.Pour.SpoutDeg);
            var leaving = new Vector2(side * Mathf.Cos(down), Mathf.Sin(down)) * Units.Px(N.Pour.SpoutMps);
            _source = _ctx.Liquids.AddSource(N.Pour.Liquid, Spout, leaving, N.Pour.FlowM2PerSec);
            if (_source < 0) GD.PushError($"[{_ctx.LogTag}] {_ctx.Kind.Id}: its pour names a liquid with no numeric file ('{N.Pour.Liquid}').");
            _ctx.Liquids.SetSourceOn(_source, false);
        }

        State = Phase.Idle;
        Left = Mode == LavaTrapMode.Clock ? N.Trigger.ArmSec + Mathf.Max(0f, _ctx.Number("delaySec", 0f)) : 0f;
        SetPhysicsProcess(true);
    }

    // ── Its clock ─────────────────────────────────────────────────────────────────────────

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        if (N == null) return;
        if (Open)
        {
            _time += delta;
            if (State == Phase.Idle && _touch != null && PlayerSideIn(_touch)) Trip("touch");
            Advance(dt);
        }
        Show(dt);
    }

    private void Advance(float dt)
    {
        if (State == Phase.Idle)
        {
            if (Mode != LavaTrapMode.Clock) return;
            Left -= dt;
            if (Left <= 0f) Trip("clock");
            return;
        }
        Left -= dt;
        for (int guard = 0; guard < 4 && Left <= 0f; guard++)
        {
            float over = -Left;
            switch (State)
            {
                case Phase.Warn: Enter(Phase.Pour, N.Cycle.PourSec); break;
                case Phase.Pour: Enter(Phase.Cool, N.Cycle.CoolSec); break;
                case Phase.Cool:
                case Phase.Rest: Enter(Phase.Idle, Mode == LavaTrapMode.Clock ? N.Trigger.ArmSec : 0f); return;
                default: return;
            }
            Left -= over;
        }
    }

    /// <summary>Sets it off, if it is idle (else the trip is ignored and counted). <paramref name="by"/> says what did:
    /// strike, touch, clock, or a plate. Nothing happens while the map's clock is stopped (before the countdown ends).</summary>
    public bool Trip(string by)
    {
        if (N == null || !Open) return false;
        if (State != Phase.Idle)
        {
            Ignored++;
            return false;
        }
        Trips++;
        LastTrip = by;
        Enter(Phase.Warn, N.Cycle.WarnSec);
        if (N.Cycle.WarnSec <= 0f) Enter(Phase.Pour, N.Cycle.PourSec);
        return true;
    }

    private void Enter(Phase phase, float sec)
    {
        bool poured = Pouring;
        State = phase;
        Left = sec;
        if (phase == Phase.Pour) Pours++;
        if (Pouring != poured)
        {
            _ctx.Liquids?.SetSourceOn(_source, Pouring);
            PourChanged?.Invoke(Pouring);
        }
        StateChanged?.Invoke(phase);
    }

    /// <summary>A blow of the player's side (through <see cref="LavaTrapTarget"/>): it trips a strike machine that
    /// is idle, and stops one whose file says so while it warns or pours. It takes no damage.</summary>
    public float Receive(HitInfo hit, Vector2 sourcePos)
    {
        if (N == null || !Open) return 0f;
        ulong frame = Engine.GetPhysicsFrames();
        if (frame != _hitFrame)
        {
            _hitFrame = frame;
            _hitsThisFrame.Clear();
        }
        ulong attacker = hit.Attacker != null && IsInstanceValid(hit.Attacker) ? hit.Attacker.GetInstanceId() : 0UL;
        if (!_hitsThisFrame.Add((attacker, hit.CueOwner, hit.CueAction, hit.CueVariant)) || _time - _lastBlow < N.Trigger.GapSec)
            return 0f;
        _lastBlow = _time;
        Blows++;
        if (N.Blow.Stops && State is Phase.Warn or Phase.Pour)
        {
            Stops++;
            Enter(Phase.Rest, N.Blow.RestSec);
            if (N.Blow.RestSec <= 0f) Enter(Phase.Idle, Mode == LavaTrapMode.Clock ? N.Trigger.ArmSec : 0f);
            return 0f;
        }
        if (Mode == LavaTrapMode.Strike) Trip("strike");
        return 0f;
    }

    // ── What shows ────────────────────────────────────────────────────────────────────────

    private void Show(float dt)
    {
        bool hot = State is Phase.Warn or Phase.Pour;
        float goal = State == Phase.Pour ? _pourDeg : _restDeg;
        float rate = Mathf.Max(Mathf.Abs(_pourDeg - _restDeg), 1f) / _turnSec;
        ShownDeg = Mathf.MoveToward(ShownDeg, goal, rate * dt);
        if (Open) _spin = Mathf.PosMod(_spin + (hot ? _spinPourDps : _spinDps) * dt, 360f);
        float rock = State == Phase.Warn && _shakeDeg != 0f ? _shakeDeg * Mathf.Sin((float)_time * Mathf.Tau * WarnHz) : 0f;

        if ((_host == null || !IsInstanceValid(_host)) && _seeks < 30) FindArt();
        if (_part != null && IsInstanceValid(_part)) _part.RotationDegrees = ShownDeg + _spin + rock;
        if (_host == null || !IsInstanceValid(_host)) return;
        if (hot)
        {
            if (!_glowing) _hostModulate = _host.Modulate;
            _glowing = true;
            float pulse = State == Phase.Warn ? 0.5f + 0.5f * Mathf.Sin((float)_time * Mathf.Tau * GlowHz) : 1f;
            _host.Modulate = _hostModulate * Colors.White.Lerp(PourGlow, pulse);
        }
        else if (_glowing)
        {
            _glowing = false;
            _host.Modulate = _hostModulate;
        }
    }

    private void FindArt()
    {
        _seeks++;
        _host = _ctx.ArtHost(GetTree());
        _part = string.IsNullOrEmpty(_partName) ? null : _host?.GetNodeOrNull<Node2D>("Part_" + _partName);
    }

    // ── Shared with the plates ────────────────────────────────────────────────────────────

    /// <summary>The machine built from the placed object <paramref name="objectId"/> under the same map physics, or null.</summary>
    public static LavaTrapBehaviour Find(Node physics, string objectId)
    {
        if (physics == null || string.IsNullOrEmpty(objectId) || !physics.IsInsideTree()) return null;
        foreach (Node n in physics.GetTree().GetNodesInGroup(Group))
            if (n is LavaTrapBehaviour t && IsInstanceValid(t) && t.ObjectId == objectId && t.Physics == physics) return t;
        return null;
    }

    /// <summary>An area over a trigger collider's bounds that sees the bodies of both sides (the caller asks whose).</summary>
    public static Area2D TouchArea(SampledCollider c, string name)
    {
        var (minX, minY, maxX, maxY) = MapGeometry.Bounds(c.Outline());
        var area = new Area2D
        {
            Name = name,
            Position = new Vector2((minX + maxX) * 0.5f, (minY + maxY) * 0.5f),
            Monitoring = true,
            Monitorable = false,
            CollisionLayer = 0,
            CollisionMask = 0,
        };
        area.SetCollisionMaskValue(Units.LayerPlayer, true);
        area.SetCollisionMaskValue(Units.LayerFoes, true);
        area.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = new Vector2(Mathf.Max(maxX - minX, 4f), Mathf.Max(maxY - minY, 4f)) } });
        return area;
    }

    /// <summary>Is a living body of the player's side (a protagonist, a helper) in the area? Foes, souls and a boss never are.</summary>
    public static bool PlayerSideIn(Area2D area)
    {
        if (area == null || !GodotObject.IsInstanceValid(area) || !area.IsInsideTree() || !area.Monitoring) return false;
        foreach (Node2D body in area.GetOverlappingBodies())
            if (body is ICombatTarget { Side: CombatSide.Player } target && target.CurrentHp > 0f) return true;
        return false;
    }
}

/// <summary>
/// `trapPlate` — what sets a lava machine off from somewhere else (KingdomOfHorror.gdd §5.8): a glowing root, a
/// pedal, a loose stone. Its kind has a trigger collider; the placed object's prop <c>machine</c> names the machine's
/// object id. While a fighter of the player's side stands in its trigger and the machine is idle, the machine is
/// tripped (so a plate held down sets it off again as soon as it can be). Its picture sinks <c>sinkM</c> while pressed.
/// </summary>
public partial class TrapPlateBehaviour : Node
{
    public const string Type = "trapPlate";
    private readonly MapBehaviourContext _ctx;
    private Area2D _area;
    private LavaTrapBehaviour _machine;
    private bool _warned;
    private Node2D _host;
    private int _seeks;
    private Vector2 _hostRest;
    private Color _hostModulate = Colors.White;
    private float _sinkPx;
    private double _time;
    private const float EmberHz = 0.8f;       // the look, not a number of the game: an idle plate breathes like an ember
    private static readonly Color Ember = new(1.55f, 1.25f, 0.9f);

    /// <summary>The object id of the machine it sets off (its prop <c>machine</c>).</summary>
    public string MachineId { get; }
    public bool Pressed { get; private set; }
    /// <summary>Times a fighter of the player's side stepped onto it.</summary>
    public int Presses { get; private set; }
    /// <summary>Times it set its machine off.</summary>
    public int Tripped { get; private set; }
    public Area2D Area => _area;

    public TrapPlateBehaviour(MapBehaviourContext ctx)
    {
        _ctx = ctx;
        Name = ctx.Object.Id + "_trapPlate";
        MachineId = ctx.Text("machine", null)?.Trim();
    }

    public LavaTrapBehaviour Machine
    {
        get
        {
            if (_machine == null || !IsInstanceValid(_machine)) _machine = LavaTrapBehaviour.Find(_ctx.Physics, MachineId);
            return _machine;
        }
    }

    private bool Open => _ctx.Motion == null || (IsInstanceValid(_ctx.Motion) && _ctx.Motion.Running);

    public override void _Ready()
    {
        if (string.IsNullOrEmpty(MachineId))
            GD.PushWarning($"[{_ctx.LogTag}] {_ctx.Object.Id}: a trapPlate names no machine (its prop 'machine': a lavaTrap's object id).");
        var target = _ctx.Target(ColliderRoles.Trigger);
        if (target == null)
        {
            GD.PushError($"[{_ctx.LogTag}] {_ctx.Kind.Id}: trapPlate needs a trigger collider.");
            SetPhysicsProcess(false);
            return;
        }
        _area = LavaTrapBehaviour.TouchArea(target.Value.Collider, _ctx.Object.Id + "_plate");
        _ctx.Physics.AddChild(_area);
        _sinkPx = Units.Px(_ctx.Number("sinkM", 0.08f));
        SetPhysicsProcess(true);
    }

    public override void _PhysicsProcess(double delta)
    {
        bool now = LavaTrapBehaviour.PlayerSideIn(_area);
        if (now != Pressed)
        {
            if (now) Presses++;
            Pressed = now;
            Sink();
        }
        if (!now || !Open || string.IsNullOrEmpty(MachineId)) return;
        LavaTrapBehaviour machine = Machine;
        if (machine == null)
        {
            if (!_warned) GD.PushWarning($"[{_ctx.LogTag}] {_ctx.Object.Id}: its machine '{MachineId}' is no lavaTrap on this map.");
            _warned = true;
            return;
        }
        if (machine.State == LavaTrapBehaviour.Phase.Idle && machine.Trip("plate:" + _ctx.Object.Id)) Tripped++;
    }

    private Node2D Host()
    {
        if ((_host == null || !IsInstanceValid(_host)) && _seeks < 30)
        {
            _seeks++;
            _host = _ctx.ArtHost(GetTree());
            if (_host != null) { _hostRest = _host.Position; _hostModulate = _host.Modulate; }
        }
        return _host != null && IsInstanceValid(_host) ? _host : null;
    }

    private void Sink()
    {
        if (Host() is { } host) host.Position = _hostRest + new Vector2(0f, Pressed ? _sinkPx : 0f);
    }

    /// <summary>The look (v0.18.3): at play zoom a root is a hand high, so it breathes like an ember, and burns bright while
    /// it is pressed or its machine warns or pours — a fighter sees where not to step.</summary>
    public override void _Process(double delta)
    {
        _time += delta;
        if (Host() is not { } host) return;
        bool awake = Pressed || (!string.IsNullOrEmpty(MachineId) && Machine is { } m
                                 && m.State is LavaTrapBehaviour.Phase.Warn or LavaTrapBehaviour.Phase.Pour);
        float glow = awake ? 1f : 0.5f + 0.5f * Mathf.Sin((float)_time * Mathf.Tau * EmberHz);
        host.Modulate = _hostModulate * Colors.White.Lerp(Ember, glow);
    }
}

/// <summary>Where a blow lands on a lava machine: a circle on the Foe side that hands each hit to its machine. It is
/// no foe (<see cref="IObstacleTarget"/>: no kill count, no drops; aim assist passes it over while a foe is near).</summary>
public partial class LavaTrapTarget : Area2D, IObstacleTarget
{
    private readonly LavaTrapBehaviour _owner;
    private readonly float _radius;

    public LavaTrapTarget() { }

    public LavaTrapTarget(LavaTrapBehaviour owner, string name, float radius)
    {
        _owner = owner;
        _radius = radius;
        Name = name;
    }

    public override void _EnterTree() => AddToGroup(CombatTargets.EnemyGroup);

    public override void _Ready()
    {
        CollisionLayer = 0;
        SetCollisionLayerValue(Units.LayerFoes, true);
        CollisionMask = 0;
        AddChild(new CollisionShape2D { Shape = new CircleShape2D { Radius = _radius } });
    }

    public CombatSide Side => CombatSide.Foe;
    public float HitRadius => _radius;
    public float MaxHP => 1f;
    public float CurrentHp => 1f;
    public bool Invincible => false;
    public ulong TargetId => _owner?.GetInstanceId() ?? GetInstanceId();
    public float TakeHit(HitInfo hit, Vector2 sourcePos) => _owner != null && IsInstanceValid(_owner) ? _owner.Receive(hit, sourcePos) : 0f;
    public void SetBurning(float duration) { }
    public void ApplyTrapped(float duration) { }
    public void AddImpulse(Vector2 impulse) { }
    public void Execute() { }
    public void SetContinuousExternalVelocity(string source, Vector2 velocity) { }
    public void ClearContinuousExternalVelocity(string source) { }
    public void SetMoveSpeedScale(string source, float scale) { }
    public void SetJumpHeightScale(string source, float scale) { }
    public void SetSilenced(string source, bool on) { }
    public void SetSightLimit(string source, float metres) { }
    public void ClearSightLimit(string source) { }
}
