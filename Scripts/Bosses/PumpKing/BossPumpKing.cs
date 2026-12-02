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
///   hands  recast        — his Black Prison has formed: the second phase, at once
///          black prison  — his ring is full: open it 5 m ahead of where the player is moving
///                          (Realms.gdd §13), so they walk into its centre during the warning
///          soul away     — the player has been in his face too long: Soul Form (his head
///                          bursts in their face, v0.15), new perch
///          soul home     — knocked far below his perch (a tower's top): Soul Form back up
///          bowl          — head on his neck and pumped enough for the range: throw it
///          pump up       — pump toward the shell the range calls for
///
/// He holds the high ground and lobs downhill. Since v0.15 his head bursts where it first
/// lands (it no longer rolls the slope), so the climb toward him is where it hurts; the
/// "detonate" and "call back" rules went with the roll (FOES.gdd §8.3).
/// </summary>
public partial class BossPumpKing : PumpKing, IBossFighter
{
    public override CombatSide Side => CombatSide.Foe;
    protected override CharacterAmmoDef AmmoDefinition => BossTable.PumpKing.Ammo;

    // ── His own kit numbers (v0.15 round 2, the owner: "his boss version should have multiple
    // heads shooting at the same time, and shorter CD for shift") ──────────────────────────
    /// <summary>One throw sends this many heads, this many degrees apart about his aim: from
    /// a tower they come down a few metres apart, a carpet of blasts.</summary>
    public const int BossHeadsPerThrow = 3;
    public const float BossHeadSpreadDegrees = 20f;   // round 3, the owner: "9 is too small. Make it 20"
    protected override int HeadsPerThrow => BossHeadsPerThrow;
    protected override float HeadSpreadDegrees => BossHeadSpreadDegrees;
    /// <summary>His Soul Form comes back after this, not the protagonist's 14 s.</summary>
    public const float BossSoulCooldownSeconds = 10f;  // round 3, the owner: "Make it 10s" (8 in round 2)

    // ── Rule tuning (FOES.gdd §8.3; metres and seconds; first pass) ──────────────
    /// <summary>"In my face": the player this close, and about level with him…</summary>
    private const float PressureRangeM = 3.5f;
    private const float PressureLevelM = 2.5f;
    /// <summary>…for this long, and he leaves in Soul Form.</summary>
    private const float PressureSeconds = 1.2f;
    /// <summary>Pump stacks he wants before a throw, by range: none up close.</summary>
    private const float PumpOneBeyondM = 5f;
    private const float PumpTwoBeyondM = 8f;
    private const float PumpThreeBeyondM = 14f;
    /// <summary>How far ahead of a moving player he aims.</summary>
    private const float LeadSeconds = 0.25f;
    /// <summary>Knocked this far below his perch — more than a jump climbs, a tower's height —
    /// he flies home in Soul Form when it is ready (v0.15 round 2: his castle's perches are the
    /// tops of two towers).</summary>
    public const float HomeBelowM = 7f;
    /// <summary>Close enough to a perch to call it reached.</summary>
    private const float PerchReachM = 0.6f;
    /// <summary>In Soul Form he crosses this far above the higher of the two ends…</summary>
    private const float SoulCruiseM = 1.5f;
    /// <summary>…and starts coming down once this close to the perch, sideways.</summary>
    private const float SoulDescendWithinM = 2f;
    /// <summary>The Black Prison (Realms.gdd §13, the owner): its centre goes this far ahead of
    /// the player along the way they are moving, so the warning walks them into it…</summary>
    public const float PrisonLeadM = 5f;
    /// <summary>…unless they are this slow across: then he opens it on them.</summary>
    public const float PrisonStillMps = 1f;

    private BossBrain _brain;
    private BossArena _arena;
    private readonly BossSenses _senses = new();

    private int _perch;                // index of the perch he is holding / heading for
    private float _pressure;           // seconds the player has been in his face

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
        SoulCooldown = BossSoulCooldownSeconds * def.CooldownScale;
        PumpInnerCD *= def.CooldownScale;

        _arena = arena;
        _perch = arena.HomeIndex;
        _brain = BossBrain.Attach(this, def.DecisionSeconds);
        _brain.Sense = Sense;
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

        bool crowded = _senses.HasTarget && _senses.Distance <= Units.Px(PressureRangeM)
            && Mathf.Abs(_senses.ToTarget.Y) <= Units.Px(PressureLevelM);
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
            Cooldown = 0.3f,
        });
        rules.Add(new BossRule(BossBrain.Act, "black prison", () => UltReady && _senses.HasTarget && PrisonAimInReach())
        {
            OnStart = () =>
            {
                pad.Aim = PrisonAim();
                pad.Tap(ControlAction.Ult);
            },
            Cooldown = 0.5f,
        });
        rules.Add(new BossRule(BossBrain.Act, "soul away",
            () => SoulReady && _pressure >= PressureSeconds && _arena.Perches.Count > 1)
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
            Cooldown = 2f,
        });
        rules.Add(new BossRule(BossBrain.Act, "soul home",
            () => SoulReady && _senses.OnFloor && PerchPoint.Y < GlobalPosition.Y - Units.Px(HomeBelowM))
        {
            OnStart = () =>
            {
                _perch = BossArena.NearestTo(_arena.Perches, GlobalPosition);
                _cruiseY = null;
                pad.Tap(ControlAction.Skill1);
            },
            Cooldown = 2f,
        });
        rules.Add(new BossRule(BossBrain.Act, "bowl", () => HeadReady && _senses.HasTarget && PumpStacks >= WantedPumps())
        {
            OnStart = () =>
            {
                pad.Aim = GlobalPosition + ThrowDirection() * Units.Px(4f);
                pad.Tap(ControlAction.Attack);
            },
            Cooldown = 0.4f,
        });
        rules.Add(new BossRule(BossBrain.Act, "pump up", () => PumpReady && _senses.HasTarget && PumpStacks < WantedPumps())
        {
            OnStart = () => pad.Tap(ControlAction.Skill2),
            Cooldown = PumpInnerCD + 0.05f,
        });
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
        if (Mathf.Abs(across) >= Units.Px(PrisonStillMps)) at.X += Mathf.Sign(across) * Units.Px(PrisonLeadM);
        return at;
    }

    /// <summary>His cast range reaches that point (the kit would pull a farther aim back).</summary>
    private bool PrisonAimInReach() =>
        _senses.HasTarget && GlobalPosition.DistanceTo(PrisonAim()) <= Units.Px(PrisonCastRangeM);

    /// <summary>Ring full, aim out of reach: walk toward the point he wants, jumping a step.</summary>
    private void CloseIn()
    {
        VirtualPad pad = _brain.Pad;
        float dx = PrisonAim().X - GlobalPosition.X;
        if (Mathf.Abs(dx) > Units.Px(PerchReachM))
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
        int wanted = metres > PumpThreeBeyondM ? 3 : metres > PumpTwoBeyondM ? 2 : metres > PumpOneBeyondM ? 1 : 0;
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
        ThrowDirectionAt(_senses.TargetPosition + _senses.TargetVelocity * LeadSeconds, _senses.TargetRadius);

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
        var heads = new (Vector2 At, float Seconds)[BossHeadsPerThrow];
        for (int k = 0; k < heads.Length; k++)
        {
            Vector2 dir = ClampToFiringSegments(aim.Rotated((k - (heads.Length - 1) * 0.5f) * Mathf.DegToRad(BossHeadSpreadDegrees)),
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
        float cap = Units.Px(PumpKingHead.MaxFallMps);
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
        float reach = Units.Px(PerchReachM);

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
        float near = Mathf.Max(Units.Px(PerchReachM), SoulMoveSpeed * _brain.DecisionSeconds * 0.75f);

        // The crossing height is fixed when the flight starts, just above the higher end:
        // the whole trip has to fit in four seconds at 10.5 m/s (v0.15), so no height is wasted.
        _cruiseY ??= Mathf.Min(GlobalPosition.Y, PerchPoint.Y) - Units.Px(SoulCruiseM);

        bool crossing = Mathf.Abs(offset.X) > Units.Px(SoulDescendWithinM);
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
