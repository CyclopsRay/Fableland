using Godot;
using System;
using System.Collections.Generic;
using Fableland.Data;
using Fableland.MapCreation.Runtime;

/// <summary>
/// The tsunami (Gameplay.gdd §A.6.1, MapObjects.gdd §9): a wall of water that comes in from one side of the map
/// (<see cref="TsunamiCourse"/>), starting beyond that edge, and crosses all of it until it is freed beyond the far
/// one. It hits every body it touches once — a share of its max HP, a fixed time without control and a shove along
/// its run — and only bodies under the safe line can touch it: its top is the safe line.
///
/// Its picture and its hitbox are one contract: the painted wave (<see cref="TsunamiArt"/>) is drawn over the wave's
/// box above the floor, and the hitbox is the painting's silhouette closed along the base and on down to the course's
/// bottom (a swimmer in the sea is under it too). The water moves inside a fixed outline (<c>WaterFx</c>'s
/// <c>surge</c>), particles throw the spray, and the ground in front hides its foot, so it stands on the walking line
/// and rises out of the sea. Its numbers are <c>Hazards/Tsunami.json</c>'s (<see cref="TsunamiNumbers"/>).
///
/// One moving region with one anchor, the foot of its face (<see cref="FrontX"/>, on the floor): what a weather realm
/// would ride (Realms.gdd §14).
/// </summary>
public partial class TsunamiHazard : Area2D
{
    /// <summary>The cue its crossing raises, start to end (owner <c>hazard</c>): the water's roar.</summary>
    public const string RoarAction = "tsunami.wave";

    /// <summary>How finely the ground in front is sampled for the picture's foot (an engineering constant).</summary>
    private const float GroundStepM = 0.25f;

    public event Action Finished;

    public TsunamiCourse Course { get; private set; }

    /// <summary>False for a wave placed alone (a check's): it runs west from where it stands and is freed past x 0.</summary>
    public bool Configured { get; private set; }

    /// <summary>+1 runs east, −1 runs west.</summary>
    public float Direction => Course.Direction;
    public float Length { get; private set; }
    public float Speed { get; private set; }

    /// <summary>The foot of its face: the anchor, on the floor.</summary>
    public float FrontX => GlobalPosition.X;

    /// <summary>The end of its wash.</summary>
    public float BackX => FrontX - Direction * Length;

    /// <summary>The hitbox, in the wave's own frame (the anchor at 0).</summary>
    public IReadOnlyList<Vector2> HitPolygon => _hitPoints;

    /// <summary>The hitbox's box in the world: from the face to the end of the wash, the safe line to the bottom.</summary>
    public Rect2 HitBox => BoxOf(_hitPoints);

    /// <summary>The picture's box in the world (the quad it is drawn on).</summary>
    public Rect2 PictureBox => _picture != null ? BoxOf(_picture.Polygon) : new Rect2();

    /// <summary>Its picture (null when the art does not load: it then draws its hitbox).</summary>
    public Polygon2D Picture => _picture;

    public int HitCount => _hit.Count;
    public bool HasHit(Node body) => body != null && _hit.Contains(body.GetInstanceId());

    /// <summary>How many columns of ground in front were sampled for its foot (0 until its first tick, or alone).</summary>
    public int GroundSamples { get; private set; }

    /// <summary>The ground's top under <paramref name="x"/> as the picture's foot sees it (world px), or null.</summary>
    public float? GroundTopAt(float x)
    {
        if (_ground == null || GroundSamples == 0) return null;
        int i = Mathf.Clamp(Mathf.RoundToInt((x - Course.LeftX) / Units.Px(GroundStepM)), 0, GroundSamples - 1);
        return _ground.GetPixel(i, 0).R;
    }

    private readonly HashSet<ulong> _hit = new();
    private Vector2[] _hitPoints = Array.Empty<Vector2>();
    private CollisionPolygon2D _shape;
    private Polygon2D _picture;
    private ShaderMaterial _water;
    private Image _ground;
    private float _age, _endBack;
    private bool _built, _groundAsked, _roaring, _finished;

    private static TsunamiNumbers N => TsunamiNumbers.Load();

    /// <summary>Sets its course: it starts beyond <see cref="TsunamiCourse.EntryX"/> and is freed beyond the far edge.
    /// Call before or after <c>AddChild</c>; it moves from the next physics tick.</summary>
    public void Configure(TsunamiCourse course)
    {
        if (!course.IsValid)
        {
            GD.PushError($"TsunamiHazard: an impossible course {course}; it keeps its own.");
            return;
        }
        Course = course;
        Configured = true;
        Length = Units.Px(N.Wave.LengthM);
        Speed = Units.Px(N.Wave.SpeedMps);
        float front = course.EntryX - course.Direction * Units.Px(N.Wave.StartBeyondM);
        _endBack = course.ExitX + course.Direction * Units.Px(N.Wave.FreeBeyondM);
        if (IsInsideTree()) GlobalPosition = new Vector2(front, course.FloorY);
        else Position = new Vector2(front, course.FloorY);
        if (_built) Build();
    }

    public override void _Ready()
    {
        CollisionLayer = 0;
        CollisionMask = 0;
        SetCollisionLayerValue(Units.LayerHazard, true);
        SetCollisionMaskValue(Units.LayerPlayer, true);
        SetCollisionMaskValue(Units.LayerFoes, true);
        if (!Configured)
        {
            // Placed alone: it runs west from where it stands, its picture on its own line, freed once past x 0.
            Length = Units.Px(N.Wave.LengthM);
            Speed = Units.Px(N.Wave.SpeedMps);
            Course = new TsunamiCourse(-1f, 0f, Mathf.Max(GlobalPosition.X, 1f), GlobalPosition.Y,
                GlobalPosition.Y - Units.Px(N.Event.SafeAboveM), GlobalPosition.Y);
            _endBack = -Units.Px(N.Wave.FreeBeyondM);
        }
        Build();
        BodyEntered += OnBodyEntered;
    }

    public override void _ExitTree()
    {
        if (_roaring) CueBus.StopAt(CueOwners.Hazard, RoarAction, this);
        _roaring = false;
    }

    /// <summary>The hitbox and the picture, from the course and the art.</summary>
    private void Build()
    {
        _built = true;
        TsunamiArt art = TsunamiArt.Load();
        if (art.Problem != null) GD.PushWarning($"TsunamiHazard: {art.Problem}");
        float h = Course.Height, d = Course.Depth, l = Length, back = -Direction;   // the wash lies behind the face

        var points = new List<Vector2>();
        void Add(Vector2 p) { if (points.Count == 0 || points[^1].DistanceTo(p) > 0.5f) points.Add(p); }
        foreach (Vector2 t in art.Top) Add(new Vector2(back * t.X * l, (t.Y - 1f) * h));
        Add(new Vector2(back * l, d));
        Add(new Vector2(0f, d));
        if (points.Count > 2 && points[^1].DistanceTo(points[0]) <= 0.5f) points.RemoveAt(points.Count - 1);
        _hitPoints = points.ToArray();

        _shape?.QueueFree();
        _shape = new CollisionPolygon2D { Name = "Water", Polygon = _hitPoints };
        AddChild(_shape);

        _picture?.QueueFree();
        _picture = null;
        if (art.Picture != null)
        {
            Vector2 size = art.Picture.GetSize();
            float under = h > 0f ? (h + d) / h : 1f;   // the quad's v runs past 1 under the floor
            _water = WaterFx.SurgeMaterial();
            _picture = new Polygon2D
            {
                Name = "Wave",
                Texture = art.Picture,
                TextureRepeat = TextureRepeatEnum.Disabled,
                Polygon = new[] { new Vector2(0f, -h), new Vector2(back * l, -h), new Vector2(back * l, d), new Vector2(0f, d) },
                UV = new[] { Vector2.Zero, new Vector2(size.X, 0f), new Vector2(size.X, size.Y * under), new Vector2(0f, size.Y * under) },
                Material = _water,
            };
            AddChild(_picture);
            AddSpray(art, h, l, back);
        }
        QueueRedraw();
    }

    /// <summary>The spray thrown forward off the lip and the mist the face kicks up at its foot: presentation that
    /// moves with the wave. The spray leaves the lip downward, so it never rises over the wave's top (the safe line),
    /// and it is gone before it reaches the floor; the mist rises from the floor and fades.</summary>
    private void AddSpray(TsunamiArt art, float h, float l, float back)
    {
        foreach (Node n in GetChildren())
            if (n is CpuParticles2D old) old.QueueFree();
        Vector2 lip = new(back * art.Lip.X * l, (art.Lip.Y - 1f) * h);
        float fall = Mathf.Max(0.4f, Mathf.Sqrt(2f * (h * (1f - art.Lip.Y) * 0.8f) / Units.Px(16f)));   // gone before the floor
        AddChild(Particles("Spray", lip, new Vector2(l * 0.05f, h * 0.05f), new Vector2(Direction, 0.25f), 35f,
            3f, 8f, 16f, Mathf.Min(0.7f, fall), 90, 0.25f, 0.6f, new Color(0.99f, 0.91f, 0.76f, 0.95f), 0f));
        Vector2 foot = new(back * l * 0.05f, -Units.Px(0.35f));
        AddChild(Particles("Mist", foot, new Vector2(l * 0.06f, Units.Px(0.25f)), new Vector2(Direction, -1f), 40f,
            1f, 3f, -2f, 0.8f, 30, 1.0f, 2.0f, new Color(0.95f, 0.97f, 0.95f, 0.35f), 2f));
    }

    private static CpuParticles2D Particles(string name, Vector2 at, Vector2 extents, Vector2 way, float spreadDeg,
        float minMps, float maxMps, float gravityMps2, float lifeSec, int amount, float minScale, float maxScale, Color colour, float dampingMps2)
    {
        var ramp = new Gradient();
        ramp.SetColor(0, colour);                                               // cream, the foam's
        ramp.SetColor(1, new Color(0.80f, 0.92f, 0.92f, 0f));                   // pale aqua, gone
        return new CpuParticles2D
        {
            Name = name,
            Position = at,
            Texture = Splats(),
            Material = new CanvasItemMaterial { ParticlesAnimation = true, ParticlesAnimHFrames = SplatFrames, ParticlesAnimVFrames = 1 },
            AnimOffsetMin = 0f,
            AnimOffsetMax = 1f,
            AngleMin = -180f,
            AngleMax = 180f,
            Amount = amount,
            Lifetime = lifeSec,
            LocalCoords = true,
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle,
            EmissionRectExtents = extents,
            Direction = way.Normalized(),
            Spread = spreadDeg,
            InitialVelocityMin = Units.Px(minMps),
            InitialVelocityMax = Units.Px(maxMps),
            Gravity = new Vector2(0f, Units.Px(gravityMps2)),
            DampingMin = Units.Px(dampingMps2),
            DampingMax = Units.Px(dampingMps2),
            ScaleAmountMin = minScale,
            ScaleAmountMax = maxScale,
            ColorRamp = ramp,
            Emitting = true,
        };
    }

    private const int SplatFrames = 4;
    private static Texture2D _splats;

    /// <summary>Four blobs of foam side by side, each a few overlapping dabs with a dry edge (the realm's marks are
    /// dabs, not dots); a particle shows one at random.</summary>
    private static Texture2D Splats()
    {
        if (_splats != null) return _splats;
        const int cell = 32;
        var image = Image.CreateEmpty(cell * SplatFrames, cell, false, Image.Format.Rgba8);
        var rng = new RandomNumberGenerator { Seed = 1309 };
        for (int f = 0; f < SplatFrames; f++)
        {
            var dabs = new List<(Vector2 C, float R)>();
            int count = 3 + f % 2;
            for (int i = 0; i < count; i++)
                dabs.Add((new Vector2(cell * 0.5f + rng.RandfRange(-6f, 6f), cell * 0.5f + rng.RandfRange(-5f, 5f)), rng.RandfRange(4.5f, 8.5f)));
            for (int y = 0; y < cell; y++)
                for (int x = 0; x < cell; x++)
                {
                    float a = 0f;
                    foreach ((Vector2 c, float r) in dabs)
                        a = Mathf.Max(a, Mathf.Clamp((r - new Vector2(x + 0.5f, y + 0.5f).DistanceTo(c)) / 1.6f, 0f, 1f));
                    if (a > 0f && rng.Randf() < 0.18f) a *= 0.55f;   // the dry brush: a few thin pixels
                    image.SetPixel(f * cell + x, y, new Color(1f, 1f, 1f, a));
                }
        }
        _splats = ImageTexture.CreateFromImage(image);
        return _splats;
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        if (!_groundAsked) SampleGround();
        if (!_roaring)
        {
            _roaring = true;
            CueBus.StartAt(CueOwners.Hazard, RoarAction, this, GlobalPosition, size: Length, direction: new Vector2(Direction, 0f));
        }
        _age += dt;
        _water?.SetShaderParameter("age", _age);
        Position += new Vector2(Direction * Speed * dt, 0f);
        if (Direction * (BackX - _endBack) >= 0f) Finish();
    }

    /// <summary>The ground in front of it along the whole course, once: its top, column by column, so the picture's
    /// foot stands on the walking line and dips into the sea where the ground falls away.</summary>
    private void SampleGround()
    {
        _groundAsked = true;
        if (!Configured || _water == null) return;
        PhysicsDirectSpaceState2D space = GetWorld2D()?.DirectSpaceState;
        if (space == null) return;
        float step = Units.Px(GroundStepM);
        int n = Mathf.Clamp(Mathf.CeilToInt((Course.RightX - Course.LeftX) / step) + 1, 2, 8192);
        _ground = Image.CreateEmpty(n, 1, false, Image.Format.Rf);
        var query = PhysicsRayQueryParameters2D.Create(Vector2.Zero, Vector2.Zero, 1u << (Units.LayerGround - 1));
        query.CollideWithAreas = false;
        query.CollideWithBodies = true;
        float nothing = Course.BottomY + Units.Px(100f);
        for (int i = 0; i < n; i++)
        {
            float x = Course.LeftX + i * step;
            query.From = new Vector2(x, Course.SafeY - Units.Px(1f));
            query.To = new Vector2(x, Course.BottomY + Units.Px(1f));
            Godot.Collections.Dictionary hit = space.IntersectRay(query);
            float y = hit.Count > 0 ? hit["position"].AsVector2().Y : nothing;
            _ground.SetPixel(i, 0, new Color(y, 0f, 0f, 1f));
        }
        GroundSamples = n;
        _water.SetShaderParameter("ground_tex", ImageTexture.CreateFromImage(_ground));
        _water.SetShaderParameter("ground_x0", Course.LeftX);
        _water.SetShaderParameter("ground_dx", step);
        _water.SetShaderParameter("ground_n", (float)n);
    }

    private void Finish()
    {
        if (_finished) return;
        _finished = true;
        if (_roaring) CueBus.StopAt(CueOwners.Hazard, RoarAction, this);
        _roaring = false;
        Finished?.Invoke();
        QueueFree();
    }

    private void OnBodyEntered(Node2D body)
    {
        if (!_hit.Add(body.GetInstanceId())) return;

        float damping = body switch
        {
            CharacterController c => c.ExternalDamping,
            BaseFoe e => e.ExternalDamping,
            _ => Units.Px(Balance.Section<BodyNumbers>(SharedFighterNumbers.Path, "body").ExternalDampingMps2),   // a fighter's, Shared/Fighter.json
        };
        // Solve v0 from d = v0² / (2·damping), so the shove carries about shoveM before the body's own knockback
        // friction eats it, whatever that rate is; along the run, lifted a little.
        float rise = Mathf.DegToRad(N.Wave.ShoveRiseDeg);
        Vector2 dir = new Vector2(Direction * Mathf.Cos(rise), -Mathf.Sin(rise));
        Vector2 impulse = dir * Mathf.Sqrt(2f * damping * Units.Px(N.Wave.ShoveM));
        float share = N.Wave.DamageShare, still = N.Wave.NoControlSec;

        // A wave is a field: its hit is felt by the victim and names the hazard, not a body.
        if (body is CharacterController cc)
            cc.TakeHit(new HitInfo(cc.MaxHP * share, impulse, still).FromRanged(CueOwners.Hazard, "tsunami"), GlobalPosition);
        else if (body is BaseFoe en)
            en.TakeHit(new HitInfo(en.MaxHP * share, impulse, still).FromRanged(CueOwners.Hazard, "tsunami"), GlobalPosition);
    }

    private Rect2 BoxOf(IReadOnlyList<Vector2> local)
    {
        if (local == null || local.Count == 0) return new Rect2(GlobalPosition, Vector2.Zero);
        Vector2 min = local[0], max = local[0];
        foreach (Vector2 p in local) { min = min.Min(p); max = max.Max(p); }
        Transform2D t = IsInsideTree() ? GlobalTransform : Transform;
        Vector2 a = t * min, b = t * max;
        return new Rect2(a.Min(b), (b - a).Abs());
    }

    public override void _Draw()
    {
        if (_picture != null || _hitPoints.Length < 3) return;
        DrawColoredPolygon(_hitPoints, new Color(0.2f, 0.5f, 0.85f, 0.6f));
    }
}
