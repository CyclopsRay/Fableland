using Godot;
using System.Collections.Generic;
using System.Threading.Tasks;
using Fableland.Data;
using Fableland.Run;

/// <summary>
/// Pomegraknight — Skirmisher. Port of the Unity character. Sprite animations
/// are wired via <see cref="UpdateAnimator"/> and the AnimationLibrary baked into
/// Pomegraknight.tscn; BA/seed damage still fires inline (see the
/// NOTE(animation) comment in HandleBA) rather than off an AnimationPlayer
/// call-method track — a later pass can move it.
///
/// PASSIVE  Pomegranate Shell — immune to burn DoT. While burning: combo deals
///          1.5x and E fires burning seeds.
/// BA       3-stage melee combo (15/15/30), magazine 3, 0.25s between stages,
///          0.75s reload. 80 cone, 4m range, knockback + 30% move penalty 0.4s.
/// SHIFT    Blush (10s CD) — self-ignite 5s (activates passive) + a 3s Fire
///          Tornado charge; the next BA in that window spawns a 2.5s spin AoE. She walks
///          and jumps through the spin as she does anywhere else (v0.15).
/// E        Pome Seed Eruption (9s CD) — 3 waves (6/8/10) of gravity seeds in a
///          70-110 world cone at 18.2 m/s (they rise 5.5 m); 30 first hit / 6 subsequent per
///          wave per target. Burning seeds that land on a floor light a fire patch (v0.15).
/// TAB-IN   Pomegranate Drop (v0.15) — she arrives burning (3 s) in a 3 m burst of fire.
/// Q        Pome Grenade (v0.15, a PROPOSAL for the owner) — with a full ring she bursts like
///          a ripe pomegranate: 80 in 5 m, Burning, a 16-seed burning fan, herself alight 6 s.
///
/// Debug: BA cone, E launch cone, and Fire Tornado box are drawn as range lines
/// (toggle with ShowDebugRanges).
///
/// FEEDBACK — THE REFERENCE KIT (<c>Docs/Feedback.gdd</c> §6, 20-ENGINEERING §4): every
/// moment of this kit raises a cue with the numbers the attack itself uses, and every hit
/// names itself. Copy this file's pattern when wiring another kit:
///   ba.swing #1–3 (size = the cone's reach, tag "burning")      hits: From(this, "ba", stage)
///   s1.cast                                                      Blush
///   s1.tornado  loop (extents = the box) + s1.tornado.tick       hits: FromRanged(this, "s1.tornado")
///   s2.cast, then s2.wave #1–3 (magnitude = seeds in the fan)    seeds: FromRanged(owner, "s2.seed")
///   s2.seed.expire, at a seed that died on terrain               (raised by PomeSeed)
///   s2.patch  loop, a burning seed's fire on the ground           (raised by PomeFirePatch)
///   switch.land (size = radius) — the Tab-in burst               hits: FromRanged(this, "switch.land")
///   ult.cast (size = radius, magnitude = damage)                 hits: "ult.burst", seeds "ult.seed"
/// </summary>
public partial class Pomegraknight : CharacterController
{
    public override string FeedbackId => "pomegraknight";

    // Her numbers live in Data/Balance/Protagonists/Pomegraknight.json (v0.16, T60): read through
    // N where she uses them, metres and seconds turned into pixels at the use. A boss of her kit
    // would override NumbersPath (and ReadNumbers, for its own type) and play this same code.
    protected override string NumbersPath => PomegraknightNumbers.Path;
    protected virtual PomegraknightNumbers ReadNumbers() => Balance.Load<PomegraknightNumbers>(NumbersPath);
    private PomegraknightNumbers _numbers;
    /// <summary>Her numbers (lazy: the HUD may ask a cooldown before _Ready).</summary>
    protected PomegraknightNumbers N => _numbers ??= ReadNumbers();

    [Export] public PackedScene PomeSeedScene;

    // Read-outs for the checks (FeedbackCheck), in world pixels and seconds: views of N, not homes.
    public float SlashRange => Units.Px(N.Ba.RangeM);
    public float TornadoHalfW => Units.Px(N.Skill1.Tornado.HalfWidthM);
    public float TornadoHalfH => Units.Px(N.Skill1.Tornado.HalfHeightM);
    public float TornadoDuration => N.Skill1.Tornado.DurationSec;

    // How far the debug ranges draw E's launch cone: a picture, not a hitbox (T60 §1).
    private const float EDrawRangeM = 6.25f;

    // Animation automata (mirror of the Unity "Pomegraknight 1" animator, minus
    // the states we deliberately don't drive — see UpdateAnimator below).
    //
    // One-shot clips: once triggered, they play to completion and are not
    // interrupted by the idle/walk/jump fallback while still IsPlaying(). "dead"
    // and "jump" are NOT in this set — they're state-held instead (PlayAnim's
    // same-name guard keeps them from restarting, and the sprite just holds
    // their final frame once the non-looping clip runs out).
    //
    // "stun" and "levelup" are authored in the library (Deliverable 1) but are
    // NOT driven here: stun because CharacterController plays it, looping, for a
    // stun that lasts (the stun rule, CharacterController.StunClip), and levelup
    // because in-run leveling was dropped in v0.3.7 (see KNOWLEDGE/GDD history) —
    // there is no trigger left to fire it from.
    private static readonly HashSet<string> OneShots = new()
    {
        "slash1", "slash2", "slash3",
        "slash1_burning", "slash2_burning", "slash3_burning",
        "ignite", "erupt", "levelup",
    };

    // Unity used Speed > 0.1 (m/s) as the walk threshold; derive the equivalent
    // in px/s from Units rather than hardcoding a raw pixel constant.
    private const float WalkSpeedThresholdMps = 0.25f;

    private int _comboStage;
    private float _baTelegraph;

    private float _blushCd;
    private float _tornadoCharge;
    private float _tornadoActive;
    private float _tornadoTickTimer;
    private int _tornadoTicks;
    private int _eruptionWave;

    private float _eCd;
    private float _eTelegraph;
    private float _burstTelegraph;      // the landing's / the ult's ring, drawn for a moment
    private float _burstTelegraphRadius;

    // While she spins her body draws over the effects layer (v0.15). The box's field mark is a
    // Critical loop, drawn at z 30 over every body, and its wash hid the owner's spin clip, which
    // is now the tornado's picture; 31 puts the spinning fruit in front of its own wind. Her
    // sprite's z is hers alone (Feedback: the body's other visual properties have their owners).
    private const int SpinOverEffectsZ = 31;
    private int _restZ;

    // The three parts of the spin's clip (the owner's Rika take, v0.15): read from the library.
    private float _tornadoInSeconds = 0.4f;
    private float _tornadoOutSeconds = 1f / 3f;

    // HUD skill-icon cooldowns: Shift = Blush, E = Pome Seed Eruption.
    public override (float Remaining, float Max) ShiftCooldown => (_blushCd, ScaleCooldown(N.Skill1.CooldownSec));
    public override (float Remaining, float Max) ESkillCooldown => (_eCd, ScaleCooldown(N.Skill2.CooldownSec));

    protected override void InitCharacter()
    {
        // Her body (200 HP, one jump) and her magazine: the base played them from her file
        // before this ran (v0.16).
        BurnImmune = true;            // Pomegranate Shell
        _tornadoInSeconds = ClipSeconds("tornado_in", _tornadoInSeconds);
        _tornadoOutSeconds = ClipSeconds("tornado_out", _tornadoOutSeconds);
    }

    private float ClipSeconds(string clip, float fallback) =>
        Anim != null && Anim.HasAnimation(clip) ? (float)Anim.GetAnimation(clip).Length : fallback;

    protected override void OnAmmoReloaded(int restored) => _comboStage = 0;

    // Background-CD persistence (NODES §3.3): save/load per-skill cooldown remaining
    // so benched protagonists' cooldowns tick down at the reduced rate.
    public override void SaveCooldownsToState(ProtagonistState p)
    {
        if (p == null) return;
        p.ShiftCdRemaining = _blushCd;
        p.ESkillCdRemaining = _eCd;
    }

    public override void LoadCooldownsFromState(ProtagonistState p)
    {
        if (p == null) return;
        _blushCd = p.ShiftCdRemaining;
        _eCd = p.ESkillCdRemaining;
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        TickTimers((float)delta);
        UpdateTornado((float)delta);
    }

    private void TickTimers(float dt)
    {
        if (_blushCd > 0f) _blushCd -= dt;
        if (_eCd > 0f) _eCd -= dt;
        if (_baTelegraph > 0f) _baTelegraph -= dt;
        if (_eTelegraph > 0f) _eTelegraph -= dt;
        if (_burstTelegraph > 0f) _burstTelegraph -= dt;
        if (_tornadoCharge > 0f) _tornadoCharge -= dt;
    }

    // ── BA ────────────────────────────────────────────────────────────────
    protected override void HandleBA()
    {
        // Mid-spin her sword IS the tornado: a press does nothing and costs nothing (v0.15).
        if (_tornadoActive > 0f) return;
        if (!TryConsumeAmmo()) return;

        // Within Blush's window the press is the Fire Tornado INSTEAD of Slash 1: it costs the
        // ammo and counts as the combo's first stage (Pomegraknight.gdd; audit v0.11.1 #15).
        if (_tornadoCharge > 0f)
        {
            _tornadoCharge = 0f;
            _comboStage = 1;
            StartAmmoAttackInterval();
            RequestAmmoReload();
            ActivateTornado();
            return;
        }

        float mult = IsBurning ? N.Statuses.Burning.ComboMult : 1f;   // passive
        float[] stages = N.Ba.StageDamage;
        float dmg = stages[_comboStage % stages.Length] * mult;
        int stage = (_comboStage % 3) + 1;             // captured before _comboStage++ below

        // The swing, whether or not it lands: the cone's real reach and half-angle, which
        // way, which stage.
        CueBus.Emit(this, "ba.swing", variant: stage, size: SlashRange, magnitude: dmg,
            direction: FacingDirection, tag: IsBurning ? "burning" : null,
            extents: CueShapes.Cone(SlashRange, N.Ba.HalfAngleDeg));

        // NOTE(animation): with call-method tracks, move this MeleeCone call onto
        // the Slash clip's damage-event frame instead of firing it immediately here.
        MeleeCone(SlashRange, N.Ba.HalfAngleDeg, dmg, Units.Px(N.Ba.KnockbackMps), applyBurn: false, 0f,
            cueAction: "ba", cueVariant: stage);
        PlayAnim($"slash{stage}" + (IsBurning ? "_burning" : ""), restart: true);

        ApplyMovePenalty(N.Ba.SwingSlowMult, N.Ba.SwingSlowSec);
        _baTelegraph = 0.15f;
        _comboStage++;
        StartAmmoAttackInterval();
        RequestAmmoReload();
    }

    // ── Blush + Fire Tornado ───────────────────────────────────────────────
    protected override void HandleSkill1()
    {
        if (_blushCd > 0f) return;
        SetBurning(N.Skill1.BurnSec);      // ignites passive (no self-damage; immune)
        _tornadoCharge = N.Skill1.Tornado.WindowSec;
        _blushCd = ScaleCooldown(N.Skill1.CooldownSec);
        if (_tornadoActive <= 0f) PlayAnim("ignite", restart: true);   // the spin keeps the body
        CueBus.Emit(this, "s1.cast", magnitude: N.Skill1.BurnSec);
    }

    private void ActivateTornado()
    {
        // A re-cast while one is spinning restarts it; the loop is only started once.
        if (_tornadoActive <= 0f)
        {
            CueBus.Start(this, "s1.tornado", size: TornadoHalfW, magnitude: TornadoDuration,
                extents: new Vector2(TornadoHalfW, TornadoHalfH));
            _restZ = Sprite.ZIndex;
            Sprite.ZIndex = SpinOverEffectsZ;
        }
        _tornadoActive = TornadoDuration;
        _tornadoTickTimer = 0f;            // tick on the next frame
        _tornadoTicks = 0;
        SetDefenseSource("FireTornado", N.Skill1.Tornado.Defense);
        // v0.15 (the owner: "she should be able to move when using that skill, or jump, just
        // like normal"): no lock. She walks, jumps and turns as anywhere else and the box goes
        // with her; her BA is ignored until the spin ends, E and Shift still go. Until v0.14 she
        // spun in place, ControlsLocked for the 2.5 s.
        PlayAnim("tornado_in", restart: true);
    }

    private void EndTornado()
    {
        _tornadoActive = 0f;
        Sprite.ZIndex = _restZ;
        ClearDefenseSource("FireTornado");
        CueBus.Stop(this, "s1.tornado");
    }

    /// <summary>True while the Fire Tornado spins (checks read it).</summary>
    public bool TornadoSpinning => _tornadoActive > 0f;

    /// <summary>Blush's window: the seconds left in which her next BA is the Fire Tornado, 0 when shut
    /// (her boss's brain and the checks read it; a view, not a home).</summary>
    public float TornadoWindowLeft => Mathf.Max(0f, _tornadoCharge);

    public override void _ExitTree()
    {
        // Switched out (Tab) or the scene ended mid-spin: a loop is always stopped by name.
        if (_tornadoActive > 0f) CueBus.Stop(this, "s1.tornado");
        base._ExitTree();
    }

    private void UpdateTornado(float dt)
    {
        if (_tornadoActive <= 0f) return;
        if (Dead) { EndTornado(); return; }   // a respawn must not wake up spinning
        _tornadoActive -= dt;
        _tornadoTickTimer -= dt;
        if (_tornadoTickTimer <= 0f)
        {
            _tornadoTickTimer = N.Skill1.Tornado.TickSec;
            TornadoHit();
        }
        if (_tornadoActive <= 0f) EndTornado();
    }

    private void TornadoHit()
    {
        Vector2 origin = GlobalPosition;
        _tornadoTicks++;
        CueBus.Emit(this, "s1.tornado.tick", variant: _tornadoTicks, size: TornadoHalfW,
            magnitude: N.Skill1.Tornado.Damage, extents: new Vector2(TornadoHalfW, TornadoHalfH));
        foreach (ICombatTarget e in CombatTargets.HostileTo(GetTree(), Side))
        {
            Vector2 to = e.GlobalPosition - origin;
            if (Mathf.Abs(to.X) > TornadoHalfW || Mathf.Abs(to.Y) > TornadoHalfH) continue;
            Vector2 push = (to.LengthSquared() > 0.01f ? to.Normalized() : Vector2.Up) * Units.Px(N.Skill1.Tornado.PushMps);
            // A field's tick: ranged, so the victim is held and she never is. Named Light —
            // a tick stays a light hit however far a buff pushes its damage.
            float dealt = e.TakeHit(new HitInfo(N.Skill1.Tornado.Damage * DamageDealtMultiplier, push)
                .FromRanged(this, "s1.tornado", _tornadoTicks, HitWeight.Light), origin);
            ReportDamageDealt(dealt);
            // No burn on its targets: the GDD's tornado deals its 75 and nothing more (#15).
        }
    }

    // ── Pome Seed Eruption ────────────────────────────────────────────────
    protected override void HandleSkill2()
    {
        if (_eCd > 0f || PomeSeedScene == null) return;
        _eCd = ScaleCooldown(N.Skill2.CooldownSec);
        _eTelegraph = 2.6f;
        // Erupt is a 1s idle-frame hold — Unity's erupt clip was empty (showed
        // the default sprite), so this is a faithful port, not a placeholder. Thrown from inside
        // the Fire Tornado, the seeds fly out of the spin, which keeps the body (v0.15).
        if (_tornadoActive <= 0f) PlayAnim("erupt", restart: true);
        _eruptionWave = 0;
        CueBus.Emit(this, "s2.cast", magnitude: N.Skill2.SeedsPerWave.Length, direction: Vector2.Up,
            tag: IsBurning ? "burning" : null);
        _ = FireEruption();
    }

    private async Task FireEruption()
    {
        // The waves, each after its gap (0, 1 and 2.5 s from the press today).
        int[] waves = N.Skill2.SeedsPerWave;
        for (int i = 0; i < waves.Length; i++)
        {
            if (i > 0 && !await WaitAlive(N.Skill2.WaveGapsSec[i - 1])) return;
            SpawnSeedWave(waves[i]);
        }
    }

    private async Task<bool> WaitAlive(float seconds)
    {
        await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);
        return IsInstanceValid(this) && IsInsideTree();
    }

    private void SpawnSeedWave(int count)
    {
        bool burning = IsBurning;                  // passive → burning seeds
        Vector2 origin = SeedOrigin;

        // One cue for the whole fan — never one per seed (T40 §2).
        _eruptionWave++;
        CueBus.Emit(this, "s2.wave", variant: _eruptionWave, magnitude: count,
            direction: Vector2.Up, tag: burning ? "burning" : null, at: origin);
        SpawnSeedFan(count, N.Skill2.ConeMinDeg, N.Skill2.ConeMaxDeg, burning, "s2.seed");
    }

    private Vector2 SeedOrigin => FirePoint != null ? FirePoint.GlobalPosition
                                                    : GlobalPosition + new Vector2(0f, -Units.Px(0.625f));

    /// <summary>A fan of seeds from the fire point, evenly over [min, max]° (world-space, CCW
    /// from +X, Y up), sharing one hit registry: the first to strike a target deals 30, the
    /// rest 6. E's waves and the ult's burst both throw them.</summary>
    private void SpawnSeedFan(int count, float minDeg, float maxDeg, bool burning, string cueAction)
    {
        if (PomeSeedScene == null || GetParent() == null) return;
        var waveHits = new HashSet<ulong>();       // shared: the first hit deals firstHitDamage, the rest laterHitDamage
        Vector2 origin = SeedOrigin;
        Node container = GetParent();
        for (int i = 0; i < count; i++)
        {
            float t = count > 1 ? (i + 0.5f) / count : 0.5f;
            float deg = Mathf.Lerp(minDeg, maxDeg, t);
            float rad = Mathf.DegToRad(deg);
            // World cone is CCW-from-+X with Y up; Godot Y is down, so negate sin.
            Vector2 vel = new Vector2(Mathf.Cos(rad), -Mathf.Sin(rad)) * Units.Px(N.Skill2.SpeedMps);

            var seed = PomeSeedScene.Instantiate<PomeSeed>();
            container.AddChild(seed);
            seed.GlobalPosition = origin;
            seed.Init(vel, waveHits, burning, DamageDealtMultiplier, this, cueAction, N);
        }
    }

    // ── Pomegranate Drop — the Tab-in landing effect (v0.15) ──────────────
    /// <summary>
    /// She arrives hot: Burning for arrival.selfBurnSec (her passive on — the 1.5×
    /// combo, burning seeds) in a burst of fire arrival.radiusM round her: 20, a
    /// 4 m/s shove outward and Burning on every hostile it catches. Deferred to the end of the
    /// frame: the arena hydrates her from the run right after this hook (HP, cooldowns, the
    /// ring), and the burst's ult charge must land after that, not under it.
    /// </summary>
    protected override void OnSwitchedIn() => Callable.From(LandingBurst).CallDeferred();

    private void LandingBurst()
    {
        if (!IsInstanceValid(this) || !IsInsideTree() || Dead) return;
        PomeBurst a = N.Arrival;
        SetBurning(a.SelfBurnSec);
        CueBus.Emit(this, "switch.land", size: Units.Px(a.RadiusM), magnitude: a.Damage, direction: Vector2.Up);
        FireBurst("switch.land", a, HitWeight.Medium);
        ShowBurst(Units.Px(a.RadiusM));
    }

    /// <summary>A ring of fire from her centre: every hostile whose hit circle the circle
    /// touches takes <paramref name="damage"/> (her ATK and buffs apply), a shove out and a
    /// little up, and Burning. A field's hit: ranged, so she is never held for it.</summary>
    private int FireBurst(string action, PomeBurst burst, HitWeight weight)
    {
        float radius = Units.Px(burst.RadiusM), push = Units.Px(burst.PushMps);
        float damage = burst.Damage, burn = burst.BurnSec;
        Vector2 origin = GlobalPosition;
        int struck = 0;
        foreach (ICombatTarget e in CombatTargets.HostileTo(GetTree(), Side))
        {
            Vector2 to = e.GlobalPosition - origin;
            if (to.Length() > radius + e.HitRadius) continue;
            Vector2 dir = to.LengthSquared() > 1f ? to.Normalized() : Vector2.Up;
            Vector2 knock = (dir + new Vector2(0f, -burst.LiftShare)).Normalized() * push;
            float dealt = e.TakeHit(new HitInfo(damage * DamageDealtMultiplier, knock)
                .FromRanged(this, action, 0, weight), origin);
            ReportDamageDealt(dealt);
            if (burn > 0f) e.SetBurning(burn);
            struck++;
        }
        return struck;
    }

    private void ShowBurst(float radius)
    {
        _burstTelegraph = 0.35f;
        _burstTelegraphRadius = radius;
    }

    // ── Pome Grenade — the ultimate (v0.15, a PROPOSAL: Pomegraknight.gdd) ─
    /// <summary>
    /// "Grenade" is the pomegranate's own word. With a full ring she bursts like a ripe one:
    /// ult.damage in ult.radiusM, an 8 m/s shove and
    /// ult.burnSec of Burning on every hostile caught; ult.seeds
    /// burning seeds fly out over 20-160° (each lights a fire patch where it lands); and she is
    /// alight for ult.selfBurnSec. The whole ring is spent. Self-contained: no other
    /// system knows of it.
    /// </summary>
    protected override void HandleSkillUlt()
    {
        if (UltCharge < MaxUltCharge || Dead || GetParent() == null) return;
        DrainUltCharge(UltCharge);
        PomeUlt u = N.Ult;
        SetBurning(u.SelfBurnSec);
        if (_tornadoActive <= 0f) PlayAnim("ignite", restart: true);   // NOTE(animation): a burst clip
        CueBus.Emit(this, "ult.cast", size: Units.Px(u.RadiusM), magnitude: u.Damage, direction: Vector2.Up);
        FireBurst("ult.burst", u, HitWeight.Massive);
        SpawnSeedFan(u.Seeds, u.ConeMinDeg, u.ConeMaxDeg, burning: true, "ult.seed");
        ShowBurst(Units.Px(u.RadiusM));
    }

    // ── Animation automata ───────────────────────────────────────────────
    // Mirror of the Unity "Pomegraknight 1" animator. Runs only while not
    // stunned: through a stun CharacterController holds the frame on show, or
    // loops his "stun" clip for a stun that lasts, and this picks the clip
    // again when the stun ends (he has no hurt clip, so that is his recovery).
    protected override void UpdateAnimator(float dt)
    {
        if (Dead) { PlayAnim("dead"); return; }              // holds last frame when done

        // The Fire Tornado is the whole body for its 2.5 s, walking, jumping or standing (v0.15):
        // the owner's take cut in three — the sword drawn and the wind-up, the burning
        // pomegranate spinning, and the spin falling away into embers over its last third of a
        // second (after its last tick). Ahead of the one-shot latch, so the Blush roar still
        // playing when it starts gives way at once. Each part is asked for once: a clip that
        // does not loop is not restarted because it ended a frame early (KNOWLEDGE v0.12.17).
        if (_tornadoActive > 0f)
        {
            float elapsed = TornadoDuration - _tornadoActive;
            string part = _tornadoActive <= _tornadoOutSeconds ? "tornado_out"
                        : elapsed < _tornadoInSeconds ? "tornado_in" : "tornado_loop";
            if (LastAnim != part) PlayAnim(part);
            return;
        }

        // A latched one-shot (slash/ignite/erupt) keeps playing to completion
        // before the state machine falls back to movement/idle.
        if (OneShots.Contains(LastAnim) && Anim != null && Anim.IsPlaying()) return;

        if (!IsOnFloor()) { PlayAnim("jump"); return; }             // non-loop; holds last frame airborne

        float walkEpsilon = Units.Px(WalkSpeedThresholdMps);        // ~8 px/s
        if (Mathf.Abs(Velocity.X) > walkEpsilon) PlayAnim("walk");
        else PlayAnim("idle");
    }

    // ── Range telegraphs ──────────────────────────────────────────────────
    protected override void DrawDebug()
    {
        // BA cone (brightens during the active swing window).
        float faceAng = Facing > 0f ? 0f : Mathf.Pi;
        bool baHot = _baTelegraph > 0f;
        Color baCol = baHot ? new Color(1f, 0.85f, 0.2f, 0.95f)
                            : new Color(1f, 0.85f, 0.2f, 0.35f);
        DrawConeLocal(SlashRange, faceAng, Mathf.DegToRad(N.Ba.HalfAngleDeg), baCol, baHot ? Units.ViewPx(4f) : Units.ViewPx(2f));

        // Fire Tornado box (while active).
        if (_tornadoActive > 0f)
        {
            var rect = new Rect2(new Vector2(-TornadoHalfW, -TornadoHalfH),
                                 new Vector2(TornadoHalfW * 2f, TornadoHalfH * 2f));
            DrawRect(rect, new Color(1f, 0.4f, 0.1f, 0.95f), false, Units.ViewPx(3f));
        }

        // The landing's / the ult's burst, for a moment: its real radius.
        if (_burstTelegraph > 0f)
            DrawArc(Vector2.Zero, _burstTelegraphRadius, 0f, Mathf.Tau, 64,
                new Color(1f, 0.45f, 0.15f, 0.9f * _burstTelegraph / 0.35f), Units.ViewPx(3f));

        // E launch cone (during the eruption).
        if (_eTelegraph > 0f)
        {
            Vector2 fp = FirePoint != null ? FirePoint.Position : new Vector2(0f, -Units.Px(0.625f));
            float c = -Mathf.Pi / 2f;                 // "up" in Godot's Y-down space
            float h = Mathf.DegToRad((N.Skill2.ConeMaxDeg - N.Skill2.ConeMinDeg) / 2f);
            float drawRange = Units.Px(EDrawRangeM);
            var eCol = new Color(0.45f, 1f, 0.4f, 0.85f);
            Vector2 e0 = fp + new Vector2(Mathf.Cos(c - h), Mathf.Sin(c - h)) * drawRange;
            Vector2 e1 = fp + new Vector2(Mathf.Cos(c + h), Mathf.Sin(c + h)) * drawRange;
            DrawLine(fp, e0, eCol, Units.ViewPx(2f));
            DrawLine(fp, e1, eCol, Units.ViewPx(2f));
            DrawArc(fp, drawRange, c - h, c + h, 24, eCol, Units.ViewPx(2f));
        }
    }
}
