namespace Fableland.MapCreation.Dev;

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using Godot;
using Fableland.Data;
using Fableland.Liquids;
using Fableland.Map;
using Fableland.MapCreation.Data;
using Fableland.MapCreation.Runtime;

/// <summary>
/// The liquids, headless (Docs/Liquids.gdd). On the real Hollow Yard, stepped by hand: the dragon's pour fills the
/// east channel, spills west across the dais into the west channel, then floods the lower floor to its cap, in about
/// the time the owner asked for; no ground stands in that pool between its banks and no step lifts the spill on its
/// way (the tree's foot is an object's body, not ground); volume is conserved; the particles stay under their cap; a tick makes no garbage;
/// the same seed runs the same twice. Struck back, the pools drain, the floor first. Then a stage of its own: a body in
/// a full stream burns at the stream's full rate, in a thin one in proportion to the particles on it, beside one not
/// at all, and is carried along; a body in a pool burns and is in the pool's soft volume; a foe too, never the soul.
/// Last, the yard as a fight builds it, on the fight's clock and the physics tick.
///
///     Godot --headless --path . res://Scenes/Liquids/LiquidCheck.tscn      # exit 0 = clean
///
/// In a window, <c>-- --shots=/abs/dir</c> plays the yard instead and saves its telling moments (the pour starts,
/// the east channel half full, the spill, flooded, draining) and, in <c>frames/</c>, the frames of a GIF; with them
/// the yard dry and flooded from close by (the tree's foot, a side wall's base, the dais at the cap), each at a
/// framing that never changes, so two runs make a before and an after. <c>--dbg</c> lays DBG's collision boxes over it.
/// </summary>
public partial class LiquidCheck : Node2D
{
    private const string Yard = "res://Maps/kh_hollow_yard.json";
    private const string PlayerScene = "res://Scenes/Pomegraknight.tscn";
    private const string Lava = LiquidNumbers.LavaId;
    private const string Carry = "liquid." + LiquidNumbers.LavaId;
    private const float Dt = 1f / 60f;
    private const int SpeedUp = 8;
    /// <summary>T40 §1: particles alive in all, and the most an ordinary fight's ambience was measured at.</summary>
    private const int ParticleBudget = 512, AmbiencePeak = 97;

    private static float M(float metres) => Units.Px(metres);
    private static string Mm(float px) => (px / Units.PixelsPerMeter).ToString("0.00");
    /// <summary>The Hollow Yard: a height h (m) as a world y (px); its bottom is h −5, 30 m deep.</summary>
    private static float H(float h) => M(25f - h);
    private static bool Near(float a, float b) => Mathf.Abs(a - b) < 0.5f;

    private sealed class Tracked
    {
        public Node2D Body;
        public float Stacks;
        public int Ticks;
    }

    private sealed class YardRun
    {
        public MapDocument Doc;
        public Node2D World, Hazards;
        public CombatMapBuild Build;
        public LavaDragonBehaviour Dragon;
        public LiquidWorld Liquids;
        public LiquidWorld.Basin East, West, Floor;
        public bool Ok => Dragon != null && Liquids != null && East != null && West != null && Floor != null && Dragon.Source >= 0;
        public double Pooled => East.Volume + West.Volume + Floor.Volume;
    }

    private readonly List<string> _problems = new();
    private readonly List<Tracked> _tracked = new();
    private int _checks;
    private string _shots;
    private bool _dbg;

    public override async void _Ready()
    {
        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--shots=")) _shots = arg["--shots=".Length..].Trim('"');
            if (arg == "--dbg") _dbg = true;
        }
        if (DisplayServer.GetName() == "headless") _shots = null;
        InputDefaults.Ensure();
        CueBus.Raised += OnCue;
        if (_shots != null)
        {
            try { await Shots(); }
            catch (Exception e) { _problems.Add("liquid shots threw: " + e); }
            Finish("LiquidCheck (shots)");
            return;
        }
        try
        {
            await ProbeYard();
            await ProbeContacts();
            await ProbeFight();
        }
        catch (Exception e)
        {
            _problems.Add("liquid check threw: " + e);
        }
        Finish("LiquidCheck");
    }

    private void Finish(string name)
    {
        CueBus.Raised -= OnCue;
        foreach (string problem in _problems) GD.Print("FAIL  " + problem);
        GD.Print(_problems.Count == 0 ? $"{name}: OK ({_checks} checks)" : $"{name}: {_problems.Count} problem(s) in {_checks} checks");
        GetTree().Quit(_problems.Count == 0 ? 0 : 1);
    }

    private void Expect(bool ok, string what)
    {
        _checks++;
        if (!ok) _problems.Add(what);
    }

    private void OnCue(Cue cue)
    {
        if (cue.Owner != CueOwners.Hazard || cue.Action != "tick" || cue.Tag != "lava") return;
        foreach (Tracked t in _tracked)
            if (GodotObject.IsInstanceValid(t.Body) && t.Body.GlobalPosition.DistanceSquaredTo(cue.Position) < 1f)
            {
                t.Stacks += cue.Magnitude;
                t.Ticks++;
            }
    }

    private Tracked Track(Node2D body)
    {
        var t = new Tracked { Body = body };
        _tracked.Add(t);
        return t;
    }

    private async Task Ticks(int count)
    {
        for (int i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }

    private float Tick => (float)GetPhysicsProcessDeltaTime();
    private int TicksFor(float seconds) => Mathf.Max(1, Mathf.RoundToInt(seconds / Tick));

    private async Task<bool> Until(Func<bool> done, int maxTicks)
    {
        for (int i = 0; i < maxTicks; i++)
        {
            if (done()) return true;
            await Ticks(1);
        }
        return done();
    }

    private static T FindIn<T>(Node root) where T : class
    {
        if (root is T hit) return hit;
        foreach (Node child in root.GetChildren())
            if (FindIn<T>(child) is T found) return found;
        return null;
    }

    // ── The yard ─────────────────────────────────────────────────────────────────────────────

    private async Task<YardRun> BuildYard(string seed, int level = 1)
    {
        var run = new YardRun { World = new Node2D { Name = "World" }, Hazards = new Node2D { Name = "Hazards" } };
        AddChild(run.World);
        AddChild(run.Hazards);
        run.Doc = CombatMapCatalog.LoadDocument(ProjectSettings.GlobalizePath(Yard));
        if (run.Doc == null) return run;
        MapDocument play = RuleResolver.ForPlay(run.Doc, new DetRandom("liquids:" + seed), out _, nodeLevel: level);
        run.Build = CombatMapRuntime.Build(play, run.World, run.Hazards, new MapFight(level, new DetRandom("liquids:" + seed + ":fight")));
        await Ticks(2);
        run.Dragon = FindIn<LavaDragonBehaviour>(run.World);
        run.Liquids = run.Dragon?.Liquids;
        run.East = run.Liquids?.BasinNamed("east_channel");
        run.West = run.Liquids?.BasinNamed("west_channel");
        run.Floor = run.Liquids?.BasinNamed("lower_floor");
        return run;
    }

    private async Task Strike(YardRun run)
    {
        _tracked.Clear();
        run.World.QueueFree();
        run.Hazards.QueueFree();
        await Ticks(3);
    }

    /// <summary>Stepped by this check, not by the physics tick, and with no fight clock to wait for.</summary>
    private static void ByHand(LiquidWorld w)
    {
        w.SetPhysicsProcess(false);
        w.Running = null;
    }

    private static int RunningOver(LiquidWorld w, int run, float x0, float x1, float maxY)
    {
        int n = 0;
        foreach (LiquidDrop d in w.Drops)
            if (d.Run == run && d.P.X > x0 && d.P.X < x1 && d.P.Y <= maxY) n++;
        return n;
    }

    /// <summary>When the state is hashed: 5, 15 and 20 s into the pour, all before the lower floor is capped (22.9 s),
    /// where the fill's loop ends (1500 was past it once the yard held less lava: its hash was never taken).</summary>
    private static readonly int[] HashSteps = { 300, 900, 1200 };

    private async Task ProbeYard()
    {
        YardRun run = await BuildYard("a");
        Expect(run.Ok, "yard: the Hollow Yard builds its liquids — the dragon's jaws a source; east_channel, west_channel and lower_floor its basins");
        if (!run.Ok)
        {
            await Strike(run);
            return;
        }
        LiquidWorld w = run.Liquids;
        LiquidWorld.Basin east = run.East, west = run.West, floor = run.Floor;
        Expect(Near(east.Spec.X0, M(27f)) && Near(east.Spec.X1, M(34f)) && Near(east.Spec.BedY, H(-4f)) && Near(east.Spec.RimY, H(0f))
               && Mathf.Abs(east.Capacity - 28f) < 0.01f,
            $"yard: the east channel is x 27–34 m from h −4 to h 0, 28 m² ({east.Capacity:0.00} m²)");
        Expect(Near(west.Spec.X0, M(8f)) && Near(west.Spec.X1, M(11f)) && Mathf.Abs(west.Capacity - 12f) < 0.01f,
            $"yard: the west channel is x 8–11 m, 12 m² ({west.Capacity:0.00} m²)");
        Expect(floor.Covers.Length == 2 && Near(floor.Spec.BedY, H(0f)) && Near(floor.Spec.RimY, H(0.6f))
               && east.SpillTo >= 0 && w.Basins[east.SpillTo] == west && east.Spec.SpillSide < 0,
            "yard: the lower floor lies over both channels with its cap 0.6 m over h 0, and the east channel spills west into the west one");
        Expect(w.DropCount == 0 && run.Pooled == 0 && !w.SourceOn(run.Dragon.Source),
            "yard: it starts dry, the jaws shut (so the reach model is unchanged)");
        // Nothing of the ground stands in the lower floor's sheet between its banks (the owner, 2026-12-13: "地上似乎有什么东西
        // 会挡住岩浆的流动（当岩浆很高的时候）": the tree stood on a mound of two ground cells, a metre high in a pool 0.6 m deep).
        var dry = new List<int>();
        float inPool = (floor.Spec.BedY + floor.Spec.RimY) * 0.5f;
        for (float x = floor.Spec.X0 + M(0.5f); x < floor.Spec.X1; x += M(1f))
            if (w.Terrain.At(x, inPool)) dry.Add(Mathf.FloorToInt(x / M(1f)));
        Expect(dry.Count == 0,
            $"yard: no ground stands in the lower floor's pool: at its cap it is one sheet from bank to bank ({dry.Count} dry cells, at x {string.Join(", ", dry)} m)");

        int liquid = w.LiquidIndex(Lava);
        ByHand(w);
        w.SetSourceOn(run.Dragon.Source, true);
        float tEast = -1f, tWest = -1f, tFloor = -1f, westEarly = 0f, floorEarly = 0f, spillRise = 0f;
        float lavaRadius = M(w.NumbersOf(liquid).Sim.ParticleRadiusM);
        int spill = 0, step = 0, hashed = 0;
        var hashes = new ulong[HashSteps.Length];
        double worst = 0;
        long bytes = 0, cost = 0, slowest = 0;
        int costed = 0;
        for (; step < 60 * 60 && tFloor < 0f; step++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            long start = Stopwatch.GetTimestamp();
            w.Step(Dt);
            long took = Stopwatch.GetTimestamp() - start;
            long made = GC.GetAllocatedBytesForCurrentThread() - before;
            if (step >= 180)
            {
                bytes += made;
                cost += took;
                slowest = Math.Max(slowest, took);
                costed++;
            }
            float t = (step + 1) * Dt;
            if (tEast < 0f && east.Full) tEast = t;
            if (tWest < 0f && west.Full) tWest = t;
            if (tFloor < 0f && floor.Full) tFloor = t;
            if (tEast < 0f) westEarly = Mathf.Max(westEarly, west.Volume);
            if (tEast < 0f || tWest < 0f) floorEarly = Mathf.Max(floorEarly, floor.Volume);
            if (tEast >= 0f && tWest < 0f)
            {
                spill = Math.Max(spill, RunningOver(w, -1, M(13f), M(25f), H(0f) + 4f));
                // How high the spill's sheet stands over the dais's floor: a step in its way would lift it.
                foreach (LiquidDrop d in w.Drops)
                    if (d.Run == -1 && d.Ground && d.P.X > west.Spec.X1 + M(1f) && d.P.X < east.Spec.X0 - M(1f))
                        spillRise = Mathf.Max(spillRise, H(0f) - (d.P.Y + lavaRadius));
            }
            if ((step + 1) % 60 == 0) worst = Math.Max(worst, Math.Abs(w.LedgerOf(liquid).Error));
            if (hashed < HashSteps.Length && step + 1 == HashSteps[hashed]) hashes[hashed++] = w.StateHash();
        }
        LiquidLedger full = w.LedgerOf(liquid);
        float flow = tFloor > 0f ? (float)(full.Poured / tFloor) : 0f;
        float total = east.Capacity + west.Capacity + floor.Capacity;
        float us = costed > 0 ? (float)(cost * 1e6 / Stopwatch.Frequency / costed) : 0f, usMax = (float)(slowest * 1e6 / Stopwatch.Frequency);
        GD.Print($"LiquidCheck: yard at {flow:0.00} m²/s — east full {tEast:0.0} s, west {tWest:0.0} s, lower floor capped {tFloor:0.0} s; "
                 + $"the spill's sheet at most {Mm(spillRise)} m over the dais; "
                 + $"peak {w.PeakDrops} particles (cap {LiquidWorld.MaxDrops}), {w.Shortcut:0.00} m² past the cap; a step {us:0} µs (slowest {usMax:0} µs); {bytes} bytes made in {costed} steps");
        Expect(tEast > 0f && tWest > tEast && tFloor > tWest,
            $"yard: the east channel fills first ({tEast:0.0} s), then the west ({tWest:0.0} s), then the lower floor to its cap ({tFloor:0.0} s)");
        Expect(westEarly < 0.5f, $"yard: the west channel takes no lava before the east one is full ({westEarly:0.00} m²)");
        Expect(floorEarly <= 0f, $"yard: the lower floor takes none before both channels are full ({floorEarly:0.00} m²)");
        Expect(spill >= 3, $"yard: full, the east channel spills west across the dais as a stream ({spill} particles on the dais at once)");
        Expect(spillRise < M(0.3f),
            $"yard: the spill runs level across the dais, held back by nothing: no step lifts it (its sheet rests {Mm(spillRise)} m over the floor at most)");
        Expect(floor.Full && floor.PoolOn && Near(floor.PoolShape.Size.X, floor.Spec.X1 - floor.Spec.X0) && Near(floor.Spec.X1 - floor.Spec.X0, w.Terrain.WidthPx)
               && Mathf.Abs(floor.PoolShape.Size.Y - M(0.6f)) < 1f,
            $"yard: at the cap the lower floor's pool is one body the map's whole width, 0.6 m deep ({Mm(floor.PoolShape.Size.X)} m by {Mm(floor.PoolShape.Size.Y)} m)");
        if (flow > 0f)
        {
            float eastIdeal = east.Capacity / flow, westIdeal = (east.Capacity + west.Capacity) / flow, floorIdeal = total / flow;
            Expect(tEast >= eastIdeal - 0.2f && tEast <= eastIdeal + 4f, $"yard: the east channel full in {tEast:0.0} s ({eastIdeal:0.0} s of pour, plus the fall)");
            Expect(tWest >= westIdeal - 0.2f && tWest <= westIdeal + 6f, $"yard: the west channel full in {tWest:0.0} s ({westIdeal:0.0} s of pour, plus the spill's run)");
            Expect(tFloor >= floorIdeal - 0.2f && tFloor <= 32f, $"yard: the lower floor flooded in {tFloor:0.0} s — the owner's ~25 s ({floorIdeal:0.0} s of pour)");
        }
        Expect(Math.Abs(full.Error) < 0.01 && worst < 0.01,
            $"yard: volume is conserved while it pours — poured {full.Poured:0.000} = pools {full.InBasins:0.000} + in flight {full.InFlight:0.000} + drained {full.Drained:0.000} + over the cap {full.Lost:0.000} (worst {worst:0.0000} m²)");
        Expect(w.PeakDrops <= LiquidWorld.MaxDrops && LiquidWorld.MaxDrops + AmbiencePeak <= ParticleBudget,
            $"yard: at most {LiquidWorld.MaxDrops} particles alive ({w.PeakDrops}), which with a fight's ambience ({AmbiencePeak}) is inside T40's {ParticleBudget}");
        Expect(w.Shortcut <= full.Poured * 0.05, $"yard: the cap rarely bites at the dragon's flow ({w.Shortcut:0.00} of {full.Poured:0.00} m² went straight to a pool)");
        Expect(bytes == 0, $"yard: a tick makes no garbage (T40 §2) — {bytes} bytes in {costed} steps");
        Expect(us < 1000f, $"yard: a step costs {us:0} µs on average");

        // Struck back: the jaws shut and the pools drain — the lower floor first, then both channels together.
        w.SetSourceOn(run.Dragon.Source, false);
        float tFloorDry = -1f, tDry = -1f;
        bool held = true, level = true;
        for (int k = 0; k < 120 * 60; k++)
        {
            w.Step(Dt);
            float t = (k + 1) * Dt;
            if (floor.Volume > 0f && (!east.Full || !west.Full)) held = false;
            if (tFloorDry < 0f && floor.Volume <= 0f) tFloorDry = t;
            if (tFloorDry >= 0f && east.Volume > 0f && west.Volume > 0f && Mathf.Abs(east.LevelY - west.LevelY) > 2f) level = false;
            if ((k + 1) % 60 == 0) worst = Math.Max(worst, Math.Abs(w.LedgerOf(liquid).Error));
            if (run.Pooled <= 0 && w.DropCount == 0)
            {
                tDry = t;
                break;
            }
        }
        float drain = w.NumbersOf(liquid).Still.DrainM2PerSec, dryIdeal = total / drain;
        GD.Print($"LiquidCheck: drained at {drain} m²/s — the lower floor dry in {tFloorDry:0.0} s, all dry in {tDry:0.0} s");
        Expect(held && tFloorDry > 0f, $"yard: struck back, the lower floor drains first ({tFloorDry:0.0} s), the channels full under it");
        Expect(level, "yard: then the two channels fall together, level with each other");
        Expect(tDry > 0f && Mathf.Abs(tDry - dryIdeal) < dryIdeal * 0.1f + 2f, $"yard: dry in {tDry:0.0} s ({total:0.0} m² at {drain} m²/s is {dryIdeal:0.0} s)");
        LiquidLedger end = w.LedgerOf(liquid);
        float particle = w.NumbersOf(liquid).Sim.ParticleAreaM2;
        Expect(Math.Abs(end.Error) < 0.01 && worst < 0.01 && end.InBasins <= 1e-4 && end.InFlight < particle,
            $"yard: and conserved to the end — poured {end.Poured:0.000} = drained {end.Drained:0.000} + over the cap {end.Lost:0.000}"
            + $" + less than a particle left in the jaws {end.InFlight:0.000} (worst {worst:0.0000} m²)");
        await Strike(run);

        // The same seed twice: the same run to the bit; another seed, another run.
        ulong[] again = await Hashes("a"), other = await Hashes("b");
        bool same = true;
        for (int i = 0; i < HashSteps.Length; i++) same &= hashes[i] == again[i] && hashes[i] != 0;
        Expect(hashed == HashSteps.Length, $"yard: every hash was taken before the floor was capped ({hashed} of {HashSteps.Length}: the last at {HashSteps[^1] * Dt:0} s, capped at {tFloor:0.0} s)");
        Expect(same, $"yard: the same seed runs the same twice (hashes at 5, 15, 20 s: {string.Join(", ", hashes)} / {string.Join(", ", again)})");
        Expect(other[0] != hashes[0], "yard: another seed scatters the particles otherwise (the hash sees them)");
    }

    private async Task<ulong[]> Hashes(string seed)
    {
        var hashes = new ulong[HashSteps.Length];
        YardRun run = await BuildYard(seed);
        if (run.Ok)
        {
            ByHand(run.Liquids);
            run.Liquids.SetSourceOn(run.Dragon.Source, true);
            for (int step = 1, k = 0; k < HashSteps.Length; step++)
            {
                run.Liquids.Step(Dt);
                if (step == HashSteps[k]) hashes[k++] = run.Liquids.StateHash();
            }
        }
        await Strike(run);
        return hashes;
    }

    // ── Bodies ───────────────────────────────────────────────────────────────────────────────

    private static StaticBody2D Box(Node parent, Rect2 rect)
    {
        var body = new StaticBody2D { Position = rect.GetCenter(), CollisionLayer = 0, CollisionMask = 0 };
        body.SetCollisionLayerValue(Units.LayerGround, true);
        body.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = rect.Size } });
        parent.AddChild(body);
        return body;
    }

    private static CharacterController Fighter(Node parent, float xM, float floorY)
    {
        var body = ResourceLoader.Load<PackedScene>(PlayerScene).Instantiate<CharacterController>();
        parent.AddChild(body);
        var at = new Vector2(M(xM), floorY - M(1.1f));
        body.GlobalPosition = at;
        body.SetSpawnPoint(at);
        body.Invincible = true;
        return body;
    }

    /// <summary>A stage of its own, 44 × 20 m: a pit along its bottom (a pool 1.5 m deep), four ledges 9 m down that
    /// the liquid passes through, a full stream, one a tenth as thick and a sideways jet — and a fighter under each, one
    /// under none, one in the pool, a crab in the pool and the soul.</summary>
    private async Task ProbeContacts()
    {
        var stage = new Node2D { Name = "Stage" };
        AddChild(stage);
        const int Cols = 44, Rows = 20;
        var terrain = new LiquidTerrain(Cols, Rows, M(1f));
        for (int x = 0; x < Cols; x++) terrain.Set(x, Rows - 1, true);
        var pit = new LiquidBasinSpec { Id = "pit", X0 = 0f, X1 = M(Cols), BedY = M(Rows - 1), RimY = M(Rows - 7) };
        var w = new LiquidWorld(terrain, new[] { pit }, new DetRandom("liquids:contacts"), "LiquidCheck");
        stage.AddChild(w);
        float bottom = M(Rows - 1), ledge = M(9f);
        Box(stage, new Rect2(0f, bottom, M(Cols), M(1f)));
        foreach (float x in new[] { 6f, 14f, 22f, 30f }) Box(stage, new Rect2(M(x - 1.5f), ledge, M(3f), M(0.5f)));
        LiquidNumbers n = w.NumbersOf(w.LiquidIndex(Lava));
        int full = w.AddSource(Lava, new Vector2(M(6f), M(1f)), Vector2.Zero, 3f);
        int thin = w.AddSource(Lava, new Vector2(M(14f), M(1f)), Vector2.Zero, 0.3f);
        int jet = w.AddSource(Lava, new Vector2(M(19.5f), M(7.2f)), new Vector2(M(12f), 0f), 3f);
        Expect(w.Fill("pit", Cols * 1.5f), "contacts: a basin can be poured into straight");
        CharacterController a = Fighter(stage, 6f, ledge), b = Fighter(stage, 14f, ledge), e = Fighter(stage, 22f, ledge), c = Fighter(stage, 30f, ledge);
        CharacterController d = Fighter(stage, 41f, bottom);
        var crab = ResourceLoader.Load<PackedScene>("res://Scenes/Foes/CrabFoe.tscn").Instantiate<CrabFoe>();
        crab.Rng = new RandomNumberGenerator { Seed = 3 };
        stage.AddChild(crab);
        crab.GlobalPosition = new Vector2(M(37f), bottom - M(0.7f));
        crab.Init(1);
        var soul = ResourceLoader.Load<PackedScene>("res://Scenes/Foes/SoulFoe.tscn").Instantiate<SoulFoe>();
        soul.Rng = new RandomNumberGenerator { Seed = 7 };
        stage.AddChild(soul);
        soul.GlobalPosition = new Vector2(M(34f), bottom - M(1f));
        soul.Init(1);
        Tracked ta = Track(a), tb = Track(b), tc = Track(c), td = Track(d), tCrab = Track(crab), tSoul = Track(soul);
        await Ticks(TicksFor(0.5f));
        Expect(w.Touches(a) && w.Touches(d) && w.Touches(crab) && !w.Touches(soul),
            "contacts: a fighter and a foe are bodies the liquid touches; the soul, which feels nothing of the map, is not");

        w.SetSourceOn(full, true);
        w.SetSourceOn(thin, true);
        w.SetSourceOn(jet, true);
        await Ticks(TicksFor(1.2f));                         // the streams reach the bodies
        foreach (Tracked t in _tracked)
        {
            t.Stacks = 0f;
            t.Ticks = 0;
        }
        const float Window = 3f;
        Vector2 carryA = Vector2.Zero;
        float carryE = 0f, carryC = 0f;
        bool inPool = false;
        for (int i = 0, ticks = TicksFor(Window); i < ticks; i++)
        {
            await Ticks(1);
            Vector2 va = a.ContinuousExternalVelocityOf(Carry);
            if (va.Y > carryA.Y) carryA = va;
            carryE = Mathf.Max(carryE, e.ContinuousExternalVelocityOf(Carry).X);
            carryC = Mathf.Max(carryC, c.ContinuousExternalVelocityOf(Carry).Length());
            inPool |= w.BasinNamed("pit").Pool?.GetOverlappingBodies().Contains(d) == true;
        }
        float stream = n.Flood.FireStack / n.Flood.TickSec, pool = n.Still.FireStack / n.Still.TickSec;
        float ra = ta.Stacks / Window, rb = tb.Stacks / Window, rc = tc.Stacks / Window, rd = td.Stacks / Window;
        GD.Print($"LiquidCheck: fire stacks a second — full stream {ra:0.0}, a tenth as thick {rb:0.0}, beside {rc:0.0}, in the pool {rd:0.0}; "
                 + $"carried {Mm(carryA.Y)} m/s down in the stream, {Mm(carryE)} m/s east in the jet");
        Expect(Mathf.Abs(ra - stream) <= stream * 0.15f, $"contacts: a body in the full stream burns at the stream's full rate ({ra:0.0} stacks/s of {stream:0})");
        Expect(rb > stream * 0.03f && rb < stream * 0.5f, $"contacts: in a stream a tenth as thick, in proportion to the particles on it ({rb:0.0} stacks/s)");
        Expect(rc == 0f, $"contacts: a body beside the streams does not burn ({rc:0.0} stacks/s)");
        Expect(Mathf.Abs(rd - pool) <= pool * 0.15f, $"contacts: a body in a pool burns at the pool's rate ({rd:0.0} stacks/s of {pool:0})");
        Expect(inPool, "contacts: a body in a pool is inside the pool's soft volume (it wades)");
        Expect(tCrab.Ticks > 0, $"contacts: a foe in the pool burns too ({tCrab.Ticks} ticks)");
        Expect(tSoul.Ticks == 0, $"contacts: the soul does not ({tSoul.Ticks} ticks)");
        float carryMax = M(n.Flood.CarryMaxMps);
        Expect(carryA.Y > M(1f) && carryA.Length() <= carryMax + 0.5f,
            $"contacts: a stream carries its body along — down ({Mm(carryA.Y)} m/s, at most {n.Flood.CarryMaxMps} m/s)");
        Expect(carryE > M(1f), $"contacts: a jet carries its body its way ({Mm(carryE)} m/s east)");
        Expect(carryC == 0f, "contacts: a body beside the streams is not carried");

        w.SetSourceOn(full, false);
        w.SetSourceOn(thin, false);
        w.SetSourceOn(jet, false);
        await Ticks(TicksFor(1.5f));
        ta.Ticks = 0;
        await Ticks(TicksFor(0.6f));
        Expect(a.ContinuousExternalVelocityOf(Carry) == Vector2.Zero && e.ContinuousExternalVelocityOf(Carry) == Vector2.Zero && ta.Ticks == 0,
            "contacts: the stream gone, its burn stops and its carry is cleared");
        _tracked.Clear();
        stage.QueueFree();
        await Ticks(3);
    }

    // ── The fight ────────────────────────────────────────────────────────────────────────────

    /// <summary>The yard as a fight builds it, on the physics tick: nothing before the fight's clock, the pour at the
    /// tail's rightmost, the east channel filling, the spill carrying a fighter on the dais west, and struck back, the
    /// jaws shut and the pools draining.</summary>
    private async Task ProbeFight()
    {
        int tps = Engine.PhysicsTicksPerSecond;
        double scale = Engine.TimeScale;
        YardRun run = await BuildYard("fight");
        try
        {
            Engine.PhysicsTicksPerSecond = tps * SpeedUp;
            Engine.TimeScale = SpeedUp;
            Expect(run.Ok, "fight: the yard builds its liquids");
            if (!run.Ok) return;
            LiquidWorld w = run.Liquids;
            LavaDragonBehaviour dragon = run.Dragon;
            CharacterController f = Fighter(run.World, 23f, H(0f));
            await Ticks(TicksFor(1.5f));
            Expect(w.DropCount == 0 && !w.SourceOn(dragon.Source), "fight: before the fight's clock runs the jaws pour nothing");
            run.Build.Motion.Start();
            float tail = dragon.Steps * dragon.StepSec;
            bool poured = await Until(() => w.SourceOn(dragon.Source), TicksFor(tail + 2f));
            Expect(poured && dragon.Pouring, $"fight: the dragon pours once its tail reaches its rightmost ({tail} s into the fight)");
            bool east = await Until(() => run.East.Full, TicksFor(20f));
            Expect(east && w.DropCount > 0, $"fight: on the physics tick the east channel fills ({run.East.Volume:0.0} of {run.East.Capacity} m²)");
            float carried = 0f;
            await Until(() =>
            {
                if (GodotObject.IsInstanceValid(f)) carried = Mathf.Min(carried, f.ContinuousExternalVelocityOf(Carry).X);
                return carried < -M(1f);
            }, TicksFor(6f));
            Expect(carried < -M(1f), $"fight: the spill carries a fighter on the dais west ({Mm(-carried)} m/s)");

            double drained = w.LedgerOf(0).Drained;
            dragon.Targets[0].TakeHit(new HitInfo(10f), dragon.Hub + new Vector2(M(2f), 0f));
            await Ticks(TicksFor(0.8f));
            double fell = w.LedgerOf(0).Drained - drained;
            Expect(!dragon.Pouring && !w.SourceOn(dragon.Source) && fell > 0.5,
                $"fight: struck back off its rightmost the jaws shut and the pools drain ({fell:0.00} m² in 0.8 s)");
        }
        finally
        {
            Engine.PhysicsTicksPerSecond = tps;
            Engine.TimeScale = scale;
            await Strike(run);
        }
    }

    // ── Pictures ─────────────────────────────────────────────────────────────────────────────

    /// <summary>The yard played at twice the speed, the whole of it in view: its telling moments as pictures, and a
    /// frame every half second for a GIF. Once the lower floor is flooded the tail is struck back to its leftmost and
    /// held there, so that it drains.</summary>
    private async Task Shots()
    {
        Directory.CreateDirectory(_shots);
        if (Fableland.Debug.DebugManager.Instance is { } debug) debug.Visible = false;     // its DBG button is not the yard's
        string frames = Path.Combine(_shots, "frames");
        Directory.CreateDirectory(frames);
        var camera = new Camera2D();
        AddChild(camera);
        camera.MakeCurrent();
        YardRun run = await BuildYard("shots", 3);
        if (!run.Ok)
        {
            _problems.Add("shots: the yard has no liquids");
            return;
        }
        if (!string.IsNullOrEmpty(run.Doc.Canvas?.Color)) RenderingServer.SetDefaultClearColor(new Color(run.Doc.Canvas.Color));
        Vector2 size = new(run.Build.WidthPx, run.Build.HeightPx);
        run.Build.AnchorParallax(run.Build.CharacterSpawns.Count > 0 ? run.Build.CharacterSpawns[0] : size / 2f);
        Vector2 view = GetViewportRect().Size;
        float fit = Mathf.Min(view.X / size.X, view.Y / size.Y) * 0.98f;
        camera.Zoom = new Vector2(fit, fit);
        camera.GlobalPosition = size / 2f;
        camera.MakeCurrent();
        Engine.PhysicsTicksPerSecond *= 2;
        Engine.TimeScale = 2;
        LiquidWorld w = run.Liquids;
        LavaDragonBehaviour dragon = run.Dragon;
        run.Build.Motion.Start();
        if (_dbg) AddChild(new Fableland.Debug.CollisionOverlay { Name = "DbgCollisionOverlay" });

        async Task Close(string name, float xM, float hM)
        {
            camera.Zoom = Vector2.One;                              // a metre is 64 px: twice the game's
            camera.GlobalPosition = new Vector2(M(xM), H(hM));
            await Save(Path.Combine(_shots, name + ".png"), size, 0, whole: false);
            camera.Zoom = new Vector2(fit, fit);
            camera.GlobalPosition = size / 2f;
        }

        var taken = new HashSet<string>();
        int frame = 0, tick = 0;
        float pourAt = -1f, fullAt = -1f, floodAt = -1f, lastBlow = -10f;
        const int FrameTicks = 30;                                  // half a second of the fight
        while (tick < 60 * 120)
        {
            await Ticks(1);
            tick++;
            float t = tick / 60f;
            if (pourAt < 0f && w.SourceOn(dragon.Source)) pourAt = t;
            if (fullAt < 0f && run.East.Full) fullAt = t;
            if (floodAt < 0f && run.Floor.Volume >= run.Floor.Capacity * 0.98f) floodAt = t;
            if (floodAt > 0f && dragon.Step > 0 && t - lastBlow > dragon.HitGapSec + 0.05f)
            {
                dragon.Targets[0].TakeHit(new HitInfo(10f), dragon.Hub + new Vector2(M(2f), 0f));   // held at its leftmost
                lastBlow = t;
            }
            string moment = null;
            if (t >= 7.5f && !taken.Contains("0_dry")) moment = "0_dry";      // the plants grown, the jaws still shut
            else if (pourAt > 0f && t >= pourAt + 1f && !taken.Contains("1_pour")) moment = "1_pour";
            else if (run.East.Volume >= run.East.Capacity * 0.5f && !taken.Contains("2_east_half")) moment = "2_east_half";
            else if (fullAt > 0f && t >= fullAt + 2.5f && !taken.Contains("3_spill")) moment = "3_spill";
            else if (floodAt > 0f && !taken.Contains("4_flooded")) moment = "4_flooded";
            else if (floodAt > 0f && t >= floodAt + 12f && !taken.Contains("5_draining")) moment = "5_draining";
            else if (floodAt > 0f && t >= floodAt + 30f && !taken.Contains("6_drained_more")) moment = "6_drained_more";
            if (moment != null)
            {
                taken.Add(moment);
                await Save(Path.Combine(_shots, moment + ".png"), size, 0);
                if (moment == "0_dry")
                {
                    await Close("0_tree_foot", 19f, 3f);
                    await Close("0_west_base", 7f, 0.5f);
                    await Close("0_east_base", 35f, 0.5f);
                }
                if (moment == "4_flooded")
                {
                    await Close("4_flooded_dais", 19f, 3f);
                    await Close("4_flooded_west", 7f, 0.5f);
                }
                if (moment == "3_spill")
                {
                    camera.Zoom = Units.ViewZoomVector;
                    camera.GlobalPosition = new Vector2(M(22f), H(2f));
                    await Save(Path.Combine(_shots, "3_spill_close.png"), new Vector2(view.X, view.Y) / Units.ViewZoom, 0, whole: false);
                    camera.Zoom = new Vector2(fit, fit);
                    camera.GlobalPosition = size / 2f;
                }
            }
            if (t >= 7f && tick % FrameTicks == 0) await Save(Path.Combine(frames, $"f{frame++:000}.jpg"), size, 720);
            if (floodAt > 0f && t > floodAt + 8f && run.Pooled <= 0 && w.DropCount == 0) break;
        }
        GD.Print($"LiquidCheck: shots — pour at {pourAt:0.0} s, east full {fullAt:0.0} s, flooded {floodAt:0.0} s; {frame} frames in {frames}");
        Engine.PhysicsTicksPerSecond /= 2;
        Engine.TimeScale = 1;
        await Strike(run);
    }

    /// <summary>The viewport's picture, cut to the map (or whole) and, if <paramref name="width"/> &gt; 0, made that wide.</summary>
    private async Task Save(string file, Vector2 mapSize, int width, bool whole = true)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        Image image = GetViewport().GetTexture().GetImage();
        if (whole)
        {
            // The camera fits the map to the viewport's own size (the project's, under its stretch); the picture is
            // the window's pixels, so the cut is scaled from one to the other.
            Vector2 view = GetViewportRect().Size;
            float fit = Mathf.Min(view.X / mapSize.X, view.Y / mapSize.Y) * 0.98f, k = image.GetWidth() / view.X;
            Vector2 shown = mapSize * fit * k, corner = (new Vector2(image.GetWidth(), image.GetHeight()) - shown) / 2f;
            image = image.GetRegion(new Rect2I((int)corner.X, (int)corner.Y, (int)shown.X, (int)shown.Y));
        }
        if (width > 0) image.Resize(width, Mathf.RoundToInt(image.GetHeight() * (width / (float)image.GetWidth())), Image.Interpolation.Bilinear);
        if (file.EndsWith(".jpg")) image.SaveJpg(file, 0.85f);
        else image.SavePng(file);
    }
}
