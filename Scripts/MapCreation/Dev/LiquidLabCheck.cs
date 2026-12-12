namespace Fableland.MapCreation.Dev;

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Fableland.Data;
using Fableland.Liquids;
using Fableland.Map;
using Fableland.MapCreation.Data;
using Fableland.MapCreation.Runtime;
using Fableland.Presentation.Liquids;

/// <summary>
/// The Liquid Lab's check (Liquids.gdd §12, v0.20) — every liquid, still and flowing, on the lab map
/// (`Maps/Dev/liquid_lab.json`), headless:
///
///     Godot --headless --path . res://Scenes/Liquids/LiquidLabCheck.tscn      # exit 0 = clean
///
/// • the files: Water and Swamp do nothing to a body, Acid gives 2 Toxic stacks every 0.25 s in a pool and in a
///   full stream, Lava its fire; the shaders of the shared surface and of the generated sea compile, and every
///   Vanilla Kingdom sky plate asks for the generated sea with its horizon and its sun;
/// • the lab: its basins start wet and keep that much, its spouts run on their clocks, the tank runs over into the
///   full pool for ever (flowing water), volume is conserved, the pools' surfaces are told to the view, and a
///   stream that falls into a pool or a body that crosses its surface is a splash the view shows as a ring;
/// • bodies: a fighter in water (a basin's pool, and a soft volume drawn as a liquid) swims and takes nothing; in
///   acid it is Toxic — 2 stacks a quarter second, never over 16 — and so is a foe; the soul is not; out of the
///   acid the stacks leave as damage.
/// The yard's own measurements (times, conservation under load, the particle cap) stay in <c>LiquidCheck</c>.
/// </summary>
public partial class LiquidLabCheck : Node2D
{
    private const string PlayerScene = "res://Scenes/Pomegraknight.tscn";
    private const int SpeedUp = 4;

    private readonly List<string> _problems = new();
    private int _checks;
    private readonly Dictionary<ulong, (float Sum, int Ticks)> _acid = new();
    private int _waterCues;

    private static float M(float metres) => LiquidLab.M(metres);
    private static float H(float h) => LiquidLab.H(h);

    private sealed class Lab
    {
        public Node2D World, Hazards;
        public CombatMapBuild Build;
        public LiquidWorld Liquids;
        public LiquidView View;
        public LiquidWorld.Basin Pool, Tank, Vat, Forge;
        public SpoutBehaviour TankSpout, VatSpout, ForgeSpout;
        public StillLiquid Mire, Cistern;
        public bool Ok => Liquids != null && View != null && Pool != null && Tank != null && Vat != null && Forge != null
                          && TankSpout != null && VatSpout != null && ForgeSpout != null && Mire != null && Cistern != null;
    }

    public override async void _Ready()
    {
        InputDefaults.Ensure();
        CueBus.Raised += OnCue;
        int tps = Engine.PhysicsTicksPerSecond;
        double scale = Engine.TimeScale;
        try
        {
            await Ticks(1);                                  // every stage starts at the same point of a tick
            ProbeFiles();
            ProbeShaders();
            Engine.PhysicsTicksPerSecond = tps * SpeedUp;
            Engine.TimeScale = SpeedUp;
            await ProbeLab();
            await ProbeBodies();
        }
        catch (Exception e) { _problems.Add("the check threw: " + e); }
        finally
        {
            Engine.PhysicsTicksPerSecond = tps;
            Engine.TimeScale = scale;
            CueBus.Raised -= OnCue;
        }
        foreach (string problem in _problems) GD.Print("FAIL  " + problem);
        GD.Print(_problems.Count == 0 ? $"LiquidLabCheck: OK ({_checks} checks)" : $"LiquidLabCheck: {_problems.Count} problem(s) in {_checks} checks");
        GetTree().Quit(_problems.Count == 0 ? 0 : 1);
    }

    private void Expect(bool ok, string what)
    {
        _checks++;
        if (!ok) _problems.Add(what);
    }

    /// <summary>A liquid's hazard ticks, by the body they landed on: acid's stacks, and that water raises none.</summary>
    private void OnCue(Cue cue)
    {
        if (cue.Owner != CueOwners.Hazard || cue.Action != "tick") return;
        if (cue.Tag == "water" || cue.Tag == "swamp") _waterCues++;
        if (cue.Tag != "acid") return;
        foreach (Node node in GetTree().GetNodesInGroup(CombatTargets.PlayerGroup)) Count(node, cue);
        foreach (Node node in GetTree().GetNodesInGroup(CombatTargets.EnemyGroup)) Count(node, cue);
    }

    private void Count(Node node, Cue cue)
    {
        if (node is not Node2D body || body.GlobalPosition.DistanceSquaredTo(cue.Position) >= 1f) return;
        _acid.TryGetValue(body.GetInstanceId(), out (float Sum, int Ticks) seen);
        _acid[body.GetInstanceId()] = (seen.Sum + cue.Magnitude, seen.Ticks + 1);
    }

    private (float Sum, int Ticks) AcidOn(Node2D body) => _acid.TryGetValue(body.GetInstanceId(), out var seen) ? seen : (0f, 0);

    private async Task Ticks(int count)
    {
        for (int i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }

    /// <summary>Presentation runs on process frames (caveat v0.12.21): wait for some before reading a view.</summary>
    private async Task Frames(int count)
    {
        for (int i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private static int TicksFor(float seconds) => Mathf.Max(1, Mathf.RoundToInt(seconds * 60f));

    private async Task<bool> Until(Func<bool> done, float seconds)
    {
        for (int i = 0, max = TicksFor(seconds); i < max; i++)
        {
            if (done()) return true;
            await Ticks(1);
        }
        return done();
    }

    private static T FindIn<T>(Node root, Func<T, bool> which = null) where T : class
    {
        if (root is T hit && (which == null || which(hit))) return hit;
        foreach (Node child in root.GetChildren())
            if (FindIn(child, which) is T found) return found;
        return null;
    }

    // ── The files and the shaders ────────────────────────────────────────────────────────────

    private void ProbeFiles()
    {
        LiquidNumbers Load(string id)
        {
            try { return Balance.Load<LiquidNumbers>(LiquidNumbers.PathOf(id)); }
            catch (Exception e)
            {
                _problems.Add($"files: {id} does not read: {e.Message}");
                return null;
            }
        }
        LiquidNumbers water = Load(LiquidNumbers.WaterId), swamp = Load(LiquidNumbers.SwampId), acid = Load(LiquidNumbers.AcidId), lava = Load(LiquidNumbers.LavaId);
        Expect(water != null && swamp != null && acid != null && lava != null, "files: Water, Swamp, Acid and Lava each read as a liquid");
        if (water == null || swamp == null || acid == null || lava == null) return;
        foreach ((string id, LiquidNumbers n) in new[] { ("Water", water), ("Swamp", swamp) })
            Expect(n.Flood.FireStack == 0f && n.Flood.ToxicStack == 0f && n.Flood.Damage == 0f && n.Still.FireStack == 0f && n.Still.ToxicStack == 0f
                   && n.Still.Damage == 0f && n.Still.DrainM2PerSec == 0f,
                $"files: {id} does nothing to a body, moving or still, and stays where it lies (no stacks, no damage, drain 0)");
        Expect(acid.Still.ToxicStack == 2f && acid.Still.TickSec == 0.25f && acid.Flood.ToxicStack == 2f && acid.Flood.TickSec == 0.25f
               && acid.Still.FireStack == 0f && acid.Flood.FireStack == 0f,
            "files: Acid gives 2 Toxic stacks every 0.25 s, in its pool and in its full stream, and no fire (the owner's numbers)");
        Expect(lava.Still.FireStack == 30f && lava.Flood.FireStack == 30f && lava.Still.ToxicStack == 0f && lava.Flood.ToxicStack == 0f,
            "files: Lava keeps its fire (30 stacks a tick) and has no poison");
        Expect(water.Look.ClearShare > 0.4f && lava.Look.ClearShare == 0f && acid.Look.BubbleShare > 0.5f && lava.Look.BubbleShare == 0f
               && swamp.Look.ClearShare < water.Look.ClearShare && water.Look.CausticShare > 0f,
            "files: the looks differ where they should — water clear with a net of light, swamp murky, acid bubbling, lava neither clear nor bubbling");
        var registered = new HashSet<string>();
        foreach (BalanceEntry entry in BalanceRegistry.Liquids) registered.Add(entry.Id);
        Expect(registered.SetEquals(new[] { "Lava", "Water", "Swamp", "Acid" }), $"files: the registry lists the four liquids ({string.Join(", ", registered)})");
    }

    private void ProbeShaders()
    {
        List<string> surface = LiquidSurface.SelfTest();
        Expect(surface.Count == 0, "shaders: the shared surface's two passes compile and declare their pools, rings and clock" + (surface.Count > 0 ? ": " + string.Join("; ", surface) : ""));
        List<string> water = WaterFx.SelfTest();
        Expect(water.Count == 0, "shaders: every water effect compiles and every tile's settings are its kind's" + (water.Count > 0 ? ": " + string.Join("; ", water) : ""));
        Expect(WaterFx.Kinds.ContainsKey(WaterFx.Ocean), "shaders: the generated sea is a water effect");
        foreach (string id in new[] { "deco.vks_sky", "deco.vkt_sky", "deco.vkh_sky", "deco.vko_sky", "deco.vkg_sky", "deco.vkc_sea" })
        {
            bool ok = TileRegistry.TryGet(id, out TileDef def) && def.Props != null && def.Props.TryGetValue(TileProps.WaterFx, out string spec)
                      && WaterFx.Parse(spec, out Dictionary<string, string> args) == WaterFx.Ocean
                      && Share(args, "top", 0f, 0.6f) && Share(args, "sun", 0.5f, 0.9f);
            Expect(ok, $"shaders: {id} asks for the generated sea, with its horizon and the sun's place across it");
        }
    }

    private static bool Share(Dictionary<string, string> args, string key, float lo, float hi) =>
        args.TryGetValue(key, out string text)
        && float.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) && v >= lo && v <= hi;

    // ── The lab ──────────────────────────────────────────────────────────────────────────────

    private async Task<Lab> BuildLab(string seed)
    {
        var lab = new Lab { World = new Node2D { Name = "World" }, Hazards = new Node2D { Name = "Hazards" } };
        AddChild(lab.World);
        AddChild(lab.Hazards);
        MapDocument doc = CombatMapCatalog.LoadDocument(ProjectSettings.GlobalizePath(LiquidLab.Map));
        if (doc == null) return lab;
        lab.Build = CombatMapRuntime.Build(doc, lab.World, lab.Hazards, new MapFight(1, new DetRandom("lab:" + seed)));
        await Ticks(3);
        lab.Liquids = FindIn<LiquidWorld>(lab.World);
        lab.View = FindIn<LiquidView>(lab.World);
        lab.Pool = lab.Liquids?.BasinNamed("pool");
        lab.Tank = lab.Liquids?.BasinNamed("tank");
        lab.Vat = lab.Liquids?.BasinNamed("vat");
        lab.Forge = lab.Liquids?.BasinNamed("forge");
        lab.TankSpout = FindIn<SpoutBehaviour>(lab.World, s => s.ObjectId == "tank_spout");
        lab.VatSpout = FindIn<SpoutBehaviour>(lab.World, s => s.ObjectId == "vat_spout");
        lab.ForgeSpout = FindIn<SpoutBehaviour>(lab.World, s => s.ObjectId == "forge_spout");
        lab.Mire = FindIn<StillLiquid>(lab.World, s => s.LiquidId == LiquidNumbers.SwampId);
        lab.Cistern = FindIn<StillLiquid>(lab.World, s => s.LiquidId == LiquidNumbers.WaterId);
        return lab;
    }

    private async Task Strike(Lab lab)
    {
        lab.World.QueueFree();
        lab.Hazards.QueueFree();
        await Ticks(3);
    }

    private static bool Near(float a, float b, float tolerance = 0.02f) => Mathf.Abs(a - b) <= tolerance;

    private async Task ProbeLab()
    {
        Lab lab = await BuildLab("lab");
        Expect(lab.Ok, "lab: the map builds its liquids — four basins (tank, pool, vat, forge), three spouts, and the mire and the cistern drawn as liquids");
        if (!lab.Ok)
        {
            await Strike(lab);
            return;
        }
        LiquidWorld w = lab.Liquids;
        int water = w.LiquidIndex(LiquidNumbers.WaterId), acid = w.LiquidIndex(LiquidNumbers.AcidId), lava = w.LiquidIndex(LiquidNumbers.LavaId);

        // A basin a map starts wet holds that much from the first tick.
        Expect(Near(lab.Pool.Capacity, 30f) && lab.Pool.Full && Near(lab.Tank.Capacity, 4f) && lab.Tank.Full,
            $"lab: the pool (30 m²) and the tank (4 m²) start full ({lab.Pool.Volume:0.00} of {lab.Pool.Capacity:0.00}, {lab.Tank.Volume:0.00} of {lab.Tank.Capacity:0.00})");
        Expect(Near(lab.Vat.Volume, 24f * 0.7f) && Near(lab.Forge.Volume, 16f * 0.6f),
            $"lab: the vat starts 0.7 full and the forge 0.6 ({lab.Vat.Volume:0.00} of {lab.Vat.Capacity:0.00}, {lab.Forge.Volume:0.00} of {lab.Forge.Capacity:0.00})");
        Expect(Near(lab.Pool.LevelY, H(0f), 0.5f) && Near(lab.Vat.LevelY, H(-3f + 3f * 0.7f), 0.5f),
            "lab: a level is the volume over the width — the pool's at the quay, the vat's 0.9 m under it");
        Expect(w.DropCount == 0 && !lab.TankSpout.Pouring && !lab.VatSpout.Pouring && !lab.ForgeSpout.Pouring,
            "lab: before the fight's clock runs no spout pours");
        Expect(lab.TankSpout.Liquid == "Water" && lab.TankSpout.OnSec == 0f && lab.VatSpout.Liquid == "Acid" && lab.VatSpout.OnSec == 4f && lab.VatSpout.OffSec == 6f
               && lab.ForgeSpout.Liquid == "Lava" && lab.ForgeSpout.OnSec == 5f && lab.ForgeSpout.OffSec == 6f && lab.ForgeSpout.DelaySec == 2f,
            "lab: the spouts read their copies' props — the tank's water never stops, the vat's acid 4 s in 10, the forge's lava 5 s in 11, two seconds late");
        Expect(lab.VatSpout.PoursAt(0.1) && lab.VatSpout.PoursAt(3.9) && !lab.VatSpout.PoursAt(4.1) && !lab.VatSpout.PoursAt(9.9) && lab.VatSpout.PoursAt(10.1)
               && !lab.ForgeSpout.PoursAt(1.9) && lab.ForgeSpout.PoursAt(2.1) && !lab.ForgeSpout.PoursAt(7.1) && lab.TankSpout.PoursAt(1234.5),
            "lab: a spout's clock — on for onSec, off for offSec, shifted by delaySec; with no clock it always pours");
        Expect(Near(lab.Mire.Box.Size.X, M(8f), 0.5f) && Near(lab.Mire.Box.Size.Y, M(2f), 0.5f) && Near(lab.Cistern.Box.Size.X, M(8f), 0.5f) && Near(lab.Cistern.Box.Size.Y, M(5f), 0.5f),
            $"lab: a soft volume that names a liquid is drawn as it over its own box (the mire 8 × 2 m, the cistern 8 × 5 m; {lab.Mire.Box.Size / M(1f)}, {lab.Cistern.Box.Size / M(1f)})");

        // The view is told the pools: presentation runs on process frames.
        await Frames(4);
        Expect(lab.View.Told(water).Pools == 2 && lab.View.Told(acid).Pools == 1 && lab.View.Told(lava).Pools == 1,
            $"lab: the view draws every pool as a box — two of water, one of acid, one of lava ({lab.View.Told(water).Pools}, {lab.View.Told(acid).Pools}, {lab.View.Told(lava).Pools})");

        // The clock runs: flowing water. The tank runs over into the pool, which is full, and goes on running.
        lab.Build.Motion.Start();
        bool poured = await Until(() => lab.TankSpout.Pouring && w.DropCount > 0, 1f);
        Expect(poured && lab.VatSpout.Pouring && !lab.ForgeSpout.Pouring, "lab: the clock running, the tank's spout and the vat's pour, the forge's waits its two seconds");
        long splashesBefore = w.SplashCount;
        bool fell = await Until(() => SplashOn(w, lab.Pool, splashesBefore), 6f);
        Expect(fell, "lab: the tank runs over its east rim and the stream falls into the pool — a splash on the pool's surface");
        await Frames(3);
        Expect(lab.View.Told(water).Ripples > 0, $"lab: the view shows a splash as a ring on that surface ({lab.View.Told(water).Ripples} rings)");
        float vatMin = lab.Vat.Volume, vatMax = lab.Vat.Volume, forgeMax = lab.Forge.Volume;
        bool vatStopped = false, forgePoured = false;
        for (int i = 0, ticks = TicksFor(11f); i < ticks; i++)
        {
            await Ticks(1);
            vatMin = Mathf.Min(vatMin, lab.Vat.Volume);
            vatMax = Mathf.Max(vatMax, lab.Vat.Volume);
            forgeMax = Mathf.Max(forgeMax, lab.Forge.Volume);
            vatStopped |= !lab.VatSpout.Pouring;
            forgePoured |= lab.ForgeSpout.Pouring;
        }
        Expect(lab.Pool.Full && lab.Tank.Full && w.LedgerOf(water).Lost > 1f,
            $"lab: twelve seconds on, the tank and the pool are still full and the water the pool could not take is gone over its rim ({w.LedgerOf(water).Lost:0.0} m²)");
        Expect(vatStopped && forgePoured && vatMax > 24f * 0.7f + 1f && forgeMax > 16f * 0.6f + 1f,
            $"lab: a spout's pour raises its pool (the vat to {vatMax:0.0} m², the forge to {forgeMax:0.0} m²)");
        Expect(vatMin >= 24f * 0.7f - 0.001f, $"lab: a pool that started wet never falls under what it started with (the vat's least: {vatMin:0.00} of 16.80 m²)");
        foreach ((string name, int liquid) in new[] { ("water", water), ("acid", acid), ("lava", lava) })
            Expect(Math.Abs(w.LedgerOf(liquid).Error) < 0.01, $"lab: {name}'s volume is conserved — poured = pools + in flight + drained + lost (off by {w.LedgerOf(liquid).Error:0.0000} m²)");
        // The acid's pool drains back to what it started with while its spout rests (4 m² poured, 1 m² a second, 6 s of rest).
        bool back = await Until(() => !lab.VatSpout.Pouring && Near(lab.Vat.Volume, 24f * 0.7f, 0.05f), 11f);
        Expect(back, $"lab: with its spout at rest the vat drains back to what it started with, and stops there ({lab.Vat.Volume:0.00} m²)");
        // The drain's last step must stop AT what the pool started with, not a step under it: an odd amount on top
        // (not a whole number of the drain's steps) drains away and leaves exactly the start.
        const float start = 24f * 0.7f;
        float least = lab.Vat.Volume;
        w.Fill("vat", 0.123f);
        for (int i = 0, ticks = TicksFor(0.5f); i < ticks; i++)
        {
            await Ticks(1);
            least = Mathf.Min(least, lab.Vat.Volume);
        }
        Expect(!lab.VatSpout.Pouring && Near(lab.Vat.Volume, start, 0.0005f) && least >= start - 0.0005f,
            $"lab: the drain takes what was poured on top and not a drop of what the pool started with ({start:0.0000} m², then least {least:0.0000}, now {lab.Vat.Volume:0.0000})");
        Expect(_waterCues == 0, $"lab: water and swamp water raise no hazard tick ({_waterCues})");
        await Strike(lab);
    }

    private static bool SplashOn(LiquidWorld w, LiquidWorld.Basin basin, long since)
    {
        for (long i = Math.Max(since, w.SplashCount - LiquidWorld.SplashRing); i < w.SplashCount; i++)
        {
            LiquidSplash splash = w.SplashAt(i);
            if (splash.Basin >= 0 && splash.Basin < w.Basins.Count && w.Basins[splash.Basin] == basin) return true;
        }
        return false;
    }

    // ── Bodies ───────────────────────────────────────────────────────────────────────────────

    private static CharacterController Fighter(Node parent, float xM, float h)
    {
        var body = ResourceLoader.Load<PackedScene>(PlayerScene).Instantiate<CharacterController>();
        parent.AddChild(body);
        var at = new Vector2(M(xM), H(h));
        body.GlobalPosition = at;
        body.SetSpawnPoint(at);
        return body;
    }

    /// <summary>How fast a body sinks, from where it is (the caveat of v0.10.9: positions, not Velocity), in m/s.</summary>
    private async Task<float> SinkSpeed(Node2D body, float seconds)
    {
        float y0 = body.GlobalPosition.Y;
        int ticks = TicksFor(seconds);
        await Ticks(ticks);
        return (body.GlobalPosition.Y - y0) / M(1f) / (ticks / 60f);
    }

    private async Task ProbeBodies()
    {
        Lab lab = await BuildLab("bodies");
        Expect(lab.Ok, "bodies: the lab builds");
        if (!lab.Ok)
        {
            await Strike(lab);
            return;
        }
        LiquidWorld w = lab.Liquids;
        LiquidNumbers acid = w.NumbersOf(w.LiquidIndex(LiquidNumbers.AcidId));

        // Water, a liquid's pool: a fighter dropped in breaks the surface, sinks at the sea's speed, and takes nothing.
        long splashes = w.SplashCount;
        CharacterController swimmer = Fighter(lab.World, 14f, 1.5f);
        bool inPool = await Until(() => swimmer.GlobalPosition.Y > H(-0.6f), 2f);
        Expect(inPool && SplashOn(w, lab.Pool, splashes), "bodies: a fighter that drops into the pool breaks its surface (a splash)");
        float sink = await SinkSpeed(swimmer, 0.3f);
        Expect(sink > 2f && sink < 4.2f, $"bodies: in the pool it sinks at about the sea's 3 m/s, not at a fall's speed ({sink:0.0} m/s)");
        Expect(!swimmer.HasOnFireStatus && !swimmer.HasToxicStatus && swimmer.CurrentHP >= swimmer.MaxHP - 0.01f && _waterCues == 0,
            "bodies: water gives no status, no damage and no hazard tick");
        swimmer.QueueFree();

        // Water and swamp water as soft volumes drawn as liquids: the same swim, and a ring where the body went in.
        CharacterController diver = Fighter(lab.World, 66f, 1.5f), wader = Fighter(lab.World, 28f, 1.5f);
        bool both = await Until(() => diver.GlobalPosition.Y > H(-0.6f) && wader.GlobalPosition.Y > H(-0.4f), 2f);
        float deep = await SinkSpeed(diver, 0.3f);
        await Frames(3);
        Expect(both && deep > 2f && deep < 4.2f, $"bodies: in the cistern (a soft volume) a fighter swims as in the sea ({deep:0.0} m/s down)");
        Expect(lab.Cistern.Ripples > 0 && lab.Mire.Ripples > 0, $"bodies: a body that enters a soft volume drawn as a liquid sends a ring over it ({lab.Cistern.Ripples}, {lab.Mire.Ripples})");
        Expect(!diver.HasToxicStatus && !wader.HasToxicStatus && _waterCues == 0, "bodies: neither gives a status");
        diver.QueueFree();
        wader.QueueFree();

        // Acid, the pool: 2 Toxic stacks every 0.25 s, never over 16; a foe too; the soul not.
        _acid.Clear();
        CharacterController victim = Fighter(lab.World, 39f, 0.5f);
        var crab = ResourceLoader.Load<PackedScene>("res://Scenes/Foes/CrabFoe.tscn").Instantiate<CrabFoe>();
        crab.Rng = new RandomNumberGenerator { Seed = 3 };
        lab.World.AddChild(crab);
        crab.GlobalPosition = new Vector2(M(43f), H(-1f));
        crab.Init(1);
        var soul = ResourceLoader.Load<PackedScene>("res://Scenes/Foes/SoulFoe.tscn").Instantiate<SoulFoe>();
        soul.Rng = new RandomNumberGenerator { Seed = 7 };
        lab.World.AddChild(soul);
        soul.GlobalPosition = new Vector2(M(41f), H(-1.5f));
        soul.Init(1);
        bool poisoned = await Until(() => victim.HasToxicStatus, 2f);
        Expect(poisoned, "bodies: a fighter in the acid is Toxic");
        (float sum0, int ticks0) = AcidOn(victim);
        float most = 0f, least = float.MaxValue;
        const float Window = 3f;
        for (int i = 0, ticks = TicksFor(Window); i < ticks; i++)
        {
            await Ticks(1);
            most = Mathf.Max(most, victim.ToxicStack);
            if (i > TicksFor(1.5f)) least = Mathf.Min(least, victim.ToxicStack);
        }
        (float sum1, int ticks1) = AcidOn(victim);
        float rate = (sum1 - sum0) / Window, want = acid.Still.ToxicStack / acid.Still.TickSec;
        GD.Print($"LiquidLabCheck: toxic stacks a second in the acid — {rate:0.0} (2 every 0.25 s is {want:0}); the stack between {least:0} and {most:0} of 16");
        Expect(Mathf.Abs(rate - want) <= want * 0.15f && ticks1 - ticks0 >= 10 && ticks1 - ticks0 <= 14,
            $"bodies: the acid gives 2 Toxic stacks every 0.25 s ({rate:0.0} a second, {ticks1 - ticks0} ticks in {Window:0} s)");
        Expect(most <= 16f && most >= 8f && least >= 3f,
            $"bodies: standing in the acid the stack builds and holds between what comes and what leaves — it never falls back to nothing and never passes 16 ({least:0} to {most:0})");
        Expect(victim.CurrentHP < victim.MaxHP, $"bodies: the stacks that leave are damage ({victim.MaxHP - victim.CurrentHP:0} HP in {Window + 1:0} s)");
        Expect(crab.ToxicStack > 0f && AcidOn(crab).Ticks > 0, $"bodies: a foe in the acid is Toxic too ({AcidOn(crab).Ticks} ticks)");
        Expect(soul.ToxicStack == 0f && AcidOn(soul).Ticks == 0, "bodies: the soul, which feels nothing of the map, is not");

        // Under a full stream of acid as well as in its pool the stacks come twice as fast (16 a second against
        // the 10 that leave): the cap of 16 is reached, and holds. The fighter is held half out of the pool, under
        // a stream as thick as the Lava Dragon's (3 m² a second); the pool alone never gets there (Liquids.gdd §13).
        var held = new Vector2(M(40f), H(-0.3f));
        int stream = w.AddSource(LiquidNumbers.AcidId, new Vector2(M(40f), H(2.5f)), new Vector2(0f, M(2.5f)), 3f);
        lab.Build.Motion.Start();                             // a source pours only on the fight's clock
        w.SetSourceOn(stream, true);
        float top = 0f;
        bool capped = false;
        for (int i = 0, ticks = TicksFor(5f); i < ticks; i++)
        {
            victim.GlobalPosition = held;
            victim.Velocity = Vector2.Zero;
            await Ticks(1);
            top = Mathf.Max(top, victim.ToxicStack);
            capped |= victim.ToxicStack >= 16f;
        }
        w.SetSourceOn(stream, false);
        Expect(capped && top <= 16f, $"bodies: under a full stream and in the pool together the stack reaches 16 and never passes it ({top:0})");

        // Out of the acid: the stacks leave, to nothing.
        victim.GlobalPosition = new Vector2(M(47f), H(1f));
        victim.Velocity = Vector2.Zero;
        float hpOut = victim.CurrentHP;
        bool clean = await Until(() => !victim.HasToxicStatus, 6f);
        Expect(clean && victim.ToxicStack == 0f && victim.CurrentHP < hpOut, $"bodies: out of the acid the stack leaves as damage and reaches exactly 0 ({hpOut - victim.CurrentHP:0} HP)");
        await Strike(lab);
    }
}
