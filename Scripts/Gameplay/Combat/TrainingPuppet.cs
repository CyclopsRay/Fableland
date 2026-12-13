using Godot;
using Fableland.Data;

/// <summary>
/// The training puppet (<c>Docs/MapCreation.gdd</c> §7.1a; the owner, 2026-12-13: "you can place a puppet at the
/// current position, and it will take damage (have very high HP and will recover itself if not receiving dmg in
/// 10s)"). The editor Playtest places it; any scene may: it is a node of its own, built and drawn in code.
///
/// A FOE-SIDE TARGET THAT EVERY KIT HITS AS IT HITS A FOE: a body on the Foes layer (a projectile's
/// <c>body_entered</c> finds it), in the <c>enemy</c> group (every melee loop and aim assist finds it through
/// <see cref="CombatTargets.HostileTo"/>; deliberately not in <c>foe</c>, the spawn cap and the missions' sweeps),
/// talking <see cref="ICombatTarget"/>, raising one <see cref="HitCue"/> per hit (so the feel, the effects and the
/// sounds treat it as a foe: its class is <c>foe</c>) and filling the player's ring as a foe does
/// (<c>BaseFoe.TakeHit</c>'s single-player rule).
///
/// IT DOES NOT MOVE, ATTACK OR DIE: knockback, a trap and every crowd control are nothing to it, its HP never falls
/// below 1, an execute does nothing. Its HP is very high (<see cref="FullHp"/>) and is back to full once
/// <see cref="RecoverAfterSeconds"/> pass without damage.
///
/// STATUSES: a burn a kit lays on it (<see cref="SetBurning"/>) burns as a foe's does — at the crab's rate, with a
/// tick cue, a tint and the status loop. The map does not touch it (<c>Hazard.Deliver</c> knows fighters and foes
/// only): no hazard tick, no OnFire, Frozen or Toxic. So what it takes is what the player dealt.
///
/// NOTE(art): drawn in code as a straw puppet on a post, with an HP bar over its head, until it has a picture.
/// </summary>
public partial class TrainingPuppet : CharacterBody2D, ICombatTarget, IFeedbackBody
{
    /// <summary>Its HP: very high — a boss has 450 to 600 at level 1. A tool's number (mine; the owner's to change).</summary>
    public const float FullHp = 10000f;
    /// <summary>Back to full once this long passes without damage: the owner's 10 s.</summary>
    public const float RecoverAfterSeconds = 10f;
    /// <summary>Whose burn it burns with: the plainest foe's file (<c>body.burnDamagePerSec</c>).</summary>
    public const string BurnRateFrom = "Foes/Crab";
    /// <summary>A fighter's box: 1.5 m wide, 2 m tall, its middle at the body's origin.</summary>
    public static readonly Vector2 BoxSize = new(Units.Px(1.5f), Units.Px(2f));

    public const string Id = "training_puppet";

    private float _hp = FullHp;
    private float _quiet;                    // seconds since the last damage
    private float _burnLeft, _burnAccum, _burnPopWait;
    private float _burnPerSecond = -1f;      // read from BurnRateFrom the first time it burns
    private HitStopClock _hitStop;
    private readonly HurtTickMeter _hurtTicks = new();
    private FeedbackState _loops;
    private Color _flashTint;
    private float _flashLeft;
    private bool _drawnFlash, _drawnBurning;
    private float _drawnShare = 1f;

    /// <summary>Seconds since it last took damage (for checks and the window).</summary>
    public float QuietSeconds => _quiet;

    /// <summary>True while a kit's burn is on it.</summary>
    public bool IsBurning => _burnLeft > 0f;

    public override void _EnterTree() => AddToGroup(CombatTargets.EnemyGroup);

    public override void _Ready()
    {
        CollisionLayer = 0;
        CollisionMask = 0;                   // it never moves, so it collides with nothing itself
        SetCollisionLayerValue(Units.LayerFoes, true);
        AddChild(new CollisionShape2D { Name = "Box", Shape = new RectangleShape2D { Size = BoxSize } });
    }

    public override void _ExitTree() => _loops = StatusLoops.Sync(this, _loops, FeedbackState.None);

    /// <summary>Stand it somewhere else (the window's button pressed again). Its HP and its burn go with it.</summary>
    public void MoveTo(Vector2 at) => GlobalPosition = at;

    /// <summary>Where its feet are, from its middle: half its box.</summary>
    public static float FeetBelowMiddle => BoxSize.Y * 0.5f;

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _hitStop.Tick(dt);
        _hurtTicks.Tick(dt);

        if (_burnLeft > 0f)
        {
            _burnLeft -= dt;
            float d = BurnPerSecond * dt;
            _hurtTicks.Add(this, HurtSource.Burn, d);      // tells the bus (the statistics count it here)
            Lose(d);
            _burnAccum += d;
            _burnPopWait -= dt;
            if (_burnPopWait <= 0f && _burnAccum >= 1f)
            {
                PopNumber(_burnAccum, heal: false);
                _burnAccum = 0f;
                _burnPopWait = 0.5f;
            }
        }

        _quiet += dt;
        if (_quiet >= RecoverAfterSeconds && _hp < FullHp)
        {
            float healed = FullHp - _hp;
            _hp = FullHp;
            PopNumber(healed, heal: true);
            CueBus.Emit(this, "heal", magnitude: healed);
        }
        _loops = StatusLoops.Sync(this, _loops, FeedbackState);
    }

    public override void _Process(double delta)
    {
        if (_flashLeft > 0f) _flashLeft -= (float)delta;
        bool flash = _flashLeft > 0f, burning = _burnLeft > 0f;
        float share = _hp / FullHp;
        if (flash == _drawnFlash && burning == _drawnBurning && Mathf.Abs(share - _drawnShare) < 0.001f) return;
        _drawnFlash = flash;
        _drawnBurning = burning;
        _drawnShare = share;
        QueueRedraw();
    }

    private float BurnPerSecond => _burnPerSecond >= 0f
        ? _burnPerSecond
        : _burnPerSecond = Balance.Section<FoeBodyNumbers>(BurnRateFrom, "body").BurnDamagePerSec;

    /// <summary>HP goes down, never under 1; the quiet clock starts again.</summary>
    private void Lose(float damage)
    {
        if (damage <= 0f) return;
        _hp = Mathf.Max(1f, _hp - damage);
        _quiet = 0f;
    }

    private void PopNumber(float amount, bool heal) =>
        DamageNumberManager.Instance?.Pop(GlobalPosition + new Vector2(0f, -FeetBelowMiddle - Units.Px(0.4f)), amount, heal);

    // ── ICombatTarget ─────────────────────────────────────────────────────────────────

    public CombatSide Side => CombatSide.Foe;
    /// <summary>A fighter's: 0.45 of its height.</summary>
    public float HitRadius => Units.PlayerHeightPx * 0.45f;
    public float MaxHP => FullHp;
    public float CurrentHp => _hp;
    public bool Invincible => false;
    public ulong TargetId => GetInstanceId();

    /// <summary>The one intake for a hit (T10 §4): the damage lands whole (no defence), HP stops at 1, the
    /// player's ring fills as for a foe, the puppet is held for the hit and raises one hit cue.</summary>
    public float TakeHit(HitInfo hit, Vector2 sourcePos)
    {
        if (!IsInsideTree() || IsQueuedForDeletion()) return 0f;
        float dealt = Mathf.Max(0f, hit.Damage);
        Lose(dealt);
        PopNumber(dealt, heal: false);
        CharacterController player = CharacterController.LocalPlayer;
        player?.GainUltCharge(dealt * player.UltChargeDealtRate);

        float score = FeedbackTable.ImpactScore(dealt, false, FullHp);
        HitWeight weight = FeedbackTable.Resolve(hit.Weight, score);
        float held = _hitStop.Request(FeedbackTable.VictimStop(weight, score, false, FeedbackSettings.HitStop));
        CueBus.EmitHit(new HitCue(this, hit, weight, dealt, Vector2.Zero, sourcePos, killed: false, held));
        return dealt;
    }

    public void SetBurning(float duration)
    {
        if (duration > 0f) _burnLeft = Mathf.Max(_burnLeft, duration);
    }

    // It does not move, jump, act or look: all of these are nothing to it.
    public void ApplyTrapped(float duration) { }
    public void AddImpulse(Vector2 impulse) { }
    public void Execute() { }
    public void SetContinuousExternalVelocity(string source, Vector2 velocity) { }
    public void ClearContinuousExternalVelocity(string source) { }
    public void SetMoveSpeedScale(string source, float scale) { }
    public void SetJumpHeightScale(string source, float scale) { }
    public void SetSilenced(string source, bool on) { }
    public void SetSightLimit(string source, float metres) { }
    public void ClearSightLimit(string source) { }

    // ── IFeedbackBody ─────────────────────────────────────────────────────────────────

    public string FeedbackId => Id;
    public string FeedbackClass => CueOwners.Foe;
    public Vector2 FeedbackCenter => GlobalPosition;
    public float FeedbackRadius => HitRadius;
    public bool InHitStop => _hitStop.Active;

    public FeedbackState FeedbackState
    {
        get
        {
            FeedbackState state = FeedbackState.None;
            if (_burnLeft > 0f) state |= FeedbackState.Burning;
            if (_hp <= FullHp * FeedbackTable.LowHpRatio) state |= FeedbackState.LowHp;
            return state;
        }
    }

    public void FlashTint(Color tint, float seconds)
    {
        _flashTint = tint;
        _flashLeft = Mathf.Max(_flashLeft, seconds);
        QueueRedraw();
    }

    // ── The placeholder (NOTE(art)) ───────────────────────────────────────────────────

    private static readonly Color Post = new("6B4A2B"), Straw = new("D9B26A"), Sack = new("C49A5B"),
        Rope = new("7A5A30"), Mark = new("C8452F"), BarBack = new(0f, 0f, 0f, 0.55f);

    public override void _Draw()
    {
        float h = FeetBelowMiddle, m = Units.PixelsPerMeter;
        Color C(Color c)
        {
            if (_burnLeft > 0f) c = c.Lerp(new Color("FF8A4A"), 0.45f);
            if (_flashLeft > 0f) c = c.Lerp(new Color(_flashTint, 1f), Mathf.Clamp(_flashTint.A, 0f, 1f));
            return c;
        }

        // the stand and the post, from the feet to the head
        DrawRect(new Rect2(-0.45f * m, h - 0.14f * m, 0.9f * m, 0.14f * m), C(Post));
        DrawRect(new Rect2(-0.07f * m, -h + 0.3f * m, 0.14f * m, 2f * h - 0.4f * m), C(Post));
        // the arms: a bar of straw across the shoulders, tied at both ends
        DrawRect(new Rect2(-0.72f * m, -h + 0.62f * m, 1.44f * m, 0.18f * m), C(Straw));
        DrawRect(new Rect2(-0.72f * m, -h + 0.58f * m, 0.08f * m, 0.26f * m), C(Rope));
        DrawRect(new Rect2(0.64f * m, -h + 0.58f * m, 0.08f * m, 0.26f * m), C(Rope));
        // the sack of a body, a rope at its waist, a target on its chest
        DrawRect(new Rect2(-0.38f * m, -h + 0.5f * m, 0.76f * m, 0.95f * m), C(Sack));
        DrawRect(new Rect2(-0.38f * m, -h + 1.18f * m, 0.76f * m, 0.07f * m), C(Rope));
        Vector2 chest = new(0f, -h + 0.88f * m);
        DrawCircle(chest, 0.2f * m, C(Mark));
        DrawCircle(chest, 0.13f * m, C(Sack));
        DrawCircle(chest, 0.06f * m, C(Mark));
        // the head
        DrawCircle(new Vector2(0f, -h + 0.28f * m), 0.26f * m, C(Straw));

        // its HP, over its head
        float share = Mathf.Clamp(_hp / FullHp, 0f, 1f);
        var bar = new Rect2(-0.7f * m, -h - 0.28f * m, 1.4f * m, 0.12f * m);
        DrawRect(bar, BarBack);
        DrawRect(new Rect2(bar.Position, new Vector2(bar.Size.X * share, bar.Size.Y)),
            new Color("E5484D").Lerp(new Color("46C46A"), share));
    }
}
