namespace Fableland.MapCreation.Dev;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using Fableland.Data;
using Fableland.Debug;
using Fableland.Map;
using Fableland.MapCreation.Data;

/// <summary>
/// Headless check of the Kingdom of Horror's four greybox maps (KingdomOfHorrorMaps.gdd §2, §3, §5;
/// built by <c>Tools/realm_maps/build_kh_maps.py</c>):
/// <code>Godot --headless --path . res://Scenes/MapCreation/KhMapsCheck.tscn</code>
/// 1. <b>Bodies.</b> Each protagonist stands on a flat floor and its run and its jump are measured with real
///    physics: how fast it runs, how high its feet rise, its box.
/// 2. <b>Each map</b>, read as the run reads it (its tiles, its greybox colliders, its obstacles at full length):
///    world KH, its band, every ordinary goal, every hardship level, sealed, no foe weights of its own; one spawn,
///    two respawns, five claim points, one protect point, three destroy points; crab nests on the ground, soul
///    nests 8 m or more over the low road; its Vine Zones deal (eight seeds) and its placed obstacles stand;
///    the walks of its background walls of one family are one height (the Hollow Yard's three lengths of
///    viaduct); and, where the spec says so, a haunted tree's painted roots lie on something (ground or paint).
/// 3. <b>Reach</b> (a model that only does what a body can: each body's measured jump less 0.15 m and its run
///    less 5 %, eleven ways to leave a top - run, stand, let go, step off, drop through - one jump, no sliding up
///    walls, never within 0.15 m of an obstacle, never into lava): from the spawn, every goal point, with every
///    placed obstacle standing, and again with each seed's dealt vines at full length; the far end by the high
///    road, the same. One jump only, so Cleopastar's second never counts.
/// 4. <b>The low road is closed</b> (a flood that allows MORE than a body can: its measured jump plus 0.25 m,
///    any steering, through water, lava and every one-way): standing only on the low road's own floors, with
///    the placed obstacles standing, its far end is out of reach - and with them cut, the reach model walks it.
/// Exits 0 when everything holds.
/// </summary>
public partial class KhMapsCheck : Node
{
    private const int SpeedUp = 8;
    private const float Tick = 1f / 60f;
    private const float Step = 0.25f;          // samples along a top; the flood's grid
    private const float Touch = 0.15f;         // kept from an obstacle (its touch reaches 0.12 m)
    private const float RiseLess = 0.15f;      // the reach model's jump, under the measured
    private const float SpeedShare = 0.95f;    // the reach model's run, of the measured
    private const float RiseMore = 0.25f;      // the low road's flood, over the measured
    private const float Eps = 1e-3f;
    private const int Seeds = 8;
    private const string Zone = "rule.kh_vineZone";
    private static float PPM => Units.PixelsPerMeter;

    /// <summary>The design's terms for a map: its band, the h of its bottom edge, the highest floor of its low
    /// road, where its far end is (x from, at h) and what it holds by hand.</summary>
    private sealed record MapSpec(string Id, string Code, string Band, float BottomH, float LowMaxH, float EndX, float EndH,
        int Placed, bool Rooted = false);

    private static readonly MapSpec[] Specs =
    {
        // The maps edited again from the realm's objects (v0.17.25, `Tools/realm_maps/build_kh_redo.py`).
        new("kh_drowned_path", "L1", CombatMapTerrain.Lowground, -5f, 0f, 56f, 0f, 1),      // the Witch's Cauldron (v0.18.3)
        new("kh_hanging_wood", "S1", CombatMapTerrain.SeaLevel, -4f, 3f, 64f, 3f, 2),       // the Pumpkin Furnace (v0.18.3)
        // As the owner drew it (v0.17.27): 42 x 30 m. Rooted (the owner, 2026-12-13: "中间的树没有在地上"): its tree stands on a
        // bed of its own roots. The other three maps' trees still stand on a mound two cells wide, narrower than their roots.
        new("kh_hollow_yard", "H1", CombatMapTerrain.High, -5f, 0f, 36f, 0f, 1, Rooted: true),
        new("kh_mire_to_gate", "X1", CombatMapTerrain.SeaLevel, -5f, 0f, 58f, 0f, 2),       // the Lava Wheel (v0.18.3)
    };

    private readonly List<string> _problems = new();
    private int _checks;

    public override async void _Ready()
    {
        int ticksPerSecond = Engine.PhysicsTicksPerSecond;
        double timeScale = Engine.TimeScale;
        try
        {
            Engine.PhysicsTicksPerSecond = ticksPerSecond * SpeedUp;
            Engine.TimeScale = SpeedUp;
            await Ticks(2);
            var bodies = new List<Move>();
            foreach ((string id, string scene) in ProtagonistRoster.Entries) bodies.Add(await Measure(id, scene));
            GD.Print("  bodies " + string.Join(" · ", bodies.Select(b =>
                $"{b.Name} rises {b.Rise:0.00} m, runs {b.Speed:0.0} m/s, box {2f * b.HalfW:0.00} x {b.Height:0.00} m")));
            foreach (MapSpec spec in Specs) CheckMap(spec, bodies);
        }
        catch (Exception e)
        {
            _problems.Add("the check threw: " + e);
        }
        finally
        {
            Engine.PhysicsTicksPerSecond = ticksPerSecond;
            Engine.TimeScale = timeScale;
            foreach (string action in new[] { "move_left", "move_right", "jump" })
                if (InputMap.HasAction(action)) Input.ActionRelease(action);
        }
        foreach (string problem in _problems) GD.Print("FAIL  " + problem);
        GD.Print(_problems.Count == 0
            ? $"KhMapsCheck: OK ({_checks} checks)"
            : $"KhMapsCheck: {_problems.Count} problem(s) in {_checks} checks");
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

    // ── 1. Bodies ────────────────────────────────────────────────────────────────────────

    /// <summary>A body's movement, as measured, and the reach model's share of it.</summary>
    private sealed class Move
    {
        public string Name;
        public float HalfW, Height;        // its box, m
        public float Speed, Rise;          // measured: m/s, m
        public float AirAccel, AirFriction, G;
        public float ModelSpeed => Speed * SpeedShare;
        public float ModelRise => Rise - RiseLess;
        public float V0 => Mathf.Sqrt(2f * G * ModelRise);
    }

    private async Task<Move> Measure(string name, string scenePath)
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
        var move = new Move
        {
            Name = name, HalfW = size.X / 2f / PPM, Height = size.Y / PPM, Speed = speed, Rise = (rest - top) / PPM,
            AirAccel = body.AirAccel / PPM, AirFriction = body.AirFriction / PPM, G = body.Gravity / PPM,
        };
        Expect(airborne && move.Rise > 7.5f && move.Rise < 9f, $"{name}: one jump rises 7.5-9 m (measured {move.Rise:0.00} m)");
        Expect(move.Speed > 5f && move.Speed < 12f, $"{name}: runs 5-12 m/s (measured {move.Speed:0.0} m/s)");
        stage.QueueFree();
        await Ticks(3);
        return move;
    }

    // ── 2. A map, as the run reads it ───────────────────────────────────────────────────

    /// <summary>A top to stand on: a run of ground cells with air over them, or a one-way line. Metres, y down.</summary>
    private sealed record Top(float X0, float X1, float Y, bool OneWay);

    private sealed class Geo
    {
        public MapSpec Spec;
        public MapDocument Doc;
        public int W, H;
        public readonly HashSet<(int X, int Y)> Solid = new();
        public readonly HashSet<(int X, int Y)> Zone = new();
        public readonly List<Top> Ground = new(), Ledges = new();
        public readonly List<Rect2> Water = new(), Hazards = new();
        public readonly List<(string Id, string Kind, Rect2 Body)> Placed = new();
        public readonly List<Vector2> Spawns = new(), Respawns = new();
        public readonly List<(string Modes, Vector2 Feet)> Goals = new();
        public readonly List<(string Foe, Vector2 Feet)> Nests = new();
        /// <summary>The walk of each background wall: its kind's family, its object, its height (h, m).</summary>
        public readonly List<(string Family, string Id, float H)> Walks = new();
        /// <summary>The haunted trees placed by hand: where each is rooted (m).</summary>
        public readonly List<(string Id, Vector2 Root)> Trees = new();
        public MapLayerData Field;
        public float Hm(float y) => Spec.BottomH + H - y;     // metres over the main floor
        public float Ym(float h) => Spec.BottomH + H - h;
    }

    private Geo Read(MapSpec spec, MapDocument doc)
    {
        MapLayerData field = doc.Layers.Find(l => l?.Role == MapLayerData.RoleBattlefield);
        var g = new Geo { Spec = spec, Doc = doc, W = field.GridW, H = field.GridH, Field = field };
        foreach (PlacedTile t in field.Tiles)
        {
            if (t.DefId == Zone) { g.Zone.Add((t.X, t.Y)); continue; }
            if (!TileRegistry.TryGet(t.DefId, out TileDef def) || def.Category != TileCategory.Ground || def.EffectArea != null) continue;
            for (int dy = 0; dy < def.FootprintH; dy++)
                for (int dx = 0; dx < def.FootprintW; dx++) g.Solid.Add((t.X + dx, t.Y + dy));
        }
        Dictionary<string, PlacedObject> index = ObjectPlacement.Index(field);
        foreach (PlacedObject o in field.Objects ?? new List<PlacedObject>())
        {
            if (!ObjectKindRegistry.TryGet(o.Kind, out ObjectKind kind)) { Expect(false, $"{spec.Id}: {o.Id} is of an unknown kind {o.Kind}"); continue; }
            var feet = new Vector2(o.X / PPM, o.Y / PPM);
            switch (o.Kind)
            {
                case "core.spawn": g.Spawns.Add(feet); continue;
                case "core.respawn": g.Respawns.Add(feet); continue;
                case "core.nest": g.Nests.Add((o.Prop("foe", ""), feet)); continue;
                case "core.goal": g.Goals.Add((o.Prop("for", ""), feet)); continue;
            }
            foreach ((SampledCollider c, _) in ObjectPlacement.WorldColliders(o, kind, index))
            {
                Rect2 r = Bounds(c);
                // An obstacle placed by hand, whichever kind of the vine's family it was placed as (§5.2a).
                if (kind.Behaviours != null && kind.Behaviours.Exists(b => b?.Type is "hauntedVine" or "hauntedTree"))
                {
                    g.Placed.Add((o.Id, o.Kind, r));
                    if (kind.Behaviours.Exists(b => b?.Type == "hauntedTree")) g.Trees.Add((o.Id, feet));
                }
                else if (c.Role == ColliderRoles.OneWay)
                {
                    Expect(r.Size.Y < Eps, $"{spec.Id}: the one-way {o.Id} is level");
                    g.Ledges.Add(new Top(r.Position.X, r.End.X, r.Position.Y, true));
                    if (kind.IsBackground) g.Walks.Add((kind.FamilyId, o.Id, g.Hm(r.Position.Y)));
                }
                else if (c.Role == ColliderRoles.Solid && OnCells(r))
                {
                    // An object's own body that fills whole cells is ground to a body, as cells are (the root bed
                    // under the Hollow Yard's tree: an object's, so that no liquid is dammed by it — Liquids.gdd §4.2).
                    for (int y = Mathf.RoundToInt(r.Position.Y); y < Mathf.RoundToInt(r.End.Y); y++)
                        for (int x = Mathf.RoundToInt(r.Position.X); x < Mathf.RoundToInt(r.End.X); x++) g.Solid.Add((x, y));
                }
                else if (c.Role == ColliderRoles.Soft && c.HasTag("water")) g.Water.Add(r);
                else if (c.Role == ColliderRoles.Hazard) g.Hazards.Add(r);
                else if (c.Role == ColliderRoles.Trigger && kind.Behaviours is { Count: > 0 }) { }   // a mechanism's own (the dragon's hub): no body meets it
                else Expect(false, $"{spec.Id}: {o.Id} is a {c.Role} collider - ground here is tiles, or an object's body that fills whole cells");
            }
        }
        for (int y = 0; y < g.H; y++)
            for (int x = 0; x < g.W;)
            {
                if (!g.Solid.Contains((x, y)) || g.Solid.Contains((x, y - 1))) { x++; continue; }
                int x0 = x;
                while (x < g.W && g.Solid.Contains((x, y)) && !g.Solid.Contains((x, y - 1))) x++;
                g.Ground.Add(new Top(x0, x, y, false));
            }
        return g;
    }

    /// <summary>A box whose four sides lie on the 1 m grid (m).</summary>
    private static bool OnCells(Rect2 r)
    {
        static bool Whole(float v) => Mathf.Abs(v - Mathf.Round(v)) < 0.01f;
        return r.Size.X > 0.5f && r.Size.Y > 0.5f && Whole(r.Position.X) && Whole(r.Position.Y) && Whole(r.End.X) && Whole(r.End.Y);
    }

    // ── 2b. The look a map must keep: walks of one height, a tree's roots on something ─────

    private const string TreeStages = "res://Assets/Sprites/Obstacles/HauntedTree/tree_stages.json";
    private const float RootsUnder = 0.3f;     // m under a tree's root line within which something must be drawn
    private const float RootsStep = 0.125f;    // m between the samples across its roots

    /// <summary>The spread of the grown haunted tree's painted roots, m west and east of its root: read from its
    /// grown still as the game draws it (ObstacleArt.DrawStill: the picture's root on the tree's, slimmed across to
    /// its trunk's width). NaN when its pictures are not in the project (then it is drawn plain and has no roots).</summary>
    private static (float West, float East) TreeRoots()
    {
        string text = ResText.Read(TreeStages);
        if (text == null) return (float.NaN, float.NaN);
        using JsonDocument doc = JsonDocument.Parse(text);
        JsonElement s = doc.RootElement;
        float rootX = s.GetProperty("root")[0].GetSingle(), rootY = s.GetProperty("root")[1].GetSingle();
        float fullPx = s.GetProperty("full_m").GetSingle() * s.GetProperty("px_per_m").GetSingle();
        string still = null;
        foreach (JsonElement stage in s.GetProperty("stages").EnumerateArray()) still = stage.GetProperty("still").GetString();
        Image image = Image.LoadFromFile(ProjectSettings.GlobalizePath(TreeStages[..(TreeStages.LastIndexOf('/') + 1)] + still));
        if (image == null || image.IsEmpty()) return (float.NaN, float.NaN);
        var tree = Balance.Load<HauntedTreeNumbers>(HauntedTreeNumbers.Path);
        float k = Units.Px(tree.Trunk.HeightM) / s.GetProperty("body_share").GetSingle() / fullPx;
        float across = Mathf.Clamp(Units.Px(tree.Trunk.WidthM) / (s.GetProperty("column_share").GetSingle() * fullPx * k), 0.8f, 1.3f);
        int x0 = int.MaxValue, x1 = int.MinValue, rows = Mathf.CeilToInt(Units.Px(RootsUnder) / k);
        for (int y = Mathf.Max(0, (int)rootY - rows); y <= Mathf.Min(image.GetHeight() - 1, (int)rootY); y++)
            for (int x = 0; x < image.GetWidth(); x++)
                if (image.GetPixel(x, y).A > 0.5f) { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); }
        if (x1 < x0) return (float.NaN, float.NaN);
        return ((rootX - x0) * k * across / PPM, (x1 + 1 - rootX) * k * across / PPM);
    }

    /// <summary>What a map shows at a point of its battlefield: the paint of the objects placed on it (each
    /// picture's own pixels, read from its file; a turned object, a part and a hidden helper are left out).</summary>
    private sealed class Paint
    {
        private readonly List<(Image Image, Vector2 Corner, bool Flip)> _sprites = new();

        public Paint(MapLayerData field)
        {
            foreach (PlacedObject o in field.Objects ?? new List<PlacedObject>())
            {
                if (!ObjectKindRegistry.TryGet(o.Kind, out ObjectKind kind) || kind.IsMarker || string.IsNullOrEmpty(kind.Art?.Sprite)) continue;
                if (kind.Art.FrameCount > 1 || Mathf.Abs(o.Rot) > 0.01f || !string.IsNullOrEmpty(o.Parent) || o.Prop("draw") == "none") continue;
                Image image = Image.LoadFromFile(ProjectSettings.GlobalizePath(kind.Art.Sprite));
                if (image == null || image.IsEmpty()) continue;
                MapPoint pivot = kind.Art.PivotPoint;
                _sprites.Add((image, new Vector2(o.X - (o.FlipX ? image.GetWidth() - pivot.X : pivot.X), o.Y - pivot.Y), o.FlipX));
            }
        }

        /// <summary>Is a point (m) painted?</summary>
        public bool At(float xM, float yM)
        {
            foreach ((Image image, Vector2 corner, bool flip) in _sprites)
            {
                int x = Mathf.FloorToInt(xM * PPM - corner.X), y = Mathf.FloorToInt(yM * PPM - corner.Y);
                if (x < 0 || y < 0 || x >= image.GetWidth() || y >= image.GetHeight()) continue;
                if (image.GetPixel(flip ? image.GetWidth() - 1 - x : x, y).A > 0.5f) return true;
            }
            return false;
        }
    }

    /// <summary>A haunted tree's roots lie on something: across the whole spread of its painted roots, ground or
    /// an object's paint is drawn within <see cref="RootsUnder"/> under its root line. (The owner on the Hollow
    /// Yard, 2026-12-13: "中间的树没有在地上": it stood on a mound two cells wide and its roots, 5.8 m wide, hung in
    /// the air either side.) Returns the metres of its roots that hang over nothing.</summary>
    private static float RootsInTheAir(Geo g, Paint paint, Vector2 root, (float West, float East) roots)
    {
        float bare = 0f;
        for (float x = root.X - roots.West + RootsStep / 2f; x < root.X + roots.East; x += RootsStep)
        {
            bool held = false;
            for (float d = 0.02f; d <= RootsUnder + Eps && !held; d += 0.04f)
                held = g.Solid.Contains((Mathf.FloorToInt(x), Mathf.FloorToInt(root.Y + d))) || paint.At(x, root.Y + d);
            if (!held) bare += RootsStep;
        }
        return bare;
    }

    private static Rect2 Bounds(SampledCollider c)
    {
        MapPoint[] pts = c.Outline();
        float x0 = pts.Min(p => p.X), x1 = pts.Max(p => p.X), y0 = pts.Min(p => p.Y), y1 = pts.Max(p => p.Y);
        return new Rect2(x0 / PPM, y0 / PPM, (x1 - x0) / PPM, (y1 - y0) / PPM);
    }

    private void CheckMap(MapSpec spec, List<Move> bodies)
    {
        string path = ProjectSettings.GlobalizePath($"res://Maps/{spec.Id}.json");
        MapDocument doc = MapJson.Load(path, out _);
        Expect(doc != null, $"{spec.Id}: the map loads");
        if (doc == null) return;
        Geo g = Read(spec, doc);
        string n = $"{spec.Code} {spec.Id}";

        // The frame.
        Expect(doc.World == "KH" && doc.Worlds is { Count: 1 } && doc.Worlds[0] == "KH", $"{n}: world KH (has {doc.World} / {string.Join(",", doc.Worlds ?? new List<string>())})");
        Expect(doc.Terrain == spec.Band, $"{n}: band {spec.Band} (has {doc.Terrain})");
        foreach (string goal in new[] { CombatMapGoals.Claim, CombatMapGoals.Protect, CombatMapGoals.Destroy, CombatMapGoals.Slaughter })
            Expect(doc.Goals != null && doc.Goals.Contains(goal), $"{n}: serves {goal}");
        Expect(doc.HardshipLevels is not { Count: > 0 }, $"{n}: every hardship level");
        Expect(doc.Bounds == "sealed", $"{n}: sealed (has {doc.Bounds})");
        Expect(doc.FoeCompositions is not { Count: > 0 }, $"{n}: names no foe weights (the world's crab 50 · soul 50)");
        int Count(string mode) => g.Goals.Count(goal => goal.Modes.Split(',').Contains(mode));
        Expect(g.Spawns.Count == 1, $"{n}: one spawn (has {g.Spawns.Count})");
        Expect(g.Respawns.Count == 2, $"{n}: two respawns (has {g.Respawns.Count})");
        Expect(Count("claim") == 5 && Count("protect") == 1 && Count("destroy") == 3,
            $"{n}: five claim, one protect, three destroy points (has {Count("claim")}, {Count("protect")}, {Count("destroy")})");
        Expect(g.Placed.Count == spec.Placed, $"{n}: {spec.Placed} obstacles placed by hand (has {g.Placed.Count})");
        Expect(g.Zone.Count > 0, $"{n}: paints a Vine Zone");

        var crabs = g.Nests.Where(x => x.Foe == "crab").ToList();
        var souls = g.Nests.Where(x => x.Foe == "soul").ToList();
        Expect(crabs.Count >= 1 && souls.Count == 2, $"{n}: crab nests and two soul nests (has {crabs.Count}, {souls.Count})");
        foreach ((_, Vector2 feet) in crabs)
            Expect(OnGround(g, feet), $"{n}: the crab nest at {feet.X:0.#} m stands on the ground");
        var soulLifts = new List<string>();
        foreach ((_, Vector2 feet) in souls)
        {
            float over = g.Hm(feet.Y) - LowFloorH(g, feet.X);
            soulLifts.Add($"{over:0.0} m");
            Expect(over >= 8f - Eps, $"{n}: the soul nest at ({feet.X:0.#}, {g.Hm(feet.Y):0.#}) is 8 m or more over the low road (it is {over:0.0} m)");
        }
        Expect(g.Spawns.Count > 0 && OnGround(g, g.Spawns[0]), $"{n}: the spawn stands on the ground");

        // The walks of background walls of one family are one height (the owner on the Hollow Yard, 2026-12-13:
        // "中间的石柱比旁边的矮": the three lengths of its viaduct).
        var lookNotes = new List<string>();
        foreach (IGrouping<string, (string Family, string Id, float H)> family in g.Walks.GroupBy(w => w.Family))
        {
            if (family.Count() < 2) continue;
            float lo = family.Min(w => w.H), hi = family.Max(w => w.H);
            Expect(hi - lo < 0.02f, $"{n}: the walks of its {family.Count()} walls of {family.Key} are one height "
                                    + $"({string.Join(", ", family.Select(w => $"{w.Id} {w.H:0.00} m"))})");
            lookNotes.Add($"{family.Count()} walks of {family.Key} at h {lo:0.00} m");
        }
        if (spec.Rooted)
        {
            (float West, float East) roots = TreeRoots();
            Expect(g.Trees.Count > 0 && !float.IsNaN(roots.West), $"{n}: has a haunted tree, and its painted roots are read ({g.Trees.Count} trees)");
            var paint = new Paint(g.Field);
            foreach ((string id, Vector2 root) in g.Trees)
            {
                if (float.IsNaN(roots.West)) break;
                float bare = RootsInTheAir(g, paint, root, roots);
                Expect(bare < 0.2f, $"{n}: the haunted tree {id}'s roots are on the ground — {bare:0.00} m of their {roots.West + roots.East:0.0} m "
                                    + $"hang over nothing (no ground and no paint within {RootsUnder} m under its root line)");
                lookNotes.Add($"the tree {id}'s roots ({roots.West + roots.East:0.0} m) lie on ground or paint, {bare:0.00} m in the air");
            }
        }

        // The Vine Zones deal, inside their cells and clear of every marker's body.
        var dealtSets = new List<List<Rect2>>();
        int dealtCount = 0;
        for (int s = 0; s < Seeds; s++)
        {
            MapDocument play = RuleResolver.ForPlay(doc, new DetRandom($"khmaps:{spec.Id}:{s}"), out List<ResolvedSpawn> dealt, nodeLevel: 3);
            var bodiesDealt = new List<Rect2>();
            MapLayerData field = play.Layers.Find(l => l?.Role == MapLayerData.RoleBattlefield);
            Dictionary<string, PlacedObject> index = ObjectPlacement.Index(field);
            foreach (PlacedObject o in field.Objects ?? new List<PlacedObject>())
            {
                if (o.Id == null || !o.Id.StartsWith("rz") || !ObjectKindRegistry.TryGet(o.Kind, out ObjectKind kind)) continue;
                foreach ((SampledCollider c, _) in ObjectPlacement.WorldColliders(o, kind, index)) bodiesDealt.Add(Bounds(c));
            }
            Expect(dealt.Count > 0 && bodiesDealt.Count == dealt.Count, $"{n}: seed {s} deals its Vine Zones ({dealt.Count} dealt, {bodiesDealt.Count} built)");
            foreach (Rect2 b in bodiesDealt)
            {
                bool inZone = true;
                for (int y = Mathf.FloorToInt(b.Position.Y + Eps); y < Mathf.CeilToInt(b.End.Y - Eps); y++)
                    for (int x = Mathf.FloorToInt(b.Position.X + Eps); x < Mathf.CeilToInt(b.End.X - Eps); x++)
                        inZone &= g.Zone.Contains((x, y));
                Expect(inZone, $"{n}: seed {s} deals a body inside its zone ({b})");
                foreach ((string modes, Vector2 feet) in g.Goals.Concat(g.Nests.Where(x => x.Foe == "crab").Select(x => (x.Foe, x.Feet))))
                    Expect(!b.Intersects(BodyAt(feet, 0.75f, 2f)), $"{n}: seed {s} deals a body on the {modes} point at {feet.X:0.#} m");
            }
            dealtSets.Add(bodiesDealt);
            dealtCount += bodiesDealt.Count;
        }

        // Reach: every goal point, and the far end, with everything standing; again with each seed's vines.
        var reachNotes = new List<string>();
        foreach (Move m in bodies)
        {
            var ways = new List<(string Name, List<Rect2> Dealt)> { ("standing", new List<Rect2>()) };
            for (int s = 0; s < Seeds; s++) ways.Add(($"seed {s}", dealtSets[s]));
            int worst = int.MaxValue;
            foreach ((string wayName, List<Rect2> dealt) in ways)
            {
                var field = new Field(g, m, ledges: true, obstacles: true, hazards: false, dealt, lowMaxY: float.NaN);
                HashSet<int> reached = field.Reach(field.Nearest(g.Spawns[0]));
                int got = 0;
                foreach ((string modes, Vector2 feet) in g.Goals)
                {
                    bool ok = field.Reached(reached, feet);
                    got += ok ? 1 : 0;
                    Expect(ok, $"{n}: {m.Name} reaches the {modes} point at ({feet.X:0.#}, {g.Hm(feet.Y):0.#}) from the spawn with one jump ({wayName})");
                }
                worst = Math.Min(worst, got);
                Expect(field.ReachedEnd(reached), $"{n}: {m.Name} passes the high road to x {spec.EndX:0} without cutting anything ({wayName})");
            }
            reachNotes.Add($"{m.Name} {worst}/{g.Goals.Count}");
        }

        // The low road: closed while its obstacles stand, a road when they are cut.
        var lowNotes = new List<string>();
        foreach (Move m in bodies)
        {
            bool sealedEast = LowRoadSealed(g, m, fromWest: true, out float highest);
            Expect(sealedEast, $"{n}: {m.Name} cannot pass the low road west to east without cutting (a flood of more than a body can do reached x {spec.EndX:0})");
            bool sealedWest = LowRoadSealed(g, m, fromWest: false, out _);
            var cut = new Field(g, m, ledges: false, obstacles: false, hazards: true, new List<Rect2>(), lowMaxY: g.Ym(spec.LowMaxH));
            HashSet<int> walked = cut.Reach(cut.Nearest(g.Spawns[0]));
            Expect(cut.ReachedEnd(walked), $"{n}: {m.Name} walks the low road to its end once its obstacles are cut");
            lowNotes.Add($"{m.Name} {(sealedEast ? "closed" : "OPEN")} eastward (feet ≤ {highest:0.0} m), {(sealedWest ? "closed" : "open")} westward");
        }

        GD.Print($"  map    {n}: {spec.Band} {g.W}x{g.H} m · {Count("claim")} claim, {Count("protect")} protect, {Count("destroy")} destroy · " +
                 $"{crabs.Count} crab + {souls.Count} soul nests (souls {string.Join(", ", soulLifts)} over the low road) · " +
                 $"{g.Placed.Count} placed obstacles · {g.Zone.Count} zone cells deal {dealtCount} in {Seeds} seeds");
        GD.Print($"  reach  {n}: goal points reached with one jump, the worst of standing and {Seeds} seeds: {string.Join(" · ", reachNotes)}; the high road passed by all");
        GD.Print($"  low    {n}: {string.Join(" · ", lowNotes)}; cut, it is walked by all");
        if (lookNotes.Count > 0) GD.Print($"  look   {n}: {string.Join(" · ", lookNotes)}");
    }

    private static Rect2 BodyAt(Vector2 feet, float halfW, float height) => new(feet.X - halfW, feet.Y - height, 2f * halfW, height);

    private static bool OnGround(Geo g, Vector2 feet) =>
        g.Ground.Any(t => Mathf.Abs(t.Y - feet.Y) < Eps && feet.X > t.X0 - Eps && feet.X < t.X1 + Eps);

    /// <summary>The low road's floor under x, in h: its highest ground top there, or water's surface.</summary>
    private static float LowFloorH(Geo g, float x)
    {
        float best = float.NegativeInfinity;
        foreach (Top t in g.Ground)
            if (x >= t.X0 && x <= t.X1 && g.Hm(t.Y) <= g.Spec.LowMaxH + Eps) best = Mathf.Max(best, g.Hm(t.Y));
        foreach (Rect2 w in g.Water)
            if (x >= w.Position.X && x <= w.End.X) best = Mathf.Max(best, g.Hm(w.Position.Y));
        return best;
    }

    // ── 3. Reach: what a body can do ────────────────────────────────────────────────────

    /// <summary>A way to leave a top: jump or not, run up or not, when the direction is held, off its edge
    /// (from where the box leaves it), through a one-way (and from when the one-ways under it hold again).</summary>
    private sealed record Leave(bool Jump, bool RunUp, float HoldFrom, float HoldTo, bool EdgeOnly, bool Drop, float LedgesFrom);

    private static readonly Leave[] Leaves =
    {
        new(true, true, 0f, 99f, false, false, 0f),      // run and jump
        new(true, false, 0f, 99f, false, false, 0f),     // jump from standing, steering
        new(true, false, 99f, 99f, false, false, 0f),    // straight up
        new(true, true, 0f, 0.5f, false, false, 0f),     // run, jump, let go at the top
        new(true, true, 0f, 0.2f, false, false, 0f),     // run, jump, let go early
        new(true, false, 0.45f, 99f, false, false, 0f),  // up, then across
        new(false, true, 0f, 99f, true, false, 0f),      // run off the edge
        new(false, false, 99f, 99f, true, false, 0f),    // slip off the edge
        new(false, false, 99f, 99f, false, true, 0.3f),  // drop through, straight
        new(false, false, 0f, 99f, false, true, 0.3f),   // drop through, steering
        new(false, false, 99f, 99f, false, true, 99f),   // drop through everything
    };

    /// <summary>One body on one map: where it can stand (a sample every 0.25 m of every top it may use) and
    /// where each way of leaving a sample lands it.</summary>
    private sealed class Field
    {
        private readonly Geo _g;
        private readonly Move _m;
        private readonly bool _ledges, _hazards;
        private readonly float _lowMaxY;              // NaN: every ground top; else only tops this low (y ≥)
        private readonly List<Rect2> _blocks = new(); // obstacles, grown by the touch
        private readonly List<Top> _tops = new();
        private readonly List<(float X, float Y, int Top, bool Wet)> _s = new();
        private readonly List<List<int>> _byTop = new();

        public Field(Geo g, Move m, bool ledges, bool obstacles, bool hazards, List<Rect2> dealt, float lowMaxY)
        {
            _g = g; _m = m; _ledges = ledges; _hazards = hazards; _lowMaxY = lowMaxY;
            if (obstacles) foreach ((_, _, Rect2 b) in g.Placed) _blocks.Add(b.Grow(Touch));
            foreach (Rect2 b in dealt) _blocks.Add(b.Grow(Touch));
            foreach (Top t in g.Ground) if (float.IsNaN(lowMaxY) || t.Y >= lowMaxY - Eps) _tops.Add(t);
            if (ledges) _tops.AddRange(g.Ledges);
            for (int i = 0; i < _tops.Count; i++)
            {
                var list = new List<int>();
                Top t = _tops[i];
                for (float x = t.X0 + Step / 2f; x < t.X1; x += Step)
                {
                    if (!Clear(x, t.Y)) continue;
                    list.Add(_s.Count);
                    _s.Add((x, t.Y, i, InWater(x, t.Y)));
                }
                _byTop.Add(list);
            }
        }

        public int Nearest(Vector2 feet)
        {
            int best = -1;
            float d = float.MaxValue;
            for (int i = 0; i < _s.Count; i++)
            {
                if (Mathf.Abs(_s[i].Y - feet.Y) > Eps) continue;
                float dx = Mathf.Abs(_s[i].X - feet.X);
                if (dx < d) { d = dx; best = i; }
            }
            return d <= 0.5f ? best : -1;
        }

        public bool Reached(HashSet<int> reached, Vector2 feet) =>
            reached.Any(i => Mathf.Abs(_s[i].Y - feet.Y) < Eps && Mathf.Abs(_s[i].X - feet.X) <= 0.5f);

        public bool ReachedEnd(HashSet<int> reached) =>
            reached.Any(i => _s[i].X >= _g.Spec.EndX && Mathf.Abs(_g.Hm(_s[i].Y) - _g.Spec.EndH) < Eps);

        public HashSet<int> Reach(int start)
        {
            var seen = new HashSet<int>();
            if (start < 0) return seen;
            var queue = new Queue<int>();
            seen.Add(start);
            queue.Enqueue(start);
            while (queue.Count > 0)
                foreach (int j in Moves(queue.Dequeue()))
                    if (j >= 0 && seen.Add(j)) queue.Enqueue(j);
            return seen;
        }

        private IEnumerable<int> Moves(int i)
        {
            (float x, float y, int top, bool wet) = _s[i];
            List<int> row = _byTop[top];
            int k = row.IndexOf(i);
            // walk along the top
            if (k > 0 && _s[row[k - 1]].X >= x - Step - Eps) yield return row[k - 1];
            if (k < row.Count - 1 && _s[row[k + 1]].X <= x + Step + Eps) yield return row[k + 1];
            // walk across to a top that meets this one at the same height
            Top t = _tops[top];
            for (int o = 0; o < _tops.Count; o++)
            {
                Top u = _tops[o];
                if (o == top || Mathf.Abs(u.Y - t.Y) > Eps || _byTop[o].Count == 0) continue;
                if (k == row.Count - 1 && Mathf.Abs(u.X0 - t.X1) < Eps) yield return _byTop[o][0];
                if (k == 0 && Mathf.Abs(u.X1 - t.X0) < Eps) yield return _byTop[o][^1];
            }
            if (wet)
            {
                // in the water: wade to its side and climb out onto a bank flush with its surface
                foreach (Rect2 w in _g.Water)
                {
                    if (x < w.Position.X || x > w.End.X) continue;
                    for (int o = 0; o < _tops.Count; o++)
                    {
                        Top u = _tops[o];
                        if (u.OneWay || Mathf.Abs(u.Y - w.Position.Y) > Eps || _byTop[o].Count == 0) continue;
                        if (Mathf.Abs(u.X1 - w.Position.X) < Eps && x - w.Position.X < 1.5f) yield return _byTop[o][^1];
                        if (Mathf.Abs(u.X0 - w.End.X) < Eps && w.End.X - x < 1.5f) yield return _byTop[o][0];
                    }
                }
                yield break;
            }
            foreach (Leave leave in Leaves)
            {
                if (leave.Drop && !t.OneWay) continue;
                bool anyWay = !leave.EdgeOnly && !leave.RunUp && leave.HoldFrom >= 99f;     // no direction to it
                foreach (int dir in anyWay ? new[] { 1 } : new[] { -1, 1 })
                {
                    if (leave.EdgeOnly && (dir > 0 ? k != row.Count - 1 : k != 0)) continue;
                    if (leave.RunUp)
                    {
                        // a run-up needs half a metre of top behind it
                        int back = k - 2 * dir;
                        if (back < 0 || back >= row.Count || Mathf.Abs(_s[row[back]].X - (x - dir * 2f * Step)) > Eps) continue;
                    }
                    yield return Fly(x, y, dir, leave, top);
                }
            }
        }

        private int Fly(float x, float y, int dir, Leave leave, int fromTop)
        {
            if (leave.EdgeOnly)
            {
                // it walks to the edge and falls from where its box leaves the top
                Top t = _tops[fromTop];
                x = dir > 0 ? t.X1 + _m.HalfW + 0.01f : t.X0 - _m.HalfW - 0.01f;
                if (!Clear(x, y)) return -1;
            }
            float y0 = y;
            float vx = leave.RunUp ? dir * _m.ModelSpeed : 0f;
            float v0 = leave.Jump ? _m.V0 : 0f;
            for (int k = 1; k <= 300; k++)
            {
                float t = k * Tick;
                bool hold = t >= leave.HoldFrom && t < leave.HoldTo;
                vx = hold ? Mathf.MoveToward(vx, dir * _m.ModelSpeed, _m.AirAccel * Tick) : Mathf.MoveToward(vx, 0f, _m.AirFriction * Tick);
                float nx = x + vx * Tick;
                float ny = y0 - (v0 * t - 0.5f * _m.G * t * t);
                bool falling = ny > y;
                if (falling && _ledges && t >= leave.LedgesFrom)
                    for (int i = 0; i < _tops.Count; i++)
                    {
                        Top u = _tops[i];
                        if (!u.OneWay || i == fromTop && t < 0.05f) continue;
                        if (y <= u.Y + Eps && ny >= u.Y - Eps && nx + _m.HalfW > u.X0 && nx - _m.HalfW < u.X1 && Clear(nx, u.Y))
                            return Land(i, nx);
                    }
                if (!ClearSolid(nx, ny))
                {
                    if (!falling) return -1;                            // a wall or a ceiling: no sliding
                    for (float row = Mathf.Ceil(y - Eps); row <= Mathf.Floor(ny + Eps); row += 1f)
                    {
                        if (!SolidUnder(nx, row)) continue;             // nothing to stand on at this height
                        if (!Clear(nx, row)) return -1;                 // it would stand in a wall's foot or an obstacle
                        for (int i = 0; i < _tops.Count; i++)
                        {
                            Top u = _tops[i];
                            if (!u.OneWay && Mathf.Abs(u.Y - row) < Eps && nx + _m.HalfW > u.X0 && nx - _m.HalfW < u.X1) return Land(i, nx);
                        }
                        return -1;   // a top it may not use (the low road keeps to its own floors)
                    }
                    return -1;
                }
                if (Hits(nx, ny)) return -1;
                if (InWater(nx, ny)) return Sink(nx, ny);
                if (ny > _g.H + 2f) return -1;
                x = nx;
                y = ny;
            }
            return -1;
        }

        private int Land(int top, float x)
        {
            List<int> row = _byTop[top];
            int best = -1;
            float d = float.MaxValue;
            foreach (int i in row)
            {
                float dx = Mathf.Abs(_s[i].X - x);
                if (dx < d) { d = dx; best = i; }
            }
            Top t = _tops[top];
            bool past = x < t.X0 + Step || x > t.X1 - Step;        // its box overhangs an end: it walks back on
            return best >= 0 && (d <= 0.3f || past && d <= _m.HalfW + 0.3f) ? best : -1;
        }

        private int Sink(float x, float y)
        {
            for (int i = 0; i < _tops.Count; i++)
            {
                Top u = _tops[i];
                if (u.OneWay || u.Y < y || x < u.X0 || x > u.X1) continue;
                bool under = _g.Water.Any(w => x >= w.Position.X && x <= w.End.X && u.Y > w.Position.Y && u.Y <= w.End.Y + Eps);
                if (under && Clear(x, u.Y)) return Land(i, x);
            }
            return -1;
        }

        /// <summary>In the water by the ground point rule (2026-12-14): the point over the soles, not the soles.</summary>
        private bool InWater(float x, float feetY)
        {
            float point = feetY - GroundPointRule.InsetPx / PPM;
            return _g.Water.Any(w => x > w.Position.X && x < w.End.X && point > w.Position.Y + Eps && point <= w.End.Y + Eps);
        }

        private Rect2 Box(float x, float feetY) => new(x - _m.HalfW, feetY - _m.Height, 2f * _m.HalfW, _m.Height);

        private bool ClearSolid(float x, float feetY)
        {
            Rect2 b = Box(x, feetY);
            if (b.Position.X < -Eps || b.End.X > _g.W + Eps) return false;      // the sealed bounds
            for (int cy = Mathf.FloorToInt(b.Position.Y + Eps); cy <= Mathf.FloorToInt(b.End.Y - Eps); cy++)
                for (int cx = Mathf.FloorToInt(b.Position.X + Eps); cx <= Mathf.FloorToInt(b.End.X - Eps); cx++)
                    if (_g.Solid.Contains((cx, cy))) return false;
            return true;
        }

        private bool SolidUnder(float x, float row)
        {
            int r = Mathf.RoundToInt(row);
            for (int cx = Mathf.FloorToInt(x - _m.HalfW + Eps); cx <= Mathf.FloorToInt(x + _m.HalfW - Eps); cx++)
                if (_g.Solid.Contains((cx, r))) return true;
            return false;
        }

        private bool Hits(float x, float feetY)
        {
            Rect2 b = Box(x, feetY);
            foreach (Rect2 o in _blocks) if (Overlap(b, o)) return true;
            if (!_hazards) foreach (Rect2 h in _g.Hazards) if (Overlap(b, h)) return true;
            return false;
        }

        private bool Clear(float x, float feetY) => ClearSolid(x, feetY) && !Hits(x, feetY);
    }

    private static bool Overlap(Rect2 a, Rect2 b) =>
        a.Position.X < b.End.X - Eps && a.End.X > b.Position.X + Eps && a.Position.Y < b.End.Y - Eps && a.End.Y > b.Position.Y + Eps;

    // ── 4. The low road: a flood that allows more than a body can ───────────────────────

    /// <summary>Whether, standing only on the low road's floors (ground tops no higher than its highest), a body
    /// that jumps <see cref="RiseMore"/> higher than it can and steers anywhere - through water, lava and every
    /// one-way - can get from one end of the low road to the other while the placed obstacles stand.
    /// <paramref name="highest"/>: the highest its feet got, in h.</summary>
    private bool LowRoadSealed(Geo g, Move m, bool fromWest, out float highest)
    {
        int nx = Mathf.FloorToInt(g.W / Step) + 1, ny = Mathf.FloorToInt(g.H / Step) + 1;
        float rise = m.Rise + RiseMore;
        float lowY = g.Ym(g.Spec.LowMaxH);
        var cap = new float[nx, ny];                  // the highest (least y) its feet may go from here
        var fits = new sbyte[nx, ny];                 // 0 unknown, 1 fits, -1 does not
        for (int i = 0; i < nx; i++) for (int j = 0; j < ny; j++) cap[i, j] = float.PositiveInfinity;

        bool Fits(int i, int j)
        {
            if (fits[i, j] != 0) return fits[i, j] > 0;
            float x = i * Step, y = j * Step;
            var b = new Rect2(x - m.HalfW, y - m.Height, 2f * m.HalfW, m.Height);
            bool ok = b.Position.X >= -Eps && b.End.X <= g.W + Eps;
            for (int cy = Mathf.FloorToInt(b.Position.Y + Eps); ok && cy <= Mathf.FloorToInt(b.End.Y - Eps); cy++)
                for (int cx = Mathf.FloorToInt(b.Position.X + Eps); ok && cx <= Mathf.FloorToInt(b.End.X - Eps); cx++)
                    ok &= !g.Solid.Contains((cx, cy));
            foreach ((_, _, Rect2 o) in g.Placed) ok &= !Overlap(b, o);
            fits[i, j] = (sbyte)(ok ? 1 : -1);
            return ok;
        }

        bool Floor(int i, int j)
        {
            float x = i * Step, y = j * Step;
            if (Mathf.Abs(y - Mathf.Round(y)) > Eps || y < lowY - Eps) return false;
            int row = Mathf.RoundToInt(y);
            for (int cx = Mathf.FloorToInt(x - m.HalfW + Eps); cx <= Mathf.FloorToInt(x + m.HalfW - Eps); cx++)
                if (g.Solid.Contains((cx, row))) return true;
            return false;
        }

        float Water(int i, int j)
        {
            float x = i * Step, y = j * Step;
            foreach (Rect2 w in g.Water) if (x > w.Position.X && x < w.End.X && y > w.Position.Y && y <= w.End.Y + Eps) return w.Position.Y;
            return float.NaN;
        }

        // Start on the low road at the end it starts from: the spawn, or a floor at the far end.
        int si = -1, sj = -1;
        if (fromWest)
        {
            si = Mathf.RoundToInt(g.Spawns[0].X / Step);
            sj = Mathf.RoundToInt(g.Spawns[0].Y / Step);
        }
        else
        {
            for (int i = nx - 1; i >= 0 && si < 0; i--)
                for (int j = 0; j < ny && si < 0; j++)
                    if (i * Step >= g.Spec.EndX && Mathf.Abs(g.Hm(j * Step) - g.Spec.EndH) < Eps && Floor(i, j) && Fits(i, j)) { si = i; sj = j; }
        }
        highest = float.NegativeInfinity;
        if (si < 0 || !Fits(si, sj)) { Expect(false, $"{g.Spec.Id}: the low road's flood finds where to start"); return false; }

        var queue = new Queue<(int, int)>();
        cap[si, sj] = sj * Step - rise;
        queue.Enqueue((si, sj));
        bool crossed = false;
        while (queue.Count > 0)
        {
            (int i, int j) = queue.Dequeue();
            float c = cap[i, j];
            if (Floor(i, j)) c = Mathf.Min(c, j * Step - rise);
            float w = Water(i, j);
            if (!float.IsNaN(w)) c = Mathf.Min(c, w - rise);
            highest = Mathf.Max(highest, g.Hm(j * Step));
            float x = i * Step;
            if (Floor(i, j) && (fromWest ? x >= g.Spec.EndX : x <= g.Spawns[0].X + 0.5f)) crossed = true;
            foreach ((int di, int dj) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                int a = i + di, b = j + dj;
                if (a < 0 || b < 0 || a >= nx || b >= ny || !Fits(a, b)) continue;
                if (b * Step < c - Eps) continue;               // higher than this jump goes
                if (c < cap[a, b] - Eps)
                {
                    cap[a, b] = c;
                    queue.Enqueue((a, b));
                }
            }
        }
        return !crossed;
    }
}
