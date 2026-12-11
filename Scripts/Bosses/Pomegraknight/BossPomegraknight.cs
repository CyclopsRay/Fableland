namespace Fableland.Bosses;

using Godot;
using Fableland.Data;

/// <summary>
/// BOSS Pomegraknight — the Pomegraknight you meet at the Vanilla Kingdom's 4-1, in the castle's Royal
/// Garden or on its sea wall, and recruit by beating her (NODES.gdd §4.5, FOES.gdd §8.3b).
///
/// She IS the protagonist's kit — the same three-stage combo, Blush and its Fire Tornado, Pome Seed
/// Eruption and Pome Grenade, inherited — on the other side: <see cref="Side"/> is Foe, so the base class
/// turns her blows on the player, takes her camera away and never lets her read the keyboard. She is NOT
/// the protagonist: bulk, damage, poise and her ring come from her own file,
/// <c>Bosses/Pomegraknight.json</c>, which also turns her signature up one notch — Blush every 7 s, not
/// 10 (the rule every realm boss follows, FOES.gdd §8.2). Her magazine, speed and everything else are
/// the hero's.
///
/// Where BOSS PumpKing holds a perch and lobs from it, she rushes in: the arena's perches only place her
/// at the start, on the one farthest from the player (BossMission), and she fights wherever they stand.
/// Her hands are a rule list (<see cref="BuildRules"/>) pressing the kit's own buttons:
///
///   legs   stick    — her Fire Tornado spins: walk onto the player and stay on them (the box is
///                     centred on her); jump when they are above it
///          chase    — the player is out of her reach: run at them; jump for a ledge they are on or a
///                     step that stops her; drop through a platform when they are below
///          face     — in reach: stand and face them
///   hands  grenade  — her ring is full and the player is within the Grenade's radius: Q
///          tornado  — Blush's window is open and the player is in the box, or the window is closing:
///                     Attack (the Fire Tornado in place of slash 1)
///          blush    — Blush is ready and the player is near: Shift
///          seeds    — E is ready and the player is near but out of reach, or on a ledge above her
///                     within the same reach across (her seeds fall around her): E
///          slash    — the player has stood in her cone for her tell: Attack, one tap a swing
///
/// Her tell is that wait: she stops, faces the player and cuts only after <c>brain.tellSec</c> in her
/// cone. The kit's swing lands on the press (its hits are not on the clips' frames yet), so a brain that
/// decides every 0.15 s would otherwise cut a player the moment they stepped into reach.
/// </summary>
public partial class BossPomegraknight : Pomegraknight, IBossFighter
{
    public override CombatSide Side => CombatSide.Foe;
    // ── Her numbers: Bosses/Pomegraknight.json, basedOn Protagonists/Pomegraknight — the kit reads its
    // patched N, her brain reads B. ──
    protected override string NumbersPath => BossTable.Pomegraknight.NumbersPath;
    protected override PomegraknightNumbers ReadNumbers() => Balance.Load<BossPomegraknightNumbers>(NumbersPath);
    private BossPomegraknightNumbers B => (BossPomegraknightNumbers)N;
    private BossPomegraknightBrain Brain => B.Brain;
    /// <summary>Her file's, for code with no BOSS Pomegraknight at hand (the checks).</summary>
    private static BossPomegraknightNumbers File => Balance.Load<BossPomegraknightNumbers>(BossTable.Pomegraknight.NumbersPath);

    /// <summary>Blush's cooldown in her file (`skill1`): her notch. For checks.</summary>
    public static float BossBlushCooldownSeconds => File.Skill1.CooldownSec;
    /// <summary>Her tell (`brain.tellSec`). For checks.</summary>
    public static float TellSeconds => File.Brain.TellSec;
    /// <summary>How far across a player above her may stand for her seeds (`brain.seedsWithinM`). For checks.</summary>
    public float SeedsReachAcrossMetres => Brain.SeedsWithinM;

    private BossBrain _brain;
    private readonly BossSenses _senses = new();
    // Her tell: seconds since a decision first saw the player in her slash cone, counted from that
    // decision (so the whole tell passes after she has seen them); below 0 while they are not in it.
    private float _inCone = -1f;

    /// <summary>A decision's dt is summed from frames; two of them can fall a hair short of a tell
    /// that is a whole number of decisions.</summary>
    private const float TellSlackSec = 0.001f;

    // ── The boss mark ─────────────────────────────────────────────────────────

    /// <summary>Where the mark hangs: its top this far over her head, whatever her size (her kit's body
    /// is 2 m and its origin is its centre, so her head is 1 m over it before she is scaled).</summary>
    private const float MarkGapM = 1.2f;
    private const float HeadM = 1f;

    /// <summary>
    /// NOTE(art): placeholder. A run begun in the Vanilla Kingdom as Pomegraknight meets her own mirror
    /// at the capital: two of the same fighter on one lawn, and a fighter must read first
    /// (RealmStyleBible §2.6). Until her boss art exists, the same mark BOSS PumpKing wears hangs over
    /// her — a small triangle in danger red.
    /// </summary>
    public override void _Draw()
    {
        base._Draw();
        // Drawn in her own space, which her size scales: undo it, so the mark keeps its size on screen
        // and its gap over her head.
        float s = BodyScale;
        float top = -Units.Px(HeadM) - Units.Px(MarkGapM) / s;
        Vector2[] mark = { new(-Units.ViewPx(9f) / s, top), new(Units.ViewPx(9f) / s, top), new(0f, top + Units.ViewPx(14f) / s) };
        DrawColoredPolygon(mark, new Color("#D8323A"));
        DrawPolyline(new[] { mark[0], mark[1], mark[2], mark[0] }, new Color("#FFF1A8"), 1.5f / s, antialiased: true);
    }

    // ── IBossFighter ──────────────────────────────────────────────────────────

    public void BeginFight(BossDef def, int foeLevel, BossArena arena)
    {
        BossSetup.ApplyRow(this, def, foeLevel);
        // Her row's multiplier on the kit's cooldowns (×1 today: her notch is in her file), as a scale
        // on top of the file, never written back into a number.
        SetCooldownScale(BossSetup.Source, def.CooldownScale);

        // The arena's perches placed her (BossMission opens her on the farthest); she never goes
        // back to one, so the arena is not kept.
        _brain = BossBrain.Attach(this, def.DecisionSeconds);
        _brain.Sense = Sense;
        BuildRules(_brain.Rules);
    }

    public void StandDown()
    {
        Invincible = true;
        UltChargePerSecond = 0f;     // the fight is over: her ring stops filling
        _brain?.Sleep();
    }

    public string BrainState => _brain?.Describe() ?? "no brain";

    /// <summary>Seconds since she first saw the player in her slash cone, toward her tell; below 0 while
    /// they are not in it — for tests.</summary>
    public float TellProgress => _inCone;

    // ── Senses ────────────────────────────────────────────────────────────────

    private void Sense(float dt)
    {
        _senses.Sample(this, dt);
        _inCone = _senses.HasTarget && InCone() ? (_inCone < 0f ? 0f : _inCone + dt) : -1f;
        // A snag: she ran last decision and her feet have hardly moved across since.
        if (_ran && Mathf.Abs(_senses.Feet.X - _stallX) < Units.Px(Brain.StallMoveM)) _stallSec += dt;
        else
        {
            _stallX = _senses.Feet.X;
            _stallSec = 0f;
        }
        _ran = false;
    }

    private bool _ran;                  // the last decision held a move across
    private float _stallX, _stallSec;   // where her feet were when it began, and how long since

    /// <summary>The player is inside the cone her slash would strike now — the test
    /// <see cref="CharacterController.MeleeCone"/> makes: their circle within her reach, inside her
    /// half-angle about the way she faces (widened by the angle their radius subtends).</summary>
    private bool InCone()
    {
        Vector2 to = _senses.ToTarget;
        float distance = to.Length(), radius = _senses.TargetRadius;
        if (distance - radius > SlashRange) return false;
        if (distance <= 0.01f) return true;
        float tolerance = distance > radius ? Mathf.Asin(Mathf.Clamp(radius / distance, 0f, 1f)) : Mathf.Pi;
        return to.Normalized().Dot(new Vector2(Facing, 0f)) >= Mathf.Cos(Mathf.DegToRad(N.Ba.HalfAngleDeg) + tolerance);
    }

    /// <summary>The player would be inside her slash's cone if she turned to them: in reach, and no steeper above
    /// or below her centre than its half-angle (widened as <see cref="InCone"/> widens it). Reach is a circle and
    /// the cone a wedge: a player close below a 3 m body's centre is in the one and not the other.</summary>
    private bool CouldStrike()
    {
        Vector2 to = _senses.ToTarget;
        float distance = to.Length(), radius = _senses.TargetRadius;
        if (distance - radius > SlashRange) return false;
        if (distance <= radius) return true;
        float tolerance = Mathf.Asin(Mathf.Clamp(radius / distance, 0f, 1f));
        return Mathf.Abs(to.X) / distance >= Mathf.Cos(Mathf.DegToRad(N.Ba.HalfAngleDeg) + tolerance);
    }

    /// <summary>Within her slash's reach, whichever way she faces.</summary>
    private bool InReach() => _senses.Distance - _senses.TargetRadius <= SlashRange;

    /// <summary>Close enough to stop chasing: a step inside her reach, so a small step back by the
    /// player does not take them out of it.</summary>
    private bool CloseEnough() =>
        _senses.Distance - _senses.TargetRadius <= SlashRange - Units.Px(Brain.StopInsideReachM);

    private bool Within(float metres) => _senses.Distance <= Units.Px(metres);

    /// <summary>The player stands more than this many metres higher than she does, feet to feet.</summary>
    private bool PlayerAbove(float metres) => _senses.Rise > Units.Px(metres);

    /// <summary>Within this many metres across, whatever the height.</summary>
    private bool Across(float metres) => Mathf.Abs(_senses.ToTarget.X) <= Units.Px(metres);

    /// <summary>Inside the Fire Tornado's box, as its tick tests it (centred on her).</summary>
    private bool InTornadoBox() =>
        Mathf.Abs(_senses.ToTarget.X) <= TornadoHalfW && Mathf.Abs(_senses.ToTarget.Y) <= TornadoHalfH;

    /// <summary>A press of Attack would swing now: a round in the magazine and its interval run out.</summary>
    private bool CanSwing => Ammo != null && Ammo.CanUse;

    /// <summary>How close across she stops walking: never less than she travels between two decisions
    /// — the held buttons keep moving her until the next one (the v0.15.3 caveat, BOSS PumpKing) —
    /// at whichever speed is more, her walking speed or how fast she moves now (a shove can carry her
    /// faster than she walks).</summary>
    private float AcrossWindow() =>
        Mathf.Max(Units.Px(Brain.AcrossWithinM), Mathf.Max(MoveSpeed, Mathf.Abs(Velocity.X)) * _brain.DecisionSeconds * 0.75f);

    // ── Rules ─────────────────────────────────────────────────────────────────

    private void BuildRules(BossRuleSet rules)
    {
        VirtualPad pad = _brain.Pad;

        // legs, most urgent first
        rules.Add(new BossRule(BossBrain.Move, "stick", () => TornadoSpinning && _senses.HasTarget) { Each = Stick });
        rules.Add(new BossRule(BossBrain.Move, "chase", () => _senses.HasTarget && (!CloseEnough() || !CouldStrike())) { Each = Chase });
        rules.Add(new BossRule(BossBrain.Move, "face", () => _senses.HasTarget) { Each = Face });

        // hands, most urgent first: her ultimate before anything else
        rules.Add(new BossRule(BossBrain.Act, "grenade",
            () => UltCharge >= MaxUltCharge && _senses.HasTarget && Within(N.Ult.RadiusM))
        {
            OnStart = () => pad.Tap(ControlAction.Ult),
            Cooldown = Brain.RuleCooldowns.GrenadeSec,
        });
        rules.Add(new BossRule(BossBrain.Act, "tornado",
            () => TornadoWindowLeft > 0f && !TornadoSpinning && CanSwing && _senses.HasTarget
                  && (InTornadoBox() || TornadoWindowLeft <= Brain.TornadoLastCallSec))
        {
            OnStart = () => pad.Tap(ControlAction.Attack),
            Cooldown = Brain.RuleCooldowns.TornadoSec,
        });
        rules.Add(new BossRule(BossBrain.Act, "blush",
            () => ShiftCooldown.Remaining <= 0f && TornadoWindowLeft <= 0f && !TornadoSpinning
                  && _senses.HasTarget && Within(Brain.BlushWithinM))
        {
            OnStart = () => pad.Tap(ControlAction.Skill1),
            Cooldown = Brain.RuleCooldowns.BlushSec,
        });
        rules.Add(new BossRule(BossBrain.Act, "seeds",
            () => ESkillCooldown.Remaining <= 0f && PomeSeedScene != null && _senses.HasTarget
                  && ((Within(Brain.SeedsWithinM) && !InReach())
                      || (PlayerAbove(Brain.SeedsAboveM) && Across(Brain.SeedsWithinM))))
        {
            OnStart = () => pad.Tap(ControlAction.Skill2),
            Cooldown = Brain.RuleCooldowns.SeedsSec,
        });
        // Within Blush's window a press is the tornado, so the slash waits for the window to shut.
        rules.Add(new BossRule(BossBrain.Act, "slash",
            () => !TornadoSpinning && TornadoWindowLeft <= 0f && CanSwing && _inCone + TellSlackSec >= Brain.TellSec)
        {
            OnStart = () => pad.Tap(ControlAction.Attack),
            Cooldown = Brain.RuleCooldowns.SlashSec,
        });
    }

    // ── Legs ──────────────────────────────────────────────────────────────────

    /// <summary>Out of reach: run at the player. A ledge they stand on, or a step that stops her — a wall,
    /// or a snag that is none (her feet stalled for <c>brain.stallSec</c>) — she jumps for; a platform under
    /// her she drops through when they are below. And in reach but too steep above or below her for the
    /// cone her slash strikes (v0.19.2: at 1.5 × she stood on a one-way rail 0.9 m over the player, who was
    /// in reach and straight below her, and never cut): she jumps up to them or drops down to them.</summary>
    private void Chase()
    {
        VirtualPad pad = _brain.Pad;
        Vector2 to = _senses.ToTarget;
        float window = AcrossWindow();
        bool across = Mathf.Abs(to.X) > window;
        if (across)
        {
            pad.Hold(to.X > 0f ? ControlAction.MoveRight : ControlAction.MoveLeft);
            pad.Facing = 0f;                             // walking sets her facing
            _ran = true;
        }
        else if (Mathf.Abs(to.X) > 1f)
        {
            pad.Facing = Mathf.Sign(to.X);
        }

        if (!_senses.OnFloor) return;
        bool under = Mathf.Abs(to.X) <= Units.Px(Brain.JumpUnderM);
        bool steep = InReach() && !CouldStrike();
        bool ledgeAbove = under && (_senses.Rise > Units.Px(Brain.JumpAboveM) || (steep && _senses.Rise > 0f));
        bool stalled = _stallSec >= Brain.StallSec;
        bool stopped = across && (_senses.OnWall || stalled);
        if (ledgeAbove || stopped)
        {
            pad.Tap(ControlAction.Jump);
            if (stalled) _stallSec = 0f;
        }
        else if (under && (-_senses.Rise > Units.Px(Brain.DropBelowM) || (steep && _senses.Rise < 0f)))
        {
            pad.Hold(ControlAction.MoveDown);
            // Off a solid edge, Down does nothing: a step toward them takes her over it.
            if (steep && !across && Mathf.Abs(to.X) > 1f) pad.Hold(to.X > 0f ? ControlAction.MoveRight : ControlAction.MoveLeft);
        }
    }

    /// <summary>In reach, and where her slash could strike them: stand and face the player — her tell runs
    /// while they stay in her cone.</summary>
    private void Face()
    {
        float dx = _senses.ToTarget.X;
        if (Mathf.Abs(dx) > 1f) _brain.Pad.Facing = Mathf.Sign(dx);
    }

    /// <summary>While her Fire Tornado spins: the box is centred on her and goes where she goes, so she
    /// walks onto the player and stays on them, and jumps when they are above it.</summary>
    private void Stick()
    {
        VirtualPad pad = _brain.Pad;
        Vector2 to = _senses.ToTarget;
        bool across = Mathf.Abs(to.X) > AcrossWindow();
        if (across)
        {
            pad.Hold(to.X > 0f ? ControlAction.MoveRight : ControlAction.MoveLeft);
            pad.Facing = 0f;
        }
        if (_senses.OnFloor && (-to.Y > TornadoHalfH || (across && _senses.OnWall))) pad.Tap(ControlAction.Jump);
    }
}
