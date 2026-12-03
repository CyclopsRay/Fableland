using Godot;
using Fableland.Data;
using Fableland.Run;

/// <summary>
/// PumpKing — Tank/Guard. Port of the Unity character (see Docs/PumpKing.gdd).
///
/// PASSIVE  Pumpkin Shell — pumping up (E) builds a shield pool (max 100, 20/stack)
///          active only in Normal state; entering Rolling or Soul clears it. Each
///          stack also grows the head visually and applies a linear move-speed
///          penalty (0%→40% at 5 stacks).
/// BA       Normal: throw the head (magazine 1, 1.5s reload); it bursts on the first thing it
///          touches (v0.15, <see cref="PumpKingHead"/>). Rolling (the head is out, in flight):
///          set it off in the air. Soul: no-op.
/// SHIFT    Soul Form (14s CD, no windup; v0.15) — the head on his neck bursts at once, a real
///          blast (a head in flight flies on; none while it reloads). Then 4s of free flight
///          at 10.5 m/s as an invincible soul.
/// E        Pump Up (0.5s inner CD, max 5 stacks) — Normal state only.
/// TAB IN   "Make way for the King" (v0.15, <see cref="OnSwitchedIn"/>): foes within his blast's
///          3 m are shoved out (no damage) and he arrives pumped once (+20 shell).
/// Q        The Black Prison (黑狱, a full ult ring) — a circle 8 m in radius where he aims
///          (8 m at most): 1 s of warning, then 4 s in which every foe inside is slowed, jumps
///          low, is silenced (skills and items) and blind past one cell, while pumpkins fly out of
///          its 3 m heart. Q again while it stands (free, once): its mouth opens, he blinks into
///          it and his head goes off there at its biggest. <see cref="BlackPrison"/>.
///
/// Animation automata mirrors the Unity "PumpKing" animator — idle/walk/jump/soul body
/// clips from the source art (no dead clip), and a stun loop made with Rika
/// (Tools/rika/jobs/pumpking.json); the neck-head child (NeckHead) is driven separately by
/// <see cref="SyncNeckHead"/> + <see cref="RefreshHeadVisual"/> rather than its own
/// AnimationPlayer, since its "animation" is just a static per-stage sprite + code-driven
/// scale, riding on the collar (<see cref="NeckSway"/>). `// NOTE(animation)` markers call
/// out where a future call-method track pass should move inline logic (mirrors the
/// Pomegraknight/PumpKingHead convention).
///
/// DEVIATIONS from the Unity source (called out inline where they occur):
///  - Soul Form entry resets pump stacks to 0 (not just the shield) — the GDD's Pump Up
///    section keeps shield == stacks×20 as an invariant; Unity only cleared the shield.
///  - No dead body clip exists in the delivered art — death freezes the last frame (base
///    gray tint carries the "dead" read). Unity had no stun clip either: a stun that lasts
///    plays the Rika loop (the stun rule, CharacterController.StunClip), and a stunned soul
///    holds its frame, the soul has no stun pose (<see cref="CanPlayStunClip"/>).
///  - Soul free-flight ignores transient knockback impulses and gravity while active
///    (ghost form), while continuous environmental velocities still apply — damage
///    still lands normally via TakeHit.
/// </summary>
public partial class PumpKing : CharacterController
{
    public override string FeedbackId => "pumpking";

    public enum PKState { Normal, Rolling, Soul }
    public PKState CurrentState { get; private set; } = PKState.Normal;

    [Export] public PackedScene PumpKingHeadScene;

    // ── His numbers (v0.16): Protagonists/PumpKing.json, read through N (T60 §4) ──────────────
    protected override string NumbersPath => PumpKingNumbers.Path;
    /// <summary>His kit's numbers. Until v0.16 step 2 BOSS PumpKing reads these too (it inherits
    /// the path); step 2 gives it its own file and overrides this.</summary>
    protected virtual PumpKingNumbers ReadNumbers() => Balance.Load<PumpKingNumbers>(NumbersPath);
    private PumpKingNumbers _numbers;
    protected PumpKingNumbers N => _numbers ??= ReadNumbers();   // lazy: the HUD may ask a cooldown before _Ready

    // In px and seconds at the use sites (and for BOSS PumpKing's brain, which reads them).
    public int MaxPumpStacks => N.Skill2.MaxStacks;
    public float ShieldPerPump => N.Skill2.ShieldPerStack;
    public float MaxMoveSpeedPenalty => N.Skill2.MoveSpeedPenaltyShare;
    public float SoulFormDuration => N.Skill1.DurationSec;
    public float SoulMoveSpeed => Units.Px(N.Skill1.SpeedMps);
    public float HeadLaunchSpeed => Units.Px(N.Ba.LaunchSpeedMps);
    public float ExplosionRadius => Units.Px(N.Shots.Head.Blast.RadiusM);
    public float ExplosionDamage => N.Shots.Head.Blast.Damage;
    public float ExplosionKnockback => Units.Px(N.Shots.Head.Blast.KnockbackMps);
    /// <summary>The two cooldowns BOSS PumpKing's <c>BeginFight</c> still sets for itself (until
    /// v0.16 step 2 moves them into Bosses/PumpKing.json); the file's otherwise.</summary>
    public float SoulCooldown { get => _soulCooldown ?? N.Skill1.CooldownSec; set => _soulCooldown = value; }
    public float PumpInnerCD { get => _pumpInnerCd ?? N.Skill2.CooldownSec; set => _pumpInnerCd = value; }
    private float? _soulCooldown, _pumpInnerCd;

    // Designer knob: head visual scale per pump-stack count (index = stacks).
    [Export] public float[] HeadScales = { 1.0f, 1.1f, 1.2f, 1.3f, 1.4f, 1.5f };

    // ── Q — the Black Prison: its numbers are his file's `ult` (the prison is handed them). ──
    /// <summary>The prison's numbers, for the prison he opens.</summary>
    public PumpKingPrison UltNumbers => N.Ult;
    /// <summary>The protagonist's cast range (m), for code with no PumpKing at hand: a check, and
    /// BOSS PumpKing's brain until v0.16 step 2.</summary>
    public static float PrisonCastRangeM => PumpKingNumbers.Protagonist.Ult.CastRangeM;
    /// <summary>The protagonist's recast blast multiplier, for checks.</summary>
    public static float UltBlastDamageScale => PumpKingNumbers.Protagonist.Ult.Recast.BlastDamageMult;

    /// <summary>The source his Soul Form holds invincibility under (golden rule 7: only this
    /// kit clears it; a mission's end gate is another source).</summary>
    public const string SoulInvincibleSource = "pumpking.soul";

    // Unity's headNeckOffset (0.6 m ⇒ 19 px) put the head at chest/waist height on
    // our sprites — the body art's collar sits ~28 px above origin (measured from the
    // idle frame's alpha bounds) and the head graphic's own half-height (~21.5 px at
    // scale 0.25) hangs below its anchor, so the neck anchor must sit above the collar
    // by that much: -48 px puts the chin right at the collar instead of at the waist.
    [Export] public Vector2 NeckOffset = new Vector2(0f, -Units.Px(1.5f));

    // Neck-head stage sub-sprites on pump_head_static_final.png (612x408), Godot regions.
    private static readonly Rect2[] NeckRegions =
    {
        new Rect2(26f, 18f, 152f, 172f),
        new Rect2(230f, 18f, 152f, 172f),
        new Rect2(429f, 19f, 155f, 171f),
        new Rect2(24f, 218f, 156f, 172f),
        new Rect2(227f, 218f, 155f, 172f),
        new Rect2(426f, 219f, 159f, 171f),
    };

    private int _pumpStacks;
    private float _shield;
    public override float Shield => _shield;
    private float _pumpCd;
    private float _soulCd;
    private float _soulActive;
    private float _baseMoveSpeed;
    private float _baTelegraph;

    /// <summary>The heads of his last throw still out (one for him; the BOSS throws a spread).</summary>
    private readonly System.Collections.Generic.List<PumpKingHead> _heads = new();
    private BlackPrison _prison;
    private bool _neckShown = true;
    private Sprite2D _neckHead;
    private AtlasTexture _neckAtlas;
    private Vector2 _neckBaseScale;
    private Vector2 _neckRest;
    private Vector2 _neckSway;

    /// <summary>How far his collar stands from where the idle frame has it, in pixels of his
    /// reference sheet (<c>Pump_idle_1</c>, the sprite's scene scale): the head rides on it.
    /// Every clip keys it, (0, 0) where the collar keeps still; the stun loop keys it frame by
    /// frame, measured on its sheet. A sheet's pixels, not the world's, so a change of the
    /// world's scale needs no new key (the rule of <see cref="CharacterController.SpriteFit"/>).
    /// Mirrored with the body.</summary>
    [Export]
    public Vector2 NeckSway
    {
        get => _neckSway;
        set
        {
            _neckSway = value;
            PlaceNeckHead();
        }
    }

    // ── Read-only kit state (the HUD, tests, and a BOSS variant's brain read these) ──
    public int PumpStacks => _pumpStacks;
    /// <summary>The head is on his neck and the magazine can fire it.</summary>
    public bool HeadReady => CurrentState == PKState.Normal && _heads.Count == 0 && Ammo != null && Ammo.CanUse;
    /// <summary>A thrown head is still out there, in flight.</summary>
    public bool HasLiveHead => FirstLiveHead() != null;
    /// <summary>How many heads of his are in flight now.</summary>
    public int LiveHeadCount
    {
        get
        {
            int n = 0;
            foreach (PumpKingHead head in _heads) if (IsInstanceValid(head) && !head.Exploded) n++;
            return n;
        }
    }
    /// <summary>Where the live head is (only meaningful while <see cref="HasLiveHead"/>).</summary>
    public Vector2 LiveHeadPosition => FirstLiveHead()?.GlobalPosition ?? GlobalPosition;

    /// <summary>How many heads one throw sends, and the angle between two of them (degrees),
    /// spread about the aim. One for him; the BOSS throws a spread (FOES.gdd §8.3).</summary>
    protected virtual int HeadsPerThrow => 1;
    protected virtual float HeadSpreadDegrees => 0f;

    private PumpKingHead FirstLiveHead()
    {
        foreach (PumpKingHead head in _heads)
            if (IsInstanceValid(head) && !head.Exploded) return head;
        return null;
    }
    public bool SoulReady => _soulCd <= 0f && CurrentState != PKState.Soul;
    public bool PumpReady => CurrentState == PKState.Normal && _pumpCd <= 0f && _pumpStacks < MaxPumpStacks;
    /// <summary>Soul Form has been cast and has not ended (it has had no windup since v0.15).</summary>
    public bool SoulCommitted => CurrentState == PKState.Soul;
    /// <summary>Seconds of Soul Form left (0 when he is not a soul).</summary>
    public float SoulRemaining => CurrentState == PKState.Soul ? Mathf.Max(0f, _soulActive) : 0f;
    /// <summary>Where a fired head leaves his body.</summary>
    public Vector2 HeadLaunchPoint => FirePoint != null ? FirePoint.GlobalPosition : GlobalPosition + NeckOffset;
    /// <summary>The Black Prison he opened, while it stands (warning included); null otherwise.</summary>
    public BlackPrison Prison => _prison != null && IsInstanceValid(_prison) && !_prison.Over ? _prison : null;
    /// <summary>Q would open a prison now: the ring is full and none of his stands.</summary>
    public bool UltReady => UltCharge >= MaxUltCharge && Prison == null;

    // HUD skill-icon cooldowns: Shift = Soul Form, E = Pump Up.
    public override (float Remaining, float Max) ShiftCooldown => (_soulCd, ScaleCooldown(SoulCooldown));
    public override (float Remaining, float Max) ESkillCooldown => (_pumpCd, ScaleCooldown(PumpInnerCD));

    /// <summary>The magazine this body uses. The BOSS variant answers with its own
    /// table row: it is not the protagonist (FOES.gdd §8).</summary>
    protected virtual CharacterAmmoDef AmmoDefinition => null;   // the protagonist's is his file's `magazine` (the base plays it)

    protected override void InitCharacter()
    {
        _baseMoveSpeed = MoveSpeed;   // the body (speed, jumps) and the magazine are his file's: the base played them
        if (AmmoDefinition is { } own) ConfigureAmmo(own, "PumpKing");   // BOSS PumpKing's BossTable magazine, until step 2

        _neckHead = GetNode<Sprite2D>("NeckHead");
        _neckBaseScale = _neckHead.Scale;
        _neckRest = _neckHead.Position;

        // The NeckHead's AtlasTexture is a shared resource — mutating .Region in place
        // would corrupt every PumpKing instance sharing it. Duplicate once per-instance.
        _neckAtlas = (AtlasTexture)_neckHead.Texture.Duplicate();
        _neckHead.Texture = _neckAtlas;

        BuildNeckRig();   // PumpKing.Neck.cs: the seat, the collar's front
        RefreshHeadVisual(0);
    }

    // Background-CD persistence (NODES §3.3): save/load per-skill cooldown remaining
    // so benched protagonists' cooldowns tick down at the reduced rate.
    public override void SaveCooldownsToState(ProtagonistState p)
    {
        if (p == null) return;
        p.ShiftCdRemaining = _soulCd;
        p.ESkillCdRemaining = _pumpCd;
    }

    public override void LoadCooldownsFromState(ProtagonistState p)
    {
        if (p == null) return;
        _soulCd = p.ShiftCdRemaining;
        _pumpCd = p.ESkillCdRemaining;
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        TickTimers((float)delta);
        if (_shieldCueTimer > 0f) _shieldCueTimer -= (float)delta;
        // On every frame he lives, a held or stunned one too: the base does not ask the
        // animator for a clip then, and the head must still blink, tint, turn and sway with
        // the body (the stun loop moves the collar).
        if (!Dead)
        {
            TickNeck((float)delta);
            SyncNeckHead();
        }
    }

    private void TickTimers(float dt)
    {
        if (_pumpCd > 0f) _pumpCd -= dt;
        if (_soulCd > 0f) _soulCd -= dt;
        if (_baTelegraph > 0f) _baTelegraph -= dt;
        PruneHeads();

        if (_soulActive > 0f)
        {
            _soulActive -= dt;
            if (_soulActive <= 0f) ExitSoul();
        }
    }

    protected override void OnAmmoReloaded(int restored)
    {
        _neckShown = true;
        RefreshHeadVisual(_pumpStacks);   // stacks are 0 after any fire, but stay faithful to state
    }

    // ── BA — Throw Head / Air Burst ────────────────────────────────────────
    protected override void HandleBA()
    {
        switch (CurrentState)
        {
            case PKState.Normal:
                if (_heads.Count == 0 && PumpKingHeadScene != null && TryConsumeAmmo())
                    FireHead(ResolveLaunchDirection());
                break;
            case PKState.Rolling:
                // The air burst: the heads go off where they are, before they touch anything.
                foreach (PumpKingHead head in _heads.ToArray())
                    if (IsInstanceValid(head) && !head.Exploded) head.Explode("air");
                break;
            case PKState.Soul:
                break;
        }
    }

    private void FireHead(Vector2 dir)
    {
        // Capture the visual scale BEFORE resetting stacks below.
        int stacks = _pumpStacks;
        // Carry PumpKing's own momentum into the throw (a head thrown while running forward
        // flies farther than one thrown standing still).
        Vector2 launch = dir * HeadLaunchSpeed + Velocity;
        int count = Mathf.Max(1, HeadsPerThrow);
        float spread = Mathf.DegToRad(HeadSpreadDegrees);
        for (int k = 0; k < count; k++)
        {
            // Spread about the aim, each head inside the firing segments.
            Vector2 d = count == 1 ? dir : ClampToFiringSegments(dir.Rotated((k - (count - 1) * 0.5f) * spread), Facing);
            PumpKingHead head = null;
            head = SpawnHead(d * HeadLaunchSpeed + Velocity, stacks, () => HandleHeadResolved(head));
            if (head != null) _heads.Add(head);
        }
        if (_heads.Count == 0) return;

        LoseHead();
        _baTelegraph = 0.15f;
        CurrentState = PKState.Rolling;
        // NOTE(animation): a throw clip (the head lifted off and bowled) would start here.
        // Variant: the head's size, 1 (no pumps) to 6 (five).
        CueBus.Emit(this, "ba.throw", variant: stacks + 1, size: ExplosionRadius, magnitude: launch.Length(),
            direction: dir, at: HeadLaunchPoint);
    }

    /// <summary>A head of his, at his neck, flying at <paramref name="velocity"/>. It fights on
    /// his side: the player's PumpKing throws at foes, the BOSS at the player. Its blast is
    /// owned by the head, so it lands even after a Tab switch frees this body.</summary>
    private PumpKingHead SpawnHead(Vector2 velocity, int stacks, System.Action onResolved)
    {
        if (PumpKingHeadScene == null || GetParent() == null) return null;
        var head = PumpKingHeadScene.Instantiate<PumpKingHead>();
        GetParent().AddChild(head);
        head.GlobalPosition = HeadLaunchPoint;
        head.Init(velocity, this, HeadScales[Mathf.Clamp(stacks, 0, HeadScales.Length - 1)], DamageDealtMultiplier,
            ExplosionRadius, ExplosionDamage * DamageDealtMultiplier, ExplosionKnockback,
            onResolved, Side, N.Shots.Head);
        return head;
    }

    /// <summary>The head has left his neck (thrown, or burst there): the pumps and the shell
    /// they built go with it, and his neck stands empty until the magazine reloads.</summary>
    private void LoseHead()
    {
        _pumpStacks = 0;
        _shield = 0f;
        NotifyHpChanged();
        RefreshPassive();
        RefreshHeadVisual(0);
        _neckShown = false;
    }

    /// <summary>Callback from every resolved head explosion. Damage is resolved by the
    /// surviving head itself, so this state-only callback remains safe after Tab removes
    /// the PumpKing body; it still starts the shared reload in persisted run state.</summary>
    private void HandleHeadResolved(PumpKingHead head)
    {
        _heads.Remove(head);
        if (_heads.Count > 0) return;   // a throw resolves with its last head
        RequestAmmoReload();
        if (CurrentState == PKState.Rolling) CurrentState = PKState.Normal;
    }

    /// <summary>A head freed without going off (its world ended) resolves as if it had.</summary>
    private void PruneHeads()
    {
        if (_heads.Count == 0) return;
        bool any = false;
        for (int i = _heads.Count - 1; i >= 0; i--)
            if (!IsInstanceValid(_heads[i])) { _heads.RemoveAt(i); any = true; }
        if (!any || _heads.Count > 0) return;
        RequestAmmoReload();
        if (CurrentState == PKState.Rolling) CurrentState = PKState.Normal;
    }

    // ── Shift — Soul Form ────────────────────────────────────────────────────
    /// <summary>
    /// v0.15 (the owner): the head on his neck bursts at once — a real blast, his head's (3 m,
    /// 50, the shove), at his neck; it spends the magazine, which reloads while he flies — and he
    /// is an invincible soul for <see cref="SoulFormDuration"/>. No windup. Round 2 (the owner:
    /// "If it's flying, it doesn't matter. Only if the head is on his neck then explode"): a head
    /// in flight flies on and goes off on its contact as usual; none bursts while it reloads.
    /// </summary>
    protected override void HandleSkill1()
    {
        if (_soulCd > 0f || CurrentState == PKState.Soul) return;

        _soulCd = ScaleCooldown(SoulCooldown);
        bool burst = BurstHead();
        EnterSoul();
        // NOTE(animation): the soul clip starts on the next frame (UpdateAnimator); a "soul
        // leaves the coat" clip (Pump_body/Pump_enter_soul.png) would start here.
        CueBus.Emit(this, "s1.cast", variant: burst ? 1 : 0, magnitude: SoulFormDuration, size: HitRadius,
            at: HeadLaunchPoint);
    }

    /// <summary>The head on his neck goes off for the soul's leaving (its blast cue is tagged
    /// <c>soul</c>). False when there was none on it: thrown (it flies on) or reloading.</summary>
    private bool BurstHead()
    {
        if (CurrentState != PKState.Normal || _heads.Count != 0 || !TryConsumeAmmo()) return false;
        PumpKingHead neck = null;
        neck = SpawnHead(Vector2.Zero, _pumpStacks, () => HandleHeadResolved(neck));
        if (neck == null) return false;
        LoseHead();
        neck.Explode("soul");                     // at his neck: the reload starts from here
        return true;
    }

    private void EnterSoul()
    {
        // DEVIATION from Unity (deliberate): Unity cleared only the shield on Soul
        // entry and let pump stacks persist; the GDD's Pump Up section says stacks
        // reset too, so we follow the GDD to keep the shield == stacks×20 invariant.
        _pumpStacks = 0;
        _shield = 0f;
        NotifyHpChanged();
        RefreshPassive();
        RefreshHeadVisual(0);
        CurrentState = PKState.Soul;
        _soulActive = SoulFormDuration;
        SetInvincible(SoulInvincibleSource, true);
        ForgetBaseMotion();
        CueBus.Start(this, "s1.soul", size: HitRadius, magnitude: SoulFormDuration);
    }

    /// <summary>The stun loop draws his body; a soul is held on its frame instead. (Since v0.15
    /// a soul is invincible and cannot be stunned, and Shift cannot be pressed in a stun; the
    /// rule stays for whatever stuns past invincibility.)</summary>
    protected override bool CanPlayStunClip => CurrentState != PKState.Soul;

    private void ExitSoul()
    {
        // Nothing of his can be out when the soul ends: Shift burst the head that was, and BA
        // does nothing in Soul Form. The magazine reloaded in flight, so he usually comes back
        // with his head on (OnAmmoReloaded showed it; SyncNeckHead hid it while he flew).
        CurrentState = HasLiveHead ? PKState.Rolling : PKState.Normal;
        if (CurrentState == PKState.Normal) _heads.Clear();
        SetInvincible(SoulInvincibleSource, false);
        ForgetBaseMotion();
        CueBus.Stop(this, "s1.soul");
        CueBus.Emit(this, "s1.end", variant: _neckShown ? 2 : 1, size: HitRadius);   // 2: his head is back on
    }

    public override void _ExitTree()
    {
        // Leaving mid-flight (a Tab switch): end the loop this body started.
        if (CurrentState == PKState.Soul) CueBus.Stop(this, "s1.soul");
        base._ExitTree();
    }

    // ── E — Pump Up ──────────────────────────────────────────────────────────
    protected override void HandleSkill2()
    {
        if (CurrentState != PKState.Normal) return;
        if (_pumpStacks >= MaxPumpStacks) return;
        if (_pumpCd > 0f) return;   // pumping during reload IS allowed, as in Unity

        _pumpCd = ScaleCooldown(PumpInnerCD);
        Pump();
    }

    /// <summary>One pump: a stack, its shell, the head a size bigger, a little slower.</summary>
    private void Pump()
    {
        _pumpStacks++;
        _shield = Mathf.Min(_shield + ShieldPerPump, MaxPumpStacks * ShieldPerPump);
        NotifyHpChanged();
        RefreshPassive();
        RefreshHeadVisual(_pumpStacks);
        // NOTE(animation): a pump clip (his chest heaves, the head swells) would start here.
        CueBus.Emit(this, "s2.pump", variant: _pumpStacks, size: _neckHead.Scale.Y, magnitude: _shield,
            at: _neckHead.GlobalPosition);
    }

    // ── Q — the Black Prison (黑狱) ──────────────────────────────────────────
    /// <summary>
    /// With a full ring and no prison of his standing: open one where he aims, at most
    /// <see cref="PrisonCastRangeM"/> away, and spend the whole ring. While his prison stands:
    /// the recast — free, once, only after its warning (<see cref="BlackPrison.Recast"/>). One
    /// prison at a time: a full ring waits for the standing one to end.
    /// </summary>
    protected override void HandleSkillUlt()
    {
        BlackPrison standing = Prison;
        if (standing != null)
        {
            // NOTE(animation): the recast's windup clip (he is drawn toward the mouth) starts here.
            if (standing.Recast()) CueBus.Emit(this, "ult.recast", magnitude: N.Ult.Recast.MouthSec,
                direction: (standing.Centre - GlobalPosition).Normalized());
            return;
        }
        if (UltCharge < MaxUltCharge || GetParent() == null) return;

        Vector2 centre = ClampPrisonCentre(GlobalPosition, Controls.AimPoint(this), Units.Px(N.Ult.CastRangeM));
        DrainUltCharge(UltCharge);
        var prison = new BlackPrison { Name = "BlackPrison" };
        GetParent().AddChild(prison);
        prison.Begin(this, centre, Units.Px(N.Ult.RadiusM), ExplosionRadius, DamageDealtMultiplier);
        _prison = prison;
        // NOTE(animation): the cast clip (he reaches toward the circle) starts here.
        CueBus.Emit(this, "ult.cast", size: prison.Radius, magnitude: N.Ult.WarnSec,
            direction: (centre - GlobalPosition).Normalized());
    }

    /// <summary>Where a prison aimed at <paramref name="aim"/> from <paramref name="from"/> goes:
    /// the aim itself, or the point <paramref name="range"/> along the same line when the aim is
    /// farther. Static so a brain (and a check) can ask before pressing.</summary>
    public static Vector2 ClampPrisonCentre(Vector2 from, Vector2 aim, float range)
    {
        Vector2 to = aim - from;
        return to.Length() <= range ? aim : from + to.Normalized() * range;
    }

    /// <summary>
    /// The recast lands (<see cref="BlackPrison"/>, when its mouth has opened): he blinks into his
    /// mouth at the centre of the prison's horror world — into the realm if he stood outside it,
    /// across it if inside — on the nearest spot his body fits, arriving still. His head goes off
    /// there at its biggest: his head's blast radius (the prison's heart), <see cref="UltBlastDamageScale"/>×
    /// the head's damage, no shove. It costs no head: the magazine is not touched.
    /// </summary>
    public void LandInPrisonMouth(BlackPrison prison)
    {
        Fableland.Realms.RealmInstance realm = prison?.Realm;
        if (realm == null) return;
        // Where he blinks from, in the prison's own world: from outside, his projected spot.
        Vector2 from = realm.Holds(this) ? GlobalPosition : realm.ToSub(GlobalPosition);
        Vector2 mouth = realm.Space.Anchor;
        if (!realm.Admit(this, mouth)) return;
        Vector2 spot = GlobalPosition;
        RestoreMovementVelocityState(Vector2.Zero, Vector2.Zero);
        CueBus.Emit(this, "ult.blink", magnitude: from.DistanceTo(spot), direction: (spot - from).Normalized(), at: spot);

        float damage = ExplosionDamage * N.Ult.Recast.BlastDamageMult * DamageDealtMultiplier;
        CueBus.EmitAt(FeedbackId, "ult.blast", mouth, this, Side, size: prison.Heart, magnitude: damage,
            ownerClass: FeedbackClass);
        foreach (ICombatTarget target in CombatTargets.HostileTo(GetTree(), Side))
        {
            if (target.GlobalPosition.DistanceTo(mouth) - target.HitRadius > prison.Heart) continue;
            ReportDamageDealt(target.TakeHit(new HitInfo(damage, Vector2.Zero).FromRanged(this, "ult.blast"), mouth));
        }
    }

    private void RefreshPassive()
    {
        float t = (float)_pumpStacks / MaxPumpStacks;
        MoveSpeed = _baseMoveSpeed * (1f - MaxMoveSpeedPenalty * t);
    }

    /// <summary>Shield absorbs damage after DefenseMultiplier and TempHP, before HP
    /// loss. Only ever non-zero in Normal state — Fire/Soul clear it.</summary>
    private const float ShieldCueInterval = 0.1f;
    private float _shieldCueTimer;
    private float _shieldCueAbsorbed;

    protected override float AbsorbDamage(float damage)
    {
        damage = base.AbsorbDamage(damage);   // TempHP absorbs first
        if (_shield <= 0f || damage <= 0f) return damage;
        float absorbed = Mathf.Min(_shield, damage);
        _shield -= absorbed;
        NotifyHpChanged();
        // The shell takes the blow (tag "break" on the one that empties it). His head keeps its
        // size: the pumps are spent by a throw or the soul, not by the shell's wear.
        // A burn reaches the shell every frame: one cue a tenth of a second at most, but the
        // blow that empties it always speaks (v0.15.7, the review).
        _shieldCueAbsorbed += absorbed;
        if (_shield <= 0f || _shieldCueTimer <= 0f)
        {
            CueBus.Emit(this, "shield.hit", magnitude: _shieldCueAbsorbed, size: _shield,
                tag: _shield <= 0f ? "break" : null, at: _neckHead.GlobalPosition);
            _shieldCueAbsorbed = 0f;
            _shieldCueTimer = ShieldCueInterval;
        }
        return damage - absorbed;
    }

    private void RefreshHeadVisual(int stacks)
    {
        _headStage = Mathf.Clamp(stacks, 0, NeckRegions.Length - 1);
        _neckAtlas.Region = NeckRegions[_headStage];
        PlaceNeckHead();   // its scale and place are the rig's (PumpKing.Neck.cs)
    }

    // ── Soul free-flight ─────────────────────────────────────────────────────
    public override void _PhysicsProcess(double delta)
    {
        if (CurrentState == PKState.Soul)
        {
            // Soul Form flies on its own and never reaches the base tick, so it counts its
            // hit-stop down here: a stopped soul holds like any other body (Feedback.gdd §4).
            if (HoldForHitStop((float)delta)) return;
            SoulFlight((float)delta);
            return;
        }
        base._PhysicsProcess(delta);
    }

    /// <summary>The soul writes <c>Velocity</c> itself and never runs the base tick, so the base's
    /// velocity channels would stand still under it: the jump or fall he cast from, and every
    /// impulse taken while invincible (a tsunami's pushes, a shove), would wait there and be
    /// released when the soul ends, or handed to a body switched in mid-flight (v0.15.7, the
    /// review). Emptied when the soul starts, on each of its ticks and when it ends. A soul is
    /// not carried by water either: the current the base tick last saw would carry him all
    /// flight, anywhere. Other continuous pulls (a sun, a prison) still apply.</summary>
    private void ForgetBaseMotion()
    {
        RestoreMovementVelocityState(Vector2.Zero, Vector2.Zero);
        ClearContinuousExternalVelocity(SoftVolumeFlowSource);
    }

    private void SoulFlight(float dt)
    {
        ForgetBaseMotion();
        float h = 0f, v = 0f;
        if (!Dead && !ControlsLocked)
        {
            if (Controls.Held(ControlAction.MoveLeft)) h -= 1f;
            if (Controls.Held(ControlAction.MoveRight)) h += 1f;
            if (Controls.Held(ControlAction.Jump)) v -= 1f;        // Space = up
            if (Controls.Held(ControlAction.MoveDown)) v += 1f;    // S = down
        }

        // Accepted simplification: during Soul, transient knockback/gravity don't
        // apply; source-keyed environmental movement (such as a Blackhole) does. A soul flies
        // at the share of speed the rules leave a walker (a Black Prison, a seal): flying is
        // moving too.
        Vector2 dir = new Vector2(h, v);
        Velocity = (dir != Vector2.Zero ? dir.Normalized() * SoulMoveSpeed * MoveSpeedScale : Vector2.Zero)
            + ContinuousExternalVelocity;
        MoveAndSlide();

        if (h > 0.01f) { Facing = 1f; Sprite.FlipH = false; }
        else if (h < -0.01f) { Facing = -1f; Sprite.FlipH = true; }
        else if (!Dead && !ControlsLocked) FaceByHint();
    }

    /// <summary>World-space aim constrained to two firing segments — front (−60°..60°)
    /// and back (120°..240°), Y-up convention. Clamps to the nearest segment edge when
    /// the raw mouse aim falls in a forbidden gap.</summary>
    private Vector2 ResolveLaunchDirection()
    {
        return ClampToFiringSegments(Controls.AimPoint(this) - GlobalPosition, Facing);
    }

    /// <summary>The firing-segment rule on its own (front −60°..60°, back 120°..240°,
    /// Y-up): an aim inside a segment is kept, one in a gap snaps to the nearer edge.
    /// Static so a brain can ask what a throw will really be before it commits to it.</summary>
    public static Vector2 ClampToFiringSegments(Vector2 v, float facing)
    {
        if (v.LengthSquared() < 0.0001f) return new Vector2(facing, 0f);

        float deg = Mathf.RadToDeg(Mathf.Atan2(-v.Y, v.X));   // Y-up degrees, -180..180

        bool front = deg >= -60f && deg <= 60f;
        bool back = deg >= 120f || deg <= -120f;
        if (front || back) return v.Normalized();

        float snapDeg;
        if (deg > 60f && deg < 120f)          // upper gap
            snapDeg = (deg - 60f <= 120f - deg) ? 60f : 120f;
        else                                  // lower gap: -120 < deg < -60
            snapDeg = (deg - (-120f) <= -60f - deg) ? -120f : -60f;

        float rad = Mathf.DegToRad(snapDeg);
        return new Vector2(Mathf.Cos(rad), -Mathf.Sin(rad));
    }

    // ── Animation automata ───────────────────────────────────────────────────
    protected override void UpdateAnimator(float dt)
    {
        if (Dead) { Anim?.Pause(); return; }   // no dead clip in the source art; freeze + base gray tint

        if (CurrentState == PKState.Soul) { PlayAnim("soul"); return; }
        if (!IsOnFloor()) { PlayAnim("jump"); return; }

        if (Mathf.Abs(Velocity.X) > Units.Px(0.25f)) PlayAnim("walk");
        else PlayAnim("idle");
    }

    // ── Tab in — "Make way for the King" ─────────────────────────────────────
    /// <summary>
    /// His landing on a Tab switch (v0.15, PumpKing.gdd): the King does not share his ground.
    /// Every body he fights whose hit circle is within his blast's radius of him is shoved
    /// straight out at the blast's knockback, with no damage (no hit: no hit-stop, no stun, no
    /// i-frames), and he arrives pumped his file's <c>arrival.pumps</c> time(s): +20 shell, his head
    /// a size up, a little slower. Only in Normal state with a pump to spare — a body switched
    /// in is always Normal.
    /// </summary>
    protected override void OnSwitchedIn()
    {
        int shoved = 0;
        foreach (ICombatTarget foe in CombatTargets.HostileTo(GetTree(), Side))
        {
            Vector2 to = foe.GlobalPosition - GlobalPosition;
            float distance = to.Length();
            if (distance - foe.HitRadius > ExplosionRadius || foe.Invincible) continue;
            // Not a hit, so TakeHit's poise is applied here: a fighter's (a BOSS's 0.4) scales the
            // shove; a foe takes it whole, as it takes a blow's knockback (v0.15.7, the review).
            float poise = foe is CharacterController body ? body.KnockbackTakenScale : 1f;
            foe.AddImpulse((distance > 0.01f ? to / distance : new Vector2(Facing, 0f)) * ExplosionKnockback * poise);
            shoved++;
        }
        for (int i = 0; i < N.Arrival.Pumps && CurrentState == PKState.Normal && _pumpStacks < MaxPumpStacks; i++) Pump();
        CueBus.Emit(this, "switch.land", variant: shoved, size: ExplosionRadius, magnitude: ExplosionKnockback,
            direction: Vector2.Down, at: GlobalPosition + new Vector2(0f, HitRadius));
    }

    // ── Range telegraphs ─────────────────────────────────────────────────────
    protected override void DrawDebug()
    {
        bool hot = _baTelegraph > 0f;
        Color col = hot ? new Color(0.2f, 0.9f, 1f, 0.95f) : new Color(0.2f, 0.9f, 1f, 0.35f);
        float w = hot ? 4f : 2f;

        // Both firing segments (front + back), vertically symmetric so Y-down flip
        // maps them onto themselves.
        DrawConeLocal(ExplosionRadius, 0f, Mathf.DegToRad(60f), col, w);
        DrawConeLocal(ExplosionRadius, Mathf.Pi, Mathf.DegToRad(60f), col, w);

        // Explosion radius ring around self.
        DrawArc(Vector2.Zero, ExplosionRadius, 0f, Mathf.Tau, 48, new Color(1f, 0.5f, 0.1f, 0.4f), Units.ViewPx(2f));

        // TODO(art): the Black Prison's aim preview (PumpKing.gdd). While Q would open one: where
        // it would go, and how far it can. The player's only: a boss's aim is his brain's business.
        if (UltReady && !Dead && Side == CombatSide.Player)
        {
            Vector2 centre = ClampPrisonCentre(GlobalPosition, Controls.AimPoint(this), Units.Px(N.Ult.CastRangeM)) - GlobalPosition;
            DrawArc(centre, Units.Px(N.Ult.RadiusM), 0f, Mathf.Tau, 160, new Color(0.85f, 0.2f, 0.23f, 0.7f), Units.ViewPx(2f));
            DrawArc(centre, ExplosionRadius, 0f, Mathf.Tau, 48, new Color(0.85f, 0.2f, 0.23f, 0.35f), Units.ViewPx(1f));   // its heart
            DrawArc(Vector2.Zero, Units.Px(N.Ult.CastRangeM), 0f, Mathf.Tau, 96, new Color(0.85f, 0.2f, 0.23f, 0.18f), Units.ViewPx(1f));
        }
    }
}
