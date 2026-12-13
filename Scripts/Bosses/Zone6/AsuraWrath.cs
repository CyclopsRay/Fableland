using System.Collections.Generic;
using Godot;
using Fableland.Data;

namespace Fableland.Bosses;

/// <summary>
/// The Asura of Wrath (修罗), Avīci's warden of 嗔 Anger (Docs/Zone6.gdd §5.1): three faces, six
/// arms, a flame aureole. Numbers are the design's first pass, in its file (<c>Bosses/Asura.json</c>, v0.16).
///
/// • <b>Six-Arm Flurry</b> (BA): three cone hits 0.12 s apart, 3.5 m reach, 12 damage each;
///   four when enraged.
/// • <b>Wrath Fire</b> (S1, 8 s): two floor waves, left and right, at 10 m/s for 12 m — 15
///   damage and 20 OnFire stacks; a jump clears them.
/// • <b>Vajra Throw</b> (S2, 7 s): flies 12 m and returns — 20 damage each way, a small shove.
/// • <b>Rising Wrath</b> (passive): attack interval and cooldowns × (1 − 0.4 × the share of HP
///   missing); <b>enraged</b> below half HP (cue <c>passive.wrath.enrage</c>).
/// • Brain: Flurry within 3.5 m; Vajra at 5–12 m; Wrath Fire when the player is on the ground
///   within 12 m; otherwise close in.
/// </summary>
public partial class AsuraWrath : Zone6BossFighter
{
    // Its numbers (Bosses/Asura.json, T60 v0.16), read through this instance.
    private AsuraNumbers _numbers;
    private AsuraNumbers N => _numbers ??= Balance.Load<AsuraNumbers>(NumbersPath);

    // For checks, with no Asura at hand: its file's numbers by their old names.
    private static AsuraNumbers File => Balance.Load<AsuraNumbers>(BossTable.Asura.NumbersPath);
    public static float FlurryDamage => File.Ba.Damage;
    public static int FlurryHits => File.Ba.Hits;
    public static int EnragedFlurryHits => File.Ba.EnragedHits;
    public static float VajraReachM => File.Skill2.ReachM;

    private const string WrathSource = "rising_wrath";

    protected override BossDef Row => BossTable.Asura;

    private float _fireCd, _vajraCd;
    private readonly List<float> _flurry = new();   // seconds until each queued hit
    private int _flurryStage;
    private bool _enraged;
    private Vajra _vajra;

    /// <summary>Read-only, for checks and the debug HUD.</summary>
    public bool Enraged => _enraged;
    public bool VajraOut => _vajra != null && IsInstanceValid(_vajra);
    public float WrathScale => 1f - N.Passive.MaxCutShare * Mathf.Clamp(1f - HpRatio, 0f, 1f);
    public override (float Remaining, float Max) ShiftCooldown => (_fireCd, ScaleCooldown(N.Skill1.CooldownSec));
    public override (float Remaining, float Max) ESkillCooldown => (_vajraCd, ScaleCooldown(N.Skill2.CooldownSec));

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        if (_fireCd > 0f) _fireCd = Mathf.Max(0f, _fireCd - dt);
        if (_vajraCd > 0f) _vajraCd = Mathf.Max(0f, _vajraCd - dt);
        UpdateWrath();
        TickFlurry(dt);
        base._PhysicsProcess(delta);
    }

    /// <summary>Rising Wrath: the more it is hurt, the faster it acts — through the body's own
    /// cooldown and attack-interval scales, so every kit rule reads it the same way.</summary>
    private void UpdateWrath()
    {
        if (IsDefeated) return;
        float scale = WrathScale;
        SetCooldownScale(WrathSource, scale);
        SetAttackIntervalScale(WrathSource, scale);
        if (!_enraged && HpRatio <= N.Passive.EnrageBelowHpShare)
        {
            _enraged = true;
            CueBus.Emit(this, "passive.wrath.enrage", magnitude: HpRatio);
        }
    }

    // ── Six-Arm Flurry ────────────────────────────────────────────────────────

    protected override void HandleBA()
    {
        if (_flurry.Count > 0 || !TryConsumeAmmo()) return;
        SixArmFlurry flurry = N.Ba;
        int hits = _enraged ? flurry.EnragedHits : flurry.Hits;
        for (int i = 0; i < hits; i++) _flurry.Add(i * flurry.GapSec);
        _flurryStage = 0;
        CueBus.Emit(this, "ba.flurry", variant: hits, size: Units.Px(flurry.RangeM), magnitude: flurry.Damage, direction: FacingDirection,
            extents: CueShapes.Cone(Units.Px(flurry.RangeM), flurry.HalfAngleDeg));
        StartAmmoAttackInterval();
        RequestAmmoReload();
    }

    private void TickFlurry(float dt)
    {
        for (int i = _flurry.Count - 1; i >= 0; i--)
        {
            _flurry[i] -= dt;
            if (_flurry[i] > 0f) continue;
            _flurry.RemoveAt(i);
            _flurryStage++;
            // Only the last arm shoves: a shove gives the player 0.8 s of grace, which would
            // swallow every arm after it (KNOWLEDGE v0.12.3).
            SixArmFlurry flurry = N.Ba;
            float shove = _flurry.Count == 0 ? Units.Px(flurry.ShoveMps) : 0f;
            MeleeCone(Units.Px(flurry.RangeM), flurry.HalfAngleDeg, flurry.Damage, shove, false, 0f,
                cueAction: "ba.flurry", cueVariant: _flurryStage);
        }
    }

    /// <summary>How many hits the last flurry was made of (checks read it).</summary>
    public int LastFlurryHits => _flurryStage;

    // ── Wrath Fire ────────────────────────────────────────────────────────────

    protected override void HandleSkill1()
    {
        if (_fireCd > 0f) return;
        WrathFire fire = N.Skill1;
        _fireCd = ScaleCooldown(fire.CooldownSec);
        CueBus.Emit(this, "s1.wrath_fire", size: Units.Px(fire.ReachM), magnitude: fire.Damage);
        foreach (float direction in new[] { -1f, 1f })
        {
            var wave = new WrathFireWave { Name = "WrathFire", Numbers = fire.Wave };   // before AddChild: its _Ready sizes it
            GetParent().AddChild(wave);
            wave.GlobalPosition = new Vector2(GlobalPosition.X, Feet.Y);
            wave.Init(this, direction, Units.Px(fire.SpeedMps), Units.Px(fire.ReachM), fire.Damage, fire.OnFireStacks);
        }
    }

    // ── Vajra Throw ───────────────────────────────────────────────────────────

    protected override void HandleSkill2()
    {
        if (_vajraCd > 0f || VajraOut) return;
        VajraThrow toss = N.Skill2;
        _vajraCd = ScaleCooldown(toss.CooldownSec);
        CueBus.Emit(this, "s2.vajra", magnitude: toss.Damage, direction: FacingDirection);
        _vajra = new Vajra { Name = "Vajra", Numbers = toss.Vajra };   // before AddChild: its _Ready sizes it
        GetParent().AddChild(_vajra);
        _vajra.GlobalPosition = GlobalPosition + new Vector2(Facing * Units.Px(toss.ThrowAheadM), -Units.Px(toss.ThrowUpM));
        _vajra.Init(this, Facing, Units.Px(toss.SpeedMps), Units.Px(toss.ReachM), toss.Damage);
    }

    protected override void OnStandDown() => _flurry.Clear();

    // ── Brain ─────────────────────────────────────────────────────────────────

    protected override void BuildRules(BossRuleSet rules, VirtualPad pad)
    {
        AsuraNumbers n = N;
        // legs: close in to flurry range.
        rules.Add(new BossRule(BossBrain.Move, "close in", () => Senses.HasTarget && TargetMetres > n.Ba.RangeM * n.Brain.CloseInBeyondShare)
        {
            Each = () =>
            {
                WalkToward(pad, Senses.TargetPosition.X, Units.Px(n.Ba.RangeM * n.Brain.CloseInDeadZoneShare));
                FaceTarget(pad);
            },
        });
        rules.Add(new BossRule(BossBrain.Move, "stand", () => true)
        {
            Each = () =>
            {
                StopWalking(pad);
                FaceTarget(pad);
            },
        });

        // hands, most urgent first
        // Only when the kit would strike (v0.22.5): a refused press spends the dial's burst on nothing.
        rules.Add(new BossRule(BossBrain.Act, "six-arm flurry", () => TargetMetres <= n.Ba.RangeM && _flurry.Count == 0 && Ammo != null && Ammo.CanUse)
        {
            OnStart = () =>
            {
                FaceTarget(pad);
                pad.Tap(ControlAction.Attack);
            },
            Cooldown = n.Brain.FlurryRepeatSec,
            Busy = () => _flurry.Count > 0,   // the six arms' hits are the attack (FOES.gdd §8.4b, the measure)
        });
        rules.Add(new BossRule(BossBrain.Act, "vajra", () => _vajraCd <= 0f && !VajraOut && TargetMetres >= n.Brain.VajraBeyondM && TargetMetres <= n.Skill2.ReachM)
        {
            OnStart = () =>
            {
                FaceTarget(pad);
                pad.Tap(ControlAction.Skill2);
            },
            Cooldown = n.Brain.VajraRepeatSec,
        });
        rules.Add(new BossRule(BossBrain.Act, "wrath fire", () => _fireCd <= 0f && TargetMetres <= n.Skill1.ReachM && (TargetBody?.IsOnFloor() ?? false))
        {
            OnStart = () => pad.Tap(ControlAction.Skill1),
            Cooldown = n.Brain.WrathFireRepeatSec,
        });
    }
}
