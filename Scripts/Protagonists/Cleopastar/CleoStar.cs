using Godot;
using System;
using System.Collections.Generic;
using Fableland.Data;

/// <summary>Per-volley damage history: one Shift (Nut's Decree), or one white hole's burst of
/// five. It belongs to the volley rather than a character node so Gliding stars keep their
/// intended reduction after a protagonist switch.</summary>
public sealed class CleoGlideVolley
{
    private readonly Dictionary<ulong, int> _hitsByTarget = new();
    private readonly float[] _repeatHitMult;

    /// <param name="repeatHitMult">Her file's <c>shots.star.glide.repeatHitMult</c>: a foe's first
    /// blast in this volley, its second, then every later one.</param>
    public CleoGlideVolley(float[] repeatHitMult) => _repeatHitMult = repeatHitMult;

    public float ConsumeMultiplier(ICombatTarget target)
    {
        if (target == null) return 1f;
        ulong id = target.TargetId;
        _hitsByTarget.TryGetValue(id, out int priorHits);
        _hitsByTarget[id] = priorHits + 1;
        return _repeatHitMult is { Length: > 0 } table ? table[Mathf.Min(priorHits, table.Length - 1)] : 1f;
    }
}

/// <summary>Cleopastar's star interior is a real SoftVolume but belongs only to
/// Cleopastar; a protagonist swapped in later must not inherit its movement drag.</summary>
public partial class CleoStarSoftVolume : SoftVolume
{
    /// <summary>Its star's side: only a Cleopastar of that side moves through it (v0.21.4: a boss of
    /// hers and the player's Cleopastar can share a field).</summary>
    public CombatSide Side { get; set; } = CombatSide.Player;

    protected override bool AffectsBody(Node2D body) => body is Cleopastar cleo && cleo.Side == Side;
}

/// <summary>
/// One Cleopastar star (Docs/Cleopastar.gdd v3, "Stars"). It flies to the cursor, hovers, then
/// falls; Nut's Decree (Shift) sends it Gliding; the Eye of Ra (E) can draw it into a sun
/// (<see cref="CleoSun"/>), which absorbs it. Since v0.15 the star has one effect, the Normal
/// explosion: Apep's Maw and its Blackhole effect are gone.
///
/// Three sizes, three jobs (the owner, v0.15: "detection range to foes should be big, but
/// detection for grounds should be smaller; bullets should go through the platforms"):
/// the 2 m foe trigger (<see cref="NormalRadius"/>, also its blast), the 0.8 m drawn star
/// (<see cref="VisualRadius"/>), and a 0.2 m terrain probe on the Ground layer only, so a star
/// crosses every one-way platform and only solid ground stops it. Her 1 m jump-support volume
/// (<see cref="VolumeRadius"/>) is unchanged.
/// </summary>
public partial class CleoStar : Area2D
{
    private enum Motion { Flight, Hover, Falling, Gliding }

    public const string Group = "cleopastar_star";
    /// <summary>Whose look and sound a star's cues wear (Feedback.gdd §6.7).</summary>
    public const string CueOwner = "cleopastar";
    public const string StarTexturePath = "res://Assets/Sprites/Protagonists/Cleopastar/Fx/cleo_star.png";

    /// <summary>Its numbers (her file's <c>shots.star</c>), handed by the kit before AddChild — its
    /// <c>_Ready</c> sizes its shapes from them. A star placed alone (a check) reads Cleopastar's file.
    /// Round 2's graze (the owner: "stars should also deal dmg on the way if touching the enemies"):
    /// a star a sun has caught still does not explode, but grazes each foe its body touches on the
    /// way in, once per foe — <c>grazeDamage</c>, a third of its blast, one level-1 flare tick.</summary>
    public CleoStarNumbers Numbers
    {
        get => _n ??= Balance.Load<CleopastarNumbers>(CleopastarNumbers.Path).Shots.Star;
        set => _n = value;
    }
    private CleoStarNumbers _n;
    private CleoStarNumbers N => Numbers;
    /// <summary>The drawn star, tip to centre: its core (0.8 m across in v0.15; the 1 m disc was "too big").</summary>
    public float VisualRadius => Units.Px(N.CoreRadiusM);
    /// <summary>Her jump-support volume: the GDD's 1 m core.</summary>
    private float VolumeRadius => Units.Px(N.JumpVolume.RadiusM);
    /// <summary>What terrain sees of a star: a point on the Ground layer only.</summary>
    private float TerrainProbeRadius => Units.Px(N.TerrainProbeRadiusM);
    /// <summary>The foe trigger and the explosion: big on purpose.</summary>
    public float NormalRadius => Units.Px(N.BlastRadiusM);

    public event Action<CleoStar> FlightEnded;
    public event Action<CleoStar> Removed;

    public bool IsStationary => _motion != Motion.Gliding;
    public bool IsGliding => _motion == Motion.Gliding;
    public bool IsInFlight => _motion == Motion.Flight;
    /// <summary>Where it was a tick ago: a sun checks the whole step, so a 40 m/s glider cannot
    /// jump over it between two ticks.</summary>
    public Vector2 PreviousPosition => _previousPosition;
    /// <summary>The star's body, px: what touches a sun.</summary>
    public float CoreRadius => VisualRadius;
    /// <summary>Her damage multiplier when it was thrown (checks read it).</summary>
    public float DamageMultiplier => _damageMultiplier;
    /// <summary>Gone into a sun (absorbed, or made into one): it never exploded.</summary>
    public bool Absorbed => _absorbed;
    /// <summary>A sun holds it: it drifts in, and does not explode on foes on the way.</summary>
    public bool Caught => _caught;
    /// <summary>Whose side it fights on: its thrower's, taken when <see cref="Thrower"/> is set (v0.21.4:
    /// a BOSS Cleopastar's stars hit the player). A star placed alone is the player's.</summary>
    public CombatSide Side => _side;
    private CombatSide _side = CombatSide.Player;

    // ── State (pixo-rewind reads this list: Docs/_handoff/cleo.md) ──
    private Motion _motion = Motion.Flight;
    private Vector2 _direction = Vector2.Right;
    private Vector2 _lastDirection = Vector2.Right;
    private float _speed;
    private float _minimumDistance;
    private float _maximumDistance;
    private float _travelled;
    private bool _releaseBuffered;
    private bool _flightEnded;
    private float _hoverRemaining;
    private float _lifeRemaining;
    private float _glideElapsed;
    private CleoGlideVolley _volley;
    private float _damageMultiplier = 1f;
    private AmmoController _launchAmmo;
    private float _terrainCollisionWaiverRemaining;
    private bool _starVolumeActive;
    private bool _absorbed;
    private bool _caught;
    private Vector2 _previousPosition;
    /// <summary>Foes this star has grazed while caught (an outcome: not on the rewind tape).</summary>
    private readonly HashSet<ulong> _grazed = new();

    // ── Nodes and presentation ──
    private CollisionShape2D _contactShape;
    private Area2D _terrainProbe;
    private CollisionShape2D _terrainShape;
    private CleoStarSoftVolume _starVolume;
    private CollisionShape2D _starVolumeShape;
    private readonly HashSet<Cleopastar> _insideStarVolume = new();
    private Sprite2D _sprite;
    private float _age;
    private const int TrailLength = 10;
    private readonly Vector2[] _trail = new Vector2[TrailLength];
    private int _trailCount;
    private int _trailHead;

    private static Texture2D _starTexture;
    private static bool _starTextureLooked;

    public override void _Ready()
    {
        AddToGroup(Group);
        _contactShape = GetNode<CollisionShape2D>("CollisionShape2D");
        BodyEntered += OnBodyEntered;

        // The trigger sees its side's foes only (AimBySide, below). Terrain is the probe's business.
        SetCollisionMaskValue(Units.LayerGround, false);
        SetCollisionMaskValue(Units.LayerPlatform, false);

        // Ground only: a star passes every one-way platform (the owner, v0.15).
        _terrainProbe = new Area2D { Name = "TerrainProbe", CollisionLayer = 0, CollisionMask = 0 };
        _terrainProbe.SetCollisionMaskValue(Units.LayerGround, true);
        _terrainShape = new CollisionShape2D
        {
            Name = "CollisionShape2D",
            Shape = new CircleShape2D { Radius = TerrainProbeRadius },
        };
        _terrainProbe.AddChild(_terrainShape);
        _terrainProbe.BodyEntered += OnTerrainBodyEntered;
        AddChild(_terrainProbe);

        // A stationary star is enterable rather than standable. The core's small SoftVolume
        // slows only Cleopastar (her file's shots.star.jumpVolume) and supplies the exhausted-jump check
        // without creating a Platform-layer body that can collide with other stars.
        _starVolume = new CleoStarSoftVolume
        {
            Name = "StarSoftVolume",
            CollisionLayer = 0,
            CollisionMask = 0,
            StagnationIndex = N.JumpVolume.StagnationIndex,
            GravityIndex = N.JumpVolume.GravityIndex,
            // A kit volume, not terrain: it keeps the passive contract (slow her, keep her
            // jumps) instead of becoming something she swims in, as map volumes are.
            Swimmable = false,
        };
        _starVolumeShape = new CollisionShape2D
        {
            Name = "CollisionShape2D",
            Shape = new CircleShape2D { Radius = VolumeRadius },
            Disabled = true,
        };
        _starVolume.AddChild(_starVolumeShape);
        _starVolume.BodyEntered += OnStarVolumeBodyEntered;
        _starVolume.BodyExited += OnStarVolumeBodyExited;
        AddChild(_starVolume);
        AimBySide();

        Texture2D texture = StarTexture();
        if (texture != null)
        {
            _sprite = new Sprite2D { Name = "Star", Texture = texture };
            // The picture's tips reach 46 % of its width from the centre (cleo_fx.py).
            _sprite.Scale = Vector2.One * (VisualRadius / (texture.GetWidth() * 0.46f));
            AddChild(_sprite);
        }
        _previousPosition = GlobalPosition;
    }

    /// <summary>The star picture (Tools/cleo_fx/cleo_fx.py), or null when it was never imported:
    /// the star then draws itself.</summary>
    public static Texture2D StarTexture()
    {
        if (_starTextureLooked) return _starTexture;
        _starTextureLooked = true;
        _starTexture = ResourceLoader.Exists(StarTexturePath) ? GD.Load<Texture2D>(StarTexturePath) : null;
        return _starTexture;
    }

    /// <summary>Who threw it: the damage its explosions deal is credited to her, so what listens
    /// to damage dealt (Pome's Bravery's omni-vamp) hears it (audit v0.11.1 #14). Null after a
    /// Tab switch frees her; the star flies on and credits nobody.</summary>
    public CharacterController Thrower
    {
        get => _thrower;
        set
        {
            _thrower = value;
            // Its side is its thrower's, and stays when she is gone. Set right after AddChild, before
            // the star's first physics tick.
            if (value == null || value.Side == _side) return;
            _side = value.Side;
            AimBySide();
        }
    }
    private CharacterController _thrower;

    /// <summary>The trigger sees the bodies its side fights (crabs and bosses for the player's stars, the
    /// player for a boss's); the jump volume sees its own side's bodies, where its Cleopastar is.</summary>
    private void AimBySide()
    {
        CombatTargets.AimMask(this, _side);
        if (_starVolume == null) return;
        _starVolume.Side = _side;
        _starVolume.SetCollisionMaskValue(Units.LayerPlayer, _side == CombatSide.Player);
        _starVolume.SetCollisionMaskValue(Units.LayerFoes, _side == CombatSide.Foe);
    }

    private Node2D LiveThrower => Thrower != null && IsInstanceValid(Thrower) ? Thrower : null;

    private void Credit(float dealt)
    {
        if (dealt > 0f && LiveThrower != null) Thrower.ReportDamageDealt(dealt);
    }

    /// <summary>Called after AddChild so _Ready has created the terrain and star-volume probes.</summary>
    public void Init(Vector2 direction, float speed, float minDistance,
        float maxDistance, float damageMultiplier, AmmoController launchAmmo)
    {
        _direction = direction.LengthSquared() > 0.0001f ? direction.Normalized() : Vector2.Right;
        _lastDirection = _direction;
        _speed = speed;
        _minimumDistance = minDistance;
        _maximumDistance = maxDistance;
        _damageMultiplier = damageMultiplier;
        _launchAmmo = launchAmmo;
        _lifeRemaining = N.LifeSec;
        _terrainCollisionWaiverRemaining = N.TerrainWaiverSec;
        _previousPosition = GlobalPosition;
        RefreshVolume();
    }

    /// <summary>A star born Gliding along <paramref name="direction"/> — the white hole's burst
    /// when Cleopastar comes out of her Duat (Docs/Cleopastar.gdd, Q). No flight, no Glow, no
    /// attack interval: it never was a shot.</summary>
    public void InitGliding(Vector2 direction, CleoGlideVolley volley, float damageMultiplier)
    {
        _direction = direction.LengthSquared() > 0.0001f ? direction.Normalized() : Vector2.Right;
        _lastDirection = _direction;
        _damageMultiplier = damageMultiplier;
        _flightEnded = true;
        _motion = Motion.Gliding;
        _glideElapsed = 0f;
        _volley = volley;
        _lifeRemaining = N.Glide.LifeSec;
        _terrainCollisionWaiverRemaining = N.TerrainWaiverSec;
        _previousPosition = GlobalPosition;
        RefreshVolume();
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _age += dt;
        _previousPosition = GlobalPosition;

        _lifeRemaining -= dt;
        if (_lifeRemaining <= 0f)
        {
            NotifyFlightEnded();
            CueBus.EmitAt(CueOwner, "ba.star.fade", GlobalPosition, this, _side, size: VisualRadius,
                ownerClass: CueOwners.Projectile);
            QueueFree();
            return;
        }

        UpdateMotion(dt);
        UpdateTerrainCollisionWaiver(dt);
        if (_caught) GrazeTouched();
        RecordTrail();
        if (_sprite != null) _sprite.Rotation += dt * (IsGliding ? 9f : 1.2f);
        QueueRedraw();
    }

    public void ReleaseFlight()
    {
        if (_motion != Motion.Flight) return;
        if (_travelled >= _minimumDistance) EnterHover();
        else _releaseBuffered = true;
    }

    /// <summary>Converts a stationary star to a Gliding star. The captured aim point
    /// determines direction exactly once; it is not a destination or homing target.</summary>
    public void BeginGlide(Vector2 capturedAim, CleoGlideVolley volley)
    {
        if (!IsStationary) return;
        Vector2 toAim = capturedAim - GlobalPosition;
        _direction = toAim.LengthSquared() > 0.0001f ? toAim.Normalized() : _lastDirection;
        _lastDirection = _direction;
        _motion = Motion.Gliding;
        _glideElapsed = 0f;
        _volley = volley;
        _lifeRemaining = N.Glide.LifeSec;
        NotifyFlightEnded();
        RefreshVolume();
    }

    /// <summary>A sun draws a stationary star toward it (the Eye of Ra: 1.5 m/s, the owner's
    /// number). A Gliding star keeps its line: it is absorbed only if that line touches the sun.</summary>
    public void PullToward(Vector2 point, float step)
    {
        if (IsGliding || _absorbed || step <= 0f) return;
        Vector2 to = point - GlobalPosition;
        float distance = to.Length();
        if (distance < 0.001f) return;
        GlobalPosition += to / distance * Mathf.Min(step, distance);
    }

    /// <summary>A sun catches a star at rest within its star range (it stops hovering and
    /// falling, drifts in, and is the sun's: it does not explode on foes), or lets it go — then
    /// a foe already inside its trigger sets it off, as if it had just come in.</summary>
    /// <param name="wake">False when the sun is leaving with the arena: let go, set off nothing.</param>
    public void SetCaught(bool caught, bool wake = true)
    {
        if (_caught == caught || _absorbed) return;
        _caught = caught;
        if (caught || !wake || !IsInsideTree() || IsQueuedForDeletion()) return;
        foreach (Node2D body in GetOverlappingBodies())
        {
            OnBodyEntered(body);
            if (IsQueuedForDeletion()) break;
        }
    }

    /// <summary>A sun takes this star (or the Eye of Ra makes a sun of it): it goes without
    /// exploding. Releases the BA interval if it was still in flight.</summary>
    public void Absorb()
    {
        if (_absorbed) return;
        _absorbed = true;
        NotifyFlightEnded();
        SetStarVolumeActive(false);
        QueueFree();
    }

    /// <summary>Caught by a sun, it explodes on nobody — but every foe its body touches on the way
    /// in is grazed once (her file's <c>shots.star.grazeDamage</c>, times her damage multiplier).</summary>
    private void GrazeTouched()
    {
        if (!IsInsideTree() || _absorbed) return;
        var touched = new List<ICombatTarget>();
        foreach (ICombatTarget foe in CombatTargets.HostileTo(GetTree(), _side))
            if (!_grazed.Contains(foe.TargetId) && foe.GlobalPosition.DistanceTo(GlobalPosition) - foe.HitRadius <= VisualRadius)
                touched.Add(foe);
        foreach (ICombatTarget foe in touched)
        {
            _grazed.Add(foe.TargetId);
            Vector2 away = foe.GlobalPosition - GlobalPosition;
            HitInfo hit = new HitInfo(N.GrazeDamage * _damageMultiplier, Vector2.Zero)
                .FromRanged(CueOwner, "s2.graze", LiveThrower);
            Credit(foe.TakeHit(hit, GlobalPosition - away.Normalized() * 0.01f));
        }
    }

    private void UpdateMotion(float dt)
    {
        // A caught star at rest is the sun's to move.
        if (_caught && (_motion == Motion.Hover || _motion == Motion.Falling)) return;
        switch (_motion)
        {
            case Motion.Flight:
            {
                float step = _speed * dt;
                GlobalPosition += _direction * step;
                _travelled += step;
                _lastDirection = _direction;
                if (_travelled >= _maximumDistance || (_releaseBuffered && _travelled >= _minimumDistance))
                    EnterHover();
                break;
            }
            case Motion.Hover:
                _hoverRemaining -= dt;
                if (_hoverRemaining <= 0f)
                {
                    _motion = Motion.Falling;
                    RefreshVolume();
                }
                break;
            case Motion.Falling:
                GlobalPosition += Vector2.Down * Units.Px(N.FallMps) * dt;
                break;
            case Motion.Gliding:
            {
                _glideElapsed += dt;
                float t = Mathf.Clamp(_glideElapsed / N.Glide.RampSec, 0f, 1f);
                float glideSpeed = Mathf.Lerp(Units.Px(N.Glide.StartSpeedMps), Units.Px(N.Glide.MaxSpeedMps), t);
                GlobalPosition += _direction * glideSpeed * dt;
                _lastDirection = _direction;
                break;
            }
        }
    }

    private void EnterHover()
    {
        if (_motion != Motion.Flight) return;
        _motion = Motion.Hover;
        _hoverRemaining = N.HoverSec;
        NotifyFlightEnded();
        RefreshVolume();
    }

    private void OnBodyEntered(Node2D body)
    {
        if (body == null || _absorbed || _caught) return;
        // The broad effect trigger is for its side's foes only. Its own side is never a direct
        // collision target; her SoftVolume has exhausted-jump rules. A star takes its side from
        // whoever threw it (v0.21.4), as PumpKing's head does.
        if (body is CharacterController fighter && fighter.Side == _side) return;
        if (CombatTargets.TryGetHostile(body, _side, out ICombatTarget trigger)) ExplodeNormal(trigger);
    }

    private void OnTerrainBodyEntered(Node2D body)
    {
        if (body == null || _absorbed || _terrainCollisionWaiverRemaining > 0f)
            return;
        // Solid ground stops a star; one-way platforms are not on the probe's mask and
        // SoftVolumes are Areas, not bodies, so it crosses both.
        ExplodeNormal();
    }

    private void UpdateTerrainCollisionWaiver(float dt)
    {
        if (_terrainCollisionWaiverRemaining <= 0f) return;
        _terrainCollisionWaiverRemaining -= dt;
        if (_terrainCollisionWaiverRemaining > 0f || _terrainProbe == null) return;

        // BodyEntered events that occurred during the waiver are not replayed by
        // Godot, so resolve any terrain still overlapping at expiry. This preserves
        // intentional close terrain hits without the spawn-frame false positive.
        foreach (Node2D body in _terrainProbe.GetOverlappingBodies())
        {
            OnTerrainBodyEntered(body);
            if (IsQueuedForDeletion()) break;
        }
    }

    /// <summary>Consume a usable stationary star only when Cleopastar has no ordinary jump
    /// charges left and is currently inside this star's SoftVolume — by its ground point, as in
    /// every soft volume (2026-12-14): the star is under her feet, not merely touching her.</summary>
    public bool TryConsumeForExhaustedJump(Cleopastar cleo)
    {
        if (!_starVolumeActive || cleo == null || !cleo.InSoftVolume(_starVolume)
            || _motion == Motion.Gliding || _absorbed)
            return false;
        ExplodeNormal(); // Cleopastar is intentionally excluded from this explosion.
        return true;
    }

    /// <summary>The blast: everyone hostile within <see cref="NormalRadius"/> of the star (hit circles
    /// count), and always the foe that set it off — the trigger is its body's shape touching the 2 m
    /// circle, which can happen before its hit circle is inside it (v0.15: a crab 1.6 m off a star's
    /// line set it off and took nothing).</summary>
    private void ExplodeNormal(ICombatTarget trigger = null)
    {
        if (!IsInsideTree() || _absorbed || IsQueuedForDeletion()) return;
        NotifyFlightEnded();

        bool gliding = _motion == Motion.Gliding;
        float damage = N.Damage;
        float knockback = 0f;
        if (gliding)
        {
            float t = Mathf.Clamp(_glideElapsed / N.Glide.RampSec, 0f, 1f);
            damage = Mathf.Lerp(N.Damage, N.Glide.MaxDamage, t);
            knockback = Mathf.Lerp(0f, Units.Px(N.Glide.MaxKnockbackMps), t);
        }

        // A stationary star's blast is the BA's; a gliding one is Nut's Decree's (or the white
        // hole's burst, which glides the same way).
        string action = gliding ? "s1.glide" : "ba.star";
        foreach (ICombatTarget foe in CombatTargets.HostileTo(GetTree(), _side))
        {
            Vector2 to = foe.GlobalPosition - GlobalPosition;
            float distance = to.Length();
            if (distance - foe.HitRadius > NormalRadius && !ReferenceEquals(foe, trigger)) continue;

            float damageMult = gliding ? _volley?.ConsumeMultiplier(foe) ?? 1f : 1f;
            Vector2 push = knockback > 0f
                ? (distance > 0.001f ? to / distance : _lastDirection) * knockback : Vector2.Zero;
            HitInfo hit = new HitInfo(damage * _damageMultiplier * damageMult, push)
                .FromRanged(CueOwner, action, LiveThrower, gliding ? 1 : 0);
            Credit(foe.TakeHit(hit, GlobalPosition));
        }

        CueBus.EmitAt(CueOwner, "ba.star.burst", GlobalPosition, this, _side, variant: gliding ? 1 : 0,
            size: NormalRadius, magnitude: damage * _damageMultiplier, direction: _lastDirection,
            ownerClass: CueOwners.Projectile);
        QueueFree();
    }

    private void RefreshVolume()
    {
        if (_contactShape?.Shape is CircleShape2D circle) circle.Radius = NormalRadius;
        if (_terrainShape?.Shape is CircleShape2D terrainCircle) terrainCircle.Radius = TerrainProbeRadius;
        if (_starVolumeShape?.Shape is CircleShape2D volumeCircle) volumeCircle.Radius = VolumeRadius;
        bool canEnter = !_absorbed && (_motion == Motion.Hover || _motion == Motion.Falling);
        SetStarVolumeActive(canEnter);
    }

    private void SetStarVolumeActive(bool value)
    {
        if (_starVolumeActive == value) return;
        _starVolumeActive = value;
        if (_starVolumeShape != null)
            _starVolumeShape.SetDeferred(CollisionShape2D.PropertyName.Disabled, !value);
        if (!value) ClearStarVolumeOccupants();
    }

    private void OnStarVolumeBodyEntered(Node2D body)
    {
        if (body is Cleopastar cleo && cleo.Side == _side) _insideStarVolume.Add(cleo);
    }

    private void OnStarVolumeBodyExited(Node2D body)
    {
        if (body is Cleopastar cleo) _insideStarVolume.Remove(cleo);
    }

    private void ClearStarVolumeOccupants()
    {
        foreach (Cleopastar cleo in _insideStarVolume)
            if (IsInstanceValid(cleo)) cleo.ExitSoftVolume(_starVolume);
        _insideStarVolume.Clear();
    }

    private void NotifyFlightEnded()
    {
        if (_flightEnded) return;
        _flightEnded = true;
        // A star may finish after its source body was Tab-switched out. This controller
        // is deliberately data-only; its state was saved by the source body before it
        // left, and RequestReload/interval persistence makes this update survive too.
        _launchAmmo?.StartAttackInterval();
        FlightEnded?.Invoke(this);
    }

    public override void _ExitTree()
    {
        ClearStarVolumeOccupants();
        NotifyFlightEnded();
        Removed?.Invoke(this);
    }

    // ── Presentation: a carambola slice, its glow, and a glider's tail ──────────────
    private static readonly Color Gold = new("#fbe08a");
    private static readonly Color DeepGold = new("#d9a441");
    private static readonly Color Teal = new("#35b3a8");

    private void RecordTrail()
    {
        if (!IsGliding) { _trailCount = 0; return; }
        _trail[_trailHead] = GlobalPosition;
        _trailHead = (_trailHead + 1) % TrailLength;
        _trailCount = Mathf.Min(_trailCount + 1, TrailLength);
    }

    public override void _Draw()
    {
        float r = VisualRadius;
        float pulse = 0.85f + 0.15f * Mathf.Sin(_age * 6f);
        // The tail of a glider: a gold streak that thins to teal.
        if (_trailCount > 1)
        {
            Vector2 previous = Vector2.Zero;
            for (int i = 0; i < _trailCount; i++)
            {
                int index = (_trailHead - 1 - i + TrailLength * 2) % TrailLength;
                Vector2 point = _trail[index] - GlobalPosition;
                if (i > 0)
                {
                    float k = 1f - i / (float)_trailCount;
                    Color tint = Teal.Lerp(Gold, k);
                    DrawLine(previous, point, new Color(tint, 0.55f * k), r * 0.9f * k + Units.ViewPx(1f));
                }
                previous = point;
            }
        }
        // A soft halo under the star: it reads on any canvas.
        DrawCircle(Vector2.Zero, r * 1.45f * pulse, new Color(Gold, 0.16f));
        DrawCircle(Vector2.Zero, r * 1.05f, new Color(Teal, 0.12f));
        if (_sprite == null) DrawStarShape(r, Gold, DeepGold);
    }

    /// <summary>The fallback star when its picture was never imported (a fresh checkout run
    /// headless before `--import`).</summary>
    private void DrawStarShape(float r, Color fill, Color edge)
    {
        var points = new Vector2[10];
        for (int i = 0; i < 10; i++)
        {
            float a = -Mathf.Pi / 2f + i * Mathf.Pi / 5f + (_sprite?.Rotation ?? _age);
            points[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (i % 2 == 0 ? r : r * 0.48f);
        }
        DrawColoredPolygon(points, fill);
        var outline = new Vector2[11];
        Array.Copy(points, outline, 10);
        outline[10] = points[0];
        DrawPolyline(outline, edge, Units.ViewPx(1.5f));
    }
}
