namespace Fableland.MapCreation.Runtime;

using System;
using System.Collections.Generic;
using Godot;
using Fableland.Data;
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
///
/// What the lava then DOES — rising over the yard's lower floor — is the liquids' work, not built yet
/// (the owner: "这个岩浆的功能先不管，先把机关龙实现就好"). Here the pour is a state (<see cref="PourChanged"/>),
/// a plain picture of the fall from the kind's `attach:spout` socket down to the ground under it, and the
/// game's lava hazard over that column while it pours.
///
/// How it runs is its numeric file's (<c>Data/Balance/Obstacles/LavaDragon.json</c>, T60); where its hub, its
/// tail and its jaws are, and the fall's picture, are the kind's (`lava_dragon.object.json`, the behaviour's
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
    private const string LavaScene = "res://Scenes/LavaHazard.tscn";
    // Engineering, not balance: how far down the ground is looked for, and how often the art is looked for.
    private const float LookDownM = 80f;

    private readonly MapBehaviourContext _ctx;
    private readonly List<DragonTailTarget> _targets = new();
    private readonly List<float> _targetAlong = new();     // px from the hub along the tail (0: the hub itself)
    private readonly HashSet<(ulong, string, string, int)> _hitsThisFrame = new();
    private ulong _hitFrame = ulong.MaxValue;
    private double _time, _lastHitStep = double.NegativeInfinity;
    private float _clock;
    private Node2D _tail;
    private DragonPour _pour;
    private Hazard _burn;
    private bool _artSought;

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
    /// <summary>Its hub, world px: a blow from its left turns the tail right.</summary>
    public Vector2 Hub { get; private set; }
    public Vector2 Spout { get; private set; }
    /// <summary>The tail's turn as drawn now, degrees (0 its rightmost, negative counter-clockwise).</summary>
    public float ShownDeg { get; private set; }
    public IReadOnlyList<DragonTailTarget> Targets => _targets;
    /// <summary>The pour began (true) or stopped (false).</summary>
    public event Action<bool> PourChanged;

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

        // What attacks land on: its hub, and a row of circles along the tail that turn with it.
        float length = Units.Px(Need("tailLengthM"));
        AddTarget("Hub", 0f, Units.Px(Need("hubRadiusM")));
        float radius = Units.Px(Need("tailRadiusM"));
        int cells = Mathf.Max(1, Mathf.RoundToInt(Need("tailCells")));
        for (int i = 0; i < cells; i++) AddTarget($"Tail{i}", length * (i + 1f) / cells - radius * 0.5f, radius);
        PlaceTargets();
        SetPhysicsProcess(true);
    }

    private float Need(string key)
    {
        float value = _ctx.Number(key, float.NaN);
        if (!float.IsNaN(value)) return value;
        GD.PushError($"[{_ctx.LogTag}] {_ctx.Kind.Id}: lavaDragon has no '{key}' (a measure of its art: the kind's).");
        return 0f;
    }

    private void AddTarget(string name, float along, float radius)
    {
        var target = new DragonTailTarget(this, _ctx.Object.Id + "_" + name, radius);
        _targets.Add(target);
        _targetAlong.Add(along);
        _ctx.Physics.AddChild(target);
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
        Vector2 axis = TailAxis;
        for (int i = 0; i < _targets.Count; i++) _targets[i].GlobalPosition = Hub + axis * _targetAlong[i];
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
        if (Turn(sourcePos.X < Hub.X ? +1 : -1, byHit: true)) _lastHitStep = _time;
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

    /// <summary>The tail and the pour live under the object's art (drawn by the map's visual pass, which a
    /// headless build may not run): looked for once the tree is whole, again only if the art is replaced.</summary>
    private void FindArt()
    {
        _artSought = true;
        _tail = null;
        Node2D host = _ctx.ArtHost(GetTree());
        if (host == null) return;
        _tail = host.GetNodeOrNull<Node2D>("Part_" + TailPart);
        _pour = host.GetNodeOrNull<DragonPour>("Pour");
        if (_pour != null) return;
        string fall = _ctx.Text("fallSprite", null);
        Texture2D texture = string.IsNullOrEmpty(fall) ? null : ResourceLoader.Load<Texture2D>(fall);
        if (texture == null) return;
        float side = _ctx.Object.FlipX ? -1f : 1f;
        _pour = new DragonPour
        {
            Name = "Pour",
            Texture = texture,
            WidthPx = Units.Px(Need("fallWidthM")),
            SpeedPx = Units.Px(N.Pour.FallMps),
            Position = new Vector2((Spout.X - _ctx.Object.X) * side, Spout.Y - _ctx.Object.Y),
            On = Pouring,
        };
        _pour.LengthPx = FallPx();
        host.AddChild(_pour);
    }

    /// <summary>How far the lava falls: from the spout to the ground under it.</summary>
    private float FallPx()
    {
        PhysicsDirectSpaceState2D space = _ctx.Physics?.GetWorld2D()?.DirectSpaceState;
        float far = Units.Px(LookDownM);
        if (space == null) return far;
        var ray = PhysicsRayQueryParameters2D.Create(Spout, Spout + new Vector2(0f, far), 1u << (Units.LayerGround - 1));
        Godot.Collections.Dictionary hit = space.IntersectRay(ray);
        return hit.Count > 0 ? Mathf.Max(0f, hit["position"].AsVector2().Y - Spout.Y) : far;
    }

    private void SetPouring(bool on)
    {
        float fall = FallPx();
        if (_pour != null && IsInstanceValid(_pour))
        {
            _pour.LengthPx = fall;
            _pour.On = on;
        }
        if (_burn != null && IsInstanceValid(_burn)) _burn.QueueFree();
        _burn = null;
        if (on && fall > 1f && ResourceLoader.Load<PackedScene>(LavaScene)?.Instantiate() is Hazard hazard)
        {
            // The game's lava over the column, for as long as it pours. Made new each time: a hazard keeps
            // the bodies inside it by their leaving, and one switched off would keep burning them.
            var size = new Vector2(Units.Px(N.Pour.BurnWidthM), fall);
            hazard.Name = _ctx.Object.Id + "_pour";
            hazard.ConfigureRuntimeCollision(new[] { (Shape2D)new RectangleShape2D { Size = size } }, new[] { Vector2.Zero },
                new Rect2(-size * 0.5f, size));
            hazard.Position = Spout + new Vector2(0f, fall * 0.5f);
            (_ctx.Hazards ?? _ctx.Physics).AddChild(hazard);
            _burn = hazard;
        }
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

/// <summary>
/// The dragon's pour as a picture, until the liquids are built: one strip of the lava fall's tile, repeated
/// from the spout down. Turned on, its front falls to the ground; turned off, its cut end falls after it.
/// </summary>
public partial class DragonPour : Node2D
{
    public Texture2D Texture;
    public float WidthPx, LengthPx, SpeedPx;
    public bool On;
    private float _head, _cut, _run;

    /// <summary>How far down its front has come, px.</summary>
    public float HeadPx => _head;
    public bool Showing => _head > _cut;

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        if (On)
        {
            _cut = 0f;
            _head = Mathf.Min(LengthPx, _head + SpeedPx * dt);
        }
        else if (_head > 0f)
        {
            _head = Mathf.Min(LengthPx, _head + SpeedPx * dt);
            _cut = Mathf.Min(_head, _cut + SpeedPx * dt);
            if (_cut >= LengthPx) _head = _cut = 0f;
        }
        if (!Showing) { if (_run != 0f) { _run = 0f; QueueRedraw(); } return; }
        _run += SpeedPx * dt;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (Texture == null || !Showing || WidthPx <= 0f) return;
        // The tile keeps its own shape (its width is the stream's) and is laid again and again down the
        // fall, sliding downward as the lava runs; the first and the last are cut to the stream's ends.
        float k = Texture.GetWidth() / WidthPx;
        float tile = Texture.GetHeight() / k;
        if (tile <= 0f) return;
        float slide = Mathf.PosMod(_run, tile);
        for (float y = slide + Mathf.Floor((_cut - slide) / tile) * tile; y < _head; y += tile)
        {
            float a = Mathf.Max(y, _cut), b = Mathf.Min(y + tile, _head);
            if (b <= a) continue;
            DrawTextureRectRegion(Texture, new Rect2(-WidthPx * 0.5f, a, WidthPx, b - a),
                new Rect2(0f, (a - y) * k, Texture.GetWidth(), (b - a) * k));
        }
    }
}
