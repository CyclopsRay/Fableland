using Godot;
using System.Collections.Generic;
using Fableland.Data;
using Fableland.Run;

/// <summary>
/// Pixolotl — temporal lower-ground controller. Her two held skills are mutually
/// exclusive: E accelerates only her local simulation; Shift consumes the visible
/// frame route while every owned bubble rewinds by the same elapsed local time.
/// </summary>
public partial class Pixolotl : CharacterController
{
    public override string FeedbackId => "pixolotl";

    private enum TemporalState { Normal, EActive, ShiftRewind, ShiftRecovery }

    private sealed class PapelPicadoFrame
    {
        public Vector2 Position;
        public float Hp;
        public Vector2 IntentVelocity;
        public Vector2 ExternalVelocity;
        public PapelPicadoGhost Ghost;
    }

    [Export] public PackedScene BubbleScene;

    private readonly List<PapelPicadoFrame> _frames = new(); // oldest → newest
    private readonly List<PapelPicadoGhost> _ghostPool = new();
    private readonly List<PixolotlBubble> _bubblePool = new();
    private TemporalState _state;
    private float _frameTimer;
    private float _shiftCd;
    private float _eCd;
    private float _shiftStepTimer;
    private int _shiftJumps;
    private PapelPicadoFrame _arrivalFrame;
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
    private const float WalkSpeedThresholdMps = 0.25f;   // Unity: Speed > 0.1

    public override float LocalTimeRate => _state == TemporalState.EActive
        ? CharacterTable.Pixolotl.ELocalTimeRate
        : LocalTime.DefaultRate;

    public override (float Remaining, float Max) ShiftCooldown => (_shiftCd, ScaleCooldown(CharacterTable.Pixolotl.ShiftCooldown));
    public override (float Remaining, float Max) ESkillCooldown => (_eCd, ScaleCooldown(CharacterTable.Pixolotl.ESkillCooldown));
    // E expressly permits movement and Branquias, but no other arena action. Shift and
    // its recovery lock controls as well, so all three non-Normal states reject these.
    public override bool CanSwitchProtagonist => _state == TemporalState.Normal;
    public override bool CanUseHeldItem => _state == TemporalState.Normal;
    // Shift must hold the body absolutely still between its authored frame jumps. Preserve
    // restored frame velocity through recovery so it resumes only when recovery finishes.
    public override bool LocksPhysicalMotion => _state is TemporalState.ShiftRewind or TemporalState.ShiftRecovery;

    protected override void InitCharacter()
    {
        PixolotlDef def = CharacterTable.Pixolotl;
        SetBaseMaxHP(def.BaseHp);
        MoveSpeed = Units.Px(def.MoveSpeedMps);
        MaxJumps = def.MaxJumps;
        ConfigureAmmo("Pixolotl");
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
        AdvanceGhosts(actDt);

        switch (_state)
        {
            case TemporalState.Normal:
                AdvanceFrames(actDt);
                break;
            case TemporalState.EActive:
                _eRealTimer += realDt;
                AdvanceFrames(actDt);
                if (_eFramesGenerated >= CharacterTable.Pixolotl.EFrameLimit
                    || _eRealTimer >= CharacterTable.Pixolotl.EMaxRealSeconds)
                    EndE();
                break;
            case TemporalState.ShiftRewind:
                _shiftStepTimer -= actDt;
                if (_shiftStepTimer <= 0f) RewindOneFrame();
                if (Controls.JustReleased(ControlAction.Skill1) && _shiftJumps > 0) ResolveShift();
                else if (Controls.JustReleased(ControlAction.Skill1)) CancelShift();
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
        float speed = Units.Px(CharacterTable.Pixolotl.BubbleSpeedMps);
        int fired = 0;
        foreach (float degrees in CharacterTable.Pixolotl.BubbleAnglesDeg)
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
        if (_state != TemporalState.Normal || _shiftCd > 0f || _frames.Count == 0) return;
        _state = TemporalState.ShiftRewind;
        ControlsLocked = true;
        Invincible = true;
        _shiftStepTimer = CharacterTable.Pixolotl.ShiftFirstIntervals;
        _shiftJumps = 0;
        _arrivalFrame = null;
        Velocity = Vector2.Zero;
    }

    protected override void HandleSkill2()
    {
        if (_state != TemporalState.Normal || _eCd > 0f) return;
        _state = TemporalState.EActive;
        _eCd = ScaleCooldown(CharacterTable.Pixolotl.ESkillCooldown);
        _eRealTimer = 0f;
        _eFramesGenerated = 0;
        PlayAnim("overcharge", restart: true);
        CueBus.Emit(this, "e.cast", magnitude: CharacterTable.Pixolotl.ELocalTimeRate);
        StartOverchargeLoop();
    }

    /// <summary>Tiempo Muerto (v0.15) — a PROPOSAL for the owner to discuss (Pixolotl.gdd,
    /// Ultimate). The full ring, spent on the press; with less, the press does nothing and spends
    /// nothing. Refused while Shift holds her (controls locked) — E may be running.</summary>
    protected override void HandleSkillUlt()
    {
        if (ControlsLocked || Dead || UltCharge < MaxUltCharge || GetParent() == null) return;
        DrainUltCharge(UltCharge);
        var timeout = new PixolotlTimeout { Name = "PixolotlTimeout" };
        GetParent().AddChild(timeout);
        timeout.Begin(this, FeedbackCenter, DamageDealtMultiplier);
        PlayAnim("super", restart: true);   // Unity's Pixo_super: she shouts time out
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
        while (_frameTimer >= CharacterTable.Pixolotl.FrameInterval)
        {
            _frameTimer -= CharacterTable.Pixolotl.FrameInterval;
            StoreFrame();
            if (_state == TemporalState.EActive)
            {
                _eFramesGenerated++;
                if (_eFramesGenerated >= CharacterTable.Pixolotl.EFrameLimit) break;
            }
        }
    }

    private void StoreFrame()
    {
        if (_frames.Count >= CharacterTable.Pixolotl.FrameCapacity)
        {
            PapelPicadoFrame oldest = _frames[0];
            oldest.Ghost?.ForceFade(CharacterTable.Pixolotl.GhostForceFadeSeconds);
            _frames.RemoveAt(0);
        }

        (Vector2 intent, Vector2 external) = CaptureMovementVelocityState();
        var frame = new PapelPicadoFrame
        {
            Position = GlobalPosition,
            Hp = CurrentHP,
            IntentVelocity = intent,
            ExternalVelocity = external,
            Ghost = RentGhost(),
        };
        frame.Ghost.Activate(frame.Position, CharacterTable.Pixolotl.GhostFadeSeconds);
        _frames.Add(frame);
    }

    private void RewindOneFrame()
    {
        if (_frames.Count == 0)
        {
            ResolveShift();
            return;
        }

        PapelPicadoFrame frame = _frames[^1];
        _frames.RemoveAt(_frames.Count - 1);
        frame.Ghost?.ForceFade(CharacterTable.Pixolotl.GhostForceFadeSeconds);
        GlobalPosition = ResolveSafeFramePosition(frame.Position);
        RestoreMovementVelocityState(frame.IntentVelocity, frame.ExternalVelocity);
        _arrivalFrame = frame;
        _shiftJumps++;

        float rewindSeconds = _shiftJumps == 1 ? _frameTimer : CharacterTable.Pixolotl.FrameInterval;
        RewindOwnedBubbles(rewindSeconds);

        if (_shiftCd <= 0f) _shiftCd = ScaleCooldown(CharacterTable.Pixolotl.ShiftCooldown);
        if (_frames.Count == 0)
        {
            ResolveShift();
            return;
        }

        _shiftStepTimer += _shiftJumps < CharacterTable.Pixolotl.ShiftSlowJumps
            ? CharacterTable.Pixolotl.ShiftFirstIntervals
            : CharacterTable.Pixolotl.ShiftLaterIntervals;
    }

    private void ResolveShift()
    {
        if (_state != TemporalState.ShiftRewind || _arrivalFrame == null) { CancelShift(); return; }
        Invincible = false;
        Heal(0.5f * Mathf.Max(0f, _arrivalFrame.Hp - CurrentHP));
        ApplyArrivalEffect();
        _frameTimer = 0f;
        _recoveryTimer = CharacterTable.Pixolotl.ShiftRecovery;
        _state = TemporalState.ShiftRecovery;
    }

    private void CancelShift()
    {
        Invincible = false;
        ControlsLocked = false;
        _state = TemporalState.Normal;
    }

    private void ApplyArrivalEffect()
    {
        float half = Units.Px(1.5f);
        foreach (ICombatTarget foe in CombatTargets.HostileTo(GetTree(), Side))
        {
            Vector2 delta = foe.GlobalPosition - GlobalPosition;
            if (Mathf.Abs(delta.X) > half + foe.HitRadius || Mathf.Abs(delta.Y) > half + foe.HitRadius) continue;
            float dealt = foe.TakeHit(new HitInfo(CharacterTable.Pixolotl.ShiftDamage, Vector2.Zero, 0f), GlobalPosition);
            foe.ApplyTrapped(CharacterTable.Pixolotl.ShiftTrapSeconds);
            ReportDamageDealt(dealt);
        }
        ShakeCamera(0.38f);
    }

    private void EndE()
    {
        if (_state == TemporalState.EActive) _state = TemporalState.Normal;
        if (StopOverchargeLoop()) CueBus.Emit(this, "e.end");
    }

    private void RewindOwnedBubbles(float localSeconds)
    {
        foreach (Node node in GetTree().GetNodesInGroup("pixolotl_bubble"))
            if (node is PixolotlBubble bubble && bubble.TemporalOwner == this)
                bubble.Rewind(localSeconds);
    }

    /// <summary>Historical coordinates can become occupied after a moving platform or arena
    /// change. Shift uses the nearest free point rather than embedding the body in terrain.</summary>
    private Vector2 ResolveSafeFramePosition(Vector2 desired)
    {
        var collision = GetNodeOrNull<CollisionShape2D>("CollisionShape2D");
        if (collision?.Shape == null || GetWorld2D() == null) return desired;

        Vector2[] directions =
        {
            Vector2.Zero, Vector2.Left, Vector2.Right, Vector2.Up, Vector2.Down,
            new Vector2(-1f, -1f).Normalized(), new Vector2(1f, -1f).Normalized(),
            new Vector2(-1f, 1f).Normalized(), new Vector2(1f, 1f).Normalized(),
        };
        for (int ring = 0; ring <= 8; ring++)
        {
            float distance = Units.Px(0.25f) * ring;
            foreach (Vector2 direction in directions)
            {
                Vector2 candidate = desired + direction * distance;
                var query = new PhysicsShapeQueryParameters2D
                {
                    Shape = collision.Shape,
                    Transform = new Transform2D(0f, candidate),
                    CollisionMask = (1u << (Units.LayerGround - 1)) | (1u << (Units.LayerPlatform - 1)),
                    CollideWithBodies = true,
                    CollideWithAreas = false,
                };
                if (GetWorld2D().DirectSpaceState.IntersectShape(query, 1).Count == 0) return candidate;
            }
        }
        return desired;
    }

    private void RegisterExistingBubbles()
    {
        foreach (Node node in GetTree().GetNodesInGroup("pixolotl_bubble"))
        {
            if (node is not PixolotlBubble bubble || _bubblePool.Contains(bubble)) continue;
            bubble.BindOwner(this);
            _bubblePool.Add(bubble);
        }
    }

    private void WarmBubblePool()
    {
        if (BubbleScene == null || GetParent() == null) return;
        while (_bubblePool.Count < CharacterTable.Pixolotl.BubbleAnglesDeg.Length * 3)
        {
            PixolotlBubble bubble = BubbleScene.Instantiate<PixolotlBubble>();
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
        return null; // the authored 18-live cap is also the pool cap
    }

    private PapelPicadoGhost RentGhost()
    {
        foreach (PapelPicadoGhost ghost in _ghostPool)
            if (IsInstanceValid(ghost) && !ghost.Active)
                return ghost;
        var created = new PapelPicadoGhost();
        GetParent().AddChild(created);
        _ghostPool.Add(created);
        return created;
    }

    private void AdvanceGhosts(float actDt)
    {
        foreach (PapelPicadoGhost ghost in _ghostPool)
            if (IsInstanceValid(ghost)) ghost.Advance(actDt);
    }

    public override void _ExitTree()
    {
        StopOverchargeLoop();
        foreach (PixolotlBubble bubble in _bubblePool)
            if (IsInstanceValid(bubble) && bubble.TemporalOwner == this)
                bubble.BindOwner(null);
        foreach (PapelPicadoGhost ghost in _ghostPool)
            if (IsInstanceValid(ghost)) ghost.QueueFree();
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
        CueBus.Start(this, "e.overcharge", magnitude: CharacterTable.Pixolotl.ELocalTimeRate,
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
    private const string ArrivalFilter = "pixolotl_arrival";
    private PixolotlShell _arrivalShell;
    private float _arrivalTimer;
    private bool _arrivalBlocked;

    /// <summary>She lands sealed in a bubble. It never touches the Papel Picado frames or her
    /// local time — only the hit filter, a timer and a drawn shell.</summary>
    protected override void OnSwitchedIn() => BeginArrival();

    private void BeginArrival()
    {
        EndArrival();
        PixolotlDef def = CharacterTable.Pixolotl;
        _arrivalTimer = def.ArrivalBubbleSeconds;
        _arrivalBlocked = false;
        _arrivalShell = PixolotlShell.Wrap(this, FeedbackCenter, Units.Px(def.ArrivalBubbleDiameterM), time: false);
        SetHitFilter(ArrivalFilter, SwallowArrivalHit);
        CueBus.Emit(this, "arrival", size: Units.Px(def.ArrivalBubbleDiameterM * 0.5f),
            magnitude: def.ArrivalBubbleSeconds);
    }

    /// <summary>The first hit that reaches her while the bubble stands is swallowed whole — no
    /// damage, no shove, no stun, no hit cue — and the bubble pops on her next frame. A second
    /// hit in the same frame lands as usual. Hazard ticks are not hits and are not stopped.</summary>
    private bool SwallowArrivalHit(HitInfo hit, Vector2 from)
    {
        if (_arrivalShell == null || _arrivalBlocked) return false;
        _arrivalBlocked = true;
        return true;
    }

    private void TickArrival(float dt)
    {
        if (_arrivalShell == null) return;
        _arrivalTimer -= dt;
        if (_arrivalBlocked || _arrivalTimer <= 0f) PopArrival();
    }

    /// <summary>The bubble bursts: every foe whose hit circle is within the pop's radius takes
    /// a ranged <c>arrival.pop</c>.</summary>
    private void PopArrival()
    {
        PixolotlDef def = CharacterTable.Pixolotl;
        float radius = Units.Px(def.ArrivalPopRadiusM);
        Vector2 centre = FeedbackCenter;
        CueBus.Emit(this, "arrival.pop", size: Units.Px(def.ArrivalBubbleDiameterM * 0.5f),
            tag: _arrivalBlocked ? "blocked" : null);
        foreach (ICombatTarget foe in CombatTargets.HostileTo(GetTree(), Side))
        {
            if (foe.GlobalPosition.DistanceTo(centre) > radius + foe.HitRadius) continue;
            if (foe is Node2D node && !Fableland.Realms.Realm.SameAs(this, node)) continue;   // nothing crosses a realm's border
            float dealt = foe.TakeHit(new HitInfo(def.ArrivalPopDamage * DamageDealtMultiplier, Vector2.Zero)
                .FromRanged(this, "arrival.pop"), centre);
            ReportDamageDealt(dealt);
        }
        EndArrival();
    }

    private void EndArrival()
    {
        if (_arrivalShell == null) return;
        ClearHitFilter(ArrivalFilter);
        if (IsInstanceValid(_arrivalShell)) _arrivalShell.QueueFree();
        _arrivalShell = null;
        _arrivalBlocked = false;
    }

    /// <summary>For checks: is her arrival bubble up?</summary>
    public bool ArrivalBubbleUp => _arrivalShell != null;

    // ── v0.15: her floating identity (Pixolotl.gdd, Movement) ───────────────────────────
    private const string FloatSource = "pixolotl_float";
    private Polygon2D _hoverShadow;
    private float _hoverClock;
    private float _shadowAlpha;

    /// <summary>She floats down: while she falls in the open (not swimming, not pressing Down)
    /// she feels <see cref="PixolotlDef.FloatFallGravityScale"/> of gravity. Rising is untouched
    /// — the jump is still 8 m and 0.5 s up. Set every frame, read by the next physics tick.
    /// The sprite rides a drawn hover above her feet, bobbing; the body never leaves its place.</summary>
    private void UpdateFloat(float dt)
    {
        PixolotlDef def = CharacterTable.Pixolotl;
        bool falling = !Dead && !Swimming && !IsOnFloor() && Velocity.Y > 0f && !Controls.Held(ControlAction.MoveDown);
        SetGravityScale(FloatSource, falling ? def.FloatFallGravityScale : 1f);

        // The hover is drawn: it holds still through a hit-stop and a stun (a held pose), and
        // settles to nothing in water and in death.
        bool hovers = !Dead && !Swimming;
        if (hovers && !HitStopHeld) _hoverClock += dt;
        float bob = Mathf.Sin(_hoverClock * Mathf.Tau * def.HoverBobHz);
        float lift = hovers ? Units.Px(def.HoverHeightM + def.HoverBobM * bob) : 0f;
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
        foreach (PapelPicadoFrame frame in _frames)
            DrawCircle(ToLocal(frame.Position), Units.ViewPx(4f), new Color(1f, 0.55f, 0.15f, 0.35f));
        DrawRect(new Rect2(new Vector2(-Units.Px(1.5f), -Units.Px(1.5f)), new Vector2(Units.Px(3f), Units.Px(3f))),
            new Color(1f, 0.55f, 0.15f, 0.18f), false, 1f);
    }
}
