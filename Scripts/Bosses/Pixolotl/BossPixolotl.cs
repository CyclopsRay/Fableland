namespace Fableland.Bosses;

using Godot;
using Fableland.Data;

/// <summary>
/// BOSS Pixolotl — the Pixolotl you meet at the Forgotten's 4-1, in the Forgotten City's boss arena, and
/// recruit by beating her (NODES.gdd §4.5, FOES.gdd §8.3c).
///
/// She IS the protagonist's kit — Branquias, RANIBOBER and its garland, Sobrecarga, Camino de Cempasúchil and
/// her float, inherited — on the other side: <see cref="Side"/> is Foe, so her bubbles, her arrival's square
/// and her ultimate's catch turn on the player, the base class takes her camera away and she never reads the
/// keyboard. She is NOT the protagonist: bulk, damage, poise and her ring come from her own file,
/// <c>Bosses/Pixolotl.json</c>, which also turns her signature up one notch — RANIBOBER every 10 s, not 15
/// (the rule every realm boss follows, FOES.gdd §8.2). Her magazine, bubbles, speed and everything else are
/// the hero's.
///
/// BOSS PumpKing holds his perches and BOSS Pomegraknight rushes in; she keeps her distance. She keeps the
/// player inside her bubbles' reach and out of her face, and her garland is the threat: RANIBOBER carries her
/// back along it, and whoever stands where she arrives is hit and held. Her hands are a rule list
/// (<see cref="BuildRules"/>) pressing the kit's own buttons:
///
///   legs   call       — she calls her ultimate, or its bubble is growing: she stands, so it forms where
///                       she called it
///          vault      — backed into a wall with the player on her: she jumps over them, the way she came
///          flee       — the player is in her face: she backs away; a step stops her, she jumps it; a wall
///                       stops her twice, she vaults
///          approach   — the player is out of her reach: across, she closes to a step inside it; above or
///                       below, she gets under them and jumps, or drops through the platform she stands on
///          hold       — in her reach: stand and face them
///          In the air her legs keep the rule that held them when she left the floor: a jump to clear a
///          step, to get away or to vault is not steered back by what she sees from its top.
///   hands  ult        — her ring is full and the player is near: Q, Camino de Cempasúchil
///          rewind     — Shift is ready and the player stands on her garland, where some point of her path
///                       would put her arrival's square round them: she holds Shift until the tape has
///                       carried her there, and lets go. Or they are in her face, on none of it, and her
///                       garland runs off well away from them: she winds back to its point farthest from
///                       them (brain.escapeGainM farther than she stands, at least)
///          overcharge — E is ready, Shift is not, and the player is near: E, Sobrecarga
///          volley     — the player has stood in her reach for her tell, and a whole fan of bubbles is at
///                       hand: Attack, one tap a volley
///
/// Her tell is that wait: a player who steps into her reach is not met by a volley on the same decision.
/// Her bubbles are slow (6 m/s) and rise after 1.5 s, so the fan itself is the rest of it.
/// </summary>
public partial class BossPixolotl : Pixolotl, IBossFighter
{
    public override CombatSide Side => CombatSide.Foe;
    // ── Her numbers: Bosses/Pixolotl.json, basedOn Protagonists/Pixolotl — the kit reads its patched N,
    // her brain reads B. ──
    protected override string NumbersPath => BossTable.Pixolotl.NumbersPath;
    protected override PixolotlNumbers ReadNumbers() => Balance.Load<BossPixolotlNumbers>(NumbersPath);
    private BossPixolotlNumbers B => (BossPixolotlNumbers)N;
    private BossPixolotlBrain Brain => B.Brain;
    /// <summary>Her file's, for code with no BOSS Pixolotl at hand (the checks).</summary>
    private static BossPixolotlNumbers File => Balance.Load<BossPixolotlNumbers>(BossTable.Pixolotl.NumbersPath);

    /// <summary>RANIBOBER's cooldown in her file (`skill1`): her notch. For checks.</summary>
    public static float BossShiftCooldownSeconds => File.Skill1.CooldownSec;
    /// <summary>Her tell (`brain.tellSec`). For checks.</summary>
    public static float TellSeconds => File.Brain.TellSec;
    /// <summary>Nearer than this she backs away (`brain.keepAwayM`). For checks.</summary>
    public static float KeepAwayMetres => File.Brain.KeepAwayM;
    /// <summary>Her reach across (`brain.reachAcrossM`). For checks.</summary>
    public static float ReachAcrossMetres => File.Brain.ReachAcrossM;
    /// <summary>What an escape gains at least (`brain.escapeGainM`). For checks.</summary>
    public static float EscapeGainMetres => File.Brain.EscapeGainM;

    private BossBrain _brain;
    private readonly BossSenses _senses = new();
    // Her tell: seconds since a decision first saw the player in her reach, counted from that decision;
    // below 0 while they are not in it.
    private float _inReach = -1f;

    /// <summary>A decision's dt is summed from frames; two of them can fall a hair short of a tell that is
    /// a whole number of decisions.</summary>
    private const float TellSlackSec = 0.001f;

    // ── Her garland, as her brain reads it ────────────────────────────────────
    /// <summary>Ticks of tape between two points of her path the brain reads: 1/30 s.</summary>
    private const int PathStride = 2;
    private Vector2[] _path;
    private float _tapeBehind;      // tape seconds behind her: Shift needs skill1.minTapeSec of it
    private bool _hereHolds;        // the arrival square round where she stands now holds the player
    private bool _aheadHolds;       // …round some point of her path, from where the tape stands back to its end
    private float _hereGap;         // how far the player is from where she stands now
    private float _bestGapBehind;   // …and from the point of her path behind her farthest from them
    private bool _trap;             // the rewind under way was pressed for a trap (else: to get away)

    /// <summary>Rewinds she pressed to trap the player on her garland, and to get away (checks read them).</summary>
    public int TrapsStarted { get; private set; }
    public int EscapesStarted { get; private set; }

    // ── Legs ──────────────────────────────────────────────────────────────────
    private bool _ran;                  // the last decision held a move across
    private float _stallX, _stallSec;   // where her feet were when it began, and how long since
    private int _pinned;                // fleeing, how many times a wall or a step has stopped her in a row
    private float _vaultLeft, _vaultDir;
    private string _airLegs;            // in the air: the leg rule that held when she left the floor

    // ── The boss mark ─────────────────────────────────────────────────────────

    /// <summary>NOTE(art): placeholder. A run begun in the Forgotten as Pixolotl meets her own mirror at the
    /// capital; until her boss art exists she wears the mark every hero's boss wears (<see cref="BossMark"/>),
    /// over the hover her sprite rides.</summary>
    public override void _Draw()
    {
        base._Draw();
        BossMark.Draw(this, BodyScale, 1f + N.Passive.Float.HoverHeightM);
    }

    // ── IBossFighter ──────────────────────────────────────────────────────────

    public void BeginFight(BossDef def, int foeLevel, BossArena arena)
    {
        BossSetup.ApplyRow(this, def, foeLevel);
        // Her row's multiplier on the kit's cooldowns (×1 today: her notch is in her file), as a scale on top
        // of the file, never written back into a number.
        SetCooldownScale(BossSetup.Source, def.CooldownScale);
        _path ??= new Vector2[Mathf.CeilToInt(N.Passive.Tape.LengthSec * RewindTimeline.TicksPerSecond / PathStride) + 2];

        // The arena's perches placed her (BossMission opens her on the farthest); she never goes back to one,
        // so the arena is not kept.
        _brain = BossBrain.Attach(this, def, foeLevel, arena);   // its dial: the story, the node, the day (FOES.gdd §8.4b)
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

    /// <summary>Seconds since she first saw the player in her reach, toward her tell; below 0 while they are
    /// not in it — for tests.</summary>
    public float TellProgress => _inReach;

    /// <summary>Whether the player stands on her garland now, as her brain last read it — for tests.</summary>
    public bool PlayerOnGarland => _aheadHolds;

    // ── Senses ────────────────────────────────────────────────────────────────

    private void Sense(float dt)
    {
        _senses.Sample(this, dt);
        _inReach = _senses.HasTarget && InReach() ? (_inReach < 0f ? 0f : _inReach + dt) : -1f;
        // A snag: she walked last decision and her feet have hardly moved across since.
        if (_ran && Mathf.Abs(_senses.Feet.X - _stallX) < Units.Px(Brain.StallMoveM)) _stallSec += dt;
        else
        {
            _stallX = _senses.Feet.X;
            _stallSec = 0f;
            if (_ran) _pinned = 0;
        }
        _ran = false;
        if (_vaultLeft > 0f) _vaultLeft -= dt;
        // Left the floor: the rule that held her legs keeps them until she is down again. A vault is begun by
        // "flee", which still holds when she leaves the floor, so a vault under way names her legs in the air: it
        // keeps them until she lands (FOES.gdd §8, "for 0.8 s and on until she lands"; before v0.22.14 "flee" took
        // them back in mid-air when the 0.8 s ran out).
        if (_senses.OnFloor) _airLegs = null;
        else _airLegs ??= _vaultLeft > 0f ? "vault" : _brain.Rules.Holding(BossBrain.Move)?.Name ?? "";
        ReadGarland();
    }

    /// <summary>Where the player stands against her path: her arrival square (the kit's
    /// <c>skill1.arrive</c>, centred where the tape stops her) tested round each point of it.</summary>
    private void ReadGarland()
    {
        _hereHolds = _aheadHolds = false;
        _hereGap = _bestGapBehind = 0f;
        RewindTimeline tape = RewindTimeline.Current;
        _tapeBehind = tape?.Behind(this) ?? 0f;
        if (tape == null || !_senses.HasTarget || _path == null) return;
        _hereHolds = SquareHolds(GlobalPosition);
        _hereGap = GlobalPosition.DistanceTo(_senses.TargetPosition);
        int points = tape.CopyPath(this, _path, PathStride);
        for (int i = 0; i < points; i++)
        {
            _aheadHolds |= SquareHolds(_path[i]);
            if (i > 0) _bestGapBehind = Mathf.Max(_bestGapBehind, _path[i].DistanceTo(_senses.TargetPosition));
        }
    }

    /// <summary>The square round <paramref name="at"/> holds the player, as her arrival tests it (their
    /// circle inside its half-side), less <c>brain.trapInsideM</c>: they move while she winds.</summary>
    private bool SquareHolds(Vector2 at)
    {
        float reach = Units.Px(N.Skill1.Arrive.HalfSideM - Brain.TrapInsideM) + _senses.TargetRadius;
        Vector2 d = _senses.TargetPosition - at;
        return Mathf.Abs(d.X) <= reach && Mathf.Abs(d.Y) <= reach;
    }

    /// <summary>Inside her reach: a box round her, feet to feet — this far across, above and below.</summary>
    private bool InReach() =>
        Mathf.Abs(_senses.ToTarget.X) <= Units.Px(Brain.ReachAcrossM)
        && _senses.Rise <= Units.Px(Brain.ReachAboveM) && -_senses.Rise <= Units.Px(Brain.ReachBelowM);

    /// <summary>A leg rule's test: on the floor, what she sees (<paramref name="sees"/>); in the air, whether
    /// <paramref name="rule"/> held her legs when she left it. From the top of a jump the player is below her
    /// and out of her reach, and a rule that read it would turn her back over them in mid-air.</summary>
    private bool Legs(string rule, bool sees) => _airLegs == null ? sees : _airLegs == rule;

    /// <summary>In her face: nearer than <c>brain.keepAwayM</c> to the edge of their circle.</summary>
    private bool TooClose() => _senses.Distance - _senses.TargetRadius < Units.Px(Brain.KeepAwayM);

    private bool Within(float metres) => _senses.Distance <= Units.Px(metres);

    /// <summary>Her ultimate's bubble is still growing.</summary>
    private bool UltGrowing => LastTimeBubble is { Stage: PixolotlTimeBubble.Phase.Casting };

    /// <summary>Her hands press Q on this decision (the ult rule's test). Her legs decide first: they read it
    /// too and stand already, so a walk held into the press does not carry her out of the circle it marks.</summary>
    private bool UltReady() =>
        UltCharge >= MaxUltCharge && !ControlsLocked && _senses.HasTarget && Within(Brain.UltWithinM);

    /// <summary>A press of Attack would fire a whole fan now: a volley in the magazine, its interval run out,
    /// and a bubble at hand for every angle. Her pool holds three volleys and a bubble lives 10 s, so in the
    /// open she fires three and waits — or winds them back, which hands them back to her pool.</summary>
    private bool CanVolley => (SkillsIdle || Overcharged) && Ammo != null && Ammo.CanUse && BubblesAtHand >= N.Ba.AnglesDeg.Length;

    /// <summary>How close across she stops walking: never less than she travels between two decisions — the
    /// held buttons keep moving her until the next one (the v0.15.3 caveat, BOSS PumpKing).</summary>
    private float AcrossWindow() =>
        Mathf.Max(Units.Px(Brain.AcrossWithinM), Mathf.Max(MoveSpeed, Mathf.Abs(Velocity.X)) * _brain.DecisionSeconds * 0.75f);

    // ── Rules ─────────────────────────────────────────────────────────────────

    private void BuildRules(BossRuleSet rules)
    {
        VirtualPad pad = _brain.Pad;

        // legs, most urgent first
        rules.Add(new BossRule(BossBrain.Move, "call", () => UltGrowing || UltReady()) { Each = Face });
        rules.Add(new BossRule(BossBrain.Move, "vault", () => _vaultLeft > 0f || _airLegs == "vault") { Each = Vault });
        rules.Add(new BossRule(BossBrain.Move, "flee", () => Legs("flee", _senses.HasTarget && TooClose())) { Each = Flee });
        rules.Add(new BossRule(BossBrain.Move, "approach", () => Legs("approach", _senses.HasTarget && !InReach())) { Each = Approach });
        rules.Add(new BossRule(BossBrain.Move, "hold", () => Legs("hold", _senses.HasTarget)) { Each = Face });

        // hands, most urgent first: her ultimate before anything else. Below them the brain's own "rest" (FOES.gdd
        // §8.4b): the dial holds her attacks back (Sobrecarga is upkeep and never waits; her legs never do).
        rules.Add(new BossRule(BossBrain.Act, "ult", UltReady)
        {
            OnStart = () => pad.Tap(ControlAction.Ult),
            Cooldown = Brain.RuleCooldowns.UltSec,
            Busy = () => UltGrowing,
        });
        rules.Add(new BossRule(BossBrain.Act, "rewind", RewindWanted)
        {
            OnStart = StartRewind,
            Each = () => pad.Hold(ControlAction.Skill1),
            Cooldown = Brain.RuleCooldowns.RewindSec,
        });
        rules.Add(new BossRule(BossBrain.Act, "overcharge",
            () => SkillsIdle && ESkillCooldown.Remaining <= 0f && ShiftCooldown.Remaining > 0f
                  && _senses.HasTarget && Within(Brain.OverchargeWithinM))
        {
            OnStart = () => pad.Tap(ControlAction.Skill2),
            Cooldown = Brain.RuleCooldowns.OverchargeSec,
            Kind = BossRuleKind.Upkeep,       // her clock quickens: it hits nobody (FOES.gdd §8.4b)
        });
        rules.Add(new BossRule(BossBrain.Act, "volley",
            () => CanVolley && _inReach + TellSlackSec >= Brain.TellSec)
        {
            OnStart = () => pad.Tap(ControlAction.Attack),
            Cooldown = Brain.RuleCooldowns.VolleySec,
        });
    }

    /// <summary>Shift is held for as long as this holds — re-pressed every decision, as a key is held. While
    /// her Shift has her: through the catch always (letting go there cancels it, at no cost and to no end);
    /// for a trap, until the square round her holds the player — or no point left on her path would; for an
    /// escape, while some point left on it is farther from them than she is (the kit stops at the tape's
    /// end). Before it: Shift ready, tape behind her, and the player on her garland — or in her face, on none
    /// of it, with a point of it <c>brain.escapeGainM</c> farther from them than she stands.</summary>
    private bool RewindWanted()
    {
        if (ShiftHeld) return !Rewinding || (_trap ? !_hereHolds && _aheadHolds : _bestGapBehind > _hereGap);
        if (!SkillsIdle || ShiftCooldown.Remaining > 0f || !_senses.HasTarget || _tapeBehind < N.Skill1.MinTapeSec) return false;
        return _aheadHolds
               || (Within(Brain.EscapeWithinM) && _bestGapBehind >= _hereGap + Units.Px(Brain.EscapeGainM));
    }

    private void StartRewind()
    {
        _trap = _aheadHolds;
        if (_trap) TrapsStarted++;
        else EscapesStarted++;
    }

    // ── Legs ──────────────────────────────────────────────────────────────────

    private void Walk(float direction)
    {
        VirtualPad pad = _brain.Pad;
        pad.Hold(direction > 0f ? ControlAction.MoveRight : ControlAction.MoveLeft);
        pad.Facing = 0f;                             // walking sets her facing
        _ran = true;
    }

    /// <summary>Stand and face the player.</summary>
    private void Face()
    {
        if (!_senses.HasTarget) return;
        float dx = _senses.ToTarget.X;
        if (Mathf.Abs(dx) > 1f) _brain.Pad.Facing = Mathf.Sign(dx);
    }

    /// <summary>Out of her reach. Only distance keeps them out: she closes to a step inside it. Height does:
    /// she gets under them, and jumps for a ledge they stand on or drops through the platform she stands on
    /// (off a solid edge, Down does nothing: a step toward them takes her over it). A step that stops her she
    /// jumps.</summary>
    private void Approach()
    {
        VirtualPad pad = _brain.Pad;
        Vector2 to = _senses.ToTarget;
        bool high = _senses.Rise > Units.Px(Brain.ReachAboveM);
        bool low = -_senses.Rise > Units.Px(Brain.ReachBelowM);
        float stop = high || low
            ? AcrossWindow()
            : Mathf.Max(AcrossWindow(), Units.Px(Brain.ReachAcrossM - Brain.StopInsideReachM));
        bool across = Mathf.Abs(to.X) > stop;
        if (across) Walk(Mathf.Sign(to.X));
        else Face();

        if (!_senses.OnFloor) return;
        bool under = Mathf.Abs(to.X) <= Units.Px(Brain.JumpUnderM);
        bool stalled = _stallSec >= Brain.StallSec;
        if ((under && high) || (across && (_senses.OnWall || stalled)))
        {
            pad.Tap(ControlAction.Jump);
            if (stalled) _stallSec = 0f;
        }
        else if (under && low)
        {
            pad.Hold(ControlAction.MoveDown);
            if (!across && Mathf.Abs(to.X) > 1f) pad.Hold(to.X > 0f ? ControlAction.MoveRight : ControlAction.MoveLeft);
        }
    }

    /// <summary>In her face: back away from them. The first time a wall or a step stops her she jumps — her
    /// legs keep backing away through the jump, so a step she clears; the second, she is cornered and vaults
    /// over them.</summary>
    private void Flee()
    {
        float dx = _senses.ToTarget.X;
        float away = Mathf.Abs(dx) > 1f ? -Mathf.Sign(dx) : (Facing != 0 ? -Mathf.Sign(Facing) : 1f);
        bool stopped = _senses.OnFloor && (_senses.OnWall || _stallSec >= Brain.StallSec);
        if (stopped) _stallSec = 0f;
        if (stopped && _pinned >= 1)
        {
            // Cornered: over them, and not a step her way first (both ways held would cancel).
            _pinned = 0;
            _vaultLeft = Brain.VaultSec;
            _vaultDir = -away;
            Vault();
            return;
        }
        Walk(away);
        if (!stopped) return;
        _pinned++;
        _brain.Pad.Tap(ControlAction.Jump);
    }

    /// <summary>Over the player, the way she came: their way held for <c>brain.vaultSec</c> and on until she
    /// lands, a jump from the floor. Her float carries her: a fall at 0.45 of gravity.</summary>
    private void Vault()
    {
        Walk(_vaultDir);
        if (_senses.OnFloor) _brain.Pad.Tap(ControlAction.Jump);
    }
}
