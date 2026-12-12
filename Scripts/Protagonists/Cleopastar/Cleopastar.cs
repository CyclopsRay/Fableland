using Godot;
using System.Collections.Generic;
using Fableland.Data;
using Fableland.Realms;
using Fableland.Run;

/// <summary>
/// Cleopastar — precision sniper (Docs/Cleopastar.gdd v3). Her five shared-ammo Glows become
/// stars; Nut's Decree (Shift) sends the stars at rest Gliding; the Eye of Ra (E) makes one a
/// sun that draws stars and foes in, grows with each star it absorbs and flares; the Duat Gate
/// (Q) opens a blackhole — a passage at half scale — that whoever touches rides for 3 s and
/// leaves through a white hole. Inside it her stars become lasers across the battlefield, and
/// her Shift and E command her stars there through the way-out projection.
/// </summary>
public partial class Cleopastar : CharacterController
{
    public override string FeedbackId => "cleopastar";

    /// <summary>The star she throws (wiring; its numbers are her file's <c>shots.star</c>).</summary>
    [Export] public PackedScene CleoStarScene;

    /// <summary>Her numbers: <c>Data/Balance/Protagonists/Cleopastar.json</c> (T60), her body and
    /// magazine played by the base before <see cref="InitCharacter"/>. A boss of hers overrides
    /// <see cref="NumbersPath"/>, and <see cref="ReadNumbers"/> when its file has more.</summary>
    protected override string NumbersPath => CleopastarNumbers.Path;
    protected virtual CleopastarNumbers ReadNumbers() => Balance.Load<CleopastarNumbers>(NumbersPath);
    private CleopastarNumbers _numbers;
    /// <summary>Lazy: the HUD may ask a cooldown before <c>_Ready</c>.</summary>
    protected CleopastarNumbers N => _numbers ??= ReadNumbers();
    /// <summary>Stars and her sun on the field, all counted: at this many she throws no more.</summary>
    public int MaxStars => N.Ba.MaxStars;

    private readonly List<CleoStar> _stars = new();
    private CleoStar _flightStar;
    private CleoSun _sun;
    private CleoBlackhole _blackhole;
    private float _shiftCooldown;
    private float _sunCooldown;

    public override (float Remaining, float Max) ShiftCooldown => (_shiftCooldown, ScaleCooldown(N.Skill1.CooldownSec));
    public override (float Remaining, float Max) ESkillCooldown => (_sunCooldown, ScaleCooldown(N.Skill2.CooldownSec));

    /// <summary>Her standing sun, if any.</summary>
    public CleoSun Sun => _sun != null && IsInstanceValid(_sun) && _sun.Stage != CleoSun.Phase.Over ? _sun : null;
    /// <summary>Her open blackhole, if any (one at a time: a full ring waits for it to close).</summary>
    public CleoBlackhole Blackhole => _blackhole != null && IsInstanceValid(_blackhole) && _blackhole.Standing ? _blackhole : null;
    /// <summary>Stars and sun on the field — the cap of five counts both.</summary>
    public int StarsOut { get { PruneStars(); return _stars.Count + (Sun != null ? 1 : 0); } }
    public bool UltReady => UltCharge >= MaxUltCharge && Blackhole == null;
    /// <summary>A basic attack now would throw a star: a Glow ready, under the cap, none in flight.</summary>
    public bool CanThrow => Ammo != null && Ammo.CanUse && StarsOut < MaxStars && !IsInstanceValid(_flightStar);
    /// <summary>The star in flight, if one is: a brain lets go of Attack once it has flown far enough.</summary>
    public CleoStar StarInFlight => IsInstanceValid(_flightStar) ? _flightStar : null;
    /// <summary>Her stars on the field, her sun not counted (a brain reads which rest, and where).</summary>
    public IReadOnlyList<CleoStar> Stars { get { PruneStars(); return _stars; } }

    /// <summary>The Duat she is riding, if she is in one (her BA there is a laser).</summary>
    public RealmInstance Duat => Realm.Of(this) is { } realm && realm.Def.Id == RealmTable.DuatId ? realm : null;

    protected override void InitCharacter()
    {
        // Her body and magazine are her file's, played by the base before this.
        // Stars are player-owned projectiles, so they survive a Tab switch. A fresh
        // Cleo body adopts them when she returns and can command them again.
        // Their damage is credited to her again: the body that threw them is gone (v0.15 review).
        // Only her side's (v0.21.4): a BOSS Cleopastar's stars, sun and blackhole are never the player's.
        foreach (Node node in GetTree().GetNodesInGroup(CleoStar.Group))
            if (node is CleoStar star && !star.IsQueuedForDeletion() && star.Side == Side)
            {
                RegisterStar(star);
                star.Thrower = this;
            }
        foreach (Node node in GetParent()?.GetChildren() ?? new Godot.Collections.Array<Node>())
        {
            if (node is CleoSun sun && sun.Stage != CleoSun.Phase.Over && sun.Side == Side) { _sun = sun; sun.Adopt(this); }
            if (node is CleoBlackhole hole && hole.Standing && hole.Side == Side) { _blackhole = hole; hole.Adopt(this); }
        }
    }

    /// <summary>Glows in the magazine now (checks and a HUD read it).</summary>
    public int Glows => Ammo?.Current ?? 0;

    // Background-CD persistence (NODES §3.3): a Tab out and back keeps Nut's Decree's and the
    // Eye of Ra's cooldowns, ticking on the bench as every protagonist's do (v0.15 review: hers
    // were the only ones that came back at 0).
    public override void SaveCooldownsToState(ProtagonistState p)
    {
        if (p == null) return;
        p.ShiftCdRemaining = _shiftCooldown;
        p.ESkillCdRemaining = _sunCooldown;
    }

    public override void LoadCooldownsFromState(ProtagonistState p)
    {
        if (p == null) return;
        _shiftCooldown = Mathf.Max(0f, p.ShiftCdRemaining);
        _sunCooldown = Mathf.Max(0f, p.ESkillCdRemaining);
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        float dt = (float)delta;
        if (_shiftCooldown > 0f) _shiftCooldown = Mathf.Max(0f, _shiftCooldown - dt);
        if (_sunCooldown > 0f) _sunCooldown = Mathf.Max(0f, _sunCooldown - dt);

        // The base dispatches BA on press. Release is intentionally handled here so a
        // click before 8 m becomes the documented buffered release, rather than a
        // special short shot.
        if (Controls.JustReleased(ControlAction.Attack) && IsInstanceValid(_flightStar))
            _flightStar.ReleaseFlight();
    }

    // ── Where she commands from: herself, or — riding her Duat — her way-out point ──────

    /// <summary>Her place on the battlefield: where she stands, or, inside her Duat, where she
    /// would come out. Shift and E aim from here, so she commands her stars from inside.</summary>
    private Vector2 CommandOrigin => Duat?.ToMain(GlobalPosition) ?? GlobalPosition;
    private Vector2 CommandAim => Duat?.ToMain(Controls.AimPoint(this)) ?? Controls.AimPoint(this);

    private Vector2 AimDirection(Vector2 from, Vector2 aim)
    {
        Vector2 direction = aim - from;
        return direction.LengthSquared() < 0.0001f ? new Vector2(Facing, 0f) : direction.Normalized();
    }

    // ── BA: Star Shot (inside her Duat: a laser) ─────────────────────────────────────

    protected override void HandleBA()
    {
        RealmInstance duat = Duat;
        if (duat != null)
        {
            FireLaserFrom(duat);
            return;
        }
        PruneStars();
        if (CleoStarScene == null || StarsOut >= MaxStars || IsInstanceValid(_flightStar)) return;
        if (!TryConsumeAmmo()) return;

        Vector2 origin = FirePoint != null ? FirePoint.GlobalPosition : GlobalPosition;
        Vector2 direction = AimDirection(origin, Controls.AimPoint(this));

        var star = CleoStarScene.Instantiate<CleoStar>();
        star.Numbers = N.Shots.Star;
        GetParent().AddChild(star);
        star.GlobalPosition = origin;
        star.Init(direction, Units.Px(N.Ba.SpeedMps), Units.Px(N.Ba.MinDistanceM), Units.Px(N.Ba.MaxDistanceM), DamageDealtMultiplier, Ammo);
        star.Thrower = this;
        RegisterStar(star);
        _flightStar = star;
        // NOTE(animation): the flick clip (Cleopastar.gdd prompt 1, "BA") starts here.
        CueBus.Emit(this, "ba.shot", size: star.VisualRadius, direction: direction, at: origin);

        // A shot restarts the one universal reload timer immediately. Its separate
        // attack interval begins only when this star's flight phase actually ends.
        RequestAmmoReload();
    }

    /// <summary>Inside the Duat a shot is a laser on the battlefield. It costs its Glow, and its
    /// attack interval starts at once: it has no flight. The five-star cap does not apply. A laser
    /// that would not cross the battlefield (her way out lies past it and she aims away) is
    /// refused before the Glow is spent (v0.15 review).</summary>
    private void FireLaserFrom(RealmInstance duat)
    {
        CleoBlackhole hole = CleoBlackhole.For(duat);
        if (hole == null || IsInstanceValid(_flightStar)) return;
        Vector2 aim = AimDirection(GlobalPosition, Controls.AimPoint(this));
        if (!hole.LaserReaches(this, aim)) return;
        if (!TryConsumeAmmo()) return;
        if (!hole.FireLaser(this, aim)) return;
        // In the void, the flick she makes: her star leaves her hand and is gone through the windows.
        CueBus.Emit(this, "ult.flick", direction: aim, at: FirePoint?.GlobalPosition ?? GlobalPosition);
        StartAmmoAttackInterval();
        RequestAmmoReload();
    }

    // ── Shift: Nut's Decree ──────────────────────────────────────────────────────────

    protected override void HandleSkill1()
    {
        if (_shiftCooldown > 0f) return;
        PruneStars();

        _shiftCooldown = ScaleCooldown(N.Skill1.CooldownSec);
        Vector2 capturedAim = CommandAim;
        var volley = new CleoGlideVolley(N.Shots.Star.Glide.RepeatHitMult);

        int sent = 0;
        foreach (CleoStar star in _stars)
        {
            if (!IsInstanceValid(star) || !star.IsStationary) continue;
            star.BeginGlide(capturedAim, volley);
            sent++;
        }
        // Round 2 (the owner): her main cycle — make one star stronger, and shoot it. A shining
        // sun goes with the stars, toward the same point (CleoSun.Shoot).
        CleoSun sun = Sun;
        if (sun != null && sun.Shoot(capturedAim)) sent++;
        // NOTE(animation): the cane raised (Cleopastar.gdd prompt 1, "Shift") starts here.
        CueBus.Emit(this, "s1.cast", variant: sent, magnitude: sent, direction: AimDirection(CommandOrigin, capturedAim));
    }

    // ── E: the Eye of Ra ─────────────────────────────────────────────────────────────

    /// <summary>
    /// With a sun shining: it flares now (free). Otherwise, off cooldown: the star nearest her aim
    /// line (the smallest angle from her aim, ties to the nearer) becomes a sun where it is. Its
    /// cooldown starts when the sun is made. With no star out, nothing happens and nothing is spent.
    /// </summary>
    protected override void HandleSkill2()
    {
        CleoSun standing = Sun;
        if (standing != null)
        {
            if (standing.Shining && standing.Recast())
                CueBus.Emit(this, "s2.recast", variant: standing.Level, direction: (standing.GlobalPosition - CommandOrigin).Normalized());
            return;
        }
        if (_sunCooldown > 0f) return;
        PruneStars();
        if (_stars.Count == 0 || GetParent() == null) return;

        Vector2 origin = CommandOrigin;
        Vector2 aim = AimDirection(origin, CommandAim);
        CleoStar best = null;
        float bestAngle = float.MaxValue;
        float bestDistance = float.MaxValue;
        foreach (CleoStar star in _stars)
        {
            if (!IsInstanceValid(star) || star.IsQueuedForDeletion() || star.Absorbed) continue;
            Vector2 toStar = star.GlobalPosition - origin;
            float distance = toStar.Length();
            float angle = distance > 0.001f ? Mathf.Abs(aim.AngleTo(toStar / distance)) : 0f;
            if (angle < bestAngle - 0.0001f || (Mathf.IsEqualApprox(angle, bestAngle) && distance < bestDistance))
            {
                best = star;
                bestAngle = angle;
                bestDistance = distance;
            }
        }
        if (best == null) return;

        Vector2 at = best.GlobalPosition;
        best.Absorb();            // the star is the sun's first: it goes without exploding
        var sun = new CleoSun { Name = "CleoSun" };
        GetParent().AddChild(sun);
        sun.Begin(this, at, DamageDealtMultiplier, N.Shots.Sun);
        _sun = sun;
        _sunCooldown = ScaleCooldown(N.Skill2.CooldownSec);
        // NOTE(animation): the palm raised (Cleopastar.gdd prompt 1, "E Skill") starts here.
        CueBus.Emit(this, "s2.cast", size: sun.CoreRadius, magnitude: N.Shots.Sun.LifeSec, direction: (at - origin).Normalized());
    }

    // ── Q: the Duat Gate ─────────────────────────────────────────────────────────────

    /// <summary>With a full ring and no blackhole of hers open: a blackhole is born just clear of
    /// her along her aim and drifts that way (<see cref="CleoBlackhole"/>). The whole ring is spent
    /// only if it opens — refused inside a sub-realm (no nesting), it costs nothing.</summary>
    protected override void HandleSkillUlt()
    {
        if (!UltReady || GetParent() == null) return;
        // No nesting (Realms.gdd §11): from inside any sub-realm — her own Duat, a Black Prison —
        // the gate will not open, and the ring is kept. Asked of her, not of the hole: the hole is
        // placed on the battlefield and would pass the realm's own test (v0.15 review).
        if (Realm.Of(this) != null)
        {
            CueBus.Emit(this, "ult.refused");
            return;
        }
        Vector2 aim = AimDirection(GlobalPosition, Controls.AimPoint(this));
        var hole = new CleoBlackhole { Name = "CleoBlackhole" };
        GetParent().AddChild(hole);
        if (!hole.Begin(this, aim, DamageDealtMultiplier, N.Ult))
        {
            hole.QueueFree();
            CueBus.Emit(this, "ult.refused");
            return;
        }
        DrainUltCharge(UltCharge);
        _blackhole = hole;
        // NOTE(animation): her cast — a slow sweep of the cane toward the direction — starts here.
        CueBus.Emit(this, "ult.cast", size: hole.Radius, magnitude: N.Ult.LifeSec, direction: aim);
    }

    /// <summary>She came out of her Duat through a white hole: five stars burst from it, Gliding,
    /// one to each point of a star (up first). They are one volley, free, and hers like any star
    /// (they count to her five while they fly).</summary>
    public void BurstFromWhiteHole(Vector2 at, int count)
    {
        if (BurstStars(at, count) > 0) CueBus.Emit(this, "ult.burst", variant: count, magnitude: count, at: at);
    }

    /// <summary>Five stars (or <paramref name="count"/>) Gliding out of <paramref name="at"/> to the
    /// points of a star, straight up first: one volley, free, hers like any star. Her way out of
    /// the Duat and her arrival by Tab both shoot them. Returns how many.</summary>
    private int BurstStars(Vector2 at, int count)
    {
        if (CleoStarScene == null || GetParent() == null) return 0;
        var volley = new CleoGlideVolley(N.Shots.Star.Glide.RepeatHitMult);
        for (int i = 0; i < count; i++)
        {
            float angle = -Mathf.Pi / 2f + i * Mathf.Tau / count;
            var star = CleoStarScene.Instantiate<CleoStar>();
            star.Numbers = N.Shots.Star;
            GetParent().AddChild(star);
            star.GlobalPosition = at;
            star.InitGliding(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)), volley, DamageDealtMultiplier);
            star.Thrower = this;
            RegisterStar(star);
        }
        return count;
    }

    // ── Landing: Heliacal Rising ─────────────────────────────────────────────────────

    /// <summary>Switched in by Tab, she rises as a star does at dawn (round 2, the owner: "just shot
    /// stars in 5 directions, and bounce back enemies within 2 m"): every foe within her file's
    /// <c>arrival.shoveRadiusM</c> is thrown back at <c>arrival.shoveMps</c> — the white hole's throw —
    /// times its poise (no hit, no stun, no damage), then <c>arrival.stars</c> stars leave her
    /// Gliding to the points of a star — her way out of the Duat, as an arrival. Deferred to the end of the frame, as
    /// Pomegraknight's landing is: the arena hydrates her from the run right after this hook, and
    /// the stars must carry that ATK (v0.15 review).</summary>
    protected override void OnSwitchedIn() => Callable.From(HeliacalRising).CallDeferred();

    private void HeliacalRising()
    {
        if (!IsInstanceValid(this) || !IsInsideTree() || Dead) return;
        float radius = Units.Px(N.Arrival.ShoveRadiusM);
        var near = new List<ICombatTarget>();
        foreach (ICombatTarget foe in Realm.HostileTo(this, Side)) near.Add(foe);
        int thrown = 0;
        foreach (ICombatTarget foe in near)
        {
            Vector2 to = foe.GlobalPosition - GlobalPosition;
            float distance = to.Length();
            if (distance - foe.HitRadius > radius || foe.Invincible) continue;
            // Not a hit, so TakeHit's poise is applied here (as PumpKing's landing does).
            float poise = foe is CharacterController body ? body.KnockbackTakenScale : 1f;
            foe.AddImpulse((distance > 0.01f ? to / distance : Vector2.Up) * Units.Px(N.Arrival.ShoveMps) * poise);
            thrown++;
        }
        int stars = BurstStars(GlobalPosition, N.Arrival.Stars);
        CueBus.Emit(this, "switch.land", variant: thrown, size: radius, magnitude: stars, direction: Vector2.Up);
    }

    protected override bool TryUseExhaustedJumpSupport()
    {
        foreach (CleoStar star in _stars)
            if (IsInstanceValid(star) && star.TryConsumeForExhaustedJump(this))
                return true;
        return false;
    }

    private void OnStarFlightEnded(CleoStar star)
    {
        if (_flightStar != star) return;
        _flightStar = null;
        StartAmmoAttackInterval();
    }

    private void OnStarRemoved(CleoStar star)
    {
        _stars.Remove(star);
        if (_flightStar == star) _flightStar = null;
    }

    private void PruneStars()
    {
        _stars.RemoveAll(star => !IsInstanceValid(star) || star.IsQueuedForDeletion());
        if (!IsInstanceValid(_flightStar)) _flightStar = null;
    }

    private void RegisterStar(CleoStar star)
    {
        if (star == null || _stars.Contains(star)) return;
        star.FlightEnded += OnStarFlightEnded;
        star.Removed += OnStarRemoved;
        _stars.Add(star);
        if (star.IsInFlight) _flightStar = star;
    }

    public override void _ExitTree()
    {
        // A star outlives her (a Tab switch frees her body): unhook what it would call back.
        foreach (CleoStar star in _stars)
        {
            if (!IsInstanceValid(star)) continue;
            star.FlightEnded -= OnStarFlightEnded;
            star.Removed -= OnStarRemoved;
        }
        base._ExitTree();
    }

    protected override void DrawDebug()
    {
        Vector2 aim = AimDirection(GlobalPosition, Controls.AimPoint(this));
        DrawLine(Vector2.Zero, aim * Units.Px(N.Ba.MaxDistanceM), new Color(0.25f, 0.95f, 0.95f, 0.28f), Units.ViewPx(2f));
        DrawCircle(aim * Units.Px(N.Ba.MinDistanceM), Units.ViewPx(4f), new Color(0.25f, 0.95f, 0.95f, 0.7f));
        // TODO(art): the Duat Gate's aim preview. While Q would open one: where it would be born
        // and the way it would drift. The player's only.
        if (UltReady && !Dead && Side == CombatSide.Player && Duat == null)
        {
            float r = Units.Px(N.Ult.RadiusM);
            Vector2 born = aim * (r + HitRadius + Units.Px(N.Ult.SpawnGapM));
            DrawArc(born, r, 0f, Mathf.Tau, 48, new Color(0.98f, 0.88f, 0.54f, 0.6f), Units.ViewPx(2f));
            DrawLine(born, born + aim * Units.Px(N.Ult.DriftMps * N.Ult.LifeSec),
                new Color(0.98f, 0.88f, 0.54f, 0.3f), Units.ViewPx(1.5f));
        }
    }
}
