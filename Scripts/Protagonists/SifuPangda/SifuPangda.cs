using Godot;
using Fableland.Data;
using Fableland.Run;

/// <summary>
/// Sifu Pangda — a two-stance tank. Fuhu is selected only while physically grounded;
/// Heli is selected in air and in SoftVolumes. See Docs/Sifu Pangda.gdd v1.1.
/// Presentation is driven from the generated idle, walk, jump, Fuhu palm, and
/// Fuhu kick sheets. States without an approved sheet deliberately fall back to
/// idle until their final art is available.
/// </summary>
public partial class SifuPangda : CharacterController
{
    public override string FeedbackId => "sifu_pangda";

    private enum PangdaState
    {
        Normal,
        FuhuPalmWindup,
        FuhuPalmRecovery,
        HeliDive,
        HeliDiveRecovery,
        FuhuShiftWindup,
        HeliShift,
        FuhuDrink,
    }

    [Export] public PackedScene BottleScene;

    private PangdaState _state;
    private float _stateTimer;
    private float _fuhuLungeTimer;
    private int _fuhuComboStage;
    private bool _drinkShieldGranted;
    private float _chiShield;
    private float _fuhuShiftCd;
    private float _heliShiftCd;
    private float _fuhuECd;
    private float _heliECd;
    private Vector2 _dashDirection = Vector2.Right;
    private float _dashDistanceRemaining;

    /// <summary>His file (T60, v0.16): <c>Data/Balance/Protagonists/SifuPangda.json</c>. A boss
    /// subclass overrides <see cref="NumbersPath"/>, and <see cref="ReadNumbers"/> when its file
    /// has sections of its own; the kit below then plays its numbers unchanged.</summary>
    protected override string NumbersPath => SifuPangdaNumbers.Path;
    protected virtual SifuPangdaNumbers ReadNumbers() => Balance.Load<SifuPangdaNumbers>(NumbersPath);
    private SifuPangdaNumbers _numbers;
    /// <summary>His numbers, read once through this instance (also before _Ready: the HUD may ask
    /// for a cooldown first).</summary>
    protected SifuPangdaNumbers N => _numbers ??= ReadNumbers();

    // Keep the movement threshold in authored metres/second, then convert at the
    // presentation edge like the other protagonist animation controllers.
    private const float WalkAnimationThresholdMps = 0.25f;

    public override float Shield => _chiShield;
    public override bool CanSwitchProtagonist => _state == PangdaState.Normal;
    public override bool CanUseHeldItem => _state == PangdaState.Normal;
    public override bool LocksPhysicalMotion => _state is PangdaState.HeliDive or PangdaState.HeliShift;
    public override (float Remaining, float Max) ShiftCooldown => IsOnFloor()
        ? (_fuhuShiftCd, ScaleCooldown(N.Skill1.Fuhu.CooldownSec)) : (_heliShiftCd, ScaleCooldown(N.Skill1.Heli.CooldownSec));
    public override (float Remaining, float Max) ESkillCooldown => IsOnFloor()
        ? (_fuhuECd, ScaleCooldown(N.Skill2.Fuhu.CooldownSec)) : (_heliECd, ScaleCooldown(N.Skill2.Heli.CooldownSec));

    public override void _Ready()
    {
        base._Ready();
        DamageDealt += OnDamageDealt;
    }

    public override void _ExitTree()
    {
        DamageDealt -= OnDamageDealt;
        base._ExitTree();
    }

    protected override void InitCharacter()
    {
        // His body (300 HP, 6.5 m/s, one jump) and his magazine: the base played them from his
        // file before this ran. The rest of his numbers are read through N as he uses them.
    }

    protected override void OnAmmoReloaded(int restored) => _fuhuComboStage = 0;

    public override void SaveCooldownsToState(ProtagonistState p)
    {
        if (p == null) return;
        p.ShiftCdRemaining = _fuhuShiftCd;
        p.ESkillCdRemaining = _fuhuECd;
        p.ShiftAltCdRemaining = _heliShiftCd;
        p.ESkillAltCdRemaining = _heliECd;
    }

    public override void LoadCooldownsFromState(ProtagonistState p)
    {
        if (p == null) return;
        _fuhuShiftCd = p.ShiftCdRemaining;
        _fuhuECd = p.ESkillCdRemaining;
        _heliShiftCd = p.ShiftAltCdRemaining;
        _heliECd = p.ESkillAltCdRemaining;
    }

    public override void ResetDebugCombatState()
    {
        base.ResetDebugCombatState();
        _state = PangdaState.Normal;
        _stateTimer = 0f;
        _fuhuLungeTimer = 0f;
        _fuhuComboStage = 0;
        _drinkShieldGranted = false;
        _chiShield = 0f;
        _fuhuShiftCd = _heliShiftCd = _fuhuECd = _heliECd = 0f;
        ControlsLocked = false;
        RestoreMovementVelocityState(Vector2.Zero, Vector2.Zero);
        NotifyHpChanged();
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (Dead)
        {
            SetChiShield(0f);
            return;
        }
        float worldDt = (float)delta;
        float actDt = GetActDelta(worldDt);
        TickCooldowns(actDt);
        TickState(actDt);
        TickChiShield(worldDt);
    }

    public override void _PhysicsProcess(double delta)
    {
        base._PhysicsProcess(delta);
        // The lunge, the dive and the dash move the body themselves; hit-stop holds them with
        // it, so a stopped palm keeps its full lunge (Feedback.gdd §4). The base counted the
        // stop for this tick already.
        if (HitStopHeld) return;
        float dt = GetActDelta((float)delta);

        if (_state == PangdaState.FuhuPalmRecovery && _fuhuLungeTimer > 0f)
        {
            SetIntentHorizontalVelocity(Facing * Units.Px(N.Ba.Fuhu.LungeM / N.Ba.Fuhu.LungeSec));
            _fuhuLungeTimer = Mathf.Max(0f, _fuhuLungeTimer - dt);
            if (_fuhuLungeTimer <= 0f) SetIntentHorizontalVelocity(0f);
        }

        if (_state == PangdaState.HeliDive) TickHeliDive(dt);
        else if (_state == PangdaState.HeliShift) TickHeliShift(dt);
    }

    protected override void HandleBA()
    {
        if (_state != PangdaState.Normal) return;
        if (IsOnFloor()) StartFuhuPalm();
        else StartHeliDive();
    }

    protected override void HandleSkill1()
    {
        if (_state != PangdaState.Normal) return;
        if (IsOnFloor()) StartFuhuShift();
        else StartHeliShift();
    }

    protected override void HandleSkill2()
    {
        if (_state != PangdaState.Normal) return;
        if (IsOnFloor()) StartFuhuDrink();
        else ThrowHeliBottle();
    }

    protected override void HandleSkillUlt()
    {
        // Deferred: the project-wide ultimate model owns Pangda's eventual implementation.
    }

    protected override float AbsorbDamage(float damage)
    {
        damage = base.AbsorbDamage(damage);
        if (_chiShield <= 0f || damage <= 0f) return damage;

        float absorbed = Mathf.Min(_chiShield, damage);
        _chiShield -= absorbed;
        NotifyHpChanged();
        return damage - absorbed;
    }

    private void TickCooldowns(float dt)
    {
        _fuhuShiftCd = Mathf.Max(0f, _fuhuShiftCd - dt);
        _heliShiftCd = Mathf.Max(0f, _heliShiftCd - dt);
        _fuhuECd = Mathf.Max(0f, _fuhuECd - dt);
        _heliECd = Mathf.Max(0f, _heliECd - dt);
    }

    private void TickState(float dt)
    {
        switch (_state)
        {
            case PangdaState.FuhuPalmWindup:
                _stateTimer -= dt;
                if (_stateTimer <= 0f)
                {
                    PerformFuhuPalm(); // NOTE(animation): palm impact event.
                    _state = PangdaState.FuhuPalmRecovery;
                    _stateTimer = N.Ba.Fuhu.RecoverySec;
                    _fuhuLungeTimer = N.Ba.Fuhu.LungeSec;
                }
                break;
            case PangdaState.FuhuPalmRecovery:
            case PangdaState.HeliDiveRecovery:
            case PangdaState.FuhuShiftWindup:
                _stateTimer -= dt;
                if (_stateTimer <= 0f)
                {
                    if (_state == PangdaState.FuhuShiftWindup) PerformFuhuKick(); // NOTE(animation): kick impact event.
                    _state = PangdaState.Normal;
                    ControlsLocked = false;
                }
                break;
            case PangdaState.FuhuDrink:
                _stateTimer -= dt;
                if (!_drinkShieldGranted && _stateTimer <= N.Skill2.Fuhu.DurationSec - N.Skill2.Fuhu.ShieldAtSec)
                {
                    _drinkShieldGranted = true;
                    SetChiShield(N.Passive.Chi.ShieldCap);
                }
                if (_stateTimer <= 0f) _state = PangdaState.Normal;
                break;
        }
    }

    private void TickChiShield(float worldDt)
    {
        if (_chiShield <= 0f || CombatInactivitySeconds < N.Passive.Chi.DecayAfterSec) return;
        SetChiShield(Mathf.Max(0f, _chiShield - N.Passive.Chi.DecayPerSec * worldDt));
    }

    private void OnDamageDealt(float dealt)
    {
        if (dealt <= 0f) return;
        SetChiShield(Mathf.Min(N.Passive.Chi.ShieldCap, _chiShield + dealt * N.Passive.Chi.ShieldPerDamageDealt));
    }

    private void SetChiShield(float value)
    {
        float clamped = Mathf.Clamp(value, 0f, N.Passive.Chi.ShieldCap);
        if (Mathf.IsEqualApprox(_chiShield, clamped)) return;
        _chiShield = clamped;
        NotifyHpChanged();
    }

    private void StartFuhuPalm()
    {
        if (!TryConsumeAmmo()) return;
        _fuhuComboStage = (_fuhuComboStage + 1) % N.Ba.Fuhu.Stacks;
        StartAmmoAttackInterval();
        RequestAmmoReload();
        _state = PangdaState.FuhuPalmWindup;
        _stateTimer = N.Ba.Fuhu.WindupSec;
        ControlsLocked = true;
        PlayAnim("fuhu_palm", restart: true);
    }

    private void PerformFuhuPalm()
    {
        Vector2 center = GlobalPosition + new Vector2(Facing * Units.Px(N.Ba.Fuhu.WidthM * 0.5f), 0f);
        HitAxisAlignedRect(center, N.Ba.Fuhu.WidthM, N.Ba.Fuhu.HeightM,
            N.Ba.Fuhu.Damage, Vector2.Zero, N.Ba.Fuhu.StunSec);
        ShakeCamera(0.28f);
    }

    private void StartHeliDive()
    {
        _state = PangdaState.HeliDive;
        ControlsLocked = true;
        RestoreMovementVelocityState(Vector2.Zero, Vector2.Zero);
    }

    private void TickHeliDive(float dt)
    {
        Velocity = Vector2.Down * Units.Px(N.Ba.Heli.SpeedMps);
        MoveAndSlide();
        if (!IsOnFloor()) return;

        // The box hangs from his centre to his feet, as the debug range draws it.
        Vector2 impactCenter = GlobalPosition + new Vector2(0f, Units.Px(N.Ba.Heli.ImpactHeightM * 0.5f));
        HitAxisAlignedRect(impactCenter, N.Ba.Heli.ImpactWidthM, N.Ba.Heli.ImpactHeightM,
            N.Ba.Heli.Damage, Vector2.Up * Units.Px(N.Ba.Heli.KnockupMps), N.Ba.Heli.StunSec);
        ShakeCamera(0.45f);
        RestoreMovementVelocityState(Vector2.Zero, Vector2.Zero);
        Velocity = Vector2.Zero;
        _state = PangdaState.HeliDiveRecovery;
        _stateTimer = N.Ba.Heli.RecoverySec;
    }

    private void StartFuhuShift()
    {
        if (_fuhuShiftCd > 0f) return;
        _fuhuShiftCd = ScaleCooldown(N.Skill1.Fuhu.CooldownSec);
        _state = PangdaState.FuhuShiftWindup;
        _stateTimer = N.Skill1.Fuhu.WindupSec;
        ControlsLocked = true;
        PlayAnim("fuhu_kick", restart: true);
    }

    private void PerformFuhuKick()
    {
        float width = N.Skill1.Fuhu.WidthM;
        float height = N.Skill1.Fuhu.HeightM;
        Vector2 center = GlobalPosition + new Vector2(Facing * Units.Px(width * 0.5f),
            -Units.Px((height - Units.PlayerHeightM) * 0.5f));
        Vector2 push = new Vector2(Facing * Units.Px(N.Skill1.Fuhu.KnockbackMps), 0f);
        HitAxisAlignedRect(center, width, height, N.Skill1.Fuhu.Damage, push, N.Skill1.Fuhu.StunSec);
        ShakeCamera(0.42f);
    }

    private void StartHeliShift()
    {
        if (_heliShiftCd > 0f) return;
        _heliShiftCd = ScaleCooldown(N.Skill1.Heli.CooldownSec);
        Vector2 aim = Controls.AimPoint(this) - GlobalPosition;
        _dashDirection = aim.LengthSquared() > 0.01f ? aim.Normalized() : new Vector2(Facing, 0f);
        _dashDistanceRemaining = Units.Px(N.Skill1.Heli.DistanceM);
        _state = PangdaState.HeliShift;
        ControlsLocked = true;
        RestoreMovementVelocityState(Vector2.Zero, Vector2.Zero);
    }

    private void TickHeliShift(float dt)
    {
        if (HasFoeInLeadingDashBox())
        {
            ResolveHeliShift();
            return;
        }

        float travel = Units.Px(N.Skill1.Heli.SpeedMps) * dt;
        Velocity = _dashDirection * Units.Px(N.Skill1.Heli.SpeedMps);
        MoveAndSlide();
        _dashDistanceRemaining -= travel;
        if (IsOnFloor() || IsOnWall() || IsOnCeiling() || _dashDistanceRemaining <= 0f || HasFoeInLeadingDashBox())
            ResolveHeliShift();
    }

    private bool HasFoeInLeadingDashBox()
    {
        float size = N.Skill1.Heli.CheckBoxM;
        Vector2 center = GlobalPosition + _dashDirection * Units.Px(size * 0.5f);
        return AnyFoeInOrientedRect(center, size, size, _dashDirection);
    }

    private void ResolveHeliShift()
    {
        if (_state != PangdaState.HeliShift) return;
        HitAxisAlignedRect(GlobalPosition, N.Skill1.Heli.ImpactBoxM, N.Skill1.Heli.ImpactBoxM,
            N.Skill1.Heli.Damage, _dashDirection * Units.Px(N.Skill1.Heli.KnockbackMps), 0f);
        ShakeCamera(0.38f);
        RestoreMovementVelocityState(Vector2.Zero, Vector2.Zero);
        Velocity = Vector2.Zero;
        _state = PangdaState.Normal;
        ControlsLocked = false;
    }

    private void StartFuhuDrink()
    {
        if (_fuhuECd > 0f) return;
        _fuhuECd = ScaleCooldown(N.Skill2.Fuhu.CooldownSec);
        _state = PangdaState.FuhuDrink;
        _stateTimer = N.Skill2.Fuhu.DurationSec;
        _drinkShieldGranted = false;
        ApplyMovePenalty(N.Skill2.Fuhu.MoveMult, N.Skill2.Fuhu.DurationSec);
    }

    private void ThrowHeliBottle()
    {
        if (_heliECd > 0f || BottleScene == null || GetParent() == null) return;
        _heliECd = ScaleCooldown(N.Skill2.Heli.CooldownSec);
        Vector2 origin = FirePoint != null ? FirePoint.GlobalPosition : GlobalPosition;
        Vector2 aim = Controls.AimPoint(this) - origin;
        Vector2 direction = aim.LengthSquared() > 0.01f ? aim.Normalized() : new Vector2(Facing, 0f);
        PangdaBottle bottle = BottleScene.Instantiate<PangdaBottle>();
        GetParent().AddChild(bottle);
        bottle.GlobalPosition = origin;
        bottle.Init(this, direction, N.Skill2.Heli.SpeedMps, N.Skill2.Heli.LifetimeSec, N.Skill2.Heli.RadiusM,
            N.Skill2.Heli.Damage * DamageDealtMultiplier, N.Skill2.Heli.TrappedSec);
    }

    private void HitAxisAlignedRect(Vector2 center, float widthM, float heightM, float damage,
        Vector2 knockback, float stun)
    {
        float halfW = Units.Px(widthM * 0.5f);
        float halfH = Units.Px(heightM * 0.5f);
        foreach (ICombatTarget foe in CombatTargets.HostileTo(GetTree(), Side))
        {
            Vector2 delta = foe.GlobalPosition - center;
            if (Mathf.Abs(delta.X) > halfW + foe.HitRadius || Mathf.Abs(delta.Y) > halfH + foe.HitRadius) continue;
            float dealt = foe.TakeHit(new HitInfo(damage * DamageDealtMultiplier, knockback, stun), GlobalPosition);
            ReportMeleeDamageDealt(foe, dealt);   // his palm, kick, dive and dash are melee blows
        }
    }

    private bool AnyFoeInOrientedRect(Vector2 center, float widthM, float heightM, Vector2 forward)
    {
        float halfW = Units.Px(widthM * 0.5f);
        float halfH = Units.Px(heightM * 0.5f);
        Vector2 perpendicular = new(-forward.Y, forward.X);
        foreach (ICombatTarget foe in CombatTargets.HostileTo(GetTree(), Side))
        {
            Vector2 delta = foe.GlobalPosition - center;
            if (Mathf.Abs(delta.Dot(forward)) <= halfW + foe.HitRadius
                && Mathf.Abs(delta.Dot(perpendicular)) <= halfH + foe.HitRadius)
                return true;
        }
        return false;
    }

    // ── Animation automata ───────────────────────────────────────────────
    protected override void UpdateAnimator(float dt)
    {
        // No death/hurt sheet has been approved yet, so death intentionally uses
        // idle as the safe presentation fallback too.
        if (Dead) { PlayAnim("idle"); return; }

        switch (_state)
        {
            case PangdaState.FuhuPalmWindup:
            case PangdaState.FuhuPalmRecovery:
                PlayAnim("fuhu_palm");
                return;
            case PangdaState.FuhuShiftWindup:
                PlayAnim("fuhu_kick");
                return;

            // No final sheets yet for either Heli action, Drink, or Bottle Throw.
            // Do not repurpose the raw source sheets; idle keeps these states readable
            // without promoting unfinished art into the runtime.
            case PangdaState.HeliDive:
            case PangdaState.HeliDiveRecovery:
            case PangdaState.HeliShift:
            case PangdaState.FuhuDrink:
                PlayAnim("idle");
                return;
        }

        if (!IsOnFloor())
        {
            // A completed jump clip holds its final frame until Pangda lands rather
            // than restarting each process frame while he remains airborne.
            if (LastAnim != "jump" || (Anim?.IsPlaying() ?? false)) PlayAnim("jump");
            return;
        }

        if (Mathf.Abs(Velocity.X) > Units.Px(WalkAnimationThresholdMps)) PlayAnim("walk");
        else PlayAnim("idle");
    }

    protected override void DrawDebug()
    {
        Color fuhuPalm = new(0.95f, 0.72f, 0.2f, 0.7f);
        Color fuhuKick = new(0.95f, 0.35f, 0.18f,
            _state == PangdaState.FuhuShiftWindup ? 0.95f : 0.48f);
        Color heli = new(0.35f, 0.8f, 0.95f, 0.7f);
        if (IsOnFloor())
        {
            float palmWidth = Units.Px(N.Ba.Fuhu.WidthM);
            float palmStartX = Facing > 0f ? 0f : -palmWidth;
            DrawRect(new Rect2(new Vector2(palmStartX, -Units.Px(N.Ba.Fuhu.HeightM * 0.5f)),
                new Vector2(palmWidth, Units.Px(N.Ba.Fuhu.HeightM))), fuhuPalm, false, 2f);

            // Fuhu Shift is intentionally much wider/taller than the palm. Its bottom
            // aligns with Pangda's feet, matching PerformFuhuKick's centre calculation.
            float kickWidth = Units.Px(N.Skill1.Fuhu.WidthM);
            float kickHeight = Units.Px(N.Skill1.Fuhu.HeightM);
            float kickStartX = Facing > 0f ? 0f : -kickWidth;
            float kickTop = Units.Px(Units.PlayerHeightM * 0.5f - N.Skill1.Fuhu.HeightM);
            DrawRect(new Rect2(new Vector2(kickStartX, kickTop), new Vector2(kickWidth, kickHeight)),
                fuhuKick, false, _state == PangdaState.FuhuShiftWindup ? 4f : 2f);
        }
        else
        {
            // Falling Crane's knock-up lands in this 4 m × 1 m rectangle at the feet.
            // Draw it while airborne so a player can line up the landing before committing;
            // the bright outline identifies an already-active dive.
            float impactWidth = Units.Px(N.Ba.Heli.ImpactWidthM);
            float impactHeight = Units.Px(N.Ba.Heli.ImpactHeightM);
            Color diveImpact = new(0.48f, 0.92f, 1f,
                _state == PangdaState.HeliDive ? 0.95f : 0.48f);
            DrawRect(new Rect2(new Vector2(-impactWidth * 0.5f, 0f), new Vector2(impactWidth, impactHeight)),
                diveImpact, false, _state == PangdaState.HeliDive ? 4f : 2f);

            float half = Units.Px(N.Skill1.Heli.CheckBoxM * 0.5f);
            DrawRect(new Rect2(_dashDirection * half - new Vector2(half, half), new Vector2(half * 2f, half * 2f)), heli, false, Units.ViewPx(2f));
        }
    }
}
