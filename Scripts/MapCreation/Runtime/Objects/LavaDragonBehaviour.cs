namespace Fableland.MapCreation.Runtime;

using System;
using System.Collections.Generic;
using Godot;
using Fableland.Data;
using Fableland.Liquids;
using Fableland.MapCreation.Data;

/// <summary>
/// `lavaDragon` — the Hollow Yard's mechanism dragon (KingdomOfHorror.gdd §5.7; the owner, 2026-12-10:
/// "这个龙我希望变成可交互内容，需要单独实现"). The dragon's tail is the hand of a clockwork, pinned to its
/// rump by a toothed hub. It stands at one of <see cref="Steps"/> + 1 places, from its leftmost (step 0,
/// turned counter-clockwise, lying out behind the dragon) to its rightmost (step <see cref="Steps"/>, the
/// pose it is painted in, raised over its back).
///
/// • On the map's clock it turns one step clockwise every <c>stepSec</c>; at its rightmost it stays, and
///   there the dragon pours (<see cref="Pouring"/>).
/// • A hit turns it one step away from whoever struck: from the left of its hub, one step to the right
///   (clockwise); from the right, one step to the left. One attack counts once however many parts of the
///   tail it covers, and two steps by hits are at least <c>hitGapSec</c> apart.
/// • Hit all the way to its leftmost it stops there for <c>restSec</c> before its clock moves it again.
///   Stopped, it does not turn: a blow from either side starts that rest again, so it stays held for as
///   long as it is struck (the owner, 2026-12-13: "Hits restart the 10 s"; <c>blow.restartsRest</c>).
///
/// While it pours, its jaws (the kind's `attach:spout` socket) are a source of the map's liquids (v0.18,
/// Liquids.gdd §7): a stream of its liquid's particles that burns and carries whoever it touches, fills the
/// yard's channels and floods its lower floor; struck back, the source stops and the pools drain. Which liquid
/// and how much a second are its numeric file's (<c>pour</c>).
///
/// How it runs is its numeric file's (<c>Data/Balance/Obstacles/LavaDragon.json</c>, T60); where its hub, its
/// tail and its jaws are, are the kind's (`lava_dragon.object.json`, the behaviour's
/// entry: the art's own measures). Its tail is the kind's part <c>tail</c>, drawn by the map's art; this node
/// turns it.
/// </summary>
public partial class LavaDragonBehaviour : Node
{
    public const string Type = "lavaDragon";
    /// <summary>Its numeric file under <c>res://Data/Balance/</c> (T60).</summary>
    public const string NumbersPath = LavaDragonNumbers.Path;
    private const string TailPart = "tail";
    private const string SpoutSocket = "attach:spout";

    private readonly MapBehaviourContext _ctx;
    private readonly List<DragonTailTarget> _targets = new();
    private readonly List<float> _targetAlong = new();     // px from the hub along the tail (0: the hub itself)
    private readonly List<float> _targetAcross = new();    // px to the tail's side (a quarter turn clockwise of its line)
    private readonly HashSet<(ulong, string, string, int)> _hitsThisFrame = new();
    private ulong _hitFrame = ulong.MaxValue;
    private double _time, _lastHitStep = double.NegativeInfinity;
    private float _clock;
    private Node2D _tail;
    private bool _artSought;
    private int _source = -1;

    // ── What its file says ────────────────────────────────────────────────────────────────
    public LavaDragonNumbers N { get; private set; }
    public int Steps => N.Tail.Steps;
    public float StepSec => N.Tail.StepSec;
    public float RestSec => N.Tail.RestSec;
    public float StepDeg => N.Tail.StepDeg;
    public float HitGapSec => N.Blow.GapSec;
    public float TurnSec => N.Tail.TurnSec;
    // ── What its kind says: the art's measures ────────────────────────────────────────────
    /// <summary>Which way the painted tail points from its hub, degrees clockwise from east.</summary>
    public float AxisDeg { get; private set; }

    // ── State (read by the checks, and later by the lava) ─────────────────────────────────
    /// <summary>0 its leftmost, <see cref="Steps"/> its rightmost.</summary>
    public int Step { get; private set; }
    public float RestLeft { get; private set; }
    public bool Pouring => Step >= Steps;
    public int OwnSteps { get; private set; }
    public int HitSteps { get; private set; }
    public int HitsTurnedAway { get; private set; }
    /// <summary>Blows that started its rest again while it was stopped at its leftmost.</summary>
    public int RestRestarts { get; private set; }
    /// <summary>Its hub, world px: a blow from its left turns the tail right.</summary>
    public Vector2 Hub { get; private set; }
    public Vector2 Spout { get; private set; }
    /// <summary>The tail's turn as drawn now, degrees (0 its rightmost, negative counter-clockwise).</summary>
    public float ShownDeg { get; private set; }
    public IReadOnlyList<DragonTailTarget> Targets => _targets;
    /// <summary>The pour began (true) or stopped (false).</summary>
    public event Action<bool> PourChanged;
    /// <summary>The map's liquids its jaws pour into, and its source there (−1: none; a map with no liquids).</summary>
    public LiquidWorld Liquids => _ctx.Liquids;
    public int Source => _source;

    public LavaDragonBehaviour(MapBehaviourContext ctx)
    {
        _ctx = ctx;
        Name = ctx.Object.Id + "_lavaDragon";
    }

    private bool Open => _ctx.Motion == null || (IsInstanceValid(_ctx.Motion) && _ctx.Motion.Running);
    private float TargetDeg => -(Steps - Step) * StepDeg;

    public override void _Ready()
    {
        N = Balance.Load<LavaDragonNumbers>(NumbersPath);
        AxisDeg = Need("axisDeg");
        Step = Mathf.Clamp(Mathf.RoundToInt(_ctx.Number("startStep", 0f)), 0, Steps);
        _clock = StepSec;
        ShownDeg = TargetDeg;

        float side = _ctx.Object.FlipX ? -1f : 1f;
        var origin = new Vector2(_ctx.Object.X, _ctx.Object.Y);
        PartDef tail = _ctx.Kind.Parts?.Find(p => p.Name == TailPart);
        if (tail == null) GD.PushError($"[{_ctx.LogTag}] {_ctx.Kind.Id}: lavaDragon needs a part named '{TailPart}'.");
        Hub = origin + new Vector2((tail?.Origin.X ?? 0f) * side, tail?.Origin.Y ?? 0f);
        SocketDef spout = _ctx.Kind.Sockets?.Find(s => s.Name == SpoutSocket);
        if (spout == null) GD.PushError($"[{_ctx.LogTag}] {_ctx.Kind.Id}: lavaDragon needs a socket named '{SpoutSocket}'.");
        Spout = origin + new Vector2((spout?.Point.X ?? 0f) * side, spout?.Point.Y ?? 0f);

        // What attacks land on: its hub, and circles laid over the tail that turn with it. The kind gives
        // them fitted to the tail's picture (`tailCellsAt`): the owner, 2026-12-13, "The dragon's tail's
        // hitbox is too small" — a row down the middle of a tail that curls covered four fifths of it. A
        // kind without the list gets that row.
        float length = Units.Px(Need("tailLengthM"));
        AddTarget("Hub", 0f, 0f, Units.Px(Need("hubRadiusM")));
        if (!AddFittedCells())
        {
            float radius = Units.Px(Need("tailRadiusM"));
            int cells = Mathf.Max(1, Mathf.RoundToInt(Need("tailCells")));
            for (int i = 0; i < cells; i++) AddTarget($"Tail{i}", length * (i + 1f) / cells - radius * 0.5f, 0f, radius);
        }
        PlaceTargets();

        // Its jaws: a source of the map's liquids, off until the tail is raised all the way.
        if (_ctx.Liquids != null)
        {
            float down = Mathf.DegToRad(N.Pour.SpoutDeg);
            var leaving = new Vector2(side * Mathf.Cos(down), Mathf.Sin(down)) * Units.Px(N.Pour.SpoutMps);
            _source = _ctx.Liquids.AddSource(N.Pour.Liquid, Spout, leaving, N.Pour.FlowM2PerSec);
            if (_source < 0) GD.PushError($"[{_ctx.LogTag}] {_ctx.Kind.Id}: its pour names a liquid with no numeric file ('{N.Pour.Liquid}').");
            _ctx.Liquids.SetSourceOn(_source, Pouring);
        }
        SetPhysicsProcess(true);
    }

    private float Need(string key)
    {
        float value = _ctx.Number(key, float.NaN);
        if (!float.IsNaN(value)) return value;
        GD.PushError($"[{_ctx.LogTag}] {_ctx.Kind.Id}: lavaDragon has no '{key}' (a measure of its art: the kind's).");
        return 0f;
    }

    /// <summary>The kind's own circles over its tail's picture: <c>tailCellsAt</c>, a list of
    /// [along the tail's line from its hub, to its side, radius] in metres. False when the kind has none.</summary>
    private bool AddFittedCells()
    {
        if (_ctx.Def?.Params == null || !_ctx.Def.Params.TryGetValue("tailCellsAt", out System.Text.Json.JsonElement cells)
            || cells.ValueKind != System.Text.Json.JsonValueKind.Array) return false;
        int made = 0;
        foreach (System.Text.Json.JsonElement cell in cells.EnumerateArray())
        {
            if (cell.ValueKind != System.Text.Json.JsonValueKind.Array || cell.GetArrayLength() != 3)
            {
                GD.PushError($"[{_ctx.LogTag}] {_ctx.Kind.Id}: lavaDragon's tailCellsAt holds [alongM, acrossM, radiusM] triples.");
                continue;
            }
            AddTarget($"Tail{made}", Units.Px(cell[0].GetSingle()), Units.Px(cell[1].GetSingle()), Units.Px(cell[2].GetSingle()));
            made++;
        }
        return made > 0;
    }

    private void AddTarget(string name, float along, float across, float radius)
    {
        var target = new DragonTailTarget(this, _ctx.Object.Id + "_" + name, radius);
        _targets.Add(target);
        _targetAlong.Add(along);
        _targetAcross.Add(across);
        _ctx.Physics.AddChild(target);
    }

    /// <summary>To the tail's side as it is drawn now, world: a quarter turn clockwise of its line in the
    /// picture as painted, mirrored with a flipped dragon.</summary>
    public Vector2 TailSide
    {
        get
        {
            float side = _ctx.Object.FlipX ? -1f : 1f;
            Vector2 axis = Vector2.Right.Rotated(Mathf.DegToRad(AxisDeg + ShownDeg));
            return new Vector2(-axis.Y * side, axis.X);
        }
    }

    /// <summary>Which way the tail points from its hub as it is drawn now, world.</summary>
    public Vector2 TailAxis
    {
        get
        {
            float side = _ctx.Object.FlipX ? -1f : 1f;
            Vector2 axis = Vector2.Right.Rotated(Mathf.DegToRad(AxisDeg + ShownDeg));
            return new Vector2(axis.X * side, axis.Y);
        }
    }

    private void PlaceTargets()
    {
        Vector2 axis = TailAxis, side = TailSide;
        for (int i = 0; i < _targets.Count; i++) _targets[i].GlobalPosition = Hub + axis * _targetAlong[i] + side * _targetAcross[i];
    }

    // ── Its clock ─────────────────────────────────────────────────────────────────────────

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        Show(dt);
        if (!Open) return;
        _time += delta;
        if (RestLeft > 0f)
        {
            RestLeft -= dt;
            if (RestLeft > 0f) return;
            RestLeft = 0f;
            _clock = StepSec;       // its rest over, the next step is a whole one away
            return;
        }
        if (Pouring) return;        // at its rightmost it stays, pouring, until it is struck back
        _clock -= dt;
        if (_clock > 0f) return;
        _clock += StepSec;
        Turn(+1, byHit: false);
    }

    /// <summary>One step: +1 clockwise (to the right), −1 counter-clockwise. False at either end.</summary>
    private bool Turn(int by, bool byHit)
    {
        int to = Mathf.Clamp(Step + by, 0, Steps);
        if (to == Step) return false;
        bool poured = Pouring;
        Step = to;
        if (byHit)
        {
            HitSteps++;
            if (Step == 0) RestLeft = RestSec;      // struck all the way back: it stops there a while
            if (poured) _clock = StepSec;           // struck off its rightmost: its clock starts again
        }
        else OwnSteps++;
        if (Pouring != poured) SetPouring(Pouring);
        return true;
    }

    /// <summary>A blow on any part of the tail, from <paramref name="sourcePos"/>.</summary>
    public float Receive(HitInfo hit, Vector2 sourcePos)
    {
        if (!Open) return 0f;
        ulong frame = Engine.GetPhysicsFrames();
        if (frame != _hitFrame)
        {
            _hitFrame = frame;
            _hitsThisFrame.Clear();
        }
        ulong attacker = hit.Attacker != null && IsInstanceValid(hit.Attacker) ? hit.Attacker.GetInstanceId() : 0UL;
        if (!_hitsThisFrame.Add((attacker, hit.CueOwner, hit.CueAction, hit.CueVariant)) || _time - _lastHitStep < HitGapSec)
        {
            HitsTurnedAway++;
            return 0f;
        }
        // Stopped at its leftmost it does not turn: a blow from either side starts its rest again, so it
        // stays held for as long as it is struck (the owner, 2026-12-13: "Hits restart the 10 s"). A blow
        // that would push it past its leftmost, its rest over, stops it too: it was struck to its leftmost.
        bool fromLeft = sourcePos.X < Hub.X;
        if (N.Blow.RestartsRest && Step == 0 && (RestLeft > 0f || !fromLeft))
        {
            RestLeft = RestSec;
            RestRestarts++;
            _lastHitStep = _time;
            return 0f;
        }
        if (Turn(fromLeft ? +1 : -1, byHit: true)) _lastHitStep = _time;
        return 0f;      // stone: it takes no damage, it turns
    }

    // ── What shows ────────────────────────────────────────────────────────────────────────

    private void Show(float dt)
    {
        ShownDeg = Mathf.MoveToward(ShownDeg, TargetDeg, StepDeg / TurnSec * dt);
        PlaceTargets();
        if (!_artSought || (_tail != null && !IsInstanceValid(_tail))) FindArt();
        if (_tail != null && IsInstanceValid(_tail)) _tail.RotationDegrees = ShownDeg;
    }

    /// <summary>The tail lives under the object's art (drawn by the map's visual pass, which a headless build
    /// may not run): looked for once the tree is whole, again only if the art is replaced.</summary>
    private void FindArt()
    {
        _artSought = true;
        _tail = null;
        Node2D host = _ctx.ArtHost(GetTree());
        if (host == null) return;
        _tail = host.GetNodeOrNull<Node2D>("Part_" + TailPart);
    }

    private void SetPouring(bool on)
    {
        _ctx.Liquids?.SetSourceOn(_source, on);
        PourChanged?.Invoke(on);
    }
}

/// <summary>
/// A stretch of the mechanism dragon's tail that attacks land on: a foe-side target of the map, as a
/// vine's cells are (<see cref="IObstacleTarget"/>: no foe, passed over by an aim assist while a foe is in
/// range). All of them answer to the one tail (<see cref="TargetId"/>), which counts one attack once.
/// </summary>
public partial class DragonTailTarget : Area2D, IObstacleTarget
{
    private readonly LavaDragonBehaviour _owner;
    private readonly float _radius;

    public DragonTailTarget() { }

    public DragonTailTarget(LavaDragonBehaviour owner, string name, float radius)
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
