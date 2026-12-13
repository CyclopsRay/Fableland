using System.Collections.Generic;
using Godot;
using Fableland.Data;

namespace Fableland.Bosses;

/// <summary>
/// The Ferryman (渡魂人), the Void Frontier's first guardian (Docs/Zone6.gdd §4.1): a hooded
/// giant who poles the dead across the Styx. Numbers are the design's first pass, in his file
/// (<c>Bosses/Ferryman.json</c>, v0.16).
///
/// • <b>Oar Sweep</b> (BA): a cone 5 m deep, ±50°: 30 damage and an 18 m/s shove; every 1.4 s.
/// • <b>Obol Toss</b> (S1, 6 s): a fan of three coins thrown under gravity — the place's
///   gravity too — each 10 damage and the toll: 150 of the victim's ult charge.
/// • <b>Undertow</b> (S2, 12 s): every fighter within 14 m is dragged toward him at 4 m/s for
///   2.5 s; then he sweeps.
/// • <b>Skiff Ram</b> (below half HP, every 15 s): a 0.8 s lantern telegraph, then he rides
///   across at 16 m/s — 40 damage and a knock-up to whatever is in his way.
/// • Brain: Undertow when the player is beyond 8 m and it is ready; Sweep within 5 m; Obol at
///   5–14 m; the Ram in phase 2 when it is ready; otherwise hold near the river's edge — the
///   perch he opened on.
/// </summary>
public partial class Ferryman : Zone6BossFighter
{
    // His numbers (Bosses/Ferryman.json, T60 v0.16), read through this instance.
    private FerrymanNumbers _numbers;
    private FerrymanNumbers N => _numbers ??= Balance.Load<FerrymanNumbers>(NumbersPath);

    // For checks, with no Ferryman at hand: his file's numbers by their old names.
    private static FerrymanNumbers File => Balance.Load<FerrymanNumbers>(BossTable.Ferryman.NumbersPath);
    public static float ObolUltToll => File.Skill1.UltToll;
    public static float UndertowPullMps => File.Skill2.PullMps;
    public static float RamTelegraph => File.Skill3.TelegraphSec;
    public static float RamSpeedMps => File.Skill3.SpeedMps;

    private const string UndertowSource = "undertow";
    private const string RamSource = "skiff_ram";

    protected override BossDef Row => BossTable.Ferryman;

    private float _obolCd, _undertowCd, _ramCd;
    private float _undertowLeft;                                // > 0 while the river pulls
    private readonly List<CharacterController> _dragged = new();
    private float _ramTelegraph, _ramLeft, _ramDirection;       // telegraph, then the ride
    private readonly HashSet<ulong> _rammed = new();

    /// <summary>Read-only, for checks and the debug HUD.</summary>
    public bool Undertowing => _undertowLeft > 0f;
    public bool Ramming => _ramTelegraph > 0f || _ramLeft > 0f;
    public bool InPhaseTwo => HpRatio <= N.Skill3.BelowHpShare;
    public override (float Remaining, float Max) ShiftCooldown => (_obolCd, ScaleCooldown(N.Skill1.CooldownSec));
    public override (float Remaining, float Max) ESkillCooldown => (_undertowCd, ScaleCooldown(N.Skill2.CooldownSec));

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        if (_obolCd > 0f) _obolCd = Mathf.Max(0f, _obolCd - dt);
        if (_undertowCd > 0f) _undertowCd = Mathf.Max(0f, _undertowCd - dt);
        if (InPhaseTwo && _ramCd > 0f) _ramCd = Mathf.Max(0f, _ramCd - dt);
        TickUndertow(dt);
        TickRam(dt);
        base._PhysicsProcess(delta);
    }

    // ── Oar Sweep ─────────────────────────────────────────────────────────────

    protected override void HandleBA()
    {
        if (!TryConsumeAmmo()) return;
        Sweep();
        StartAmmoAttackInterval();
        RequestAmmoReload();
    }

    private void Sweep()
    {
        OarSweep sweep = N.Ba;
        CueBus.Emit(this, "ba.sweep", size: Units.Px(sweep.RangeM), magnitude: sweep.Damage, direction: FacingDirection,
            extents: CueShapes.Cone(Units.Px(sweep.RangeM), sweep.HalfAngleDeg));
        MeleeCone(Units.Px(sweep.RangeM), sweep.HalfAngleDeg, sweep.Damage, Units.Px(sweep.ShoveMps), false, 0f, cueAction: "ba.sweep");
    }

    // ── Obol Toss ─────────────────────────────────────────────────────────────

    protected override void HandleSkill1()
    {
        if (_obolCd > 0f) return;
        ObolToss toss = N.Skill1;
        _obolCd = ScaleCooldown(toss.CooldownSec);
        CueBus.Emit(this, "s1.obol", magnitude: toss.Damage, direction: FacingDirection);
        // A fan of three, lobbed at 45°: the middle coin is thrown to land on the player (range
        // v²/g, under the gravity he — and so his coins — feel here), one short, one long.
        float reach = Senses.HasTarget ? Mathf.Clamp(Mathf.Abs(Senses.ToTarget.X), Units.Px(toss.AimMinM), Units.Px(toss.AimMaxM)) : Units.Px(toss.AimDefaultM);
        float speed = Mathf.Sqrt(reach * Units.Gravity * Mathf.Max(0.05f, GravityScale));
        foreach (float share in toss.FanReachMult)
        {
            var velocity = new Vector2(Facing, -1f).Normalized() * speed * Mathf.Sqrt(share);
            var coin = new ObolCoin { Name = "Obol", Numbers = toss.Coin };   // before AddChild: its _Ready sizes it
            GetParent().AddChild(coin);
            coin.GlobalPosition = GlobalPosition + new Vector2(Facing * Units.Px(toss.ThrowAheadM), -Units.Px(toss.ThrowUpM));
            coin.Init(velocity, this, toss.Damage, toss.UltToll);
        }
    }

    // ── Undertow ──────────────────────────────────────────────────────────────

    protected override void HandleSkill2()
    {
        if (_undertowCd > 0f || Undertowing) return;
        Undertow undertow = N.Skill2;
        _undertowCd = ScaleCooldown(undertow.CooldownSec);
        _undertowLeft = undertow.DurationSec;
        _dragged.Clear();
        foreach (ICombatTarget target in CombatTargets.HostileTo(GetTree(), Side))
            if (target is CharacterController body && body.GlobalPosition.DistanceTo(GlobalPosition) <= Units.Px(undertow.RangeM))
                _dragged.Add(body);
        CueBus.Start(this, "s2.undertow", size: Units.Px(undertow.RangeM), magnitude: undertow.DurationSec);
    }

    private void TickUndertow(float dt)
    {
        if (_undertowLeft <= 0f) return;
        _undertowLeft -= dt;
        foreach (CharacterController body in _dragged)
        {
            if (!IsInstanceValid(body) || body.IsDefeated) continue;
            float side = Mathf.Sign(GlobalPosition.X - body.GlobalPosition.X);
            body.SetContinuousExternalVelocity(UndertowSource, new Vector2(side * Units.Px(N.Skill2.PullMps), 0f));
        }
        if (_undertowLeft > 0f) return;
        EndUndertow();
        Sweep();   // the river delivers them to his oar
    }

    private void EndUndertow()
    {
        _undertowLeft = 0f;
        foreach (CharacterController body in _dragged)
            if (IsInstanceValid(body)) body.ClearContinuousExternalVelocity(UndertowSource);
        _dragged.Clear();
        CueBus.Stop(this, "s2.undertow");
    }

    // ── Skiff Ram ─────────────────────────────────────────────────────────────

    /// <summary>Starts the ram toward the player's side (the brain calls it in phase 2).</summary>
    public void BeginRam()
    {
        if (Ramming) return;
        _ramCd = N.Skill3.EverySec;
        _ramTelegraph = N.Skill3.TelegraphSec;
        _ramDirection = Senses.HasTarget && Senses.ToTarget.X < 0f ? -1f : 1f;
        _rammed.Clear();
        CueBus.Emit(this, "s3.ram", magnitude: N.Skill3.TelegraphSec, direction: new Vector2(_ramDirection, 0f), tag: "telegraph");
    }

    private void TickRam(float dt)
    {
        SkiffRam ram = N.Skill3;
        if (_ramTelegraph > 0f)
        {
            _ramTelegraph -= dt;
            if (_ramTelegraph > 0f) return;
            _ramLeft = ram.MaxSec;
            CueBus.Emit(this, "s3.ram", magnitude: ram.Damage, direction: new Vector2(_ramDirection, 0f), tag: "ride");
        }
        if (_ramLeft <= 0f) return;
        _ramLeft -= dt;
        SetContinuousExternalVelocity(RamSource, new Vector2(_ramDirection * Units.Px(ram.SpeedMps), 0f));

        // Whatever stands in the skiff's way is hit once and thrown up.
        foreach (ICombatTarget target in CombatTargets.HostileTo(GetTree(), Side))
        {
            if (target is not Node2D node || _rammed.Contains(node.GetInstanceId())) continue;
            Vector2 to = node.GlobalPosition - GlobalPosition;
            if (Mathf.Abs(to.X) > Units.Px(ram.HitHalfWidthM) + target.HitRadius || Mathf.Abs(to.Y) > Units.Px(ram.HitHalfHeightM)) continue;
            _rammed.Add(node.GetInstanceId());
            var knock = new Vector2(_ramDirection * Units.Px(ram.KnockAcrossMps), -Units.Px(ram.KnockUpMps));
            float dealt = target.TakeHit(new HitInfo(ram.Damage * DamageDealtMultiplier, knock).From(this, "s3.ram"), GlobalPosition);
            if (dealt > 0f) ReportDamageDealt(dealt);
        }
        if (_ramLeft <= 0f || (BlockedByWall && _ramLeft < ram.MaxSec - ram.WallGraceSec)) EndRam();
    }

    private void EndRam()
    {
        _ramLeft = 0f;
        _ramTelegraph = 0f;
        ClearContinuousExternalVelocity(RamSource);
    }

    protected override void OnStandDown()
    {
        EndUndertow();
        EndRam();
    }

    public override void _ExitTree()
    {
        EndUndertow();
        base._ExitTree();
    }

    // ── Brain ─────────────────────────────────────────────────────────────────

    protected override void BuildRules(BossRuleSet rules, VirtualPad pad)
    {
        FerrymanNumbers n = N;
        // legs: still while the river pulls or the skiff rides; else back to the river's edge.
        rules.Add(new BossRule(BossBrain.Move, "ride", () => Ramming || Undertowing) { Each = () => StopWalking(pad) });
        rules.Add(new BossRule(BossBrain.Move, "hold the river's edge", () => true)
        {
            Each = () =>
            {
                WalkToward(pad, HomePoint.X, Units.Px(n.Brain.HomeDeadZoneM));
                FaceTarget(pad);
            },
        });

        // hands, most urgent first
        rules.Add(new BossRule(BossBrain.Act, "skiff ram", () => InPhaseTwo && _ramCd <= 0f && !Ramming && !Undertowing && Senses.HasTarget)
        {
            OnStart = BeginRam,
            Commit = n.Skill3.TelegraphSec + n.Skill3.MaxSec,
            Done = () => !Ramming,
        });
        rules.Add(new BossRule(BossBrain.Act, "undertow",
            () => _undertowCd <= 0f && !Ramming && TargetMetres > n.Brain.UndertowBeyondM && TargetMetres <= n.Skill2.RangeM)
        {
            OnStart = () => pad.Tap(ControlAction.Skill2),
            Commit = n.Skill2.DurationSec,
            Done = () => !Undertowing,
        });
        // Only when the kit would swing (v0.22.5): a press it refuses would spend the rule, the dial's burst and the
        // measure's window on nothing (his rule repeats every 0.3 s, his oar every 1.4 s).
        rules.Add(new BossRule(BossBrain.Act, "oar sweep", () => !Ramming && TargetMetres <= n.Ba.RangeM && Ammo != null && Ammo.CanUse)
        {
            OnStart = () =>
            {
                FaceTarget(pad);
                pad.Tap(ControlAction.Attack);
            },
            Cooldown = n.Brain.SweepRepeatSec,
        });
        rules.Add(new BossRule(BossBrain.Act, "obol toss", () => !Ramming && _obolCd <= 0f && TargetMetres > n.Ba.RangeM && TargetMetres <= n.Skill2.RangeM)
        {
            OnStart = () =>
            {
                FaceTarget(pad);
                pad.Tap(ControlAction.Skill1);
            },
            Cooldown = n.Brain.ObolRepeatSec,
        });
    }
}
