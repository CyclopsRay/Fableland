using System;
using System.Collections.Generic;
using Godot;
using Fableland.Data;
using Fableland.Map;

namespace Fableland.Liquids;

/// <summary>One basin a map marks for a liquid (Liquids.gdd §5): pure data, world px, y down.</summary>
public sealed class LiquidBasinSpec
{
    public string Id = "";
    public string Liquid = LiquidNumbers.LavaId;
    /// <summary>Its west and east walls.</summary>
    public float X0, X1;
    /// <summary>Its bed and its rim (the rim above the bed: <c>RimY &lt; BedY</c>).</summary>
    public float BedY, RimY;
    /// <summary>The basin it spills into over its rim, and on which side (−1 west, +1 east), or null.</summary>
    public string SpillTo;
    public int SpillSide;
    /// <summary>The basins it lies over: it holds lava only once every one of them is full.</summary>
    public string[] Over = Array.Empty<string>();
    /// <summary>The share of its depth it starts filled to (0 dry, 1 to its rim). A pool that starts wet keeps that
    /// much: the liquid's drain takes only what was poured on top of it (Liquids.gdd §5.2, v0.20).</summary>
    public float Fill;
}

/// <summary>The terrain a liquid meets: the map's ground cells (world px). Outside the map to the west and the
/// east is wall, under it is ground, over it is sky.</summary>
public sealed class LiquidTerrain
{
    public readonly int Cols, Rows;
    public readonly float Cell;
    public readonly bool[] Solid;
    public float WidthPx => Cols * Cell;
    public float HeightPx => Rows * Cell;

    public LiquidTerrain(int cols, int rows, float cell)
    {
        Cols = Math.Max(1, cols);
        Rows = Math.Max(1, rows);
        Cell = cell;
        Solid = new bool[Cols * Rows];
    }

    public void Set(int cx, int cy, bool solid)
    {
        if (cx >= 0 && cy >= 0 && cx < Cols && cy < Rows) Solid[cy * Cols + cx] = solid;
    }

    public bool At(float x, float y)
    {
        int cx = (int)MathF.Floor(x / Cell), cy = (int)MathF.Floor(y / Cell);
        if (cy < 0) return false;
        if (cx < 0 || cx >= Cols || cy >= Rows) return true;
        return Solid[cy * Cols + cx];
    }
}

/// <summary>One particle of a moving liquid. Its <see cref="Volume"/> is its share of the flow (m²).</summary>
public struct LiquidDrop
{
    public Vector2 P, V;
    public float Volume, Age, Still;
    public short Liquid;
    /// <summary>0 a fall; −1 or +1 a spill running west or east along a floor.</summary>
    public sbyte Run;
    public bool Ground;
}

/// <summary>Where one liquid's volume is (m²): <c>Poured = InBasins + InFlight + Drained + Lost</c>.</summary>
public readonly record struct LiquidLedger(double Poured, double InBasins, double InFlight, double Drained, double Lost)
{
    public double Error => Poured - InBasins - InFlight - Drained - Lost;
}

/// <summary>A pool's surface was broken at <see cref="X"/> (world px): by a body crossing it or by a stream falling
/// into it (Liquids.gdd §7a). <see cref="Strength"/> is 0..1; <see cref="At"/> is the world's <c>Clock</c>. The view
/// reads these to send a ring over the surface; play never does.</summary>
public readonly record struct LiquidSplash(int Basin, float X, float Strength, double At);

/// <summary>
/// The liquids of one map (Liquids.gdd): a moving liquid as gameplay particles, a still one as pools in the
/// map's basins, joined by volume. Gameplay: it knows nothing of maps (it is handed the terrain and the basins),
/// it is stepped on the physics tick, deterministic from its <see cref="DetRandom"/>, and it allocates nothing per
/// tick (T40 §2). Its look is <c>LiquidView</c>'s, which only reads it.
///
/// • A <b>source</b> (the Lava Dragon's jaws) sends its flow as particles. They fall under the liquid's gravity, are
///   held by its viscosity, push apart and pull together, and are stopped by the map's ground cells.
/// • A particle that reaches a pool's surface (or a basin's bed) gives the basin its volume and is gone. A basin's
///   level is its volume over its width; full, it spills over its rim as a new stream toward the next basin, or — once
///   every basin under it is full — into the basin over them (the lower floor). The top basin's rim is the cap.
/// • A pool is a <see cref="SoftVolume"/> as deep as its level; while no source of the liquid pours, the pools drain,
///   the highest first.
/// • A body (a fighter or a foe; never the soul) touched by particles takes the liquid's <c>flood</c> in proportion
///   to the particles on it and is carried along; a body in a pool takes its <c>still</c>.
/// </summary>
public partial class LiquidWorld : Node2D
{
    /// <summary>The most particles alive at once (T40 §1 allows 512 in all, ambience included; ordinary fights
    /// measured 49–97). Past it a source's lava goes straight to the pool under it.</summary>
    public const int MaxDrops = 320;
    public const string Group = "liquid_worlds";
    private const int MaxPairs = 8192;
    private const float AbsorbTolPx = 2f;

    private sealed class Liquid
    {
        public string Id;
        public LiquidNumbers N;
        public string CarryKey, Tag;
        public float GravityPx, FallPx, RunPx, RadiusPx, NeighbourPx, RestPx;
        public double Poured, Drained, Lost;
    }

    private sealed class Source
    {
        public int Liquid;
        public Vector2 At, Velocity;
        public float Flow, DropVolume, Pending;
        public bool On;
    }

    public sealed class Basin
    {
        public LiquidBasinSpec Spec;
        public int Liquid, SpillTo = -1, CoveredBy = -1;
        public int[] Covers = Array.Empty<int>();
        public float WidthM, Capacity, Volume, PendingSpill;
        /// <summary>What it started with: the drain leaves that much.</summary>
        public float Hold;
        /// <summary>The stream that fell into it since its last splash: its volume, and where (x weighted by volume).</summary>
        public float SplashVolume, SplashX, SplashClock;
        public SoftVolume Pool;
        public RectangleShape2D PoolShape;
        public CollisionShape2D PoolNode;
        public float ShownLevelY = float.NaN;
        public bool PoolOn;
        public bool Full => Volume >= Capacity - 1e-4f;
        /// <summary>Its surface, world px: its bed when empty, its rim when full.</summary>
        public float LevelY => Spec.BedY - Units.Px(Volume / Math.Max(WidthM, 1e-3f));
    }

    private sealed class Contact
    {
        public Node2D Body;
        public CollisionShape2D Shape;
        public float FloodDose, FloodClock, StillClock;
        public bool Flooded, InPool, Carrying;
        public int CarryLiquid = -1, Pool = -1;
    }

    private readonly LiquidTerrain _terrain;
    private readonly DetRandom _rng;
    private readonly List<Liquid> _liquids = new();
    private readonly List<Source> _sources = new();
    private readonly List<Basin> _basins = new();
    private int[] _order = Array.Empty<int>();          // leaves first, then the basins over them
    private readonly LiquidDrop[] _drops = new LiquidDrop[MaxDrops];
    private readonly Vector2[] _prev = new Vector2[MaxDrops];
    private int _count;
    // the neighbour grid (a linked list per cell) and the pairs it finds
    private int _gridCols, _gridRows;
    private float _gridCell;
    private int[] _head = Array.Empty<int>();
    private readonly int[] _next = new int[MaxDrops];
    private readonly int[] _pairA = new int[MaxPairs], _pairB = new int[MaxPairs];
    private int _pairs;
    private readonly List<Contact> _contacts = new();
    private Area2D _sense;
    private string _logTag = "Liquids";

    /// <summary>How many splashes the view can look back over.</summary>
    public const int SplashRing = 16;
    private const float SplashEverySec = 0.15f;
    private readonly LiquidSplash[] _splashes = new LiquidSplash[SplashRing];
    /// <summary>Every splash since the map was built; the last <see cref="SplashRing"/> can be read.</summary>
    public long SplashCount { get; private set; }
    public LiquidSplash SplashAt(long index) => _splashes[(int)(((index % SplashRing) + SplashRing) % SplashRing)];
    /// <summary>Seconds this world has stepped.</summary>
    public double Clock { get; private set; }

    /// <summary>The most particles alive at once since the map was built.</summary>
    public int PeakDrops { get; private set; }
    /// <summary>Volume a source or a spill sent straight to a pool because the particles were at their cap (m²).</summary>
    public double Shortcut { get; private set; }
    public int DropCount => _count;
    public ReadOnlySpan<LiquidDrop> Drops => new(_drops, 0, _count);
    public IReadOnlyList<Basin> Basins => _basins;
    public int LiquidCount => _liquids.Count;
    public LiquidNumbers NumbersOf(int liquid) => _liquids[liquid].N;
    public string IdOf(int liquid) => _liquids[liquid].Id;
    public LiquidTerrain Terrain => _terrain;
    /// <summary>The fight's clock: false until the map's clock runs (the arena's countdown), as the plants wait.</summary>
    public Func<bool> Running;

    public LiquidWorld() { }

    public LiquidWorld(LiquidTerrain terrain, IReadOnlyList<LiquidBasinSpec> basins, DetRandom rng, string logTag = null)
    {
        Name = "Liquids";
        _terrain = terrain;
        _rng = rng ?? new DetRandom("liquids");
        if (!string.IsNullOrEmpty(logTag)) _logTag = logTag;
        foreach (LiquidBasinSpec spec in basins ?? Array.Empty<LiquidBasinSpec>()) AddBasin(spec);
        LinkBasins();
        // A basin a map starts wet: it holds that much from the first tick and keeps it (it counts as poured).
        foreach (Basin b in _basins)
        {
            float start = b.Capacity * Math.Clamp(b.Spec.Fill, 0f, 1f);
            if (start <= 0f) continue;
            b.Volume = b.Hold = start;
            _liquids[b.Liquid].Poured += start;
        }
        _gridCell = MathF.Max(8f, MaxNeighbourPx());
        _gridCols = (int)MathF.Ceiling(terrain.WidthPx / _gridCell) + 2;
        _gridRows = (int)MathF.Ceiling((terrain.HeightPx + Units.Px(8f)) / _gridCell) + 2;
        _head = new int[_gridCols * _gridRows];
    }

    // ── Liquids, basins, sources ───────────────────────────────────────────────────────────

    /// <summary>The index of the liquid <paramref name="id"/>, its numeric file read the first time; −1 if it has none.</summary>
    public int LiquidIndex(string id)
    {
        for (int i = 0; i < _liquids.Count; i++) if (_liquids[i].Id == id) return i;
        LiquidNumbers n;
        try { n = Balance.Load<LiquidNumbers>(LiquidNumbers.PathOf(id)); }
        catch (Exception e)
        {
            GD.PushError($"[{_logTag}] liquid '{id}': {e.Message}");
            return -1;
        }
        var liquid = new Liquid
        {
            Id = id, N = n, CarryKey = "liquid." + id, Tag = id.ToLowerInvariant(),
            GravityPx = Units.Gravity * n.Sim.GravityMult, FallPx = Units.Px(n.Sim.FallMps), RunPx = Units.Px(n.Sim.RunMps),
            RadiusPx = Units.Px(n.Sim.ParticleRadiusM), NeighbourPx = Units.Px(n.Sim.NeighbourRadiusM),
        };
        // A particle holds particleAreaM2 of the liquid, so at rest its neighbours are √area apart: closer, they push
        // apart; farther (to the neighbour radius), they pull together. A falling stream, sparser than that, holds
        // together as a column instead of spraying.
        liquid.RestPx = Units.Px(MathF.Sqrt(n.Sim.ParticleAreaM2));
        _liquids.Add(liquid);
        return _liquids.Count - 1;
    }

    private float MaxNeighbourPx()
    {
        float h = 0f;
        foreach (Liquid l in _liquids) h = MathF.Max(h, l.NeighbourPx);
        return h > 0f ? h : Units.Px(0.7f);
    }

    private void AddBasin(LiquidBasinSpec spec)
    {
        int liquid = LiquidIndex(spec.Liquid);
        if (liquid < 0 || spec.X1 <= spec.X0 || spec.BedY <= spec.RimY)
        {
            GD.PushError($"[{_logTag}] basin '{spec.Id}': it needs a liquid, a width and a rim over its bed.");
            return;
        }
        float width = (spec.X1 - spec.X0) / Units.PixelsPerMeter, depth = (spec.BedY - spec.RimY) / Units.PixelsPerMeter;
        _basins.Add(new Basin { Spec = spec, Liquid = liquid, WidthM = width, Capacity = width * depth });
    }

    private int BasinIndex(string id)
    {
        if (string.IsNullOrEmpty(id)) return -1;
        for (int i = 0; i < _basins.Count; i++) if (_basins[i].Spec.Id == id) return i;
        GD.PushError($"[{_logTag}] no basin '{id}'.");
        return -1;
    }

    private void LinkBasins()
    {
        for (int i = 0; i < _basins.Count; i++)
        {
            Basin b = _basins[i];
            b.SpillTo = BasinIndex(b.Spec.SpillTo);
            var covers = new List<int>();
            foreach (string id in b.Spec.Over ?? Array.Empty<string>())
            {
                int j = BasinIndex(id);
                if (j < 0 || j == i) continue;
                covers.Add(j);
                _basins[j].CoveredBy = i;
            }
            b.Covers = covers.ToArray();
        }
        var order = new List<int>();
        for (int i = 0; i < _basins.Count; i++) if (_basins[i].Covers.Length == 0) order.Add(i);
        for (int i = 0; i < _basins.Count; i++) if (_basins[i].Covers.Length > 0) order.Add(i);
        _order = order.ToArray();
    }

    /// <summary>A source of a liquid at <paramref name="at"/> (world px): its flow in m² a second, leaving at
    /// <paramref name="velocity"/> px/s. Returns its index, or −1.</summary>
    public int AddSource(string liquidId, Vector2 at, Vector2 velocity, float flowM2PerSec)
    {
        int liquid = LiquidIndex(liquidId);
        if (liquid < 0 || flowM2PerSec <= 0f) return -1;
        _sources.Add(new Source
        {
            Liquid = liquid, At = at, Velocity = velocity, Flow = flowM2PerSec,
            DropVolume = _liquids[liquid].N.Sim.ParticleAreaM2,
        });
        return _sources.Count - 1;
    }

    public void SetSourceOn(int source, bool on)
    {
        if (source >= 0 && source < _sources.Count) _sources[source].On = on;
    }

    public bool SourceOn(int source) => source >= 0 && source < _sources.Count && _sources[source].On;

    public bool Pouring(int liquid)
    {
        foreach (Source s in _sources) if (s.On && s.Liquid == liquid) return true;
        return false;
    }

    /// <summary>Where one liquid's volume is.</summary>
    public LiquidLedger LedgerOf(int liquid)
    {
        Liquid l = _liquids[liquid];
        double basins = 0, flight = 0;
        foreach (Basin b in _basins)
            if (b.Liquid == liquid)
            {
                basins += b.Volume;
                flight += b.PendingSpill;
            }
        foreach (Source s in _sources) if (s.Liquid == liquid) flight += s.Pending;
        for (int i = 0; i < _count; i++) if (_drops[i].Liquid == liquid) flight += _drops[i].Volume;
        return new LiquidLedger(l.Poured, basins, flight, l.Drained, l.Lost);
    }

    /// <summary>The basin the map calls <paramref name="id"/>, or null.</summary>
    public Basin BasinNamed(string id)
    {
        foreach (Basin b in _basins) if (b.Spec.Id == id) return b;
        return null;
    }

    /// <summary>Pour <paramref name="volumeM2"/> straight into a basin (a basin a map marks wet, or a check): it
    /// counts as poured, and what does not fit goes on by §5's rule. False if there is no such basin.</summary>
    public bool Fill(string basinId, float volumeM2)
    {
        int i = BasinIndex(basinId);
        if (i < 0 || volumeM2 <= 0f) return false;
        _liquids[_basins[i].Liquid].Poured += volumeM2;
        Deposit(i, volumeM2);
        return true;
    }

    /// <summary>Is this body one the liquids can touch now (inside the map, and not the soul)?</summary>
    public bool Touches(Node2D body)
    {
        foreach (Contact c in _contacts) if (c.Body == body) return true;
        return false;
    }

    /// <summary>A hash of everything that moves: two runs from one seed must agree to the bit.</summary>
    public ulong StateHash()
    {
        ulong h = 1469598103934665603UL;
        void Mix(float f) { h = (h ^ (uint)BitConverter.SingleToInt32Bits(f)) * 1099511628211UL; }
        Mix(_count);
        for (int i = 0; i < _count; i++)
        {
            Mix(_drops[i].P.X); Mix(_drops[i].P.Y); Mix(_drops[i].V.X); Mix(_drops[i].V.Y); Mix(_drops[i].Volume);
        }
        foreach (Basin b in _basins) { Mix(b.Volume); Mix(b.PendingSpill); }
        return h;
    }

    // ── Godot ──────────────────────────────────────────────────────────────────────────────

    public override void _EnterTree() => AddToGroup(Group);

    public override void _Ready()
    {
        if (_terrain == null) return;
        foreach (Basin b in _basins) BuildPool(b);
        // Who can be touched: every body of the player's side and the foes' inside the map.
        _sense = new Area2D { Name = "Sense", CollisionLayer = 0, CollisionMask = 0, Monitorable = false };
        _sense.SetCollisionMaskValue(Units.LayerPlayer, true);
        _sense.SetCollisionMaskValue(Units.LayerFoes, true);
        var size = new Vector2(_terrain.WidthPx, _terrain.HeightPx + Units.Px(20f));
        _sense.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = size }, Position = new Vector2(size.X * 0.5f, _terrain.HeightPx - size.Y * 0.5f) });
        _sense.BodyEntered += OnBodyEntered;
        _sense.BodyExited += OnBodyExited;
        AddChild(_sense);
        SetPhysicsProcess(true);
    }

    public override void _PhysicsProcess(double delta) => Step((float)delta);

    private void BuildPool(Basin b)
    {
        LiquidStillNumbers s = _liquids[b.Liquid].N.Still;
        var pool = ResourceLoader.Load<PackedScene>("res://Scenes/SoftVolume.tscn")?.Instantiate<SoftVolume>();
        if (pool == null) return;
        pool.Name = "Pool_" + b.Spec.Id;
        pool.StagnationIndex = s.StagnationShare;
        pool.GravityScale = s.GravityShare;
        pool.SinkSpeed = Units.Px(s.SinkMps);
        pool.Drag = s.DragMult;
        var shape = new RectangleShape2D { Size = new Vector2(b.Spec.X1 - b.Spec.X0, 1f) };
        pool.ConfigureRuntimeCollision(new Shape2D[] { shape }, new[] { Vector2.Zero });
        b.Pool = pool;
        b.PoolShape = shape;
        b.PoolNode = pool.GetNodeOrNull<CollisionShape2D>("Interior");
        if (b.PoolNode != null) b.PoolNode.Disabled = true;
        AddChild(pool);
    }

    private void OnBodyEntered(Node2D body)
    {
        if (body is not CharacterController && body is not BaseFoe) return;
        if (body is BaseFoe { FeelsTheMap: false }) return;       // the soul: no terrain, no lava
        foreach (Contact c in _contacts) if (c.Body == body) return;
        CollisionShape2D shape = null;
        foreach (Node child in body.GetChildren())
            if (child is CollisionShape2D s && s.Shape != null && !s.Disabled) { shape = s; break; }
        _contacts.Add(new Contact { Body = body, Shape = shape });
    }

    private void OnBodyExited(Node2D body)
    {
        for (int i = _contacts.Count - 1; i >= 0; i--)
        {
            if (_contacts[i].Body != body) continue;
            Release(_contacts[i]);
            _contacts.RemoveAt(i);
        }
    }

    // ── The step ───────────────────────────────────────────────────────────────────────────

    /// <summary>One physics tick. Public so that a check can drive it by hand.</summary>
    public void Step(float dt)
    {
        if (dt <= 0f || _terrain == null) return;
        bool running = Running == null || Running();
        if (running)
        {
            EmitSources(dt);
            EmitSpills();
        }
        Clock += dt;
        Move(dt);
        Settle(dt);
        StreamSplashes(dt);
        Drain(dt);
        ShowPools();
        Touch(dt);
        if (_count > PeakDrops) PeakDrops = _count;
    }

    private float Jitter(float spread) => (float)(_rng.NextDouble() * 2.0 - 1.0) * spread;

    private bool Spawn(int liquid, Vector2 at, Vector2 velocity, float volume, sbyte run)
    {
        if (_count >= MaxDrops) return false;
        Liquid l = _liquids[liquid];
        float spread = Units.Px(l.N.Sim.SpreadMps);
        ref LiquidDrop d = ref _drops[_count++];
        d.P = at;
        d.V = velocity + new Vector2(Jitter(spread), Jitter(spread) * 0.5f);
        d.Volume = volume;
        d.Age = d.Still = 0f;
        d.Liquid = (short)liquid;
        d.Run = run;
        d.Ground = false;
        return true;
    }

    private void EmitSources(float dt)
    {
        foreach (Source s in _sources)
        {
            if (!s.On) continue;
            s.Pending += s.Flow * dt;
            _liquids[s.Liquid].Poured += s.Flow * dt;
            while (s.Pending >= s.DropVolume)
            {
                s.Pending -= s.DropVolume;
                if (Spawn(s.Liquid, s.At, s.Velocity, s.DropVolume, 0)) continue;
                int under = Nearest(s.Liquid, s.At.X);      // at the cap: straight to the pool under it
                Shortcut += s.DropVolume;
                if (under >= 0) Deposit(under, s.DropVolume);
                else _liquids[s.Liquid].Lost += s.DropVolume;
            }
        }
    }

    private void EmitSpills()
    {
        for (int i = 0; i < _basins.Count; i++)
        {
            Basin b = _basins[i];
            if (b.PendingSpill <= 0f) continue;
            Liquid l = _liquids[b.Liquid];
            float drop = l.N.Sim.ParticleAreaM2;
            int side = b.Spec.SpillSide < 0 ? -1 : 1;
            float x = side < 0 ? b.Spec.X0 - l.RadiusPx - 1f : b.Spec.X1 + l.RadiusPx + 1f;
            var at = new Vector2(x, b.Spec.RimY - l.RadiusPx - 1f);
            int sent = 0;
            while (b.PendingSpill >= drop && sent < 3)
            {
                b.PendingSpill -= drop;
                sent++;
                if (Spawn(b.Liquid, at, new Vector2(side * l.RunPx, 0f), drop, (sbyte)side)) continue;
                Shortcut += drop;
                if (b.SpillTo >= 0) Deposit(b.SpillTo, drop);
                else l.Lost += drop;
            }
        }
    }

    /// <summary>Gravity, viscosity, neighbours, the terrain.</summary>
    private void Move(float dt)
    {
        if (_count == 0) return;
        // Forces, and each particle's start.
        for (int i = 0; i < _count; i++)
        {
            ref LiquidDrop d = ref _drops[i];
            Liquid l = _liquids[d.Liquid];
            float relax = 1f - MathF.Exp(-l.N.Sim.ViscosityPerSec * dt);
            d.V.Y = MathF.Min(d.V.Y + l.GravityPx * dt, l.FallPx);
            if (d.Ground)
            {
                if (d.Run != 0) d.V.X += (d.Run * l.RunPx - d.V.X) * relax;     // a spill runs on toward the next pool
                else d.V.X -= d.V.X * relax;                                   // a fall that landed slows and settles
            }
            _prev[i] = d.P;
            d.Age += dt;
        }
        FindPairs();
        // Viscosity: neighbours share one speed (the owner's 凝滞力).
        for (int k = 0; k < _pairs; k++)
        {
            int i = _pairA[k], j = _pairB[k];
            ref LiquidDrop a = ref _drops[i];
            ref LiquidDrop b = ref _drops[j];
            Liquid l = _liquids[a.Liquid];
            float r = (b.P - a.P).Length(), q = 1f - r / l.NeighbourPx;
            if (q <= 0f) continue;
            float share = MathF.Min(0.25f, l.N.Sim.ViscosityPerSec * dt) * q;
            Vector2 dv = (b.V - a.V) * share;
            a.V += dv;
            b.V -= dv;
        }
        for (int i = 0; i < _count; i++) _drops[i].P += _drops[i].V * dt;
        // Neighbours push apart when crowded and pull together when sparse.
        for (int k = 0; k < _pairs; k++)
        {
            int i = _pairA[k], j = _pairB[k];
            ref LiquidDrop a = ref _drops[i];
            ref LiquidDrop b = ref _drops[j];
            Liquid l = _liquids[a.Liquid];
            Vector2 between = b.P - a.P;
            float r = between.Length();
            if (r >= l.NeighbourPx || r < 1e-3f) continue;
            Vector2 n = between / r;
            float move = r < l.RestPx
                ? (l.RestPx - r) * 0.25f
                : -(r - l.RestPx) * l.N.Sim.CohesionShare * 0.08f * (1f - r / l.NeighbourPx);
            a.P -= n * move;
            b.P += n * move;
        }
        // The terrain, and the speed the step really made.
        float inv = 1f / dt;
        for (int i = 0; i < _count; i++)
        {
            ref LiquidDrop d = ref _drops[i];
            bool lifted = Collide(ref d, _prev[i], _liquids[d.Liquid].RadiusPx);
            Vector2 made = (d.P - _prev[i]) * inv;
            if (lifted && made.Y < 0f) made.Y = 0f;          // set on a step or out of the ground: it rests there, not launched
            float fall = _liquids[d.Liquid].FallPx * 1.5f;
            d.V = made.LengthSquared() > fall * fall ? made.Normalized() * fall : made;
        }
    }

    private void FindPairs()
    {
        Array.Fill(_head, -1);
        for (int i = 0; i < _count; i++)
        {
            int cell = CellOf(_drops[i].P);
            _next[i] = _head[cell];
            _head[cell] = i;
        }
        _pairs = 0;
        for (int i = 0; i < _count; i++)
        {
            Vector2 p = _drops[i].P;
            int cx = Math.Clamp((int)MathF.Floor(p.X / _gridCell) + 1, 0, _gridCols - 1);
            int cy = Math.Clamp((int)MathF.Floor((p.Y + Units.Px(8f)) / _gridCell) + 1, 0, _gridRows - 1);
            float reach = _liquids[_drops[i].Liquid].NeighbourPx;
            for (int y = Math.Max(0, cy - 1); y <= Math.Min(_gridRows - 1, cy + 1); y++)
                for (int x = Math.Max(0, cx - 1); x <= Math.Min(_gridCols - 1, cx + 1); x++)
                    for (int j = _head[y * _gridCols + x]; j >= 0; j = _next[j])
                    {
                        if (j <= i || _drops[j].Liquid != _drops[i].Liquid) continue;
                        if ((_drops[j].P - p).LengthSquared() >= reach * reach) continue;
                        if (_pairs >= MaxPairs) return;
                        _pairA[_pairs] = i;
                        _pairB[_pairs] = j;
                        _pairs++;
                    }
        }
    }

    private int CellOf(Vector2 p)
    {
        int cx = Math.Clamp((int)MathF.Floor(p.X / _gridCell) + 1, 0, _gridCols - 1);
        int cy = Math.Clamp((int)MathF.Floor((p.Y + Units.Px(8f)) / _gridCell) + 1, 0, _gridRows - 1);
        return cy * _gridCols + cx;
    }

    /// <summary>Out of the ground cells: a floor it came down on, a ceiling, a wall; pushed into the ground by
    /// its neighbours, it is lifted out on top. A spill running along a floor climbs a step one cell high (the lava
    /// behind it pushes it over: the tree's roots on the Hollow Yard's dais). True when it was set up on top.</summary>
    private bool Collide(ref LiquidDrop d, Vector2 from, float r)
    {
        LiquidTerrain t = _terrain;
        float cell = t.Cell;
        bool lifted = false;
        d.Ground = false;
        if (d.P.X > from.X && t.At(d.P.X + r, d.P.Y))
        {
            float face = MathF.Floor((d.P.X + r) / cell) * cell;
            if (Climbs(ref d, d.P.X + r, 1, r)) lifted = true;
            else if (from.X + r <= face + 1f) d.P.X = face - r - 0.01f;
        }
        else if (d.P.X < from.X && t.At(d.P.X - r, d.P.Y))
        {
            float face = (MathF.Floor((d.P.X - r) / cell) + 1f) * cell;
            if (Climbs(ref d, d.P.X - r, -1, r)) lifted = true;
            else if (from.X - r >= face - 1f) d.P.X = face + r + 0.01f;
        }
        if (d.P.Y >= from.Y && t.At(d.P.X, d.P.Y + r))
        {
            float top = MathF.Floor((d.P.Y + r) / cell) * cell;
            if (from.Y + r <= top + 1f || !t.At(d.P.X, top - 1f))
            {
                d.P.Y = top - r;
                d.Ground = true;
            }
        }
        else if (d.P.Y < from.Y && t.At(d.P.X, d.P.Y - r))
        {
            float bottom = (MathF.Floor((d.P.Y - r) / cell) + 1f) * cell;
            if (from.Y - r >= bottom - 1f) d.P.Y = bottom + r;
        }
        if (t.At(d.P.X, d.P.Y))
        {
            float y = MathF.Floor(d.P.Y / cell) * cell;
            for (int k = 0; k < 4 && t.At(d.P.X, y - 1f); k++) y -= cell;
            d.P.Y = y - r;
            d.Ground = true;
            lifted = true;
        }
        if (!d.Ground && t.At(d.P.X, d.P.Y + r + 1f)) d.Ground = true;
        return lifted;
    }

    /// <summary>A spill running <paramref name="side"/>ward into a wall at <paramref name="x"/> steps up onto it when the
    /// wall is one cell high: the cell over it is open and the spill's floor is the wall's foot.</summary>
    private bool Climbs(ref LiquidDrop d, float x, int side, float r)
    {
        if (d.Run != side) return false;
        LiquidTerrain t = _terrain;
        float top = MathF.Floor(d.P.Y / t.Cell) * t.Cell;
        if (t.At(x, top - 1f) || d.P.Y + r - top > t.Cell + 1f) return false;
        d.P.Y = top - r;
        return true;
    }

    /// <summary>Particles that reached a pool give it their volume; those at rest elsewhere, or too old, give
    /// theirs to the nearest pool; those that left the map are lost.</summary>
    private void Settle(float dt)
    {
        for (int i = _count - 1; i >= 0; i--)
        {
            ref LiquidDrop d = ref _drops[i];
            Liquid l = _liquids[d.Liquid];
            int into = -1;
            for (int k = 0; k < _order.Length; k++)
            {
                Basin b = _basins[_order[k]];
                if (b.Liquid != d.Liquid || d.P.X < b.Spec.X0 || d.P.X > b.Spec.X1 || !Accepts(_order[k])) continue;
                if (d.P.Y + l.RadiusPx >= b.LevelY - AbsorbTolPx)
                {
                    into = _order[k];
                    b.SplashVolume += d.Volume;                  // it fell into the pool: the surface is broken there
                    b.SplashX += d.P.X * d.Volume;
                    break;
                }
            }
            if (into < 0)
            {
                d.Still = d.Ground && d.V.LengthSquared() < 60f * 60f ? d.Still + dt : 0f;
                if (d.P.Y > _terrain.HeightPx + Units.Px(2f))
                {
                    l.Lost += d.Volume;
                    Remove(i);
                    continue;
                }
                if (d.Still < l.N.Sim.SettleSec && d.Age < l.N.Sim.LifeSec) continue;
                into = Nearest(d.Liquid, d.P.X, d.Run);
                if (into < 0)
                {
                    l.Lost += d.Volume;
                    Remove(i);
                    continue;
                }
            }
            Deposit(into, d.Volume);
            Remove(i);
        }
    }

    private void Splash(int basin, float x, float strength)
    {
        _splashes[(int)(SplashCount % SplashRing)] = new LiquidSplash(basin, x, Math.Clamp(strength, 0f, 1f), Clock);
        SplashCount++;
    }

    /// <summary>Where a stream falls into a pool it breaks the surface: one splash every <see cref="SplashEverySec"/>
    /// at the middle of what fell, as strong as the stream is thick (a full source's 3 m² a second is the whole of it).</summary>
    private void StreamSplashes(float dt)
    {
        for (int i = 0; i < _basins.Count; i++)
        {
            Basin b = _basins[i];
            if (b.SplashClock > 0f) b.SplashClock -= dt;
            if (b.SplashVolume <= 0f || b.SplashClock > 0f) continue;
            if (b.Volume > 0.01f) Splash(i, b.SplashX / b.SplashVolume, 0.15f + b.SplashVolume / (3f * SplashEverySec) * 0.6f);
            b.SplashVolume = b.SplashX = 0f;
            b.SplashClock = SplashEverySec;
        }
    }

    private void Remove(int i)
    {
        _count--;
        if (i != _count) _drops[i] = _drops[_count];
    }

    /// <summary>Does this basin take lava now? One over others only once each of them is full.</summary>
    private bool Accepts(int basin)
    {
        foreach (int c in _basins[basin].Covers) if (!_basins[c].Full) return false;
        return true;
    }

    /// <summary>The nearest basin under nothing else (the pools a stream lands in), by x. For a spill (<paramref name="run"/>
    /// −1 or +1) the nearest ahead of it: lava held up on its way (by the tree's mound on the Hollow Yard's dais) goes on
    /// to the next pool, never back into the one that spilled it.</summary>
    private int Nearest(int liquid, float x, int run = 0)
    {
        int best = -1, ahead = -1;
        float far = float.MaxValue, farAhead = float.MaxValue;
        for (int i = 0; i < _basins.Count; i++)
        {
            Basin b = _basins[i];
            if (b.Liquid != liquid || b.Covers.Length > 0) continue;
            float gap = x < b.Spec.X0 ? b.Spec.X0 - x : x > b.Spec.X1 ? x - b.Spec.X1 : 0f;
            if (gap < far) { far = gap; best = i; }
            if (run != 0 && ((b.Spec.X0 + b.Spec.X1) * 0.5f - x) * run > 0f && gap < farAhead) { farAhead = gap; ahead = i; }
        }
        return ahead >= 0 ? ahead : best;
    }

    /// <summary>A basin takes <paramref name="volume"/> m²; what does not fit goes on (§5's rule).</summary>
    private void Deposit(int basin, float volume)
    {
        for (int hop = 0; hop < 8 && volume > 0f && basin >= 0; hop++)
        {
            Basin b = _basins[basin];
            float room = b.Capacity - b.Volume;
            if (volume <= room)
            {
                b.Volume += volume;
                return;
            }
            b.Volume = b.Capacity;
            volume -= Math.Max(0f, room);
            if (b.CoveredBy >= 0 && Accepts(b.CoveredBy)) { basin = b.CoveredBy; continue; }   // the pool is one surface now
            // Over its rim, a stream toward its spill basin — whether or not that one has room: a tank that runs over
            // into a full pool goes on running, and what the pool cannot take goes on by the pool's own rule (v0.20).
            if (b.SpillTo >= 0) { b.PendingSpill += volume; return; }
            if (b.CoveredBy >= 0)
            {
                int open = -1;                                               // a basin beside it under the same cover
                foreach (int c in _basins[b.CoveredBy].Covers) if (!_basins[c].Full) { open = c; break; }
                if (open >= 0) { basin = open; continue; }
            }
            _liquids[b.Liquid].Lost += volume;                               // over the cap
            return;
        }
        if (volume > 0f && basin >= 0) _liquids[_basins[basin].Liquid].Lost += volume;
    }

    /// <summary>While no source of a liquid pours, its pools fall: the highest first, then the rest together.</summary>
    private void Drain(float dt)
    {
        for (int liquid = 0; liquid < _liquids.Count; liquid++)
        {
            if (Pouring(liquid)) continue;
            Liquid l = _liquids[liquid];
            float left = l.N.Still.DrainM2PerSec * dt;
            for (int k = _order.Length - 1; k >= 0 && left > 0f; k--)
            {
                Basin b = _basins[_order[k]];
                if (b.Liquid != liquid || b.Covers.Length == 0 || b.Volume <= b.Hold) continue;
                float take = Math.Min(b.Volume - b.Hold, left);
                b.Volume -= take;
                left -= take;
                l.Drained += take;
            }
            if (left <= 0f) continue;
            float width = 0f;
            foreach (Basin b in _basins)
                if (b.Liquid == liquid && b.Covers.Length == 0 && b.Volume > b.Hold) width += b.WidthM;
            if (width <= 0f) continue;
            float share = left / width;
            foreach (Basin b in _basins)
            {
                if (b.Liquid != liquid || b.Covers.Length > 0 || b.Volume <= b.Hold) continue;
                float take = Math.Min(b.Volume - b.Hold, share * b.WidthM);
                b.Volume -= take;
                l.Drained += take;
            }
        }
    }

    /// <summary>Each pool's soft volume as deep as its level.</summary>
    private void ShowPools()
    {
        foreach (Basin b in _basins)
        {
            if (b.Pool == null || b.PoolNode == null) continue;
            float depth = b.Spec.BedY - b.LevelY;
            bool on = depth > 1f;
            if (on != b.PoolOn)
            {
                b.PoolOn = on;
                b.PoolNode.SetDeferred(CollisionShape2D.PropertyName.Disabled, !on);
            }
            if (!on || MathF.Abs(b.LevelY - b.ShownLevelY) < 0.5f) continue;
            b.ShownLevelY = b.LevelY;
            b.PoolShape.Size = new Vector2(b.Spec.X1 - b.Spec.X0, depth);
            b.PoolNode.Position = new Vector2((b.Spec.X0 + b.Spec.X1) * 0.5f, b.Spec.BedY - depth * 0.5f);
        }
    }

    // ── Bodies ─────────────────────────────────────────────────────────────────────────────

    private Rect2 BoxOf(Contact c)
    {
        if (c.Shape != null && GodotObject.IsInstanceValid(c.Shape) && c.Shape.Shape != null)
        {
            Rect2 r = c.Shape.Shape.GetRect();
            r.Position += c.Shape.GlobalPosition;
            return r;
        }
        Vector2 at = c.Body.GlobalPosition;
        return new Rect2(at.X - 32f, at.Y - 64f, 64f, 128f);
    }

    /// <summary>The stream's particles on a body, and the pools it is in.</summary>
    private void Touch(float dt)
    {
        for (int k = _contacts.Count - 1; k >= 0; k--)
        {
            Contact c = _contacts[k];
            if (!GodotObject.IsInstanceValid(c.Body) || !c.Body.IsInsideTree())
            {
                _contacts.RemoveAt(k);
                continue;
            }
            Rect2 box = BoxOf(c);
            // The stream: the liquid with the most particles on the body acts on it.
            int liquid = -1, most = 0;
            Vector2 flow = Vector2.Zero;
            for (int l = 0; l < _liquids.Count; l++)
            {
                float r = _liquids[l].RadiusPx;
                Rect2 grown = box.Grow(r);
                int n = 0;
                Vector2 v = Vector2.Zero;
                for (int i = 0; i < _count; i++)
                {
                    if (_drops[i].Liquid != l || !grown.HasPoint(_drops[i].P)) continue;
                    n++;
                    v += _drops[i].V;
                }
                if (n > most) { most = n; liquid = l; flow = v / n; }
            }
            Flood(c, liquid, most, flow, dt);
            Still(c, box, dt);
        }
    }

    private void Flood(Contact c, int liquid, int particles, Vector2 flow, float dt)
    {
        if (liquid < 0)
        {
            Release(c);
            if (c.Flooded)
            {
                c.FloodClock -= dt;
                if (c.FloodClock <= 0f)
                {
                    if (c.FloodDose > 0f && c.CarryLiquid >= 0) DeliverFlood(c, _liquids[c.CarryLiquid], c.FloodDose / _liquids[c.CarryLiquid].N.Flood.TickSec);
                    c.Flooded = false;
                    c.FloodDose = 0f;
                }
            }
            return;
        }
        Liquid l = _liquids[liquid];
        LiquidFloodNumbers f = l.N.Flood;
        float share = Math.Min(1f, particles / (float)Math.Max(1, f.FullParticles));
        if (!c.Flooded)
        {
            c.Flooded = true;
            c.FloodDose = 0f;
            c.FloodClock = f.TickSec;
            DeliverFlood(c, l, share);                       // on first contact, at once (as a hazard does)
        }
        else
        {
            c.FloodDose += share * dt;
            c.FloodClock -= dt;
            if (c.FloodClock <= 0f)
            {
                c.FloodClock += f.TickSec;
                DeliverFlood(c, l, c.FloodDose / f.TickSec);
                c.FloodDose = 0f;
            }
        }
        // Carried along with the particles.
        Vector2 carry = flow * (f.CarryShare * share);
        float max = Units.Px(f.CarryMaxMps);
        if (carry.LengthSquared() > max * max) carry = carry.Normalized() * max;
        if (c.Carrying && c.CarryLiquid != liquid) Release(c);
        c.CarryLiquid = liquid;
        if (carry.LengthSquared() > 1f)
        {
            (c.Body as ICombatTarget)?.SetContinuousExternalVelocity(l.CarryKey, carry);
            c.Carrying = true;
        }
        else Release(c);
    }

    private void Release(Contact c)
    {
        if (!c.Carrying) return;
        c.Carrying = false;
        if (c.CarryLiquid >= 0 && GodotObject.IsInstanceValid(c.Body))
            (c.Body as ICombatTarget)?.ClearContinuousExternalVelocity(_liquids[c.CarryLiquid].CarryKey);
    }

    private void Still(Contact c, Rect2 box, float dt)
    {
        int pool = -1;
        for (int i = 0; i < _basins.Count; i++)
        {
            Basin b = _basins[i];
            if (!b.PoolOn) continue;
            var liquid = new Rect2(b.Spec.X0, b.LevelY, b.Spec.X1 - b.Spec.X0, b.Spec.BedY - b.LevelY);
            if (liquid.Intersects(box)) { pool = i; break; }
        }
        if (pool < 0)
        {
            if (c.InPool && c.Pool >= 0) Splash(c.Pool, box.GetCenter().X, CrossingStrength(c.Body) * 0.7f);   // it left
            c.InPool = false;
            c.Pool = -1;
            return;
        }
        LiquidStillNumbers s = _liquids[_basins[pool].Liquid].N.Still;
        if (!c.InPool)
        {
            c.InPool = true;
            c.Pool = pool;
            c.StillClock = s.TickSec;
            Splash(pool, box.GetCenter().X, CrossingStrength(c.Body));                                         // it went in
            Deliver(c.Body, s.Damage, s.FireStack, s.ToxicStack, _liquids[_basins[pool].Liquid].Tag);
            return;
        }
        c.Pool = pool;
        c.StillClock -= dt;
        if (c.StillClock > 0f) return;
        c.StillClock += s.TickSec;
        Deliver(c.Body, s.Damage, s.FireStack, s.ToxicStack, _liquids[_basins[pool].Liquid].Tag);
    }

    /// <summary>How hard a body breaks a surface it crosses: by its speed, a 12 m/s dive the whole of it.</summary>
    private static float CrossingStrength(Node2D body)
    {
        float speed = body is CharacterBody2D b ? b.Velocity.Length() : 0f;
        return Math.Clamp(speed / Units.Px(12f), 0.3f, 1f);
    }

    private void DeliverFlood(Contact c, Liquid l, float share)
    {
        if (share <= 0f) return;
        Deliver(c.Body, l.N.Flood.Damage * share, l.N.Flood.FireStack * share, l.N.Flood.ToxicStack * share, l.Tag);
    }

    /// <summary>One tick of a liquid on a body (as <c>Hazard.Deliver</c>: hazard damage past the i-frames, fire and
    /// toxic stacks), and its <c>hazard</c>/<c>tick</c> cue tagged with the liquid. A liquid that does nothing to a
    /// body (water) raises no cue: it is not a hazard.</summary>
    private void Deliver(Node2D body, float damage, float fireStack, float toxicStack, string tag)
    {
        if (damage <= 0f && fireStack <= 0f && toxicStack <= 0f) return;
        if (body is CharacterController fighter)
        {
            if (damage > 0f) fighter.ApplyHazard(damage, Vector2.Zero);
            if (fireStack > 0f) fighter.AddFireStack(fireStack);
            // TOXIC-MERGE if (toxicStack > 0f) fighter.AddToxicStack(toxicStack);
        }
        else if (body is BaseFoe foe)
        {
            if (damage > 0f) foe.ApplyHazard(damage, Vector2.Zero);
            if (fireStack > 0f) foe.AddFireStack(fireStack);
            // TOXIC-MERGE if (toxicStack > 0f) foe.AddToxicStack(toxicStack);
        }
        else return;
        if (!body.IsInsideTree()) return;
        CueBus.EmitAt(CueOwners.Hazard, "tick", body.GlobalPosition, this, (body as IFeedbackBody)?.Side ?? CombatSide.Player,
            size: Units.Px(1f), magnitude: damage > 0f ? damage : fireStack + toxicStack, tag: tag);
    }
}
