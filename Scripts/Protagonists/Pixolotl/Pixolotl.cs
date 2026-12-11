using Godot;
using System.Collections.Generic;
using Fableland.Data;
using Fableland.Run;

/// <summary>
/// Pixolotl — temporal lower-ground controller. Her two skills are mutually exclusive: E
/// accelerates only her local simulation; Shift, held, winds the whole field's tape back
/// (<c>Pixolotl.Rewind.cs</c>, <see cref="RewindTimeline"/>).
/// </summary>
public partial class Pixolotl : CharacterController
{
    public override string FeedbackId => "pixolotl";

    private enum TemporalState { Normal, EActive, ShiftRewind, ShiftRecovery }

    [Export] public PackedScene BubbleScene;

    private readonly List<PixolotlBubble> _bubblePool = new();
    private TemporalState _state;
    private float _frameTimer;
    private float _shiftCd;
    private float _eCd;
    private float _recoveryTimer;
    private float _eRealTimer;
    private int _eFramesGenerated;

    // ── Animation ────────────────────────────────────────────────────────────────────
    // Her clips are data: Tools/rika/animators/pixolotl.json, written into the scene by
    // Tools/rika/animator.py. A one-shot plays to its end before the states below pick a
    // clip again; anything she DOES (a volley, E, Shift, being hit) replaces it at once.
    // Her sheets draw her at two sizes (the older ones 235.5 px tall, the Rika clips 192), so
    // every clip keys the base class's SpriteFit, a ratio, and none keys Sprite2D:scale.
    private static readonly HashSet<string> OneShots = new() { "attack", "hurt", "overcharge", "super" };

    // ── Her numbers (T60 §4): Data/Balance/Protagonists/Pixolotl.json, through this instance ──
    protected override string NumbersPath => PixolotlNumbers.Path;
    /// <summary>A subclass whose file adds sections (a boss) reads its own type here.</summary>
    protected virtual PixolotlNumbers ReadNumbers() => Balance.Load<PixolotlNumbers>(NumbersPath);
    private PixolotlNumbers _numbers;
    /// <summary>Read once, the first time anything asks: the HUD may ask a cooldown, and the
    /// tape is asked for in <c>_EnterTree</c>, before <c>_Ready</c>.</summary>
    protected PixolotlNumbers N => _numbers ??= ReadNumbers();
    /// <summary>The same numbers, for what she makes — her bubbles, her ultimate's bubble.</summary>
    public PixolotlNumbers Numbers => N;
    private const float WalkSpeedThresholdMps = 0.25f;   // Unity: Speed > 0.1

    public override float LocalTimeRate => _state == TemporalState.EActive
        ? N.Skill2.LocalTimeMult
        : LocalTime.DefaultRate;

    public override (float Remaining, float Max) ShiftCooldown => (_shiftCd, ScaleCooldown(N.Skill1.CooldownSec));
    public override (float Remaining, float Max) ESkillCooldown => (_eCd, ScaleCooldown(N.Skill2.CooldownSec));
    // ── Views for a boss's brain and the checks (v0.19.3): what state her skills are in. ──
    /// <summary>Her Shift has her: the plant, or the tape rolling.</summary>
    public bool ShiftHeld => _state == TemporalState.ShiftRewind;
    /// <summary>Sobrecarga runs: her clock is fast, and Shift is banned until it ends.</summary>
    public bool Overcharged => _state == TemporalState.EActive;
    /// <summary>No skill has her, nor Shift's recovery: Shift or E may start.</summary>
    public bool SkillsIdle => _state == TemporalState.Normal;
    /// <summary>Bubbles in her pool that are not in the air: a volley fires one per angle, as many as there are.</summary>
    public int BubblesAtHand
    {
        get
        {
            int free = 0;
            foreach (PixolotlBubble bubble in _bubblePool)
                if (IsInstanceValid(bubble) && !bubble.Active) free++;
            return free;
        }
    }
    /// <summary>The bubble of her last ultimate while it is still on the field, else null.</summary>
    public PixolotlTimeBubble LastTimeBubble => _lastTimeBubble != null && IsInstanceValid(_lastTimeBubble) ? _lastTimeBubble : null;
    private PixolotlTimeBubble _lastTimeBubble;

    // E expressly permits movement and Branquias, but no other arena action. Shift and
    // its recovery lock controls as well, so all three non-Normal states reject these.
    public override bool CanSwitchProtagonist => _state == TemporalState.Normal;
    public override bool CanUseHeldItem => _state == TemporalState.Normal;
    // While Shift is held the tape moves her, not her own physics; the velocity the tape
    // hands back at the arrival is kept through recovery and resumes when recovery ends.
    public override bool LocksPhysicalMotion => _state is TemporalState.ShiftRewind or TemporalState.ShiftRecovery;

    protected override void InitCharacter()
    {
        // Her body and her magazine are already played from her file (the base, at _Ready).
        RegisterExistingBubbles();
        WarmBubblePool();
        MakeHoverShadow();

        DirectDamageTaken += OnDirectDamageTaken;
        Died += OnDied;
    }

    /// <summary>A hit that reached her HP: the flinch. The clip starts ON the flinch frame
    /// and is put on screen now, because from her next frame the base class holds the frame
    /// on show for the hit-stop, and for the whole of a short stun. A stun that lasts plays
    /// her stun loop instead, which starts and ends on this frame (the stun rule,
    /// <see cref="CharacterController.StunClip"/>). The recovery plays after either.</summary>
    private void OnDirectDamageTaken(float amount)
    {
        if (Anim == null || !Anim.HasAnimation("hurt")) return;
        PlayAnim("hurt", restart: true);
        Anim.Seek(0.0, true);
    }

    /// <summary>The base class stops calling <see cref="UpdateAnimator"/> for a dead body, and
    /// may have left the player held at speed 0: by the stun of the blow that killed, or on
    /// her stun loop, which <c>Die</c> holds. It also
    /// dims a dead body to 40 %, its stand-in for a death clip: hers fades to white, which
    /// the dim turned grey, so she is shown as drawn (Respawn sets the same white).</summary>
    private void OnDied()
    {
        StopOverchargeLoop();
        EndArrival();
        if (Anim == null || !Anim.HasAnimation("dead")) return;
        Anim.SpeedScale = 1f;
        PlayAnim("dead", restart: true);
        Sprite.Modulate = Colors.White;
    }

    public override void SaveCooldownsToState(ProtagonistState p)
    {
        if (p == null) return;
        p.ShiftCdRemaining = _shiftCd;
        p.ESkillCdRemaining = _eCd;
    }

    public override void LoadCooldownsFromState(ProtagonistState p)
    {
        if (p == null) return;
        _shiftCd = p.ShiftCdRemaining;
        _eCd = p.ESkillCdRemaining;
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        float realDt = (float)delta;
        float actDt = GetActDelta(realDt);
        TickArrival(realDt);
        UpdateFloat(realDt);

        if (_shiftCd > 0f) _shiftCd = Mathf.Max(0f, _shiftCd - actDt);
        if (_eCd > 0f) _eCd = Mathf.Max(0f, _eCd - actDt);

        switch (_state)
        {
            case TemporalState.Normal:
                AdvanceFrames(actDt);
                break;
            case TemporalState.EActive:
                _eRealTimer += realDt;
                AdvanceFrames(actDt);
                if (_eFramesGenerated >= N.Skill2.FrameLimit
                    || _eRealTimer >= N.Skill2.MaxRealSec)
                    EndE();
                break;
            case TemporalState.ShiftRewind:
                TickShift(realDt);
                break;
            case TemporalState.ShiftRecovery:
                _recoveryTimer -= actDt;
                if (_recoveryTimer <= 0f)
                {
                    ControlsLocked = false;
                    _state = TemporalState.Normal;
                }
                break;
        }
    }

    protected override void HandleBA()
    {
        if (_state is TemporalState.ShiftRewind or TemporalState.ShiftRecovery) return;
        if (!TryConsumeAmmo()) return;

        Vector2 origin = FirePoint != null ? FirePoint.GlobalPosition : GlobalPosition;
        Vector2 inheritedVelocity = LocalMotionVelocity;
        float speed = Units.Px(N.Shots.Bubble.SpeedMps);
        int fired = 0;
        foreach (float degrees in N.Ba.AnglesDeg)
        {
            float radians = Mathf.DegToRad(degrees);
            Vector2 direction = new(Mathf.Cos(radians), -Mathf.Sin(radians));
            PixolotlBubble bubble = RentBubble();
            if (bubble == null) continue;
            bubble.Activate(this, origin, direction * speed + inheritedVelocity, DamageDealtMultiplier);
            fired++;
        }
        // One cue for the volley, with its count (Feedback.gdd §2: a fan is one cue).
        CueBus.Emit(this, "ba.volley", magnitude: fired, direction: Vector2.Up, at: origin);

        PlayAnim("attack", restart: true);   // Unity: the Branquias trigger, from any state
        StartAmmoAttackInterval();
        if (Ammo != null && Ammo.Current == 0) RequestAmmoReload();
    }

    protected override void HandleSkill1()
    {
        if (_state != TemporalState.Normal || _shiftCd > 0f) return;
        BeginShift();
    }

    protected override void HandleSkill2()
    {
        if (_state != TemporalState.Normal || _eCd > 0f) return;
        _state = TemporalState.EActive;
        _eCd = ScaleCooldown(N.Skill2.CooldownSec);
        _eRealTimer = 0f;
        _eFramesGenerated = 0;
        PlayAnim("overcharge", restart: true);
        CueBus.Emit(this, "e.cast", magnitude: N.Skill2.LocalTimeMult);
        StartOverchargeLoop();
    }

    /// <summary>Her ultimate (v0.15, the owner's design — Pixolotl.gdd, Ultimate): a bubble
    /// grows from her and winds back what it catches (<see cref="PixolotlTimeBubble"/>). The
    /// full ring, spent on the press; with less, the press does nothing and spends nothing.
    /// Refused while Shift holds her (controls locked) — E may be running, and she moves and
    /// fights through its cast.</summary>
    protected override void HandleSkillUlt()
    {
        if (ControlsLocked || Dead || UltCharge < MaxUltCharge || GetParent() == null) return;
        DrainUltCharge(UltCharge);
        var bubble = new PixolotlTimeBubble { Name = "PixolotlTimeBubble" };
        GetParent().AddChild(bubble);
        bubble.Begin(this, DamageDealtMultiplier);
        _lastTimeBubble = bubble;
        PlayAnim("super", restart: true);   // Unity's Pixo_super: she calls it
    }

    protected override void UpdateAnimator(float dt)
    {
        // This temporary cyan treatment is the explicit E-active feedback promised by
        // the GDD. Base status tinting runs first, so it remains visible while boosted.
        if (_state == TemporalState.EActive)
            Sprite.SelfModulate = new Color(0.48f, 0.94f, 1f, 1f);

        // Unity's "Pixolotl" animator (idle / walk / jump, attack on a volley, the run clip
        // for as long as Sobrecarga is on, dead), plus the clips it never had: rewind, hurt,
        // overcharge and swim. Not called while she is stunned or dead: through a stun the
        // base class holds the frame or plays her "stun" loop (the stun rule), and OnDied
        // starts the death clip.
        if (_state == TemporalState.ShiftRewind) { PlayAnim("rewind"); return; }   // loops while Shift is held

        // The stun loop is over: the recovery is hurt from its flinch, the frame the loop was
        // drawn from. After a stun too short for the loop, the held flinch just runs on.
        if (LastAnim == StunClip && Anim.HasAnimation("hurt")) { PlayAnim("hurt", restart: true); return; }

        if (OneShots.Contains(LastAnim) && Anim != null && Anim.IsPlaying()) return;

        if (Swimming)
        {
            // The lead-in tips her forward out of idle once; the stroke then loops.
            if (LastAnim != "swim_in" && LastAnim != "swim") PlayAnim("swim_in");
            else if (LastAnim == "swim_in" && !Anim.IsPlaying()) PlayAnim("swim");
            return;
        }

        if (_state == TemporalState.EActive) { PlayAnim("run"); return; }

        if (!IsOnFloor())
        {
            // Once for each time she leaves the ground; the clip then holds its last frame
            // (a finished clip is no longer "current", so asking again would replay it).
            if (LastAnim != "jump") PlayAnim("jump");
            return;
        }

        if (Mathf.Abs(Velocity.X) > Units.Px(WalkSpeedThresholdMps)) PlayAnim("walk");
        else PlayAnim("idle");
    }

    public override void ResetDebugCombatState()
    {
        base.ResetDebugCombatState();
        StopTape();
        StopOverchargeLoop();
        EndArrival();
        _state = TemporalState.Normal;
        _shiftCd = 0f;
        _eCd = 0f;
        _recoveryTimer = 0f;
        _eRealTimer = 0f;
        _eFramesGenerated = 0;
        ControlsLocked = false;
        Invincible = false;
    }

    private void AdvanceFrames(float actDt)
    {
        _frameTimer += actDt;
        while (_frameTimer >= N.Passive.Tape.FrameIntervalSec)
        {
            _frameTimer -= N.Passive.Tape.FrameIntervalSec;
            StoreFrame();
            if (_state == TemporalState.EActive)
            {
                _eFramesGenerated++;
                if (_eFramesGenerated >= N.Skill2.FrameLimit) break;
            }
        }
    }

    private void EndE()
    {
        if (_state == TemporalState.EActive) _state = TemporalState.Normal;
        if (StopOverchargeLoop()) CueBus.Emit(this, "e.end");
    }

    /// <summary>A body that comes in (a Tab) takes over the bubbles a Pixolotl of her side left flying, so
    /// they keep her clock. Never the other side's: a BOSS Pixolotl's bubbles stay hers (v0.19.3).</summary>
    private void RegisterExistingBubbles()
    {
        foreach (Node node in GetTree().GetNodesInGroup("pixolotl_bubble"))
        {
            if (node is not PixolotlBubble bubble || _bubblePool.Contains(bubble) || bubble.Side != Side) continue;
            bubble.BindOwner(this);
            _bubblePool.Add(bubble);
        }
    }

    private void WarmBubblePool()
    {
        if (BubbleScene == null || GetParent() == null) return;
        while (_bubblePool.Count < N.Ba.AnglesDeg.Length * N.Ba.LiveVolleys)
        {
            PixolotlBubble bubble = BubbleScene.Instantiate<PixolotlBubble>();
            bubble.Numbers = N.Shots.Bubble;     // before it enters the tree: its _Ready sizes its circles
            bubble.BindOwner(this);              // …and aims them at the other side (its _Ready lets go of her again)
            // Deferred on purpose. This runs from _Ready; when the body is authored inside a
            // scene (Arena.tscn's default Pixolotl) that scene is still setting up its
            // children, and Godot refuses a direct AddChild to it — the pool then held 18
            // bubbles that never entered the tree and her BA fired nothing (KNOWLEDGE v0.10.11).
            GetParent().CallDeferred(Node.MethodName.AddChild, bubble);
            bubble.AddToGroup("pixolotl_bubble");
            _bubblePool.Add(bubble);
        }
    }

    private PixolotlBubble RentBubble()
    {
        foreach (PixolotlBubble bubble in _bubblePool)
            if (IsInstanceValid(bubble) && !bubble.Active)
                return bubble;
        return null; // the live cap (ba.liveVolleys volleys) is also the pool's size
    }

    public override void _ExitTree()
    {
        StopOverchargeLoop();
        foreach (PixolotlBubble bubble in _bubblePool)
            if (IsInstanceValid(bubble) && bubble.TemporalOwner == this)
                bubble.BindOwner(null);
        StopTape();
        if (_trail != null && IsInstanceValid(_trail)) _trail.QueueFree();
        base._ExitTree();
    }

    // ── v0.15: presentation of E (Sobrecarga) ────────────────────────────────────────
    private bool _overchargeLoop;

    /// <summary>The loop <c>e.overcharge</c> runs for as long as her clock runs fast; its box is
    /// her body's, a little wider (the pixel medium draws a field as a box).</summary>
    private void StartOverchargeLoop()
    {
        StopOverchargeLoop();
        _overchargeLoop = true;
        CueBus.Start(this, "e.overcharge", magnitude: N.Skill2.LocalTimeMult,
            extents: new Vector2(Units.Px(0.85f), Units.Px(1.1f)));
    }

    /// <summary>Stops the loop if it runs; true if it did.</summary>
    private bool StopOverchargeLoop()
    {
        if (!_overchargeLoop) return false;
        _overchargeLoop = false;
        CueBus.Stop(this, "e.overcharge");
        return true;
    }

    // ── v0.15: her arrival on a Tab switch (Pixolotl.gdd, Protagonist Landing Effect) ────
    // The owner, 2026-12-02: "on landing, she gain a bubble that reduce 75% to 0% dmg over 3s.
    // If she receive a CC (crowd control) the bubble explode immediately and deal 20 dmg (just
    // like a normal bubble do)". And 2026-12-03: "She should immune a CC, so the bubble burst";
    // "After it enter its lifespan it also explode".
    private PixolotlShell _arrivalShell;
    private float _arrivalAge;
    private bool _arrivalSpent;      // it has taken its one crowd control: it bursts on her next frame

    /// <summary>She lands in a bubble. It never touches the garland or her local time — only
    /// what she takes, a timer and a drawn shell.</summary>
    protected override void OnSwitchedIn() => BeginArrival();

    private void BeginArrival()
    {
        EndArrival();
        _arrivalAge = 0f;
        _arrivalSpent = false;
        _arrivalShell = PixolotlShell.Wrap(this, FeedbackCenter, Units.Px(N.Arrival.BubbleDiameterM), time: false);
        CueBus.Emit(this, "arrival", size: Units.Px(N.Arrival.BubbleDiameterM * 0.5f),
            magnitude: N.Arrival.BubbleSec);
    }

    /// <summary>Is her arrival bubble up — there, and not yet spent on a crowd control? (Its
    /// shell is still drawn for the frame between taking one and bursting.)</summary>
    public bool ArrivalBubbleUp => _arrivalShell != null && !_arrivalSpent;

    /// <summary>The share of a blow the bubble soaks now: 75 % as it forms, falling in a
    /// straight line to nothing over its 3 s. Zero without a bubble.</summary>
    public float ArrivalSoak
    {
        get
        {
            if (!ArrivalBubbleUp) return 0f;
            return N.Arrival.SoakStartShare * Mathf.Clamp(1f - _arrivalAge / Mathf.Max(0.0001f, N.Arrival.BubbleSec), 0f, 1f);
        }
    }

    /// <summary>What reaches her HP of a hit, a hazard's tick or a burn: her arrival bubble
    /// takes its share, and so does the tape while her Shift has it rolling (the two multiply),
    /// before anything else soaks the rest.</summary>
    protected override float AbsorbDamage(float damage)
    {
        float share = 1f - ArrivalSoak;
        if (Rewinding) share *= 1f - N.Skill1.DamageReductionShare;
        return base.AbsorbDamage(damage * share);
    }

    /// <summary>Crowd control she does not take (<see cref="CharacterController.ShrugsOff"/>).
    /// <list type="bullet">
    /// <item>While her Shift has the tape rolling, a stun or a trap: the tape is placing her
    /// body, and there is nothing for either to hold. A silence lands as on anyone — it never
    /// stops a skill under way. Her arrival bubble is not spent on what the tape shrugs off.</item>
    /// <item>Her arrival bubble takes ONE crowd control whole — a stun of
    /// <see cref="PixoArrival.CcStunSec"/> or more, a trap, a silence — and that is
    /// the end of it: it bursts on her next frame, and the next one lands. A shorter stun is a
    /// hit's flinch, not crowd control: it lands and the bubble stays. What brought the crowd
    /// control still does the rest of what it does: a hit deals its damage (soaked) and its
    /// shove.</item>
    /// </list></summary>
    protected override bool ShrugsOff(CrowdControl kind, float seconds)
    {
        if (Rewinding && kind != CrowdControl.Silence) return true;
        if (ArrivalBubbleUp && !(kind == CrowdControl.Stun && seconds < N.Arrival.CcStunSec))
        {
            _arrivalSpent = true;
            return true;
        }
        return base.ShrugsOff(kind, seconds);
    }

    private void TickArrival(float dt)
    {
        if (_arrivalShell == null) return;
        // It took a crowd control since her last frame: it bursts. Here and not where the
        // crowd control came from — that may be the middle of a realm's or a hit's own loop.
        if (_arrivalSpent) { PopArrival("cc"); return; }
        _arrivalAge += dt;
        // Left alone to the end of its time it bursts just the same (the owner, 2026-12-03).
        if (_arrivalAge >= N.Arrival.BubbleSec) { PopArrival("end"); return; }
        // It thins as it weakens: the shell is the meter.
        float left = ArrivalSoak / Mathf.Max(0.0001f, N.Arrival.SoakStartShare);
        if (IsInstanceValid(_arrivalShell)) _arrivalShell.Modulate = new Color(1f, 1f, 1f, Mathf.Lerp(0.25f, 1f, left));
    }

    /// <summary>The bubble bursts: every foe it touches takes a bubble's damage, as a ranged
    /// <c>arrival.pop</c>. <paramref name="why"/> is the cue's tag: <c>cc</c> when it has taken
    /// a crowd control (it shines), <c>end</c> when its time ran out.</summary>
    private void PopArrival(string why)
    {
        float radius = Units.Px(N.Arrival.BubbleDiameterM * 0.5f);
        Vector2 centre = FeedbackCenter;
        CueBus.Emit(this, "arrival.pop", size: radius, tag: why);
        foreach (ICombatTarget foe in CombatTargets.HostileTo(GetTree(), Side))
        {
            if (foe.GlobalPosition.DistanceTo(centre) > radius + foe.HitRadius) continue;
            if (foe is Node2D node && !Fableland.Realms.Realm.SameAs(this, node)) continue;   // nothing crosses a realm's border
            float dealt = foe.TakeHit(new HitInfo(N.Arrival.PopDamage * DamageDealtMultiplier, Vector2.Zero)
                .FromRanged(this, "arrival.pop"), centre);
            ReportDamageDealt(dealt);
        }
        EndArrival();
    }

    /// <summary>The bubble is gone without a burst: she died, a debug reset, or a new one forms.</summary>
    private void EndArrival()
    {
        if (_arrivalShell == null) return;
        if (IsInstanceValid(_arrivalShell)) _arrivalShell.QueueFree();
        _arrivalShell = null;
        _arrivalSpent = false;
    }

    // ── v0.15: her floating identity (Pixolotl.gdd, Movement) ───────────────────────────
    private const string FloatSource = "pixolotl_float";
    private Polygon2D _hoverShadow;
    private float _hoverClock;
    private float _shadowAlpha;

    /// <summary>She floats down: while she falls in the open (not swimming, not pressing Down)
    /// she feels <see cref="PixoFloat.FallGravityMult"/> of gravity. Rising is untouched
    /// — the jump is still 8 m and 0.5 s up. Set every frame, read by the next physics tick.
    /// The sprite rides a drawn hover above her feet, bobbing; the body never leaves its place.</summary>
    private void UpdateFloat(float dt)
    {
        bool falling = !Dead && !Swimming && !IsOnFloor() && Velocity.Y > 0f && !Controls.Held(ControlAction.MoveDown);
        SetGravityScale(FloatSource, falling ? N.Passive.Float.FallGravityMult : 1f);

        // The hover is drawn: it holds still through a hit-stop and a stun (a held pose), and
        // settles to nothing in water and in death.
        bool hovers = !Dead && !Swimming;
        if (hovers && !HitStopHeld) _hoverClock += dt;
        float bob = Mathf.Sin(_hoverClock * Mathf.Tau * N.Passive.Float.HoverBobsPerSec);
        float lift = hovers ? Units.Px(N.Passive.Float.HoverHeightM + N.Passive.Float.HoverBobM * bob) : 0f;
        if (Sprite != null) Sprite.Position = new Vector2(Sprite.Position.X, Mathf.MoveToward(Sprite.Position.Y, -lift, Units.Px(2f) * dt));

        if (_hoverShadow == null) return;
        _shadowAlpha = Mathf.MoveToward(_shadowAlpha, hovers && IsOnFloor() ? 1f : 0f, dt * 6f);
        _hoverShadow.Visible = _shadowAlpha > 0.01f;
        _hoverShadow.Color = new Color(0f, 0f, 0f, 0.24f * _shadowAlpha);
        float squeeze = 1f - 0.12f * bob;   // narrower as she bobs up
        _hoverShadow.Scale = new Vector2(squeeze, squeeze);
    }

    /// <summary>A soft ellipse under her feet that says the hover is meant (drawn behind her).</summary>
    private void MakeHoverShadow()
    {
        if (_hoverShadow != null) return;
        const int points = 16;
        var ellipse = new Vector2[points];
        float rx = Units.Px(0.45f), ry = Units.Px(0.08f);
        for (int i = 0; i < points; i++)
        {
            float a = Mathf.Tau * i / points;
            ellipse[i] = new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry);
        }
        _hoverShadow = new Polygon2D { Name = "HoverShadow", Polygon = ellipse, ZIndex = -1, Color = new Color(0f, 0f, 0f, 0f) };
        AddChild(_hoverShadow);
        _hoverShadow.Position = Feet - GlobalPosition;
    }

    protected override void DrawDebug()
    {
        DrawRect(new Rect2(new Vector2(-Units.Px(1.5f), -Units.Px(1.5f)), new Vector2(Units.Px(3f), Units.Px(3f))),
            new Color(1f, 0.55f, 0.15f, 0.18f), false, 1f);
    }
}
