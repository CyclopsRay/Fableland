using Godot;
using Fableland.Data;

/// <summary>
/// Pixolotl's Shift — RANIBOBER (Pixolotl.gdd): she winds the field's tape back. Held, the
/// <see cref="RewindTimeline"/> runs her and what is hers back along their own paths, in step,
/// until she lets go or reaches her own show-up; the rest of the field plays on
/// (<see cref="ShiftOrder"/>). Nothing here moves a body: the tape does, and the base class is
/// told to leave her alone (<c>LocksPhysicalMotion</c>).
///
/// She is NOT invincible meanwhile (the owner, 2026-12-03). While the tape rolls a blow takes
/// <see cref="PixolotlDef.ShiftDamageReduction"/> less, and it counts: her HP is held and
/// what she takes is banked, to land when the tape stops (<see cref="IHpHold"/>) — the tape
/// never winds a blow away. A shove cannot move a body the tape is placing, and a stun or a
/// trap does not take hold (<see cref="Pixolotl.ShrugsOff"/>).
///
/// Her passive is what shows it: the last seconds of her path strung as a papel picado
/// garland (<see cref="PapelPicadoTrail"/>), with a flag hung every 0.3 s of her own time.
/// </summary>
public partial class Pixolotl
{
    private RewindTimeline _tape;
    private RewindTimeline.Run _shiftRun;
    private PapelPicadoTrail _trail;
    private float _shiftCatch;      // the plant before the tape rolls: letting go in it costs nothing
    private float _shiftRoll;       // seconds the tape has been rolling
    private bool _tapeRolling;
    private bool _shiftHpHeld;      // her HP stands still while the tape rolls; what she takes is banked

    /// <summary>Whether her Shift has the tape running back (checks read it).</summary>
    public bool Rewinding => _tapeRolling;

    /// <summary>Tape seconds her Shift has wound back so far (checks read it).</summary>
    public float ShiftRewound => _shiftRun?.Rewound ?? 0f;

    /// <summary>What her Shift winds back with her. The game's switch is the table's
    /// (<see cref="PixolotlDef.ShiftScope"/>: her side); this lets a check or a debug page try
    /// another on one body.</summary>
    public RewindScope ShiftScope { get; set; } = CharacterTable.Pixolotl.ShiftScope;

    private RewindTimeline Tape
    {
        get
        {
            if (_tape == null || !IsInstanceValid(_tape) || _tape.IsQueuedForDeletion())
                _tape = RewindTimeline.Ensure(this, CharacterTable.Pixolotl.TapeSeconds);
            return _tape;
        }
    }

    /// <summary>Her body is on the field: the tape must be running from now, and her show-up
    /// is this body's first sample. A Tab switch brings a new body, so it needs no other mark.</summary>
    public override void _EnterTree()
    {
        base._EnterTree();
        _tape = RewindTimeline.Ensure(this, CharacterTable.Pixolotl.TapeSeconds);
    }

    private void EnsureTrail()
    {
        if (_trail != null && IsInstanceValid(_trail)) return;
        if (GetParent() == null) return;
        _trail = new PapelPicadoTrail { Name = "PapelPicadoTrail" };
        _trail.Bind(this);
        // Deferred, as her bubble pool is: she may be authored in a scene still setting up.
        GetParent().CallDeferred(Node.MethodName.AddChild, _trail);
    }

    /// <summary>One more flag on the garland: 0.3 s of her own time has passed.</summary>
    private void StoreFrame()
    {
        EnsureTrail();
        RewindTimeline tape = Tape;
        if (tape != null) _trail?.Hang(GlobalPosition, tape.SerialOf(this));
    }

    private void BeginShift()
    {
        PixolotlDef def = CharacterTable.Pixolotl;
        RewindTimeline tape = Tape;
        // Not while another rewind has her (none does today: her ultimate never takes her).
        if (tape == null || tape.IsWinding(this) || tape.Behind(this) < def.ShiftMinTapeSeconds) return;

        _state = TemporalState.ShiftRewind;
        ControlsLocked = true;
        _shiftCatch = def.ShiftCatchSeconds;
        _shiftRoll = 0f;
        _tapeRolling = false;
        Velocity = Vector2.Zero;
        CueBus.Emit(this, "shift.catch", magnitude: tape.Behind(this));
    }

    /// <summary>Shift held. Real time: input is never on her local clock.</summary>
    private void TickShift(float realDt)
    {
        PixolotlDef def = CharacterTable.Pixolotl;
        bool held = Controls.Held(ControlAction.Skill1);

        if (!_tapeRolling)
        {
            if (!held) { CancelShift(); return; }
            _shiftCatch -= realDt;
            if (_shiftCatch > 0f) return;

            RewindTimeline tape = Tape;
            _shiftRun = tape?.Begin(ShiftOrder());
            if (_shiftRun == null) { CancelShift(); return; }
            _tapeRolling = true;
            _shiftRoll = 0f;
            // From here to the arrival her HP stands still and what she takes is banked.
            if (!_shiftHpHeld) { _shiftHpHeld = true; BeginHpHold(); }
            // Committed: the cooldown starts as the tape starts to roll.
            _shiftCd = ScaleCooldown(def.ShiftCooldown);
            CueBus.Start(this, "shift.rewind", magnitude: tape.Behind(this));
        }

        // The tape ended it itself: a realm carried her off, or the tape is gone.
        if (_shiftRun == null || !_shiftRun.Active) { ResolveShift(); return; }

        // The tape winds up like a reel: slow off the catch, then to speed.
        _shiftRoll += realDt;
        _shiftRun.Rate = ReelRate(_shiftRoll);

        if (!held || _shiftRun.Exhausted) ResolveShift();
    }

    /// <summary>What this Shift takes with her — the one place the switch is read.
    /// <list type="bullet">
    /// <item><see cref="RewindScope.Side"/> (the game's): her, and every SHOT of her side — her
    /// bubbles and what another protagonist fired before the Tab. Foes, bosses, their shots,
    /// the world's waves and a loose DD stay in the present and go on acting.</item>
    /// <item><see cref="RewindScope.Own"/>: her and her own bubbles only.</item>
    /// <item><see cref="RewindScope.Field"/>: everything on the tape, and whatever comes to
    /// the field meanwhile waits (v0.15.6).</item>
    /// </list></summary>
    private RewindOrder ShiftOrder()
    {
        var order = new RewindOrder { Anchor = this, Cue = "rewind" };
        CombatSide mine = Side;
        switch (ShiftScope)
        {
            case RewindScope.Own:
                order.Takes = static (_, thing) => thing is PixolotlBubble;
                break;
            case RewindScope.Side:
                order.Takes = (_, thing) => thing.RewindKind == RewindKind.Shot && thing.RewindSide == mine;
                break;
            default:
                order.HoldsNewcomers = true;
                break;
        }
        return order;
    }

    /// <summary>Tape seconds per second, <paramref name="rolling"/> seconds after the reel
    /// caught: slow off the catch, then to speed. Her ultimate winds at the same pace.</summary>
    public static float ReelRate(float rolling)
    {
        PixolotlDef def = CharacterTable.Pixolotl;
        float t = Mathf.Clamp(rolling / Mathf.Max(0.0001f, def.ShiftRampSeconds), 0f, 1f);
        return Mathf.Lerp(def.ShiftRateStart, def.ShiftRateMax, t * t * (3f - 2f * t));
    }

    /// <summary>The tape stops and the field plays on from here. She keeps the place and the
    /// motion she had at this point of her path, gets back part of the HP she had lost between
    /// that point and the moment the tape started to roll, and what stands in her arrival
    /// square is hit and held. Last, what she took while the tape had her lands — her HP was
    /// held, so <c>CurrentHP</c> below is still what it was when the tape started, and the
    /// heal never gives back a blow of the rewind itself.</summary>
    private void ResolveShift()
    {
        if (_state != TemporalState.ShiftRewind) return;
        PixolotlDef def = CharacterTable.Pixolotl;

        float hpThen = CurrentHP;
        float back = 0f;
        if (_tapeRolling && _shiftRun is { Active: true } && _tape != null && IsInstanceValid(_tape))
        {
            if (_tape.Peek(this, out _, out RewindState then)) hpThen = then.F0;
            back = _tape.End(_shiftRun);       // places her and gives her velocity channels back
        }
        if (_tapeRolling) CueBus.Stop(this, "shift.rewind");
        _tapeRolling = false;
        _shiftRun = null;

        GlobalPosition = ResolveSafeFramePosition(GlobalPosition);
        float owed = def.ShiftHealShare * Mathf.Max(0f, hpThen - CurrentHP);
        if (owed > 0f) Heal(owed);                     // banked with the rest while her HP is held
        CueBus.Emit(this, "shift.arrive", size: Units.Px(def.ShiftArrivalHalfM), magnitude: back);
        ApplyArrivalEffect();
        _frameTimer = 0f;
        _recoveryTimer = def.ShiftRecovery;
        _state = TemporalState.ShiftRecovery;
        ReleaseShiftHp();                              // the bank lands; it may be the end of her
    }

    /// <summary>Her HP moves again, and the net of what she took and was given while the tape
    /// had her lands at once. Safe to call on every way out of a Shift.</summary>
    private void ReleaseShiftHp()
    {
        if (!_shiftHpHeld) return;
        _shiftHpHeld = false;
        EndHpHold();
    }

    /// <summary>Let go before the tape rolled: nothing happened and nothing is owed.</summary>
    private void CancelShift()
    {
        StopTape();
        ControlsLocked = false;
        _state = TemporalState.Normal;
    }

    /// <summary>Whatever ends her Shift without an arrival — a debug reset, her body leaving
    /// the tree — must hand the field back: nothing else would.</summary>
    private void StopTape()
    {
        ReleaseShiftHp();
        if (!_tapeRolling) return;
        _tapeRolling = false;
        if (_shiftRun is { Active: true } && _tape != null && IsInstanceValid(_tape)) _tape.End(_shiftRun);
        _shiftRun = null;
        CueBus.Stop(this, "shift.rewind");
    }

    private void ApplyArrivalEffect()
    {
        PixolotlDef def = CharacterTable.Pixolotl;
        float half = Units.Px(def.ShiftArrivalHalfM);
        foreach (ICombatTarget foe in CombatTargets.HostileTo(GetTree(), Side))
        {
            Vector2 delta = foe.GlobalPosition - GlobalPosition;
            if (Mathf.Abs(delta.X) > half + foe.HitRadius || Mathf.Abs(delta.Y) > half + foe.HitRadius) continue;
            float dealt = foe.TakeHit(new HitInfo(def.ShiftDamage, Vector2.Zero, 0f).FromRanged(this, "shift.arrive"), GlobalPosition);
            foe.ApplyTrapped(def.ShiftTrapSeconds);
            ReportDamageDealt(dealt);
        }
        ShakeCamera(0.38f);
    }

    /// <summary>A point of her path can have become solid since she passed it (a moving deck,
    /// a wall that rose). She arrives at the nearest free point rather than inside terrain.</summary>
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
                    // Solid ground only: a one-way platform never holds a body inside it, and
                    // a point of her path may well be halfway up through one.
                    CollisionMask = 1u << (Units.LayerGround - 1),
                    CollideWithBodies = true,
                    CollideWithAreas = false,
                };
                if (GetWorld2D().DirectSpaceState.IntersectShape(query, 1).Count == 0) return candidate;
            }
        }
        return desired;
    }
}
