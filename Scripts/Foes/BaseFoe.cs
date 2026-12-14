using Godot;
using Fableland.MapCreation.Runtime;
using Fableland.Data;
using Fableland.Debug;
using System.Collections.Generic;

/// <summary>
/// Shared foe base (FOES.gdd §9). Replaces the old single <c>Enemy.cs</c>; reuses its
/// working intent + external-velocity model, hazard-driven OnFire/Frozen/Toxic statuses,
/// defense pool, hit-flash/popup/shake, and gain-no stun — and adds the FOES systems:
/// level scaling (<see cref="FoeStats"/>), a sight/aggro FSM, level-gated skills, and
/// in-combat evolution.
///
/// Subclasses override:
///   InitFoe()                       — set base stats, sight interval, gravity/contact
///   UpdatePatrol(dt)/UpdateAggro    — movement intent per FSM state
///   UpdateSkills(dt, player)        — active skills (gate with Skill1Ready/Skill2Ready)
///   OnDeath()                       — spawn babies / drop loot, then base.OnDeath()
///   CanSeePlayer(player)            — sight-shape test
///   DrawSight()                     — debug telegraph of the sight shape
///
/// <b>Init(level) is called AFTER AddChild</b> (Godot runs _Ready synchronously during
/// AddChild). Base stats come from InitFoe in _Ready; level multipliers apply once in
/// Init. _PhysicsProcess guards against running before Init (KNOWLEDGE caveat).
///
/// Feedback (<c>Docs/Feedback.gdd</c>): a foe raises its own cues on <see cref="CueBus"/>
/// (spawn, aggro, evolve, telegraph, jump, land, death, statuses, one <see cref="HitCue"/>
/// per hit taken), holds still for hit-stop and owns one hit-flash channel. It never names
/// an effect, a sound or a shake.
/// </summary>
public partial class BaseFoe : CharacterBody2D, ICombatTarget, IFeedbackBody
{
    // ── Base stats (scaled once by Init(level)) ─────────────────────────────────────
    // A foe with a numeric file (NumbersPath) gets every balance number below from its file's
    // `body` in _Ready, before InitFoe. The initial values are the defaults of a foe-shaped body
    // with no file of its own (DestroyObjective), which sets what it needs in InitFoe.
    protected float BaseHP = 70f;
    protected float BaseDamage = 18f;          // contact/skill base; ×AtkMult ×OnFire
    protected float BaseMoveSpeed = Units.Px(2.8125f);       // max move/flight speed at level 1
    public float Gravity = Units.Gravity;
    protected bool UseGravity = true;
    protected float ContactRange = Units.Px(1.375f);
    protected float ContactCooldown = 0.9f;
    protected float ContactKnockback = Units.Px(8.125f);
    protected float ContactStun = 0.25f;
    protected bool HasContactDamage = true;
    protected float FootOffset = Units.Px(0.6875f);          // center→feet (half collision height)

    /// <summary>When true, <see cref="TakeHit"/> and <see cref="ApplyHazard"/> are no-ops —
    /// set on all living foes when the mission resolves so the player can't farm them after
    /// the objective completes (NODES §2.3).</summary>
    public bool Invincible { get; set; }
    public float BurnDamagePerSecond = 14f;
    public float HitRadius = Units.Px(0.8125f);              // melee/AoE bounding circle (read by attackers)

    // ── ICombatTarget: a foe is a target on the Foe side (CombatTarget.cs) ──────────
    public CombatSide Side => CombatSide.Foe;
    float ICombatTarget.HitRadius => HitRadius;
    public ulong TargetId => GetInstanceId();
    public float ExternalDamping = Units.Px(37.5f);      // px/s² decay of knockback (read by TsunamiHazard)
    protected float SightInterval = 1f;        // sight-check period (crab 1 s, gull 2 s)

    [ExportGroup("Debug")]
    [Export] public bool ShowDebugSight = false;

    // ── Scaled runtime stats ──────────────────────────────────────────────────────
    public int CurrentLevel { get; private set; } = 1;
    public float MaxHP { get; private set; }

    /// <summary>Live HP — read by mission HUD bars (boss/objective). Additive Phase-3 hook.</summary>
    public float CurrentHp => _hp;

    /// <summary>Force a fixed max HP regardless of level scaling and refill — used by mission
    /// objectives (DestroyObjective) that need a table-driven HP, not a foe-level one.
    /// Additive Phase-3 hook; call AFTER Init.</summary>
    public void OverrideMaxHp(float hp) { MaxHP = hp; _hp = hp; }
    protected float MoveSpeed;                  // BaseMoveSpeed × SpdMult
    protected float AtkMult = 1f;

    /// <summary>No-grandchildren rule (FOES §3, T30 §2): a foe created by Spawn-on-death
    /// carries this flag so it cannot itself spawn. Instance flag, not a level check.</summary>
    public bool SpawnedByDeath = false;

    // RNG for foe-internal randomness (patrol start dir, spawn offsets). Golden rule is
    // DetRandom, but the arena's DetRandom plumbing lands in Phase 3 — for now this is a
    // single unseeded generator per foe. Phase 3 swaps in a seeded source by assigning
    // Rng (a settable property) before/right after spawn; nothing else changes.
    private RandomNumberGenerator _rng;
    public RandomNumberGenerator Rng
    {
        get { if (_rng == null) { _rng = new RandomNumberGenerator(); _rng.Randomize(); } return _rng; }
        set => _rng = value;
    }

    // ── Soft volume (go-inside), same contract as Enemy ─────────────────────────────
    // Every volume this foe overlaps, and what they add up to (same contract as the player).
    private readonly SoftVolumeSet _softVolumes = new();
    private const string SoftVolumeFlowSource = "softvolume.flow";
    // MapObjects.gdd §7a: where a moving block and another meet at this body, the one drawn in front decides.
    private readonly OverlapRule _overlap = new();
    /// <summary>The overlap rule as this foe feels it now: what is left out for it (checks, the DBG overlay).</summary>
    public OverlapRule Overlap => _overlap;
    /// <summary>False for a foe the map does not touch (the soul, KingdomOfHorror.gdd §4: no terrain):
    /// no soft volume carries or slows it and no map hazard ticks on it. Attacks still land.</summary>
    public virtual bool FeelsTheMap => true;

    private readonly List<SoftVolume> _softEntered = new(), _softExited = new();
    private CollisionShape2D _box;   // the box the ground point is read from

    /// <summary>This foe's ground point (the ground point rule, 2026-12-14; <see cref="GroundPointRule"/>): the middle of
    /// the bottom of its box, a hand's breadth up — a walker's feet, the spot a flyer would land on. It is in a soft volume
    /// while this point is inside the volume.</summary>
    public Vector2 GroundPoint
    {
        get
        {
            if (_box == null || !IsInstanceValid(_box) || _box.Shape == null) _box = GroundPointRule.BoxOf(this);
            return _box != null ? GroundPointRule.Of(_box) : GroundPointRule.FromSoles(Feet);
        }
    }

    /// <summary>True while the foe is in <paramref name="volume"/> (its ground point inside; checks).</summary>
    public bool InSoftVolume(SoftVolume volume) => _softVolumes.Contains(volume);

    /// <summary>The soft volumes the foe is in now (read-only: checks, the DBG overlay).</summary>
    public IReadOnlyList<SoftVolume> SoftVolumesInside => _softVolumes.Inside;

    /// <summary>The soft volumes the foe's box touches now — the ones it may be in (read-only: checks).</summary>
    public IReadOnlyList<SoftVolume> SoftVolumesNear => _softVolumes.Near;

    /// <summary>The engine says the foe's box touches <paramref name="v"/>: it is near it, and in it once the volume holds
    /// its ground point (the next tick).</summary>
    public void EnterSoftVolume(SoftVolume v)
    {
        if (!FeelsTheMap) return;
        _softVolumes.Approach(v);
    }

    public void ExitSoftVolume(SoftVolume v)
    {
        bool wasInside = _softVolumes.InMedium;
        if (_softVolumes.Leave(v) && wasInside && !_softVolumes.InMedium) SoftVolume.RaiseCrossing(this, v, entered: false);
    }

    /// <summary>The ground point rule, once a tick (as a fighter's, <c>CharacterController.RefreshSoftVolumes</c>).</summary>
    private void RefreshSoftVolumes()
    {
        _softVolumes.Prune();
        bool wasInside = _softVolumes.InMedium;
        _softVolumes.Refresh(GroundPoint, GroundPointRule.EdgeMarginPx, _softEntered, _softExited);
        if (_softEntered.Count == 0 && _softExited.Count == 0) return;
        foreach (SoftVolume v in _softEntered) _overlap.Admit(this, _softVolumes, v);
        if (!wasInside && _softVolumes.InMedium) SoftVolume.RaiseCrossing(this, Crossed(_softEntered), entered: true);
        else if (wasInside && !_softVolumes.InMedium) SoftVolume.RaiseCrossing(this, Crossed(_softExited), entered: false);
    }

    private static SoftVolume Crossed(List<SoftVolume> crossed)
    {
        foreach (SoftVolume v in crossed) if (IsInstanceValid(v) && v.IsMedium) return v;
        return crossed.Count > 0 ? crossed[0] : null;
    }

    // ── Hazard-driven statuses, identical semantics to CharacterController ──────────
    private readonly DecayingDebuff _fire = new();
    private readonly DecayingDebuff _frozenDebuff = new();
    // Toxic (the acid's): its own cap and a weaker blow while it lasts; Shared/Statuses.json (ToxicStatus).
    private readonly DecayingDebuff _toxic = ToxicStatus.NewStack();
    private readonly Dictionary<string, float> _dealtDmgBonuses = new();
    private readonly Dictionary<string, float> _defenseBonuses = new();

    /// <summary>1 + the sum of the damage-dealt bonuses: OnFire's +0.2, Toxic's −0.2 (its file's share).</summary>
    protected float DealtDamageMultiplier
    {
        get { float s = 0f; foreach (float v in _dealtDmgBonuses.Values) s += v; return 1f + s; }
    }

    /// <summary>What this foe's damage is multiplied by right now, its level's ATK aside — read-only,
    /// for checks and tooling (a fighter's is <c>CharacterController.DamageDealtScale</c>).</summary>
    public float DamageDealtScale => DealtDamageMultiplier;
    /// <summary>The points each hazard status holds now (0 when it is off) — read-only, for
    /// checks and tooling.</summary>
    public float OnFireStack => _fire.Stack;
    public float FrozenStack => _frozenDebuff.Stack;
    public float ToxicStack => _toxic.Stack;
    /// <summary>Defense → damage-taken multiplier: dmg = 100/(100+defense).</summary>
    private float DefenseMultiplier
    {
        get { float d = 0f; foreach (float v in _defenseBonuses.Values) d += v;
              return 100f / (100f + Mathf.Max(-99f, d)); }
    }
    private float MoveMultiplier
    {
        get { float m = 1f; if (_fire.Active) m *= 1.2f; if (_frozenDebuff.Active) m *= 0.8f; return m; }
    }
    /// <summary>The speed this foe walks or flies at now: its level's, its own (<see cref="SpeedVariety"/>),
    /// its statuses', and the share a skill leaves it (<see cref="MoveSpeedScale"/>). A skill's own fixed
    /// speed (the seagull's dash) is not walking and does not read it.</summary>
    protected float CurrentMoveSpeed => MoveSpeed * MoveMultiplier * MoveSpeedScale * SpeedVariety;
    /// <summary>What it makes of a speed of its own that the level does not scale (the soul's chase): its own
    /// share, its statuses' and a skill's. Multiply that speed by this.</summary>
    protected float SpeedShare => MoveMultiplier * MoveSpeedScale * SpeedVariety;

    // ── One of a kind (FOES.gdd §2a): no two foes of a kind alike ──────────────────────────────
    /// <summary>How much faster (above 1) or slower than its kind this foe moves, every way it moves by
    /// itself; drawn once by <see cref="Vary"/>. 1 for a foe never made one of a kind (a boss stand-in,
    /// a foe a check placed).</summary>
    public float SpeedVariety { get; private set; } = 1f;
    /// <summary>How many times its kind's size this foe is: its pictures, collision shapes, hit circle and
    /// contact reach together; drawn once by <see cref="Vary"/>. 1 for a foe never made one of a kind.</summary>
    public float SizeVariety { get; private set; } = 1f;
    /// <summary>True once <see cref="Vary"/> has made it one of a kind (its babies are then made so too).</summary>
    public bool Varied { get; private set; }

    /// <summary>
    /// Make this foe one of a kind (FOES.gdd §2a): a speed and a size drawn once, evenly, within its file's
    /// <c>variety</c>, from a stream no other system reads — keyed by <paramref name="key"/>, by default its
    /// own <see cref="Rng"/>'s seed, which no draw advances. So what the spawner deals and what the foe draws
    /// for itself (its heading, its wandering) do not move. Whoever deals a foe in a fight calls it once,
    /// after placing it: a walker keeps its feet where it was put, a flyer its centre. A foe with no numeric
    /// file (a Destroy objective) stays as it is.
    /// </summary>
    public void Vary(string key = null)
    {
        if (Varied || NumbersPath == null) return;
        Varied = true;
        FoeVarietyNumbers range = Balance.Section<FoeVarietyNumbers>(NumbersPath, "variety");
        var own = new Fableland.Map.DetRandom((key ?? Rng.Seed.ToString(System.Globalization.CultureInfo.InvariantCulture)) + ":variety");
        SpeedVariety = 1f + range.SpeedShare * (float)(own.NextDouble() * 2.0 - 1.0);
        float size = 1f + range.SizeShare * (float)(own.NextDouble() * 2.0 - 1.0);
        Vector2 feet = Feet;
        SizeVariety = size;
        Scale *= size;                 // its pictures and its collision shapes together, as the boss crab is enlarged
        HitRadius *= size;             // the circle a blow must touch
        ContactRange *= size;          // the reach of its body blow
        if (UseGravity) GlobalPosition += feet - Feet;   // a walker stands where it was put
    }
    /// <summary>A base damage amount scaled by foe ATK and its statuses' share (OnFire more, Toxic less).</summary>
    protected float EffectiveDamage(float baseAmount) => baseAmount * AtkMult * DealtDamageMultiplier;

    // ── Visuals ─────────────────────────────────────────────────────────────────────
    protected Sprite2D Sprite;
    /// <summary>The scene's clips (50-ART-AUDIO §2). Null, or empty, until a foe's are authored:
    /// every call through <see cref="PlayAnim"/> is then a no-op, so an un-animated foe is valid.</summary>
    protected AnimationPlayer Anim;
    private float _evolveFlashTimer;
    private bool _telegraphActive;
    private Color _telegraphTint = Colors.White;

    // ── Feedback (Docs/Feedback.gdd): hit-stop, merged hurt ticks, status loops, hit flash ──
    private HitStopClock _hitStop;
    private readonly HurtTickMeter _hurtTicks = new();
    private readonly BodyFlash _flash = new();
    // how the body is drawn on a slope: its pictures lowered to the ground under its middle (SlopeStance)
    private readonly SlopeStance _stance = new();
    /// <summary>How far down the body's pictures are drawn right now, px (0 off a slope).</summary>
    public float SlopeDropPx => _stance.DropPx;
    private FeedbackState _statusLoops;
    private string _feedbackId;
    private bool _wasOnFloor;

    // ── Runtime state ────────────────────────────────────────────────────────────────
    private bool _initialized;
    private bool _dead;
    private bool _spawnCaptured;
    protected Vector2 SpawnOrigin;
    protected float Dir = 1f;                    // intended movement direction
    protected float FacingDir = 1f;              // last non-zero movement dir (cone sight)
    protected Vector2 IntentVel;
    protected Vector2 ExternalVel;
    private readonly Dictionary<string, Vector2> _continuousExternalVelocity = new();
    // Every write passes the HP hold's gate (BaseFoe.Rewind.cs, IHpHold): while Pixolotl's
    // ultimate holds this foe's HP, a change is banked and applied when the hold ends.
    private float _hp { get => _hpNow; set => _hpNow = HeldHp(value); }
    private float _hpNow;
    private float _contactTimer;
    private float _stunTimer;
    private float _trappedTimer;
    private float _burnTimer;
    private float _burnAccum;
    private float _burnPopTimer;

    // Sight / aggro FSM (FOES §6)
    protected enum FoeState { Patrol, Aggro }
    protected FoeState State = FoeState.Patrol;
    private float _sightTimer;
    private int _missCount;

    // Skills (per-skill cooldowns; level gating via FoeStats)
    private float _skill1Cd;
    private float _skill2Cd;

    // Evolution (FOES §5)
    private float _age;
    private bool _evolved;

    protected bool Stunned => _stunTimer > 0f;
    public bool Trapped => _trappedTimer > 0f;
    protected bool IsAggro => State == FoeState.Aggro;
    /// <summary>It has the player in its sights (FOES §6). Read-only, for checks and tooling.</summary>
    public bool Aggroed => State == FoeState.Aggro;
    protected bool CanAct => !Stunned && !_dead;
    // A silenced foe starts no skill: every skill is started through one of these gates. Its
    // body blow, the seagull's poop (its basic attack, FOES §4) and a passive still go.
    protected bool Skill1Ready => FoeStats.HasSkill1(CurrentLevel) && _skill1Cd <= 0f && !Silenced;
    protected bool Skill2Ready => FoeStats.HasSkill2(CurrentLevel) && _skill2Cd <= 0f && !Silenced;
    protected void StartSkill1Cooldown(float cd) => _skill1Cd = cd;
    protected void StartSkill2Cooldown(float cd) => _skill2Cd = cd;

    /// <summary>Show the "I am about to attack" tint and start the <c>telegraph</c> loop.
    /// Give it the tell's length and the attack's real reach and direction when it has them,
    /// so whatever is drawn for it comes from the numbers the attack itself uses.</summary>
    protected void SetTelegraphTint(Color tint, float seconds = 0f, float reach = 0f, Vector2 direction = default)
    {
        if (!_telegraphActive) CueBus.Start(this, "telegraph", size: reach, magnitude: seconds, direction: direction);
        _telegraphActive = true;
        _telegraphTint = tint;
    }

    protected void ClearTelegraphTint()
    {
        if (_telegraphActive) CueBus.Stop(this, "telegraph");
        _telegraphActive = false;
    }

    /// <summary>Refresh a named continuous velocity contribution from a world field.
    /// Unlike impulse knockback, this does not decay; the field owns clearing its key.</summary>
    public void SetContinuousExternalVelocity(string source, Vector2 velocity)
    {
        if (string.IsNullOrWhiteSpace(source)) return;
        _continuousExternalVelocity[source] = velocity;
    }

    public void ClearContinuousExternalVelocity(string source)
    {
        if (!string.IsNullOrWhiteSpace(source)) _continuousExternalVelocity.Remove(source);
    }

    // Rules of a place (Docs/Zone6.gdd §7): source-keyed shares of gravity, multiplied —
    // the Void Frontier's ladder, a realm law that binds foes. Set by orchestration only.
    private readonly Dictionary<string, float> _gravityScales = new();

    /// <summary>Share of gravity this foe feels (all sources multiplied; 1 when none).</summary>
    public float GravityScale
    {
        get { float m = 1f; foreach (float v in _gravityScales.Values) m *= v; return m; }
    }

    public void SetGravityScale(string source, float scale) => SetScale(_gravityScales, source, scale);

    private static void SetScale(Dictionary<string, float> sources, string source, float scale)
    {
        if (string.IsNullOrWhiteSpace(source)) return;
        if (Mathf.IsEqualApprox(scale, 1f)) sources.Remove(source);
        else sources[source] = Mathf.Max(0f, scale);
    }

    private static float ScaleOf(Dictionary<string, float> sources)
    {
        float m = 1f;
        foreach (float v in sources.Values) m *= v;
        return m;
    }

    // ── Crowd control a skill lays on a foe (ICombatTarget; PumpKing's Black Prison) ──────
    // Held by sources like every modifier, so one skill ending never clears another's.
    private readonly Dictionary<string, float> _moveSpeedScales = new();
    private readonly Dictionary<string, float> _jumpHeightScales = new();
    private readonly HashSet<string> _silenceSources = new();
    private readonly Dictionary<string, float> _sightLimits = new();

    /// <summary>Share of its walking or flying speed this foe keeps (all sources multiplied).</summary>
    public float MoveSpeedScale => ScaleOf(_moveSpeedScales);
    /// <summary>Share of a jump's height it keeps; a jump's launch scales by the root (h = v²/2g).</summary>
    public float JumpHeightScale => ScaleOf(_jumpHeightScales);
    protected float JumpLaunchScale => Mathf.Sqrt(Mathf.Max(0f, JumpHeightScale));
    /// <summary>True while any source silences it: <see cref="Skill1Ready"/> and
    /// <see cref="Skill2Ready"/> say no.</summary>
    public bool Silenced => _silenceSources.Count > 0;
    /// <summary>How far it sees, px from its centre — the nearest cap any source holds; +∞ with none.</summary>
    public float SightLimitPx
    {
        get { float limit = float.PositiveInfinity; foreach (float v in _sightLimits.Values) limit = Mathf.Min(limit, v); return limit; }
    }

    public void SetMoveSpeedScale(string source, float scale) => SetScale(_moveSpeedScales, source, scale);
    public void SetJumpHeightScale(string source, float scale) => SetScale(_jumpHeightScales, source, scale);

    public void SetSilenced(string source, bool on)
    {
        if (string.IsNullOrWhiteSpace(source)) return;
        if (on) _silenceSources.Add(source);
        else _silenceSources.Remove(source);
    }

    /// <summary>Cap its sight (0 = blind). It looks again on its next tick, so a foe that can no
    /// longer see the player stops chasing at once (<see cref="UpdateSight"/>).</summary>
    public void SetSightLimit(string source, float metres)
    {
        if (string.IsNullOrWhiteSpace(source)) return;
        _sightLimits[source] = Units.Px(Mathf.Max(0f, metres));
        _sightTimer = 0f;
    }

    public void ClearSightLimit(string source)
    {
        if (!string.IsNullOrWhiteSpace(source)) _sightLimits.Remove(source);
    }

    /// <summary>False while a sight cap keeps the player out of view (always true with none).</summary>
    private bool InSightRange(Node2D player) =>
        _sightLimits.Count == 0 ||
        (player != null && IsInstanceValid(player) && GlobalPosition.DistanceTo(player.GlobalPosition) <= SightLimitPx);

    // ── Lifecycle ─────────────────────────────────────────────────────────────────
    public override void _Ready()
    {
        Sprite = GetNode<Sprite2D>("Sprite2D");
        Anim = GetNodeOrNull<AnimationPlayer>("AnimationPlayer");   // clips, where a foe has them
        AddToGroup("enemy");   // existing GameManager cap counting
        AddToGroup("foe");
        ApplyBodyNumbers();
        InitFoe();
        // A walking foe stays on a slope instead of stepping off it every tick (Units.cs).
        if (UseGravity) FloorSnapLength = Mathf.Max(FloorSnapLength, Units.FloorSnapPx);
        Dir = Rng.Randf() < 0.5f ? -1f : 1f;
        FacingDir = Dir;
        // If no spawner calls Init (e.g. a foe placed directly in a scene), default to
        // level 1. A spawner's Init(level) right after AddChild overrides this.
        if (!_initialized) Init(1);
    }

    /// <summary>Override to read the foe's own sections (sight, skills) and set gravity.</summary>
    protected virtual void InitFoe() { }

    /// <summary>Where this foe's numeric file is, under <c>res://Data/Balance/</c> (T60 §3): a foe
    /// class names its own (<c>"Foes/Crab"</c>). Null for a foe-shaped body without one (a Destroy
    /// objective): it keeps the defaults above.</summary>
    protected virtual string NumbersPath => null;

    /// <summary>Plays the file's <c>body</c> (FoeBodyNumbers), before <see cref="InitFoe"/>.</summary>
    private void ApplyBodyNumbers()
    {
        string path = NumbersPath;
        if (path == null) return;
        FoeBodyNumbers body = Balance.Section<FoeBodyNumbers>(path, "body");
        BaseHP = body.Hp;
        BaseDamage = body.Damage;
        BaseMoveSpeed = Units.Px(body.MoveSpeedMps);
        HitRadius = Units.Px(body.HitRadiusM);
        ExternalDamping = Units.Px(body.ExternalDampingMps2);
        BurnDamagePerSecond = body.BurnDamagePerSec;
        HasContactDamage = body.Contact.Deals;
        ContactRange = Units.Px(body.Contact.RangeM);
        ContactCooldown = body.Contact.CooldownSec;
        ContactKnockback = Units.Px(body.Contact.KnockbackMps);
        ContactStun = body.Contact.StunSec;
    }

    /// <summary>Apply level multipliers once and store CurrentLevel. Call AFTER AddChild.</summary>
    public void Init(int level)
    {
        CurrentLevel = Mathf.Clamp(level, 1, FoeStats.TopLevel);
        ApplyLevelStats();
        _hp = MaxHP;
        _age = 0f;
        _evolved = false;
        _initialized = true;
    }

    private void ApplyLevelStats()
    {
        FoeStats.LevelStats s = FoeStats.ForLevel(CurrentLevel);
        MaxHP = BaseHP * s.HpMult;
        MoveSpeed = BaseMoveSpeed * s.SpdMult;
        AtkMult = s.AtkMult;
    }

    /// <summary>Called once on the first physics frame after the spawner has placed the
    /// foe (so GlobalPosition is final). Override to capture spawn-relative anchors.</summary>
    protected virtual void OnSpawnPlaced() { }

    /// <summary>The space a foe that keeps to the map may not leave (the soul, the seagull): the
    /// sub-realm it is in, else the battlefield; none in a scene with no realm spaces (a bare check
    /// stage).</summary>
    protected Rect2? FieldBounds()
    {
        Fableland.Realms.RealmInstance realm = Fableland.Realms.Realm.Of(this);
        if (realm != null) return realm.Space.Bounds;
        if (GetTree().GetFirstNodeInGroup(Fableland.Realms.Realm.SpacesGroup) is Fableland.Realms.IRealmSpaces spaces
            && spaces.MainBounds.Size != Vector2.Zero)
            return spaces.MainBounds;
        return null;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!_initialized || _dead) return;      // guard un-Init'd first frame (caveat)
        float dt = (float)delta;

        if (!_spawnCaptured)
        {
            SpawnOrigin = GlobalPosition;
            _spawnCaptured = true;
            OnSpawnPlaced();
            CueBus.Emit(this, "spawn", variant: CurrentLevel, tag: SpawnedByDeath ? "born" : null);
        }
        // Which soft volumes it is in: those that hold its ground point (2026-12-14), held or not.
        RefreshSoftVolumes();

        // Hit-stop, counted in world time. A held foe keeps every clock running — timers,
        // statuses, sight, evolution — and holds what moves it: behaviour, skills (a dash
        // keeps its full length) and integration, so it resumes with the velocity it had.
        bool held = _hitStop.Tick(dt);
        _flash.Tick(dt);
        _hurtTicks.Tick(dt);
        _stance.Measure(this);          // where the last tick left it
        _stance.Tick(this, dt);

        TickTimers(dt);
        var player = GetTree().GetFirstNodeInGroup("player") as CharacterController;
        // A player in another realm is not here (Realms.gdd §6): no sight, no chase, no contact.
        bool elsewhere = player != null && !Fableland.Realms.Realm.SameAs(this, player);
        if (elsewhere) player = null;

        // 1. status decay (may Die)
        if (UpdateStatus(dt)) return;
        // 2. sight timer / FSM
        UpdateSight(dt, player, elsewhere);
        if (!held)
        {
            // 3. state behaviour (movement intent) + passive contact damage
            if (!Stunned && !Trapped)
            {
                if (State == FoeState.Aggro && player != null) UpdateAggro(dt, player);
                else UpdatePatrol(dt);
                if (HasContactDamage && ContactAllowed && player != null) TryContactDamage(player);
            }
            else IntentVel.X = 0f;                    // gain-no/root: no self-directed horizontal move
            // 4. skill gates (ongoing telegraph/dash must progress even while stunned)
            UpdateSkills(dt, player);
            // 5. movement integration
            Integrate(dt);
        }
        else Velocity = Vector2.Zero;   // held: not moving; IntentVel / ExternalVel are kept
        // 6. evolution timer
        UpdateEvolution(dt);

        _statusLoops = StatusLoops.Sync(this, _statusLoops, StatusState());
        UpdateVisuals(dt);

        // The animation holds its frame through a stun and a hit-stop, exactly as a fighter's
        // does (gain-no canon: the body can still be shoved, the pose cannot change).
        bool holdFrame = Stunned || held;
        if (Anim != null) Anim.SpeedScale = holdFrame ? 0f : 1f;
        if (!holdFrame) UpdateAnimator(dt);
    }

    public override void _ExitTree() => StopLoops();

    /// <summary>End every loop this foe started on the cue bus (death, or leaving the tree).</summary>
    private void StopLoops()
    {
        _statusLoops = StatusLoops.Sync(this, _statusLoops, FeedbackState.None);
        ClearTelegraphTint();
        _flash.Clear();
    }

    private void TickTimers(float dt)
    {
        if (_contactTimer > 0f) _contactTimer -= dt;
        if (_stunTimer > 0f) _stunTimer -= dt;
        if (_trappedTimer > 0f) _trappedTimer -= dt;
        if (_skill1Cd > 0f) _skill1Cd -= dt;
        if (_skill2Cd > 0f) _skill2Cd -= dt;
    }

    // ── Status ──────────────────────────────────────────────────────────────────────
    private bool UpdateStatus(float dt)
    {
        // Made invincible while burning (the arena does it when a mission resolves): the burn
        // goes out, as a fighter's DoT stops (ApplyDotDamage) — v0.15.7, the review.
        if (_burnTimer > 0f && Invincible) _burnTimer = 0f;
        if (_burnTimer > 0f)
        {
            _burnTimer -= dt;
            float d = BurnDamagePerSecond * dt * DefenseMultiplier;
            _hurtTicks.Add(this, HurtSource.Burn, d);
            _hp -= d; _burnAccum += d; _burnPopTimer -= dt;
            if (_burnPopTimer <= 0f && _burnAccum >= 1f)
            {
                PopNumber(_burnAccum); _burnAccum = 0f; _burnPopTimer = 0.5f;
            }
            if (_hp <= 0f) { Die(); return true; }
        }

        float fireDmg = _fire.Tick(dt) * DefenseMultiplier;
        if (fireDmg > 0f && !Invincible) { _hp -= fireDmg; PopNumber(fireDmg); _hurtTicks.Add(this, HurtSource.OnFire, fireDmg); }
        float frozenDmg = _frozenDebuff.Tick(dt) * DefenseMultiplier;
        if (frozenDmg > 0f) { _hp -= frozenDmg; PopNumber(frozenDmg); _hurtTicks.Add(this, HurtSource.Frozen, frozenDmg); }
        // Toxic: the stack runs down either way; what leaves hurts only a foe that can be hurt.
        float toxicDmg = _toxic.Tick(dt) * DefenseMultiplier;
        if (toxicDmg > 0f && !Invincible) { _hp -= toxicDmg; PopNumber(toxicDmg); _hurtTicks.Add(this, HurtSource.Toxic, toxicDmg); }

        if (_fire.Active) _dealtDmgBonuses["OnFire"] = 0.2f; else _dealtDmgBonuses.Remove("OnFire");
        if (_frozenDebuff.Active) _defenseBonuses["Frozen"] = 30f; else _defenseBonuses.Remove("Frozen");
        if (_toxic.Active) _dealtDmgBonuses[ToxicStatus.Source] = ToxicStatus.DealtBonus; else _dealtDmgBonuses.Remove(ToxicStatus.Source);

        if (_hp <= 0f) { Die(); return true; }
        return false;
    }

    // ── Sight / aggro FSM ─────────────────────────────────────────────────────────
    /// <summary>Whether its level has aggro (FOES §2: <c>Shared/FoeLevels.json</c>'s unlock). A foe
    /// whose file names its own level overrides it (the soul's <c>sight.fromLevel</c>).</summary>
    protected virtual bool AggroUnlocked => FoeStats.HasAggro(CurrentLevel);

    private void UpdateSight(float dt, CharacterController player, bool elsewhere)
    {
        if (!AggroUnlocked) { State = FoeState.Patrol; return; }
        // Gone into another world, the player left nothing here to chase: a foe that had turned
        // on them loses them at once, not after three more looks (KNOWLEDGE v0.12.21).
        if (elsewhere && State == FoeState.Aggro) { State = FoeState.Patrol; _missCount = 0; }

        _sightTimer -= dt;
        if (_sightTimer > 0f) return;
        _sightTimer = SightInterval;

        // A body behind a screen (or, for a foe that flies, under sky cover) is not seen
        // (MapObjects.gdd §6): the usual misses follow and the foe gives up on it.
        bool seen = player != null && InSightRange(player) && CanSeePlayer(player) &&
                    !MapHiding.IsHidden(GetTree(), player.GlobalPosition, SkyCoverHides);
        if (seen) { EnterAggro(); _missCount = 0; }             // hit → aggro, reset misses
        else if (State == FoeState.Aggro)                        // misses counted only while AGGRO
        {
            _missCount++;
            // A foe whose sight a skill has capped does not chase a memory for three more looks
            // (FOES §6's rule for a player who slipped out of a sight shape): it has lost the
            // player now (the Black Prison, PumpKing.gdd).
            if (_missCount >= 3 || _sightLimits.Count > 0) { State = FoeState.Patrol; _missCount = 0; }
        }
    }

    /// <summary>Whether sky cover (a tree's crown, tag `skyCover`) hides a body from this foe:
    /// true for a foe that looks down from the air (the gull). Screens hide from every foe.</summary>
    protected virtual bool SkyCoverHides => false;

    /// <summary>A map piece turns this foe on the player now (a bell rung within reach,
    /// MapObjects.gdd §8), as if it had seen them.</summary>
    public void Provoke()
    {
        if (!AggroUnlocked) return;
        _missCount = 0;
        EnterAggro();
    }

    /// <summary>Turn on the player. Raises <c>aggro</c> once, on the change — not on every
    /// sight check that confirms it.</summary>
    private void EnterAggro()
    {
        if (State == FoeState.Aggro) return;
        State = FoeState.Aggro;
        CueBus.Emit(this, "aggro", direction: new Vector2(FacingDir, 0f));
    }

    /// <summary>Sight-shape test — subclass implements (crab rect / gull cone).</summary>
    protected virtual bool CanSeePlayer(CharacterController player) => false;

    // ── Movement (subclass sets intent; base integrates) ────────────────────────────
    protected virtual void UpdatePatrol(float dt) { }
    /// <summary>False while a body blow of the foe's own is under way: its contact hit would
    /// land first and the player's post-hit grace would eat the blow (TBD #39).</summary>
    protected virtual bool ContactAllowed => true;

    protected virtual void UpdateAggro(float dt, CharacterController player) { }
    protected virtual void UpdateSkills(float dt, CharacterController player) { }

    private void TryContactDamage(CharacterController player)
    {
        Vector2 to = player.GlobalPosition - GlobalPosition;
        if (to.Length() < ContactRange && _contactTimer <= 0f)
        {
            _contactTimer = ContactCooldown;
            Vector2 dir = new Vector2(Mathf.Sign(to.X == 0f ? 1f : to.X), -0.4f).Normalized();
            Strike(player, new HitInfo(EffectiveDamage(BaseDamage), dir * ContactKnockback, ContactStun)
                .From(this, "contact"));
        }
    }

    /// <summary>Land one of this foe's own blows: the hit, from where the foe stands, and —
    /// for a blow of its body, not a projectile — the foe's share of hit-stop for it.
    /// Returns the damage dealt.</summary>
    protected float Strike(CharacterController target, HitInfo hit)
    {
        if (target == null) return 0f;
        float dealt = target.TakeHit(hit, GlobalPosition);
        if (dealt > 0f && !hit.Ranged)
        {
            float score = FeedbackTable.ImpactScore(dealt, target.Side == CombatSide.Player, target.MaxHP);
            ApplyHitStop(FeedbackTable.AttackerStop(FeedbackTable.Resolve(hit.Weight, score), score,
                target.IsDefeated, FeedbackSettings.HitStop));
        }
        return dealt;
    }

    private void Integrate(float dt)
    {
        _overlap.Tick(this, _softVolumes, dt);   // the one drawn in front decides (MapObjects.gdd §7a)
        Vector2 softFlow = _softVolumes.FlowAt(GroundPoint);   // a moving volume carries by its velocity at the ground point
        if (softFlow != Vector2.Zero) SetContinuousExternalVelocity(SoftVolumeFlowSource, softFlow);
        else ClearContinuousExternalVelocity(SoftVolumeFlowSource);

        float damp = ExternalDamping * _softVolumes.ExternalDampingMult;
        ExternalVel = ExternalVel.MoveToward(Vector2.Zero, damp * dt);

        if (UseGravity)
        {
            // a buoyant medium leaves only part of gravity. Foes are carried passively by a
            // soft volume; a fighter swims in one instead (SoftVolume.cs)
            if (!IsOnFloor()) IntentVel.Y += Gravity * GravityScale * _softVolumes.GravityScale * dt;
            else if (IntentVel.Y > 0f) IntentVel.Y = 0f;
        }
        // no-gravity foes: IntentVel is fully controlled by the subclass movement/skills.

        // The passive contract: the volume slows existing velocity over time but never
        // replaces gravity, an aerial move, or a launched foe with a fixed field.
        IntentVel = _softVolumes.Resist(IntentVel, CurrentMoveSpeed, dt);

        Vector2 continuous = Vector2.Zero;
        foreach (Vector2 value in _continuousExternalVelocity.Values) continuous += value;
        Velocity = IntentVel + ExternalVel + continuous;
        float fallSpeed = Velocity.Y;
        // Leaving the floor on its own upward intent is a jump (knockback is ExternalVel).
        bool leaping = UseGravity && _wasOnFloor && IntentVel.Y <= -FeedbackTable.FoeJumpCueMinSpeed;
        MoveAndSlide();

        bool onFloor = IsOnFloor();
        if (UseGravity)
        {
            if (leaping && !onFloor)
                CueBus.Emit(this, "jump", variant: 1, magnitude: -IntentVel.Y, direction: Vector2.Up, at: Feet);
            else if (onFloor && !_wasOnFloor && fallSpeed >= FeedbackTable.LandCueMinSpeed)
                CueBus.Emit(this, "land", magnitude: fallSpeed, direction: Vector2.Down, at: Feet);
        }
        _wasOnFloor = onFloor;

        if (IsOnFloor() && ExternalVel.Y > 0f) ExternalVel.Y = 0f;
        if (IsOnWall()) ExternalVel.X = 0f;

        if (Dir != 0f) Sprite.FlipH = Dir < 0f;
    }

    // ── Evolution (FOES §5) ─────────────────────────────────────────────────────────
    private void UpdateEvolution(float dt)
    {
        if (_evolved || CurrentLevel >= FoeStats.TopLevel || !CanEvolve) return;
        _age += dt;
        if (_age >= FoeStats.Evolution.AfterSec) Evolve();
    }

    /// <summary>Additive Phase-3 hook: mission objectives (DestroyObjective) suppress the
    /// in-combat evolution (Shared/FoeLevels.json) by overriding this to false.</summary>
    protected virtual bool CanEvolve => true;

    private void Evolve()
    {
        _evolved = true;
        int oldLevel = CurrentLevel;
        float oldMult = FoeStats.ForLevel(oldLevel).HpMult;
        CurrentLevel = Mathf.Min(FoeStats.TopLevel, oldLevel + FoeStats.Evolution.LevelsGained);
        float newMult = FoeStats.ForLevel(CurrentLevel).HpMult;

        _hp = EvolveHp(_hp, BaseHP, oldMult, newMult);   // ratio-preserved + a share of the new max healed
        FoeStats.LevelStats s = FoeStats.ForLevel(CurrentLevel);
        MaxHP = BaseHP * s.HpMult;
        MoveSpeed = BaseMoveSpeed * s.SpdMult;
        AtkMult = s.AtkMult;

        _evolveFlashTimer = 0.5f;   // brief tint tell (art deferred, FOES §5)
        CueBus.Emit(this, "evolve", variant: CurrentLevel);
        OnEvolve();
    }

    /// <summary>Evolution HP (FOES §5, canonized): re-derive max from base, preserve the
    /// current-HP ratio into the new scale, then heal the file's share of the new max (30 %), capped at it.
    /// Isolated + static so it is unit-testable.</summary>
    public static float EvolveHp(float hp, float baseHp, float oldMult, float newMult)
    {
        float newMax = baseHp * newMult;
        return Mathf.Min(newMax, hp * newMult / oldMult + FoeStats.Evolution.HealShare * newMax);
    }

    /// <summary>Override for a per-type evolution reaction (e.g. resize). Optional.</summary>
    protected virtual void OnEvolve() { }

    // ── Damage reception ────────────────────────────────────────────────────────────
    public void TakeDamage(float amount, Vector2 knockback) => TakeHit(new HitInfo(amount, knockback));

    /// <summary>Overload with no directional source — no cone-based passive applies.</summary>
    public void TakeHit(HitInfo hit) => TakeHit(hit, GlobalPosition);

    /// <summary>Apply an authored hit. <paramref name="sourcePos"/> feeds directional
    /// passives (crab Soft Shell). No i-frame gate (parity with the old Enemy).</summary>
    public float TakeHit(HitInfo hit, Vector2 sourcePos)
    {
        if (_dead || Invincible) return 0f;

        float dealt = hit.Damage * DefenseMultiplier * IncomingDamageMult(sourcePos);
        DebugManager.Instance?.LogPlayerDmgDealt(dealt, GetType().Name);
        _hp -= dealt;
        Vector2 knockback = Trapped ? Vector2.Zero : hit.Knockback;
        AddImpulse(knockback);
        float stun = hit.ResolveStun();
        if (stun > 0f) _stunTimer = Mathf.Max(_stunTimer, stun);

        PopNumber(dealt);

        // Getting hit alerts a sight-capable foe: force aggro + reset the miss counter — unless a
        // sight cap keeps the player out of its view (a blinded foe feels the blow, not where it
        // came from), or the player is in another realm (nobody here to turn on, Realms.gdd §6).
        if (AggroUnlocked && InSightRange(CharacterController.LocalPlayer)
            && Fableland.Realms.Realm.SameAs(this, CharacterController.LocalPlayer)) { EnterAggro(); _missCount = 0; }

        // Single-player prototype: any damage a foe takes came from the player, so credit
        // "damage dealt" ult charge here for every source without threading a dealer ref.
        var player = CharacterController.LocalPlayer;
        player?.GainUltCharge(dealt * player.UltChargeDealtRate);

        // Feedback (T10 §4 stage 6): resolve how heavy the hit was, hold this foe for it, and
        // raise ONE cue — flash, shake and the rest are a listener's business. A foe that
        // dies is freed this frame, so it is not held.
        bool killed = _hp <= 0f;
        float score = FeedbackTable.ImpactScore(dealt, false, MaxHP);
        HitWeight weight = FeedbackTable.Resolve(hit.Weight, score);
        float held = killed ? 0f
            : ApplyHitStop(FeedbackTable.VictimStop(weight, score, false, FeedbackSettings.HitStop));
        CueBus.EmitHit(new HitCue(this, hit, weight, dealt, knockback, sourcePos, killed, held));

        if (killed) Die();
        return dealt;
    }

    /// <summary>Directional damage-taken multiplier (default none). Crab overrides for
    /// Soft Shell (2× from a source in the upward cone).</summary>
    protected virtual float IncomingDamageMult(Vector2 sourcePos) => 1f;

    /// <summary>Hazard tick: damage + knockback, no i-frame gate (see Hazard.cs).</summary>
    public void ApplyHazard(float damage, Vector2 knockback)
    {
        if (_dead || Invincible || !FeelsTheMap) return;
        if (damage > 0f)
        {
            float d = damage * DefenseMultiplier;
            DebugManager.Instance?.LogHazardDmg(d, GetType().Name);
            _hp -= d;
            PopNumber(d);
            _hurtTicks.Add(this, HurtSource.Hazard, d);   // a tick stops nobody
        }
        if (knockback != Vector2.Zero) AddImpulse(knockback);
        if (_hp <= 0f) Die();
    }

    // Only a map hazard lays these on a foe (Hazard.Deliver).
    public void AddFireStack(float amount) { if (FeelsTheMap) _fire.AddStack(amount); }
    public void AddFrozenStack(float amount) { if (FeelsTheMap) _frozenDebuff.AddStack(amount); }
    /// <summary>Add points to the Toxic stack (the acid's; capped at <see cref="ToxicStatus.MaxStack"/>).
    /// A foe the map does not touch takes none, as with fire; nor does one that cannot be hurt
    /// (a status is refused to an invincible body, KNOWLEDGE v0.15.8).</summary>
    public void AddToxicStack(float amount) { if (FeelsTheMap && !Invincible) _toxic.AddStack(amount); }
    /// <summary>Canonical Trapped root: movement is locked and new knockback is ignored,
    /// while the foe's skill logic may still run and gravity remains active.</summary>
    public void ApplyTrapped(float duration)
    {
        if (_dead || Invincible || duration <= 0f) return;
        _trappedTimer = Mathf.Max(_trappedTimer, duration);
        ExternalVel.X = 0f;
    }

    public void AddImpulse(Vector2 impulse)
    {
        if (Trapped) return;
        ExternalVel += impulse;
    }

    /// <summary>Remove this foe without awarding another damage event. Used only by
    /// authored execute effects after their normal damage has resolved.</summary>
    public void Execute()
    {
        if (_dead || Invincible) return;
        Die();
    }

    /// <summary>Kit-level burn DoT (distinct from the OnFire hazard debuff).</summary>
    public void SetBurning(float duration)
    {
        if (_dead || Invincible) return;   // v0.15.7: a fire patch re-lights every 0.25 s
        _burnTimer = Mathf.Max(_burnTimer, duration);
    }

    // ── Leaving unbeaten (KingdomOfHorror.gdd §4: a soul used up on its victim) ─────────────

    /// <summary>True once it has left the fight without being killed.</summary>
    public bool IsUsedUp { get; private set; }

    /// <summary>Raised once, on the tick it is used up: it is gone like a dead foe (freed this frame,
    /// out of the cap), but it is no kill. Whoever counts kills (a Slaughter wave) listens here.</summary>
    public event System.Action<BaseFoe> UsedUp;

    /// <summary>Leave the fight unbeaten: no <c>death</c> cue, no <see cref="OnDeath"/> (no drop, no
    /// spawn-on-death, no Last Breath), no husk and no credit — the cue <paramref name="action"/>
    /// instead, its size <paramref name="size"/> (its own radius when none). From then on it takes no
    /// hit, exactly as a dead foe.</summary>
    protected void UseUp(string action, Vector2 direction = default, float size = 0f)
    {
        if (_dead) return;
        _dead = true;
        IsUsedUp = true;
        _hitStop.Clear();
        StopLoops();
        CueBus.Emit(this, action, variant: CurrentLevel, size: size > 0f ? size : HitRadius, direction: direction);
        UsedUp?.Invoke(this);
        QueueFree();
    }

    // ── Death ────────────────────────────────────────────────────────────────────────
    private void Die()
    {
        if (_dead) return;
        _dead = true;
        _hitStop.Clear();
        StopLoops();
        CueBus.Emit(this, "death", variant: CurrentLevel);
        OnDeath();
        LeaveHusk();
        QueueFree();
    }

    /// <summary>
    /// A foe is freed the moment it dies — the arena's cap, every group and every check read
    /// that — so its <c>death</c> clip is played by a husk: the sprite and its player handed to
    /// a bare node that takes the foe's place in the picture, plays the clip once and fades
    /// (<see cref="FoeHusk"/>). It is drawn, and nothing else: no collision, no group, no cue.
    /// A foe with no <c>death</c> clip leaves none, as before.
    /// </summary>
    private void LeaveHusk()
    {
        // NOTE(animation): the one-shot "death" clip starts here, on a body that outlives the foe.
        if (Anim == null || Sprite == null || !Anim.HasAnimation(FoeHusk.Clip)) return;
        if (GetParent() is not Node parent) return;
        var husk = new FoeHusk { Name = Name + "Husk", ZIndex = ZIndex };
        parent.AddChild(husk);
        husk.GlobalTransform = GlobalTransform;
        Sprite.Modulate = Colors.White;   // the body's tints (telegraph, burn, evolution) die with it
        RemoveChild(Sprite);
        RemoveChild(Anim);
        husk.Adopt(Sprite, Anim);
    }

    /// <summary>Loot / on-death hook (FOES §7). Fired before QueueFree. Override to spawn
    /// babies (crab) or drop pickups, then call base.OnDeath().</summary>
    protected virtual void OnDeath()
    {
        // Loot content TBD — the architecture supports drops without knowing them yet.
    }

    // ── Visuals ────────────────────────────────────────────────────────────────────
    private void UpdateVisuals(float dt)
    {
        // Sprite.Modulate is this class's one tint channel: the evolution tell over the
        // resting tint (telegraph, frozen, burning). The hit flash is a separate channel
        // (FlashTint), and a foe no longer blinks when hit — blinking means "cannot be hit",
        // and a foe has no such window (Docs/Feedback.gdd §5).
        Color resting = RestingTint();
        if (_evolveFlashTimer > 0f)
        {
            _evolveFlashTimer -= dt;
            Sprite.Modulate = _evolveFlashTimer > 0f ? new Color(0.6f, 1f, 0.6f) : resting;
        }
        else Sprite.Modulate = resting;

        if (ShowDebugSight) QueueRedraw();
    }

    // ── Animation (50-ART-AUDIO §2: the same contract a fighter's kit follows) ─────────────

    /// <summary>The single drive point: pick this foe's clip from its state. Called once a tick,
    /// after movement, and not at all while a stun or a hit-stop holds the frame. No-op until a
    /// foe has clips; a subclass overrides it and calls <see cref="PlayAnim"/>.</summary>
    protected virtual void UpdateAnimator(float dt) { }

    /// <summary>The clip last asked for. Godot empties <c>CurrentAnimation</c> when a clip that
    /// does not loop ends, so a state machine keeps its own memory (as the fighters' does).</summary>
    protected string LastAnim { get; private set; } = "";

    /// <summary>True while the one-shot last asked for is still running.</summary>
    protected bool AnimRunning(string name) => Anim != null && LastAnim == name && Anim.IsPlaying();

    /// <summary>Ask for a clip by name. Nothing happens on a scene without it, so the same foe
    /// class runs with or without authored animation. <paramref name="restart"/> replays a clip
    /// that is already the current one.</summary>
    protected void PlayAnim(string name, bool restart = false)
    {
        if (Anim == null || !Anim.HasAnimation(name)) return;
        if (restart)
        {
            Anim.Stop();
            Anim.Play(name);
        }
        else if (Anim.CurrentAnimation != name && LastAnim != name)
        {
            Anim.Play(name);
        }
        LastAnim = name;
    }

    private Color RestingTint()
    {
        if (_telegraphActive) return _telegraphTint;
        if (_frozenDebuff.Active) return new Color(0.55f, 0.85f, 1f);
        if (_burnTimer > 0f || _fire.Active) return new Color(1f, 0.6f, 0.35f);
        if (_toxic.Active) return ToxicStatus.Tint;
        return Colors.White;
    }

    private void PopNumber(float amount) =>
        DamageNumberManager.Instance?.Pop(GlobalPosition + new Vector2(0f, -Units.Px(0.875f)), amount, false);

    // ── Feedback: identity, hit-stop, flash (Docs/Feedback.gdd §2, §4, §5) ───────────

    /// <summary>The content id this foe's cues are raised under — snake_case. Defaults to
    /// the class name; each foe states its own ("crab", "seagull").</summary>
    public virtual string FeedbackId => _feedbackId ??= FeedbackIds.FromTypeName(GetType().Name);

    /// <summary>What this body's cues fall back to: <c>foe</c>; a mission object that only
    /// takes hits overrides it to <c>objective</c>.</summary>
    public virtual string FeedbackClass => CueOwners.Foe;

    public Vector2 FeedbackCenter => GlobalPosition;
    public float FeedbackRadius => HitRadius;
    /// <summary>Where this foe's feet are, in world space.</summary>
    public Vector2 Feet => GlobalPosition + new Vector2(0f, FootOffset * Scale.Y);

    /// <summary>True while hit-stop holds this foe.</summary>
    public bool InHitStop => _hitStop.Active;

    public FeedbackState FeedbackState
    {
        get
        {
            if (_dead) return FeedbackState.Dead;
            FeedbackState state = StatusState();
            if (_hp <= MaxHP * FeedbackTable.LowHpRatio) state |= FeedbackState.LowHp;
            if (UseGravity && !IsOnFloor()) state |= FeedbackState.Airborne;
            if (_softVolumes.InMedium) state |= FeedbackState.Submerged;
            if (Invincible) state |= FeedbackState.Invulnerable;
            return state;
        }
    }

    private FeedbackState StatusState()
    {
        FeedbackState state = FeedbackState.None;
        if (_burnTimer > 0f) state |= FeedbackState.Burning;
        if (_fire.Active) state |= FeedbackState.OnFire;
        if (_frozenDebuff.Active) state |= FeedbackState.Frozen;
        if (_toxic.Active) state |= FeedbackState.Toxic;
        if (_trappedTimer > 0f) state |= FeedbackState.Trapped;
        if (_stunTimer > 0f) state |= FeedbackState.Stunned;
        return state;
    }

    /// <summary>Hold this foe still for a moment — hit-stop. GAMEPLAY: only the foe itself
    /// (its hit intake, its own blows) may call it, never a cue listener. Returns the seconds
    /// it is held from now (0 if it is free). Rules: <see cref="HitStopClock"/>.</summary>
    public float ApplyHitStop(float seconds) => _dead ? 0f : _hitStop.Request(seconds);

    /// <summary>Show the whole foe in one colour for a moment. It does not touch
    /// <c>Sprite.Modulate</c> (the telegraph, status and evolution tints) or <c>Visible</c>.</summary>
    public void FlashTint(Color tint, float seconds)
    {
        if (!_dead) _flash.Flash(this, tint, seconds);
    }

    // ── Debug sight drawing (mirrors CharacterController.ShowDebugRanges style) ──────
    public override void _Draw()
    {
        if (ShowDebugSight) DrawSight();
    }

    /// <summary>Override to draw the current sight shape in local space (FOES §3–4).</summary>
    protected virtual void DrawSight() { }
}
