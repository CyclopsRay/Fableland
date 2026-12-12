using Godot;
using System.Collections.Generic;
using Fableland.Data;
using Fableland.Realms;

/// <summary>
/// Cleopastar's ultimate, the Duat Gate (Q, v0.15; Docs/Cleopastar.gdd v3): a blackhole that is a
/// passage through a sub-realm (`RealmTable.DuatId`, ratio 0.5; Docs/Realms.gdd).
///
/// She names a direction; it is born just clear of her and drifts that way at
/// its drift speed for its life (her file's <c>ult</c>), through ground and platforms alike,
/// stopping at the map's edge. Whoever touches it — any body of either side, her too — falls in
/// and rides <see cref="RealmDef.RideSeconds"/> (3 s), once. Inside is the Duat: a void with no
/// ground and no gravity, one soft volume over all of it, at half the battlefield's scale, so a
/// rider crosses the battlefield at twice their speed. Its view (<see cref="CleoDuatMirror"/>) is
/// the battlefield cut into windows on the black — no sky — so a rider sees where they will come
/// out. On the battlefield a faint starlight marks each rider's way out, brighter as the moment
/// nears. When a ride ends (or the hole closes), the rider comes out there and a white hole goes
/// off around them (<see cref="CleoWhiteHole"/>); when the rider is Cleopastar, five stars burst
/// from it, Gliding, one to each point of a star. Inside, her basic attack is a laser on the
/// battlefield (<see cref="CleoLaser"/>): from her way-out point, along her aim, across the whole
/// map.
///
/// From the battlefield it draws itself — the black, the lensed light around it, its accretion
/// — and the realm shows no window (`RealmDef.Window` off). Like the Black Prison it lives on
/// its own once opened: a Tab switch or her death leaves it standing for its time.
/// </summary>
public partial class CleoBlackhole : Node2D
{
    /// <summary>Its numbers (her file's <c>ult</c>: its life, the owner's 10 s; its radius — touching
    /// it is falling in; its drift, "slowly moves towards that direction", 15 m in its 10 s; how far
    /// clear of her it is born; the void; the white hole; the laser), handed in <see cref="Begin"/>.
    /// A hole opened without them reads Cleopastar's file.</summary>
    public CleoUlt Numbers => _n ??= Balance.Load<CleopastarNumbers>(CleopastarNumbers.Path).Ult;
    private CleoUlt _n;

    // ── Presentation ──
    public const float OpenSeconds = 0.3f;
    public const float CollapseSeconds = 0.45f;
    /// <summary>The lensed light reaches this many radii from the centre.</summary>
    public const float LensReach = 2.4f;
    /// <summary>Above the battlefield's art and effects (≤ 30), under any realm's window (40).</summary>
    public const int Z = Realm.WindowZ - 2;

    public const string CueOwner = CleoStar.CueOwner;

    /// <summary>Every open blackhole (her kit finds the one she is in).</summary>
    public static readonly List<CleoBlackhole> Active = new();

    public static CleoBlackhole For(RealmInstance realm)
    {
        if (realm == null) return null;
        foreach (CleoBlackhole hole in Active)
            if (hole._realm == realm) return hole;
        return null;
    }

    public enum Phase { Open, Collapsing }

    public Phase Stage { get; private set; } = Phase.Open;
    public bool Standing => Stage == Phase.Open && Duat != null;
    /// <summary>The sub-realm it opened (null once it has closed).</summary>
    public RealmInstance Duat => _realm != null && _realm.IsOpen ? _realm : null;
    public float Age => _age;
    public float Radius => _radius;
    public Vector2 Direction => _direction;
    public int Swallowed { get; private set; }
    public int WhiteHoles { get; private set; }
    public int LasersFired { get; private set; }
    public string Source => _source;

    // ── State (pixo-rewind: Docs/_handoff/cleo.md) ──
    private Cleopastar _caster;
    private CombatSide _side = CombatSide.Player;
    /// <summary>Its caster's side (a body of another side never adopts it on a Tab).</summary>
    public CombatSide Side => _side;
    private float _damageMultiplier = 1f;
    private Vector2 _direction = Vector2.Right;
    private float _radius;
    private float _age;
    private float _collapse;
    private RealmInstance _realm;
    private Rect2 _main;
    private string _source = "";
    private bool _begun;
    private bool _tearingDown;

    // ── The inside: its void, its walls, its windows ──
    private SoftVolume _void;
    private readonly HashSet<CharacterBody2D> _inVoid = new();
    private readonly List<Node> _insideNodes = new();

    // ── Presentation ──
    private ColorRect _lens;
    private ShaderMaterial _lensMaterial;
    private float _swallowPulse;
    private static Shader _lensShader;

    /// <summary>Open it, born clear of <paramref name="caster"/> along <paramref name="direction"/>.
    /// Call right after AddChild. False when the realm would not open — she is inside a sub-realm
    /// (no nesting: tested on her, since the hole is placed on the battlefield and would pass the
    /// realm's own test; v0.15 review), or the scene has no realm spaces: the caller frees it and
    /// spends nothing.</summary>
    public bool Begin(Cleopastar caster, Vector2 direction, float damageMultiplier, CleoUlt numbers = null)
    {
        if (numbers != null) _n = numbers;
        if (caster != null && Realm.Of(caster) != null) return false;
        _caster = caster;
        _side = caster?.Side ?? CombatSide.Player;
        _damageMultiplier = damageMultiplier;
        _direction = direction.LengthSquared() > 1e-6f ? direction.Normalized() : Vector2.Right;
        _radius = Units.Px(Numbers.RadiusM);
        float gap = _radius + (caster?.HitRadius ?? 0f) + Units.Px(Numbers.SpawnGapM);
        Vector2 from = caster != null ? caster.GlobalPosition : GlobalPosition;

        if (GetTree().GetFirstNodeInGroup(Realm.SpacesGroup) is IRealmSpaces spaces) _main = spaces.MainBounds;
        GlobalPosition = ClampToMain(from + _direction * gap);
        ZIndex = Z;
        ZAsRelative = false;
        _source = "cleopastar.duat#" + GetInstanceId();

        _realm = Realm.Open(this, RealmTable.DuatId, GlobalPosition, _radius, _side, _source);
        if (_realm == null) return false;
        _begun = true;
        _realm.Entered += OnEntered;
        _realm.Exited += OnExited;
        Active.Add(this);
        BuildInside();
        BuildLens();
        // The realm takes in whoever stood there as it opened, before anyone could listen.
        foreach (Node2D member in new List<Node2D>(_realm.Members)) OnEntered(member);
        CueBus.StartAt(CueOwner, "ult.blackhole", this, GlobalPosition, _side, size: _radius, magnitude: Numbers.LifeSec,
            direction: _direction, ownerClass: CueOwners.Fighter);
        return true;
    }

    /// <summary>Whether a laser from <paramref name="cleo"/>'s way-out point along
    /// <paramref name="aim"/> would cross the battlefield at all. Swum past the map's projection and
    /// aiming away, it would not: her shot is then refused, and costs nothing (v0.15 review).</summary>
    public bool LaserReaches(Cleopastar cleo, Vector2 aim)
    {
        RealmInstance duat = Duat;
        if (duat == null || cleo == null || !duat.Holds(cleo)) return false;
        if (!_main.HasArea()) return true;
        Vector2 direction = aim.LengthSquared() > 1e-6f ? aim.Normalized() : Vector2.Right;
        // Both ways (round 2): refused only when the whole line misses the battlefield.
        Vector2 origin = duat.ToMain(cleo.GlobalPosition);
        return CleoLaser.RayLengthIn(origin, direction, _main) + CleoLaser.RayLengthIn(origin, -direction, _main) > Units.Px(0.5f);
    }

    /// <summary>A body switched in for her by Tab adopts her open hole: the white holes' damage is
    /// credited to it (the body that opened it is gone).</summary>
    public void Adopt(Cleopastar cleo)
    {
        if (cleo != null && IsInstanceValid(cleo)) _caster = cleo;
    }

    /// <summary>Cleopastar's basic attack from inside: a laser on the battlefield, from where she
    /// would come out, along her aim (angles survive the projection), across the whole map.</summary>
    public bool FireLaser(Cleopastar cleo, Vector2 aim)
    {
        RealmInstance duat = Duat;
        if (duat == null || cleo == null || !duat.Holds(cleo) || GetParent() == null) return false;
        if (!LaserReaches(cleo, aim)) return false;
        Vector2 origin = duat.ToMain(cleo.GlobalPosition);
        var laser = new CleoLaser { Name = "CleoLaser" };
        GetParent().AddChild(laser);
        laser.Begin(cleo, _side, origin, aim, _main, cleo.DamageDealtScale, Numbers.Laser);
        LasersFired++;
        return true;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!_begun) return;
        float dt = (float)delta;
        _age += dt;
        _swallowPulse = Mathf.Max(0f, _swallowPulse - dt);

        if (Stage == Phase.Open)
        {
            // Through ground and platforms: it touches nothing. The map's edge stops it.
            GlobalPosition = ClampToMain(GlobalPosition + _direction * Units.Px(Numbers.DriftMps) * dt);
            if (_realm != null && _realm.IsOpen) _realm.MainAnchor = GlobalPosition;
            if (_age >= Numbers.LifeSec || Duat == null) Collapse();
        }
        else
        {
            _collapse -= dt;
            if (_collapse <= 0f) QueueFree();
        }
        UpdateLens();
        QueueRedraw();
    }

    private Vector2 ClampToMain(Vector2 at)
    {
        if (!_main.HasArea()) return at;
        return new Vector2(Mathf.Clamp(at.X, _main.Position.X, _main.End.X), Mathf.Clamp(at.Y, _main.Position.Y, _main.End.Y));
    }

    // ── Riders ───────────────────────────────────────────────────────────────────

    private void OnEntered(Node2D body)
    {
        Swallowed++;
        _swallowPulse = 0.35f;
        float size = body is ICombatTarget target ? target.HitRadius : Units.Px(1f);
        CueBus.EmitAt(CueOwner, "ult.swallow", GlobalPosition, this, _side, variant: IsHers(body) ? 1 : 0, size: size,
            magnitude: _realm?.Def.RideSeconds ?? 0f, ownerClass: CueOwners.Fighter);
    }

    /// <summary>A rider is out — its ride ended, or the hole closed: a white hole where it landed,
    /// and Cleopastar's five stars if it is she.</summary>
    private void OnExited(Node2D body, RealmExit reason, Vector2 spot)
    {
        if (_tearingDown || !IsInsideTree() || GetParent() == null) return;
        WhiteHoles++;
        CharacterController credit = _caster != null && IsInstanceValid(_caster) ? _caster : null;
        var hole = new CleoWhiteHole { Name = "CleoWhiteHole" };
        GetParent().AddChild(hole);
        CleoWhiteHoleNumbers white = Numbers.WhiteHole;
        hole.Begin(_side, credit, spot, white.Damage * _damageMultiplier, Units.Px(white.RadiusM),
            Units.Px(white.KnockbackMps), IsHers(body), white.BurstStars);
        if (IsHers(body) && body is Cleopastar cleo && IsInstanceValid(cleo) && !cleo.IsDefeated) cleo.BurstFromWhiteHole(spot, white.BurstStars);
    }

    /// <summary>The rider is a Cleopastar of the hole's side: her way out bursts her stars. Another side's
    /// Cleopastar (the player's, in a BOSS Cleopastar's hole: v0.21.4) is a rider like any other.</summary>
    private bool IsHers(Node2D body) => body is Cleopastar cleo && cleo.Side == _side;

    // ── The inside ───────────────────────────────────────────────────────────────

    /// <summary>The Duat's laws, laid in its space while it is open: one soft volume over all of it
    /// with no gravity (everyone swims — fighters steer up and down as left and right; a foe
    /// drifts), and walls just past its art, so nobody leaves the space in a ride.</summary>
    private void BuildInside()
    {
        RealmSpace space = _realm.Space;
        Node parent = space.Root != null && IsInstanceValid(space.Root) ? space.Root : GetParent();
        Rect2 bounds = space.Bounds;
        Rect2 view = space.View.HasArea() ? space.View : bounds;

        _void = new SoftVolume
        {
            Name = "DuatVoid",
            CollisionLayer = 0,
            CollisionMask = 0,
            // How a rider swims and how fast a stroke or a blow settles: her file's ult.void. No
            // gravity and no sinking: the void's rule.
            StagnationIndex = Numbers.Void.StagnationIndex,
            Drag = Numbers.Void.Drag,
            GravityIndex = 0f,
            GravityScale = 0f,
            SinkSpeed = 0f,
            Swimmable = true,
            MediumKind = "kit",
        };
        _void.SetCollisionMaskValue(Units.LayerPlayer, true);
        _void.SetCollisionMaskValue(Units.LayerFoes, true);
        _void.AddChild(new CollisionShape2D { Name = "Interior", Shape = new RectangleShape2D { Size = bounds.Size } });
        _void.BodyEntered += body => { if (body is CharacterBody2D b) _inVoid.Add(b); };
        _void.BodyExited += body => { if (body is CharacterBody2D b) _inVoid.Remove(b); };
        parent.AddChild(_void);
        _void.GlobalPosition = bounds.GetCenter();
        _insideNodes.Add(_void);

        float t = Units.Px(2f);
        foreach (Rect2 wall in new[]
                 {
                     new Rect2(view.Position.X - t, view.Position.Y - t, view.Size.X + 2f * t, t),
                     new Rect2(view.Position.X - t, view.End.Y, view.Size.X + 2f * t, t),
                     new Rect2(view.Position.X - t, view.Position.Y, t, view.Size.Y),
                     new Rect2(view.End.X, view.Position.Y, t, view.Size.Y),
                 })
        {
            var body = new StaticBody2D { Name = "DuatWall", CollisionLayer = 0, CollisionMask = 0 };
            body.SetCollisionLayerValue(Units.LayerGround, true);
            body.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = wall.Size } });
            parent.AddChild(body);
            body.GlobalPosition = wall.GetCenter();
            _insideNodes.Add(body);
        }

        var mirror = new CleoDuatMirror { Name = "DuatMirror" };
        parent.AddChild(mirror);
        mirror.Init(_realm);
        _insideNodes.Add(mirror);
    }

    private void TearDownInside()
    {
        foreach (CharacterBody2D body in _inVoid)
        {
            if (!IsInstanceValid(body)) continue;
            if (body is CharacterController fighter) fighter.ExitSoftVolume(_void);
            else if (body is BaseFoe foe) foe.ExitSoftVolume(_void);
        }
        _inVoid.Clear();
        foreach (Node node in _insideNodes)
            if (IsInstanceValid(node)) node.QueueFree();
        _insideNodes.Clear();
        _void = null;
    }

    // ── Its end ──────────────────────────────────────────────────────────────────

    private void Collapse()
    {
        if (Stage != Phase.Open) return;
        Stage = Phase.Collapsing;
        _collapse = CollapseSeconds;
        CueBus.StopAt(CueOwner, "ult.blackhole", this, ownerClass: CueOwners.Fighter);
        CueBus.EmitAt(CueOwner, "ult.close", GlobalPosition, this, _side, size: _radius, ownerClass: CueOwners.Fighter);
        // Everyone still inside comes out where they are headed — each with a white hole. Whatever
        // happens there, the hole lets go of its realm and its inside (v0.15 review: a throw in the
        // close once left an invisible realm swallowing bodies at the hole's last spot).
        try
        {
            if (_realm != null && _realm.IsOpen) _realm.Close();
        }
        finally
        {
            Unhook();
            TearDownInside();
            Active.Remove(this);
        }
    }

    private void Unhook()
    {
        if (_realm == null) return;
        _realm.Entered -= OnEntered;
        _realm.Exited -= OnExited;
    }

    public override void _ExitTree()
    {
        Active.Remove(this);
        if (!_begun) return;
        bool wasOpen = Stage == Phase.Open;
        // Freed (the arena is going, or its collapse is over): no white holes into a world that is
        // leaving — and never a realm left open behind it, whatever stage it was in.
        _tearingDown = true;
        if (_realm != null && _realm.IsOpen && _realm.IsInsideTree()) _realm.Close();
        Unhook();
        TearDownInside();
        if (wasOpen) CueBus.StopAt(CueOwner, "ult.blackhole", this, ownerClass: CueOwners.Fighter);
        Stage = Phase.Collapsing;
    }

    // ── Presentation: the lensed hole, and the riders' starlight ─────────────────────
    private static readonly Color Gold = new("#fbe08a");
    private static readonly Color Teal = new("#35b3a8");
    private static readonly Color Starlight = new("#fff6d8");

    /// <summary>How open it looks, 0–1: it grows in, and shrinks to nothing as it collapses.</summary>
    private float Openness => Stage == Phase.Open
        ? Mathf.Clamp(_age / OpenSeconds, 0f, 1f)
        : Mathf.Clamp(_collapse / CollapseSeconds, 0f, 1f);

    private void BuildLens()
    {
        _lensShader ??= new Shader { Code = LensCode };
        _lensMaterial = new ShaderMaterial { Shader = _lensShader };
        float half = _radius * LensReach;
        _lens = new ColorRect
        {
            Name = "Lens",
            Material = _lensMaterial,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Position = new Vector2(-half, -half),
            Size = new Vector2(2f * half, 2f * half),
        };
        AddChild(_lens);
        UpdateLens();
    }

    private void UpdateLens()
    {
        if (_lensMaterial == null) return;
        float open = Openness;
        float horizon = 0.5f / LensReach * open;     // the black, in the lens's own UV
        _lensMaterial.SetShaderParameter("horizon", horizon);
        _lensMaterial.SetShaderParameter("einstein", horizon * 1.32f);
        _lensMaterial.SetShaderParameter("spin", _age);
        _lensMaterial.SetShaderParameter("glow", 0.6f + 0.4f * open + 0.8f * _swallowPulse);
    }

    public override void _Draw()
    {
        if (!_begun || _realm == null || !_realm.IsOpen) return;
        // Each rider's way out, very faint, brightening as their 3 s run out.
        float ride = Mathf.Max(0.01f, _realm.Def.RideSeconds);
        foreach (Node2D member in _realm.Members)
        {
            if (!IsInstanceValid(member)) continue;
            Vector2 at = _realm.ToMain(member.GlobalPosition) - GlobalPosition;
            float due = 1f - Mathf.Clamp(_realm.RideLeft(member) / ride, 0f, 1f);
            float twinkle = 0.8f + 0.2f * Mathf.Sin(_age * 9f + member.GetInstanceId() % 7);
            float alpha = (0.18f + 0.42f * due) * twinkle;
            float r = Units.Px(0.35f + 0.25f * due);
            DrawCircle(at, r * 1.6f, new Color(Gold, alpha * 0.25f));
            DrawCircle(at, r * 0.45f, new Color(Starlight, alpha));
            Vector2 a = new(r * 1.5f, 0f), b = new(0f, r * 1.5f);
            DrawLine(at - a, at + a, new Color(Starlight, alpha * 0.8f), Units.ViewPx(1.2f));
            DrawLine(at - b, at + b, new Color(Starlight, alpha * 0.8f), Units.ViewPx(1.2f));
            DrawArc(at, r * 1.1f, 0f, Mathf.Tau, 20, new Color(Teal, alpha * 0.5f), Units.ViewPx(1f));
        }
    }

    // The lens (screen-space): the battlefield behind the hole is bent around it — a source at
    // radius b is seen at r, b = r − θE²/r (a point lens), the bend fading to nothing at the
    // lens's edge so it joins the unbent world; inside the horizon, black; a thin photon ring;
    // an accretion swirl in her gold and teal.
    private const string LensCode = @"shader_type canvas_item;
uniform sampler2D screen_tex : hint_screen_texture, filter_linear_mipmap;
uniform float horizon = 0.2;
uniform float einstein = 0.26;
uniform float spin = 0.0;
uniform float glow = 1.0;
uniform vec4 gold : source_color = vec4(0.984, 0.878, 0.541, 1.0);
uniform vec4 teal : source_color = vec4(0.208, 0.702, 0.659, 1.0);

void fragment() {
    vec2 p = UV - vec2(0.5);
    float r = length(p);
    if (r > 0.5) discard;
    vec2 dir = r > 0.0001 ? p / r : vec2(0.0);
    vec2 screen_per_uv = vec2(dFdx(SCREEN_UV).x / max(abs(dFdx(UV).x), 1e-6), dFdy(SCREEN_UV).y / max(abs(dFdy(UV).y), 1e-6));
    float fade = 1.0 - smoothstep(0.32, 0.5, r);
    float b = r - einstein * einstein / max(r, 0.002) * fade;
    vec2 sample_uv = SCREEN_UV + dir * (b - r) * screen_per_uv;
    vec3 world = textureLod(screen_tex, sample_uv, 0.0).rgb;
    // Light near the horizon is redder and dimmer, as if climbing out of a well.
    float well = smoothstep(horizon * 2.4, horizon, r);
    world *= mix(1.0, 0.55, well);
    float ang = atan(p.y, p.x);
    float swirl = 0.5 + 0.5 * sin(ang * 3.0 + log(max(r, 0.001)) * 10.0 - spin * 3.0);
    float disc = smoothstep(horizon * 2.3, horizon * 1.15, r) * smoothstep(horizon * 0.98, horizon * 1.12, r);
    vec3 accretion = mix(teal.rgb, gold.rgb, swirl) * disc * swirl * 0.9 * glow;
    float ring = exp(-pow((r - horizon * 1.06) / max(horizon * 0.05, 0.0005), 2.0)) * glow;
    vec3 rgb = world + accretion + vec3(1.0, 0.97, 0.88) * ring;
    if (r < horizon) rgb = vec3(0.0);
    COLOR = vec4(rgb, 1.0);
}
";
}

/// <summary>
/// Where a rider comes out of the Duat (Docs/Cleopastar.gdd v3, Q): a white hole — the
/// blackhole turned inside out, light pouring from a point. It hits everything hostile to
/// her side within its radius (her file's <c>ult.whiteHole</c>), the rider too when the rider is
/// a foe, and throws them out from its heart; then it fades.
/// </summary>
public partial class CleoWhiteHole : Node2D
{
    public const float LifeSeconds = 0.7f;
    public const string CueOwner = CleoStar.CueOwner;

    private float _age;
    private float _radius;
    private bool _cleo;
    private int _stars;
    public int Hit { get; private set; }

    public void Begin(CombatSide side, CharacterController credit, Vector2 at, float damage, float radius,
        float knockback, bool cleo, int stars)
    {
        GlobalPosition = at;
        ZIndex = CleoBlackhole.Z;
        ZAsRelative = false;
        _radius = radius;
        _cleo = cleo;
        _stars = stars;
        var victims = new List<ICombatTarget>();
        foreach (ICombatTarget foe in CombatTargets.HostileTo(GetTree(), side)) victims.Add(foe);
        foreach (ICombatTarget foe in victims)
        {
            Vector2 to = foe.GlobalPosition - at;
            float distance = to.Length();
            if (distance - foe.HitRadius > radius) continue;
            Vector2 push = (distance > Units.Px(0.1f) ? to / distance : Vector2.Up) * knockback;
            HitInfo hit = new HitInfo(damage, push).FromRanged(CueOwner, "ult.whitehole", credit, cleo ? 1 : 0);
            float dealt = foe.TakeHit(hit, at);
            if (dealt > 0f) Hit++;
            if (dealt > 0f && credit != null && IsInstanceValid(credit)) credit.ReportDamageDealt(dealt);
        }
        CueBus.EmitAt(CueOwner, "ult.whitehole", at, this, side, variant: cleo ? 1 : 0, size: radius, magnitude: damage,
            ownerClass: CueOwners.Fighter);
    }

    public override void _Process(double delta)
    {
        _age += (float)delta;
        if (_age >= LifeSeconds) { QueueFree(); return; }
        QueueRedraw();
    }

    private static readonly Color WhiteHot = new("#fffdf4");
    private static readonly Color Gold = new("#fbe08a");
    private static readonly Color Teal = new("#35b3a8");

    public override void _Draw()
    {
        float t = Mathf.Clamp(_age / LifeSeconds, 0f, 1f);
        float burst = 1f - Mathf.Pow(1f - Mathf.Clamp(t * 3f, 0f, 1f), 3f);   // out fast
        float fade = 1f - Mathf.Clamp((t - 0.3f) / 0.7f, 0f, 1f);
        float r = _radius;
        // The light it pours: a soft glow to the blast's edge.
        DrawCircle(Vector2.Zero, r * burst, new Color(Gold, 0.18f * fade));
        // The ring sweeping out to exactly the blast's reach.
        DrawArc(Vector2.Zero, r * burst, 0f, Mathf.Tau, 64, new Color(WhiteHot, 0.9f * fade), Units.ViewPx(4f));
        DrawArc(Vector2.Zero, r * burst * 0.82f, 0f, Mathf.Tau, 64, new Color(Teal, 0.5f * fade), Units.ViewPx(2f));
        // Rays: sixteen, alternate long; a burst of five more for her (her stars leave on them).
        int rays = 16;
        for (int i = 0; i < rays; i++)
        {
            float a = i * Mathf.Tau / rays + t * 0.6f;
            float length = r * (i % 2 == 0 ? 1.05f : 0.7f) * burst;
            Vector2 dir = new(Mathf.Cos(a), Mathf.Sin(a));
            DrawLine(dir * r * 0.15f, dir * length, new Color(WhiteHot, 0.7f * fade), Units.ViewPx(i % 2 == 0 ? 2.5f : 1.5f));
        }
        // The white heart: bright at once, then shrinking — small and see-through, so the rider
        // is seen stepping out of it.
        float heart = r * 0.24f * (1f - 0.7f * t) * (0.6f + 0.4f * burst);
        DrawCircle(Vector2.Zero, heart * 1.7f, new Color(WhiteHot, 0.22f * fade));
        DrawCircle(Vector2.Zero, heart, new Color(WhiteHot, 0.6f * fade));
        if (_cleo)
            for (int i = 0; i < _stars; i++)
            {
                float a = -Mathf.Pi / 2f + i * Mathf.Tau / _stars;
                Vector2 dir = new(Mathf.Cos(a), Mathf.Sin(a));
                DrawLine(Vector2.Zero, dir * r * 1.25f * burst, new Color(Gold, 0.85f * fade), Units.ViewPx(3f));
            }
    }
}
