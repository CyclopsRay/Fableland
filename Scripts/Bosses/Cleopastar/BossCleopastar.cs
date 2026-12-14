namespace Fableland.Bosses;

using Godot;
using Fableland.Data;
using Fableland.Realms;

/// <summary>
/// BOSS Cleopastar — the Cleopastar you meet at Starland's 4-1, in the Starfield's boss arena, and recruit by
/// beating her (NODES.gdd §4.5, FOES.gdd §8.3d).
///
/// She IS the protagonist's kit — her Glows and stars, Nut's Decree, the Eye of Ra and the Duat Gate, inherited —
/// on the other side: <see cref="Side"/> is Foe, so her stars, her sun, her white holes and her lasers turn on the
/// player, the base class takes her camera away and she never reads the keyboard. She is NOT the protagonist:
/// bulk, damage, poise and her ring come from her own file, <c>Bosses/Cleopastar.json</c>, which also turns her
/// signature up one notch — the Eye of Ra every 8 s, not 12 (the rule every realm boss follows, FOES.gdd §8.2).
/// Her Glows, stars, speed and everything else are the hero's.
///
/// BOSS PumpKing holds his perches, BOSS Pomegraknight rushes in and BOSS Pixolotl keeps the player in her
/// bubbles' reach; she snipes. She keeps the player at range, lays her stars on them and sends the ones at rest
/// back at them with Nut's Decree; a star at rest near them she makes a sun, which draws them in, and she flares it
/// when they are in its grip or shoots it at them once it has grown. Her hands are a rule list
/// (<see cref="BuildRules"/>) pressing the kit's own buttons:
///
///   legs   ride       — riding her Duat: she floats (she sees the battlefield through its windows, as the hero does)
///          dive       — her hole has just opened: she walks into it
///          vault      — backed into a wall with the player on her: she jumps over them, the way she came
///          flee       — the player is in her face: she backs away; a step stops her, she jumps it; a wall
///                       stops her twice, she vaults
///          approach   — the player is out of her reach: across, she closes to a step inside it; above or
///                       below, she gets under them and jumps, or drops through the platform she stands on
///          hold       — in her reach: stand and face them
///          In the air her legs keep the rule that held them when she left the floor.
///   hands  ult        — her ring is full: Q, the Duat Gate, aimed across at the player; she dives into it
///          laser      — riding her Duat: Attack, a laser through her way-out point at the player
///          flare      — her sun shines and the player is in its grip (its foe range): E again, the flare
///          sun        — E is ready and a star of hers rests near the player: E on it, the Eye of Ra
///          decree     — Shift is ready, and a star of hers rests, or her sun has grown or is running out:
///                       Shift, Nut's Decree, at the player
///          star       — the player has stood in her reach for her tell: Attack, held until the star has
///                       flown their distance (aimed where they will be), then let go: it hovers there
///
/// Her tell is that wait: a player who steps into her reach is not met by a star on the same decision. Her stars
/// are slow (12 m/s) and the Decree is the danger: every star she has left lying about comes back at once.
/// </summary>
public partial class BossCleopastar : Cleopastar, IBossFighter
{
    public override CombatSide Side => CombatSide.Foe;
    // ── Her numbers: Bosses/Cleopastar.json, basedOn Protagonists/Cleopastar — the kit reads its patched N,
    // her brain reads B. ──
    protected override string NumbersPath => BossTable.Cleopastar.NumbersPath;
    protected override CleopastarNumbers ReadNumbers() => Balance.Load<BossCleopastarNumbers>(NumbersPath);
    private BossCleopastarNumbers B => (BossCleopastarNumbers)N;
    private BossCleopastarBrain Brain => B.Brain;
    /// <summary>Her file's, for code with no BOSS Cleopastar at hand (the checks).</summary>
    private static BossCleopastarNumbers File => Balance.Load<BossCleopastarNumbers>(BossTable.Cleopastar.NumbersPath);

    /// <summary>The Eye of Ra's cooldown in her file (`skill2`): her notch. For checks.</summary>
    public static float BossSunCooldownSeconds => File.Skill2.CooldownSec;
    /// <summary>Her tell (`brain.tellSec`). For checks.</summary>
    public static float TellSeconds => File.Brain.TellSec;
    /// <summary>Nearer than this she backs away (`brain.keepAwayM`). For checks.</summary>
    public static float KeepAwayMetres => File.Brain.KeepAwayM;
    /// <summary>Her reach across (`brain.reachAcrossM`). For checks.</summary>
    public static float ReachAcrossMetres => File.Brain.ReachAcrossM;

    private BossBrain _brain;
    private readonly BossSenses _senses = new();
    // Her tell: seconds since a decision first saw the player in her reach, counted from that decision;
    // below 0 while they are not in it.
    private float _inReach = -1f;

    /// <summary>A decision's dt is summed from frames; two of them can fall a hair short of a tell that is
    /// a whole number of decisions.</summary>
    private const float TellSlackSec = 0.001f;

    // ── Her shots, as her brain reads them ────────────────────────────────────
    private Vector2 _shotFrom;      // where the star in her hand left from…
    private float _shotReach;       // …and how far it is to fly before she lets go
    private float _diveLeft;        // seconds left to walk into the hole she has just opened
    private bool _duatSees;         // riding her Duat, she sees the player on the battlefield…
    private Vector2 _duatTarget;    // …here
    private Vector2 _wayOut;        // …and where she would come out

    /// <summary>What her hands have done (checks read them).</summary>
    public int StarsThrown { get; private set; }
    public int DecreesCast { get; private set; }
    public int SunsMade { get; private set; }
    public int FlaresCast { get; private set; }
    public int GatesOpened { get; private set; }
    public int LasersPressed { get; private set; }

    // ── Legs ──────────────────────────────────────────────────────────────────
    private bool _ran;                  // the last decision held a move across
    private float _stallX, _stallSec;   // where her feet were when it began, and how long since
    private int _pinned;                // fleeing, how many times a wall or a step has stopped her in a row
    private float _vaultLeft, _vaultDir;
    private string _airLegs;            // in the air: the leg rule that held when she left the floor

    // ── The boss mark ─────────────────────────────────────────────────────────

    /// <summary>NOTE(art): placeholder. A run begun in Starland as Cleopastar meets her own mirror at the
    /// capital; until her boss art exists she wears the mark every hero's boss wears (<see cref="BossMark"/>).</summary>
    public override void _Draw()
    {
        base._Draw();
        BossMark.Draw(this, BodyScale);
    }

    // ── IBossFighter ──────────────────────────────────────────────────────────

    public void BeginFight(BossDef def, int foeLevel, BossArena arena)
    {
        BossSetup.ApplyRow(this, def, foeLevel);
        // Her row's multiplier on the kit's cooldowns (×1 today: her notch is in her file), as a scale on top
        // of the file, never written back into a number.
        SetCooldownScale(BossSetup.Source, def.CooldownScale);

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
        if (_diveLeft > 0f) _diveLeft -= dt;
        // Left the floor: the rule that held her legs keeps them until she is down again. Her Duat has no
        // floor and its own rule. A vault is begun by "flee", which still holds when she leaves the floor, so a
        // vault under way names her legs in the air: it keeps them until she lands (FOES.gdd §8, "for 0.8 s and on
        // until she lands"; before v0.22.14 "flee" took them back in mid-air when the 0.8 s ran out).
        if (_senses.OnFloor || Duat != null) _airLegs = null;
        else _airLegs ??= _vaultLeft > 0f ? "vault" : _brain.Rules.Holding(BossBrain.Move)?.Name ?? "";
        SeeFromDuat();
    }

    /// <summary>Riding her Duat she is in another realm than the player, and her senses (BossSenses) see no
    /// one there. She sees the battlefield as the hero does, through its windows: where the player stands on it,
    /// and where her own way out lies.</summary>
    private void SeeFromDuat()
    {
        _duatSees = false;
        RealmInstance duat = Duat;
        if (duat == null || !IsInsideTree()) return;
        if (GetTree().GetFirstNodeInGroup(CombatTargets.PlayerGroup) is not CharacterController player
            || !IsInstanceValid(player) || player.IsDefeated || Realm.Of(player) != null) return;
        _duatSees = true;
        _duatTarget = player.GlobalPosition;
        _wayOut = duat.ToMain(GlobalPosition);
    }

    /// <summary>Inside her reach: a box round her, feet to feet — this far across, above and below.</summary>
    private bool InReach() =>
        Mathf.Abs(_senses.ToTarget.X) <= Units.Px(Brain.ReachAcrossM)
        && _senses.Rise <= Units.Px(Brain.ReachAboveM) && -_senses.Rise <= Units.Px(Brain.ReachBelowM);

    /// <summary>A leg rule's test: on the floor, what she sees (<paramref name="sees"/>); in the air, whether
    /// <paramref name="rule"/> held her legs when she left it.</summary>
    private bool Legs(string rule, bool sees) => _airLegs == null ? sees : _airLegs == rule;

    /// <summary>In her face: nearer than <c>brain.keepAwayM</c> to the edge of their circle.</summary>
    private bool TooClose() => _senses.Distance - _senses.TargetRadius < Units.Px(Brain.KeepAwayM);

    /// <summary>On the battlefield, the player in her senses: her outside buttons may be pressed.</summary>
    private bool Outside => Duat == null && _senses.HasTarget && !ControlsLocked;

    /// <summary>How close across she stops walking: never less than she travels between two decisions — the
    /// held buttons keep moving her until the next one (the v0.15.3 caveat, BOSS PumpKing).</summary>
    private float AcrossWindow() =>
        Mathf.Max(Units.Px(Brain.AcrossWithinM), Mathf.Max(MoveSpeed, Mathf.Abs(Velocity.X)) * _brain.DecisionSeconds * 0.75f);

    /// <summary>Her stars that rest (hovering, falling or held by her sun): what Nut's Decree sends.</summary>
    private int StarsAtRest()
    {
        int count = 0;
        foreach (CleoStar star in Stars)
            if (IsInstanceValid(star) && !star.IsInFlight && !star.IsGliding && !star.Absorbed) count++;
        return count;
    }

    /// <summary>Her star at rest nearest the player, within <c>brain.sunStarWithinM</c> of them, or null.</summary>
    private CleoStar SunStar()
    {
        CleoStar best = null;
        float bestDistance = Units.Px(Brain.SunStarWithinM);
        foreach (CleoStar star in Stars)
        {
            if (!IsInstanceValid(star) || star.IsInFlight || star.IsGliding || star.Absorbed || star.Caught) continue;
            float distance = star.GlobalPosition.DistanceTo(_senses.TargetPosition);
            if (distance > bestDistance) continue;
            best = star;
            bestDistance = distance;
        }
        return best;
    }

    /// <summary>Her sun has the player in its grip (their circle inside its foe range) and may be flared: the kit
    /// refuses a flare in its first <c>shots.sun.recastAfterSec</c>.</summary>
    private bool SunHolds() =>
        Sun is { Shining: true } sun && sun.Age >= sun.Numbers.RecastAfterSec
        && sun.GlobalPosition.DistanceTo(_senses.TargetPosition) - _senses.TargetRadius <= sun.FoeRange;

    /// <summary>Her sun is ready to be shot: grown to <c>brain.decreeSunLevel</c>, or running out.</summary>
    private bool SunRipe() =>
        Sun is { Shining: true, Gliding: false } sun
        && (sun.Level >= Brain.DecreeSunLevel || sun.Numbers.LifeSec - sun.Age <= Brain.DecreeSunLeftSec);

    // ── Rules ─────────────────────────────────────────────────────────────────

    private void BuildRules(BossRuleSet rules)
    {
        VirtualPad pad = _brain.Pad;

        // legs, most urgent first
        rules.Add(new BossRule(BossBrain.Move, "ride", () => Duat != null) { Each = Face });
        rules.Add(new BossRule(BossBrain.Move, "dive", () => _diveLeft > 0f && Blackhole != null && Duat == null) { Each = Dive });
        rules.Add(new BossRule(BossBrain.Move, "vault", () => _vaultLeft > 0f || _airLegs == "vault") { Each = Vault });
        rules.Add(new BossRule(BossBrain.Move, "flee", () => Legs("flee", _senses.HasTarget && TooClose())) { Each = Flee });
        rules.Add(new BossRule(BossBrain.Move, "approach", () => Legs("approach", _senses.HasTarget && !InReach())) { Each = Approach });
        rules.Add(new BossRule(BossBrain.Move, "hold", () => Legs("hold", _senses.HasTarget)) { Each = Face });

        // hands, most urgent first: her ultimate before anything else. Below them the brain's own "rest" (FOES.gdd
        // §8.4b): the dial holds her attacks back (the flare and the laser follow an attack and never wait).
        rules.Add(new BossRule(BossBrain.Act, "ult", () => Outside && UltReady && Realm.Of(this) == null)
        {
            OnStart = OpenGate,
            Cooldown = Brain.RuleCooldowns.UltSec,
            Busy = () => Duat != null || _diveLeft > 0f,
        });
        rules.Add(new BossRule(BossBrain.Act, "laser", () => Duat != null && _duatSees)
        {
            OnStart = AimLaser,
            Cooldown = Brain.RuleCooldowns.LaserSec,
            Kind = BossRuleKind.FollowUp,     // from inside her Duat: the gate chose the moment (FOES.gdd §8.4b)
        });
        rules.Add(new BossRule(BossBrain.Act, "flare", () => Outside && SunHolds())
        {
            OnStart = () => { pad.Tap(ControlAction.Skill2); FlaresCast++; },
            Cooldown = Brain.RuleCooldowns.FlareSec,
            Kind = BossRuleKind.FollowUp,     // the sun's second half
        });
        rules.Add(new BossRule(BossBrain.Act, "sun",
            () => Outside && Sun == null && ESkillCooldown.Remaining <= 0f && SunStar() != null)
        {
            OnStart = MakeSun,
            Cooldown = Brain.RuleCooldowns.SunSec,
            Busy = () => Sun != null,          // a sun that holds the player is the attack while it shines (FOES.gdd §8.4b)
        });
        rules.Add(new BossRule(BossBrain.Act, "decree",
            () => Outside && ShiftCooldown.Remaining <= 0f
                  && (Sun != null ? SunRipe() : StarsAtRest() >= Brain.DecreeMinStars))
        {
            OnStart = Decree,
            Cooldown = Brain.RuleCooldowns.DecreeSec,
        });
        rules.Add(new BossRule(BossBrain.Act, "star",
            () => Outside && CanThrow && _inReach + TellSlackSec >= Brain.TellSec)
        {
            OnStart = ThrowStar,
            Each = () => pad.Hold(ControlAction.Attack),
            // Held through the flight (it keeps the hand from anything else), let go once the star has flown
            // the player's distance, or is gone.
            Commit = N.Ba.MaxDistanceM / N.Ba.SpeedMps + 0.5f,
            Done = () => StarInFlight is not { } star
                         || star.GlobalPosition.DistanceTo(_shotFrom) + Units.Px(Brain.ReleaseSlackM) >= _shotReach,
            Cooldown = Brain.RuleCooldowns.StarSec,
        });
    }

    /// <summary>A star at where the player will be when it gets there (no more than <c>brain.leadMaxSec</c>
    /// ahead), to be let go at their distance: the kit flies it while Attack is held.</summary>
    private void ThrowStar()
    {
        _shotFrom = FirePoint != null ? FirePoint.GlobalPosition : GlobalPosition;
        float flight = Mathf.Min(_senses.Distance / Units.Px(N.Ba.SpeedMps), Brain.LeadMaxSec);
        Vector2 at = _senses.TargetPosition + _senses.TargetVelocity * flight;
        _shotReach = Mathf.Clamp(_shotFrom.DistanceTo(at), Units.Px(N.Ba.MinDistanceM), Units.Px(N.Ba.MaxDistanceM));
        _brain.Pad.Aim = at;
        StarsThrown++;
    }

    /// <summary>Nut's Decree at where the player will be in <c>brain.decreeLeadSec</c>: every star at rest
    /// glides through it, and a ripe sun is shot at it.</summary>
    private void Decree()
    {
        _brain.Pad.Aim = _senses.TargetPosition + _senses.TargetVelocity * Brain.DecreeLeadSec;
        _brain.Pad.Tap(ControlAction.Skill1);
        DecreesCast++;
    }

    /// <summary>The Eye of Ra on the star nearest the player: the kit takes the star nearest her aim.</summary>
    private void MakeSun()
    {
        if (SunStar() is not { } star) return;
        _brain.Pad.Aim = star.GlobalPosition;
        _brain.Pad.Tap(ControlAction.Skill2);
        SunsMade++;
    }

    /// <summary>The Duat Gate, aimed across at the player: her hole is born beside her and drifts their way,
    /// and she walks into it.</summary>
    private void OpenGate()
    {
        float across = Mathf.Abs(_senses.ToTarget.X) > 1f ? Mathf.Sign(_senses.ToTarget.X) : (Facing != 0 ? Mathf.Sign(Facing) : 1f);
        _brain.Pad.Aim = GlobalPosition + new Vector2(across * Units.Px(10f), 0f);
        _brain.Pad.Tap(ControlAction.Ult);
        _diveLeft = Brain.DiveSec;
        GatesOpened++;
    }

    /// <summary>Riding her Duat: a laser through her way-out point at the player. Angles survive the projection,
    /// so the line she aims inside is the line it burns along outside.</summary>
    private void AimLaser()
    {
        Vector2 to = _duatTarget - _wayOut;
        Vector2 direction = to.LengthSquared() > 1f ? to.Normalized() : Vector2.Right;
        _brain.Pad.Aim = GlobalPosition + direction * Units.Px(10f);
        _brain.Pad.Tap(ControlAction.Attack);
        LasersPressed++;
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

    /// <summary>Into the hole she has just opened: it is born half a metre clear of her and drifts away at
    /// 1.5 m/s; she walks at four times that.</summary>
    private void Dive()
    {
        if (Blackhole is not { } hole) return;
        float dx = hole.GlobalPosition.X - GlobalPosition.X;
        if (Mathf.Abs(dx) > 1f) Walk(Mathf.Sign(dx));
    }

    /// <summary>Out of her reach. Only distance keeps them out: she closes to a step inside it. Height does:
    /// she gets under them, and jumps for a ledge they stand on or drops through the platform she stands on.
    /// A step that stops her she jumps.</summary>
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
    /// lands, a jump from the floor.</summary>
    private void Vault()
    {
        Walk(_vaultDir);
        if (_senses.OnFloor) _brain.Pad.Tap(ControlAction.Jump);
    }
}
