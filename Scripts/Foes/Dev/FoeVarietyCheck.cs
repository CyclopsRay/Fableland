namespace Fableland.Foes.Dev;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using Fableland.Data;
using Fableland.Map;
using Fableland.Missions;
using Fableland.Run;

/// <summary>
/// No two foes alike (FOES.gdd §2a), headless — the owner's "foes needs to have slightly different moving speed and
/// size" (2026-12-13):
///
///  • numbers: each foe's file turns the variety on, and the soul's keeps the owner's reason for its 9 m/s chase;
///  • spread: over 64 foes of each kind, the speeds and sizes lie inside the file's ranges, reach both ends of them and
///    differ; a foe placed by hand (as a check places one) is its kind's;
///  • together: a varied foe's picture, collision shape, hit circle and contact reach are its kind's times one size; a
///    walker's feet stay where it was put and it lands on the floor; a flyer keeps its centre;
///  • speed: a varied crab walks, a gull flies and a soul wanders and chases at its kind's speed times its own;
///  • babies: a varied crab's babies are each of their own, the same from the same parent; a placed crab's are its kind's;
///  • the spawner (two shipped maps): the same seed deals the same foes, varieties and all, another seed other
///    varieties; and what the seed deals elsewhere has not moved — kinds, nests, heights and every foe's own seed are
///    what they were before the variety (pinned), and a foe's own stream has made only the draw it made before;
///  • a real arena: the arena's own crabs keep their feet where they were put and land on the ground;
///  • excluded: the boss stand-in a boss fight fields is exactly its file's size, not varied.
///
///     Godot --headless --path . res://Scenes/Foes/FoeVarietyCheck.tscn      # exit 0 = clean
/// </summary>
public partial class FoeVarietyCheck : Node2D
{
    private readonly List<string> _problems = new();
    private int _checks;
    private const int SpeedUp = 8;
    private const string VkMap = "res://Maps/vk_sunset_beach.json";
    private const string KhMap = "res://Maps/kh_hanging_wood.json";
    private const string CrabScene = "res://Scenes/Foes/CrabFoe.tscn";
    private const string GullScene = "res://Scenes/Foes/SeagullFoe.tscn";
    private const string SoulScene = "res://Scenes/Foes/SoulFoe.tscn";
    private const int Many = 64;
    private static readonly float FloorY = Units.Px(40f);
    private static readonly float StageWidth = Units.Px(160f);
    private static float M(float metres) => Units.Px(metres);
    private static string Mm(float px) => (px / Units.PixelsPerMeter).ToString("0.00");

    private static readonly (string Name, string Scene, string Path)[] Kinds =
    {
        ("crab", CrabScene, CrabNumbers.Path), ("seagull", GullScene, SeagullNumbers.Path), ("soul", SoulScene, SoulNumbers.Path),
    };

    /// <summary>
    /// What two seeds dealt before the variety existed (recorded at ec333ea with only this check added): each foe's kind,
    /// the X it was put at, the height its kind keeps (a walker's feet, a flyer's centre), and the low 16 bits of the seed
    /// its own stream got. The variety draws from none of those streams, so every one is still what it was.
    /// </summary>
    private static readonly (string Map, string Seed, int Crab, int Gull, int Soul, string[] Dealt)[] PinnedDeals =
    {
        (VkMap, "variety-pin", 40, 30, 30, new[]
        {
            "G768:213:17d3", "G768:369:7fce", "C3936:1580:1902", "G768:79:466e", "C2112:1580:96b6", "C2112:1580:df9b",
            "G3840:291:b5b5", "G896:146:2660", "G640:252:0243", "G896:330:ee35", "C2112:1580:7a98", "G640:112:6ee6",
            "G1024:180:d3a0", "C3936:1580:c497", "G3968:311:44fd", "G512:272:9c1a", "G3712:233:11e0", "C2112:1580:57ad",
            "C3936:1580:1091", "C2112:1580:f445", "C3936:1580:d347", "C2112:1580:e160", "G1024:350:8bc4", "G1152:196:70f1",
        }),
        (KhMap, "variety-pin-2", 50, 0, 50, new[]
        {
            "C1549:1772:d2b7", "S3200:192:9fe4", "C1549:1772:563f", "C4096:1580:3b3b", "S1408:448:eb9f", "C1549:1772:45df",
            "C1549:1772:511a", "C1549:1772:65fc", "S3200:192:b5e2", "C1549:1772:6e7a", "S3200:192:f534", "S3200:192:25a0",
            "S3200:192:04b0", "C4096:1580:50a2", "S1408:448:d71e", "C4096:1580:19ad", "S3200:192:7464", "C1549:1772:4380",
            "S1408:448:b310", "C4096:1580:a39e", "C4096:1580:60a3", "C4096:1580:d773", "S1408:448:4223", "S1408:448:7ac9",
        }),
    };

    private VirtualPad _pad;
    /// <summary>Per kind: the seed (of 1..Many) that gives the largest and the smallest foe, and the fastest and slowest.</summary>
    private readonly Dictionary<string, (ulong Big, ulong Small, ulong Fast, ulong Slow)> _extremes = new();

    public override void _Process(double delta) => _pad?.StepProcess();
    public override void _PhysicsProcess(double delta) => _pad?.StepPhysics();

    public override async void _Ready()
    {
        InputDefaults.Ensure();
        int ticksPerSecond = Engine.PhysicsTicksPerSecond;
        double timeScale = Engine.TimeScale;
        try
        {
            Engine.PhysicsTicksPerSecond = ticksPerSecond * SpeedUp;
            Engine.TimeScale = SpeedUp;
            await Ticks(2);
            ProbeNumbers();
            ProbeSpread();
            await ProbeTogether();
            await ProbeSpeeds();
            await ProbeBabies();
            await ProbeSpawner();
            await ProbeArenaFeet();
            await ProbeStandIn();
        }
        catch (Exception e)
        {
            _problems.Add("foe variety check threw: " + e);
        }
        finally
        {
            Engine.PhysicsTicksPerSecond = ticksPerSecond;
            Engine.TimeScale = timeScale;
        }
        foreach (string problem in _problems) GD.Print("FAIL  " + problem);
        GD.Print(_problems.Count == 0 ? $"FoeVarietyCheck: OK ({_checks} checks)" : $"FoeVarietyCheck: {_problems.Count} problem(s) in {_checks} checks");
        GetTree().Quit(_problems.Count == 0 ? 0 : 1);
    }

    // ---------------------------------------------------------------- harness

    private void Expect(bool ok, string what)
    {
        _checks++;
        if (!ok) _problems.Add(what);
    }

    private async Task Ticks(int count)
    {
        for (int i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }

    private float Tick => (float)GetPhysicsProcessDeltaTime();
    private int TicksFor(float seconds) => Mathf.RoundToInt(seconds / Tick);

    private async Task<bool> Until(Func<bool> done, int maxTicks)
    {
        for (int i = 0; i < maxTicks; i++)
        {
            if (done()) return true;
            await Ticks(1);
        }
        return done();
    }

    private static bool Alive(GodotObject node) => node != null && GodotObject.IsInstanceValid(node) && !((Node)node).IsQueuedForDeletion();

    private static FoeVarietyNumbers Range(string path) => Balance.Section<FoeVarietyNumbers>(path, "variety");

    private Node2D Stage()
    {
        _pad = null;
        var stage = new Node2D { Name = "Stage" };
        AddChild(stage);
        var floor = new StaticBody2D { Position = new Vector2(StageWidth * 0.5f, FloorY + M(2f)), CollisionLayer = 0, CollisionMask = 0 };
        floor.SetCollisionLayerValue(Units.LayerGround, true);
        floor.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = new Vector2(StageWidth, M(4f)) } });
        stage.AddChild(floor);
        return stage;
    }

    private async Task Strike(Node stage)
    {
        _pad = null;
        stage.QueueFree();
        await Ticks(4);
    }

    /// <summary>A foe of <paramref name="scene"/> on its own seeded stream, placed at <paramref name="at"/>, made one of
    /// its kind as the spawner makes it (<paramref name="vary"/>) or left its kind's, as a check places one.</summary>
    private static BaseFoe Make(Node parent, string scene, ulong seed, Vector2 at, int level, bool vary)
    {
        var foe = ResourceLoader.Load<PackedScene>(scene).Instantiate<BaseFoe>();
        foe.Rng = new RandomNumberGenerator { Seed = seed };
        parent.AddChild(foe);
        foe.GlobalPosition = at;
        if (vary) foe.Vary();
        foe.Init(level);
        return foe;
    }

    private static void Discard(BaseFoe foe)
    {
        foe.GetParent()?.RemoveChild(foe);
        foe.Free();
    }

    private static float ContactRangeOf(BaseFoe foe) =>
        (float)typeof(BaseFoe).GetField("ContactRange", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(foe)!;

    // ---------------------------------------------------------------- numbers

    private void ProbeNumbers()
    {
        var lines = new List<string>();
        foreach ((string name, _, string path) in Kinds)
        {
            FoeVarietyNumbers v = Range(path);
            Expect(v.SpeedShare > 0f && v.SpeedShare < 1f && v.SizeShare > 0f && v.SizeShare < 1f,
                $"numbers: {path}.json's variety must turn the rule on, each share in (0, 1) — speed {v.SpeedShare}, size {v.SizeShare}");
            lines.Add($"{name} speed ±{v.SpeedShare:0.##} size ±{v.SizeShare:0.##}");
        }
        // The owner kept the soul's chase at 9 m/s "so Pomegraknight (10 m/s) outruns one and nobody else does":
        // every soul's own chase must keep that.
        SoulNumbers soul = Balance.Load<SoulNumbers>(SoulNumbers.Path);
        float slowest = soul.Chase.SpeedMps * (1f - soul.Variety.SpeedShare), fastest = soul.Chase.SpeedMps * (1f + soul.Variety.SpeedShare);
        List<float> runs = CharacterTable.Protagonists.Select(r => Balance.Section<BodyNumbers>(r.NumbersPath, "body").MoveSpeedMps).OrderByDescending(s => s).ToList();
        Expect(runs.Count >= 2 && fastest < runs[0] && slowest > runs[1],
            $"numbers: every soul's chase ({slowest:0.00}–{fastest:0.00} m/s) must keep the owner's reason for 9 m/s — the fastest protagonist ({runs[0]} m/s) outruns each soul, the next ({(runs.Count > 1 ? runs[1] : 0f)} m/s) none");
        GD.Print("  variety  numbers   " + string.Join(" · ", lines) + $" · a soul chases at {slowest:0.00}–{fastest:0.00} m/s");
    }

    // ---------------------------------------------------------------- spread

    private void ProbeSpread()
    {
        var stage = new Node2D { Name = "Spread" };
        AddChild(stage);
        foreach ((string name, string scene, string path) in Kinds)
        {
            FoeVarietyNumbers v = Range(path);
            var speeds = new List<float>();
            var sizes = new List<float>();
            for (ulong seed = 1; seed <= Many; seed++)
            {
                BaseFoe foe = Make(stage, scene, seed, new Vector2(M(10f), FloorY - M(6f)), 1, vary: true);
                speeds.Add(foe.SpeedVariety);
                sizes.Add(foe.SizeVariety);
                Discard(foe);
            }
            const float hair = 1e-5f;
            Expect(speeds.All(s => s >= 1f - v.SpeedShare - hair && s <= 1f + v.SpeedShare + hair) && sizes.All(s => s >= 1f - v.SizeShare - hair && s <= 1f + v.SizeShare + hair),
                $"spread ({name}): every speed and size must lie inside the file's ranges (±{v.SpeedShare}, ±{v.SizeShare}) — speeds {speeds.Min():0.000}–{speeds.Max():0.000}, sizes {sizes.Min():0.000}–{sizes.Max():0.000}");
            Expect(speeds.Min() < 1f - v.SpeedShare * 0.5f && speeds.Max() > 1f + v.SpeedShare * 0.5f && sizes.Min() < 1f - v.SizeShare * 0.5f && sizes.Max() > 1f + v.SizeShare * 0.5f,
                $"spread ({name}): over {Many} foes the speeds and sizes must reach both ends of their ranges — speeds {speeds.Min():0.000}–{speeds.Max():0.000}, sizes {sizes.Min():0.000}–{sizes.Max():0.000}");
            Expect(speeds.Distinct().Count() >= Many - 2 && sizes.Distinct().Count() >= Many - 2,
                $"spread ({name}): the foes must differ — {speeds.Distinct().Count()} speeds and {sizes.Distinct().Count()} sizes of {Many}");
            Expect(Mathf.Abs(speeds.Average() - 1f) < v.SpeedShare * 0.25f && Mathf.Abs(sizes.Average() - 1f) < v.SizeShare * 0.25f,
                $"spread ({name}): on average a foe is its kind — mean speed {speeds.Average():0.000}, mean size {sizes.Average():0.000}");
            _extremes[name] = ((ulong)(sizes.IndexOf(sizes.Max()) + 1), (ulong)(sizes.IndexOf(sizes.Min()) + 1),
                               (ulong)(speeds.IndexOf(speeds.Max()) + 1), (ulong)(speeds.IndexOf(speeds.Min()) + 1));

            BaseFoe placed = Make(stage, scene, 1, new Vector2(M(10f), FloorY - M(6f)), 1, vary: false);
            Expect(!placed.Varied && placed.SpeedVariety == 1f && placed.SizeVariety == 1f && placed.Scale == Vector2.One
                   && Mathf.IsEqualApprox(placed.HitRadius, M(Balance.Section<FoeBodyNumbers>(path, "body").HitRadiusM)),
                $"spread ({name}): a foe placed by hand, not dealt, must be its kind's (speed ×{placed.SpeedVariety}, size ×{placed.SizeVariety}, scale {placed.Scale})");
            Discard(placed);
            GD.Print($"  variety  spread    {name,-8} {Many} foes: speed ×{speeds.Min():0.000}–{speeds.Max():0.000} (mean {speeds.Average():0.000}) · size ×{sizes.Min():0.000}–{sizes.Max():0.000} (mean {sizes.Average():0.000})");
        }
        stage.QueueFree();
    }

    // ---------------------------------------------------------------- together

    /// <summary>The largest and the smallest foe of each kind beside a twin of its kind's numbers: picture, shape, hit
    /// circle and reach are the twin's times one size; a walker's feet and a flyer's centre are where it was put.</summary>
    private async Task ProbeTogether()
    {
        Node2D stage = Stage();
        var lines = new List<string>();
        var crabs = new List<(BaseFoe Varied, BaseFoe Twin)>();
        float x = M(8f);
        foreach ((string name, string scene, _) in Kinds)
        {
            (ulong big, ulong small, _, _) = _extremes[name];
            foreach (ulong seed in new[] { big, small })
            {
                Vector2 at = new(x, FloorY - M(name == "crab" ? 1f : 6f)), twinAt = at + new Vector2(M(4f), 0f);
                x += M(10f);
                BaseFoe varied = Make(stage, scene, seed, at, 1, vary: true);
                BaseFoe twin = Make(stage, scene, seed, twinAt, 1, vary: false);
                float s = varied.SizeVariety;
                Vector2 pic = varied.GetNode<Sprite2D>("Sprite2D").GlobalScale, picTwin = twin.GetNode<Sprite2D>("Sprite2D").GlobalScale;
                var shape = varied.GetNode<CollisionShape2D>("CollisionShape2D");
                var shapeTwin = twin.GetNode<CollisionShape2D>("CollisionShape2D");
                bool together = (pic - picTwin * s).Length() < 1e-4f
                    && (shape.GlobalScale - shapeTwin.GlobalScale * s).Length() < 1e-4f
                    && Mathf.Abs(varied.HitRadius - twin.HitRadius * s) < 1e-3f
                    && Mathf.Abs(ContactRangeOf(varied) - ContactRangeOf(twin) * s) < 1e-3f;
                Expect(s != 1f && together,
                    $"together ({name} ×{s:0.000}): its picture, collision shape, hit circle and contact reach must be its kind's times its size — picture ×{pic.X / picTwin.X:0.000}, shape ×{shape.GlobalScale.X / shapeTwin.GlobalScale.X:0.000}, hit circle ×{varied.HitRadius / twin.HitRadius:0.000}, reach ×{ContactRangeOf(varied) / ContactRangeOf(twin):0.000}");
                if (shape.Shape is CircleShape2D circle)
                    Expect(Mathf.Abs(circle.Radius * shape.GlobalScale.X - varied.HitRadius) < 0.01f,
                        $"together ({name} ×{s:0.000}): its body is its hit circle — the circle is {Mm(circle.Radius * shape.GlobalScale.X)} m, the hit radius {Mm(varied.HitRadius)} m");
                if (name == "crab")
                {
                    float boxBottom = shape.GlobalPosition.Y + ((RectangleShape2D)shape.Shape).Size.Y * 0.5f * shape.GlobalScale.Y;
                    Expect(Mathf.Abs((varied.Feet.Y - at.Y) - (twin.Feet.Y - twinAt.Y)) < 0.01f && Mathf.Abs(boxBottom - varied.Feet.Y) < 0.01f,
                        $"together (crab ×{s:0.000}): its feet — the bottom of its box — must be where its kind's are when put down at the same point ({Mm(varied.Feet.Y - at.Y)} m under the point, its kind's {Mm(twin.Feet.Y - twinAt.Y)} m; box bottom {Mm(boxBottom - varied.Feet.Y)} m from its feet)");
                    crabs.Add((varied, twin));
                }
                else
                    Expect((varied.GlobalPosition - at).Length() < 0.01f, $"together ({name} ×{s:0.000}): a flyer keeps its centre where it was put (moved {Mm((varied.GlobalPosition - at).Length())} m)");
                lines.Add($"{name} ×{s:0.000}");
            }
        }
        // Set down 1 m over the floor, the crabs land on it, the bottoms of their boxes on its top.
        bool landed = await Until(() => crabs.All(c => c.Varied.IsOnFloor() && c.Twin.IsOnFloor()), TicksFor(3f));
        await Ticks(4);
        Expect(landed, "together: premise — the crabs set down over the floor land on it");
        foreach ((BaseFoe varied, BaseFoe twin) in crabs)
            Expect(Mathf.Abs(varied.Feet.Y - FloorY) < 1.5f && Mathf.Abs(twin.Feet.Y - FloorY) < 1.5f,
                $"together (crab ×{varied.SizeVariety:0.000}): it stands with its feet on the floor — {Mm(FloorY - varied.Feet.Y)} m over it (its kind's: {Mm(FloorY - twin.Feet.Y)} m)");
        GD.Print("  variety  together  picture, shape, hit circle and reach scale as one, feet or centre where put: " + string.Join(" · ", lines));
        await Strike(stage);
    }

    // ---------------------------------------------------------------- speed

    private async Task ProbeSpeeds()
    {
        var lines = new List<string>();
        float spd1 = FoeStats.ForLevel(1).SpdMult;
        foreach ((string name, string scene, string path) in Kinds)
        {
            float kind = M(Balance.Section<FoeBodyNumbers>(path, "body").MoveSpeedMps) * spd1;
            (_, _, ulong fast, ulong slow) = _extremes[name];
            foreach (ulong seed in new[] { fast, slow })
            {
                Node2D stage = Stage();
                Vector2 at = new(M(60f), FloorY - M(name == "crab" ? 1f : 6f));
                BaseFoe foe = Make(stage, scene, seed, at, 1, vary: true);
                float speed;
                if (name == "crab")
                {
                    await Until(() => foe.IsOnFloor(), TicksFor(2f));
                    await Ticks(10);
                    float x0 = foe.GlobalPosition.X;
                    await Ticks(30);
                    speed = Mathf.Abs(foe.GlobalPosition.X - x0) / (30 * Tick);
                }
                else if (name == "seagull")
                {
                    await Ticks(60);   // up to its cruise (it steers at a third of a fighter's acceleration)
                    float x0 = foe.GlobalPosition.X;
                    await Ticks(30);
                    speed = Mathf.Abs(foe.GlobalPosition.X - x0) / (30 * Tick);
                }
                else
                {
                    // Wandering, it flies straight at a point at its speed: its fastest tick is that speed.
                    speed = 0f;
                    Vector2 last = foe.GlobalPosition;
                    for (int t = 0; t < 120; t++)
                    {
                        await Ticks(1);
                        speed = Mathf.Max(speed, foe.GlobalPosition.DistanceTo(last) / Tick);
                        last = foe.GlobalPosition;
                    }
                }
                float want = kind * foe.SpeedVariety;
                Expect(Mathf.Abs(speed - want) <= want * 0.01f,
                    $"speed ({name} ×{foe.SpeedVariety:0.000}): it {(name == "soul" ? "wanders" : name == "crab" ? "walks" : "flies")} at its kind's {Mm(kind)} m/s times its own, {Mm(want)} m/s — measured {Mm(speed)} m/s");
                lines.Add($"{name} ×{foe.SpeedVariety:0.000} {Mm(speed)} m/s");
                await Strike(stage);
            }
        }

        // A soul's chase, a speed no level changes, is its own too.
        SoulNumbers soul = Balance.Load<SoulNumbers>(SoulNumbers.Path);
        foreach (ulong seed in new[] { _extremes["soul"].Fast, _extremes["soul"].Slow })
        {
            Node2D stage = Stage();
            var player = ResourceLoader.Load<PackedScene>("res://Scenes/Pomegraknight.tscn").Instantiate<CharacterController>();
            stage.AddChild(player);
            var standing = new Vector2(M(67f), FloorY - M(1f));
            player.GlobalPosition = standing;
            player.SetSpawnPoint(standing);
            _pad = new VirtualPad();
            player.UseControls(_pad);
            player.Invincible = true;
            await Ticks(2);
            BaseFoe foe = Make(stage, SoulScene, seed, new Vector2(M(60f), FloorY - M(1f)), 2, vary: true);
            await Ticks(6);
            Vector2 a = foe.GlobalPosition;
            await Ticks(20);
            float speed = foe.GlobalPosition.DistanceTo(a) / (20 * Tick), want = M(soul.Chase.SpeedMps) * foe.SpeedVariety;
            Expect(foe.Aggroed && Mathf.Abs(speed - want) <= want * 0.005f,
                $"speed (soul ×{foe.SpeedVariety:0.000}): it chases at {soul.Chase.SpeedMps} m/s times its own, {Mm(want)} m/s — measured {Mm(speed)} m/s (chasing: {foe.Aggroed})");
            lines.Add($"soul chases ×{foe.SpeedVariety:0.000} {Mm(speed)} m/s");
            await Strike(stage);
        }
        GD.Print("  variety  speed     " + string.Join(" · ", lines));
    }

    // ---------------------------------------------------------------- babies

    private async Task ProbeBabies()
    {
        var crabScene = ResourceLoader.Load<PackedScene>(CrabScene);
        var litters = new List<List<(float Speed, float Size, bool Varied)>>();
        foreach (bool vary in new[] { true, true, false })
        {
            Node2D stage = Stage();
            var parent = (CrabFoe)Make(stage, CrabScene, 4242, new Vector2(M(60f), FloorY - M(1f)), 4, vary);
            parent.BabyCrabScene = crabScene;
            await Ticks(3);
            parent.TakeHit(new HitInfo(99999f), parent.GlobalPosition);
            await Ticks(2);
            var babies = stage.GetChildren().OfType<CrabFoe>().Where(c => Alive(c) && c.SpawnedByDeath).ToList();
            Expect(babies.Count == Balance.Load<CrabNumbers>(CrabNumbers.Path).Skill1.Babies,
                $"babies: premise — a level-4 crab that dies leaves its litter ({babies.Count} babies)");
            litters.Add(babies.Select(b => (b.SpeedVariety, b.SizeVariety, b.Varied)).ToList());
            await Strike(stage);
        }
        List<(float Speed, float Size, bool Varied)> first = litters[0], again = litters[1], placed = litters[2];
        Expect(first.Count >= 2 && first.All(b => b.Varied && b.Size != 1f && b.Speed != 1f) && first.Select(b => b.Size).Distinct().Count() == first.Count,
            $"babies: a crab dealt one of its kind has babies each of their own — sizes {string.Join(", ", first.Select(b => b.Size.ToString("0.000")))}");
        Expect(first.SequenceEqual(again), "babies: the same parent's litter is the same, varieties and all");
        Expect(placed.All(b => !b.Varied && b.Size == 1f && b.Speed == 1f), "babies: a crab placed by hand has babies of its kind's numbers");
        GD.Print($"  variety  babies    a dealt crab's litter: {string.Join(", ", first.Select(b => $"×{b.Speed:0.000} fast, ×{b.Size:0.000} big"))}; a placed crab's: its kind's");
    }

    // ---------------------------------------------------------------- the spawner

    private async Task<GameManager> Arena(string map, MissionType mission = MissionType.Collection, int nodeLevel = 1, int foeLevel = 1)
    {
        var arena = ResourceLoader.Load<PackedScene>("res://Scenes/Arena.tscn").Instantiate<GameManager>();
        arena.DebugMission = mission;
        arena.DebugNodeLevel = nodeLevel;
        arena.DebugFoeLevel = foeLevel;
        arena.DebugBossId = "";
        arena.DebugCombatMapPath = ProjectSettings.GlobalizePath(map);
        arena.PreCombatCountdownSeconds = 0.2f;
        AddChild(arena);
        await Until(() => arena.Spawner != null && arena.Spawner.SpawnGateOpen, TicksFor(3f));
        await Ticks(2);
        CharacterController.LocalPlayer?.SetInvincible("check", true);
        arena.Spawner.Enabled = false;   // nothing but what the check spawns
        return arena;
    }

    /// <summary>What one dealt foe is, as the pin writes it: its kind, the X it was put at, the height a body of
    /// its kind keeps (a walker's feet, a flyer's centre), and the low 16 bits of the seed its own stream got.</summary>
    private static string Pin(BaseFoe foe)
    {
        string kind = foe is SoulFoe ? "S" : foe is SeagullFoe ? "G" : foe is CrabFoe ? "C" : "?";
        float y = foe is CrabFoe ? foe.Feet.Y : foe.GlobalPosition.Y;
        return $"{kind}{Mathf.RoundToInt(foe.GlobalPosition.X)}:{Mathf.RoundToInt(y)}:{foe.Rng.Seed & 0xFFFF:x4}";
    }

    /// <summary>A foe's own stream has made exactly the one draw a foe makes before it is placed (its heading).</summary>
    private static bool OwnStreamUntouched(BaseFoe foe)
    {
        var fresh = new RandomNumberGenerator { Seed = foe.Rng.Seed };
        fresh.Randf();
        return foe.Rng.State == fresh.State;
    }

    /// <summary>24 foes from a spawner of our own on the arena, dealing from <paramref name="seed"/>; all stay in the
    /// tree until cleared (a gull is placed by the gulls already there).</summary>
    private static List<BaseFoe> Deal(GameManager arena, string seed, int crab, int gull, int soul)
    {
        var spawner = new FoeSpawner(arena, new DetRandom(seed));
        spawner.SetComposition(crab, gull, soul);
        spawner.OpenSpawnGate();
        var made = new List<BaseFoe>();
        for (int i = 0; i < 24; i++) made.Add(spawner.SpawnOne(1));
        return made;
    }

    private async Task Clear(List<BaseFoe> foes)
    {
        foreach (BaseFoe foe in foes) if (Alive(foe)) foe.QueueFree();
        await Ticks(3);
    }

    private async Task ProbeSpawner()
    {
        foreach ((string map, string seed, int crab, int gull, int soul, string[] pinned) in PinnedDeals)
        {
            string name = map.GetFile().GetBaseName();
            GameManager arena = await Arena(map);

            List<BaseFoe> first = Deal(arena, seed, crab, gull, soul);
            List<string> dealt = first.Select(f => f == null ? "none" : Pin(f)).ToList();
            Expect(dealt.SequenceEqual(pinned),
                $"spawner ({name}): what the seed '{seed}' deals has not moved — kinds, nests, heights and each foe's own seed as before the variety; dealt\n      \"" +
                string.Join("\", \"", dealt) + "\"");
            Expect(first.All(f => f != null && OwnStreamUntouched(f)), $"spawner ({name}): a dealt foe's own stream has made only the draw it made before (its heading): the variety drew nothing from it");
            Expect(first.All(f => f != null && f.Varied), $"spawner ({name}): every foe the spawner deals is made one of its kind");
            var varieties = first.Select(f => (f?.SpeedVariety ?? 0f, f?.SizeVariety ?? 0f)).ToList();
            await Clear(first);

            List<BaseFoe> again = Deal(arena, seed, crab, gull, soul);
            Expect(again.Select(f => f == null ? "none" : Pin(f)).SequenceEqual(dealt) && again.Select(f => (f?.SpeedVariety ?? 0f, f?.SizeVariety ?? 0f)).SequenceEqual(varieties),
                $"spawner ({name}): the same seed deals the same foes, each of the same speed and size");
            await Clear(again);

            List<BaseFoe> other = Deal(arena, seed + "-other", crab, gull, soul);
            int differ = other.Zip(varieties, (f, v) => f != null && (f.SpeedVariety != v.Item1 || f.SizeVariety != v.Item2)).Count(d => d);
            Expect(differ >= 20, $"spawner ({name}): another seed deals foes of other speeds and sizes ({differ} of 24 differ)");
            await Clear(other);

            GD.Print($"  variety  spawner   {name,-16} '{seed}': the pin holds; again the same; another seed {differ}/24 other; sizes ×{varieties.Min(v => v.Item2):0.000}–{varieties.Max(v => v.Item2):0.000}");
            arena.QueueFree();
            await Ticks(4);
        }
    }

    /// <summary>The arena's own spawner on a shipped map: its crabs keep their feet where its nests put them and land on
    /// the ground under them.</summary>
    private async Task ProbeArenaFeet()
    {
        GameManager arena = await Arena(VkMap);
        var crabs = new List<CrabFoe>();
        for (int i = 0; i < 10; i++)
        {
            CrabFoe crab = arena.Spawner.SpawnCrab(1);
            if (crab != null) crabs.Add(crab);
        }
        Expect(crabs.Count == 10, $"arena: premise — the arena's spawner deals ten crabs ({crabs.Count})");
        Expect(crabs.Any(c => c.SizeVariety > 1f) && crabs.Any(c => c.SizeVariety < 1f), "arena: premise — larger and smaller crabs among them");
        // Where its kind's feet would be, put at its nest: the nest's point and its kind's foot offset (its own, unscaled).
        List<Vector2> nests = arena.EnemySpawnPoints.Select(p => p.Position).ToList();
        bool atNests = crabs.All(c =>
        {
            float kindFoot = (c.Feet.Y - c.GlobalPosition.Y) / c.Scale.Y;
            return nests.Any(n => Mathf.Abs(n.X - c.GlobalPosition.X) < 0.5f && Mathf.Abs(n.Y + kindFoot - c.Feet.Y) < 0.5f);
        });
        Expect(atNests, "arena: each crab's feet are where its kind's would be, put at its nest");
        bool landed = await Until(() => crabs.All(c => !Alive(c) || c.IsOnFloor()), TicksFor(4f));
        await Ticks(4);
        PhysicsDirectSpaceState2D space = GetWorld2D().DirectSpaceState;
        uint solid = (1u << (Units.LayerGround - 1)) | (1u << (Units.LayerPlatform - 1));
        string off = "";
        foreach (CrabFoe crab in crabs)
        {
            if (!Alive(crab)) continue;
            var hit = space.IntersectRay(PhysicsRayQueryParameters2D.Create(crab.Feet - new Vector2(0f, M(0.25f)), crab.Feet + new Vector2(0f, M(0.5f)), solid));
            float gap = hit.Count > 0 ? hit["position"].AsVector2().Y - crab.Feet.Y : float.MaxValue;
            if (!crab.IsOnFloor() || Mathf.Abs(gap) > 2f) off += $" ×{crab.SizeVariety:0.000} at {Mm(crab.GlobalPosition.X)} m: {(hit.Count > 0 ? Mm(gap) + " m" : "no ground")};";
        }
        Expect(landed && off.Length == 0, $"arena: every crab lands with its feet on the ground under it —{off}");
        GD.Print($"  variety  arena     {crabs.Count} crabs from {VkMap.GetFile()}'s nests, sizes ×{crabs.Min(c => c.SizeVariety):0.000}–{crabs.Max(c => c.SizeVariety):0.000}: feet at the nests' points, then on the ground");
        foreach (CrabFoe crab in crabs) if (Alive(crab)) crab.QueueFree();
        arena.QueueFree();
        await Ticks(4);
    }

    // ---------------------------------------------------------------- excluded

    /// <summary>A boss fight that names no boss fields the stand-in crab: exactly its file's size, not one of a kind.</summary>
    private async Task ProbeStandIn()
    {
        GameManager arena = await Arena(VkMap, MissionType.Boss, nodeLevel: 4, foeLevel: 4);
        BossCrab standIn = null;
        for (int t = 0; t < TicksFor(4f) && standIn == null; t++)
        {
            await Ticks(1);
            standIn = GetTree().GetNodesInGroup("foe").OfType<BossCrab>().FirstOrDefault(c => Alive(c));
        }
        Expect(standIn != null, "stand-in: premise — a boss fight that names no boss fields the stand-in crab");
        if (standIn != null)
        {
            float size = Balance.Load<BossCrabNumbers>(BossCrabNumbers.Path).Boss.SizeMult;
            Expect(!standIn.Varied && standIn.SpeedVariety == 1f && standIn.SizeVariety == 1f && standIn.Scale.IsEqualApprox(new Vector2(size, size)),
                $"stand-in: the boss stand-in is exactly its file's size ×{size}, not one of a kind (scale {standIn.Scale}, speed ×{standIn.SpeedVariety}, size ×{standIn.SizeVariety})");
            GD.Print($"  variety  stand-in  the boss crab: scale {standIn.Scale.X:0.###}, not varied");
        }
        arena.QueueFree();
        await Ticks(4);
    }
}
