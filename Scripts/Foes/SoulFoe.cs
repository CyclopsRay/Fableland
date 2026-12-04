using Godot;
using Fableland.Data;
using Fableland.Realms;

/// <summary>
/// The soul (KingdomOfHorror.gdd §4): the Kingdom of Horror's foe. No gravity and no terrain — it
/// collides with nothing, and the map's hazards and soft volumes do not touch it — but every
/// attack hits it as it hits any foe, and it never leaves the map (or the sub-realm it is in).
///
///   Haunt (its basic attack, every level): its body touches an enemy fighter → its ATK in damage
///     and the stun through the fighter's own intake, and it is used up: gone, but no kill. A
///     fighter who cannot be hurt just then is not haunted and does not use it up.
///   Wander (patrol): random points within reach of its haunt, where it was spawned.
///   Chase (aggro, from <c>sight.fromLevel</c>): straight at the player at a speed no level changes.
///   Last Breath (skill 1, on death by an attack): it swells where it died, then bursts
///     (<see cref="SoulBlast"/>). The kill counts.
///   Burst (skill 2): chasing and close, it stops, swells red, bursts, and is used up.
///
/// Its numbers are <c>Foes/Soul.json</c>; its picture is a shape drawn by code (<see cref="SoulShape"/>).
/// </summary>
public partial class SoulFoe : BaseFoe
{
    public override string FeedbackId => "soul";

    /// <summary>The soul's numbers (Foes/Soul.json): its body is played by the base; the rest is read here.</summary>
    protected override string NumbersPath => SoulNumbers.Path;
    private SoulNumbers N;

    public override bool FeelsTheMap => false;
    protected override bool AggroUnlocked => CurrentLevel >= N.Sight.FromLevel;

    private SoulShape _shape;
    private Vector2 _haunt;
    private Vector2 _target;
    private float _wanderTimer;
    private bool _wasChasing;
    private bool _swelling;
    private float _swellLeft;

    // Read-only, for checks.
    /// <summary>Where it was spawned: the centre of its wandering.</summary>
    public Vector2 Haunt => _haunt;
    /// <summary>The point it is drifting to.</summary>
    public Vector2 WanderTarget => _target;
    /// <summary>True from Burst's start to its blast.</summary>
    public bool Swelling => _swelling;
    public float SwellLeft => _swellLeft;

    protected override void InitFoe()
    {
        N = Balance.Load<SoulNumbers>(NumbersPath);
        UseGravity = false;
        SightInterval = N.Sight.IntervalSec;
        CollisionMask = 0;   // no terrain: it passes ground, walls, platforms and vines (its layer stays the Foes')
        // Its body is its hit circle: a shot that looks for foes on the Foes layer finds it there.
        GetNode<CollisionShape2D>("CollisionShape2D").Shape = new CircleShape2D { Radius = HitRadius };
        _shape = new SoulShape { Name = "Shape", Radius = HitRadius };
        Sprite.AddChild(_shape);
    }

    protected override void OnSpawnPlaced()
    {
        _haunt = SpawnOrigin;
        _target = _haunt;
        _wanderTimer = 0f;
    }

    public override void _PhysicsProcess(double delta)
    {
        base._PhysicsProcess(delta);
        if (IsInsideTree() && !IsQueuedForDeletion()) KeepInside();
    }

    // ── Patrol: wander about its haunt ────────────────────────────────────────────────
    protected override void UpdatePatrol(float dt)
    {
        if (_swelling) { IntentVel = Vector2.Zero; return; }
        if (_wasChasing) { _wasChasing = false; _wanderTimer = 0f; }   // it lost the player: back to its haunt now
        _wanderTimer -= dt;
        if (_wanderTimer <= 0f) PickWanderPoint();
        FlyTo(_target, CurrentMoveSpeed, dt);
    }

    private void PickWanderPoint()
    {
        _wanderTimer = (float)Rng.RandfRange(N.Wander.MinSec, N.Wander.MaxSec);
        float angle = Rng.Randf() * Mathf.Tau;
        float distance = Mathf.Sqrt(Rng.Randf()) * Units.Px(N.Wander.RadiusM);   // even over the disc
        _target = Inside(WanderCentre() + Vector2.FromAngle(angle) * distance);
    }

    /// <summary>Its haunt — or, pulled into a sub-realm that does not hold its haunt, that realm's centre.</summary>
    private Vector2 WanderCentre()
    {
        RealmInstance realm = Realm.Of(this);
        if (realm == null || realm.Space.Bounds.HasPoint(_haunt)) return _haunt;
        return realm.Space.Anchor;
    }

    // ── Aggro: chase, at a speed no level changes ──────────────────────────────────────
    protected override void UpdateAggro(float dt, CharacterController player)
    {
        _wasChasing = true;
        if (_swelling) { IntentVel = Vector2.Zero; return; }
        FlyTo(player.GlobalPosition, Units.Px(N.Chase.SpeedMps) * SpeedShare, dt);
    }

    /// <summary>Straight at a point through anything, arriving without overshooting it.</summary>
    private void FlyTo(Vector2 point, float speed, float dt)
    {
        Vector2 to = point - GlobalPosition;
        float distance = to.Length();
        if (distance < 0.5f || speed <= 0f || dt <= 0f) { IntentVel = Vector2.Zero; return; }
        IntentVel = to / distance * Mathf.Min(speed, distance / dt);
        if (Mathf.Abs(to.X) > 1f) { Dir = Mathf.Sign(to.X); FacingDir = Dir; }
    }

    // ── Haunt, Burst ──────────────────────────────────────────────────────────────────
    protected override void UpdateSkills(float dt, CharacterController player)
    {
        // A stun or a root holds a body with no gravity in both axes (the base stops only its walk).
        if (Stunned || Trapped) IntentVel = Vector2.Zero;

        // Haunt: its basic attack — no level gate, and silence does not stop it. A stunned or
        // rooted soul touches no one, as a stunned foe lands no body blow.
        if (!Stunned && !Trapped && player != null && Gap(player) <= 0f && TryHaunt(player)) return;

        if (_swelling) { TickSwell(dt); return; }

        // Burst (skill 2): chasing, and close.
        if (CanAct && IsAggro && player != null && Skill2Ready && Gap(player) <= Units.Px(N.Skill2.TriggerGapM))
            StartSwell();
    }

    /// <summary>The space between its body and the fighter's (0 or less: they touch).</summary>
    private float Gap(CharacterController player) =>
        GlobalPosition.DistanceTo(player.GlobalPosition) - HitRadius - player.HitRadius;

    private bool TryHaunt(CharacterController player)
    {
        Vector2 away = player.GlobalPosition - GlobalPosition;
        Vector2 shove = (away.LengthSquared() > 0.01f ? away.Normalized() : Vector2.Up) * Units.Px(N.Haunt.KnockbackMps);
        float dealt = Strike(player, new HitInfo(EffectiveDamage(BaseDamage), shove, N.Haunt.StunSec).From(this, "contact"));
        if (dealt <= 0f) return false;   // it could not be hurt just then: no haunt, and the soul stays
        UseUp("haunt", away);
        return true;
    }

    private void StartSwell()
    {
        _swelling = true;
        _swellLeft = N.Skill2.SwellSec;
        IntentVel = Vector2.Zero;
        // The foes' red tell; its reach is a circle, not a lane, so it is shown by the "swell" ring.
        SetTelegraphTint(new Color(1f, 0.3f, 0.3f), N.Skill2.SwellSec);
        CueBus.Emit(this, "swell", variant: CurrentLevel, size: Units.Px(N.Blast.RadiusM), magnitude: N.Skill2.SwellSec);
    }

    private void TickSwell(float dt)
    {
        IntentVel = Vector2.Zero;   // it stops
        _swellLeft -= dt;
        _shape.Swell = N.Skill2.SwellSec > 0f ? 1f - Mathf.Max(0f, _swellLeft) / N.Skill2.SwellSec : 1f;
        _shape.QueueRedraw();
        if (_swellLeft > 0f) return;
        ClearTelegraphTint();
        SoulBlast.Detonate(this, GlobalPosition, N.Blast, EffectiveDamage(N.Blast.Damage), FeedbackId, "s2.burst", this);
        UseUp("s2.burst", size: Units.Px(N.Blast.RadiusM));
    }

    // ── Last Breath ───────────────────────────────────────────────────────────────────
    /// <summary>Every way a soul can die is an attack — a hit, a burn a kit lit, an execute: the map's
    /// hazards never touch it (<see cref="FeelsTheMap"/>). A passive: silence does not stop it.</summary>
    protected override void OnDeath()
    {
        if (FoeStats.HasSkill1(CurrentLevel))
            SoulBlast.Leave(GetParent(), GlobalPosition, FeedbackId, CurrentLevel, HitRadius, FacingDir, N.Blast,
                N.Skill1.SwellSec, EffectiveDamage(N.Blast.Damage), ZIndex);
        base.OnDeath();
    }

    // ── The map's edge ────────────────────────────────────────────────────────────────
    /// <summary>The space it may not leave: the sub-realm it is in, else the battlefield; none in a
    /// scene with no realm spaces (a bare check stage).</summary>
    private Rect2? Bounds()
    {
        RealmInstance realm = Realm.Of(this);
        if (realm != null) return realm.Space.Bounds;
        if (GetTree().GetFirstNodeInGroup(Realm.SpacesGroup) is IRealmSpaces spaces && spaces.MainBounds.Size != Vector2.Zero)
            return spaces.MainBounds;
        return null;
    }

    /// <summary>A point moved inside the bounds, its whole body on the map.</summary>
    private Vector2 Inside(Vector2 point)
    {
        if (Bounds() is not Rect2 b) return point;
        float margin = Mathf.Min(HitRadius, Mathf.Min(b.Size.X, b.Size.Y) * 0.5f);
        return new Vector2(Mathf.Clamp(point.X, b.Position.X + margin, b.End.X - margin),
                           Mathf.Clamp(point.Y, b.Position.Y + margin, b.End.Y - margin));
    }

    private void KeepInside()
    {
        Vector2 inside = Inside(GlobalPosition);
        if (inside == GlobalPosition) return;
        GlobalPosition = inside;
        ExternalVel = Vector2.Zero;   // a shove into the edge ends there
    }

    // ── Sight: a circle nothing blocks (8 m; 12 m improved) ─────────────────────────────
    private float SightRange => Units.Px(FoeStats.HasImprovedSight(CurrentLevel) ? N.Sight.Improved.RangeM : N.Sight.RangeM);

    protected override bool CanSeePlayer(CharacterController player) =>
        GlobalPosition.DistanceTo(player.GlobalPosition) <= SightRange;

    protected override void DrawSight()
    {
        Color c = IsAggro ? new Color(1f, 0.4f, 0.3f, 0.7f) : new Color(0.6f, 0.95f, 1f, 0.5f);
        DrawArc(Vector2.Zero, SightRange, 0f, Mathf.Tau, 48, c, Units.ViewPx(2f));
    }

    // ── The picture ───────────────────────────────────────────────────────────────────
    /// <summary>Its clock moves only when its frame may (not through a stun or a hit-stop).</summary>
    protected override void UpdateAnimator(float dt)
    {
        _shape.Facing = FacingDir;
        if (!_swelling) _shape.Swell = 0f;
        _shape.Advance(dt);
    }
}
