namespace Fableland.Protagonists.Dev;

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Godot;
using Fableland.Data;
using Fableland.MapCreation.Data;
using Fableland.MapCreation.Runtime;
using Fableland.Realms;
using Fableland.Run;

/// <summary>
/// Cleopastar's v0.15 kit, headless (Docs/Cleopastar.gdd v3): her 7 m/s; a star crossing a one-way
/// platform, stopped by solid ground, set off by a foe two metres from its path; the Eye of Ra
/// catching a star at rest and drawing it in at 1.5 m/s, a caught star passing a foe unexploded,
/// pulling a foe within its range and not one past it, fed to its fifth level by Nut's Decree,
/// flaring for four ticks of its level's damage, the five-star cap counting it; the Duat Gate
/// spending its ring only when it opens, born clear of her and drifting 1.5 m/s, swallowing a crab
/// that rides 3 s with no gravity and comes out where its place projects to through a white hole,
/// once; her inside it at twice her speed on the battlefield, her shot a laser across the map
/// through a wall, five Gliding stars as she comes out, everyone out when it closes, refused from
/// inside another realm; her landing making foes kneel.
///
///     Godot --headless --path . res://Scenes/Dev/CleopastarCheck.tscn      # exit 0 = clean
///
/// In a window, <c>-- --shots=/abs/dir</c> stages the real Arena on a Palace of LOOING map and
/// photographs each piece instead (Docs/_handoff/cleo/).
/// </summary>
public partial class CleopastarCheck : Node2D
{
    private readonly List<string> _problems = new();
    private readonly List<VirtualPad> _pads = new();
    private int _checks;
    private const int SpeedUp = 8;
    private const float Tick = 1f / 60f;
    private string _shots;

    private const float FloorY = 1280f;                       // 20 m
    private static readonly float StageWidth = Units.Px(120f);
    private static float M(float metres) => Units.Px(metres);
    /// <summary>Her numbers (her file, v0.16), read as her kit reads them.</summary>
    private static CleopastarNumbers Nums => Balance.Load<CleopastarNumbers>(CleopastarNumbers.Path);
    private static string Mm(float px) => (px / Units.PixelsPerMeter).ToString("0.00");

    private Node2D _stage;
    private ArenaRealmSpaces _spaces;

    public override void _Process(double delta) { foreach (VirtualPad pad in _pads) pad.StepProcess(); }
    public override void _PhysicsProcess(double delta) { foreach (VirtualPad pad in _pads) pad.StepPhysics(); }

    public override async void _Ready()
    {
        foreach (string arg in OS.GetCmdlineUserArgs())
            if (arg.StartsWith("--shots=")) _shots = arg["--shots=".Length..].Trim('"');
        if (DisplayServer.GetName() == "headless") _shots = null;
        InputDefaults.Ensure();

        if (_shots != null)
        {
            await Captures();
            GetTree().Quit(_problems.Count == 0 ? 0 : 1);
            return;
        }

        int ticksPerSecond = Engine.PhysicsTicksPerSecond;
        double timeScale = Engine.TimeScale;
        try
        {
            Engine.PhysicsTicksPerSecond = ticksPerSecond * SpeedUp;
            Engine.TimeScale = SpeedUp;
            BuildWorld();
            await Ticks(2);
            await ProbeSpeed();
            await ProbeStars();
            await ProbeSunCatches();
            await ProbeSunFed();
            await ProbeSunShot();
            await ProbeDuat();
            await ProbeDuatRefused();
            await ProbeLanding();
            await ProbeTabRoundTrip();
            // Last: these build real maps, and the battlefield's rectangle becomes theirs.
            await ProbeRealMapExits("res://Maps/vk_pomegranate_orchard.json", props: true);
            await ProbeRealMapExits("res://Maps/loongs_nest_high_ground.json", props: false);
        }
        catch (Exception e)
        {
            _problems.Add("cleopastar check threw: " + e);
        }
        finally
        {
            Engine.PhysicsTicksPerSecond = ticksPerSecond;
            Engine.TimeScale = timeScale;
        }
        foreach (string problem in _problems) GD.Print("FAIL  " + problem);
        GD.Print(_problems.Count == 0 ? $"CleopastarCheck: OK ({_checks} checks)" : $"CleopastarCheck: {_problems.Count} problem(s) in {_checks} checks");
        GetTree().Quit(_problems.Count == 0 ? 0 : 1);
    }

    private void Expect(bool ok, string what)
    {
        _checks++;
        if (!ok) _problems.Add(what);
    }

    private async Task Ticks(int count)
    {
        for (int i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }

    private Task Seconds(float seconds) => Ticks(Mathf.CeilToInt(seconds / Tick));

    /// <summary>Wait until <paramref name="done"/> holds (a press is read in a process frame, which a
    /// headless run sees every two or three ticks — KNOWLEDGE v0.12.30); false if it never does.</summary>
    private async Task<bool> Until(Func<bool> done, int maxTicks = 30)
    {
        for (int i = 0; i < maxTicks; i++)
        {
            if (done()) return true;
            await Ticks(1);
        }
        return done();
    }

    // ---------------------------------------------------------------- the world

    /// <summary>The realm spaces (the real ones, built from the Duat's map document) and the view.</summary>
    private void BuildWorld()
    {
        var main = new Rect2(0f, FloorY - M(40f), StageWidth, M(40f));
        _spaces = new ArenaRealmSpaces { Name = "RealmSpaces" };
        AddChild(_spaces);
        _spaces.Prepare(new[] { RealmTable.DuatId }, main);
        var backdrop = new ColorRect { Name = "Background", Color = new Color(0.55f, 0.7f, 0.85f), ZIndex = -200, ZAsRelative = false,
            Position = new Vector2(-M(20f), FloorY - M(60f)), Size = new Vector2(StageWidth + M(40f), M(80f)),
            MouseFilter = Control.MouseFilterEnum.Ignore };
        AddChild(backdrop);
        RealmView.Attach(this, _spaces, null, new Rect2I(0, (int)(FloorY - M(40f)), (int)StageWidth, (int)M(42f)), this, backdrop);
    }

    private Node2D Stage()
    {
        _pads.Clear();
        var stage = new Node2D { Name = "Stage" };
        AddChild(stage);
        Box(stage, new Rect2(0f, FloorY, StageWidth, M(3f)));
        Box(stage, new Rect2(-M(1f), FloorY - M(40f), M(1f), M(43f)));
        Box(stage, new Rect2(StageWidth, FloorY - M(40f), M(1f), M(43f)));
        _stage = stage;
        return stage;
    }

    private async Task Strike(Node2D stage)
    {
        _pads.Clear();
        foreach (CleoBlackhole hole in new List<CleoBlackhole>(CleoBlackhole.Active)) hole.QueueFree();
        stage.QueueFree();
        await Ticks(4);
    }

    private static StaticBody2D Box(Node2D parent, Rect2 rect, bool oneWay = false)
    {
        var body = new StaticBody2D { Position = rect.GetCenter(), CollisionLayer = 0, CollisionMask = 0 };
        body.SetCollisionLayerValue(oneWay ? Units.LayerPlatform : Units.LayerGround, true);
        body.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = rect.Size }, OneWayCollision = oneWay });
        body.AddChild(new ColorRect
        {
            Position = -rect.Size * 0.5f, Size = rect.Size, MouseFilter = Control.MouseFilterEnum.Ignore,
            Color = oneWay ? new Color(0.55f, 0.42f, 0.3f) : new Color(0.32f, 0.3f, 0.36f),
        });
        parent.AddChild(body);
        return body;
    }

    private Cleopastar Cleo(Node2D stage, Vector2 at, out VirtualPad pad)
    {
        var body = ResourceLoader.Load<PackedScene>("res://Scenes/Cleopastar.tscn").Instantiate<Cleopastar>();
        body.Name = "Cleopastar";
        stage.AddChild(body);
        body.GlobalPosition = at;
        body.SetSpawnPoint(at);
        pad = new VirtualPad();
        body.UseControls(pad);
        _pads.Add(pad);
        return body;
    }

    private static CrabFoe Crab(Node2D stage, Vector2 at, ulong seed)
    {
        var crab = ResourceLoader.Load<PackedScene>("res://Scenes/Foes/CrabFoe.tscn").Instantiate<CrabFoe>();
        crab.Rng = new RandomNumberGenerator { Seed = seed };
        stage.AddChild(crab);
        crab.GlobalPosition = at;
        crab.Init(1);
        crab.OverrideMaxHp(5000f);
        return crab;
    }

    private static Vector2 OnFloor(float x) => new(x, FloorY - 64f);
    /// <summary>A crab's centre when it stands on the floor.</summary>
    private static Vector2 CrabOnFloor(float x) => new(x, FloorY - 44f);
    private static Vector2 Muzzle(Cleopastar cleo) => cleo.GetNode<Marker2D>("FirePoint").GlobalPosition;

    private static List<T> All<T>(Node parent) where T : Node
    {
        var found = new List<T>();
        foreach (Node child in parent.GetChildren()) if (child is T t && !t.IsQueuedForDeletion()) found.Add(t);
        return found;
    }

    /// <summary>A star thrown at <paramref name="aim"/> with a tap: it flies its 8 m, then hovers.</summary>
    private async Task<CleoStar> Throw(Cleopastar cleo, VirtualPad pad, Vector2 aim)
    {
        var before = new HashSet<CleoStar>(All<CleoStar>(_stage));
        for (int wait = 0; wait < 400 && !cleo.CanThrow; wait++) await Ticks(1);
        pad.Aim = aim;
        pad.Tap(ControlAction.Attack);
        for (int i = 0; i < 10; i++)
        {
            await Ticks(1);
            foreach (CleoStar star in All<CleoStar>(_stage)) if (!before.Contains(star)) return star;
        }
        return null;
    }

    private static void Hold(IEnumerable<CrabFoe> crabs) { foreach (CrabFoe crab in crabs) if (IsInstanceValid(crab)) crab.ApplyTrapped(1f); }

    // ---------------------------------------------------------------- probes

    private async Task ProbeSpeed()
    {
        Node2D stage = Stage();
        Cleopastar cleo = Cleo(stage, OnFloor(M(10f)), out VirtualPad pad);
        await Seconds(0.4f);
        pad.Hold(ControlAction.MoveRight);
        await Seconds(1.2f);
        float speed = cleo.Velocity.X;
        pad.ReleaseAll();
        Expect(Mathf.Abs(speed - M(Nums.Body.MoveSpeedMps)) < M(0.25f),
            $"speed: she must run at {Nums.Body.MoveSpeedMps} m/s (ran {Mm(speed)})");
        GD.Print($"  cleo     speed          {Mm(speed)} m/s");
        await Strike(stage);
    }

    private async Task ProbeStars()
    {
        // Through a one-way platform: thrown straight up through a slab 3 m over her.
        Node2D stage = Stage();
        Box(stage, new Rect2(M(6f), FloorY - M(5f), M(8f), M(0.4f)), oneWay: true);
        Cleopastar cleo = Cleo(stage, OnFloor(M(10f)), out VirtualPad pad);
        await Seconds(1.7f);
        CleoStar up = await Throw(cleo, pad, cleo.GlobalPosition + new Vector2(0f, -M(12f)));
        await Seconds(1.1f);
        Expect(up != null && IsInstanceValid(up) && !up.IsQueuedForDeletion() && up.GlobalPosition.Y < FloorY - M(5.5f),
            "stars: a star must pass a one-way platform (it was stopped, or never thrown)");
        await Strike(stage);

        // Solid ground stops it: a wall 4 m to her right.
        stage = Stage();
        Box(stage, new Rect2(M(14f), FloorY - M(6f), M(1f), M(6f)));
        cleo = Cleo(stage, OnFloor(M(10f)), out pad);
        await Seconds(1.7f);
        CleoStar wall = await Throw(cleo, pad, cleo.GlobalPosition + new Vector2(M(20f), 0f));
        float travelled = 0f;
        for (int i = 0; i < 90 && wall != null && IsInstanceValid(wall) && !wall.IsQueuedForDeletion(); i++)
        {
            travelled = wall.GlobalPosition.X - cleo.GlobalPosition.X;
            await Ticks(1);
        }
        Expect(wall != null && (!IsInstanceValid(wall) || wall.IsQueuedForDeletion()) && travelled < M(4.2f),
            $"stars: solid ground must stop a star (it went {Mm(travelled)} m toward a wall 4 m off)");
        await Strike(stage);

        // The big trigger: a crab 1.6 m below its line sets it off.
        stage = Stage();
        cleo = Cleo(stage, OnFloor(M(10f)), out pad);
        CrabFoe crab = Crab(stage, CrabOnFloor(M(16f)), 3);
        for (int i = 0; i < 102; i++) { Hold(new[] { crab }); await Ticks(1); }   // a Glow, the crab held
        float hp = crab.CurrentHp;
        // A line that passes 1.6 m over the crab's centre, from her muzzle.
        Vector2 muzzle = Muzzle(cleo), over = crab.GlobalPosition + new Vector2(0f, -M(1.6f));
        Vector2 far = muzzle + (over - muzzle).Normalized() * M(30f);
        Hold(new[] { crab });
        CleoStar near = await Throw(cleo, pad, far);
        float closest = float.MaxValue;
        for (int i = 0; i < 90 && near != null && IsInstanceValid(near) && !near.IsQueuedForDeletion(); i++)
        {
            closest = Mathf.Min(closest, near.GlobalPosition.DistanceTo(crab.GlobalPosition));
            Hold(new[] { crab });
            await Ticks(1);
        }
        Expect(crab.CurrentHp < hp - 20f, $"stars: a foe 1.6 m from a star's path must set it off ({hp - crab.CurrentHp:0} damage)");
        GD.Print($"  cleo     stars          through a one-way platform; stopped by a wall after {Mm(travelled)} m; set off by a crab 1.6 m off its line ({hp - crab.CurrentHp:0} damage)");
        await Strike(stage);
    }

    /// <summary>A sun catches a star at rest and draws it in at 1.5 m/s; caught, it passes a foe at
    /// the sun's heart without exploding and is absorbed; the sun pulls a foe in its range and not one
    /// past it; E again flares it for four ticks of its level's damage.</summary>
    private async Task ProbeSunCatches()
    {
        Node2D stage = Stage();
        Cleopastar cleo = Cleo(stage, OnFloor(M(20f)), out VirtualPad pad);
        await Seconds(7.6f);                                        // five Glows

        // The star to be caught: thrown level to the left from 20 m, it rests 6 m left of where
        // the sun will be. Then, from 10 m, the sun-to-be: thrown level, it rests 8 m out.
        CleoStar second = await Throw(cleo, pad, Muzzle(cleo) + new Vector2(-M(10f), 0f));
        await Seconds(0.8f);
        BodyPlacement.Teleport(cleo, OnFloor(M(10f)));
        await Ticks(2);
        CleoStar first = await Throw(cleo, pad, Muzzle(cleo) + new Vector2(M(10f), 0f));
        await Seconds(0.8f);
        Expect(first != null && IsInstanceValid(first), "sun: no star to make a sun of");
        if (first == null || !IsInstanceValid(first)) { await Strike(stage); return; }
        Vector2 sunAt = first.GlobalPosition;
        pad.Aim = sunAt;
        pad.Tap(ControlAction.Skill2);
        await Until(() => cleo.Sun != null);
        CleoSun sun = cleo.Sun;
        Expect(sun != null && sun.Level == 1 && sun.GlobalPosition.DistanceTo(sunAt) < M(0.3f) && !IsInstanceValid(first),
            "sun: E must make the aimed star a level-1 sun where it was");
        Expect(cleo.ESkillCooldown.Remaining > 11f, $"sun: making a sun starts E's 12 s cooldown ({cleo.ESkillCooldown.Remaining:0.0})");
        if (sun == null) { await Strike(stage); return; }

        // A crab on the floor under its heart, one well outside its range, and one on the caught
        // star's way in, past the sun's pull.
        CrabFoe inner = Crab(stage, CrabOnFloor(sunAt.X - M(2f)), 5);
        CrabFoe outer = Crab(stage, CrabOnFloor(sunAt.X + M(5.5f)), 7);
        CrabFoe onPath = Crab(stage, CrabOnFloor(sunAt.X - M(4.2f)), 9);
        var crabs = new[] { inner, outer, onPath };
        await Ticks(2);
        float innerStart = inner.GlobalPosition.DistanceTo(sunAt), outerStart = outer.GlobalPosition.DistanceTo(sunAt);
        for (int i = 0; i < 40; i++) { Hold(crabs); await Ticks(1); }
        float innerNow = inner.GlobalPosition.DistanceTo(sunAt), outerNow = outer.GlobalPosition.DistanceTo(sunAt);
        Expect(innerNow < innerStart - M(0.5f), $"sun: a foe within its 3 m must be pulled in ({Mm(innerStart)} → {Mm(innerNow)} m)");
        Expect(Mathf.Abs(outerNow - outerStart) < M(0.2f), $"sun: a foe past its range must not be pulled ({Mm(outerStart)} → {Mm(outerNow)} m)");

        for (int i = 0; i < 80 && second != null && IsInstanceValid(second) && !second.Caught; i++) { Hold(crabs); await Ticks(1); }
        Expect(second != null && IsInstanceValid(second) && second.Caught, "sun: a star at rest within 10 m must be caught");
        var grazes = new List<HitCue>();
        void Grazed(HitCue h) { if (h.AttackAction == "s2.graze" && h.Victim == onPath) grazes.Add(h); }
        CueBus.HitLanded += Grazed;
        if (second != null && IsInstanceValid(second))
        {
            float d0 = second.GlobalPosition.DistanceTo(sun.GlobalPosition);
            for (int i = 0; i < 60; i++) { Hold(crabs); await Ticks(1); }
            float d1 = IsInstanceValid(second) ? second.GlobalPosition.DistanceTo(sun.GlobalPosition) : 0f;
            Expect(Mathf.Abs((d0 - d1) - M(Nums.Shots.Sun.Stars.PullMps)) < M(0.15f),
                $"sun: a caught star drifts in at {Nums.Shots.Sun.Stars.PullMps} m/s (moved {Mm(d0 - d1)} m in 1 s)");
            for (int i = 0; i < 400 && sun.Level < 2; i++) { Hold(crabs); await Ticks(1); }
        }
        CueBus.HitLanded -= Grazed;
        // Round 2: on its way in it does not explode on the crab it passes over, but grazes it once
        // — 10 (20 through a crab's Soft Shell, from above).
        float graze = grazes.Count > 0 ? grazes[0].Damage : 0f;
        Expect(sun.Level == 2 && grazes.Count == 1 && (Mathf.Abs(graze - 10f) < 0.5f || Mathf.Abs(graze - 20f) < 0.5f),
            $"sun: a caught star passes over a foe without exploding, grazes it once on the way and is absorbed (level {sun.Level}, {grazes.Count} graze(s) of {graze:0})");

        // E again: it flares, four ticks of its level's damage on the crab at its heart.
        float hp = inner.CurrentHp;
        // The crab's Soft Shell doubles a hit from a source in the cone above it: the sun is.
        bool above = (sun.GlobalPosition - inner.GlobalPosition).Normalized().Dot(Vector2.Up) >= Mathf.Cos(Mathf.DegToRad(30f));
        float expected = Nums.Shots.Sun.Flare.Ticks * (Nums.Shots.Sun.Flare.Damage + Nums.Shots.Sun.Flare.DamageGrow * (sun.Level - 1));
        pad.Tap(ControlAction.Skill2);
        for (int i = 0; i < 70; i++) { Hold(crabs); await Ticks(1); }
        float dealt = hp - inner.CurrentHp;
        float wantedDamage = expected * (above ? 2f : 1f);
        int ticksDone = IsInstanceValid(sun) ? sun.TicksDone : Nums.Shots.Sun.Flare.Ticks;
        Expect(ticksDone == Nums.Shots.Sun.Flare.Ticks && Mathf.Abs(dealt - wantedDamage) < 1f,
            $"sun: E again must flare it — {Nums.Shots.Sun.Flare.Ticks} ticks, {wantedDamage:0} damage at level 2{(above ? " (Soft Shell: from above)" : "")} (ticks {ticksDone}, dealt {dealt:0})");
        GD.Print($"  cleo     eye of ra      a crab pulled {Mm(innerStart - innerNow)} m in 0.67 s; a star caught, drawn in at 1.5 m/s past the crab and absorbed; flare {dealt:0} damage at level 2");
        await Seconds(0.6f);
        Expect(cleo.Sun == null, "sun: after its flare it is gone");
        await Strike(stage);
    }

    /// <summary>Nut's Decree aimed at a sun feeds it at once, to its fifth level and no further; the
    /// five-star cap counts it.</summary>
    private async Task ProbeSunFed()
    {
        Node2D stage = Stage();
        Cleopastar cleo = Cleo(stage, OnFloor(M(30f)), out VirtualPad pad);
        await Seconds(7.6f);
        CleoStar first = await Throw(cleo, pad, cleo.GlobalPosition + new Vector2(0f, -M(9f)));
        await Seconds(0.9f);
        pad.Aim = first?.GlobalPosition ?? cleo.GlobalPosition;
        pad.Tap(ControlAction.Skill2);
        await Until(() => cleo.Sun != null);
        CleoSun sun = cleo.Sun;
        Expect(sun != null, "fed: no sun");
        if (sun == null) { await Strike(stage); return; }
        // Four stars far out of its 10 m: left, right, and farther.
        foreach (float x in new[] { -16f, 16f, -22f, 22f })
        {
            await Throw(cleo, pad, sun.GlobalPosition + new Vector2(M(x), M(2f)));
            await Seconds(0.75f);
        }
        await Seconds(1.2f);
        Expect(cleo.StarsOut == Nums.Ba.MaxStars, $"fed: four stars and the sun are five ({cleo.StarsOut})");
        int before = All<CleoStar>(stage).Count;
        pad.Aim = sun.GlobalPosition + new Vector2(0f, M(30f));
        pad.Tap(ControlAction.Attack);
        await Ticks(4);
        Expect(All<CleoStar>(stage).Count == before, "fed: with four stars and a sun out, BA must throw nothing (the cap of five)");
        await Seconds(0.4f);
        pad.Aim = sun.GlobalPosition;
        pad.Tap(ControlAction.Skill1);
        for (int i = 0; i < 120 && sun.Level < Nums.Shots.Sun.MaxLevel; i++) await Ticks(1);
        Expect(sun.Level == Nums.Shots.Sun.MaxLevel, $"fed: Shift aimed at the sun must feed it to level {Nums.Shots.Sun.MaxLevel} (level {sun.Level})");
        Expect(Mathf.Abs(sun.FoeRange - M(Nums.Shots.Sun.Foes.RangeM + Nums.Shots.Sun.Foes.RangeGrowM * 4f)) < 1f
               && Mathf.Abs(sun.DamagePerTick - (Nums.Shots.Sun.Flare.Damage + Nums.Shots.Sun.Flare.DamageGrow * 4f)) < 0.01f,
            $"fed: at level 5 its range is 5 m and its tick 25 ({Mm(sun.FoeRange)} m, {sun.DamagePerTick:0.##})");
        GD.Print($"  cleo     fed            Shift fed it from 1 to {sun.Level}: range {Mm(sun.FoeRange)} m, {sun.DamagePerTick:0} a tick; the cap counts it");
        await Strike(stage);
    }

    /// <summary>A sun made from a star thrown level from her muzzle, 8 m out.</summary>
    private async Task<(Cleopastar, VirtualPad, CleoSun)> SunAt(Node2D stage, float x)
    {
        Cleopastar cleo = Cleo(stage, OnFloor(x), out VirtualPad pad);
        await Seconds(1.7f);
        CleoStar star = await Throw(cleo, pad, Muzzle(cleo) + new Vector2(M(10f), 0f));
        await Seconds(0.8f);
        pad.Aim = star?.GlobalPosition ?? cleo.GlobalPosition;
        pad.Tap(ControlAction.Skill2);
        await Until(() => cleo.Sun != null);
        return (cleo, pad, cleo.Sun);
    }

    /// <summary>Round 2: Nut's Decree shoots her sun like a gliding star — it flies, pulls, and
    /// flares at its level where it meets a foe, solid ground, or its line's end.</summary>
    private async Task ProbeSunShot()
    {
        // Into a crab, 13 m off on the floor.
        Node2D stage = Stage();
        var (cleo, pad, sun) = await SunAt(stage, M(10f));
        CrabFoe crab = Crab(stage, CrabOnFloor(M(32f)), 53);
        Expect(sun != null, "shot: no sun");
        if (sun == null) { await Strike(stage); return; }
        for (int i = 0; i < 20; i++) { Hold(new[] { crab }); await Ticks(1); }
        Vector2 from = sun.GlobalPosition;
        float hp = crab.CurrentHp;
        await Ticks(4);
        pad.Aim = crab.GlobalPosition;
        pad.Tap(ControlAction.Skill1);
        await Until(() => sun.Gliding, 20);
        bool flew = sun.Gliding;
        for (int i = 0; i < 120 && IsInstanceValid(sun) && sun.Shining; i++) { Hold(new[] { crab }); await Ticks(1); }
        Vector2 burnt = IsInstanceValid(sun) ? sun.GlobalPosition : from;
        float reach = IsInstanceValid(sun) ? sun.TriggerRadius : M(2f);
        for (int i = 0; i < 60; i++) { Hold(new[] { crab }); await Ticks(1); }
        Expect(flew && burnt.DistanceTo(from) > M(5f) && burnt.DistanceTo(crab.GlobalPosition) - crab.HitRadius <= reach + M(1f)
               && hp - crab.CurrentHp >= Nums.Shots.Sun.Flare.Ticks * Nums.Shots.Sun.Flare.Damage - 1f,
            $"shot: Nut's Decree shoots the sun at a foe and it flares on it ({(flew ? "flew" : "never flew")} {Mm(burnt.DistanceTo(from))} m, burnt {Mm(burnt.DistanceTo(crab.GlobalPosition))} m from the crab, {hp - crab.CurrentHp:0} damage)");
        await Strike(stage);

        // Into a wall 8 m past it: it burns at the wall.
        stage = Stage();
        Box(stage, new Rect2(M(30f), FloorY - M(12f), M(1f), M(12f)));
        (cleo, pad, sun) = await SunAt(stage, M(10f));
        if (sun == null) { Expect(false, "shot: no second sun"); await Strike(stage); return; }
        from = sun.GlobalPosition;
        pad.Aim = from + new Vector2(M(30f), 0f);
        pad.Tap(ControlAction.Skill1);
        await Until(() => sun.Gliding, 20);
        for (int i = 0; i < 120 && IsInstanceValid(sun) && sun.Shining; i++) await Ticks(1);
        burnt = IsInstanceValid(sun) ? sun.GlobalPosition : from;
        Expect(IsInstanceValid(sun) && !sun.Shining && burnt.X < M(30f) && burnt.X > M(29f) - M(1f),
            $"shot: a shot sun flares where it meets solid ground ({Mm(burnt.X)} m; the wall's face at 30 m)");
        await Strike(stage);

        // Into the open sky: it flares at its line's end, 3 s on.
        stage = Stage();
        (cleo, pad, sun) = await SunAt(stage, M(10f));
        if (sun == null) { Expect(false, "shot: no third sun"); await Strike(stage); return; }
        pad.Aim = sun.GlobalPosition + new Vector2(M(4f), -M(30f));
        pad.Tap(ControlAction.Skill1);
        await Until(() => sun.Gliding, 20);
        int ticks = 0;
        for (; ticks < 300 && IsInstanceValid(sun) && sun.Shining; ticks++) await Ticks(1);
        float line = ticks * Tick;
        Expect(Mathf.Abs(line - Nums.Shots.Sun.Shot.LifeSec) < 0.1f, $"shot: in open air it flares at its line's end ({line:0.00} s of {Nums.Shots.Sun.Shot.LifeSec})");
        GD.Print($"  cleo     sun shot       flew {Mm(burnt.DistanceTo(from))} m into a wall and burnt at its face; in the open it burnt after {line:0.00} s");
        await Strike(stage);
    }

    /// <summary>The Duat Gate, end to end.</summary>
    private async Task ProbeDuat()
    {
        Node2D stage = Stage();
        Cleopastar cleo = Cleo(stage, OnFloor(M(20f)), out VirtualPad pad);
        await Seconds(7.6f);

        pad.Aim = cleo.GlobalPosition + new Vector2(M(10f), 0f);
        pad.Tap(ControlAction.Ult);
        await Ticks(3);
        Expect(CleoBlackhole.Active.Count == 0, "duat: with an empty ring, Q must open nothing");

        // Two taps a process frame apart are one hold to the pad: let it see the release first.
        await Ticks(8);
        cleo.GainUltCharge(cleo.MaxUltCharge);
        Vector2 cast = cleo.GlobalPosition;
        string heard = "";
        void Heard(Cue cue) { if (cue.Owner == "cleopastar" && cue.Action.StartsWith("ult")) heard += cue.Action + " "; }
        CueBus.Raised += Heard;
        pad.Tap(ControlAction.Ult);
        await Until(() => cleo.Blackhole != null);
        CueBus.Raised -= Heard;
        CleoBlackhole hole = cleo.Blackhole;
        Expect(heard.Contains("ult.cast"), $"duat: opening it raises ult.cast (heard '{heard.Trim()}')");
        Expect(hole != null && cleo.UltCharge < 1f, "duat: a full ring must open a blackhole and be spent");
        if (hole == null) { await Strike(stage); return; }
        float born = hole.GlobalPosition.X - cast.X;
        float wanted = M(Nums.Ult.RadiusM + Nums.Ult.SpawnGapM) + cleo.HitRadius;
        Expect(Mathf.Abs(born - wanted) < M(0.15f) && Realm.Of(cleo) == null,
            $"duat: it is born {Mm(wanted)} m along her aim, clear of her ({Mm(born)} m; she is {(Realm.Of(cleo) == null ? "out" : "in")})");
        Vector2 p0 = hole.GlobalPosition;
        int t0 = Engine.GetPhysicsFrames() is ulong f0 ? (int)f0 : 0;
        await Seconds(1f);
        float drifted = (int)Engine.GetPhysicsFrames() - t0;
        float drift = (hole.GlobalPosition.X - p0.X) * 60f / Mathf.Max(1f, drifted);
        Expect(Mathf.Abs(drift - M(Nums.Ult.DriftMps)) < M(0.1f), $"duat: it drifts {Nums.Ult.DriftMps} m/s ({Mm(drift)} m in 1 s)");

        // A crab put on it falls in, floats, rides 3 s, comes out through a white hole — once.
        CrabFoe crab = Crab(stage, CrabOnFloor(hole.GlobalPosition.X + M(1f)), 11);
        RealmInstance duat = hole.Duat;
        await Ticks(3);
        Expect(Realm.Of(crab) == duat, "duat: a foe touching it must fall in");
        float hp = crab.CurrentHp;
        await Ticks(10);
        // No gravity: whatever it carried in, nothing adds to it (a fall would add 32 m/s in 0.5 s).
        float vy0 = crab.Velocity.Y;
        await Seconds(0.5f);
        float vy1 = crab.Velocity.Y;
        Expect(Realm.Of(crab) == duat && Mathf.Abs(vy1 - vy0) < M(0.5f),
            $"duat: inside there is no gravity — a foe does not fall ({Mm(vy0)} → {Mm(vy1)} m/s down in 0.5 s)");
        Vector2 headed = duat.ToMain(crab.GlobalPosition);
        int ticks = 0;
        for (; ticks < 260 && Realm.Of(crab) == duat; ticks++)
        {
            headed = duat.ToMain(crab.GlobalPosition);
            await Ticks(1);
        }
        float rode = 0.5f + (13 + ticks) * Tick;
        Expect(Realm.Of(crab) == null && Mathf.Abs(rode - 3f) < 0.12f, $"duat: a ride lasts 3 s (out after {rode:0.00} s)");
        Expect(hole.WhiteHoles >= 1 && hp - crab.CurrentHp >= Nums.Ult.WhiteHole.Damage - 1f,
            $"duat: the rider comes out through a white hole that hurts it ({hp - crab.CurrentHp:0} damage)");
        // Where its place projected on its last tick inside — kept on the map (it drifted down
        // inside, so its way out may lie under the floor), nudged clear of the hole if it is
        // there, and lifted out of the ground.
        Rect2 map = _spaces.MainBounds;
        float hit = crab.HitRadius;
        headed = new Vector2(Mathf.Clamp(headed.X, map.Position.X + hit, map.End.X - hit), Mathf.Clamp(headed.Y, map.Position.Y + hit, map.End.Y - hit));
        Expect(crab.GlobalPosition.DistanceTo(headed) < hole.Radius + crab.HitRadius + M(1f) + M(4f),
            $"duat: it comes out where its place inside projects to now ({Mm(crab.GlobalPosition.DistanceTo(headed))} m off)");
        BodyPlacement.Teleport(crab, hole.GlobalPosition);
        await Ticks(6);
        Expect(Realm.Of(crab) == null, "duat: one ride each — a rider that came out is never taken back");
        crab.QueueFree();

        // She walks in: no gravity, twice her speed on the battlefield, a laser through a wall.
        Box(stage, new Rect2(M(70f), FloorY - M(10f), M(1f), M(10f)));
        CrabFoe target = Crab(stage, CrabOnFloor(M(90f)), 13);
        CrabFoe behind = Crab(stage, CrabOnFloor(M(8f)), 14);
        BodyPlacement.Teleport(cleo, hole.GlobalPosition + new Vector2(-M(2.5f), 0f));
        await Ticks(4);
        Expect(Realm.Of(cleo) == duat, "duat: she falls in when she touches it");
        await Ticks(6);
        float vy = Mathf.Abs(cleo.Velocity.Y);
        Vector2 sub0 = cleo.GlobalPosition, main0 = duat.ToMain(sub0), anchor0 = duat.MainAnchor;
        pad.Hold(ControlAction.MoveRight);
        await Seconds(0.6f);
        pad.ReleaseAll();
        float inside = cleo.GlobalPosition.X - sub0.X;
        float outside = duat.ToMain(cleo.GlobalPosition).X - main0.X - (duat.MainAnchor.X - anchor0.X);
        Expect(vy < M(1f) && inside > M(2.5f) && Mathf.Abs(outside - 2f * inside) < M(0.05f),
            $"duat: inside she swims with no gravity ({Mm(vy)} m/s down) and covers twice the battlefield ({Mm(inside)} m inside = {Mm(outside)} m)");

        // Her 3 s ride is short: every press below is made while she is still in, and her five
        // stars are counted as they are born, not by where they are afterwards.
        var burst = new List<CleoStar>();
        void Born(Node node) { if (node is CleoStar star) burst.Add(star); }

        // A jump inside is a stroke: a dash that settles, not a fling across the Duat.
        await Seconds(0.2f);
        float strokeFrom = cleo.GlobalPosition.Y;
        pad.Tap(ControlAction.Jump);
        await Seconds(0.6f);
        float stroke = strokeFrom - cleo.GlobalPosition.Y;
        Expect(stroke > M(1f) && stroke < M(7f) && Mathf.Abs(cleo.Velocity.Y) < M(7f),
            $"duat: a jump inside is a stroke that settles ({Mm(stroke)} m up in 0.6 s, {Mm(-cleo.Velocity.Y)} m/s up at the end)");

        // Swum to where her way out lies 10 m over the battlefield's top and aiming level, her
        // shot's line would cross no battlefield either way: refused, and free (v0.15 review #6).
        BodyPlacement.Teleport(cleo, new Vector2(cleo.GlobalPosition.X, duat.ToSub(new Vector2(0f, FloorY - M(50f))).Y));
        await Ticks(2);
        int glows = cleo.Glows;
        var before = new HashSet<CleoLaser>(All<CleoLaser>(stage));
        bool inForRefusal = Realm.Of(cleo) == duat;
        pad.Aim = cleo.GlobalPosition + Vector2.Left * M(10f);
        pad.Tap(ControlAction.Attack);
        await Ticks(8);
        int fresh = 0;
        foreach (CleoLaser beam in All<CleoLaser>(stage)) if (!before.Contains(beam)) fresh++;
        Expect(inForRefusal && cleo.Glows >= glows && fresh == 0,
            $"duat: a laser that would cross no battlefield is refused and costs nothing (in {inForRefusal}, Glows {glows} → {cleo.Glows}, {fresh} new laser(s))");

        // The laser, both ways (round 2): her way out put level with two crabs, one far ahead
        // beyond a wall and one behind her; aimed ahead — 0.6 s of warning, then 70 on both.
        var both = new[] { target, behind };
        BodyPlacement.Teleport(cleo, new Vector2(cleo.GlobalPosition.X, duat.ToSub(new Vector2(0f, target.GlobalPosition.Y)).Y));
        for (int i = 0; i < 6; i++) { Hold(both); await Ticks(1); }
        float targetHp = target.CurrentHp, behindHp = behind.CurrentHp;
        Vector2 aimDir = Vector2.Right;
        bool inForLaser = Realm.Of(cleo) == duat;
        GetTree().NodeAdded += Born;
        pad.Aim = cleo.GlobalPosition + aimDir * M(10f);
        pad.Tap(ControlAction.Attack);
        await Until(() => All<CleoLaser>(stage).Count > 0);
        CleoLaser laser = All<CleoLaser>(stage).Count > 0 ? All<CleoLaser>(stage)[0] : null;
        Expect(inForLaser && laser != null && laser.Origin.DistanceTo(duat.ToMain(cleo.GlobalPosition)) < M(0.5f) && laser.Direction.AngleTo(aimDir) < 0.01f
               && laser.From.X < behind.GlobalPosition.X && laser.To.X > target.GlobalPosition.X,
            $"duat: her shot inside must be a laser on the battlefield through her way-out point, along her aim both ways, edge to edge (in {inForLaser}, {(laser == null ? "none" : $"{Mm(laser.From.X)} → {Mm(laser.To.X)} m")})");
        Expect(All<CleoStar>(duat.Space.Root).Count == 0, "duat: inside, her shot throws no star");
        for (int i = 0; i < 20; i++) { Hold(both); await Ticks(1); }
        Expect(Mathf.Abs(target.CurrentHp - targetHp) < 0.5f && Mathf.Abs(behind.CurrentHp - behindHp) < 0.5f, "duat: the laser warns before it hurts");
        for (int i = 0; i < 30; i++) { Hold(both); await Ticks(1); }
        Expect(targetHp - target.CurrentHp >= Nums.Ult.Laser.Damage - 1f && behindHp - behind.CurrentHp >= Nums.Ult.Laser.Damage - 1f,
            $"duat: the laser burns both ways for {Nums.Ult.Laser.Damage} — ahead through a wall ({targetHp - target.CurrentHp:0}) and behind her ({behindHp - behind.CurrentHp:0}); {Mm(laser?.Length ?? 0f)} m long");

        // Her way out: a white hole and five Gliding stars.
        for (int i = 0; i < 260 && Realm.Of(cleo) == duat; i++) await Ticks(1);
        await Ticks(1);
        GetTree().NodeAdded -= Born;
        int stars = 0;
        foreach (CleoStar star in burst) if (IsInstanceValid(star) && (star.IsGliding || star.IsQueuedForDeletion())) stars++;
        Expect(Realm.Of(cleo) == null && burst.Count == Nums.Ult.WhiteHole.BurstStars && stars == Nums.Ult.WhiteHole.BurstStars,
            $"duat: she comes out with {Nums.Ult.WhiteHole.BurstStars} Gliding stars ({burst.Count} born, {stars} gliding; {(Realm.Of(cleo) == null ? "out" : "still in")})");

        // Two crabs swallowed late: one is freed on the tick before the hole closes (a death, a
        // Tab), the other comes out at the close (v0.15 review #4: a member freed there threw in
        // the close and left an invisible realm swallowing bodies at the hole's last spot).
        CrabFoe late = Crab(stage, CrabOnFloor(hole.GlobalPosition.X + M(1f)), 17);
        CrabFoe doomed = Crab(stage, CrabOnFloor(hole.GlobalPosition.X - M(1f)), 29);
        await Ticks(3);
        RealmInstance closing = hole.Duat;
        bool lateIn = closing != null && Realm.Of(late) == closing && Realm.Of(doomed) == closing;
        while (hole.Standing && hole.Age + Tick < Nums.Ult.LifeSec - 1e-4f) await Ticks(1);
        Vector2 lastSpot = hole.GlobalPosition;
        if (IsInstanceValid(doomed)) doomed.Free();
        for (int i = 0; i < 30 && hole.Standing; i++) await Ticks(1);
        await Ticks(2);
        Expect(lateIn && Realm.Of(late) == null && closing != null && !closing.IsOpen && !RealmInstance.Active.Contains(closing)
               && hole.Age <= Nums.Ult.LifeSec + 0.1f,
            $"duat: it closes at {Nums.Ult.LifeSec} s, everyone comes out, a member freed just before is skipped (late crab {(lateIn ? "in" : "never in")}, now {(Realm.Of(late) == null ? "out" : "in")}, realm {(closing != null && closing.IsOpen ? "still open" : "closed")}, age {hole.Age:0.00})");
        CrabFoe passer = Crab(stage, CrabOnFloor(lastSpot.X), 31);
        await Ticks(4);
        Expect(Realm.Of(passer) == null, "duat: once it has closed, nothing is swallowed where it stood");
        await Seconds(CleoBlackhole.CollapseSeconds + 0.1f);
        Expect(!IsInstanceValid(hole) && CleoBlackhole.Active.Count == 0, "duat: once collapsed the blackhole is gone");
        GD.Print($"  cleo     duat gate      born {Mm(born)} m ahead, {Mm(drift)} m/s; a crab rode {rode:0.00} s with no gravity and came out through a white hole; she swam {Mm(inside)} m = {Mm(outside)} m outside, her laser hit through a wall, she came out with {stars} gliding stars; closed at 10 s");
        await Strike(stage);
    }

    /// <summary>From inside another sub-realm (no nesting), Q opens nothing and keeps the ring.</summary>
    private async Task ProbeDuatRefused()
    {
        Node2D stage = Stage();
        Cleopastar cleo = Cleo(stage, OnFloor(M(20f)), out VirtualPad pad);
        await Seconds(0.5f);
        // Opened for her own side — PumpKing's prison, and she switched in inside it: she is not
        // silenced there, so Q is pressed for real (v0.15 review #3: before, this probe's prison
        // was the enemy's, silenced her, and passed without Q ever running).
        RealmInstance prison = Realm.Open(stage, RealmTable.BlackPrisonId, cleo.GlobalPosition, M(8f), CombatSide.Player, "check.prison");
        await Ticks(3);
        Expect(prison != null && Realm.Of(cleo) == prison && !cleo.Silenced, "refused: the test prison must take her, unsilenced");
        cleo.GainUltCharge(cleo.MaxUltCharge);
        int realms = RealmInstance.Active.Count;
        string heard = "";
        void Heard(Cue cue) { if (cue.Owner == "cleopastar" && cue.Action.StartsWith("ult")) heard += cue.Action + " "; }
        CueBus.Raised += Heard;
        pad.Aim = cleo.GlobalPosition + new Vector2(M(5f), 0f);
        pad.Tap(ControlAction.Ult);
        await Until(() => heard.Length > 0);
        await Ticks(3);
        CueBus.Raised -= Heard;
        Expect(heard.Contains("ult.refused") && CleoBlackhole.Active.Count == 0 && RealmInstance.Active.Count == realms
               && cleo.UltCharge >= cleo.MaxUltCharge - 0.5f,
            $"refused: inside another realm Q must open nothing and keep the ring (no nesting; heard '{heard.Trim()}', {CleoBlackhole.Active.Count} hole(s), ring {cleo.UltCharge:0})");
        prison?.Close();
        await Strike(stage);
    }

    /// <summary>Round 2, Heliacal Rising: switched in, she shoots five stars to the points of a
    /// star — carrying the run's ATK the arena hydrates right after the hook — and throws back the
    /// foe within 2 m, with no hit of its own.</summary>
    private async Task ProbeLanding()
    {
        Node2D stage = Stage();
        Cleopastar cleo = Cleo(stage, OnFloor(M(20f)), out _);
        CrabFoe near = Crab(stage, CrabOnFloor(M(21.5f)), 19);
        await Ticks(4);                       // not held: a trapped crab takes no shove
        var born = new List<CleoStar>();
        void Added(Node node) { if (node is CleoStar star) born.Add(star); }
        var landHits = new List<HitCue>();
        void Heard(HitCue h) { if (h.AttackAction == "switch.land") landHits.Add(h); }
        GetTree().NodeAdded += Added;
        CueBus.HitLanded += Heard;
        float nearX = near.GlobalPosition.X;
        // The arena's order on a Tab switch: the hook, then the run's hydration (ATK +50 here).
        cleo.NotifySwitchedIn();
        cleo.HydrateRun(cleo.MaxHP, 0, 1f, 50, 0);
        await Ticks(2);
        GetTree().NodeAdded -= Added;
        int gliding = 0;
        bool hydrated = born.Count > 0;
        foreach (CleoStar star in born)
        {
            if (IsInstanceValid(star) && star.IsGliding) gliding++;
            if (IsInstanceValid(star) && Mathf.Abs(star.DamageMultiplier - 1.5f) > 0.01f) hydrated = false;
        }
        float fastest = 0f;
        for (int i = 0; i < 10; i++) { fastest = Mathf.Max(fastest, near.Velocity.X); await Ticks(1); }
        CueBus.HitLanded -= Heard;
        float thrown = Mathf.Max(near.GlobalPosition.X - nearX, fastest * 0.1f);
        Expect(born.Count == Nums.Arrival.Stars && hydrated,
            $"landing: she arrives shooting {Nums.Arrival.Stars} gliding stars with her run's ATK ({born.Count} born, {gliding} still gliding after 2 ticks, ATK carried {hydrated})");
        Expect(thrown > M(0.4f) && landHits.Count == 0,
            $"landing: the foe within {Nums.Arrival.ShoveRadiusM} m is thrown back, and the landing itself hits nobody ({Mm(thrown)} m, {landHits.Count} landing hit(s))");
        GD.Print($"  cleo     landing        {born.Count} stars shot to the points of a star; the crab at 1.5 m thrown {Mm(thrown)} m");
        await Strike(stage);
    }

    /// <summary>v0.15 review #7: out by Tab and back, a new body of hers adopts her stars (their
    /// damage is credited to her again), her sun, and the cooldowns the arena saved for her.</summary>
    private async Task ProbeTabRoundTrip()
    {
        Node2D stage = Stage();
        Cleopastar first = Cleo(stage, OnFloor(M(20f)), out VirtualPad pad);
        await Seconds(3.2f);                                         // two Glows
        CleoStar star = await Throw(first, pad, Muzzle(first) + new Vector2(M(10f), -M(3f)));
        await Seconds(0.9f);
        CleoStar other = await Throw(first, pad, Muzzle(first) + new Vector2(-M(10f), -M(3f)));
        await Seconds(0.9f);
        pad.Aim = other?.GlobalPosition ?? first.GlobalPosition;
        pad.Tap(ControlAction.Skill2);
        await Until(() => first.Sun != null);
        CleoSun sun = first.Sun;
        var state = new ProtagonistState("Cleopastar");
        first.SaveCooldownsToState(state);
        // The switch: the old body is queued for its free, the new one stands in its place.
        Vector2 at = first.GlobalPosition;
        first.QueueFree();
        Cleopastar second = Cleo(stage, at, out _);
        second.LoadCooldownsFromState(state);
        await Ticks(2);
        Expect(star != null && IsInstanceValid(star) && star.Thrower == second,
            "tab: a star outliving her body is credited to the body switched in");
        Expect(sun != null && IsInstanceValid(sun) && second.Sun == sun && sun.Thrower == second,
            "tab: the body switched in adopts her sun and its burns are credited to it");
        Expect(second.ESkillCooldown.Remaining > 10f && state.ESkillCdRemaining > 10f,
            $"tab: out and back, the Eye of Ra keeps its cooldown ({second.ESkillCooldown.Remaining:0.0} s; saved {state.ESkillCdRemaining:0.0})");
        GD.Print($"  cleo     tab            her star and sun adopted by the new body; the Eye of Ra's cooldown kept ({second.ESkillCooldown.Remaining:0.0} s)");
        await Strike(stage);
    }

    /// <summary>v0.15 review #1, #2, on a real map built by the arena's own builder, whose rectangle
    /// holds its floor: a crab pushed deep inside the Duat, a seagull left to dive, and her holding
    /// Down all come out in open air on the battlefield — clear of its ground, above it, inside the
    /// map — never embedded in the floor or under it; and a map's props never ride.</summary>
    private async Task ProbeRealMapExits(string mapPath, bool props)
    {
        _pads.Clear();
        var stage = new Node2D { Name = "MapStage" };
        AddChild(stage);
        _stage = stage;
        MapDocument document = CombatMapCatalog.LoadDocument(ProjectSettings.GlobalizePath(mapPath));
        Expect(document != null, $"map: {mapPath} did not load");
        if (document == null) { await Strike(stage); return; }
        var world = new Node2D { Name = "World" };
        var hazards = new Node2D { Name = "Hazards" };
        stage.AddChild(world);
        stage.AddChild(hazards);
        CombatMapBuild build = CombatMapRuntime.Build(document, world, hazards);
        var map = new Rect2(0f, 0f, build.WidthPx, build.HeightPx);
        _spaces.Prepare(Array.Empty<string>(), map);                  // the battlefield is this map now
        string name = mapPath[(mapPath.LastIndexOf('/') + 1)..];
        Vector2 spawn = build.CharacterSpawns.Count > 0 ? build.CharacterSpawns[0] : map.GetCenter();
        Cleopastar cleo = Cleo(stage, spawn, out VirtualPad pad);
        await Seconds(0.8f);
        cleo.GainUltCharge(cleo.MaxUltCharge);
        pad.Aim = cleo.GlobalPosition + new Vector2(M(10f), 0f);
        pad.Tap(ControlAction.Ult);
        await Until(() => cleo.Blackhole != null);
        CleoBlackhole hole = cleo.Blackhole;
        Expect(hole != null, $"map {name}: no blackhole");
        if (hole == null) { await Strike(stage); return; }
        RealmInstance duat = hole.Duat;
        var lines = new List<string>();

        async Task Ride(Node2D rider, string who, Action inside)
        {
            BodyPlacement.Teleport(rider, hole.GlobalPosition);
            await Ticks(3);
            if (Realm.Of(rider) != duat) { Expect(false, $"map {name}: the {who} did not fall in"); return; }
            inside?.Invoke();
            for (int i = 0; i < 260 && IsInstanceValid(rider) && Realm.Of(rider) == duat; i++) await Ticks(1);
            string why = "it is gone";
            Expect(IsInstanceValid(rider) && OpenAir(rider, map, out why),
                $"map {name}: the {who} must come out in open air on the battlefield ({why})");
            lines.Add($"{who} at {Mm(rider.GlobalPosition.X)}, {Mm(rider.GlobalPosition.Y)} m");
        }

        // A crab pushed 20 m below the anchor: its way out lies 40 m below the hole.
        CrabFoe crab = Crab(stage, hole.GlobalPosition + new Vector2(M(6f), 0f), 37);
        await Ride(crab, "crab pushed deep", () => BodyPlacement.Teleport(crab, duat.Space.Anchor + new Vector2(0f, M(20f))));
        crab.QueueFree();
        // A seagull: it steers for its battlefield height, 1250 m below the void, the whole ride.
        var gull = ResourceLoader.Load<PackedScene>("res://Scenes/Foes/SeagullFoe.tscn").Instantiate<SeagullFoe>();
        stage.AddChild(gull);
        gull.GlobalPosition = hole.GlobalPosition + new Vector2(-M(6f), -M(2f));
        gull.Init(1);
        gull.OverrideMaxHp(5000f);
        await Ticks(2);
        await Ride(gull, "seagull", null);
        gull.QueueFree();
        // A crab whose way out lies past the map's left edge and below its floor: clamped into the
        // bottom of the edge — on a map whose edge is a wall solid to its top, no free spot lies
        // straight up, and it must find the nearest column that has one.
        CrabFoe walled = Crab(stage, hole.GlobalPosition + new Vector2(M(6f), 0f), 41);
        await Ride(walled, "crab headed into the map's edge", () => BodyPlacement.Teleport(walled,
            duat.ToSub(new Vector2(map.Position.X - M(10f), map.End.Y + M(10f)))));
        walled.QueueFree();
        // She rides holding Down.
        await Ride(cleo, "Cleopastar holding Down", () => pad.Hold(ControlAction.MoveDown));
        pad.ReleaseAll();

        if (props)
        {
            var targets = new List<MapHitTarget>();
            void Find(Node node) { foreach (Node child in node.GetChildren()) { if (child is MapHitTarget t) targets.Add(t); Find(child); } }
            Find(stage);
            Expect(targets.Count > 0, $"map {name}: no map hit target to try (a shake-tree, a bell)");
            if (targets.Count > 0)
            {
                MapHitTarget prop = targets[0];
                Vector2 was = prop.GlobalPosition;
                RealmInstance over = Realm.Open(stage, RealmTable.DuatId, was, M(2f), CombatSide.Player, "check.prop");
                await Ticks(4);
                Expect(over != null && Realm.Of(prop) == null && prop.GlobalPosition.DistanceTo(was) < 1f,
                    $"map {name}: a prop must never ride ({(over == null ? "no realm" : Realm.Of(prop) == over ? "it rode" : "it stayed")})");
                over?.Close();
                lines.Add($"{targets.Count} props stayed");
            }
            var image = new Fableland.Bosses.MaraImage();
            Expect(!RealmInstance.CanRide(image), "realm: Māra's mirror image must never ride");
            image.Free();
        }
        GD.Print($"  cleo     exits ({name[..Math.Min(name.Length, 18)]}) {string.Join(" · ", lines)}");
        foreach (CleoBlackhole open in new List<CleoBlackhole>(CleoBlackhole.Active)) open.QueueFree();
        await Strike(stage);
    }

    /// <summary>In open air on the battlefield: the body's shape overlaps no ground, there is
    /// ground somewhere below it inside the map, and its centre is on the map.</summary>
    private static bool OpenAir(Node2D body, Rect2 map, out string why)
    {
        CollisionShape2D shape = null;
        foreach (Node child in body.GetChildren())
            if (child is CollisionShape2D { Shape: not null, Disabled: false } found) { shape = found; break; }
        PhysicsDirectSpaceState2D space = body.GetWorld2D().DirectSpaceState;
        uint ground = 1u << (Units.LayerGround - 1);
        bool clear = shape == null || space.IntersectShape(new PhysicsShapeQueryParameters2D
            { Shape = shape.Shape, Transform = shape.GlobalTransform, CollisionMask = ground }, 1).Count == 0;
        var ray = PhysicsRayQueryParameters2D.Create(body.GlobalPosition, new Vector2(body.GlobalPosition.X, map.End.Y + Units.Px(2f)), ground);
        bool above = space.IntersectRay(ray).Count > 0;
        bool onMap = map.HasPoint(body.GlobalPosition);
        why = $"{(clear ? "clear" : "INSIDE GROUND")}, {(above ? "ground below" : "NOTHING BELOW")}, {(onMap ? "on the map" : "OFF THE MAP")} at {Mm(body.GlobalPosition.X)}, {Mm(body.GlobalPosition.Y)} m of {Mm(map.Size.X)} × {Mm(map.Size.Y)}";
        return clear && above && onMap;
    }

    // ---------------------------------------------------------------- captures (in a window)

    private Task Captures() => CleopastarCaptures.Run(this, _shots, _problems);
}
