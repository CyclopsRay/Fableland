using System.Collections.Generic;
using Godot;
using Fableland.Data;
using Fableland.Map;

namespace Fableland.Bosses;

/// <summary>
/// Māra Pāpīyas (天魔波旬), Avīci's dark leader (Docs/Mara.gdd): his emanation on the floor,
/// while the colossus behind the arena holds the Wheel of Becoming (the fight's signature,
/// <see cref="WheelOfBecomingField"/>). One HP bar: the emanation's. Numbers are the design's
/// first pass (§12), in his file (<c>Bosses/Mara.json</c>, v0.16), before his row's damage share
/// and the core's foe level.
///
/// His own moves (§6):
/// • <b>Claw Rake</b> (BA): a 0.35 s tell, then two swipes 0.15 s apart in a 4 m cone, 16 each
///   — three in the asuras' realm.
/// • <b>Noose of Craving</b> (S1, 9 s): a 0.4 s tell, then a noose thrown 12 m low along the
///   floor; jump it, or be yanked to his claws (0.4 s) and bitten — 25 and a 0.5 s stun.
/// • <b>Hand of the Wheel</b> (S2, 12 s): the colossus slams a 6 m stretch of floor where you
///   stand after a 1 s shadow — 40 and a knock-up. Never in the human or the gods' realm.
/// • <b>Crown of Five Skulls</b>: the seals, shown on his body (<see cref="MaraFigure"/>).
///
/// What each realm does to him while it is in force (§5) — the wheel tells him which:
/// • Gods — <b>Iron Throne</b>: he leaps onto the throne and holds it (the wheel guards him);
///   Heavy Halo every 2.5 s, one Wilting Garland a rest.
/// • Asuras — <b>Wrath</b>: arrives as Wrath Fire; the wheel quickens him; three swipes a rake.
/// • Hungry ghosts — <b>Devour</b>: arrives as Gorge — every fighter within 14 m pulled in for
///   2 s, then a bite; the wheel heals him for what he lands and lets his front swallow shots.
/// • Hell — <b>Doubt</b>: arrives as Chain Hooks, one real; every attack then shows a false tell
///   mirrored beside the true one — the true one is where his third eye looks.
/// • Animals — <b>Delusion</b>: arrives as a Blind Charge with two mirror images, which then
///   stay beside him and copy his attacks 0.3 s late at 40%.
/// • Humans — the Interval: his powers lapse; no Hand of the Wheel.
/// The Last Turn passes each unsealed realm's arrival strike; Liberation opens his claws.
///
/// Brain (§6): the realm decides first — in the gods' realm he holds the throne. Otherwise:
/// the Noose at 6–12 m when it is ready; Claw Rake within 4 m; the Hand on a player who has
/// stood still, or 3 m or more up, for 1.5 s; walk toward you. A heavy walk, no jump.
/// </summary>
public partial class Mara : Zone6BossFighter, IWheelFighter
{
    // His numbers (Bosses/Mara.json, T60 v0.16), read through this instance.
    private MaraNumbers _numbers;
    private MaraNumbers N => _numbers ??= Balance.Load<MaraNumbers>(NumbersPath);

    // For checks and his shots with no Māra at hand: his file's numbers by their old names.
    private static MaraNumbers File => Balance.Load<MaraNumbers>(BossTable.Mara.NumbersPath);
    public static float ClawDamage => File.Ba.Damage;
    public static float ClawGap => File.Ba.GapSec;
    public static float ClawTell => File.Ba.TellSec;
    public static int ClawSwipes => File.Ba.Swipes;
    public static int WrathClawSwipes => File.Ba.WrathSwipes;
    public static float NooseCooldown => File.Skill1.CooldownSec;
    public static float NooseDamage => File.Skill1.Damage;
    public static float NooseYankSeconds => File.Skill1.YankSec;
    public static float HandTell => File.Skill2.TellSec;
    public static float HandDamage => File.Skill2.Damage;
    public static float ThroneLeapSeconds => File.Realms.Gods.LeapSec;
    public static float GorgeSeconds => File.Realms.HungryGhosts.ArrivalSec;
    /// <summary>Doubt: a false tell or hook fades this long before its strike.</summary>
    public static float FalseFade => File.Realms.Hell.FalseFadeSec;
    public static float ChargeSpeedMps => File.Realms.Animals.Charge.SpeedMps;
    public static int ImageCount => File.Realms.Animals.Images.Count;
    public static float ImageReform => File.Realms.Animals.Images.ReformSec;
    private const string NooseSource = "mara_noose";
    private const string GorgeSource = "mara_gorge";
    private const string ChargeSource = "mara_charge";
    /// <summary>His third eye, from his origin: where the gaze of Doubt starts.</summary>
    private static readonly Vector2 Brow = new(0f, -Units.Px(2.40625f));

    private enum TellKind { None, Claw, Noose }

    protected override BossDef Row => BossTable.Mara;

    /// <summary>His look and his wheel are one style (Mara.gdd §13 cues: owner z6_mara).</summary>
    public override string FeedbackId => WheelTable.CueOwner;

    private MaraFigure _figure;
    private readonly DetRandom _rng = new("z6_mara:doubt");
    private readonly HashSet<string> _sealed = new();
    // No realm holds until the wheel says which does (it says so as the fight begins): a body
    // fielded without the wheel fights with his own hands only.
    private WheelRealm _realm = WheelRealm.Humans;
    private bool _spinning, _freed;

    // An attack in its tell.
    private TellKind _tell;
    private float _tellLeft, _tellFacing = 1f;
    private bool _tellDoubled, _tellMirrored;
    // Claw Rake.
    private readonly List<float> _swipes = new();
    private int _swipeStage, _lastSwipes;
    private float _swipeFacing = 1f;
    // Noose.
    private float _nooseCd;
    private CharacterController _yanked;
    private float _yankLeft;
    // Hand of the Wheel.
    private float _handCd, _handOffLeft;
    private readonly List<MaraStrike> _hands = new();
    private MaraStrike _trueHand;
    // Iron Throne.
    private bool _onThrone, _leapUp;
    private float _leapT = -1f;
    private Vector2 _leapFrom, _leapTo, _floorSpot;
    private float _haloLeft, _realmAge;
    private bool _garlandCast;
    // Gorge.
    private float _gorgeLeft;
    private readonly List<CharacterController> _gorged = new();
    // Blind Charge.
    private float _chargeLeft, _chargeDir = 1f;
    private bool _imagesStay;
    private readonly HashSet<ulong> _charged = new();
    // Delusion's images and the blows they copy.
    private readonly List<MaraImage> _images = new();
    private readonly Dictionary<MaraImage, HashSet<ulong>> _imageCharged = new();
    private readonly List<(float Left, MaraImage Image, TellKind Kind)> _copies = new();
    // Doubt's hooks.
    private readonly List<ChainHook> _hooks = new();
    // What the brain watches for the Hand.
    private float _stillFor, _highFor;
    private Vector2 _stillAnchor;

    // ── Read-only, for checks and the debug HUD ──────────────────────────────────
    public WheelRealm RealmInForce => _realm;
    public bool Spinning => _spinning;
    public bool Freed => _freed;
    public bool OnThrone => _onThrone;
    public bool Leaping => _leapT >= 0f;
    public bool Gorging => _gorgeLeft > 0f;
    public bool Charging => _chargeLeft > 0f;
    public bool Yanking => _yanked != null;
    public bool TellShowing => _tell != TellKind.None;
    public bool TellDoubled => _tellDoubled;
    /// <summary>Under Doubt, whether the true tell is the mirrored one (behind him).</summary>
    public bool TellMirrored => _tellMirrored;
    public int LastSwipes => _lastSwipes;
    public IReadOnlyList<MaraImage> Images => _images;
    public bool HandOut => _hands.Exists(hand => IsInstanceValid(hand));
    public bool InDoubt => _realm == WheelRealm.Hell && !_spinning;
    public bool InWrath => _realm == WheelRealm.Asuras && !_spinning;
    public float StillFor => _stillFor;
    public override (float Remaining, float Max) ShiftCooldown => (_nooseCd, ScaleCooldown(N.Skill1.CooldownSec));
    public override (float Remaining, float Max) ESkillCooldown => (_handCd, ScaleCooldown(N.Skill2.CooldownSec));
    public override bool LocksPhysicalMotion => _leapT >= 0f;

    protected override void InitCharacter()
    {
        base.InitCharacter();
        // No jump (he leaps only onto and off the throne: his own arc) and a heavy walk: his
        // file's body (maxJumps 0, 3 m/s), played by the base.
        HitRadius = Units.Px(1.4f);
        _figure = new MaraFigure { Name = "Figure", UseParentMaterial = true, Scale = MaraFigure.WorldScale };
        Sprite.AddChild(_figure);
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        QueueRedraw();
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        if (!IsDefeated)
        {
            if (_nooseCd > 0f) _nooseCd = Mathf.Max(0f, _nooseCd - dt);
            if (_handCd > 0f) _handCd = Mathf.Max(0f, _handCd - dt);
            if (_handOffLeft > 0f) _handOffLeft = Mathf.Max(0f, _handOffLeft - dt);
            _realmAge += dt;
            TickTell(dt);
            TickSwipes(dt);
            TickCopies(dt);
            TickYank(dt);
            TickGorge(dt);
            TickCharge(dt);
            TickThrone(dt);
            TickImages();
            _hands.RemoveAll(hand => !IsInstanceValid(hand));
            _hooks.RemoveAll(hook => !IsInstanceValid(hook));
        }
        base._PhysicsProcess(delta);
        TickLeap(dt);
    }

    private bool CanStart => !_freed && !_spinning && _tell == TellKind.None && _swipes.Count == 0 && _yanked == null
                             && _leapT < 0f && _gorgeLeft <= 0f && _chargeLeft <= 0f;

    private bool CanHand => !_freed && !_spinning && _handCd <= 0f && !HandOut
                            && _realm != WheelRealm.Humans && _realm != WheelRealm.Gods;

    private void TurnTo(float direction)
    {
        Facing = direction >= 0f ? 1f : -1f;
        Sprite.FlipH = Facing < 0f;
    }

    // ── Claw Rake and the Noose: a tell, then the strike ─────────────────────────

    protected override void HandleBA()
    {
        if (!CanStart || !TryConsumeAmmo()) return;
        BeginTell(TellKind.Claw, N.Ba.TellSec);
        StartAmmoAttackInterval();
        RequestAmmoReload();
    }

    protected override void HandleSkill1()
    {
        if (!CanStart || _nooseCd > 0f || _realm == WheelRealm.Gods) return;
        _nooseCd = ScaleCooldown(N.Skill1.CooldownSec);
        BeginTell(TellKind.Noose, N.Skill1.TellSec);
    }

    /// <summary>Starts an attack's tell. Under Doubt a false tell shows too, mirrored on his
    /// other side, and which of the two is true is a coin his third eye has already read.</summary>
    private void BeginTell(TellKind kind, float seconds)
    {
        // A press is read before the physics tick that turns the body to the pad's facing, so
        // a tell would face the old way: take the way the controller faces now (KNOWLEDGE v0.12.3).
        if (Controls.FacingHint != 0f) TurnTo(Controls.FacingHint);
        _tell = kind;
        _tellLeft = seconds;
        _tellFacing = Facing;
        _tellDoubled = InDoubt;
        _tellMirrored = _tellDoubled && _rng.Chance(0.5);
        if (_figure != null) _figure.Telling = true;
        CueBus.Emit(this, kind == TellKind.Claw ? "ba.tell" : "s1.tell", variant: _tellDoubled ? 2 : 1,
            magnitude: seconds, direction: FacingDirection);
    }

    private void TickTell(float dt)
    {
        if (_tell == TellKind.None) return;
        _tellLeft -= dt;
        if (_tellLeft > 0f) return;
        TellKind kind = _tell;
        _tell = TellKind.None;
        if (_figure != null) _figure.Telling = false;
        float direction = _tellMirrored ? -_tellFacing : _tellFacing;
        if (kind == TellKind.Claw)
        {
            int swipes = InWrath ? N.Ba.WrathSwipes : N.Ba.Swipes;
            _swipeFacing = direction;
            _swipes.Clear();
            for (int i = 0; i < swipes; i++) _swipes.Add(i * N.Ba.GapSec);
            _swipeStage = 0;
            _lastSwipes = swipes;
            foreach (MaraImage image in LiveImages())
                for (int i = 0; i < swipes; i++) _copies.Add((N.Realms.Animals.Images.DelaySec + i * N.Ba.GapSec, image, TellKind.Claw));
        }
        else
        {
            ThrowNoose(direction);
            foreach (MaraImage image in LiveImages()) _copies.Add((N.Realms.Animals.Images.DelaySec, image, TellKind.Noose));
        }
    }

    private void CancelAttack()
    {
        _tell = TellKind.None;
        _swipes.Clear();
        _copies.Clear();
        if (_figure != null) _figure.Telling = false;
    }

    private void TickSwipes(float dt)
    {
        for (int i = _swipes.Count - 1; i >= 0; i--)
        {
            _swipes[i] -= dt;
            if (_swipes[i] > 0f) continue;
            _swipes.RemoveAt(i);
            _swipeStage++;
            TurnTo(_swipeFacing);
            CueBus.Emit(this, "ba.swing", variant: _swipeStage, size: Units.Px(N.Ba.RangeM), magnitude: N.Ba.Damage, direction: FacingDirection,
                extents: CueShapes.Cone(Units.Px(N.Ba.RangeM), N.Ba.HalfAngleDeg));
            // Only the last swipe shoves: a shove gives the player 0.8 s of grace, which would
            // swallow every swipe after it (KNOWLEDGE v0.12.3).
            float shove = _swipes.Count == 0 ? Units.Px(N.Ba.ShoveMps) : 0f;
            MeleeCone(Units.Px(N.Ba.RangeM), N.Ba.HalfAngleDeg, N.Ba.Damage, shove, false, 0f,
                cueAction: "ba.swing", cueVariant: _swipeStage);
        }
    }

    private void ThrowNoose(float direction)
    {
        var noose = new MaraNoose { Name = "Noose", Numbers = N.Skill1.Noose };   // before AddChild: its _Ready sizes it
        GetParent().AddChild(noose);
        noose.GlobalPosition = new Vector2(GlobalPosition.X + direction * Units.Px(N.Skill1.ThrowAheadM), Feet.Y);
        noose.Init(this, direction, Units.Px(N.Skill1.SpeedMps), Units.Px(N.Skill1.ReachM), NooseCaught);
        CueBus.Emit(this, "s1.cast", magnitude: N.Skill1.Damage, direction: new Vector2(direction, 0f));
    }

    /// <summary>The noose caught someone: craving binds them to the wheel — yanked to his claws.</summary>
    private void NooseCaught(ICombatTarget target)
    {
        if (_freed || target is not CharacterController body || body.IsDefeated) return;
        EndYank(bite: false);
        _yanked = body;
        _yankLeft = N.Skill1.YankSec;
        float dx = GlobalPosition.X - body.GlobalPosition.X;
        float gap = Mathf.Max(0f, Mathf.Abs(dx) - Units.Px(N.Skill1.YankStopM));
        body.SetContinuousExternalVelocity(NooseSource, new Vector2(Mathf.Sign(dx) * gap / N.Skill1.YankSec, 0f));
        CueBus.Emit(this, "s1.catch", magnitude: N.Skill1.Damage);
    }

    private void TickYank(float dt)
    {
        if (_yanked == null) return;
        if (!IsInstanceValid(_yanked) || _yanked.IsDefeated)
        {
            _yanked = null;
            return;
        }
        _yankLeft -= dt;
        if (_yankLeft <= 0f) EndYank(bite: true);
    }

    private void EndYank(bool bite)
    {
        CharacterController body = _yanked;
        _yanked = null;
        if (body == null || !IsInstanceValid(body)) return;
        body.ClearContinuousExternalVelocity(NooseSource);
        if (!bite || body.IsDefeated) return;
        TurnTo(body.GlobalPosition.X - GlobalPosition.X);
        float dealt = body.TakeHit(new HitInfo(N.Skill1.Damage * DamageDealtMultiplier, new Vector2(Facing * Units.Px(N.Skill1.KnockAcrossMps), -Units.Px(N.Skill1.KnockUpMps)), N.Skill1.StunSec)
            .From(this, "s1.bite"), GlobalPosition);
        if (dealt > 0f) ReportDamageDealt(dealt);
    }

    // ── Hand of the Wheel ─────────────────────────────────────────────────────────

    protected override void HandleSkill2()
    {
        if (!CanHand) return;
        CharacterController target = TargetBody;
        if (target == null || target.IsDefeated) return;
        _handCd = ScaleCooldown(N.Skill2.CooldownSec);
        bool doubled = InDoubt;
        bool mirrored = doubled && _rng.Chance(0.5);
        _hands.Clear();
        _trueHand = null;
        Vector2 at = target.GlobalPosition;
        SpawnStrike(MaraStrikeKind.Hand, at, !mirrored);
        if (doubled) SpawnStrike(MaraStrikeKind.Hand, new Vector2(2f * GlobalPosition.X - at.X, at.Y), mirrored);
        _handOffLeft = N.Skill2.TellSec + N.Skill2.OffWheelLingerSec;
        _stillFor = _highFor = 0f;
        CueBus.Emit(this, "s2.cast", variant: doubled ? 2 : 1, size: Units.Px(N.Skill2.WidthM), magnitude: N.Skill2.TellSec);
    }

    /// <summary>A strike that falls on the surface under <paramref name="at"/>.</summary>
    private MaraStrike SpawnStrike(MaraStrikeKind kind, Vector2 at, bool real)
    {
        var strike = new MaraStrike { Name = kind.ToString() };
        GetParent().AddChild(strike);
        strike.GlobalPosition = new Vector2(at.X, SurfaceUnder(at));
        switch (kind)
        {
            case MaraStrikeKind.Hand:
                strike.Init(this, kind, Units.Px(N.Skill2.WidthM), Units.Px(N.Skill2.ColumnM), N.Skill2.TellSec, N.Skill2.Damage, Units.Px(N.Skill2.KnockUpMps), real, "s2.slam");
                _hands.Add(strike);
                if (real) _trueHand = strike;
                break;
            case MaraStrikeKind.Halo:
                strike.Init(this, kind, Units.Px(N.Realms.Gods.HaloRadiusM * 2f), Units.Px(N.Realms.Gods.HaloColumnM), N.Realms.Gods.HaloTellSec, N.Realms.Gods.HaloDamage, Units.Px(N.Realms.Gods.HaloKnockUpMps), real, "realm.halo");
                break;
            case MaraStrikeKind.Garland:
                strike.Init(this, kind, Units.Px(N.Realms.Gods.GarlandWidthM), 0f, N.Realms.Gods.GarlandFallSec, N.Realms.Gods.GarlandTickDamage, 0f, real, "realm.garland", N.Realms.Gods.GarlandBurnSec, N.Realms.Gods.GarlandTickSec);
                break;
        }
        return strike;
    }

    /// <summary>The height of the ground or ledge under a point (where a strike from above
    /// lands) — a fall back to the feet of a body standing there when nothing is below.</summary>
    private float SurfaceUnder(Vector2 point)
    {
        uint mask = (1u << (Units.LayerGround - 1)) | (1u << (Units.LayerPlatform - 1));
        var query = PhysicsRayQueryParameters2D.Create(point - new Vector2(0f, Units.Px(0.5f)), point + new Vector2(0f, Units.Px(40f)), mask);
        Godot.Collections.Dictionary hit = GetWorld2D().DirectSpaceState.IntersectRay(query);
        return hit.Count > 0 ? ((Vector2)hit["position"]).Y : point.Y + Units.PlayerHeightPx * 0.5f;
    }

    // ── The realms' strikes ───────────────────────────────────────────────────────

    /// <summary>Iron Throne: onto the throne — the perch he opened on until the arena is painted.</summary>
    private void TickThrone(float dt)
    {
        if (_realm != WheelRealm.Gods || _spinning || _freed || !_onThrone) return;
        _haloLeft -= dt;
        if (_haloLeft <= 0f)
        {
            _haloLeft += N.Realms.Gods.HaloEverySec;
            CastHalo();
        }
        if (!_garlandCast && _realmAge >= N.Realms.Gods.GarlandAtSec)
        {
            _garlandCast = true;
            CharacterController target = TargetBody;
            if (target != null && !target.IsDefeated) SpawnStrike(MaraStrikeKind.Garland, target.GlobalPosition, real: true);
        }
    }

    private void CastHalo()
    {
        CharacterController target = TargetBody;
        if (target == null || target.IsDefeated) return;
        SpawnStrike(MaraStrikeKind.Halo, target.GlobalPosition, real: true);
        CueBus.Emit(this, "realm.halo_cast", magnitude: N.Realms.Gods.HaloDamage);
    }

    private void LeapTo(Vector2 target, bool up)
    {
        CancelAttack();
        _leapFrom = GlobalPosition;
        _leapTo = target;
        _leapT = 0f;
        _leapUp = up;
        _onThrone = false;
        CueBus.Emit(this, "realm.leap", variant: up ? 1 : 0);
    }

    private void TickLeap(float dt)
    {
        if (_leapT < 0f || HitStopHeld) return;
        _leapT = Mathf.Min(1f, _leapT + dt / N.Realms.Gods.LeapSec);
        float t = _leapT;
        GlobalPosition = _leapFrom.Lerp(_leapTo, t) + new Vector2(0f, -Units.Px(N.Realms.Gods.LeapArcM) * 4f * t * (1f - t));
        if (t < 1f) return;
        _leapT = -1f;
        _onThrone = _leapUp;
        Velocity = Vector2.Zero;
    }

    private void LeapDown()
    {
        if (_onThrone || (_leapT >= 0f && _leapUp)) LeapTo(_floorSpot, up: false);
    }

    private void WrathFire()
    {
        CueBus.Emit(this, "realm.wrath_fire", size: Units.Px(N.Realms.Asuras.ReachM), magnitude: N.Realms.Asuras.Damage);
        foreach (float direction in new[] { -1f, 1f })
        {
            var wave = new WrathFireWave { Name = "WrathFire", Numbers = N.Realms.Asuras.Wave };   // before AddChild: its _Ready sizes it
            GetParent().AddChild(wave);
            wave.GlobalPosition = new Vector2(GlobalPosition.X, Feet.Y);
            wave.Init(this, direction, Units.Px(N.Realms.Asuras.SpeedMps), Units.Px(N.Realms.Asuras.ReachM), N.Realms.Asuras.Damage, N.Realms.Asuras.OnFireStacks);
        }
    }

    private void BeginGorge(float seconds)
    {
        EndGorge(bite: false);
        CancelAttack();
        _gorgeLeft = seconds;
        foreach (ICombatTarget target in CombatTargets.HostileTo(GetTree(), Side))
            if (target is CharacterController body && body.GlobalPosition.DistanceTo(GlobalPosition) <= Units.Px(N.Realms.HungryGhosts.RangeM))
                _gorged.Add(body);
        CueBus.Start(this, "realm.gorge", size: Units.Px(N.Realms.HungryGhosts.RangeM), magnitude: seconds);
    }

    private void TickGorge(float dt)
    {
        if (_gorgeLeft <= 0f) return;
        _gorgeLeft -= dt;
        foreach (CharacterController body in _gorged)
        {
            if (!IsInstanceValid(body) || body.IsDefeated) continue;
            float side = Mathf.Sign(GlobalPosition.X - body.GlobalPosition.X);
            body.SetContinuousExternalVelocity(GorgeSource, new Vector2(side * Units.Px(N.Realms.HungryGhosts.PullMps), 0f));
        }
        if (_gorgeLeft <= 0f) EndGorge(bite: true);
    }

    private void EndGorge(bool bite)
    {
        bool was = _gorgeLeft > 0f || _gorged.Count > 0;
        _gorgeLeft = 0f;
        foreach (CharacterController body in _gorged)
            if (IsInstanceValid(body)) body.ClearContinuousExternalVelocity(GorgeSource);
        _gorged.Clear();
        if (was) CueBus.Stop(this, "realm.gorge");
        if (bite) GorgeBite();
    }

    /// <summary>The bite at the end of the pull: whatever it delivered, on every side of him (a
    /// cone cannot reach behind, so a circle).</summary>
    private void GorgeBite()
    {
        CueBus.Emit(this, "realm.gorge_bite", size: Units.Px(N.Realms.HungryGhosts.BiteRangeM), magnitude: N.Realms.HungryGhosts.BiteDamage);
        var swing = new SwingStop();
        foreach (ICombatTarget target in CombatTargets.HostileTo(GetTree(), Side))
        {
            Vector2 to = target.GlobalPosition - GlobalPosition;
            if (to.Length() - target.HitRadius > Units.Px(N.Realms.HungryGhosts.BiteRangeM)) continue;
            var knock = new Vector2(to.X >= 0f ? 1f : -1f, -0.35f).Normalized() * Units.Px(N.Realms.HungryGhosts.BiteKnockMps);
            float dealt = target.TakeHit(new HitInfo(N.Realms.HungryGhosts.BiteDamage * DamageDealtMultiplier, knock).From(this, "realm.gorge_bite"), GlobalPosition);
            swing.Landed(target, dealt);
            if (dealt > 0f) ReportDamageDealt(dealt);
        }
        ApplyHitStop(swing.AttackerStop());
    }

    private void ChainHooks()
    {
        CharacterController target = TargetBody;
        if (target == null || target.IsDefeated) return;
        Vector2 aim = target.GlobalPosition;
        bool leftIsReal = _rng.Chance(0.5);
        foreach (float wall in new[] { -1f, 1f })
        {
            var hook = new ChainHook { Name = "ChainHook", Numbers = N.Realms.Hell.Hook };
            GetParent().AddChild(hook);
            hook.GlobalPosition = aim + new Vector2(wall * Units.Px(N.Realms.Hell.Hook.FromM), 0f);
            hook.Init(this, -wall, Units.Px(N.Realms.Hell.Hook.SpeedMps), Units.Px(N.Realms.Hell.Hook.FromM * 2f), Units.Px(N.Realms.Hell.Hook.FromM), N.Realms.Hell.Hook.Damage, (wall < 0f) == leftIsReal);
            _hooks.Add(hook);
        }
        CueBus.Emit(this, "realm.chain_hooks", magnitude: N.Realms.Hell.Hook.Damage);
    }

    /// <summary>Delusion: he charges, and two mirror images charge with him, one ahead and one
    /// behind. Jump them. <paramref name="stay"/>: the images stay beside him afterwards.</summary>
    private void BlindCharge(bool stay)
    {
        CancelAttack();
        CharacterController target = TargetBody;
        _chargeDir = target != null && target.GlobalPosition.X < GlobalPosition.X ? -1f : 1f;
        _chargeLeft = N.Realms.Animals.Charge.DurationSec;
        _charged.Clear();
        _imagesStay = stay;
        TurnTo(_chargeDir);
        EnsureImages(new Vector2(_chargeDir * Units.Px(N.Realms.Animals.Charge.SpacingM), 0f), new Vector2(-_chargeDir * Units.Px(N.Realms.Animals.Charge.SpacingM), 0f));
        foreach (MaraImage image in _images)
        {
            image.Facing = _chargeDir;
            _imageCharged[image] = new HashSet<ulong>();
        }
        CueBus.Emit(this, "realm.blind_charge", magnitude: N.Realms.Animals.Charge.Damage, direction: new Vector2(_chargeDir, 0f));
    }

    private void TickCharge(float dt)
    {
        if (_chargeLeft <= 0f) return;
        _chargeLeft -= dt;
        SetContinuousExternalVelocity(ChargeSource, new Vector2(_chargeDir * Units.Px(N.Realms.Animals.Charge.SpeedMps), 0f));
        ChargeHits(GlobalPosition, N.Realms.Animals.Charge.Damage, _charged, image: false);
        foreach (MaraImage image in LiveImages())
            if (_imageCharged.TryGetValue(image, out HashSet<ulong> hit)) ChargeHits(image.GlobalPosition, N.Realms.Animals.Charge.Damage * N.Realms.Animals.Images.DamageShare, hit, image: true);
        if (_chargeLeft <= 0f || (BlockedByWall && _chargeLeft < N.Realms.Animals.Charge.DurationSec - N.Realms.Animals.Charge.WallGraceSec)) EndCharge();
    }

    private void ChargeHits(Vector2 origin, float damage, HashSet<ulong> already, bool image)
    {
        foreach (ICombatTarget target in CombatTargets.HostileTo(GetTree(), Side))
        {
            if (target is not Node2D node || already.Contains(target.TargetId)) continue;
            Vector2 to = node.GlobalPosition - origin;
            BlindCharge charge = N.Realms.Animals.Charge;
            if (Mathf.Abs(to.X) > Units.Px(charge.HitHalfWidthM) + target.HitRadius || to.Y < -Units.Px(charge.HitAboveM) || to.Y > Units.Px(charge.HitBelowM)) continue;
            already.Add(target.TargetId);
            var knock = new Vector2(_chargeDir * Units.Px(charge.KnockAcrossMps), -Units.Px(charge.KnockUpMps));
            HitInfo hit = new HitInfo(damage * DamageDealtMultiplier, knock);
            hit = image ? hit.FromRanged(this, "realm.blind_charge", variant: 2) : hit.From(this, "realm.blind_charge");
            float dealt = target.TakeHit(hit, origin);
            if (dealt > 0f) ReportDamageDealt(dealt);
        }
    }

    private void EndCharge()
    {
        _chargeLeft = 0f;
        ClearContinuousExternalVelocity(ChargeSource);
        if (!_imagesStay) ClearImages();
        else
            for (int i = 0; i < _images.Count; i++)
                if (IsInstanceValid(_images[i])) _images[i].Offset = BesideOffset(i);
    }

    // ── Delusion's images ─────────────────────────────────────────────────────────

    private Vector2 BesideOffset(int i) => new((i == 0 ? -1f : 1f) * Units.Px(N.Realms.Animals.Images.BesideM), 0f);

    private void EnsureImages(params Vector2[] offsets)
    {
        for (int i = 0; i < N.Realms.Animals.Images.Count; i++)
        {
            MaraImage image = i < _images.Count && IsInstanceValid(_images[i]) ? _images[i] : null;
            if (image == null)
            {
                image = new MaraImage { Name = "MaraImage" + i };
                GetParent().AddChild(image);
                image.Init(this, offsets[i]);
                if (i < _images.Count) _images[i] = image;
                else _images.Add(image);
            }
            image.Offset = offsets[i];
            image.GlobalPosition = GlobalPosition + offsets[i];
        }
    }

    private IEnumerable<MaraImage> LiveImages()
    {
        foreach (MaraImage image in _images)
            if (IsInstanceValid(image) && !image.Popped) yield return image;
    }

    private void ClearImages()
    {
        foreach (MaraImage image in _images)
            if (IsInstanceValid(image)) image.QueueFree();
        _images.Clear();
        _imageCharged.Clear();
        _copies.Clear();
    }

    private void TickImages()
    {
        if (_images.Count == 0) return;
        CharacterController target = TargetBody;
        foreach (MaraImage image in _images)
        {
            if (!IsInstanceValid(image)) continue;
            image.GlobalPosition = GlobalPosition + image.Offset;
            if (_chargeLeft <= 0f && target != null)
                image.Facing = target.GlobalPosition.X >= image.GlobalPosition.X ? 1f : -1f;
        }
    }

    /// <summary>The images copy his blows a beat late and weaker; a popped one copies nothing.</summary>
    private void TickCopies(float dt)
    {
        for (int i = _copies.Count - 1; i >= 0; i--)
        {
            (float left, MaraImage image, TellKind kind) = _copies[i];
            left -= dt;
            if (left > 0f)
            {
                _copies[i] = (left, image, kind);
                continue;
            }
            _copies.RemoveAt(i);
            if (!IsInstanceValid(image) || image.Popped) continue;
            if (kind == TellKind.Claw) ImageSwipe(image);
            else ImageNoose(image);
        }
    }

    private void ImageSwipe(MaraImage image)
    {
        Vector2 origin = image.GlobalPosition;
        float half = Mathf.DegToRad(N.Ba.HalfAngleDeg);
        var aim = new Vector2(image.Facing, 0f);
        CueBus.EmitAt(FeedbackId, "ba.image_swing", origin, image, Side, size: Units.Px(N.Ba.RangeM), direction: aim, ownerClass: FeedbackClass);
        foreach (ICombatTarget target in CombatTargets.HostileTo(GetTree(), Side))
        {
            Vector2 to = target.GlobalPosition - origin;
            float dist = to.Length(), r = target.HitRadius;
            if (dist - r > Units.Px(N.Ba.RangeM)) continue;
            float tolerance = dist > r ? Mathf.Asin(Mathf.Clamp(r / dist, 0f, 1f)) : Mathf.Pi;
            if (dist > 0.01f && to.Normalized().Dot(aim) < Mathf.Cos(half + tolerance)) continue;
            var knock = new Vector2(image.Facing, -0.35f).Normalized() * Units.Px(N.Ba.ShoveMps) * N.Realms.Animals.Images.DamageShare;
            float dealt = target.TakeHit(new HitInfo(N.Ba.Damage * N.Realms.Animals.Images.DamageShare * DamageDealtMultiplier, knock).FromRanged(this, "ba.image_swing"), origin);
            if (dealt > 0f) ReportDamageDealt(dealt);
        }
    }

    private void ImageNoose(MaraImage image)
    {
        var noose = new MaraNoose { Name = "ImageNoose", Numbers = N.Skill1.Noose };
        GetParent().AddChild(noose);
        noose.GlobalPosition = new Vector2(image.GlobalPosition.X + image.Facing * Units.Px(N.Skill1.ThrowAheadM), image.GlobalPosition.Y + Units.PlayerHeightPx * 0.5f);
        noose.Init(this, image.Facing, Units.Px(N.Skill1.SpeedMps), Units.Px(N.Skill1.ReachM), target =>
        {
            if (_freed || target == null) return;
            float dealt = target.TakeHit(new HitInfo(N.Skill1.Damage * N.Realms.Animals.Images.DamageShare * DamageDealtMultiplier, Vector2.Zero, N.Skill1.StunSec)
                .FromRanged(this, "s1.image_catch"), noose.GlobalPosition);
            if (dealt > 0f) ReportDamageDealt(dealt);
        });
    }

    // ── IWheelFighter: the wheel tells him which realm is in force ───────────────

    public void WheelBegins(IReadOnlyCollection<string> sealedPoisons)
    {
        _sealed.Clear();
        if (sealedPoisons != null) foreach (string id in sealedPoisons) _sealed.Add(id);
        _figure?.SetSealed(_sealed);
    }

    public void RealmLanded(WheelRealm realm, bool arrival)
    {
        WheelRealm before = _realm;
        _spinning = false;
        _realm = realm;
        _realmAge = 0f;
        if (before == WheelRealm.Animals && realm != WheelRealm.Animals) ClearImages();
        if (realm != WheelRealm.Gods) LeapDown();
        if (_freed) return;
        switch (realm)
        {
            case WheelRealm.Gods:
                if (!_onThrone && !(_leapT >= 0f && _leapUp))
                {
                    _floorSpot = GlobalPosition;
                    LeapTo(HomePoint, up: true);
                }
                _haloLeft = N.Realms.Gods.HaloFirstSec;
                _garlandCast = false;
                break;
            case WheelRealm.Asuras:
                if (arrival) WrathFire();
                break;
            case WheelRealm.HungryGhosts:
                if (arrival) BeginGorge(N.Realms.HungryGhosts.ArrivalSec);
                break;
            case WheelRealm.Hell:
                if (arrival) ChainHooks();
                break;
            case WheelRealm.Animals:
                if (arrival) BlindCharge(stay: true);
                else EnsureImages(BesideOffset(0), BesideOffset(1));
                break;
        }
    }

    public void RealmPassed(WheelRealm realm)
    {
        if (_freed) return;
        switch (realm)
        {
            case WheelRealm.Gods: CastHalo(); break;
            case WheelRealm.Asuras: WrathFire(); break;
            case WheelRealm.HungryGhosts: BeginGorge(N.Realms.HungryGhosts.PassSec); break;
            case WheelRealm.Hell: ChainHooks(); break;
            case WheelRealm.Animals: BlindCharge(stay: false); break;
        }
    }

    public void LastTurnBegan()
    {
        _spinning = true;
        CancelAttack();
        LeapDown();
        ClearImages();
    }

    public bool HandOffWheel => HandOut || _handOffLeft > 0f;

    public void Liberated()
    {
        _freed = true;
        StopEverything();
        if (_figure != null) _figure.Freed = true;
        Brain?.Sleep();
    }

    private void StopEverything()
    {
        CancelAttack();
        EndYank(bite: false);
        EndGorge(bite: false);
        if (_chargeLeft > 0f) EndCharge();
        ClearContinuousExternalVelocity(ChargeSource);
        ClearImages();
        foreach (MaraStrike hand in _hands) if (IsInstanceValid(hand)) hand.QueueFree();
        foreach (ChainHook hook in _hooks) if (IsInstanceValid(hook)) hook.QueueFree();
        _hands.Clear();
        _hooks.Clear();
    }

    protected override void OnStandDown() => StopEverything();

    protected override void OnDefeated()
    {
        StopEverything();
        base.OnDefeated();
    }

    public override void _ExitTree()
    {
        EndYank(bite: false);
        EndGorge(bite: false);
        ClearImages();
        base._ExitTree();
    }

    // ── Brain ─────────────────────────────────────────────────────────────────────

    protected override void Sense(float dt)
    {
        if (!Senses.HasTarget)
        {
            _stillFor = _highFor = 0f;
            return;
        }
        Vector2 at = Senses.TargetPosition;
        if (at.DistanceTo(_stillAnchor) <= Units.Px(N.Brain.HandStillM)) _stillFor += dt;
        else
        {
            _stillFor = 0f;
            _stillAnchor = at;
        }
        // "3 m or more up": above his own feet — he stands on the floor except on the throne.
        float theirFeet = at.Y + Units.PlayerHeightPx * 0.5f;
        if (!_onThrone && _leapT < 0f && Feet.Y - theirFeet >= Units.Px(N.Brain.HandHighM)) _highFor += dt;
        else _highFor = 0f;
    }

    protected override void BuildRules(BossRuleSet rules, VirtualPad pad)
    {
        // legs
        rules.Add(new BossRule(BossBrain.Move, "held by the wheel",
            () => _freed || _spinning || _leapT >= 0f || _gorgeLeft > 0f || _chargeLeft > 0f || _yanked != null)
        {
            Each = () => StopWalking(pad),
        });
        rules.Add(new BossRule(BossBrain.Move, "hold the throne", () => _realm == WheelRealm.Gods)
        {
            Each = () =>
            {
                StopWalking(pad);
                FaceTarget(pad);
            },
        });
        rules.Add(new BossRule(BossBrain.Move, "walk toward you",
            () => Senses.HasTarget && TargetMetres > N.Ba.RangeM * N.Brain.CloseInBeyondShare && _tell == TellKind.None && _swipes.Count == 0)
        {
            Each = () =>
            {
                WalkToward(pad, Senses.TargetPosition.X, Units.Px(N.Ba.RangeM * N.Brain.CloseInDeadZoneShare));
                FaceTarget(pad);
            },
        });
        rules.Add(new BossRule(BossBrain.Move, "stand", () => true)
        {
            Each = () =>
            {
                StopWalking(pad);
                if (_tell == TellKind.None && _swipes.Count == 0) FaceTarget(pad);
            },
        });

        // hands: the realm decides first — in the gods' realm he holds the throne
        // The claws only when the kit would rake (v0.22.5): a refused press spends the dial's burst on nothing.
        rules.Add(new BossRule(BossBrain.Act, "throne: claw rake", () => _realm == WheelRealm.Gods && CanStart && TargetMetres <= N.Ba.RangeM && Ammo != null && Ammo.CanUse)
        {
            OnStart = () =>
            {
                FaceTarget(pad);
                pad.Tap(ControlAction.Attack);
            },
            Cooldown = N.Brain.ThroneClawRepeatSec,
            Busy = () => _tell != TellKind.None || _swipes.Count > 0,   // his tell and his swipes are the attack (FOES.gdd §8.4b)
        });
        rules.Add(new BossRule(BossBrain.Act, "noose of craving",
            () => _realm != WheelRealm.Gods && CanStart && _nooseCd <= 0f && TargetMetres >= N.Brain.NooseBeyondM && TargetMetres <= N.Skill1.ReachM)
        {
            OnStart = () =>
            {
                FaceTarget(pad);
                pad.Tap(ControlAction.Skill1);
            },
            Cooldown = N.Brain.NooseRepeatSec,
            Busy = () => _tell != TellKind.None || _swipes.Count > 0,   // his tell and his swipes are the attack (FOES.gdd §8.4b)
        });
        rules.Add(new BossRule(BossBrain.Act, "claw rake", () => _realm != WheelRealm.Gods && CanStart && TargetMetres <= N.Ba.RangeM && Ammo != null && Ammo.CanUse)
        {
            OnStart = () =>
            {
                FaceTarget(pad);
                pad.Tap(ControlAction.Attack);
            },
            Cooldown = N.Brain.ClawRepeatSec,
            Busy = () => _tell != TellKind.None || _swipes.Count > 0,   // his tell and his swipes are the attack (FOES.gdd §8.4b)
        });
        rules.Add(new BossRule(BossBrain.Act, "hand of the wheel",
            () => CanHand && (_stillFor >= N.Brain.HandStillSec || _highFor >= N.Brain.HandStillSec))
        {
            OnStart = () => pad.Tap(ControlAction.Skill2),
            Cooldown = N.Brain.HandRepeatSec,
            Busy = () => HandOut,              // the hand falls after its tell: the attack until it has (FOES.gdd §8.4b)
        });
    }

    // ── Tells (placeholder drawing) ──────────────────────────────────────────────

    /// <summary>The tell of the attack he is starting; under Doubt its false twin on his other
    /// side and, from his third eye, a hairline of gold to the true one. The false one fades
    /// <see cref="FalseFade"/> before the strike.</summary>
    public override void _Draw()
    {
        base._Draw();
        var tellColour = new Color(1f, 0.45f, 0.2f, 0.85f);
        var gaze = new Color(1f, 0.85f, 0.35f, 0.95f);
        if (_tell != TellKind.None)
        {
            float trueDirection = _tellMirrored ? -_tellFacing : _tellFacing;
            DrawTell(trueDirection, tellColour);
            if (_tellDoubled)
            {
                if (_tellLeft > N.Realms.Hell.FalseFadeSec) DrawTell(-trueDirection, tellColour);
                DrawLine(Brow, TellPoint(trueDirection), gaze, Units.ViewPx(1.2f));
            }
        }
        if (_trueHand != null && IsInstanceValid(_trueHand) && _hands.Count > 1)
            DrawLine(Brow, ToLocal(_trueHand.GlobalPosition) - new Vector2(0f, Units.ViewPx(6f)), gaze, Units.ViewPx(1.2f));
        if (_hooks.Count > 1)
            foreach (ChainHook hook in _hooks)
                if (IsInstanceValid(hook) && hook.Real) DrawLine(Brow, ToLocal(hook.GlobalPosition), gaze, Units.ViewPx(1.2f));
    }

    private void DrawTell(float direction, Color colour)
    {
        if (_tell == TellKind.Claw)
            DrawConeLocal(Units.Px(N.Ba.RangeM), direction > 0f ? 0f : Mathf.Pi, Mathf.DegToRad(N.Ba.HalfAngleDeg), colour, 2f);
        else
            DrawLine(new Vector2(direction * Units.Px(1f), Units.Px(0.8125f)), new Vector2(direction * Units.Px(N.Skill1.ReachM), Units.Px(0.8125f)), colour, Units.ViewPx(3f));
    }

    private static Vector2 TellPoint(float direction) => new(direction * Units.Px(2.5f), -8f);
}
