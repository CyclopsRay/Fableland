using Godot;
using System.Collections.Generic;

/// <summary>
/// The Eye of Ra (E, v0.15; Docs/Cleopastar.gdd v3): Cleopastar makes one of her stars a sun.
///
/// It hangs where the star was. Stars at rest (hovering or falling) within its star range
/// (10 m, the owner's number) are caught: they stop exploding on foes and drift in at 1.5 m/s
/// (the owner's), and each one that reaches it is absorbed. A star in motion — in its BA
/// flight or Gliding — keeps its line, explodes on foes as ever, and is absorbed only if that
/// line meets the sun: so Nut's Decree aimed at the sun feeds it at once. Foes within its foe
/// range (3 m, the owner's) are pulled toward its heart.
///
/// Each absorbed star is a level, up to 4 absorbed (5 stars in all, the owner's): the sun, its
/// ranges and its damage grow with each. It flares when she presses E again, or when its life
/// runs out: four ticks, 0.2 s apart, that burn, stun and execute everything in its foe range
/// — the old Blackhole's sequence and damage at level 1 (the owner: "its damage remains the
/// same"), two and a half times it at level 5. The last tick throws them out.
///
/// It is not a star: Shift does not move it, and it counts as one of her five.
/// </summary>
public partial class CleoSun : Node2D
{
    // ── The owner's numbers ──
    public const float StarRangeM = 10f;
    public const float StarPullMps = 1.5f;
    public const float FoeRangeM = 3f;
    /// <summary>Its own star and four absorbed.</summary>
    public const int MaxLevel = 5;

    // ── Mine (Docs/Cleopastar.gdd v3, E) ──
    public const float StarRangeGrowM = 1f;        // 10 → 14 m
    public const float FoeRangeGrowM = 0.5f;       // 3 → 5 m
    public const float FoePullMps = 4f;            // a walking foe is drawn in; a dashing boss escapes
    public const float FoePullGrowMps = 0.5f;      // 4 → 6 m/s
    public const float CoreM = 0.6f;               // the drawn disc's radius, 1.2 m across
    public const float CoreGrowM = 0.2f;           // → 1.4 m (2.8 m across)
    public const float TickDamage = 10f;           // the Blackhole's tick (v2.3)
    public const float TickDamageGrow = 3.75f;     // → 25 a tick at level 5
    public const int TickCount = 4;
    public const float TickInterval = 0.2f;
    public const float TickStun = 0.2f;
    public const float ExecuteBelow = 0.10f;
    public const float BurstKnockbackMps = 6f;     // the fourth tick throws them out
    public const float LifeSeconds = 8f;
    /// <summary>A second press this soon after the first is not a recast (a double tap).</summary>
    public const float RecastAfterSeconds = 0.25f;
    public const float FadeSeconds = 0.35f;

    // ── Round 2: Nut's Decree shoots it (the owner: "the sun is just a stronger bullet she can
    // fire at any time, that can hit the target more easily") ──
    /// <summary>A gliding star's speed and line: 20 → 40 m/s over 1.5 s, 3 s long.</summary>
    public const float GlideStartMps = 20f;
    public const float GlideMaxMps = 40f;
    public const float GlideRampSeconds = 1.5f;
    public const float GlideLifeSeconds = 3f;
    /// <summary>It meets a foe whose hit circle comes within this of its heart: a star's 2 m, or its
    /// disc and a metre more once it has grown past that.</summary>
    public const float TriggerMinM = 2f;
    public const float TriggerOverCoreM = 1f;
    /// <summary>What solid ground sees of it (one-way platforms do not stop it, as they do not stop
    /// a star), ignored for its first tenth of a second.</summary>
    public const float TerrainProbeM = 0.3f;
    public const float TerrainWaiverSeconds = 0.1f;

    public const string CueOwner = CleoStar.CueOwner;
    public const string SunTexturePath = "res://Assets/Sprites/Protagonists/Cleopastar/Fx/cleo_sun.png";

    public enum Phase { Shining, Flaring, Over }

    public Phase Stage { get; private set; } = Phase.Shining;
    public bool Shining => Stage == Phase.Shining;
    public int Level => 1 + _absorbed;
    public int Absorbed => _absorbed;
    public float Age => _age;
    public float CoreRadius => Units.Px(CoreM + CoreGrowM * (Level - 1));
    public float StarRange => Units.Px(StarRangeM + StarRangeGrowM * (Level - 1));
    public float FoeRange => Units.Px(FoeRangeM + FoeRangeGrowM * (Level - 1));
    public float FoePullSpeed => Units.Px(FoePullMps + FoePullGrowMps * (Level - 1));
    public float DamagePerTick => TickDamage + TickDamageGrow * (Level - 1);
    public int TicksDone => _ticksDone;
    /// <summary>Shot by Nut's Decree, on its way.</summary>
    public bool Gliding => _gliding;
    public float TriggerRadius => Mathf.Max(Units.Px(TriggerMinM), CoreRadius + Units.Px(TriggerOverCoreM));
    /// <summary>Stars it holds now (caught, drifting in).</summary>
    public int CaughtCount => _caught.Count;

    public CharacterController Thrower { get; private set; }

    /// <summary>A body switched in for her by Tab adopts her sun: its burns are credited to it.</summary>
    public void Adopt(CharacterController thrower)
    {
        if (thrower != null && IsInstanceValid(thrower)) Thrower = thrower;
    }

    // ── State (pixo-rewind: Docs/_handoff/cleo.md) ──
    private int _absorbed;
    private float _age;
    private float _life;
    private float _flareClock;
    private int _ticksDone;
    private float _fade;
    private float _damageMultiplier = 1f;
    private CombatSide _side = CombatSide.Player;
    private string _pullSource;
    private readonly List<ICombatTarget> _pulled = new();
    private readonly List<ICombatTarget> _seen = new();
    private readonly HashSet<CleoStar> _caught = new();
    private readonly List<CleoStar> _scratch = new();
    private bool _begun;
    private bool _gliding;
    private Vector2 _glideDirection = Vector2.Right;
    private float _glideElapsed;
    private Vector2 _previousPosition;
    private CircleShape2D _probeShape;

    // ── Presentation ──
    private Sprite2D _disc;
    private float _absorbPulse;
    private float _shownRadius;

    public void Begin(CharacterController thrower, Vector2 at, float damageMultiplier)
    {
        Thrower = thrower;
        _side = thrower?.Side ?? CombatSide.Player;
        _damageMultiplier = damageMultiplier;
        GlobalPosition = at;
        _life = LifeSeconds;
        _pullSource = $"CleoSun:{GetInstanceId()}";
        _begun = true;
        _shownRadius = CoreRadius * 0.4f;
        ZIndex = 5;

        Texture2D texture = ResourceLoader.Exists(SunTexturePath) ? GD.Load<Texture2D>(SunTexturePath) : null;
        if (texture != null)
        {
            _disc = new Sprite2D { Name = "Disc", Texture = texture };
            AddChild(_disc);
        }
        CueBus.StartAt(CueOwner, "s2.sun", this, at, _side, variant: Level, size: CoreRadius, magnitude: LifeSeconds,
            ownerClass: CueOwners.Projectile);
    }

    /// <summary>A Decree aimed this close to the sun (its disc, and half again) is a Decree to feed
    /// it: the stars glide into it and it stays.</summary>
    public const float FeedAimShare = 1.5f;

    /// <summary>Nut's Decree shoots it (round 2): toward the captured point and on along its line, a
    /// gliding star's speed. It keeps pulling foes in its foe range as it flies and absorbs stars it
    /// touches; it flares at its level where it meets a foe, solid ground or its line's end. A Decree
    /// aimed at the sun itself shoots it nowhere — it feeds it (the stars glide into it) and it
    /// stays. False when it stays, is not shining or is already on its way.</summary>
    public bool Shoot(Vector2 capturedAim)
    {
        if (Stage != Phase.Shining || _gliding) return false;
        Vector2 to = capturedAim - GlobalPosition;
        if (to.Length() <= CoreRadius * FeedAimShare) return false;
        _glideDirection = to.LengthSquared() > 1e-4f ? to.Normalized() : Vector2.Right;
        _gliding = true;
        _glideElapsed = 0f;
        _previousPosition = GlobalPosition;
        ReleaseCaught();
        CueBus.EmitAt(CueOwner, "s2.shot", GlobalPosition, this, _side, variant: Level, size: CoreRadius,
            magnitude: DamagePerTick * _damageMultiplier, direction: _glideDirection, ownerClass: CueOwners.Projectile);
        return true;
    }

    /// <summary>E again while it shines: it flares now. False if it is too young or already flaring.</summary>
    public bool Recast()
    {
        if (Stage != Phase.Shining || _age < RecastAfterSeconds) return false;
        BeginFlare();
        return true;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!_begun) return;
        float dt = (float)delta;
        _age += dt;
        _absorbPulse = Mathf.Max(0f, _absorbPulse - dt);

        switch (Stage)
        {
            case Phase.Shining:
                _previousPosition = GlobalPosition;
                if (_gliding) Glide(dt);
                else TendStars(dt);
                if (Stage != Phase.Shining) break;      // it met something on its way
                PullFoes();
                _life -= dt;
                if (_life <= 0f) BeginFlare();
                break;
            case Phase.Flaring:
                PullFoes();
                _flareClock += dt;
                while (_ticksDone < TickCount && _flareClock + 1e-4f >= _ticksDone * TickInterval)
                    FlareTick();
                if (_ticksDone >= TickCount && _flareClock >= (TickCount - 1) * TickInterval + 0.1f) End();
                break;
            case Phase.Over:
                _fade -= dt;
                Modulate = new Color(1f, 1f, 1f, Mathf.Clamp(_fade / FadeSeconds, 0f, 1f));
                if (_fade <= 0f) QueueFree();
                break;
        }
        float target = Stage == Phase.Flaring ? Mathf.Max(CoreRadius, FoeRange * 0.55f) : CoreRadius;
        _shownRadius = Mathf.Lerp(_shownRadius, target, 1f - Mathf.Exp(-dt * 10f));
        QueueRedraw();
    }

    // ── Shot (round 2) ─────────────────────────────────────────────────────────────

    private void Glide(float dt)
    {
        _glideElapsed += dt;
        float t = Mathf.Clamp(_glideElapsed / GlideRampSeconds, 0f, 1f);
        GlobalPosition += _glideDirection * Units.Px(Mathf.Lerp(GlideStartMps, GlideMaxMps, t)) * dt;
        AbsorbTouched();
        if (MeetsFoe() || (_glideElapsed > TerrainWaiverSeconds && MeetsGround()) || _glideElapsed >= GlideLifeSeconds)
            BeginFlare();
    }

    /// <summary>On its way it catches no star — but takes every star it touches, its whole step
    /// and the star's both counted, so neither can skip the other.</summary>
    private void AbsorbTouched()
    {
        if (Level >= MaxLevel) return;
        _scratch.Clear();
        foreach (Node node in GetTree().GetNodesInGroup(CleoStar.Group))
            if (node is CleoStar star && IsInstanceValid(star) && !star.IsQueuedForDeletion() && !star.Absorbed)
                _scratch.Add(star);
        foreach (CleoStar star in _scratch)
        {
            if (Level >= MaxLevel) break;
            float reach = CoreRadius + star.CoreRadius;
            if (DistanceToSegment(star.GlobalPosition, _previousPosition, GlobalPosition) <= reach
                || DistanceToSegment(GlobalPosition, star.PreviousPosition, star.GlobalPosition) <= reach)
                AbsorbStar(star);
        }
    }

    private bool MeetsFoe()
    {
        float trigger = TriggerRadius;
        foreach (ICombatTarget foe in CombatTargets.HostileTo(GetTree(), _side))
            if (DistanceToSegment(foe.GlobalPosition, _previousPosition, GlobalPosition) - foe.HitRadius <= trigger)
                return true;
        return false;
    }

    private bool MeetsGround()
    {
        PhysicsDirectSpaceState2D space = GetWorld2D()?.DirectSpaceState;
        if (space == null) return false;
        _probeShape ??= new CircleShape2D { Radius = Units.Px(TerrainProbeM) };
        var query = new PhysicsShapeQueryParameters2D
        {
            Shape = _probeShape,
            Transform = new Transform2D(0f, GlobalPosition),
            CollisionMask = 1u << (Units.LayerGround - 1),
        };
        return space.IntersectShape(query, 1).Count > 0;
    }

    // ── Stars ───────────────────────────────────────────────────────────────────

    private void TendStars(float dt)
    {
        _scratch.Clear();
        foreach (Node node in GetTree().GetNodesInGroup(CleoStar.Group))
            if (node is CleoStar star && IsInstanceValid(star) && !star.IsQueuedForDeletion() && !star.Absorbed)
                _scratch.Add(star);

        Vector2 centre = GlobalPosition;
        float pull = Units.Px(StarPullMps) * dt;
        foreach (CleoStar star in _scratch)
        {
            if (Level >= MaxLevel) break;
            // Touching: the whole step it took this tick, so a 40 m/s glider cannot skip over.
            float reach = CoreRadius + star.CoreRadius;
            if (DistanceToSegment(centre, star.PreviousPosition, star.GlobalPosition) <= reach)
            {
                AbsorbStar(star);
                continue;
            }
            bool atRest = !star.IsGliding && !star.IsInFlight;
            bool inRange = star.GlobalPosition.DistanceTo(centre) <= StarRange;
            if (atRest && inRange)
            {
                if (_caught.Add(star)) star.SetCaught(true);
                star.PullToward(centre, pull);
            }
            else if (_caught.Remove(star)) star.SetCaught(false);
        }
        // Full: it lets go of what it held (they are her stars again, and may explode).
        if (Level >= MaxLevel) ReleaseCaught();
        _caught.RemoveWhere(star => !IsInstanceValid(star) || star.IsQueuedForDeletion());
    }

    private void AbsorbStar(CleoStar star)
    {
        _caught.Remove(star);
        star.Absorb();
        _absorbed++;
        _absorbPulse = 0.4f;
        CueBus.EmitAt(CueOwner, "s2.absorb", GlobalPosition, this, _side, variant: Level, size: CoreRadius,
            magnitude: DamagePerTick * _damageMultiplier, direction: (GlobalPosition - star.GlobalPosition).Normalized(),
            ownerClass: CueOwners.Projectile);
    }

    private void ReleaseCaught(bool wake = true)
    {
        foreach (CleoStar star in _caught)
            if (IsInstanceValid(star) && !star.IsQueuedForDeletion()) star.SetCaught(false, wake);
        _caught.Clear();
    }

    private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lengthSquared = ab.LengthSquared();
        if (lengthSquared < 1e-6f) return p.DistanceTo(a);
        float t = Mathf.Clamp((p - a).Dot(ab) / lengthSquared, 0f, 1f);
        return p.DistanceTo(a + ab * t);
    }

    // ── Foes ────────────────────────────────────────────────────────────────────

    private void PullFoes()
    {
        _seen.Clear();
        float range = FoeRange;
        float speed = FoePullSpeed;
        foreach (ICombatTarget foe in CombatTargets.HostileTo(GetTree(), _side))
        {
            Vector2 toCentre = GlobalPosition - foe.GlobalPosition;
            float distance = toCentre.Length();
            if (distance - foe.HitRadius > range) continue;
            // Eased over the last half metre, so a foe at the heart is held, not shaken.
            float ease = Mathf.Clamp(distance / Units.Px(0.5f), 0f, 1f);
            Vector2 velocity = distance > 0.001f ? toCentre / distance * speed * ease : Vector2.Zero;
            foe.SetContinuousExternalVelocity(_pullSource, velocity);
            _seen.Add(foe);
            if (!_pulled.Contains(foe)) _pulled.Add(foe);
        }
        for (int i = _pulled.Count - 1; i >= 0; i--)
        {
            ICombatTarget foe = _pulled[i];
            if (!CombatTargets.IsAlive(foe) || !_seen.Contains(foe))
            {
                if (CombatTargets.IsAlive(foe)) foe.ClearContinuousExternalVelocity(_pullSource);
                _pulled.RemoveAt(i);
            }
        }
    }

    private void ClearPulls()
    {
        foreach (ICombatTarget foe in _pulled)
            if (CombatTargets.IsAlive(foe)) foe.ClearContinuousExternalVelocity(_pullSource);
        _pulled.Clear();
        _seen.Clear();
    }

    // ── The flare ───────────────────────────────────────────────────────────────

    private void BeginFlare()
    {
        if (Stage != Phase.Shining) return;
        _gliding = false;                       // it burns where it met what stopped it
        Stage = Phase.Flaring;
        _flareClock = 0f;
        _ticksDone = 0;
        ReleaseCaught();
        CueBus.StopAt(CueOwner, "s2.sun", this, ownerClass: CueOwners.Projectile);
        CueBus.EmitAt(CueOwner, "s2.flare", GlobalPosition, this, _side, variant: Level, size: FoeRange,
            magnitude: DamagePerTick * _damageMultiplier, ownerClass: CueOwners.Projectile);
    }

    private void FlareTick()
    {
        _ticksDone++;
        bool last = _ticksDone >= TickCount;
        float damage = DamagePerTick * _damageMultiplier;
        Node2D credit = Thrower != null && IsInstanceValid(Thrower) ? Thrower : null;
        var victims = new List<ICombatTarget>();
        foreach (ICombatTarget foe in CombatTargets.HostileTo(GetTree(), _side)) victims.Add(foe);
        foreach (ICombatTarget foe in victims)
        {
            Vector2 to = foe.GlobalPosition - GlobalPosition;
            float distance = to.Length();
            if (distance - foe.HitRadius > FoeRange) continue;
            Vector2 knock = last
                ? (distance > 0.001f ? to / distance : Vector2.Up) * Units.Px(BurstKnockbackMps)
                : Vector2.Zero;
            HitInfo hit = new HitInfo(damage, knock, TickStun).FromRanged(CueOwner, "s2.flare", credit, _ticksDone);
            float dealt = foe.TakeHit(hit, GlobalPosition);
            if (dealt > 0f && credit != null) Thrower.ReportDamageDealt(dealt);
            if (CombatTargets.IsAlive(foe) && foe.CurrentHp < foe.MaxHP * ExecuteBelow) foe.Execute();
        }
        CueBus.EmitAt(CueOwner, "s2.flare.tick", GlobalPosition, this, _side, variant: _ticksDone, size: FoeRange,
            magnitude: damage, ownerClass: CueOwners.Projectile);
    }

    private void End()
    {
        Stage = Phase.Over;
        _fade = FadeSeconds;
        ClearPulls();
    }

    public override void _ExitTree()
    {
        // Leaving (its fade is over, or the arena is going): the stars it held are hers again,
        // but nothing is set off on the way out.
        ReleaseCaught(wake: false);
        ClearPulls();
        if (_begun && Stage == Phase.Shining)
            CueBus.StopAt(CueOwner, "s2.sun", this, ownerClass: CueOwners.Projectile);
    }

    // ── Presentation: the disc, its rays, its rings ─────────────────────────────────
    private static readonly Color Gold = new("#fbe08a");
    private static readonly Color DeepGold = new("#d9a441");
    private static readonly Color Amber = new("#ec9628");
    private static readonly Color Teal = new("#35b3a8");
    private static readonly Color WhiteHot = new("#fffdf0");

    public override void _Draw()
    {
        if (!_begun) return;
        float r = _shownRadius;
        float flare = Stage == Phase.Flaring ? Mathf.Clamp(_flareClock / ((TickCount - 1) * TickInterval), 0f, 1f) : 0f;
        float breathe = 1f + 0.05f * Mathf.Sin(_age * 5f) + 0.25f * _absorbPulse;

        // The ranges, faint: where foes are pulled from (gold), where stars are caught (teal).
        if (Stage == Phase.Shining)
        {
            DrawDashedRing(FoeRange, new Color(DeepGold, 0.42f), Units.ViewPx(1.5f), 0.55f);
            if (Level < MaxLevel && !_gliding) DrawDashedRing(StarRange, new Color(Teal, 0.18f), Units.ViewPx(1f), 0.25f);
        }
        // Shot: a comet's tail of its own light behind it.
        if (_gliding)
        {
            Vector2 back = -_glideDirection * r * (3f + 2f * Mathf.Clamp(_glideElapsed / GlideRampSeconds, 0f, 1f));
            Vector2 side = new Vector2(-_glideDirection.Y, _glideDirection.X) * r * 0.8f;
            DrawColoredPolygon(new[] { side, back, -side }, new Color(Amber, 0.35f));
            DrawColoredPolygon(new[] { side * 0.45f, back * 0.8f, -side * 0.45f }, new Color(Gold, 0.55f));
        }

        // The corona: soft layered glow, wider as it grows.
        for (int i = 4; i >= 1; i--)
            DrawCircle(Vector2.Zero, r * (1f + 0.35f * i) * breathe, new Color(Gold, 0.05f + 0.02f * (5 - i) + 0.1f * flare));

        // Rays: twelve tapering wedges, turning slowly; longer with each level.
        int rays = 12;
        float rayLength = r * (0.55f + 0.12f * Level) * breathe * (1f + flare);
        for (int i = 0; i < rays; i++)
        {
            float a = _age * 0.6f + i * Mathf.Tau / rays;
            float length = rayLength * (i % 2 == 0 ? 1f : 0.6f) * (0.85f + 0.15f * Mathf.Sin(_age * 7f + i));
            Vector2 dir = new(Mathf.Cos(a), Mathf.Sin(a));
            Vector2 side = new(-dir.Y, dir.X);
            float half = r * 0.16f;
            DrawColoredPolygon(new[] { dir * r * 0.92f + side * half, dir * (r + length), dir * r * 0.92f - side * half },
                new Color(i % 2 == 0 ? Gold : Amber, 0.75f));
        }

        // The disc itself (its picture's edge is at 34 % of its width).
        if (_disc != null && _disc.Texture != null)
        {
            _disc.Scale = Vector2.One * (r * breathe / (_disc.Texture.GetWidth() * 0.34f));
            _disc.Modulate = Colors.White.Lerp(new Color(1.4f, 1.35f, 1.2f), flare);
        }
        else
        {
            DrawCircle(Vector2.Zero, r * breathe, Amber);
            DrawCircle(Vector2.Zero, r * 0.8f * breathe, Gold);
            DrawCircle(Vector2.Zero, r * 0.4f * breathe, WhiteHot);
        }

        // A star being absorbed: a teal ring closing on the disc.
        if (_absorbPulse > 0f)
        {
            float k = _absorbPulse / 0.4f;
            DrawArc(Vector2.Zero, r * (1f + 1.2f * k), 0f, Mathf.Tau, 48, new Color(Teal, 0.8f * k), Units.ViewPx(3f));
        }

        // The flare: a white-hot ring sweeping out to the burn's edge with each tick.
        if (Stage == Phase.Flaring || Stage == Phase.Over)
        {
            float pulse = Stage == Phase.Over ? 1f : (_flareClock % TickInterval) / TickInterval;
            DrawArc(Vector2.Zero, Mathf.Lerp(r, FoeRange, pulse), 0f, Mathf.Tau, 64, new Color(WhiteHot, 0.85f * (1f - pulse)), Units.ViewPx(4f));
            DrawCircle(Vector2.Zero, FoeRange, new Color(Amber, 0.12f + 0.1f * (1f - pulse)));
        }

        // Its level, as small stars on the rim: one per star it holds (its own and those absorbed).
        for (int i = 0; i < Level; i++)
        {
            float a = -Mathf.Pi / 2f + i * Mathf.Tau / MaxLevel;
            Vector2 at = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (r * breathe + Units.ViewPx(7f));
            DrawCircle(at, Units.ViewPx(3.2f), new Color(WhiteHot, 0.95f));
            DrawCircle(at, Units.ViewPx(1.8f), Teal);
        }
    }

    private void DrawDashedRing(float radius, Color colour, float width, float fill)
    {
        int dashes = Mathf.Max(24, (int)(Mathf.Tau * radius / Units.Px(0.8f)));
        float step = Mathf.Tau / dashes;
        float turn = _age * 0.15f;
        for (int i = 0; i < dashes; i++)
            DrawArc(Vector2.Zero, radius, turn + i * step, turn + i * step + step * fill, 4, colour, width);
    }
}
