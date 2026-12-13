namespace Fableland.Bosses;

using Godot;
using Fableland.Data;

/// <summary>
/// BOSS PumpKing — the PumpKing you meet at the Kingdom of Horror's 4-1, on the balcony of
/// his castle, and recruit by beating him (NODES.gdd §4.5, FOES.gdd §8.3).
///
/// He IS the protagonist's kit — the same head, shell and Soul Form, inherited — on the
/// other side: <see cref="Side"/> is Foe, so the base class makes his head bowl at the
/// player, takes his camera away and never lets him read the keyboard. He is NOT the
/// protagonist: bulk, damage, poise, magazine and cooldowns come from his own row,
/// <see cref="BossTable.PumpKing"/>.
///
/// His hands are a rule list (<see cref="BuildRules"/>) pressing the kit's own buttons:
///
///   legs   soul flight   — in Soul Form: fly to the perch he chose
///          close in      — his ring is full but where he'd aim is past his cast range: walk to it
///          hold perch    — otherwise: walk (and jump) back to his perch, face the player
///   hands  recast        — his Black Prison has formed: the second phase, at once (a follow-up)
///          black prison  — his ring is full: open it 5 m ahead of where the player is moving
///                          (Realms.gdd §13), so they walk into its centre during the warning
///          soul away     — the player has been in his face too long: Soul Form (his head
///                          bursts in their face, v0.15), new perch (defence)
///          soul home     — knocked far below his perch (a tower's top): Soul Form back up (defence)
///          bowl          — head on his neck and pumped enough for the range: throw it, one head,
///                          a few degrees off his aim (v0.22.5, the owner: "一次丢一个南瓜")
///          pump up       — pump toward the shell the range calls for (upkeep)
///          rest          — the brain's own, for every boss: while the dial holds attacks back
///                          (FOES.gdd §8.4b) — "black prison" and "bowl" wait; the rest go on
///
/// He holds the high ground and lobs downhill. Since v0.15 his head bursts where it first
/// lands (it no longer rolls the slope), so the climb toward him is where it hurts; the
/// "detonate" and "call back" rules went with the roll (FOES.gdd §8.3).
/// </summary>
public partial class BossPumpKing : PumpKing, IBossFighter
{
    public override CombatSide Side => CombatSide.Foe;
    // ── His numbers (v0.16): Bosses/PumpKing.json, basedOn Protagonists/PumpKing — the kit reads
    // its patched N, his brain reads B. ──
    protected override string NumbersPath => BossTable.PumpKing.NumbersPath;
    protected override PumpKingNumbers ReadNumbers() => Balance.Load<BossPumpKingNumbers>(NumbersPath);
    private BossPumpKingNumbers B => (BossPumpKingNumbers)N;
    private BossPumpKingBrain Brain => B.Brain;
    /// <summary>His file's, for code with no BOSS PumpKing at hand (the checks).</summary>
    private static BossPumpKingNumbers File => Balance.Load<BossPumpKingNumbers>(BossTable.PumpKing.NumbersPath);

    /// <summary>One throw's heads and their spread (his file's `ba`: the hero's, one head, since v0.22.5), and
    /// Soul Form's cooldown (`skill1`): for checks.</summary>
    public static int BossHeadsPerThrow => File.Ba.Heads;
    public static float BossHeadSpreadDegrees => File.Ba.SpreadDeg;
    public static float BossSoulCooldownSeconds => File.Skill1.CooldownSec;
    /// <summary>How far off his aim a throw may go, either way (`brain.aimJitterDeg`). For checks.</summary>
    public static float AimJitterDegrees => File.Brain.AimJitterDeg;

    // ── His brain's thresholds: his file's `brain` (FOES.gdd §8.3). For checks: ──
    public static float HomeBelowM => File.Brain.HomeBelowM;
    public static float PrisonLeadM => File.Brain.PrisonLeadM;
    public static float PrisonStillMps => File.Brain.PrisonStillMps;

    private BossBrain _brain;
    private BossArena _arena;
    private readonly BossSenses _senses = new();

    private int _perch;                // index of the perch he is holding / heading for
    private float _pressure;           // seconds the player has been in his face
    private Fableland.Map.DetRandom _aim;   // the fight's stream for his throws' angles (never GD.Randf)
    private readonly System.Collections.Generic.List<float> _aimJitters = new();

    /// <summary>Every throw's angle off his aim, in degrees, in order (positive: turned clockwise on the screen) —
    /// for checks. A throw draws exactly one number from his own stream, so the n-th throw of a fight is the n-th
    /// number of its seed, whenever it comes.</summary>
    public System.Collections.Generic.IReadOnlyList<float> AimJitters => _aimJitters;

    /// <summary>His last throw: where his aim pointed, and where he threw (the pad's aim) — for checks.</summary>
    public Vector2 LastAimed { get; private set; }
    public Vector2 LastThrown { get; private set; }

    // ── The boss mark ─────────────────────────────────────────────────────────

    /// <summary>
    /// NOTE(art): placeholder. A black-coated PumpKing whose head is off is nearly invisible
    /// against his own castle's black stone, and the realm's rule is that a fighter reads
    /// first (RealmStyleBible §2.6). Until his boss art exists, a small mark in the realm's
    /// danger red hangs over him — the same colour as the pennants on his battlements.
    /// </summary>
    public override void _Draw()
    {
        base._Draw();
        float top = _markTop;
        Vector2[] mark = { new(-Units.ViewPx(9f), top), new(Units.ViewPx(9f), top), new(0f, top + Units.ViewPx(14f)) };
        DrawColoredPolygon(mark, new Color("#D8323A"));
        DrawPolyline(new[] { mark[0], mark[1], mark[2], mark[0] }, new Color("#FFF1A8"), 1.5f, antialiased: true);
    }

    /// <summary>The mark rides over the top of his head, which grows up with every pump
    /// (v0.15 round 2: grown about its jaw), and never sits lower than 2.3 m.</summary>
    private float _markTop = -Units.Px(2.3f);

    public override void _Process(double delta)
    {
        base._Process(delta);
        float top = Mathf.Min(-Units.Px(2.3f), NeckHeadTop - Units.ViewPx(16f));
        if (Mathf.Abs(top - _markTop) > 0.5f)
        {
            _markTop = top;
            QueueRedraw();
        }
    }

    // ── IBossFighter ──────────────────────────────────────────────────────────

    public void BeginFight(BossDef def, int foeLevel, BossArena arena)
    {
        BossSetup.ApplyRow(this, def, foeLevel);
        KitCooldownScale = def.CooldownScale;   // his file's skill1/skill2 cooldowns, times his row's scale

        _arena = arena;
        _perch = arena.HomeIndex;
        // His brain, its dial from the fight (the story, the node, the day: FOES.gdd §8.4b), its stream the fight's.
        _brain = BossBrain.Attach(this, def, foeLevel, arena);
        _brain.Sense = Sense;
        _aim = _brain.Stream("pumpking.aim");
        BuildRules(_brain.Rules);
    }

    public void StandDown()
    {
        Invincible = true;
        UltChargePerSecond = 0f;     // the fight is over: his ring stops filling
        _brain?.Sleep();
    }

    public string BrainState => _brain?.Describe() ?? "no brain";

    /// <summary>The perch he is holding or flying to — for tests and the debug HUD.</summary>
    public Vector2 PerchPoint => _arena != null ? _arena.Perches[_perch] : GlobalPosition;

    // ── Senses ────────────────────────────────────────────────────────────────

    private void Sense(float dt)
    {
        _senses.Sample(this, dt);

        bool crowded = _senses.HasTarget && _senses.Distance <= Units.Px(Brain.PressureRangeM)
            && Mathf.Abs(_senses.ToTarget.Y) <= Units.Px(Brain.PressureLevelM);
        _pressure = crowded ? _pressure + dt : Mathf.Max(0f, _pressure - dt * 0.5f);
    }

    // ── Rules ─────────────────────────────────────────────────────────────────

    private void BuildRules(BossRuleSet rules)
    {
        VirtualPad pad = _brain.Pad;

        // legs
        rules.Add(new BossRule(BossBrain.Move, "soul flight", () => CurrentState == PKState.Soul) { Each = FlyToPerch });
        rules.Add(new BossRule(BossBrain.Move, "close in", () => UltReady && _senses.HasTarget && !PrisonAimInReach()) { Each = CloseIn });
        rules.Add(new BossRule(BossBrain.Move, "hold perch", () => true) { Each = HoldPerch });

        // hands, most urgent first: his ultimate before anything his head does
        rules.Add(new BossRule(BossBrain.Act, "recast", () => Prison is { Standing: true, RecastUsed: false })
        {
            OnStart = () => pad.Tap(ControlAction.Ult),
            Cooldown = Brain.RuleCooldowns.RecastSec,
            Kind = BossRuleKind.FollowUp,     // the prison's second half: its first chose the moment
        });
        rules.Add(new BossRule(BossBrain.Act, "black prison", () => UltReady && _senses.HasTarget && PrisonAimInReach())
        {
            OnStart = () =>
            {
                pad.Aim = PrisonAim();
                pad.Tap(ControlAction.Ult);
            },
            Cooldown = Brain.RuleCooldowns.BlackPrisonSec,
            Busy = () => Prison != null,      // its warning and its hold are the attack
        });
        rules.Add(new BossRule(BossBrain.Act, "soul away",
            () => SoulReady && _pressure >= Brain.PressureSec && _arena.Perches.Count > 1)
        {
            OnStart = () =>
            {
                // Leave for the perch farthest from the player — never the one he is on.
                Vector2 from = _senses.HasTarget ? _senses.TargetPosition : GlobalPosition;
                _perch = BossArena.FarthestFrom(_arena.Perches, from, except: BossArena.NearestTo(_arena.Perches, GlobalPosition));
                _pressure = 0f;
                _cruiseY = null;
                pad.Tap(ControlAction.Skill1);
            },
            Cooldown = Brain.RuleCooldowns.SoulAwaySec,
            Kind = BossRuleKind.Defence,      // away from a player in his face: never held back by the dial
        });
        rules.Add(new BossRule(BossBrain.Act, "soul home",
            () => SoulReady && _senses.OnFloor && PerchPoint.Y < GlobalPosition.Y - Units.Px(Brain.HomeBelowM))
        {
            OnStart = () =>
            {
                _perch = BossArena.NearestTo(_arena.Perches, GlobalPosition);
                _cruiseY = null;
                pad.Tap(ControlAction.Skill1);
            },
            Cooldown = Brain.RuleCooldowns.SoulHomeSec,
            Kind = BossRuleKind.Defence,      // back to his ground
        });
        rules.Add(new BossRule(BossBrain.Act, "bowl", () => HeadReady && _senses.HasTarget && PumpStacks >= WantedPumps())
        {
            OnStart = Bowl,
            Cooldown = Brain.RuleCooldowns.BowlSec,
        });
        rules.Add(new BossRule(BossBrain.Act, "pump up", () => PumpReady && _senses.HasTarget && PumpStacks < WantedPumps())
        {
            OnStart = () => pad.Tap(ControlAction.Skill2),
            Cooldown = PumpInnerCD + Brain.RuleCooldowns.PumpSlackSec,
            Kind = BossRuleKind.Upkeep,       // a shell for the next throw: he may pump while he rests
        });
    }

    /// <summary>
    /// One head at a time (the owner, 2026-12-13: "Pumpking还是一次丢一个南瓜吧，每次丢的时候可以有些许的eps角度";
    /// until v0.22.5 three, 20° apart): his aim, turned by a few degrees drawn from the fight's own stream — up to
    /// <c>brain.aimJitterDeg</c> either way, the same throws for the same seed. The kit throws where the pad aims,
    /// inside its firing segments. At 6 m a few degrees move the burst a few centimetres; from a tower 40 m off, a
    /// few metres: he no longer lands every far throw on a player who stands still.
    /// </summary>
    private void Bowl()
    {
        VirtualPad pad = _brain.Pad;
        Vector2 aimed = ThrowDirection();
        float jitter = (float)(_aim.NextDouble() * 2.0 - 1.0) * Brain.AimJitterDeg;
        Vector2 thrown = aimed.Rotated(Mathf.DegToRad(jitter));
        _aimJitters.Add(jitter);
        LastAimed = aimed;
        LastThrown = thrown;
        pad.Aim = GlobalPosition + thrown * Units.Px(4f);
        pad.Tap(ControlAction.Attack);
    }

    /// <summary>
    /// Where his Black Prison goes (Realms.gdd §13): 5 m ahead of the player along the way they
    /// are moving across — they walk into its centre during the 1 s warning. A player standing
    /// still gets it on them; one in the air, at their own height.
    /// </summary>
    public Vector2 PrisonAim()
    {
        Vector2 at = _senses.TargetPosition;
        float across = _senses.TargetVelocity.X;
        if (Mathf.Abs(across) >= Units.Px(Brain.PrisonStillMps)) at.X += Mathf.Sign(across) * Units.Px(Brain.PrisonLeadM);
        return at;
    }

    /// <summary>His cast range reaches that point (the kit would pull a farther aim back).</summary>
    private bool PrisonAimInReach() =>
        _senses.HasTarget && GlobalPosition.DistanceTo(PrisonAim()) <= Units.Px(N.Ult.CastRangeM);

    /// <summary>Ring full, aim out of reach: walk toward the point he wants, jumping a step.</summary>
    private void CloseIn()
    {
        VirtualPad pad = _brain.Pad;
        float dx = PrisonAim().X - GlobalPosition.X;
        if (Mathf.Abs(dx) > Units.Px(Brain.PerchReachM))
        {
            pad.Hold(dx > 0f ? ControlAction.MoveRight : ControlAction.MoveLeft);
            pad.Facing = 0f;
        }
        if (_senses.OnFloor && _senses.OnWall) pad.Tap(ControlAction.Jump);
    }

    /// <summary>The shell he wants before a throw: the farther the player, the longer he
    /// can afford to pump — and the more he will need it when they arrive.</summary>
    private int WantedPumps()
    {
        float metres = _senses.Distance / Units.PixelsPerMeter;
        int wanted = metres > Brain.PumpThreeBeyondM ? 3 : metres > Brain.PumpTwoBeyondM ? 2 : metres > Brain.PumpOneBeyondM ? 1 : 0;
        return Mathf.Min(wanted, MaxPumpStacks);
    }

    /// <summary>
    /// Where to throw (v0.15 round 2): every angle of the kit's firing segments (±60° of level)
    /// is flown as the head flies it — his share of gravity, his own speed added, the 15 m/s fall
    /// cap that makes a throw off a tower carry about twice what the textbook arc says — and as
    /// big as it is, against the ground it would burst on (a tower's own roof stops the low
    /// throws from its middle). The angle whose burst comes nearest the player wins, the flatter
    /// of two that tie. Out of reach, the nearest it gets: the player coming at him walks into it.
    /// </summary>
    public Vector2 ThrowDirection() =>
        ThrowDirectionAt(_senses.TargetPosition + _senses.TargetVelocity * Brain.LeadSec, _senses.TargetRadius);

    /// <summary><see cref="ThrowDirection"/> at a given point and body radius (for checks).</summary>
    public Vector2 ThrowDirectionAt(Vector2 to, float targetRadius = 0f, Vector2? launch = null)
    {
        _targetReach = targetRadius + HeadRadiusPx;
        Vector2 from = launch ?? HeadLaunchPoint;
        Vector2 own = launch.HasValue ? Vector2.Zero : Velocity;   // from elsewhere: standing there
        float side = to.X >= from.X ? 1f : -1f;
        PhysicsDirectSpaceState2D space = IsInsideTree() ? GetWorld2D().DirectSpaceState : null;
        _flight ??= new PhysicsShapeQueryParameters2D { Shape = new CircleShape2D { Radius = HeadRadiusPx } };
        _flight.CollisionMask = (1u << (Units.LayerGround - 1)) | (1u << (Units.LayerPlatform - 1));
        var miss = new float[121];
        float best = float.MaxValue;
        for (int i = 0; i <= 120; i++)
        {
            float a = Mathf.DegToRad(i - 60);
            miss[i] = BurstMiss(from, new Vector2(side * Mathf.Cos(a), -Mathf.Sin(a)) * HeadLaunchSpeed + own, to, space);
            best = Mathf.Min(best, miss[i]);
        }
        int pick = -1;
        for (int i = 0; i <= 120; i++)                       // the flattest within half a metre of the best
        {
            if (miss[i] > best + Units.Px(0.5f)) continue;
            if (pick < 0 || Mathf.Abs(i - 60) < Mathf.Abs(pick - 60)) pick = i;
        }
        float angle = Mathf.DegToRad(pick - 60);
        return new Vector2(side * Mathf.Cos(angle), -Mathf.Sin(angle));
    }

    /// <summary>Where a head thrown along <paramref name="dir"/> at <paramref name="to"/> is
    /// predicted to go off, and how far from it (for checks).</summary>
    public (Vector2 At, float Miss) PredictBurst(Vector2 to, Vector2 dir, float targetRadius = 0f)
    {
        _targetReach = targetRadius + HeadRadiusPx;
        PhysicsDirectSpaceState2D space = IsInsideTree() ? GetWorld2D().DirectSpaceState : null;
        _flight ??= new PhysicsShapeQueryParameters2D { Shape = new CircleShape2D { Radius = HeadRadiusPx } };
        _flight.CollisionMask = (1u << (Units.LayerGround - 1)) | (1u << (Units.LayerPlatform - 1));
        float miss = BurstMiss(HeadLaunchPoint, dir * HeadLaunchSpeed + Velocity, to, space);
        return (_lastBurst, miss);
    }

    private Vector2 _lastBurst;
    private int _lastBurstTicks;
    private float _targetReach;

    /// <summary>Where each head of one throw from <paramref name="perch"/> (standing there) at
    /// <paramref name="to"/> is predicted to go off, and after how long — his aim, then the spread
    /// about it as <see cref="PumpKing"/> throws it (for checks).</summary>
    public (Vector2 At, float Seconds)[] PredictVolley(Vector2 perch, Vector2 to, float targetRadius)
    {
        Vector2 from = perch + (HeadLaunchPoint - GlobalPosition);
        Vector2 aim = ThrowDirectionAt(to, targetRadius, from);
        PhysicsDirectSpaceState2D space = IsInsideTree() ? GetWorld2D().DirectSpaceState : null;
        var heads = new (Vector2 At, float Seconds)[N.Ba.Heads];
        for (int k = 0; k < heads.Length; k++)
        {
            Vector2 dir = ClampToFiringSegments(aim.Rotated((k - (heads.Length - 1) * 0.5f) * Mathf.DegToRad(N.Ba.SpreadDeg)),
                to.X >= from.X ? 1f : -1f);
            BurstMiss(from, dir * HeadLaunchSpeed, to, space);
            heads[k] = (_lastBurst, _lastBurstTicks / 60f);
        }
        return heads;
    }

    /// <summary>The head's collision circle (Scenes/PumpKingHead.tscn), px.</summary>
    private const float HeadRadiusPx = 44f;
    private PhysicsShapeQueryParameters2D _flight;

    /// <summary>How far from <paramref name="to"/> a head launched at <paramref name="velocity"/>
    /// goes off: 0 where it touches the target's body (its circle reaches theirs), else where its
    /// circle first meets the ground (or a platform it comes down onto). A head that passes a
    /// player on a hillside flies on down the hill: a burst is a contact, not a height. Flown in
    /// physics ticks, as <see cref="PumpKingHead"/> flies; 4 s at most. With no physics space (a
    /// check off the tree), where it comes down through the target's height.</summary>
    private float BurstMiss(Vector2 from, Vector2 velocity, Vector2 to, PhysicsDirectSpaceState2D space)
    {
        const float dt = 1f / 60f;
        float g = Units.Gravity * GravityScale;          // the head falls as its thrower does (Zone6.gdd §7)
        float cap = Units.Px(N.Shots.Head.MaxFallMps);
        Vector2 p = from, v = velocity;
        for (int i = 0; i < 240; i++)
        {
            _lastBurstTicks = i + 1;
            v.Y = Mathf.Clamp(v.Y + g * dt, -cap, cap);
            Vector2 step = v * dt;
            // The target's body first: the segment's nearest point to its centre.
            float along = step.LengthSquared() > 0f ? Mathf.Clamp((to - p).Dot(step) / step.LengthSquared(), 0f, 1f) : 0f;
            if ((p + step * along).DistanceTo(to) <= _targetReach)
            {
                _lastBurst = p + step * along;
                return 0f;
            }
            if (space != null)
            {
                _flight.Transform = new Transform2D(0f, p);
                _flight.Motion = step;
                float[] cast = space.CastMotion(_flight);
                if (cast.Length >= 2 && cast[0] < 1f)
                {
                    _lastBurst = p + step * cast[0];
                    return _lastBurst.DistanceTo(to);
                }
            }
            Vector2 next = p + step;
            if (space == null && v.Y > 0f && p.Y <= to.Y && next.Y >= to.Y)
            {
                _lastBurst = p.Lerp(next, (to.Y - p.Y) / Mathf.Max(0.001f, next.Y - p.Y));
                return _lastBurst.DistanceTo(to);
            }
            p = next;
        }
        _lastBurst = p;
        return p.DistanceTo(to);
    }

    // ── Legs ──────────────────────────────────────────────────────────────────

    /// <summary>On foot: get back to the perch and stand on it, watching the player.</summary>
    private void HoldPerch()
    {
        VirtualPad pad = _brain.Pad;
        Vector2 offset = PerchPoint - GlobalPosition;
        float reach = Units.Px(Brain.PerchReachM);

        if (Mathf.Abs(offset.X) > reach)
        {
            pad.Hold(offset.X > 0f ? ControlAction.MoveRight : ControlAction.MoveLeft);
            pad.Facing = 0f;                             // walking sets his facing
        }
        else if (_senses.HasTarget)
        {
            pad.Facing = Mathf.Sign(_senses.ToTarget.X);
        }

        // A perch is a ledge above its approach: once under it, or stopped by a step, jump.
        bool perchIsAbove = offset.Y < -Units.Px(1.5f);
        bool underIt = Mathf.Abs(offset.X) < Units.Px(3f);
        bool blocked = _senses.OnWall && Mathf.Abs(offset.X) > reach;
        if (_senses.OnFloor && ((perchIsAbove && underIt) || blocked)) pad.Tap(ControlAction.Jump);
    }

    /// <summary>In Soul Form: climb clear of the higher end, cross, then come down on the
    /// perch. Soul flight has no gravity, so "up" and "down" are held buttons (Jump /
    /// MoveDown), and holding two directions flies the diagonal at the same speed.</summary>
    private void FlyToPerch()
    {
        VirtualPad pad = _brain.Pad;
        Vector2 offset = PerchPoint - GlobalPosition;
        // Close enough to stop: wide enough that a decision always falls inside it — a soul
        // flies 1.6 m between two decisions at 10.5 m/s (v0.15), and a narrower window would
        // see him pass the perch and turn back, over and over.
        float near = Mathf.Max(Units.Px(Brain.PerchReachM), SoulMoveSpeed * _brain.DecisionSeconds * 0.75f);

        // The crossing height is fixed when the flight starts, just above the higher end:
        // the whole trip has to fit in four seconds at 10.5 m/s (v0.15), so no height is wasted.
        _cruiseY ??= Mathf.Min(GlobalPosition.Y, PerchPoint.Y) - Units.Px(Brain.SoulCruiseM);

        bool crossing = Mathf.Abs(offset.X) > Units.Px(Brain.SoulDescendWithinM);
        // The last of it is always from just above: a perch is often one-way (a balcony), and a
        // soul that ends under its surface falls through it (v0.15 round 2: his castle's perch
        // balcony is above the trip's start).
        float wantedY = crossing ? _cruiseY.Value : PerchPoint.Y - near * 0.8f;
        float dy = wantedY - GlobalPosition.Y;

        if (Mathf.Abs(offset.X) > near)
            pad.Hold(offset.X > 0f ? ControlAction.MoveRight : ControlAction.MoveLeft);
        if (dy < -near * 0.6f) pad.Hold(ControlAction.Jump);
        else if (dy > near * 0.6f) pad.Hold(ControlAction.MoveDown);
    }

    private float? _cruiseY;           // the height the current flight crosses at
}
