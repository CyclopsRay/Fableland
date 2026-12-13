namespace Fableland.Obstacles;

using System;
using System.Collections.Generic;
using Godot;
using Fableland.Data;
using Fableland.Map;

/// <summary>
/// An obstacle of the map (KingdomOfHorror.gdd §5): the haunted vine and the haunted tree. It is not
/// a foe — no kill count, no drops, outside the foe cap, never spawned by the spawner — but every
/// attack of the player's side can hit and destroy it: its <see cref="ObstacleCell"/>s and its
/// <see cref="ObstacleSolid"/> are targets on the Foe side that hand their hits to its one pool of
/// health (one attack counts once, however many of them it covers), and a hit charges the ult ring
/// and feeds on-hit effects as any enemy's does.
///
/// It has the fight's foe level (<see cref="FoeStats"/>: HP, ATK, and SPD on its growth), Fruit from
/// level 4, Aim from level 6, and evolves once 25 s after it starts to grow (§3). It grows from a
/// sprout along its direction until it meets solid ground or its full length — never into a body:
/// a fighter in its way is struck and shoved and it waits. Solid to bodies of both sides and to
/// shots (its body is on the Ground layer). It strikes only the player's side, on touch. Cut down it
/// is a harmless stump; after its rest it grows again from nothing, its level and its evolution
/// starting over.
///
/// Everything it does runs on the fight's clock: nothing moves until <see cref="FightOpen"/> says
/// the fight is on (the arena's countdown is over). Its numbers are its file's
/// (<see cref="NumbersPath"/>); the subclass gives it a body and a look.
/// </summary>
public abstract partial class HauntedObstacle : Node2D, IFeedbackBody
{
    /// <summary>Every obstacle on the field.</summary>
    public const string Group = "obstacle";

    public enum Phase
    {
        /// <summary>Before the fight opens: nothing yet.</summary>
        Waiting,
        Growing,
        /// <summary>At its full length, or stopped by solid ground.</summary>
        Standing,
        /// <summary>Cut down: harmless, resting before it grows again.</summary>
        Stump,
    }

    // Engineering margins (not balance): how far beyond its body a touch reaches, how thin the probe
    // that feels for rock ahead of its tip is, and how much narrower than the body, so a vine growing
    // up beside a wall it touches does not take the wall for rock.
    private static readonly float TouchMarginPx = Units.Px(0.12f);
    private const float TipProbePx = 2f;
    private const float SideInsetPx = 3f;
    private const float Epsilon = 0.01f;
    private const float FlashSeconds = 0.5f;
    // How long its last frame of growth fades over the still it comes to rest on.
    private const float SettleSeconds = 0.25f;

    // ── Set by its builder ───────────────────────────────────────────────────────────────
    private ObstacleSpec _spec = new();
    private int _fightLevel = 1;
    private DetRandom _rng;

    /// <summary>Is the fight on? Null: always (a check, a sandbox). The map's builder hands it the
    /// map clock's state, which the arena starts when its countdown ends.</summary>
    public Func<bool> FightOpen { get; set; }

    /// <summary>Call before AddChild: what the map set, the fight's foe level, and a stream of its own.</summary>
    public void Configure(ObstacleSpec spec, int fightLevel, DetRandom rng)
    {
        _spec = spec ?? new ObstacleSpec();
        _fightLevel = Mathf.Clamp(fightLevel, 1, FoeStats.TopLevel);
        _rng = rng;
    }

    // ── What the subclass gives it ───────────────────────────────────────────────────────
    /// <summary>Its numeric file under <c>res://Data/Balance/</c> (T60).</summary>
    protected abstract string NumbersPath { get; }
    /// <summary>Its file, read through its own type.</summary>
    protected abstract HauntedVineNumbers LoadNumbers();
    /// <summary>Its full length, px.</summary>
    protected abstract float FullLengthPx { get; }
    protected abstract float BodyThicknessPx { get; }
    /// <summary>Grown when the fight opens.</summary>
    protected abstract bool StartsGrown { get; }
    /// <summary>How fast it grows, px/s at level 1 (the level's SPD multiplies it).</summary>
    protected abstract float BaseGrowSpeedPx { get; }
    /// <summary>Where a pumpkin of its grows (Fruit), world px.</summary>
    protected abstract Vector2 PumpkinSpot(DetRandom rng);
    public virtual GrowDirection Direction => _spec.Direction;

    protected HauntedVineNumbers N { get; private set; }
    /// <summary>Its file's numbers, once it is in the tree (read by the checks and the dev scenes).</summary>
    public HauntedVineNumbers Numbers => N;
    public ObstacleSpec Spec => _spec;

    // ── State (read by the look, the checks) ─────────────────────────────────────────────
    public Phase Stage { get; private set; } = Phase.Waiting;
    public int FightLevel => _fightLevel;
    public int Level { get; private set; } = 1;
    public bool Evolved { get; private set; }
    public float MaxHp { get; private set; }
    public float Hp { get; private set; }
    /// <summary>How long it has stood since it began this growth (the clock of evolution and Fruit).</summary>
    public float Age { get; private set; }
    public float GrownPx { get; private set; }
    public float FullPx { get; private set; }
    public float ThicknessPx { get; private set; }
    /// <summary>How far this growth can go: its full length, or less where solid ground stands in
    /// its way. Felt once as the growth begins; its picture is sized by it.</summary>
    public float ReachPx { get; private set; }
    /// <summary>Its growth stopped on solid ground short of its full length.</summary>
    public bool MetRock { get; private set; }
    /// <summary>A body stood in its way on the last tick: it waited.</summary>
    public bool Blocked { get; private set; }
    public float RestLeft { get; private set; }
    public int Growths { get; private set; }
    public int Cuts { get; private set; }
    public int Touches { get; private set; }
    public int PumpkinsGrown { get; private set; }
    public int PumpkinsAimed { get; private set; }
    /// <summary>The pumpkin ripening on it now, or null.</summary>
    public PrisonPumpkin Ripening { get; private set; }
    /// <summary>Hits it took, and hits it turned away as the same attack again.</summary>
    public int HitsTaken { get; private set; }
    public int HitsMerged { get; private set; }

    public bool Hittable => Stage is Phase.Growing or Phase.Standing && Hp > 0f && GrownPx > Epsilon;
    /// <summary>Not yet at its full size (§5.2, v0.17.27; the owner: "只要没有长到最大就可以成为一个platform，
    /// 这样就可以让玩家跳上去"): a platform. It strikes nobody, and a fighter of the player's side standing on
    /// a plant that grows upward rides it up. Come to rest (its full length, or rock in its way) it is the
    /// obstacle again: it strikes whoever touches it, the fighter still standing on it first.</summary>
    public bool IsPlatform => Stage == Phase.Growing;
    /// <summary>Ticks of growth on which it carried somebody up.</summary>
    public int Carries { get; private set; }
    public float AtkMult => FoeStats.ForLevel(Level).AtkMult;
    public float GrowSpeedPx => BaseGrowSpeedPx * FoeStats.ForLevel(Level).SpdMult;
    public IReadOnlyList<ObstacleCell> Cells => _cells;
    public ObstacleSolid Solid => _solid;

    private readonly List<ObstacleCell> _cells = new();
    private ObstacleSolid _solid;
    private float _cellSpacingPx;
    private float _nextFruit;
    private float _burn;
    private float _flash;
    private float _settle;
    private Color _flashColor = Colors.White;
    private readonly Dictionary<ulong, float> _touchCooldown = new();
    private readonly List<ulong> _scratch = new();
    private readonly List<CharacterBody2D> _riders = new();
    private readonly HashSet<string> _silence = new();
    private readonly Dictionary<string, float> _sightLimits = new();
    private ulong _hitFrame = ulong.MaxValue;
    private readonly HashSet<(ulong, string, string, int)> _hitsThisFrame = new();
    private RectangleShape2D _probeShape;

    // ── Building ─────────────────────────────────────────────────────────────────────────

    public override void _Ready()
    {
        AddToGroup(Group);
        N = LoadNumbers();
        _rng ??= new DetRandom("obstacle:" + Name);
        FullPx = FullLengthPx;
        ThicknessPx = BodyThicknessPx;
        _cellSpacingPx = Mathf.Max(Units.Px(0.5f), ThicknessPx * 0.5f);
        _solid = new ObstacleSolid(this);
        AddChild(_solid);
        int count = Mathf.Max(1, Mathf.CeilToInt(FullPx / _cellSpacingPx - Epsilon));
        for (int i = 0; i < count; i++)
        {
            var cell = new ObstacleCell(this, i);
            _cells.Add(cell);
            AddChild(cell);
        }
        _probeShape = new RectangleShape2D();
        SetPhysicsProcess(true);
    }

    // ── The fight's clock ────────────────────────────────────────────────────────────────

    private bool Open => FightOpen == null || FightOpen();

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        if (_flash > 0f) { _flash -= dt; QueueRedraw(); }
        if (_settle > 0f) { _settle -= dt; QueueRedraw(); }
        // It takes its place on the first tick, before the fight opens: a vine the map marks grown
        // blocks the way from the start, a sprout waits. Nothing else moves until the fight is on.
        if (Stage == Phase.Waiting) Begin(first: true);
        if (!Open) return;

        switch (Stage)
        {
            case Phase.Stump:
                RestLeft -= dt;
                if (RestLeft <= 0f) Begin(first: false);
                break;
            default:
                Stand(dt);
                break;
        }
        CoolTouches(dt);
    }

    /// <summary>A growth begins: as a sprout, or (the first, when the map says so) grown. Its level
    /// and its evolution start over (§5.2).</summary>
    private void Begin(bool first)
    {
        Level = _fightLevel;
        Evolved = false;
        Age = 0f;
        MaxHp = N.Body.Hp * FoeStats.ForLevel(Level).HpMult;
        Hp = MaxHp;
        _nextFruit = N.Skill1.UncutSec;
        _burn = 0f;
        MetRock = false;
        Blocked = false;
        Growths++;
        GrownPx = 0f;
        Stage = Phase.Growing;
        float free = FreeAhead(0f, FullPx);
        ReachPx = free;
        if (first && StartsGrown)
        {
            GrownPx = free;
            MetRock = free < FullPx - Epsilon;
            Stage = Phase.Standing;
        }
        ApplyExtent();
        CueBus.Emit(this, "spawn", variant: Level, tag: Stage == Phase.Standing ? "grown" : "sprout");
    }

    /// <summary>One tick of a growing or standing obstacle.</summary>
    private void Stand(float dt)
    {
        Age += dt;
        if (Stage == Phase.Growing) Grow(dt);
        TryEvolve();
        if (_burn > 0f)
        {
            _burn -= dt;
            Hp -= N.Body.BurnDamagePerSec * dt;
            if (Hp <= 0f) { CutDown(); return; }
        }
        Touch();
        Fruit();
    }

    private void Grow(float dt)
    {
        float step = Mathf.Min(GrowSpeedPx * dt, FullPx - GrownPx);
        if (step <= Epsilon)
        {
            Stage = Phase.Standing;
            _settle = SettleSeconds;
            return;
        }
        float free = FreeAhead(GrownPx, step);
        bool rock = free < step - Epsilon;
        if (free > Epsilon)
        {
            // Never into a body, and growing it strikes nobody (IsPlatform). A fighter of the player's
            // side over the tip of a plant that grows upward stands on it and rides: lifted with the tip,
            // unless something overhead holds them. Anybody else in the way makes it wait.
            Rect2 strip = StripBox(GrownPx, GrownPx + free);
            Vector2 lift = StepVector * free;
            bool blocked = false;
            _riders.Clear();
            foreach (CharacterBody2D body in BodiesIn(strip))
            {
                if (Rides(body) && !body.TestMove(body.GlobalTransform, lift)) _riders.Add(body);
                else blocked = true;
            }
            Blocked = blocked;
            if (blocked) return;
            foreach (CharacterBody2D rider in _riders) rider.GlobalPosition += lift;
            if (_riders.Count > 0) Carries++;
            GrownPx += free;
            ApplyExtent();
        }
        if (rock || GrownPx >= FullPx - Epsilon)
        {
            MetRock = rock;
            Stage = Phase.Standing;
            _settle = SettleSeconds;
        }
    }

    private void TryEvolve()
    {
        if (Evolved || Level >= FoeStats.TopLevel || Age < FoeStats.Evolution.AfterSec) return;
        Evolved = true;
        float oldMult = FoeStats.ForLevel(Level).HpMult;
        Level = Mathf.Min(FoeStats.TopLevel, Level + FoeStats.Evolution.LevelsGained);
        float newMult = FoeStats.ForLevel(Level).HpMult;
        Hp = BaseFoe.EvolveHp(Hp, N.Body.Hp, oldMult, newMult);   // the foes' rule (FOES.gdd §5)
        MaxHp = N.Body.Hp * newMult;
        FlashTint(new Color(1f, 0.25f, 0.85f, 0.6f), FlashSeconds);
        CueBus.Emit(this, "evolve", variant: Level);
    }

    // ── Health ───────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// A hit on any part of it. One attack counts once (the brief: "however many of its cells the
    /// attack covers"): a hit naming the same attacker, attack and stage as one already taken this
    /// physics frame is the same attack reaching another part, and deals nothing. A swing loops over
    /// its targets within one frame, and a shot touching the body and a cell does too.
    /// </summary>
    public float Receive(HitInfo hit, Vector2 sourcePos, Vector2 at)
    {
        if (!Hittable || hit.Damage <= 0f) return 0f;
        ulong frame = Engine.GetPhysicsFrames();
        if (frame != _hitFrame)
        {
            _hitFrame = frame;
            _hitsThisFrame.Clear();
        }
        ulong attacker = hit.Attacker != null && IsInstanceValid(hit.Attacker) ? hit.Attacker.GetInstanceId() : 0UL;
        if (!_hitsThisFrame.Add((attacker, hit.CueOwner, hit.CueAction, hit.CueVariant)))
        {
            HitsMerged++;
            return 0f;
        }
        HitsTaken++;
        float dealt = hit.Damage;
        Hp -= dealt;
        DamageNumberManager.Instance?.Pop(at + new Vector2(0f, -Units.Px(0.5f)), dealt, false);
        // As any foe: damage on the Foe side came from the player (BaseFoe.TakeHit).
        CharacterController player = CharacterController.LocalPlayer;
        player?.GainUltCharge(dealt * player.UltChargeDealtRate);
        bool killed = Hp <= 0f;
        float score = FeedbackTable.ImpactScore(dealt, false, MaxHp);
        HitWeight weight = FeedbackTable.Resolve(hit.Weight, score);
        CueBus.EmitHit(new HitCue(this, hit, weight, dealt, Vector2.Zero, sourcePos, killed, 0f));
        if (killed) CutDown();
        return dealt;
    }

    /// <summary>Health 0 (or an authored execute): a harmless stump, resting before it grows again;
    /// a pumpkin still ripening on it never fires.</summary>
    public void CutDown()
    {
        if (Stage is Phase.Waiting or Phase.Stump) return;
        Stage = Phase.Stump;
        Hp = 0f;
        Cuts++;
        RestLeft = N.Body.RestSec;
        _burn = 0f;
        Blocked = false;
        if (Ripening != null && IsInstanceValid(Ripening)) Ripening.Wither();
        Ripening = null;
        ApplyExtent();
        CueBus.Emit(this, "death", variant: Level);
    }

    public void SetBurning(float duration)
    {
        if (!Hittable) return;
        _burn = Mathf.Max(_burn, duration);
    }

    public void SetSilenced(string source, bool on)
    {
        if (on) _silence.Add(source);
        else _silence.Remove(source);
    }

    public void SetSightLimit(string source, float metres) => _sightLimits[source] = Mathf.Max(0f, metres);
    public void ClearSightLimit(string source) => _sightLimits.Remove(source);

    // ── Its touch ────────────────────────────────────────────────────────────────────────

    /// <summary>Whom a growing plant carries: a fighter of the player's side, on a plant that grows
    /// upward (a body over its tip stands on it). A foe in its way holds it, as it always did.</summary>
    private bool Rides(CharacterBody2D body) =>
        Direction == GrowDirection.Up && body is ICombatTarget { Side: CombatSide.Player };

    /// <summary>Whoever of the player's side touches it is struck and shoved away from it — once it
    /// has come to rest: growing, it is a platform (<see cref="IsPlatform"/>).</summary>
    private void Touch()
    {
        if (!Hittable || IsPlatform) return;
        Rect2 box = WorldBox.Grow(TouchMarginPx);
        foreach (GodotObject found in Overlapping(box, 1u << (Units.LayerPlayer - 1)))
        {
            if (found is not ICombatTarget target || target.Side != CombatSide.Player || target.CurrentHp <= 0f) continue;
            Vector2 centre = target.GlobalPosition;
            Vector2 away = centre - ClosestPoint(centre);
            Strike(target, away.LengthSquared() > 1f ? away.Normalized() : AwayFromAxis(centre));
        }
    }

    /// <summary>The touch's blow on one body, at most once per its cooldown.</summary>
    private void Strike(ICombatTarget target, Vector2 direction)
    {
        ulong id = target.TargetId;
        if (_touchCooldown.TryGetValue(id, out float left) && left > 0f) return;
        _touchCooldown[id] = N.Touch.CooldownSec;
        Touches++;
        var hit = new HitInfo(N.Touch.Damage * AtkMult, direction * Units.Px(N.Touch.KnockbackMps), N.Touch.StunSec)
            .From(this, "touch", Level);
        target.TakeHit(hit, ClosestPoint(target.GlobalPosition));
    }

    private void CoolTouches(float dt)
    {
        if (_touchCooldown.Count == 0) return;
        _scratch.Clear();
        _scratch.AddRange(_touchCooldown.Keys);
        foreach (ulong id in _scratch)
        {
            float left = _touchCooldown[id] - dt;
            if (left <= 0f) _touchCooldown.Remove(id);
            else _touchCooldown[id] = left;
        }
    }

    /// <summary>When a body stands on its axis: out to the side it is nearer, else along its growth.</summary>
    private Vector2 AwayFromAxis(Vector2 centre)
    {
        Vector2 local = centre - GlobalPosition;
        bool vertical = Direction is GrowDirection.Up or GrowDirection.Down;
        float across = vertical ? local.X : local.Y;
        if (Mathf.Abs(across) < 1f) return StepVector;
        return vertical ? new Vector2(Mathf.Sign(across), 0f) : new Vector2(0f, Mathf.Sign(across));
    }

    // ── Skill 1, Fruit · Skill 2, Aim ────────────────────────────────────────────────────

    private void Fruit()
    {
        if (Ripening != null && (!IsInstanceValid(Ripening) || !Ripening.Growing)) Ripening = null;
        if (!FoeStats.HasSkill1(Level) || _silence.Count > 0 || Ripening != null) return;
        if (Age + Epsilon < _nextFruit || GetParent() is not Node parent) return;
        _nextFruit = Age + N.Skill1.EverySec;

        // The pumpkin is the Black Prison's (§6): its size, speed, damage and life are his.
        PumpKingPumpkins p = PumpKingNumbers.Protagonist.Ult.Pumpkins;
        float size = (float)_rng.NextDouble();
        float radius = Units.Px(Mathf.Lerp(p.MinRadiusM, p.MaxRadiusM, size));
        float damage = Mathf.Lerp(p.MinDamage, p.MaxDamage, size) * AtkMult;
        Vector2 direction = Vector2.Right.Rotated((float)_rng.NextDouble() * Mathf.Tau);
        float speed = Units.Px(Mathf.Lerp(p.MinSpeedMps, p.MaxSpeedMps, (float)_rng.NextDouble()));
        Vector2 at = PumpkinSpot(_rng);

        var pumpkin = new PrisonPumpkin { Name = "ObstaclePumpkin" };
        parent.AddChild(pumpkin);
        pumpkin.GlobalPosition = at;
        pumpkin.IgnoreSolids = new Godot.Collections.Array<Rid> { _solid.GetRid() };
        pumpkin.AimOnRipe = launch => Aim(pumpkin, launch);
        pumpkin.Init(direction * speed, radius, damage, N.Skill1.RipenSec, CombatSide.Foe, FeedbackId, FeedbackClass,
            this, 1f, size, p.LifetimeSec);
        Ripening = pumpkin;
        PumpkinsGrown++;
        CueBus.EmitAt(FeedbackId, "skill1.fruit", at, pumpkin, CombatSide.Foe, variant: PumpkinsGrown, size: radius,
            magnitude: damage, direction: direction, ownerClass: FeedbackClass);
    }

    /// <summary>As a pumpkin ripens: from level 6 it is thrown at the nearest enemy fighter in range,
    /// on the gentlest arc that reaches them; else it flies as it grew, at random.</summary>
    private Vector2 Aim(PrisonPumpkin pumpkin, Vector2 launch)
    {
        if (!IsInstanceValid(this) || !IsInsideTree() || !FoeStats.HasSkill2(Level) || _silence.Count > 0) return launch;
        Vector2 from = pumpkin.GlobalPosition;
        float range = Units.Px(N.Skill2.RangeM);
        foreach (float metres in _sightLimits.Values) range = Mathf.Min(range, Units.Px(metres));
        ICombatTarget target = CombatTargets.AimAssist(GetTree(), CombatSide.Foe, from, range);
        if (target == null) return launch;
        PumpkinsAimed++;
        Vector2 velocity = ArcTo(target.GlobalPosition - from, Units.Gravity);
        CueBus.EmitAt(FeedbackId, "skill2.aim", from, pumpkin, CombatSide.Foe, variant: PumpkinsAimed,
            direction: velocity.Normalized(), ownerClass: FeedbackClass);
        return velocity;
    }

    /// <summary>The slowest throw that lands at <paramref name="to"/> (px, +y down) under
    /// <paramref name="gravity"/>: v² = g·(rise + distance), at the angle that goes with it.</summary>
    public static Vector2 ArcTo(Vector2 to, float gravity)
    {
        float across = Mathf.Abs(to.X), rise = -to.Y;
        float distance = to.Length();
        if (distance < 1f) return Vector2.Zero;
        float speed2 = gravity * (rise + distance);
        if (across < 1f)
            return rise > 0f ? new Vector2(0f, -Mathf.Sqrt(2f * gravity * rise)) : Vector2.Zero;   // straight up, or let it fall
        float angle = Mathf.Atan2(rise + distance, across);   // tan θ = v² / (g · across)
        float speed = Mathf.Sqrt(Mathf.Max(0f, speed2));
        return new Vector2(Mathf.Sign(to.X) * speed * Mathf.Cos(angle), -speed * Mathf.Sin(angle));
    }

    // ── Its body in the world ────────────────────────────────────────────────────────────

    public Vector2 StepVector
    {
        get
        {
            (float x, float y) = ObstacleSpec.Step(Direction);
            return new Vector2(x, y);
        }
    }

    /// <summary>Its body from the root, local px, at <paramref name="length"/>.</summary>
    public Rect2 LocalBox(float length)
    {
        (float x0, float y0, float x1, float y1) = ObstacleSpec.Box(Direction, length, ThicknessPx);
        return new Rect2(x0, y0, x1 - x0, y1 - y0);
    }

    /// <summary>What it fills now, world px (empty as a stump).</summary>
    public Rect2 WorldBox => new(GlobalPosition + LocalBox(Stage is Phase.Growing or Phase.Standing ? GrownPx : 0f).Position,
        LocalBox(Stage is Phase.Growing or Phase.Standing ? GrownPx : 0f).Size);

    /// <summary>The point of its body nearest <paramref name="point"/>.</summary>
    public Vector2 ClosestPoint(Vector2 point)
    {
        Rect2 box = WorldBox;
        return new Vector2(Mathf.Clamp(point.X, box.Position.X, box.End.X), Mathf.Clamp(point.Y, box.Position.Y, box.End.Y));
    }

    /// <summary>The slab between two lengths, world px.</summary>
    private Rect2 StripBox(float from, float to)
    {
        Rect2 near = LocalBox(from), far = LocalBox(to);
        Rect2 strip = far;
        switch (Direction)
        {
            case GrowDirection.Up: strip = new Rect2(far.Position.X, far.Position.Y, far.Size.X, to - from); break;
            case GrowDirection.Down: strip = new Rect2(far.Position.X, near.End.Y, far.Size.X, to - from); break;
            case GrowDirection.Left: strip = new Rect2(far.Position.X, far.Position.Y, to - from, far.Size.Y); break;
            case GrowDirection.Right: strip = new Rect2(near.End.X, far.Position.Y, to - from, far.Size.Y); break;
        }
        return new Rect2(GlobalPosition + strip.Position, strip.Size);
    }

    /// <summary>How far, up to <paramref name="want"/>, its tip can go from <paramref name="from"/>
    /// before it meets solid ground (its own body aside).</summary>
    private float FreeAhead(float from, float want)
    {
        PhysicsDirectSpaceState2D space = GetWorld2D()?.DirectSpaceState;
        if (space == null || want <= 0f) return Mathf.Max(0f, want);
        Vector2 step = StepVector;
        bool vertical = Direction is GrowDirection.Up or GrowDirection.Down;
        float width = Mathf.Max(1f, ThicknessPx - 2f * SideInsetPx);
        _probeShape.Size = vertical ? new Vector2(width, TipProbePx) : new Vector2(TipProbePx, width);
        var query = new PhysicsShapeQueryParameters2D
        {
            Shape = _probeShape,
            Transform = new Transform2D(0f, GlobalPosition + step * (from + TipProbePx * 0.5f + 0.5f)),
            Motion = step * want,
            CollisionMask = 1u << (Units.LayerGround - 1),
            CollideWithAreas = false,
            CollideWithBodies = true,
            Exclude = new Godot.Collections.Array<Rid> { _solid.GetRid() },
        };
        float[] fractions = space.CastMotion(query);
        float safe = fractions != null && fractions.Length > 0 ? fractions[0] : 1f;
        return Mathf.Clamp(safe, 0f, 1f) * want;
    }

    /// <summary>The bodies in <paramref name="box"/> that terrain holds (a body that passes through
    /// the ground — the soul — is never in a vine's way).</summary>
    private IEnumerable<CharacterBody2D> BodiesIn(Rect2 box)
    {
        uint mask = (1u << (Units.LayerPlayer - 1)) | (1u << (Units.LayerFoes - 1));
        uint ground = 1u << (Units.LayerGround - 1);
        foreach (GodotObject found in Overlapping(box, mask))
            if (found is CharacterBody2D body && (body.CollisionMask & ground) != 0) yield return body;
    }

    private List<GodotObject> Overlapping(Rect2 box, uint mask)
    {
        var found = new List<GodotObject>();
        PhysicsDirectSpaceState2D space = GetWorld2D()?.DirectSpaceState;
        if (space == null || box.Size.X <= 0f || box.Size.Y <= 0f) return found;
        _probeShape.Size = box.Size;
        var query = new PhysicsShapeQueryParameters2D
        {
            Shape = _probeShape,
            Transform = new Transform2D(0f, box.GetCenter()),
            CollisionMask = mask,
            CollideWithAreas = false,
            CollideWithBodies = true,
            Exclude = new Godot.Collections.Array<Rid> { _solid.GetRid() },
        };
        foreach (Godot.Collections.Dictionary hit in space.IntersectShape(query, 16))
            if (hit["collider"].AsGodotObject() is GodotObject o && !found.Contains(o)) found.Add(o);
        return found;
    }

    /// <summary>Lays its solid body and its cells over what has grown (none as a stump).</summary>
    private void ApplyExtent()
    {
        bool live = Stage is Phase.Growing or Phase.Standing && GrownPx > Epsilon;
        Rect2 box = LocalBox(live ? GrownPx : 0f);
        if (_solid != null)
        {
            if (live)
            {
                ((RectangleShape2D)_solid.BoxShape.Shape).Size = box.Size;
                _solid.BoxShape.Position = box.GetCenter();
            }
            _solid.BoxShape.SetDeferred(CollisionShape2D.PropertyName.Disabled, !live);
        }
        int active = live ? Mathf.Clamp(Mathf.CeilToInt(GrownPx / _cellSpacingPx - Epsilon), 1, _cells.Count) : 0;
        float spacing = active > 0 ? GrownPx / active : 0f;
        float radius = Mathf.Sqrt(ThicknessPx * ThicknessPx * 0.25f + spacing * spacing * 0.25f);
        Vector2 step = StepVector;
        for (int i = 0; i < _cells.Count; i++)
        {
            ObstacleCell cell = _cells[i];
            bool on = i < active;
            if (on)
            {
                cell.Position = step * (spacing * (i + 0.5f));
                cell.Radius = radius;
            }
            cell.Listed = on;
        }
        QueueRedraw();
    }

    // ── Feedback (Docs/Feedback.gdd): its cues fall back to a foe's ──────────────────────

    private string _feedbackId;
    public virtual string FeedbackId => _feedbackId ??= FeedbackIds.FromTypeName(GetType().Name);
    public virtual string FeedbackClass => CueOwners.Foe;
    public CombatSide Side => CombatSide.Foe;
    public FeedbackState FeedbackState => _burn > 0f ? FeedbackState.Burning : FeedbackState.None;
    public Vector2 FeedbackCenter => WorldBox.GetCenter();
    public float FeedbackRadius => Mathf.Max(ThicknessPx, Stage is Phase.Growing or Phase.Standing ? GrownPx : 0f) * 0.5f;
    public bool InHitStop => false;

    public void FlashTint(Color tint, float seconds)
    {
        _flashColor = tint;
        _flash = Mathf.Max(_flash, seconds);
        QueueRedraw();
    }

    /// <summary>The flash over its look this frame (alpha 0 with none).</summary>
    protected Color FlashNow => _flash > 0f ? new Color(_flashColor, _flashColor.A * Mathf.Clamp(_flash / FlashSeconds, 0f, 1f)) : Colors.Transparent;

    /// <summary>What a painted look is multiplied by this frame: white, or with a flash on, brighter
    /// than white and toward the flash's colour (a rectangle laid over a picture would show its box).</summary>
    protected Color FlashModulate
    {
        get
        {
            Color flash = FlashNow;
            if (flash.A <= 0f) return Colors.White;
            return new Color(1f + flash.A * (0.4f + flash.R), 1f + flash.A * (0.4f + flash.G), 1f + flash.A * (0.4f + flash.B), 1f);
        }
    }

    /// <summary>1 as it comes to rest, falling to 0: how much of its last frame of growth still
    /// shows over the still it rests on.</summary>
    protected float SettleNow => Mathf.Clamp(_settle / SettleSeconds, 0f, 1f);
}
