namespace Fableland.MapCreation.Dev;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Godot;
using Fableland.Debug;
using Fableland.Map;
using Fableland.Liquids;
using Fableland.MapCreation.Data;
using Fableland.MapCreation.Runtime;
using Fableland.Missions;

/// <summary>
/// Headless check of WHERE every shipped map's goals stand (`Docs/MapCreation.gdd` §9, "Where a goal may stand";
/// the owner, 2026-12-13: "Check each map, if their goals are set in the reasonable places"):
/// <code>Godot --headless --path . res://Scenes/MapCreation/GoalPlacesCheck.tscn [-- --table=/abs/file.md]</code>
/// Every map of `res://Maps` a run can be dealt is built as the run builds it (<see cref="CombatMapRuntime"/>) and,
/// for every mission it serves (claim, protect, destroy, boss), the points that mission is given
/// (<see cref="CombatMapBuild.LevelGoalsFor"/>) are judged:
/// 1. <b>In the map</b>: the goal's 2 m body inside the map's rectangle (the camera's limits, the sealed walls).
/// 2. <b>Not in the ground</b>: what the mission puts there (a core, the protect core, an objective, the boss) is
///    not inside solid ground.
/// 3. <b>Standing</b>: what must stand - the protect core, a destroy objective (it falls), a boss on its perch -
///    has ground or a one-way under its feet; a wonder core may hover, if a body can touch it (5).
/// 4. <b>Fair</b>: its body overlaps no hazard and no Vine Zone (a zone whose dealt obstacles could box it in); a
///    basin a liquid fills and a volume a body swims in are noted, not failed.
/// 5. <b>Reached</b>: from the player's spawn, the least able protagonist touches it (a reach model on the built
///    colliders, after `KhMapsCheck`'s: each protagonist's measured, HELD jump less 0.15 m and its run less 5 %,
///    eleven ways to leave a top and the tap jump, one jump, no sliding up walls, never into a hazard; a volume a
///    body swims in is entered, swum through, and left out of its bottom, its sides, or its top by the jump
///    measured for its tuning in real physics — entered and left by the body's ground point, as the game does since
///    2026-12-14: in once the point is inside, out once it is the edge margin outside). A goal on a moving part
///    (a windmill's sail, a boat) must be in reach at some moment of every 12 s, a wonder core's life.
/// 6. <b>Clear of the spawns</b>: 2 m or more from the player's spawn; a protect core or a destroy objective 2 m or
///    more from every foe nest (a foe born closer is already in the core's contact range).
/// 7. <b>Enough places, spread</b>: a collection keeps three cores out and moves each after 12 s, so it needs four
///    distinct points spanning half the map's width; a destroy deals up to five objectives (LV5), so it needs five
///    distinct points; a boss arena two perches.
/// Exits 0 when everything holds. The numbers are the rule's (mine; the owner's to change), named below.
/// </summary>
public partial class GoalPlacesCheck : Node
{
    // ── The rule's numbers (MapCreation.gdd §9; mine, the owner's to change) ─────────────────────────────────
    private const float SpawnClear = 2f;       // m between a goal's point and the player's spawn point (a body and a core's width)
    private const float NestClear = 2f;        // m between a protect core's / destroy objective's point and a foe nest (ProtectCore.ContactRange)
    private const float FloatMax = 0.5f;       // m: what must stand has ground at most this far under its feet
    private const float Distinct = 1f;         // m: two points closer than this are one place
    private const float SpreadShare = 0.5f;    // a collection's points span at least this share of the map's width
    private const float TouchGrow = 0.5f;      // m: a body that comes this close to an objective or a boss can hit it

    // ── What the missions put on a point (their scenes and code) ─────────────────────────────────────────────
    private const float CoreHalf = 30f / 64f;           // WonderCorePickup.tscn: a 60 px box, centred on the point
    private const float ProtectHalf = 1f;               // the protect core: a body within a metre of it guards it
    private const float ObjectiveHalf = 44f / 64f;      // DestroyObjective.tscn: an 88 px box, centred on the point
    private const float BodyHalfW = 0.75f, BodyH = 2f;  // a 2 m body (a marker's box: its point is its centre)

    // ── The reach model (KhMapsCheck's terms) ───────────────────────────────────────────────────────────────
    private const int SpeedUp = 8;
    private const float Tick = 1f / 60f;
    private const float R = 0.125f;            // the raster's cell, m
    private const float S = 0.25f;             // samples along the ground, m
    private const float RiseLess = 0.15f;      // the model's jump, under the measured
    private const float SpeedShare = 0.95f;    // the model's run, of the measured
    private const float Touch = 0.15f;         // kept from a placed obstacle
    private const float StepUp = 0.13f;        // a walk climbs this much between samples (a 1:2 slope; the lip tolerance)
    private const float StepDown = 0.19f;      // and steps down this much (the floor snap)
    private const float Above = 12f;           // m of sky over a map's top a jump may use (the walls rise past it)
    private const float Eps = 1e-3f;
    private const float Sample = 0.5f;         // s between the poses of a goal on a moving part
    private const float Watch = 60f;           // s of a moving part watched
    private static float PPM => Units.PixelsPerMeter;

    private readonly List<string> _problems = new();
    private readonly List<string> _notes = new();
    private readonly StringBuilder _table = new();
    private int _checks, _points, _failedPoints;
    private string _tablePath, _dump;
    private readonly List<(string Goal, string Point, string Where, string Verdict, string Why)> _rows = new();   // one map's table

    /// <summary>`--dump=ID`: the map as text, a character a metre (half a metre across): `#` ground, `=` a one-way,
    /// `~` a volume a body swims in, `^` a hazard, `*` a stand the least able body got to, `S` the spawn, letters
    /// the goals (a, b, c ... in the order printed, upper case when reached).</summary>
    private void Dump(Geo g, Reach model, List<Target> targets)
    {
        int cols = Mathf.CeilToInt(g.W * 2f), rows = Mathf.CeilToInt(g.H);
        var grid = new char[rows, cols];
        for (int y = 0; y < rows; y++)
            for (int x = 0; x < cols; x++)
            {
                float cx = (x + 0.5f) * 0.5f, cy = y + 0.5f;
                char c = ' ';
                if (g.Soft.Count(cx - 0.2f, cy - 0.4f, cx + 0.2f, cy + 0.4f, false) > 0) c = '~';
                if (g.Hazard.Count(cx - 0.2f, cy - 0.4f, cx + 0.2f, cy + 0.4f, false) > 0) c = '^';
                if (g.Solid.Count(cx - 0.2f, cy - 0.4f, cx + 0.2f, cy + 0.4f, false) > 4) c = '#';
                grid[y, x] = c;
            }
        foreach (Seg s in g.OneWays)
            for (float x = s.X0; x < s.X1; x += 0.5f)
            {
                int cx = Mathf.FloorToInt(x * 2f), cy = Mathf.FloorToInt(s.Y);
                if (cx >= 0 && cx < cols && cy >= 0 && cy < rows) grid[cy, cx] = '=';
            }
        for (int i = 0; i < model.StateCount; i++)
            if (model.Seen != null && model.Seen[i])
            {
                (float x, float y) = model.StandAt(i);
                int cx = Mathf.FloorToInt(x * 2f), cy = Mathf.FloorToInt(y - 0.5f);
                if (cx >= 0 && cx < cols && cy >= 0 && cy < rows && grid[cy, cx] == ' ') grid[cy, cx] = '*';
            }
        int n = 0;
        foreach (Target t in targets.Where(t => t.Path == null).GroupBy(t => t.Point).Select(gr => gr.First()))
        {
            int cx = Mathf.FloorToInt(t.Point.Point.X * 2f), cy = Mathf.FloorToInt(t.Point.Point.Y);
            char c = (char)((t.Reached ? 'A' : 'a') + n % 26);
            GD.Print($"  dump   {c} = {t.Point.Label} at ({t.Point.Point.X:0.#}, {t.Point.Point.Y:0.#}) {(t.Reached ? "reached" : "missed")}");
            n++;
            if (cx >= 0 && cx < cols && cy >= 0 && cy < rows) grid[cy, cx] = c;
        }
        {
            int cx = Mathf.FloorToInt(g.Spawn.X * 2f), cy = Mathf.FloorToInt(g.Spawn.Y);
            if (cx >= 0 && cx < cols && cy >= 0 && cy < rows) grid[cy, cx] = 'S';
        }
        for (int y = 0; y < rows; y++)
        {
            var line = new StringBuilder();
            for (int x = 0; x < cols; x++) line.Append(grid[y, x]);
            GD.Print($"  dump {y,3} |{line}|");
        }
    }

    public override async void _Ready()
    {
        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--table=")) _tablePath = arg["--table=".Length..];
            if (arg.StartsWith("--dump=")) _dump = arg["--dump=".Length..];   // a map's raster as text, with what the least able body reached
        }
        int ticksPerSecond = Engine.PhysicsTicksPerSecond;
        double timeScale = Engine.TimeScale;
        var bodies = new List<Body>();
        try
        {
            Engine.PhysicsTicksPerSecond = ticksPerSecond * SpeedUp;
            Engine.TimeScale = SpeedUp;
            InputDefaults.Ensure();
            await Ticks(2);
            foreach ((string id, string scene) in ProtagonistRoster.Entries) bodies.Add(await Measure(id, scene));
            if (bodies.Count == ProtagonistRoster.Entries.Length)
            {
                Body least = Body.LeastOf(bodies);
                GD.Print("  bodies " + string.Join(" · ", bodies.Select(b =>
                    $"{b.Name} rises {b.Rise:0.00} m, runs {b.Speed:0.0} m/s, box {2f * b.HalfW:0.00} x {b.Height:0.00} m")));
                GD.Print($"  least  rises {least.Rise:0.00} m (tap {least.Rise * least.TapShare:0.00}), runs {least.Speed:0.0} m/s, " +
                         $"box {2f * least.HalfW:0.00} x {least.Height:0.00} m: the model uses {least.ModelRise:0.00} m and {least.ModelSpeed:0.0} m/s");
                CheckRule();
                _slowestScene = ProtagonistRoster.Entries[bodies.IndexOf(bodies.OrderBy(b => b.Speed).First())].ScenePath;
                foreach (CombatMapSelection map in CombatMapCatalog.AllPlayable(includeUserMaps: false))
                {
                    if (!CombatMapCatalog.IsShipped(map)) continue;
                    await CheckMap(map, least, bodies);
                }
                GD.Print("  volumes a swimmer leaves by a jump that clears its surface by " + string.Join(" · ",
                    _exits.Select(e => $"{e.Value.Name} {e.Value.Clear:0.0} m")));
            }
        }
        catch (Exception e)
        {
            _problems.Add("the check threw: " + e);
        }
        finally
        {
            Engine.PhysicsTicksPerSecond = ticksPerSecond;
            Engine.TimeScale = timeScale;
            foreach (string action in new[] { "move_left", "move_right", "jump", InputDefaults.MoveUp })
                if (InputMap.HasAction(action)) Input.ActionRelease(action);
        }

        foreach (string note in _notes) GD.Print("NOTE  " + note);
        foreach (string problem in _problems) GD.Print("FAIL  " + problem);
        if (!string.IsNullOrEmpty(_tablePath))
        {
            File.WriteAllText(_tablePath, _table.ToString());
            GD.Print($"  table  written to {_tablePath}");
        }
        GD.Print(_problems.Count == 0
            ? $"GoalPlacesCheck: OK ({_checks} checks, {_points} goal points, {_notes.Count} notes)"
            : $"GoalPlacesCheck: {_problems.Count} problem(s) in {_checks} checks ({_failedPoints} of {_points} goal points wrong, {_notes.Count} notes)");
        GetTree().Quit(_problems.Count == 0 ? 0 : 1);
    }

    private bool Expect(bool ok, string what)
    {
        _checks++;
        if (!ok) _problems.Add(what);
        return ok;
    }

    private async Task Ticks(int count)
    {
        for (int i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }

    /// <summary>The rule's own premises: what the missions put out, read from their code, so a change there
    /// is a change here.</summary>
    private void CheckRule()
    {
        Expect(CollectionMission.Concurrent == 3 && Mathf.IsEqualApprox(CollectionMission.DespawnTime, 12f),
            $"rule: a collection keeps {CollectionMission.Concurrent} cores out, each for {CollectionMission.DespawnTime} s - the rule counts on 3 and 12 s");
        Expect(MostObjectives() == 5, $"rule: a destroy deals at most {MostObjectives()} objectives - the rule counts on 5");
    }

    private static int MostObjectives() => new[] { 1, 2, 3, 5 }.Max(MissionTable.DestroyObjectives);

    // ── The volumes a body swims in: how far a jump out of each clears its surface ─────────────────────────

    /// <summary>A volume's tuning, as its built node carries it: what decides how a swimmer leaves it.</summary>
    private readonly record struct Tuning(float Stagnation, float GravityIndex, float Damping, float GravityScale, float Sink, float Drag);

    private static Tuning TuningOf(SoftVolume v) => new(R3(v.StagnationIndex), R3(v.GravityIndex), R3(v.ExternalDampingMult),
        R3(v.GravityScale), R3(v.SinkSpeed), R3(v.Drag));

    private static float R3(float f) => Mathf.Round(f * 1000f) / 1000f;

    private readonly Dictionary<Tuning, (string Name, float Clear)> _exits = new();

    private string _slowestScene;

    /// <summary>How far above a volume's surface the slowest protagonist's feet get leaving it by its top: measured in
    /// real physics, in a 5 m deep volume of that tuning on a floor, the best of three ways - a stroke from the surface
    /// (Up held), the same and a second press as the jump's cooldown ends (inside a volume the charge is refilled every
    /// tick, so the press is a stroke there, or the coyote grace's ground jump just out of it: the "cloud jump chain"),
    /// and two presses from the volume's floor - less the model's 0.15 m. Below zero: nothing takes it out of the top.</summary>
    private async Task<float> ExitOf(Tuning tuning, string name)
    {
        if (_exits.TryGetValue(tuning, out (string Name, float Clear) known)) return known.Clear;
        float best = float.NegativeInfinity;
        for (int way = 0; way < 3; way++)
            best = Mathf.Max(best, await ExitApex(tuning, _slowestScene, way));
        float clear = best - RiseLess;
        _exits[tuning] = (name, clear);
        return clear;
    }

    private async Task<float> ExitApex(Tuning tuning, string scenePath, int way)
    {
        var stage = new Node2D { Name = "ExitProbe", Position = new Vector2(Units.Px(400f), 0f) };
        AddChild(stage);
        float floorY = Units.Px(30f), depth = Units.Px(5f);
        var floor = new StaticBody2D { Position = new Vector2(0f, floorY + Units.Px(2f)), CollisionLayer = 0, CollisionMask = 0 };
        floor.SetCollisionLayerValue(Units.LayerGround, true);
        floor.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = new Vector2(Units.Px(40f), Units.Px(4f)) } });
        stage.AddChild(floor);
        var volume = ResourceLoader.Load<PackedScene>("res://Scenes/SoftVolume.tscn").Instantiate<SoftVolume>();
        volume.StagnationIndex = tuning.Stagnation;
        volume.GravityIndex = tuning.GravityIndex;
        volume.ExternalDampingMult = tuning.Damping;
        volume.GravityScale = tuning.GravityScale;
        volume.SinkSpeed = tuning.Sink;
        volume.Drag = tuning.Drag;
        volume.IsMedium = true;
        volume.Swimmable = true;
        volume.ConfigureRuntimeCollision(new List<Shape2D> { new RectangleShape2D { Size = new Vector2(Units.Px(10f), depth) } },
            new List<Vector2> { Vector2.Zero });
        volume.Position = new Vector2(0f, floorY - depth / 2f);
        stage.AddChild(volume);

        var body = ResourceLoader.Load<PackedScene>(scenePath).Instantiate<CharacterController>();
        stage.AddChild(body);
        CollisionShape2D shape = body.GetChildren().OfType<CollisionShape2D>().FirstOrDefault(s => !s.Disabled);
        Rect2 box = shape?.Shape?.GetRect() ?? new Rect2(-Units.Px(0.75f), -Units.Px(1f), Units.Px(1.5f), Units.Px(2f));
        float headOff = (shape?.Position.Y ?? 0f) + box.Position.Y, feetOff = (shape?.Position.Y ?? 0f) + box.End.Y;
        var at = new Vector2(0f, floorY - Units.Px(0.1f) - feetOff);
        body.GlobalPosition = at + stage.Position;
        body.SetSpawnPoint(at + stage.Position);
        body.Invincible = true;
        await Ticks(10);
        float surface = floorY - depth;
        if (way < 2)
        {
            // swim up to the surface and rest there, head out
            Input.ActionPress(InputDefaults.MoveUp);
            for (int i = 0; i < 480 && body.Position.Y + headOff > surface; i++) await Ticks(1);
            await Ticks(20);
        }
        int cooldown = Mathf.CeilToInt(body.JumpCooldown * 60f) + 1;
        float top = body.Position.Y + feetOff;
        Input.ActionPress("jump");
        for (int i = 0; i < 150; i++)
        {
            await Ticks(1);
            top = Mathf.Min(top, body.Position.Y + feetOff);
            if (way > 0 && i == 2) Input.ActionRelease("jump");
            if (way > 0 && i == cooldown) Input.ActionPress("jump");   // the second press, held to the top
        }
        Input.ActionRelease("jump");
        Input.ActionRelease(InputDefaults.MoveUp);
        stage.QueueFree();
        await Ticks(2);
        return (surface - top) / PPM;
    }

    // ── The protagonists ────────────────────────────────────────────────────────────────────────────────────

    /// <summary>A body's movement, as measured, and the reach model's share of it.</summary>
    private sealed class Body
    {
        public string Name;
        public float HalfW, Height;          // its box, m
        public float Speed, Rise;            // measured: m/s, m (the held jump)
        public float AirAccel, AirFriction, G, TapShare;
        public float ModelSpeed => Speed * SpeedShare;
        public float ModelRise => Rise - RiseLess;
        public float V0 => Mathf.Sqrt(2f * G * ModelRise);
        public float TapV0 => Mathf.Sqrt(2f * G * ModelRise * TapShare);

        /// <summary>A body less able than every protagonist in every number: the lowest jump, the slowest run, the
        /// widest and tallest box, the weakest steering, the strongest pull.</summary>
        public static Body LeastOf(List<Body> all) => new()
        {
            Name = "the least able",
            HalfW = all.Max(b => b.HalfW), Height = all.Max(b => b.Height),
            Speed = all.Min(b => b.Speed), Rise = all.Min(b => b.Rise),
            AirAccel = all.Min(b => b.AirAccel), AirFriction = all.Max(b => b.AirFriction),
            G = all.Max(b => b.G), TapShare = all.Min(b => b.TapShare),
        };
    }

    private async Task<Body> Measure(string name, string scenePath)
    {
        var stage = new Node2D { Name = "Measure" };
        AddChild(stage);
        float floorY = Units.Px(20f);
        var floor = new StaticBody2D { Position = new Vector2(Units.Px(60f), floorY + Units.Px(2f)), CollisionLayer = 0, CollisionMask = 0 };
        floor.SetCollisionLayerValue(Units.LayerGround, true);
        floor.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = new Vector2(Units.Px(240f), Units.Px(4f)) } });
        stage.AddChild(floor);

        var body = ResourceLoader.Load<PackedScene>(scenePath).Instantiate<CharacterController>();
        stage.AddChild(body);
        var at = new Vector2(0f, floorY - Units.Px(1.1f));
        body.GlobalPosition = at;
        body.SetSpawnPoint(at);
        body.Invincible = true;
        await Ticks(45);

        CollisionShape2D shape = body.GetChildren().OfType<CollisionShape2D>().FirstOrDefault(s => !s.Disabled);
        Vector2 size = shape?.Shape switch
        {
            RectangleShape2D r => r.Size * shape.Scale.Abs(),
            CapsuleShape2D c => new Vector2(c.Radius * 2f, c.Height) * shape.Scale.Abs(),
            _ => new Vector2(Units.Px(1.5f), Units.Px(2f)),
        };
        Expect(shape != null, $"{name}: has a body shape");
        float bottom = (shape?.Position.Y ?? 0f) + size.Y / 2f;
        float Feet() => body.GlobalPosition.Y + bottom;
        float rest = Feet();
        Expect(Mathf.Abs(rest - floorY) < Units.Px(0.1f), $"{name}: stands on the floor ({(rest - floorY) / PPM:0.00} m off)");

        // The jump is HELD to its top (v0.22.1: a tap is 0.6 of it): the design's whole jump.
        Input.ActionPress("move_right");
        await Ticks(40);
        float x0 = body.GlobalPosition.X;
        await Ticks(30);
        float speed = (body.GlobalPosition.X - x0) / (30 * Tick) / PPM;
        Input.ActionPress("jump");
        float top = rest;
        bool airborne = false;
        for (int i = 0; i < 120; i++)
        {
            await Ticks(1);
            top = Mathf.Min(top, Feet());
            if (!body.IsOnFloor()) airborne = true;
            else if (airborne) break;
        }
        Input.ActionRelease("jump");
        Input.ActionRelease("move_right");
        var move = new Body
        {
            Name = name, HalfW = size.X / 2f / PPM, Height = size.Y / PPM, Speed = speed, Rise = (rest - top) / PPM,
            AirAccel = body.AirAccel / PPM, AirFriction = body.AirFriction / PPM, G = body.Gravity / PPM,
            TapShare = body.Body?.JumpTapHeightShare ?? 0.6f,
        };
        Expect(airborne && move.Rise > 7.5f && move.Rise < 9f, $"{name}: one held jump rises 7.5-9 m (measured {move.Rise:0.00} m)");
        Expect(move.Speed > 5f && move.Speed < 12f, $"{name}: runs 5-12 m/s (measured {move.Speed:0.0} m/s)");
        stage.QueueFree();
        await Ticks(3);
        return move;
    }

    // ── A map, as the run builds it ─────────────────────────────────────────────────────────────────────────

    /// <summary>A level one-way line, metres.</summary>
    private readonly record struct Seg(float X0, float X1, float Y);

    /// <summary>A goal point a mission is given: where it is (the point, a 2 m body's centre), what it is named in
    /// the map, and - on a moving part - where it goes.</summary>
    private sealed class GoalPoint
    {
        public string Label;
        public Vector2 Point;                 // m, y down
        public List<Vector2> Path;            // m, every Sample s for Watch s; null for a still point
        public Vector2 Feet => Point + new Vector2(0f, BodyH / 2f);
    }

    /// <summary>The map's geometry as the reach model and the rules read it: a raster of the built colliders.</summary>
    private sealed class Geo
    {
        public string Id;
        public MapDocument Doc;
        public float W, H;                                   // m
        public Raster Solid, Hazard, Soft, Obstacle;   // Obstacle: the obstacles placed by hand (cut, they let a body by)
        public List<float>[] Tops;                           // per Solid column: the heights of its ground tops (y, m)
        public int[] Region;                                 // per Soft cell: its volume region, or -1
        public int Regions;
        public readonly List<string> RegionNames = new();
        public readonly List<HashSet<Tuning>> RegionTunings = new();
        public float[] RegionExit;                           // per region: how far a jump out of its top clears it (m)
        public float[] RegionSwim;                           // per region: the share of its top speed a body swims at (its stagnation)
        public readonly List<Seg> OneWays = new();
        public readonly List<(Rect2 Box, string Name)> Basins = new();
        public readonly HashSet<(int X, int Y)> ObstacleZone = new();
        public readonly List<(Rect2 Box, string Name)> Volumes = new();   // every soft volume, moving ones too
        public readonly List<string> Odd = new();
        public int SlopedOneWays;                            // one-way segments that are not level (cut into level pieces)
        public Vector2 Spawn;                                // its point, m
        public readonly List<Vector2> Nests = new();
        public readonly List<Vector2> Respawns = new();
    }

    private async Task CheckMap(CombatMapSelection map, Body least, List<Body> bodies)
    {
        MapDocument doc = map.Document;
        string id = doc.Id;
        var served = new List<string>();
        foreach (string goal in new[] { CombatMapGoals.Claim, CombatMapGoals.Protect, CombatMapGoals.Destroy, CombatMapGoals.Boss })
            if (doc.Goals == null || doc.Goals.Count == 0 || doc.Goals.Contains(goal)) served.Add(goal);
        if (served.Count == 0) return;

        var world = new Node2D { Name = "World" };
        var hazards = new Node2D { Name = "Hazards" };
        AddChild(world);
        AddChild(hazards);
        Geo g;
        CombatMapBuild build;
        try
        {
            build = CombatMapRuntime.Build(doc, world, hazards);
            g = Read(id, doc, build, world, hazards);
        }
        finally
        {
            world.Free();
            hazards.Free();
        }
        foreach (string odd in g.Odd) _notes.Add($"{id}: {odd}");
        if (!Expect(build.CharacterSpawns.Count >= 1, $"{id}: has a player's spawn")) return;
        g.RegionExit = new float[g.Regions];
        g.RegionSwim = new float[g.Regions];
        for (int r = 0; r < g.Regions; r++)
        {
            float clear = float.PositiveInfinity, swim = 1f;
            foreach (Tuning tuning in g.RegionTunings[r])
            {
                clear = Mathf.Min(clear, await ExitOf(tuning, $"stagnation {tuning.Stagnation:0.##} · gravity {tuning.GravityScale:0.##} · sink {tuning.Sink / PPM:0.#} m/s (first in {id})"));
                swim = Mathf.Min(swim, tuning.Stagnation);
            }
            g.RegionExit[r] = float.IsInfinity(clear) ? 0f : clear;
            g.RegionSwim[r] = swim;
        }

        // The points each mission is given, named as the map names them.
        Dictionary<string, List<GoalPoint>> byGoal = PointsOf(doc, build, served);
        _table.AppendLine($"### {id} — {string.Join("/", doc.Worlds ?? new List<string>())} {doc.Terrain}, {g.W:0} × {g.H:0} m");
        _table.AppendLine();
        _table.AppendLine($"Spawn ({g.Spawn.X:0.#}, h {g.H - g.Spawn.Y - 1f:0.#}); {g.Nests.Count} nests. " +
                          string.Join(", ", served.Select(s => $"{s} {byGoal[s].Count}")) + ".");
        _table.AppendLine();
        _table.AppendLine("| Mission | Point | Where (x, h over the bottom edge, m) | Verdict | Why |");
        _table.AppendLine("|---|---|---|---|---|");

        // Reach: the least able body first; a goal it misses is asked of every protagonist.
        var all = byGoal.Values.SelectMany(l => l).Distinct().ToList();
        var model = new Reach(g, least);
        Expect(model.Start >= 0, $"{id}: the player's spawn at ({g.Spawn.X:0.#}, h {g.H - g.Spawn.Y - 1f:0.#}) stands on ground the model can start from");
        var targets = new List<Target>();
        foreach (string goal in served)
            foreach (GoalPoint p in byGoal[goal])
                targets.Add(TargetOf(g, goal, p));
        model.Run(targets);
        if (_dump == id) Dump(g, model, targets);
        // A goal the least able body misses (a moving one: out of its reach for a core's life) is asked of every
        // protagonist; it is wrong only if one of them misses it too.
        var verdicts = new Dictionary<Target, Verdict>();
        var recheck = new List<Target>();
        foreach (Target t in targets)
        {
            Verdict v = Verdict.Of(t);
            if (v.Misses) recheck.Add(t);
            else verdicts[t] = v;
        }
        if (recheck.Count > 0)
        {
            // each protagonist as it is; then, for what one of them still misses, each again walking through hazards,
            // and then cutting the obstacles too
            List<(Body Body, List<Target> Copies)> Ask(List<Target> which, Way way) => bodies.Select(b =>
            {
                List<Target> copies = which.Select(t => t.Fresh()).ToList();
                new Reach(g, b, way).Run(copies);
                return (b, copies);
            }).ToList();
            var asked = Ask(recheck, Way.AsItIs);
            var still = new List<int>();
            for (int i = 0; i < recheck.Count; i++)
            {
                var v = new Verdict { Missed = new List<string>(), Longest = 0f, Share = 1f };
                foreach ((Body b, List<Target> copies) in asked)
                {
                    Verdict each = Verdict.Of(copies[i]);
                    if (each.Misses) v.Missed.Add(b.Name);
                    v.Longest = Mathf.Max(v.Longest, each.Longest);
                    v.Share = Mathf.Min(v.Share, each.Share);
                }
                verdicts[recheck[i]] = v;
                if (v.Missed.Count > 0) still.Add(i);
            }
            foreach (Way way in new[] { Way.ThroughHazards, Way.Cutting })
            {
                if (still.Count == 0) break;
                var again = Ask(still.Select(i => recheck[i]).ToList(), way);
                var next = new List<int>();
                for (int n = 0; n < still.Count; n++)
                {
                    Verdict v = verdicts[recheck[still[n]]];
                    List<string> missed = again.Where(a => Verdict.Of(a.Copies[n]).Misses).Select(a => a.Body.Name).ToList();
                    if (way == Way.ThroughHazards) v.HurtMissed = missed;
                    else v.CutMissed = missed;
                    if (missed.Count > 0) next.Add(still[n]);
                }
                still = next;
            }
        }

        string reachNote = $"reach states {model.StateCount}, volumes {g.Regions}" + (g.SlopedOneWays > 0 ? $", {g.SlopedOneWays} sloped one-way segments" : "");
        foreach (string goal in served)
        {
            List<GoalPoint> points = byGoal[goal];
            CheckMission(g, goal, points, build.SpareGoalPoints(goal));
            CheckDraws(id, build, goal);
            foreach (GoalPoint p in points)
            {
                Target t = targets.First(x => x.Goal == goal && x.Point == p);
                JudgePoint(g, goal, p, t, verdicts[t]);
            }
        }
        // a point several missions use with one verdict is one row
        foreach (var same in _rows.GroupBy(r => (r.Point, r.Where, r.Verdict, r.Why)))
            _table.AppendLine($"| {string.Join(" · ", same.Select(r => r.Goal))} | {same.Key.Point} | {same.Key.Where} | {same.Key.Verdict} | {same.Key.Why} |");
        _rows.Clear();
        _table.AppendLine();
        GD.Print($"  map    {id,-30} {g.W:0}x{g.H:0} m · " + string.Join(", ", served.Select(s => $"{s} {byGoal[s].Count}")) +
                 $" · {reachNote}");
    }

    /// <summary>What a reach run says of a target: who missed it; for a moving goal, the longest stretch (s) it was
    /// out of reach and the share of the time it was in reach.</summary>
    private sealed class Verdict
    {
        public List<string> Missed;
        public List<string> HurtMissed;   // of those, who still misses it walking through hazards (null: not asked)
        public List<string> CutMissed;    // of those, who still misses it cutting the obstacles too (null: not asked)
        public float Longest, Share = 1f;
        public bool Misses;

        public static Verdict Of(Target t)
        {
            if (t.Path == null) return new Verdict { Missed = new List<string>(), Misses = !t.Reached };
            float longest = LongestRun(t.SamplesReached, false) * Sample;
            return new Verdict
            {
                Missed = new List<string>(), Longest = longest,
                Share = t.SamplesReached.Count(b => b) / (float)t.SamplesReached.Count,
                Misses = longest >= CollectionMission.DespawnTime - Eps,
            };
        }
    }

    /// <summary>Reads the built colliders into a raster: solid ground (and the sealed sides), the hazards, the
    /// volumes a body swims in, the one-way lines; and, from the document, the basins, the obstacle zones and the
    /// obstacles placed by hand.</summary>
    private Geo Read(string id, MapDocument doc, CombatMapBuild build, Node2D world, Node2D hazards)
    {
        var g = new Geo { Id = id, Doc = doc, W = build.WidthPx / PPM, H = build.HeightPx / PPM };
        g.Solid = new Raster(g.W, g.H, solidOutside: true);
        g.Hazard = new Raster(g.W, g.H, solidOutside: false);
        g.Soft = new Raster(g.W, g.H, solidOutside: false);
        g.Obstacle = new Raster(g.W, g.H, solidOutside: false);
        var swim = new List<(Vector2[] Poly, string Name, Tuning Tuning)>();

        void Walk(Node node)
        {
            foreach (Node child in node.GetChildren())
            {
                switch (child)
                {
                    case SoftVolume volume:
                    {
                        bool moving = volume.MotionCarry != null;
                        foreach (Vector2[] poly in Polygons(volume))
                        {
                            g.Volumes.Add((BoundsOf(poly), volume.Name));
                            if (volume.IsMedium && volume.Swimmable && !moving) swim.Add((poly, volume.Name, TuningOf(volume)));
                        }
                        break;
                    }
                    case Hazard hazard:
                        foreach (Vector2[] poly in Polygons(hazard)) g.Hazard.Fill(poly);
                        break;
                    case StaticBody2D body:
                    {
                        bool ground = (body.CollisionLayer & (1u << (Units.LayerGround - 1))) != 0;
                        bool platform = (body.CollisionLayer & (1u << (Units.LayerPlatform - 1))) != 0;
                        if (!ground && !platform) break;
                        foreach (CollisionShape2D shape in body.GetChildren().OfType<CollisionShape2D>())
                        {
                            if (shape.Disabled || shape.Shape == null) continue;
                            if (shape.OneWayCollision) AddOneWay(g, shape, id);
                            else foreach (Vector2[] poly in PolygonsOf(shape)) g.Solid.Fill(poly);
                        }
                        foreach (CollisionPolygon2D poly in body.GetChildren().OfType<CollisionPolygon2D>())
                            if (!poly.Disabled) g.Solid.Fill(poly.Polygon.Select(p => poly.GlobalTransform * p / PPM).ToArray());
                        break;
                    }
                }
                Walk(child);
            }
        }
        Walk(world);
        Walk(hazards);

        MapLayerData field = MapDocumentQueries.Battlefield(doc);
        Dictionary<string, PlacedObject> index = ObjectPlacement.Index(field);
        foreach (PlacedObject o in field.Objects ?? new List<PlacedObject>())
        {
            if (o == null || !ObjectKindRegistry.TryGet(o.Kind, out ObjectKind kind)) continue;
            if (kind.Marker == ObjectMarkers.Basin)
            {
                LiquidBasinSpec b = MapLiquids.SpecOf(o, "GoalPlacesCheck");
                if (b != null) g.Basins.Add((new Rect2(b.X0 / PPM, b.RimY / PPM, (b.X1 - b.X0) / PPM, (b.BedY - b.RimY) / PPM), $"{o.Id} ({b.Liquid})"));
            }
            // An obstacle placed by hand stands at its full length (KhMapsCheck's rule): a block, kept from by the touch.
            if (kind.Behaviours != null && kind.Behaviours.Any(b => b?.Type is "hauntedVine" or "hauntedTree"))
                foreach ((SampledCollider c, _) in ObjectPlacement.WorldColliders(o, kind, index))
                {
                    MapPoint[] pts = c.Outline();
                    Rect2 r = new Rect2(pts.Min(p => p.X) / PPM, pts.Min(p => p.Y) / PPM,
                        (pts.Max(p => p.X) - pts.Min(p => p.X)) / PPM, (pts.Max(p => p.Y) - pts.Min(p => p.Y)) / PPM).Grow(Touch);
                    g.Obstacle.Fill(Corners(r));
                }
        }
        foreach (PlacedTile t in field.Tiles ?? new List<PlacedTile>())
            if (t != null && TileRegistry.TryGet(t.DefId, out TileDef def) && def.Category == TileCategory.Rule
                && def.RuleProps?.Dealer == RuleResolver.ObstacleDealer)
                g.ObstacleZone.Add((t.X, t.Y));

        foreach ((Vector2[] poly, _, _) in swim) g.Soft.Fill(poly);
        g.Solid.Seal();
        g.Hazard.Seal();
        g.Soft.Seal();
        g.Obstacle.Seal();
        LabelRegions(g, swim);
        g.Tops = new List<float>[g.Solid.NX];
        for (int i = 0; i < g.Solid.NX; i++)
        {
            g.Tops[i] = new List<float>();
            for (int j = 1; j < g.Solid.NY; j++)
                if (g.Solid.Cells[j * g.Solid.NX + i] && !g.Solid.Cells[(j - 1) * g.Solid.NX + i])
                    g.Tops[i].Add(Mathf.Round((g.Solid.Y0 + j * R) * 1000f) / 1000f);
        }

        g.Spawn = build.CharacterSpawns.Count > 0 ? build.CharacterSpawns[0] / PPM : Vector2.Zero;
        foreach (CombatMapSpawnPoint nest in build.EnemySpawns) g.Nests.Add(nest.Position / PPM);
        foreach (Vector2 respawn in build.RespawnSpawns) g.Respawns.Add(respawn / PPM);
        return g;
    }

    /// <summary>A one-way's line: a level segment as it is; a sloped one (a curved roof, a cap) cut into level
    /// pieces a sample wide, each at the line's height in its middle, so a box rests on it where it would; a
    /// one-way box or polygon by its top edge.</summary>
    private static void AddOneWay(Geo g, CollisionShape2D shape, string id)
    {
        Transform2D xf = shape.GlobalTransform;
        if (shape.Shape is SegmentShape2D seg)
        {
            Vector2 a = xf * seg.A / PPM, b = xf * seg.B / PPM;
            if (a.X > b.X) (a, b) = (b, a);
            if (Mathf.Abs(a.Y - b.Y) < 0.01f || b.X - a.X < Eps) { g.OneWays.Add(new Seg(a.X, b.X, Mathf.Min(a.Y, b.Y))); return; }
            int n = Mathf.Max(1, Mathf.CeilToInt((b.X - a.X) / S));
            for (int i = 0; i < n; i++)
            {
                float x0 = Mathf.Lerp(a.X, b.X, i / (float)n), x1 = Mathf.Lerp(a.X, b.X, (i + 1) / (float)n);
                g.OneWays.Add(new Seg(x0, x1, Mathf.Lerp(a.Y, b.Y, (i + 0.5f) / n)));
            }
            g.SlopedOneWays++;
            return;
        }
        Vector2[] pts = PolygonsOf(shape).SelectMany(p => p).ToArray();
        if (pts.Length < 2) return;
        float top = pts.Min(p => p.Y);
        Vector2[] onTop = pts.Where(p => p.Y < top + 0.01f).ToArray();
        if (onTop.Length < 2) onTop = pts;
        g.OneWays.Add(new Seg(onTop.Min(p => p.X), onTop.Max(p => p.X), top));
    }

    private static IEnumerable<Vector2[]> Polygons(CollisionObject2D owner)
    {
        foreach (Node child in owner.GetChildren())
        {
            if (child is CollisionShape2D shape && !shape.Disabled && shape.Shape != null)
                foreach (Vector2[] poly in PolygonsOf(shape)) yield return poly;
            if (child is CollisionPolygon2D cp && !cp.Disabled)
                yield return cp.Polygon.Select(p => cp.GlobalTransform * p / PPM).ToArray();
        }
    }

    /// <summary>A shape's outline(s) in world metres.</summary>
    private static IEnumerable<Vector2[]> PolygonsOf(CollisionShape2D shape)
    {
        Transform2D xf = shape.GlobalTransform;
        Vector2[] Map(IEnumerable<Vector2> local) => local.Select(p => xf * p / PPM).ToArray();
        switch (shape.Shape)
        {
            case RectangleShape2D r:
            {
                Vector2 h = r.Size / 2f;
                yield return Map(new[] { new Vector2(-h.X, -h.Y), new Vector2(h.X, -h.Y), new Vector2(h.X, h.Y), new Vector2(-h.X, h.Y) });
                break;
            }
            case ConvexPolygonShape2D c:
                yield return Map(c.Points);
                break;
            case CircleShape2D c:
                yield return Map(Enumerable.Range(0, 16).Select(i => Vector2.FromAngle(i * Mathf.Tau / 16f) * c.Radius));
                break;
            case CapsuleShape2D c:
            {
                float half = Mathf.Max(0f, c.Height / 2f - c.Radius);
                var pts = new List<Vector2>();
                for (int i = 0; i <= 8; i++) pts.Add(new Vector2(0f, -half) + Vector2.FromAngle(Mathf.Pi + i * Mathf.Pi / 8f) * c.Radius);
                for (int i = 0; i <= 8; i++) pts.Add(new Vector2(0f, half) + Vector2.FromAngle(i * Mathf.Pi / 8f) * c.Radius);
                yield return Map(pts);
                break;
            }
            case SegmentShape2D s:
            {
                // a thin solid line: a sliver a raster cell thick, so it still stops a body
                Vector2 a = s.A, b = s.B, n = (b - a).Orthogonal().Normalized() * (R * PPM * 0.6f);
                yield return Map(new[] { a - n, b - n, b + n, a + n });
                break;
            }
            case ConcavePolygonShape2D c:
            {
                Vector2[] seg = c.Segments;
                for (int i = 0; i + 1 < seg.Length; i += 2)
                {
                    Vector2 a = seg[i], b = seg[i + 1], n = (b - a).Orthogonal().Normalized() * (R * PPM * 0.6f);
                    yield return Map(new[] { a - n, b - n, b + n, a + n });
                }
                break;
            }
        }
    }

    private static Rect2 BoundsOf(Vector2[] poly)
    {
        var r = new Rect2(poly[0], Vector2.Zero);
        foreach (Vector2 p in poly) r = r.Expand(p);
        return r;
    }

    private static Vector2[] Corners(Rect2 r) => new[] { r.Position, new Vector2(r.End.X, r.Position.Y), r.End, new Vector2(r.Position.X, r.End.Y) };

    /// <summary>Joins the cells of the volumes a body swims in into regions (4-connected), each named after a
    /// volume it holds.</summary>
    private static void LabelRegions(Geo g, List<(Vector2[] Poly, string Name, Tuning Tuning)> swim)
    {
        Raster s = g.Soft;
        g.Region = new int[s.NX * s.NY];
        Array.Fill(g.Region, -1);
        var queue = new Queue<int>();
        for (int start = 0; start < g.Region.Length; start++)
        {
            if (!s.Cells[start] || g.Region[start] >= 0) continue;
            int r = g.Regions++;
            g.Region[start] = r;
            queue.Enqueue(start);
            int cx = start % s.NX, cy = start / s.NX;
            Vector2 c = new(s.CellX(cx), s.CellY(cy));
            string name = swim.FirstOrDefault(v => Geometry2D.IsPointInPolygon(c, v.Poly)).Name ?? "volume";
            g.RegionNames.Add(name);
            g.RegionTunings.Add(new HashSet<Tuning>());
            while (queue.Count > 0)
            {
                int k = queue.Dequeue();
                int x = k % s.NX, y = k / s.NX;
                foreach ((int dx, int dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    int nx = x + dx, ny = y + dy;
                    if (nx < 0 || ny < 0 || nx >= s.NX || ny >= s.NY) continue;
                    int n = ny * s.NX + nx;
                    if (!s.Cells[n] || g.Region[n] >= 0) continue;
                    g.Region[n] = r;
                    queue.Enqueue(n);
                }
            }
        }
        // each region knows the tunings of the volumes it joins
        foreach ((Vector2[] poly, _, Tuning tuning) in swim)
        {
            Rect2 b = BoundsOf(poly);
            bool found = false;
            for (int j = Math.Max(0, s.Row(b.Position.Y)); j <= Math.Min(s.NY - 1, s.Row(b.End.Y)) && !found; j++)
                for (int i = Math.Max(0, s.Column(b.Position.X)); i <= Math.Min(s.NX - 1, s.Column(b.End.X)) && !found; i++)
                    if (g.Region[j * s.NX + i] >= 0 && Geometry2D.IsPointInPolygon(new Vector2(s.CellX(i), s.CellY(j)), poly))
                    {
                        g.RegionTunings[g.Region[j * s.NX + i]].Add(tuning);
                        found = true;
                    }
        }
    }

    /// <summary>The points each served mission is given (the run's own query), each named after the marker
    /// that made it; a goal that rides a moving part with its path.</summary>
    private Dictionary<string, List<GoalPoint>> PointsOf(MapDocument doc, CombatMapBuild build, List<string> served)
    {
        MapLayerData field = MapDocumentQueries.Battlefield(doc);
        var named = new List<(Vector2 Point, string Label, PlacedObject Object, ObjectKind Kind)>();
        foreach (PlacedTile t in field.Tiles ?? new List<PlacedTile>())
            if (t != null && TileRegistry.TryGet(t.DefId, out TileDef def) && def.Category == TileCategory.LevelGoal)
            {
                (float mx, float my) = TilePlacement.Marker(t, def);
                named.Add((new Vector2(mx, my), $"tile ({t.X},{t.Y})", null, null));
            }
        Dictionary<string, PlacedObject> index = ObjectPlacement.Index(field);
        foreach (PlacedObject o in field.Objects ?? new List<PlacedObject>())
            if (o != null && ObjectKindRegistry.TryGet(o.Kind, out ObjectKind kind) && (kind.Marker == ObjectMarkers.Goal || kind.Marker == ObjectMarkers.Perch))
            {
                MapPoint p = ObjectPlacement.MarkerPoint(o, kind, index);
                named.Add((new Vector2(p.X, p.Y), (kind.Marker == ObjectMarkers.Perch ? "perch " : "") + o.Id, o, kind));
            }

        var cache = new Dictionary<Vector2, GoalPoint>();
        var result = new Dictionary<string, List<GoalPoint>>();
        foreach (string goal in served)
        {
            var list = new List<GoalPoint>();
            foreach (Vector2 px in build.LevelGoalsFor(goal))
            {
                if (!cache.TryGetValue(px, out GoalPoint gp))
                {
                    var match = named.FirstOrDefault(n => n.Point.DistanceTo(px) < 0.5f);
                    gp = new GoalPoint { Label = match.Label ?? $"({px.X / PPM:0.#},{px.Y / PPM:0.#})", Point = px / PPM };
                    if (build.LevelGoalAnchorAt(px) != null && match.Object != null)
                    {
                        gp.Path = new List<Vector2>();
                        for (float t = 0f; t < Watch - Eps; t += Sample)
                        {
                            MapPoint at = ObjectPlacement.MarkerPoint(match.Object, match.Kind, index, t);
                            gp.Path.Add(new Vector2(at.X, at.Y) / PPM);
                        }
                        if (gp.Path.All(q => q.DistanceTo(gp.Point) < 0.05f)) gp.Path = null;   // its parent stands still
                        else gp.Label += " (rides " + match.Object.Parent + ")";
                    }
                    cache[px] = gp;
                }
                list.Add(gp);
            }
            result[goal] = list;
        }
        return result;
    }

    // ── The rules, per point and per mission ────────────────────────────────────────────────────────────────

    /// <summary>What a mission puts on a point, as a box a body must touch, and how far it falls before it stands.</summary>
    private sealed class Target
    {
        public string Goal;
        public GoalPoint Point;
        public float Half;                // the half size of the box a body must touch
        public float Drop;                // m the thing falls from the point before it stands (0: it hovers or stands)
        public bool Falls;                // the thing has gravity (an objective, a boss)
        public bool Reached;
        public List<Vector2> Path => Point.Path;
        public List<bool> SamplesReached; // per pose of a moving goal
        public Vector2 Centre;            // where the box stands (after the fall)

        public Target Fresh() => new()
        {
            Goal = Goal, Point = Point, Half = Half, Drop = Drop, Falls = Falls, Centre = Centre,
            SamplesReached = Path == null ? null : Enumerable.Repeat(false, Path.Count).ToList(),
        };

        public IEnumerable<Rect2> Boxes()
        {
            if (Path == null) { yield return Box(Centre); yield break; }
            foreach (Vector2 p in Path) yield return Box(p);
        }

        public Rect2 Box(Vector2 c) => new(c.X - Half, c.Y - Half, 2f * Half, 2f * Half);
    }

    private Target TargetOf(Geo g, string goal, GoalPoint p)
    {
        var t = new Target { Goal = goal, Point = p, Centre = p.Point };
        switch (goal)
        {
            case CombatMapGoals.Claim:
                t.Half = CoreHalf;
                break;
            case CombatMapGoals.Protect:
                t.Half = ProtectHalf;
                break;
            case CombatMapGoals.Destroy:
            {
                t.Falls = true;
                float bottom = p.Point.Y + ObjectiveHalf;                 // it starts with its box centred on the point
                float rest = RestOn(g, p.Point.X, ObjectiveHalf, bottom);
                t.Drop = rest - p.Feet.Y;
                t.Centre = new Vector2(p.Point.X, rest - ObjectiveHalf);
                t.Half = ObjectiveHalf + TouchGrow;
                break;
            }
            case CombatMapGoals.Boss:
            {
                t.Falls = true;
                float rest = RestOn(g, p.Point.X, BodyHalfW, p.Feet.Y);
                t.Drop = rest - p.Feet.Y;
                t.Centre = new Vector2(p.Point.X, rest - BodyH / 2f);
                t.Half = BodyH / 2f + TouchGrow;
                break;
            }
        }
        if (p.Path != null) t.SamplesReached = Enumerable.Repeat(false, p.Path.Count).ToList();
        return t;
    }

    /// <summary>Where a box this wide, its bottom at <paramref name="bottom"/>, comes to rest falling: the first
    /// ground top or one-way under it (y, m). Past the map's bottom: the bottom plus 50 m.</summary>
    private static float RestOn(Geo g, float x, float halfW, float bottom)
    {
        float best = g.H + 50f;
        foreach (Seg s in g.OneWays)
            if (s.Y >= bottom - Eps && s.X1 > x - halfW + Eps && s.X0 < x + halfW - Eps) best = Mathf.Min(best, s.Y);
        float surface = g.Solid.SurfaceUnder(x - halfW, x + halfW, bottom);
        return Mathf.Min(best, surface);
    }

    /// <summary>The highest ground top or one-way under a point's feet within <paramref name="reach"/> m; NaN if none.</summary>
    private static float SupportGap(Geo g, Vector2 feet, float halfW, float reach)
    {
        float rest = RestOn(g, feet.X, halfW, feet.Y - 0.05f);
        float gap = rest - feet.Y;
        return gap <= reach ? gap : float.NaN;
    }

    private void JudgePoint(Geo g, string goal, GoalPoint p, Target t, Verdict reach)
    {
        _points++;
        string id = g.Id;
        string where = $"({p.Point.X:0.#}, h {g.H - p.Feet.Y:0.#})";
        string name = $"{id}: the {goal} point {p.Label} at {where}";
        var why = new List<string>();
        var notes = new List<string>();
        bool ok = true;
        void Fail(bool good, string reason)
        {
            _checks++;
            if (good) return;
            ok = false;
            why.Add(reason);
            _problems.Add($"{name} {reason}");
        }

        IEnumerable<Vector2> poses = p.Path ?? new List<Vector2> { p.Point };

        // 1. In the map: a 2 m body's box inside the rectangle the camera shows and the walls close.
        bool inside = poses.All(q => q.X - BodyHalfW >= -Eps && q.X + BodyHalfW <= g.W + Eps && q.Y - BodyH / 2f >= -Eps && q.Y + BodyH / 2f <= g.H + Eps);
        Fail(inside, "is outside the map (its 2 m body leaves the camera's rectangle)");

        // 2. Not in the ground: what the mission puts there.
        float half = goal switch { CombatMapGoals.Claim => CoreHalf, CombatMapGoals.Protect => 0.5f, CombatMapGoals.Destroy => ObjectiveHalf, _ => BodyHalfW };
        int buried = poses.Max(q => g.Solid.Count(q.X - half + 0.07f, q.Y - half + 0.07f, q.X + half - 0.07f, q.Y + half - 0.07f, outsideCounts: false));
        Fail(buried == 0, goal == CombatMapGoals.Destroy || goal == CombatMapGoals.Boss
            ? "starts inside solid ground" : "is inside solid ground");

        // 3. Standing: what must stand has ground under its feet.
        if (p.Path == null)
        {
            float gap = SupportGap(g, p.Feet, goal == CombatMapGoals.Protect ? 0.5f : goal == CombatMapGoals.Destroy ? ObjectiveHalf : BodyHalfW, 40f);
            if (goal == CombatMapGoals.Destroy || goal == CombatMapGoals.Boss)
                Fail(t.Drop <= FloatMax + Eps, $"has no ground under it: {(goal == CombatMapGoals.Destroy ? "the objective" : "the boss")} falls {t.Drop:0.#} m");
            else if (goal == CombatMapGoals.Protect)
                Fail(!float.IsNaN(gap) && gap <= FloatMax + Eps, $"floats {(float.IsNaN(gap) ? "over nothing" : $"{gap:0.#} m over the ground")}: the protect core must stand where the crabs walk");
            else if (float.IsNaN(gap) || gap > FloatMax + Eps)
                notes.Add($"hovers {(float.IsNaN(gap) ? "over nothing" : $"{gap:0.#} m over the ground")}");
        }

        // 4. Fair: no hazard, no obstacle zone; a basin and a volume are noted.
        bool hazard = poses.Any(q => g.Hazard.Count(q.X - BodyHalfW + 0.07f, q.Y - BodyH / 2f + 0.07f, q.X + BodyHalfW - 0.07f,
            q.Y + BodyH / 2f - 0.07f, outsideCounts: false) > 0);
        Fail(!hazard, "stands in a hazard");
        Rect2 body0 = new(p.Point.X - BodyHalfW, p.Point.Y - BodyH / 2f, 2f * BodyHalfW, BodyH);
        bool zone = false;
        for (int y = Mathf.FloorToInt(body0.Position.Y + Eps); y < Mathf.CeilToInt(body0.End.Y - Eps); y++)
            for (int x = Mathf.FloorToInt(body0.Position.X + Eps); x < Mathf.CeilToInt(body0.End.X - Eps); x++)
                zone |= g.ObstacleZone.Contains((x, y));
        Fail(!zone, "stands in a Vine Zone (dealt obstacles could box it in)");
        foreach ((Rect2 box, string basin) in g.Basins)
            if (box.Intersects(body0)) notes.Add($"in the basin {basin}: under its liquid when it fills");
        var volumes = g.Volumes.Where(v => v.Box.Intersects(body0)).Select(v => v.Name.ToString()).Distinct().ToList();
        if (volumes.Count > 0) notes.Add($"in a volume ({string.Join(", ", volumes.Take(2))})");

        // 5. Reached by the least able protagonist (a moving goal: at some moment of every core's life). A goal
        //    reached only by walking through a hazard is noted (the owner's call); one out of reach even so fails.
        List<string> unreachable = reach.Missed.Count == 0 ? reach.Missed : reach.CutMissed ?? reach.HurtMissed ?? reach.Missed;
        if (reach.Missed.Count > 0 && reach.HurtMissed is { Count: 0 })
            notes.Add($"reached only through a hazard by {string.Join(", ", reach.Missed)}");
        else if (reach.Missed.Count > 0 && reach.CutMissed is { Count: 0 })
            notes.Add($"reached only by cutting an obstacle (and through what hurts) by {string.Join(", ", reach.HurtMissed)}");
        if (p.Path == null)
            Fail(unreachable.Count == 0, $"is out of reach from the spawn for {string.Join(", ", unreachable)}");
        else
        {
            Fail(unreachable.Count == 0,
                $"is out of reach for {reach.Longest:0.#} s at a stretch for {string.Join(", ", unreachable)} (a core lives " +
                $"{CollectionMission.DespawnTime:0} s); in reach {reach.Share:P0} of the time");
            notes.Add($"rides a moving part: in reach {reach.Share:P0} of the time, out of reach {reach.Longest:0.#} s at most");
        }

        // 6. Clear of the spawns.
        float fromSpawn = p.Point.DistanceTo(g.Spawn);
        Fail(fromSpawn >= SpawnClear - Eps, $"is {fromSpawn:0.#} m from the player's spawn (it must be {SpawnClear:0} m or more)");
        if (goal is CombatMapGoals.Protect or CombatMapGoals.Destroy)
        {
            float nearest = g.Nests.Count == 0 ? float.PositiveInfinity : g.Nests.Min(n => n.DistanceTo(p.Point));
            string designed = ByDesignWhy(id, "nest");
            if (designed != null && nearest < NestClear - Eps) notes.Add($"is {nearest:0.#} m from a foe nest - {designed}");
            else Fail(nearest >= NestClear - Eps, $"is {nearest:0.#} m from a foe nest (it must be {NestClear:0.#} m or more)");
        }
        foreach (Vector2 r in g.Respawns)
            if (r.DistanceTo(p.Point) < SpawnClear) notes.Add($"{r.DistanceTo(p.Point):0.#} m from a respawn point");

        if (!ok) _failedPoints++;
        string verdict = ok ? (notes.Count > 0 ? "ok (note)" : "ok") : "**wrong**";
        string reasons = string.Join("; ", why.Concat(notes));
        // the log names what is the owner's call (the table has every note: volumes, hovering cores, respawns)
        List<string> calls = notes.Where(n => n.Contains("reached only") || n.Contains("basin") || n.Contains("foe nest")).ToList();
        if (ok && calls.Count > 0) _notes.Add($"{name}: {string.Join("; ", calls)}");
        _rows.Add((goal, p.Label, $"{p.Point.X:0.#}, {g.H - p.Feet.Y:0.#}", verdict, reasons.Length > 0 ? reasons : "stands, reached, clear"));
    }

    /// <summary>The longest run of <paramref name="value"/> in a minute's samples (a moving part repeats inside a
    /// minute, so a long stretch shows whole at least once).</summary>
    private static int LongestRun(List<bool> samples, bool value)
    {
        int best = 0, run = 0;
        foreach (bool s in samples)
        {
            run = s == value ? run + 1 : 0;
            best = Math.Max(best, run);
        }
        return best;
    }

    /// <summary>Where a map breaks a rule on purpose: its design says so (the line quoted), or the owner is still to
    /// say (marked open). The check notes it instead of failing; take a line out to make it fail again.</summary>
    private static readonly (string Map, string Rule, string Why)[] ByDesign =
    {
        ("vk_windmill_hill", "spread", "by design - VanillaKingdomMaps.gdd: \"Claim: the four sail tips, the hub balcony\""),
        ("vk_fishermens_row", "nest", "by design - VanillaKingdomMaps.gdd: \"crab pots (the crab nests, and the destroy targets)\""),
        ("vk_windmill_hill", "places", "open, the owner's - its sails ride, so a destroy has four still places for LV5's five objectives (Docs/_handoff/exp-goals.md)"),
    };

    private static string ByDesignWhy(string map, string rule)
    {
        foreach ((string m, string r, string why) in ByDesign)
            if (m == map && r == rule) return why;
        return null;
    }

    /// <summary>A rule that may be broken by design: a note naming why, or a failure.</summary>
    private void ExpectOr(string map, string rule, bool ok, string what)
    {
        string why = ByDesignWhy(map, rule);
        if (!ok && why != null)
        {
            _checks++;
            _notes.Add($"{what} - {why}");
            return;
        }
        Expect(ok, what);
    }

    /// <param name="spare">The map's other still points the mission spills onto once its own are held
    /// (<see cref="CombatMapBuild.SpareGoalPoints"/>, what the arena's draw does).</param>
    private void CheckMission(Geo g, string goal, List<GoalPoint> points, List<Vector2> spare)
    {
        string id = g.Id;
        var places = new List<Vector2>();
        foreach (GoalPoint p in points)
            if (p.Path != null || places.All(d => d.DistanceTo(p.Point) >= Distinct)) places.Add(p.Point);
        int own = places.Count;
        foreach (Vector2 s in spare)
            if (places.All(d => d.DistanceTo(s) >= Distinct)) places.Add(s);
        switch (goal)
        {
            case CombatMapGoals.Claim:
            {
                int need = CollectionMission.Concurrent + 1;
                ExpectOr(id, "places", places.Count >= need, $"{id}: a collection keeps {CollectionMission.Concurrent} cores out and moves each after " +
                    $"{CollectionMission.DespawnTime:0} s - it needs {need} distinct points (has {own} of its own, {places.Count - own} more to spill onto)");
                float x0 = points.SelectMany(p => p.Path ?? new List<Vector2> { p.Point }).Min(q => q.X);
                float x1 = points.SelectMany(p => p.Path ?? new List<Vector2> { p.Point }).Max(q => q.X);
                ExpectOr(id, "spread", x1 - x0 >= SpreadShare * g.W - Eps,
                    $"{id}: the collection's points are bunched: they span {x1 - x0:0.#} m of the map's {g.W:0} m (at least {SpreadShare:P0})");
                break;
            }
            case CombatMapGoals.Protect:
                Expect(own >= 1, $"{id}: a protect needs a point");
                break;
            case CombatMapGoals.Destroy:
                ExpectOr(id, "places", places.Count >= MostObjectives(), $"{id}: a destroy deals up to {MostObjectives()} objectives (LV5) - it needs " +
                    $"{MostObjectives()} distinct still points (has {own} of its own, {places.Count - own} more to spill onto)");
                break;
            case CombatMapGoals.Boss:
                Expect(own >= 2, $"{id}: a boss arena needs two perches, the opening one and the one it retreats to (has {own})");
                break;
        }
    }

    /// <summary>The arena's own draw (<see cref="CombatMapBuild.FreeGoalPoint"/>, what a collection and a destroy put
    /// their things on): a collection's three cores never share a point and a core that moves goes elsewhere, through
    /// fifteen moves; a destroy's five objectives stand on five points (or on every point the map has, if fewer).</summary>
    private void CheckDraws(string id, CombatMapBuild build, string goal)
    {
        var places = new List<Vector2>();
        foreach (Vector2 p in build.LevelGoalsFor(goal).Concat(build.SpareGoalPoints(goal)))
            if (places.All(q => q.DistanceTo(p) >= 0.5f)) places.Add(p);
        var rng = new DetRandom($"goalplaces:{id}:{goal}");
        static int Distinct(List<Vector2> points)
        {
            var seen = new List<Vector2>();
            foreach (Vector2 p in points)
                if (seen.All(q => q.DistanceTo(p) >= 0.5f)) seen.Add(p);
            return seen.Count;
        }
        if (goal == CombatMapGoals.Claim)
        {
            var live = new List<Vector2>();
            for (int i = 0; i < CollectionMission.Concurrent; i++) live.Add(build.FreeGoalPoint(goal, rng, live) ?? Vector2.Zero);
            bool shared = Distinct(live) < live.Count, back = false;
            for (int move = 0; move < 15; move++)
            {
                int k = move % live.Count;
                Vector2 left = live[k];
                live.RemoveAt(k);
                Vector2 next = build.FreeGoalPoint(goal, rng, new List<Vector2>(live) { left }) ?? Vector2.Zero;
                back |= places.Count > CollectionMission.Concurrent && next.DistanceTo(left) < 0.5f;
                live.Insert(k, next);
                shared |= Distinct(live) < live.Count;
            }
            Expect(places.Count < CollectionMission.Concurrent || !shared, $"{id}: the arena's draw put two of a collection's cores on one point");
            Expect(!back, $"{id}: the arena's draw put a moved core back where it was, with {places.Count} places free for it");
        }
        else if (goal == CombatMapGoals.Destroy)
        {
            var taken = new List<Vector2>();
            for (int i = 0; i < MostObjectives(); i++) taken.Add(build.FreeGoalPoint(goal, rng, taken) ?? Vector2.Zero);
            int stood = Distinct(taken), want = Math.Min(MostObjectives(), places.Count);
            Expect(stood >= want, $"{id}: the arena's draw stood a destroy's {MostObjectives()} objectives on {stood} points (the map has {places.Count} places)");
        }
    }

    // ── The raster ──────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>A grid of R-sized cells over the map (and Above m of sky over it), a cell set when its centre is
    /// inside a polygon given to it; prefix sums answer "how many set cells have their centre in this box".</summary>
    private sealed class Raster
    {
        public readonly int NX, NY;
        public readonly float Y0 = -Above;
        public readonly bool[] Cells;
        private readonly bool _solidOutside;
        private int[] _sum;
        private readonly float _w;

        public Raster(float w, float h, bool solidOutside)
        {
            _w = w;
            NX = Mathf.CeilToInt(w / R);
            NY = Mathf.CeilToInt((h + Above + 4f) / R);
            Cells = new bool[NX * NY];
            _solidOutside = solidOutside;
        }

        public float CellX(int i) => (i + 0.5f) * R;
        public float CellY(int j) => Y0 + (j + 0.5f) * R;

        public void Fill(Vector2[] poly)
        {
            if (poly == null || poly.Length < 3) return;
            Rect2 b = BoundsOf(poly);
            int i0 = Math.Max(0, Mathf.FloorToInt(b.Position.X / R)), i1 = Math.Min(NX - 1, Mathf.CeilToInt(b.End.X / R));
            int j0 = Math.Max(0, Mathf.FloorToInt((b.Position.Y - Y0) / R)), j1 = Math.Min(NY - 1, Mathf.CeilToInt((b.End.Y - Y0) / R));
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                    if (!Cells[j * NX + i] && Geometry2D.IsPointInPolygon(new Vector2(CellX(i), CellY(j)), poly)) Cells[j * NX + i] = true;
        }

        public void Seal()
        {
            _sum = new int[(NX + 1) * (NY + 1)];
            for (int j = 0; j < NY; j++)
                for (int i = 0; i < NX; i++)
                    _sum[(j + 1) * (NX + 1) + i + 1] = (Cells[j * NX + i] ? 1 : 0) + _sum[j * (NX + 1) + i + 1]
                                                       + _sum[(j + 1) * (NX + 1) + i] - _sum[j * (NX + 1) + i];
        }

        public bool At(int i, int j) => i < 0 || i >= NX ? _solidOutside : j >= 0 && j < NY && Cells[j * NX + i];

        /// <summary>Set cells whose centre lies inside the box (metres). With <paramref name="outsideCounts"/>, a box
        /// that reaches past the map's west or east edge counts as touching the walls there.</summary>
        public int Count(float x0, float y0, float x1, float y1, bool outsideCounts = true)
        {
            int i0 = Mathf.CeilToInt(x0 / R - 0.5f + Eps), i1 = Mathf.FloorToInt(x1 / R - 0.5f - Eps);
            int j0 = Mathf.CeilToInt((y0 - Y0) / R - 0.5f + Eps), j1 = Mathf.FloorToInt((y1 - Y0) / R - 0.5f - Eps);
            int extra = 0;
            if (_solidOutside && outsideCounts && (i0 < 0 || i1 >= NX) && i1 >= i0 && j1 >= j0) extra = 1;
            i0 = Math.Max(i0, 0); i1 = Math.Min(i1, NX - 1);
            j0 = Math.Max(j0, 0); j1 = Math.Min(j1, NY - 1);
            if (i1 < i0 || j1 < j0) return extra;
            return extra + _sum[(j1 + 1) * (NX + 1) + i1 + 1] - _sum[j0 * (NX + 1) + i1 + 1] - _sum[(j1 + 1) * (NX + 1) + i0] + _sum[j0 * (NX + 1) + i0];
        }

        /// <summary>The highest top of set cells under the span [x0, x1] at or below <paramref name="from"/> (y, m):
        /// where a box falling from there stops. Past the grid: the bottom plus 50 m.</summary>
        public float SurfaceUnder(float x0, float x1, float from)
        {
            int i0 = Math.Max(0, Mathf.CeilToInt(x0 / R - 0.5f + Eps)), i1 = Math.Min(NX - 1, Mathf.FloorToInt(x1 / R - 0.5f - Eps));
            int jStart = Math.Max(0, Mathf.CeilToInt((from - Y0) / R - Eps));
            for (int j = jStart; j < NY; j++)
                for (int i = i0; i <= i1; i++)
                    if (Cells[j * NX + i]) return Y0 + j * R;
            return Y0 + NY * R + 50f;
        }

        public int Column(float x) => Mathf.FloorToInt(x / R);
        public int Row(float y) => Mathf.FloorToInt((y - Y0) / R);
        public float W => _w;
    }

    // ── The reach model: what a body can do ─────────────────────────────────────────────────────────────────

    /// <summary>What a body allows itself: nothing that hurts or cuts (the rule), walking through hazards, and cutting
    /// the obstacles too (each asked only of what the one before missed).</summary>
    private enum Way { AsItIs, ThroughHazards, Cutting }

    /// <summary>A way to leave a stand: jump (whole or tapped) or not, run up or not, when the direction is held,
    /// off its edge, through a one-way (and from when the one-ways under it hold again).</summary>
    private sealed record Leave(bool Jump, bool Tap, bool RunUp, float HoldFrom, float HoldTo, bool Drop, float LedgesFrom);

    private static readonly Leave[] Jumps =
    {
        new(true, false, true, 0f, 99f, false, 0f),      // run and jump
        new(true, false, false, 0f, 99f, false, 0f),     // jump from standing, steering
        new(true, false, false, 99f, 99f, false, 0f),    // straight up
        new(true, false, true, 0f, 0.5f, false, 0f),     // run, jump, let go at the top
        new(true, false, true, 0f, 0.2f, false, 0f),     // run, jump, let go early
        new(true, false, false, 0.45f, 99f, false, 0f),  // up, then across
        new(true, false, false, 0.15f, 99f, false, 0f),  // up, then across, sooner (over a flame or a post)
        new(true, false, false, 0.25f, 99f, false, 0f),
        new(true, false, false, 0.35f, 99f, false, 0f),
        new(true, true, true, 0f, 99f, false, 0f),       // run and tap
        new(true, true, false, 0f, 99f, false, 0f),      // tap from standing, steering
        new(false, false, false, 99f, 99f, true, 0.3f),  // drop through, straight
        new(false, false, false, 0f, 99f, true, 0.3f),   // drop through, steering
        new(false, false, false, 99f, 99f, true, 99f),   // drop through everything
    };

    /// <summary>One body on one map: where it can stand (every S m, every height its box rests at), the volumes it
    /// swims in, and where each way of leaving a stand takes it. Goals are boxes it must touch.</summary>
    private sealed class Reach
    {
        private readonly Geo _g;
        private readonly Body _b;
        private readonly int _nk;
        private readonly List<(float X, float Y, bool OneWayOnly)> _s = new();
        private readonly List<int>[] _byK;
        private readonly List<int>[] _stateRegions;       // per state: the volume regions its box overlaps
        private readonly List<int>[] _regionStates;       // per region: the states whose box overlaps it
        private readonly List<(float X, float Y, int Kind)>[] _regionExits;   // per region: launch points (0 up, 1 down, -1/+1 side)
        private readonly List<Seg>[] _oneWayBuckets;
        private List<Target> _targets;
        private List<(Rect2 Box, Target T, int Sample)>[] _targetBuckets;
        private const float Bucket = 2f;
        public int Start = -1;
        public int StateCount => _s.Count;
        public bool[] Seen;   // after Run: every stand (then every volume region) the body got to

        /// <summary>A stand's place (x, feet y, m).</summary>
        public (float X, float Y) StandAt(int i) => (_s[i].X, _s[i].Y);

        private readonly bool _hurt;   // a body that walks through hazards (and is hurt): what is reached only that way
        private readonly bool _cut;    // ... and cuts the obstacles placed by hand

        public Reach(Geo g, Body b, Way way = Way.AsItIs)
        {
            _g = g;
            _b = b;
            _hurt = way >= Way.ThroughHazards;
            _cut = way >= Way.Cutting;
            _nk = Mathf.FloorToInt(g.W / S);
            _byK = new List<int>[_nk];
            int nb = Mathf.CeilToInt(g.W / Bucket) + 1;
            _oneWayBuckets = new List<Seg>[nb];
            for (int i = 0; i < nb; i++) _oneWayBuckets[i] = new List<Seg>();
            foreach (Seg s in g.OneWays)
                for (int i = Math.Max(0, (int)(s.X0 / Bucket) - 1); i <= Math.Min(nb - 1, (int)(s.X1 / Bucket) + 1); i++) _oneWayBuckets[i].Add(s);

            // the stands: at every S, each height a box can rest at with nothing solid in it and no hazard
            for (int k = 0; k < _nk; k++)
            {
                _byK[k] = new List<int>();
                float x = (k + 0.5f) * S;
                var heights = new SortedSet<float>();
                int i0 = Math.Max(0, Mathf.CeilToInt((x - b.HalfW) / R - 0.5f + Eps)), i1 = Math.Min(g.Solid.NX - 1, Mathf.FloorToInt((x + b.HalfW) / R - 0.5f - Eps));
                for (int i = i0; i <= i1; i++)
                    foreach (float top in g.Tops[i]) heights.Add(top);
                foreach (Seg s in Buckets(x))
                    if (s.X1 > x - b.HalfW + Eps && s.X0 < x + b.HalfW - Eps) heights.Add(s.Y);
                foreach (float y in heights)
                {
                    if (!Clear(x, y)) continue;
                    bool ground = g.Solid.Count(x - b.HalfW, y, x + b.HalfW, y + R, outsideCounts: false) > 0;
                    _byK[k].Add(_s.Count);
                    _s.Add((x, y, !ground));
                }
            }

            // the volumes: which stands touch which region, and where a swimmer leaves each
            _stateRegions = new List<int>[_s.Count];
            _regionStates = new List<int>[g.Regions];
            _regionExits = new List<(float, float, int)>[g.Regions];
            for (int r = 0; r < g.Regions; r++) { _regionStates[r] = new List<int>(); _regionExits[r] = new List<(float, float, int)>(); }
            for (int i = 0; i < _s.Count; i++)
            {
                // the ground point rule (2026-12-14): a body standing here is in the region that holds its ground point
                List<int> regions = RegionsAtPoint(_s[i].X, _s[i].Y - GpInset);
                _stateRegions[i] = regions;
                foreach (int r in regions) _regionStates[r].Add(i);
            }
            Raster soft = g.Soft;
            var seen = new HashSet<(int, int, int)>();
            for (int j = 0; j < soft.NY; j++)
                for (int i = 0; i < soft.NX; i++)
                {
                    int r = g.Region[j * soft.NX + i];
                    if (r < 0) continue;
                    float cx = soft.CellX(i);
                    int k = Mathf.Clamp(Mathf.FloorToInt(cx / S), 0, _nk - 1);
                    float kx = (k + 0.5f) * S;
                    if (Free(i, j - 1) && seen.Add((r, k, ExitUp)))
                        _regionExits[r].Add((kx, soft.Y0 + j * R, ExitUp));                          // out of its top
                    // The ground point rule: a body leaves by its bottom or a side once its ground point is the edge margin
                    // out (its box still in the volume above or beside it), not once the whole box is.
                    if (Free(i, j + 1) && seen.Add((r, k, ExitDown)))
                        _regionExits[r].Add((kx, soft.Y0 + (j + 1) * R + GpInset + GpMargin, ExitDown));       // out of its bottom
                    if (Free(i - 1, j) && seen.Add((r, j, ExitWest)))
                        _regionExits[r].Add((cx - R / 2f - GpMargin - 0.01f, soft.Y0 + (j + 1) * R, ExitWest));   // out of its west side
                    if (Free(i + 1, j) && seen.Add((r, j, ExitEast)))
                        _regionExits[r].Add((cx + R / 2f + GpMargin + 0.01f, soft.Y0 + (j + 1) * R, ExitEast));   // out of its east side
                }

            // the start: the stand at the spawn's feet
            Vector2 feet = g.Spawn + new Vector2(0f, BodyH / 2f);
            float best = float.MaxValue;
            for (int i = 0; i < _s.Count; i++)
            {
                if (Mathf.Abs(_s[i].Y - feet.Y) > 0.2f) continue;
                float d = Mathf.Abs(_s[i].X - feet.X);
                if (d < best && d <= 0.5f) { best = d; Start = i; }
            }
        }

        private const int ExitUp = 0, ExitDown = 1, ExitWest = 2, ExitEast = 3;

        /// <summary>A cell a swimmer can leave its volume into: in the map, not solid, not in a volume.</summary>
        private bool Free(int i, int j) => i >= 0 && i < _g.Soft.NX && !_g.Soft.At(i, j) && !_g.Solid.At(i, j);

        private static float Quant(float y) => Mathf.Round(y * 1000f) / 1000f;

        private IEnumerable<Seg> Buckets(float x)
        {
            int i = Mathf.Clamp((int)(x / Bucket), 0, _oneWayBuckets.Length - 1);
            return _oneWayBuckets[i];
        }

        private bool Clear(float x, float feet) =>
            Blocked(x, feet - _b.Height, feet) == 0 && !Hurts(x, feet - _b.Height, feet);

        /// <summary>Solid ground in a body's box from <paramref name="top"/> to <paramref name="feet"/> (the sealed sides
        /// too), and the obstacles while they stand.</summary>
        private int Blocked(float x, float top, float feet) =>
            _g.Solid.Count(x - _b.HalfW, top, x + _b.HalfW, feet) +
            (_cut ? 0 : _g.Obstacle.Count(x - _b.HalfW, top, x + _b.HalfW, feet, outsideCounts: false));

        private bool Hurts(float x, float top, float feet) =>
            !_hurt && _g.Hazard.Count(x - _b.HalfW, top, x + _b.HalfW, feet, outsideCounts: false) > 0;

        /// <summary>The ground point rule (2026-12-14, <c>GroundPointRule</c>): how far over the soles the point that decides
        /// is, and how far out of a volume it goes before the body is out (m), the game's own numbers.</summary>
        private static float GpInset => GroundPointRule.InsetPx / PPM;
        private static float GpMargin => GroundPointRule.EdgeMarginPx / PPM;

        /// <summary>The region holding a point (its cell's), as a list of none or one.</summary>
        private List<int> RegionsAtPoint(float x, float y)
        {
            var list = new List<int>();
            if (_g.Regions == 0) return list;
            Raster soft = _g.Soft;
            int i = soft.Column(x), j = soft.Row(y);
            if (i < 0 || j < 0 || i >= soft.NX || j >= soft.NY) return list;
            int r = _g.Region[j * soft.NX + i];
            if (r >= 0) list.Add(r);
            return list;
        }

        private List<int> RegionsIn(float x0, float y0, float x1, float y1)
        {
            var list = new List<int>();
            if (_g.Regions == 0 || _g.Soft.Count(x0, y0, x1, y1, outsideCounts: false) == 0) return list;
            Raster soft = _g.Soft;
            int i0 = Math.Max(0, Mathf.CeilToInt(x0 / R - 0.5f + Eps)), i1 = Math.Min(soft.NX - 1, Mathf.FloorToInt(x1 / R - 0.5f - Eps));
            int j0 = Math.Max(0, Mathf.CeilToInt((y0 - soft.Y0) / R - 0.5f + Eps)), j1 = Math.Min(soft.NY - 1, Mathf.FloorToInt((y1 - soft.Y0) / R - 0.5f - Eps));
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                {
                    int r = _g.Region[j * soft.NX + i];
                    if (r >= 0 && !list.Contains(r)) list.Add(r);
                }
            return list;
        }

        /// <summary>Walks every way a body can go from the spawn and marks each target it touches.</summary>
        public void Run(List<Target> targets)
        {
            _targets = targets;
            int nb = Mathf.CeilToInt(_g.W / Bucket) + 2;
            _targetBuckets = new List<(Rect2, Target, int)>[nb];
            for (int i = 0; i < nb; i++) _targetBuckets[i] = new List<(Rect2, Target, int)>();
            foreach (Target t in targets)
            {
                int n = 0;
                foreach (Rect2 box in t.Boxes())
                {
                    int sample = n++;
                    for (int i = Math.Max(0, (int)(box.Position.X / Bucket) - 1); i <= Math.Min(nb - 1, (int)(box.End.X / Bucket) + 1); i++)
                        _targetBuckets[i].Add((box, t, sample));
                }
            }
            if (Start < 0) return;
            int total = _s.Count + _g.Regions;
            var seen = Seen = new bool[total];
            var queue = new Queue<int>();
            seen[Start] = true;
            queue.Enqueue(Start);
            while (queue.Count > 0)
            {
                int node = queue.Dequeue();
                foreach (int next in Moves(node))
                    if (next >= 0 && !seen[next]) { seen[next] = true; queue.Enqueue(next); }
            }
        }

        private void TouchAt(float x, float feet)
        {
            var body = new Rect2(x - _b.HalfW, feet - _b.Height, 2f * _b.HalfW, _b.Height);
            int i = Mathf.Clamp((int)(x / Bucket), 0, _targetBuckets.Length - 1);
            foreach ((Rect2 box, Target t, int sample) in _targetBuckets[i])
            {
                if (!Overlap(body, box)) continue;
                if (t.Path == null) t.Reached = true;
                else t.SamplesReached[sample] = true;
            }
        }

        private void TouchRegion(int r)
        {
            // a swimmer goes anywhere in its volume: every target box with a cell of the region in it is touched
            Raster soft = _g.Soft;
            foreach (List<(Rect2 Box, Target T, int Sample)> bucket in _targetBuckets)
                foreach ((Rect2 box, Target t, int sample) in bucket)
                {
                    if (t.Path == null ? t.Reached : t.SamplesReached[sample]) continue;
                    if (!RegionsIn(box.Position.X, box.Position.Y, box.End.X, box.End.Y).Contains(r)) continue;
                    if (t.Path == null) t.Reached = true;
                    else t.SamplesReached[sample] = true;
                }
        }

        private IEnumerable<int> Moves(int node)
        {
            if (node >= _s.Count)
            {
                int r = node - _s.Count;
                TouchRegion(r);
                foreach (int s in _regionStates[r]) yield return s;
                foreach ((float x, float y, int kind) in _regionExits[r])
                {
                    if (x - _b.HalfW < 0f || x + _b.HalfW > _g.W || !Clear(x, y)) continue;
                    switch (kind)
                    {
                        case ExitUp:
                        {
                            // a stroke out of the surface: it clears it by what was measured for the volume
                            if (_g.RegionExit[r] <= 0f) break;
                            float v0 = Mathf.Sqrt(2f * _b.G * _g.RegionExit[r]);
                            float swim = _g.RegionSwim[r] * _b.ModelSpeed;            // what it swam across at
                            yield return Fly(x, y, 1, v0, false, 99f, 99f, 0f, -1);      // straight up
                            yield return Fly(x, y, 1, v0, false, 0f, 99f, 0f, -1);       // up and east
                            yield return Fly(x, y, -1, v0, false, 0f, 99f, 0f, -1);      // up and west
                            yield return Fly(x, y, 1, v0, false, 0f, 99f, 0f, -1, swim); // swimming east, up and east
                            yield return Fly(x, y, -1, v0, false, 0f, 99f, 0f, -1, swim);
                            break;
                        }
                        case ExitDown:
                            // out of its bottom: let go and fall, steering or not
                            yield return Fly(x, y, 1, 0f, false, 99f, 99f, 0f, -1);
                            yield return Fly(x, y, 1, 0f, false, 0f, 99f, 0f, -1);
                            yield return Fly(x, y, -1, 0f, false, 0f, 99f, 0f, -1);
                            break;
                        default:
                            // out of a side: across and down
                            yield return Fly(x, y, kind == ExitWest ? -1 : 1, 0f, false, 0f, 99f, 0f, -1);
                            break;
                    }
                }
                yield break;
            }

            (float sx, float sy, bool oneWayOnly) = _s[node];
            TouchAt(sx, sy);
            foreach (int r in _stateRegions[node]) yield return _s.Count + r;
            int k = Mathf.FloorToInt(sx / S);
            // walk to the next stand either way, or step off where there is none
            foreach (int dir in new[] { -1, 1 })
            {
                int nk = k + dir;
                int walked = nk >= 0 && nk < _nk ? WalkTo(nk, sy) : -1;
                if (walked >= 0) { yield return walked; continue; }
                float ex = sx + dir * S;
                if (ex - _b.HalfW < 0f || ex + _b.HalfW > _g.W || !Clear(ex, sy)) continue;
                yield return Fly(ex, sy, dir, 0f, true, 0f, 99f, 0f, node);       // run off the edge
                yield return Fly(ex, sy, dir, 0f, false, 99f, 99f, 0f, node);     // slip off the edge
            }
            foreach (Leave leave in Jumps)
            {
                if (leave.Drop && !oneWayOnly) continue;
                bool anyWay = !leave.RunUp && leave.HoldFrom >= 99f;
                foreach (int dir in anyWay ? new[] { 1 } : new[] { -1, 1 })
                {
                    if (leave.RunUp)
                    {
                        // a run-up needs half a metre of ground behind it
                        int b1 = k - dir, b2 = k - 2 * dir;
                        if (b1 < 0 || b2 < 0 || b1 >= _nk || b2 >= _nk) continue;
                        int back1 = WalkTo(b1, sy);
                        if (back1 < 0 || WalkTo(b2, _s[back1].Y) < 0) continue;
                    }
                    float v0 = !leave.Jump ? 0f : leave.Tap ? _b.TapV0 : _b.V0;
                    yield return Fly(sx, sy, dir, v0, leave.RunUp, leave.HoldFrom, leave.HoldTo, leave.Drop ? leave.LedgesFrom : 0f, node);
                }
            }
        }

        /// <summary>The stand at column <paramref name="k"/> a body walks onto from height <paramref name="y"/>.</summary>
        private int WalkTo(int k, float y)
        {
            int best = -1;
            float bd = float.MaxValue;
            foreach (int i in _byK[k])
            {
                float dy = _s[i].Y - y;            // + down
                if (dy < -StepUp - Eps || dy > StepDown + Eps) continue;
                if (Mathf.Abs(dy) < bd) { bd = Mathf.Abs(dy); best = i; }
            }
            return best;
        }

        private int Fly(float x, float y, int dir, float v0, bool runUp, float holdFrom, float holdTo, float ledgesFrom, int from,
            float startSpeed = 0f)
        {
            float y0 = y;
            float vx = runUp ? dir * _b.ModelSpeed : dir * startSpeed;
            bool drop = ledgesFrom > 0f;
            for (int k = 1; k <= 360; k++)
            {
                float t = k * Tick;
                bool hold = t >= holdFrom && t < holdTo;
                vx = hold ? Mathf.MoveToward(vx, dir * _b.ModelSpeed, _b.AirAccel * Tick) : Mathf.MoveToward(vx, 0f, _b.AirFriction * Tick);
                float nx = x + vx * Tick;
                float ny = y0 - (v0 * t - 0.5f * _b.G * t * t);
                bool falling = ny > y;
                if (nx - _b.HalfW < 0f || nx + _b.HalfW > _g.W) return -1;              // the sealed sides
                if (falling)
                {
                    // a one-way met from above (one dropped through holds again from ledgesFrom)
                    if (!drop || t >= ledgesFrom)
                        foreach (Seg s in Buckets(nx))
                            if (y <= s.Y + Eps && ny >= s.Y - Eps && nx + _b.HalfW > s.X0 + Eps && nx - _b.HalfW < s.X1 - Eps && Clear(nx, s.Y))
                            {
                                int at = Land(nx, s.Y);
                                if (at >= 0) return at;
                            }
                    // ground met from above: the first row with a top under the box
                    int jFrom = _g.Solid.Row(y), jTo = _g.Solid.Row(ny) + 1;
                    for (int j = Math.Max(1, jFrom); j <= jTo && j < _g.Solid.NY; j++)
                    {
                        float top = _g.Solid.Y0 + j * R;
                        if (top < y - Eps || top > ny + Eps) continue;
                        if (_g.Solid.Count(nx - _b.HalfW, top, nx + _b.HalfW, top + R, outsideCounts: false) == 0) continue;
                        if (!Clear(nx, top)) return -1;                                  // it would stand in a wall's foot
                        int at = Land(nx, Quant(top));
                        return at;
                    }
                    if (!Clear(nx, ny)) return -1;                                       // a wall: no sliding
                }
                else
                {
                    // rising: the swept box must be free (no ceiling passed between two ticks)
                    if (Blocked(nx, ny - _b.Height, y) > 0) return -1;
                    if (Hurts(nx, ny - _b.Height, y)) return -1;
                }
                if (Hurts(nx, ny - _b.Height, ny)) return -1;
                TouchAt(nx, ny);
                if (_g.Regions > 0)
                {
                    // in a volume once its ground point is (the ground point rule), not once any part of the box is
                    List<int> regions = RegionsAtPoint(nx, ny - GpInset);
                    if (regions.Count > 0) return _s.Count + regions[0];
                }
                if (ny > _g.H + 2f) return -1;
                x = nx;
                y = ny;
            }
            return -1;
        }

        /// <summary>The stand a body that met ground (or a one-way) at height <paramref name="y"/> comes to: the
        /// nearest within 0.3 m at that height, or a step from it (a slope's raster).</summary>
        private int Land(float x, float y)
        {
            int k = Mathf.FloorToInt(x / S);
            int best = -1;
            float d = float.MaxValue;
            for (int kk = Math.Max(0, k - 2); kk <= Math.Min(_nk - 1, k + 2); kk++)
                foreach (int i in _byK[kk])
                {
                    float dy = Mathf.Abs(_s[i].Y - y);
                    if (dy > StepUp + Eps) continue;
                    float dx = Mathf.Abs(_s[i].X - x) + dy;
                    if (dx < d) { d = dx; best = i; }
                }
            return best >= 0 && d <= 0.3f + StepUp + Eps ? best : -1;
        }

        private static bool Overlap(Rect2 a, Rect2 b) =>
            a.Position.X < b.End.X - Eps && a.End.X > b.Position.X + Eps && a.Position.Y < b.End.Y - Eps && a.End.Y > b.Position.Y + Eps;
    }
}
