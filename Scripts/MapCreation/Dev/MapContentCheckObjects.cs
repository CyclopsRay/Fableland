namespace Fableland.MapCreation.Dev;

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Godot;
using Fableland.Map;
using Fableland.MapCreation.Data;
using Fableland.MapCreation.Playtest;
using Fableland.MapCreation.Runtime;

/// <summary>
/// MapObjects.gdd §13 — the objects part of the content check: every kind file parses and every
/// collider is well-formed; every shipped and dev map's objects resolve within the budgets (§14);
/// a format-3 map is still written as format 3; PARITY — art, colliders and marker points land on
/// the same world points in the arena, the Playtest and <see cref="ObjectPlacement"/>, flipped,
/// turned and attached; the bounds seal; and a real Pomegraknight dropped on every standable
/// collider of the demo map lands and stands, while a dome's side slides it off.
/// </summary>
public partial class MapContentCheck
{
    private const string ObjectsDemoMap = "res://Maps/Dev/objects_demo.json";

    /// <summary>§14 budgets, per map.</summary>
    private const int MaxShapesPerMap = 600;
    private const int MaxMovingBodies = 16;
    private const string WindmillDemoMap = "res://Maps/Dev/windmill_demo.json";

    private void RunObjectSelfTests()
    {
        string root = ProjectSettings.GlobalizePath("res://");
        ObjectKindCatalog.Reload();
        Absorb("ColliderSampling", ColliderSampling.SelfTest());
        Absorb("ObjectPlacement", ObjectPlacement.SelfTest());
        Absorb("ObjectMotion", ObjectMotion.SelfTest());
        Absorb("ObjectEditing", ObjectEditing.SelfTest());
        Absorb("MapJson objects", MapJson.ObjectsRoundTripSelfTest());
        Absorb("ObjectKindRegistry", ObjectKindRegistry.Validate(root));
    }

    /// <summary>Every kind's sprites load as textures and every hazard collider's scene is a
    /// stationary Hazard; every tile kind adapts (§12) and samples cleanly.</summary>
    private void CheckObjectKindAssets()
    {
        int kinds = 0, adapters = 0;
        foreach (ObjectKind kind in ObjectKindRegistry.FileKinds)
        {
            kinds++;
            foreach ((ObjectArt art, string where) in ArtOf(kind))
                Expect(ResourceLoader.Load<Texture2D>(art.Sprite) != null, $"{kind.Id}: {where} sprite '{art.Sprite}' does not load as a texture");
            foreach (ColliderDef c in kind.Colliders)
            {
                if (c?.Role != ColliderRoles.Hazard || string.IsNullOrWhiteSpace(c.Scene)) continue;
                PackedScene scene = ResourceLoader.Load<PackedScene>(c.Scene);
                Node instance = scene?.Instantiate();
                Expect(instance is Hazard, $"{kind.Id}: hazard scene '{c.Scene}' is not a stationary Hazard");
                instance?.Free();
            }
        }
        foreach (TileDef def in TileRegistry.All)
        {
            if (def.Category == TileCategory.Rule) continue;
            adapters++;
            bool found = ObjectKindRegistry.TryGet(def.Id, out ObjectKind adapter);
            Expect(found, $"{def.Id}: has no tile-kind adapter");
            if (!found || !adapter.IsAdapter) continue;   // a rigged kind replaces it (checked as a file kind)
            ObjectGeometry geometry = ObjectKindRegistry.GeometryOf(adapter);
            foreach (string error in geometry.Errors) _problems.Add($"{def.Id} (adapter): {error}");
            Expect(adapter.IsMarker || def.Category == TileCategory.Decoration || def.Category == TileCategory.Misc ||
                   MapHazardFactory.IsEventTrigger(def) || geometry.Colliders.Count > 0,
                $"{def.Id} (adapter): a {def.Category} tile must give its adapter a collider");
        }
        GD.Print($"  objects  {kinds} kind files · {adapters} tile kinds adapted");

        // §10a: the palette's catalogue — every kind of a catalogued realm sits in an area, every
        // entry and family description resolves, and every kind's size and facts can be told.
        Absorb("ObjectCatalogue", ObjectCatalogue.Validate());
        int sized = 0, sizable = 0;
        foreach (ObjectFamily family in ObjectCatalogue.Families)
            foreach (ObjectVariant v in family.Variants)
            {
                if (v.Kind.Art == null) continue;
                sizable++;
                if (v.Size is ObjectSize s && s.WidthM > 0f && s.HeightM > 0f) sized++;
            }
        Expect(sized == sizable, $"object catalogue: {sizable - sized} kind(s) with art have no size (their sprite cannot be read)");
        GD.Print($"  objects  catalogue: {ObjectCatalogue.Summary()} · {sized} sized from their art");
    }

    private static IEnumerable<(ObjectArt Art, string Where)> ArtOf(ObjectKind kind)
    {
        if (kind.Art != null) yield return (kind.Art, "art");
        var stack = new Stack<(List<PartDef>, string)>();
        stack.Push((kind.Parts, ""));
        while (stack.Count > 0)
        {
            (List<PartDef> parts, string prefix) = stack.Pop();
            if (parts == null) continue;
            foreach (PartDef p in parts)
            {
                if (p?.Art != null) yield return (p.Art, $"part '{prefix}{p.Name}'");
                if (p?.Parts != null) stack.Push((p.Parts, prefix + p.Name + "/"));
            }
        }
    }

    /// <summary>Shipped maps (`res://Maps/*.json`) and dev maps (`res://Maps/Dev/*.json`): objects
    /// resolve, the shape budget holds, and a map with no objects is still written as format 3.</summary>
    private void CheckObjectMaps()
    {
        SelfTestWaterBed();
        var paths = new List<string>(Directory.GetFiles(ProjectSettings.GlobalizePath("res://Maps"), "*.json", SearchOption.TopDirectoryOnly));
        string dev = ProjectSettings.GlobalizePath("res://Maps/Dev");
        if (Directory.Exists(dev)) paths.AddRange(Directory.GetFiles(dev, "*.json", SearchOption.TopDirectoryOnly));
        paths.Sort(StringComparer.Ordinal);

        int withObjects = 0, formatThree = 0;
        foreach (string path in paths)
        {
            string name = Path.GetRelativePath(ProjectSettings.GlobalizePath("res://Maps"), path);
            MapDocument doc = MapJson.Load(path, out List<string> warnings);
            if (doc == null) continue;   // reported by the built-in map pass (shipped) or below (dev)
            if (name.StartsWith("Dev", StringComparison.Ordinal))
                foreach (string warning in warnings) _problems.Add($"{name}: {warning}");

            int objects = MapDocumentQueries.ObjectCount(doc);
            if (objects == 0)
            {
                // §2: a map without format-4 fields is written byte for byte as a format-3 map.
                string text = SaveToText(doc);
                Expect(text != null && text.Contains("\"Version\": 3") && !text.Contains("\"Objects\"") &&
                       !text.Contains("\"Bounds\"") && !text.Contains("\"Events\""),
                    $"{name}: a map without objects must still be written as format 3");
                formatThree++;
                continue;
            }
            withObjects++;
            foreach (MapLayerData layer in doc.Layers)
                if (layer?.Objects != null)
                    foreach (PlacedObject o in layer.Objects)
                    {
                        Expect(ObjectKindRegistry.TryGet(o.Kind, out ObjectKind kind), $"{name}: object '{o.Id}' is of unknown kind '{o.Kind}'");
                        foreach (string problem in MapObjectValidation.MotionProblems(o, kind)) _problems.Add($"{name}: {problem}");   // §7
                    }

            var world = new Node2D();
            var hazards = new Node2D();
            AddChild(world);
            AddChild(hazards);
            CombatMapBuild build = CombatMapRuntime.Build(doc, world, hazards);
            // §14 counts what objects (and the bounds) build: terrain is still the format-3 grid,
            // one body per cell, and is reported beside it.
            int shapes = build.ObjectShapeCount, terrain = CountShapes(world) + CountShapes(hazards) - shapes;
            Expect(shapes <= MaxShapesPerMap, $"{name}: its objects build {shapes} collision shapes; the budget is {MaxShapesPerMap} (MapObjects.gdd §14)");
            Expect(build.Motion == null || build.Motion.MovingBodies <= MaxMovingBodies,
                $"{name}: {build.Motion?.MovingBodies} moving bodies; the budget is {MaxMovingBodies} (MapObjects.gdd §14)");
            _waterRegions += CheckWaterHasABed(name, doc);
            Expect(!MapBounds.IsSealed(doc) || world.GetNode("AuthoredMapPhysics").HasNode("BoundsWest") &&
                   world.GetNode("AuthoredMapPhysics").HasNode("BoundsEast"), $"{name}: sealed, but no bounds walls were built");
            GD.Print($"  objects  {name,-34} {objects,3} objects · {shapes,3} shapes (+{terrain} terrain) · {build.ObjectBodyCount,3} bodies · " +
                     $"spawns {build.CharacterSpawns.Count} · goals {build.LevelGoalSpawns.Count} · nests {build.EnemySpawns.Count} · " +
                     $"{(MapBounds.IsSealed(doc) ? "sealed" : "open")}");
            world.Free();
            hazards.Free();
        }
        GD.Print($"  objects  {withObjects} map(s) with objects · {formatThree} still format 3, and written so · " +
                 $"{_waterRegions} water region(s), each with a bed inside its map");
    }

    private int _waterRegions;

    /// <summary>A water region with nothing under it inside the map is a hole a body sinks out of
    /// (the v0.14.2 harbour and canal had no seabed): under every half metre of a water object's
    /// width, between its top and the map's bottom edge, there must be ground, a solid or a one-way.</summary>
    private int CheckWaterHasABed(string name, MapDocument doc)
    {
        List<string> holes = WaterHoles(doc, out int regions);
        foreach (string hole in holes) Expect(false, $"{name}: {hole}");
        if (holes.Count == 0) _checks++;
        return regions;
    }

    /// <summary>Each water object's stretch with no bed under it inside the map, as a sentence.</summary>
    private static List<string> WaterHoles(MapDocument doc, out int regions)
    {
        var holes = new List<string>();
        regions = 0;
        MapLayerData field = MapDocumentQueries.Battlefield(doc);
        if (field?.Objects == null) return holes;
        float bottom = field.GridH * MapGrid.PixelsPerCell;
        Dictionary<string, PlacedObject> index = ObjectPlacement.Index(field);
        foreach (PlacedObject o in field.Objects)
        {
            if (!ObjectKindRegistry.TryGet(o.Kind, out ObjectKind kind)) continue;
            foreach ((SampledCollider c, _) in ObjectPlacement.WorldColliders(o, kind, index))
            {
                if (c.Role != ColliderRoles.Soft || !c.HasTag("water")) continue;
                regions++;
                // From the water's top down: ground inside the water (a beach running under the sea)
                // is a bed as much as ground below it.
                var (minX, minY, maxX, _) = MapGeometry.Bounds(c.Outline());
                float holeFrom = float.NaN, holeTo = float.NaN;
                for (float x = minX + 8f; x <= maxX - 8f; x += MapGrid.PixelsPerCell * 0.5f)
                {
                    float? bed = ObjectEditing.SurfaceBelow(field, new MapPoint(x, minY), new[] { o });
                    if (bed is float y && y <= bottom) continue;
                    if (float.IsNaN(holeFrom)) holeFrom = x;
                    holeTo = x;
                }
                if (!float.IsNaN(holeFrom))
                    holes.Add($"water '{o.Id}' has no bed under x {holeFrom / MapGrid.PixelsPerCell:0.#}–{holeTo / MapGrid.PixelsPerCell:0.#} m " +
                              "inside the map — a body would sink out of it (lay ground or a solid under the water)");
            }
        }
        return holes;
    }

    /// <summary>The bed check itself, on a pool with and without a floor under it.</summary>
    private void SelfTestWaterBed()
    {
        MapDocument doc = MapDocument.CreateNew("water bed");
        MapLayerData field = MapDocumentQueries.Battlefield(doc);
        field.GridW = 20;
        field.GridH = 10;
        var pool = new PlacedObject
        {
            Id = "sea", Kind = "core.grey_water", X = 640f, Y = 640f,
            Geometry = new ColliderDef { Shape = ColliderShapes.Rect, Center = new[] { 0f, -128f }, Size = new[] { 384f, 256f } },
        };
        field.Objects = new List<PlacedObject> { pool };
        List<string> open = WaterHoles(doc, out _);
        for (int x = 0; x < 20; x++) field.Tiles.Add(new PlacedTile { DefId = "ground.stone", X = x, Y = 9 });
        pool.Y = 576f;   // the pool now sits on the floor row
        List<string> floored = WaterHoles(doc, out _);
        Expect(open.Count == 1 && floored.Count == 0,
            $"water bed: a pool reaching the map's bottom must fail ({open.Count}) and one on a floor pass ({floored.Count})");
    }

        private static string SaveToText(MapDocument doc)
    {
        string path = Path.Combine(Path.GetTempPath(), "fableland_fmt3_" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            MapJson.Save(doc, path);
            return File.ReadAllText(path);
        }
        catch (Exception) { return null; }
        finally { try { File.Delete(path); } catch { /* best effort */ } }
    }

    private static int CountShapes(Node node)
    {
        int n = node is CollisionShape2D or CollisionPolygon2D ? 1 : 0;
        foreach (Node child in node.GetChildren()) n += CountShapes(child);
        return n;
    }

    // ---------------------------------------------------------------- parity (§13)

    /// <summary>A small map with every way an object can be placed — flipped, turned, attached to
    /// a socket, a greybox geometry, a tile adapter — on top of the demo map's rigged kinds.</summary>
    private static MapDocument ObjectParityMap()
    {
        MapDocument doc = MapJson.Load(ProjectSettings.GlobalizePath(ObjectsDemoMap), out _) ?? MapDocument.CreateNew("Parity");
        MapLayerData field = MapDocumentQueries.Battlefield(doc);
        field.Objects ??= new List<PlacedObject>();
        field.Objects.Add(new PlacedObject { Id = "p_turned", Kind = "vk.castle_gatehouse", X = 1500f, Y = 900f, Rot = 33f, FlipX = true });
        field.Objects.Add(new PlacedObject { Id = "p_child", Kind = "core.grey_solid", X = 40f, Y = -20f, Rot = 10f, Parent = "p_turned", Socket = "goal",
            Geometry = new ColliderDef { Shape = ColliderShapes.Polygon, Points = new[] { new[] { -40f, 0f }, new[] { 40f, 0f }, new[] { 0f, -70f } } } });
        field.Objects.Add(new PlacedObject { Id = "p_goal", Kind = "core.goal", X = 0f, Y = 0f, Parent = "p_turned", Socket = "goal" });
        field.Objects.Add(new PlacedObject { Id = "p_bench", Kind = "platform.bench", X = 2300f, Y = 1200f, Rot = -20f, FlipX = true });
        field.Objects.Add(new PlacedObject { Id = "p_arc", Kind = "core.grey_oneway", X = 2700f, Y = 1000f, FlipX = true,
            Geometry = new ColliderDef { Shape = ColliderShapes.Arc, Center = new[] { 0f, -200f }, Radius = 220f, StartDeg = 40f, EndDeg = 110f } });
        field.Objects.Add(new PlacedObject { Id = "p_curve", Kind = "core.grey_solid", X = 3000f, Y = 1600f, Rot = 15f,
            Geometry = new ColliderDef { Shape = ColliderShapes.Function, Expr = "-48 - 24*sin(x/48)", X0 = -160f, X1 = 160f, FillTo = 0f } });
        return doc;
    }

    /// <summary>Every physics shape under <paramref name="physics"/>, by owner name, as world points.</summary>
    private static Dictionary<string, List<Vector2>> BuiltPoints(Node physics, Node hazards)
    {
        var points = new Dictionary<string, List<Vector2>>();
        void Collect(Node owner)
        {
            if (owner is not CollisionObject2D body || !body.HasMeta(MapObjectPhysics.ObjectMeta)) return;
            string id = body.GetMeta(MapObjectPhysics.ObjectMeta).AsString();
            if (!points.TryGetValue(id, out List<Vector2> list)) points[id] = list = new List<Vector2>();
            foreach (Node child in body.GetChildren())
            {
                if (child is not CollisionShape2D { Shape: not null } cs) continue;
                Transform2D t = body.GlobalTransform * cs.Transform;
                switch (cs.Shape)
                {
                    case ConvexPolygonShape2D convex: foreach (Vector2 p in convex.Points) list.Add(t * p); break;
                    case SegmentShape2D seg: list.Add(t * seg.A); list.Add(t * seg.B); break;
                    case RectangleShape2D rect:
                        Vector2 h = rect.Size * 0.5f;
                        list.Add(t * new Vector2(-h.X, -h.Y)); list.Add(t * new Vector2(h.X, -h.Y));
                        list.Add(t * new Vector2(h.X, h.Y)); list.Add(t * new Vector2(-h.X, h.Y));
                        break;
                    default: list.Add(t * Vector2.Zero); break;    // circles and capsules: their centre
                }
            }
        }
        foreach (Node node in physics.GetChildren()) Collect(node);
        if (hazards != null) foreach (Node node in hazards.GetChildren()) Collect(node);
        return points;
    }

    /// <summary>What <see cref="ObjectPlacement"/> says each object's colliders are, as the same
    /// kind of points the builders produce (a circle or capsule by its centre).</summary>
    private static Dictionary<string, List<Vector2>> PlacementPoints(MapDocument doc)
    {
        var points = new Dictionary<string, List<Vector2>>();
        MapLayerData field = MapDocumentQueries.Battlefield(doc);
        Dictionary<string, PlacedObject> index = ObjectPlacement.Index(field);
        foreach (PlacedObject o in field.Objects)
        {
            if (!ObjectKindRegistry.TryGet(o.Kind, out ObjectKind kind) || kind.IsMarker) continue;
            foreach ((SampledCollider c, string part) in ObjectPlacement.WorldColliders(o, kind, index))
            {
                if (c.Role is ColliderRoles.Art or ColliderRoles.Trigger or ColliderRoles.Screen) continue;
                string id = part == null ? o.Id : o.Id + "/" + part;
                if (!points.TryGetValue(id, out List<Vector2> list)) points[id] = list = new List<Vector2>();
                if (c.Form is SampledForm.Circle or SampledForm.Capsule) list.Add(new Vector2(c.Center.X, c.Center.Y));
                else foreach (MapPoint p in c.Outline()) list.Add(new Vector2(p.X, p.Y));
            }
        }
        return points;
    }

    /// <summary>Two point bags hold the same points (each within 0.05 px of one in the other).</summary>
    private static bool SamePoints(List<Vector2> a, List<Vector2> b)
    {
        if (a == null || b == null) return a == b;
        foreach (Vector2 p in a) if (!b.Exists(q => q.DistanceTo(p) < 0.05f)) return false;
        foreach (Vector2 p in b) if (!a.Exists(q => q.DistanceTo(p) < 0.05f)) return false;
        return true;
    }

    private void CheckObjectParity()
    {
        MapDocument doc = ObjectParityMap();
        MapLayerData field = MapDocumentQueries.Battlefield(doc);
        Dictionary<string, PlacedObject> index = ObjectPlacement.Index(field);
        Dictionary<string, List<Vector2>> expected = PlacementPoints(doc);

        // The arena.
        var world = new Node2D();
        var hazards = new Node2D();
        AddChild(world);
        AddChild(hazards);
        CombatMapBuild build = CombatMapRuntime.Build(doc, world, hazards);
        Dictionary<string, List<Vector2>> arena = BuiltPoints(world.GetNode("AuthoredMapPhysics"), hazards);
        Dictionary<string, Node2D> arenaArt = ArtHosts(world.GetNode("AuthoredMapVisuals"));

        // The Playtest.
        var playtest = new MapPlaytestController();
        playtest.Initialize(doc);
        AddChild(playtest);
        Dictionary<string, List<Vector2>> play = BuiltPoints(playtest.GetNode("Physics"), playtest.GetNode("Hazards"));
        Dictionary<string, Node2D> playArt = ArtHosts(playtest.GetNode("WorldVisual"));

        int compared = 0;
        foreach ((string id, List<Vector2> want) in expected)
        {
            compared++;
            arena.TryGetValue(id, out List<Vector2> a);
            play.TryGetValue(id, out List<Vector2> p);
            Expect(SamePoints(want, a), $"object parity: '{id}' — the arena's colliders are not where ObjectPlacement puts them");
            Expect(SamePoints(want, p), $"object parity: '{id}' — the Playtest's colliders are not where ObjectPlacement puts them");
        }
        Expect(compared >= 12, $"object parity: only {compared} objects with colliders were compared");

        foreach (PlacedObject o in field.Objects)
        {
            if (!ObjectKindRegistry.TryGet(o.Kind, out ObjectKind kind) || kind.IsMarker) continue;
            ObjectFrame frame = ObjectPlacement.FrameOf(o, index);
            foreach ((string where, Dictionary<string, Node2D> hosts) in new[] { ("arena", arenaArt), ("Playtest", playArt) })
            {
                bool built = hosts.TryGetValue(o.Id, out Node2D host);
                Expect(built, $"object parity: '{o.Id}' has no art in the {where}");
                if (!built) continue;
                Transform2D t = host.GlobalTransform;
                Vector2 probe = t * new Vector2(37f, -11f);
                MapPoint want = frame.Apply(new MapPoint(37f, -11f));
                Expect(probe.DistanceTo(new Vector2(want.X, want.Y)) < 0.05f,
                    $"object parity: '{o.Id}' — its art in the {where} is not on its frame (flip, turn, socket)");
            }
        }

        // Marker points: the arena hands a run exactly ObjectPlacement's points (the goal on the
        // turned, flipped gatehouse's socket included).
        if (ObjectKindRegistry.TryGet("core.goal", out ObjectKind goalKind))
        {
            MapPoint socketGoal = ObjectPlacement.MarkerPoint(index["p_goal"], goalKind, index);
            Expect(build.LevelGoalSpawns.Exists(g => g.DistanceTo(new Vector2(socketGoal.X, socketGoal.Y)) < 0.05f),
                "object parity: a goal attached to a turned, flipped object's socket is not where ObjectPlacement puts it");
        }
        Expect(build.CharacterSpawns.Count == 1 && MapDocumentQueries.TryGetCharacterSpawnPoint(doc, out float sx, out float sy) &&
               build.CharacterSpawns[0].DistanceTo(new Vector2(sx, sy)) < 0.05f,
            "object parity: the arena's character spawn and the Playtest's (MapDocumentQueries) differ");
        List<Vector2> destroy = build.LevelGoalsFor(CombatMapGoals.Destroy), protect = build.LevelGoalsFor(CombatMapGoals.Protect);
        // The demo's goals name their missions; the parity map's socket goal names none, so serves all.
        Expect(destroy.Count == 4 && protect.Count == 2, $"object parity: goals by mission — destroy {destroy.Count} (want 4), protect {protect.Count} (want 2)");

        GD.Print($"  objects  parity: {compared} objects' colliders and art agree in the arena, the Playtest and ObjectPlacement");
        world.Free();
        hazards.Free();
        playtest.Free();
    }

    private static Dictionary<string, Node2D> ArtHosts(Node root)
    {
        var hosts = new Dictionary<string, Node2D>();
        void Walk(Node node)
        {
            if (node is Node2D n2 && node.IsInGroup(MapObjectArt.ObjectArtGroup))
                hosts[node.GetMeta(MapObjectPhysics.ObjectMeta).AsString()] = n2;
            foreach (Node child in node.GetChildren()) Walk(child);
        }
        Walk(root);
        return hosts;
    }

    // ---------------------------------------------------------------- physics probes (§13)

    /// <summary>A probe drop. For a slide, <see cref="Outward"/> is the side the flank faces
    /// (−1 west, +1 east): the body is dropped so its bottom corner on the flank's side of it —
    /// the corner that touches first — lands on the steep point. (Pomegraknight's body is a flat
    /// 1.5 m box: centred on a dome's flank its inner corner rests on the dome's shoulder, where
    /// it is flatter than 45°, and it stands — real physics, not a slide test.)</summary>
    private readonly record struct LandingSpot(string What, Vector2 Surface, bool ShouldSlide, int Outward = 0);

    /// <summary>Where to drop a body on each standable collider of the demo map, and the points
    /// on its domes and cones where a body must slide.</summary>
    private static List<LandingSpot> LandingSpots(MapDocument doc)
    {
        var spots = new List<LandingSpot>();
        MapLayerData field = MapDocumentQueries.Battlefield(doc);
        Dictionary<string, PlacedObject> index = ObjectPlacement.Index(field);
        foreach (PlacedObject o in field.Objects)
        {
            if (!ObjectKindRegistry.TryGet(o.Kind, out ObjectKind kind)) continue;
            foreach ((SampledCollider c, _) in ObjectPlacement.WorldColliders(o, kind, index))
            {
                if (!ColliderRoles.IsStandable(c.Role)) continue;
                string what = $"{o.Id} ({o.Kind}) {c.Source?.Name ?? string.Join("/", c.Tags)}";
                bool standable = false;
                foreach (string tag in ColliderTags.Standable) standable |= c.HasTag(tag);
                if (standable && SurfaceMiddle(c) is Vector2 top) spots.Add(new LandingSpot(what, top, false));
                if (c.HasTag("dome") || c.HasTag("roof"))
                    if (SteepSide(c) is Vector2 side)
                    {
                        MapPoint[] chain = c.Form == SampledForm.Polygon ? TopChain(c.Points) : c.Points;
                        MapPoint apex = chain[0];
                        foreach (MapPoint p in chain) if (p.Y < apex.Y) apex = p;
                        spots.Add(new LandingSpot(what + " side", side, true, side.X < apex.X ? -1 : 1));
                    }
            }
        }
        return spots;
    }

    /// <summary>The middle of a collider's widest walkable stretch (a segment flatter than 45°, on
    /// the top of a polygon).</summary>
    private static Vector2? SurfaceMiddle(SampledCollider c)
    {
        MapPoint[] line = c.Form == SampledForm.Polygon ? TopChain(c.Points) : c.Form == SampledForm.Polyline ? c.Points : null;
        if (line == null) return c.Form == SampledForm.Rect ? new Vector2(c.Center.X, c.Center.Y - c.Height * 0.5f) : null;
        Vector2? best = null;
        float widest = 0f;
        for (int i = 1; i < line.Length; i++)
        {
            MapPoint a = line[i - 1], b = line[i];
            float run = MathF.Abs(b.X - a.X);
            if (MapGeometry.SlopeDegrees(a, b) >= 40f || run <= widest) continue;
            widest = run;
            best = new Vector2((a.X + b.X) * 0.5f, (a.Y + b.Y) * 0.5f);
        }
        return widest >= 24f ? best : null;
    }

    /// <summary>A point on the top of a collider whose slope, measured over 48 px of its outline,
    /// is between 60° and 85° — a cone's or a dome's flank, where a body must not stay. Of those
    /// points the one a third of the way down is taken: clear of the apex (a cone's tip is a
    /// perch) and high enough that sliding off it is a clear drop.</summary>
    private static Vector2? SteepSide(SampledCollider c)
    {
        // Measured on the outline sampled every 8 px: a one-way cone drawn with five corners
        // (v0.16.11, "only walls block") has no point between its tip and its eaves, and the
        // window would span the tip.
        MapPoint[] line = Dense(c.Form == SampledForm.Polygon ? TopChain(c.Points) : c.Points, 8f);
        var steep = new List<MapPoint>();
        for (int i = 0; i < line.Length; i++)
        {
            int lo = i, hi = i;
            while (lo > 0 && line[i].DistanceTo(line[lo]) < 24f) lo--;
            while (hi < line.Length - 1 && line[i].DistanceTo(line[hi]) < 24f) hi++;
            if (line[lo].DistanceTo(line[hi]) < 40f) continue;
            float slope = MapGeometry.SlopeDegrees(line[lo], line[hi]);
            if (slope > 60f && slope < 85f) steep.Add(line[i]);
        }
        if (steep.Count == 0) return null;
        steep.Sort((a, b) => a.Y.CompareTo(b.Y));
        MapPoint upper = steep[steep.Count / 3];   // a third of the way down the steep stretch
        return new Vector2(upper.X, upper.Y);
    }

    /// <summary>A polyline with points added so no step is longer than <paramref name="step"/> px.</summary>
    private static MapPoint[] Dense(MapPoint[] line, float step)
    {
        if (line == null || line.Length < 2) return line;
        var dense = new List<MapPoint> { line[0] };
        for (int i = 1; i < line.Length; i++)
        {
            MapPoint a = line[i - 1], b = line[i];
            int n = Math.Max(1, (int)MathF.Ceiling(a.DistanceTo(b) / step));
            for (int k = 1; k <= n; k++)
                dense.Add(new MapPoint(a.X + (b.X - a.X) * k / n, a.Y + (b.Y - a.Y) * k / n));
        }
        return dense.ToArray();
    }

    /// <summary>The part of a polygon's outline that faces up: its points sorted by x, each the
    /// topmost vertex in its column — enough for the probes' tops.</summary>
    private static MapPoint[] TopChain(MapPoint[] polygon)
    {
        var top = new List<MapPoint>();
        var (minX, _, maxX, _) = MapGeometry.Bounds(polygon);
        foreach (MapPoint p in polygon)
        {
            bool covered = false;
            for (int i = 0; i < polygon.Length && !covered; i++)
            {
                MapPoint a = polygon[i], b = polygon[(i + 1) % polygon.Length];
                if (MathF.Min(a.X, b.X) > p.X || MathF.Max(a.X, b.X) < p.X || MathF.Abs(b.X - a.X) < 1e-3f) continue;
                float y = a.Y + (b.Y - a.Y) * (p.X - a.X) / (b.X - a.X);
                covered = y < p.Y - 0.5f;
            }
            if (!covered) top.Add(p);
        }
        top.Sort((a, b) => a.X.CompareTo(b.X));
        return top.Count >= 2 ? top.ToArray() : new[] { new MapPoint(minX, polygon[0].Y), new MapPoint(maxX, polygon[0].Y) };
    }

    private static float BodyHalfWidth(Node body)
    {
        foreach (Node child in body.GetChildren())
            if (child is CollisionShape2D { Shape: not null } shape) return shape.Shape.GetRect().Size.X * 0.5f;
        return Units.Px(0.5f);
    }

    private async Task ProbeObjectLanding()
    {
        MapDocument doc = MapJson.Load(ProjectSettings.GlobalizePath(ObjectsDemoMap), out _);
        Expect(doc != null, $"{ObjectsDemoMap}: does not load");
        if (doc == null) return;
        List<LandingSpot> spots = LandingSpots(doc);
        Expect(spots.Count >= 6, $"landing probe: only {spots.Count} standable spots found on the demo map");

        InputDefaults.Ensure();
        int ticksBefore = Engine.PhysicsTicksPerSecond;
        double scaleBefore = Engine.TimeScale;
        Engine.PhysicsTicksPerSecond = 60 * ProbeSpeedUp;
        Engine.TimeScale = ProbeSpeedUp;
        var playtest = new MapPlaytestController();
        try
        {
            await Ticks(1);
            playtest.Initialize(doc);
            AddChild(playtest);
            Node entities = playtest.GetNodeOrNull("Entities");
            var body = entities != null && entities.GetChildCount() > 0 ? entities.GetChild(0) as CharacterController : null;
            Expect(body != null, "landing probe: the Playtest did not spawn a character");
            if (body == null) return;
            await Ticks(2);
            (_, float feet) = BodyExtent(body);
            float halfWidth = BodyHalfWidth(body);

            int landed = 0, slid = 0;
            foreach (LandingSpot spot in spots)
            {
                float x = spot.Surface.X + spot.Outward * (halfWidth - 2f);
                body.GlobalPosition = new Vector2(x, spot.Surface.Y - feet - Units.Px(1.5f));
                body.Velocity = Vector2.Zero;
                await Ticks(spot.ShouldSlide ? 150 : 90);
                float feetY = body.GlobalPosition.Y + feet;
                if (spot.ShouldSlide)
                {
                    bool off = feetY > spot.Surface.Y + Units.Px(0.5f) || MathF.Abs(body.GlobalPosition.X - x) > Units.Px(0.75f);
                    Expect(off, $"landing probe: {spot.What} — a body stayed on a slope steeper than 45° " +
                                $"(dropped at ({Metres(spot.Surface.X)}, {Metres(spot.Surface.Y)}) m, now at " +
                                $"({Metres(body.GlobalPosition.X)}, {Metres(feetY)}) m, on floor {body.IsOnFloor()})");
                    if (off) slid++;
                    continue;
                }
                bool stands = body.IsOnFloor() && MathF.Abs(feetY - spot.Surface.Y) < Units.Px(0.3f) &&
                              MathF.Abs(body.GlobalPosition.X - spot.Surface.X) < Units.Px(0.5f);
                Expect(stands, $"landing probe: {spot.What} — a 2 m body dropped on it did not land and stand " +
                               $"(on floor {body.IsOnFloor()}, feet {Metres(feetY - spot.Surface.Y)} m off the surface)");
                if (stands) landed++;
            }
            GD.Print($"  objects  landing probe: {landed} standable colliders land and hold a body · {slid} steep sides slide it off");
        }
        finally
        {
            if (IsInstanceValid(playtest)) playtest.QueueFree();
            await Ticks(1);
            Engine.PhysicsTicksPerSecond = ticksBefore;
            Engine.TimeScale = scaleBefore;
        }
    }

    // ---------------------------------------------------------------- motion (§7, §13)

    /// <summary>Every moving node of a build, by owner, as (position, rotation) — the pose to compare.</summary>
    private static Dictionary<string, (Vector2 At, float Rot)> MovingPoses(Node root)
    {
        var poses = new Dictionary<string, (Vector2, float)>();
        void Walk(Node n)
        {
            // Volumes, hazards, anchors and moving bodies (a plain StaticBody2D never moves).
            bool candidate = n is AnimatableBody2D || (n is not StaticBody2D && n.HasMeta(MapObjectPhysics.ObjectMeta));
            if (candidate && n is Node2D node && n.HasMeta(MapObjectPhysics.ObjectMeta))
            {
                string key = n.GetMeta(MapObjectPhysics.ObjectMeta).AsString() + ":" + n.GetType().Name + ":" + n.Name;
                poses[key] = (node.GlobalPosition, node.GlobalRotationDegrees);
            }
            foreach (Node c in n.GetChildren()) Walk(c);
        }
        Walk(root);
        return poses;
    }

    /// <summary>A part's pose at t is the same in the arena and the Playtest, and where
    /// ObjectPlacement says; goals on the sails ride them.</summary>
    private void CheckMotionParity()
    {
        MapDocument doc = MapJson.Load(ProjectSettings.GlobalizePath(WindmillDemoMap), out _);
        Expect(doc != null, $"{WindmillDemoMap}: does not load");
        if (doc == null) return;
        const double t = 3.2;

        var world = new Node2D();
        var hazards = new Node2D();
        AddChild(world);
        AddChild(hazards);
        CombatMapBuild build = CombatMapRuntime.Build(doc, world, hazards);
        build.Motion.SetTime(t);
        var playtest = new MapPlaytestController();
        playtest.Initialize(doc);
        AddChild(playtest);
        playtest.Motion.SetTime(t);

        Dictionary<string, (Vector2 At, float Rot)> a = MovingPoses(world), p = MovingPoses(playtest);
        Expect(a.Count >= 6 && a.Count == p.Count, $"motion parity: the arena moves {a.Count} pieces, the Playtest {p.Count}");
        foreach ((string key, (Vector2 at, float rot)) in a)
            Expect(p.TryGetValue(key, out var q) && q.At.DistanceTo(at) < 0.05f && Mathf.Abs(Mathf.AngleDifference(Mathf.DegToRad(q.Rot), Mathf.DegToRad(rot))) < 1e-4f,
                $"motion parity: '{key}' is posed differently at {t} s in the arena and the Playtest");

        // ObjectPlacement agrees: the sails' volumes sit on the sails' frame at t; each goal anchor
        // is on its sail tip at t (it rides).
        MapLayerData field = MapDocumentQueries.Battlefield(doc);
        Dictionary<string, PlacedObject> index = ObjectPlacement.Index(field);
        PlacedObject mill = field.Objects.Find(o => o.Kind == "vk.windmill");
        ObjectKindRegistry.TryGet("core.goal", out ObjectKind goalKind);
        int riding = 0;
        foreach (PlacedObject g in field.Objects)
        {
            if (g.Kind != "core.goal" || g.Parent != mill?.Id) continue;
            MapPoint want = ObjectPlacement.MarkerPoint(g, goalKind, index, t);
            Node2D anchor = null;
            for (int i = 0; i < build.LevelGoalAnchors.Count; i++)
                if (build.LevelGoalAnchors[i]?.GetMeta(MapObjectPhysics.ObjectMeta).AsString() == g.Id) anchor = build.LevelGoalAnchors[i];
            Expect(anchor != null && anchor.GlobalPosition.DistanceTo(new Vector2(want.X, want.Y)) < 0.05f,
                $"motion: the goal '{g.Id}' on a sail tip is not where ObjectPlacement puts it at {t} s");
            MapPoint start = ObjectPlacement.MarkerPoint(g, goalKind, index, 0);
            if (anchor != null && anchor.GlobalPosition.DistanceTo(new Vector2(start.X, start.Y)) > Units.Px(2f)) riding++;
        }
        Expect(riding == 4, $"motion: {riding} of the 4 goals on the sails moved with them by {t} s");
        Expect(build.Motion.MovingBodies <= MaxMovingBodies, "motion: the windmill demo is over the moving-bodies budget");
        GD.Print($"  objects  motion parity at {t} s: {a.Count} moving pieces agree in the arena and the Playtest · {riding} goals ride the sails");
        world.Free();
        hazards.Free();
        playtest.Free();
    }

    private const string VkMotionDemoMap = "res://Maps/Dev/vk_motion_demo.json";

    /// <summary>Every art node that moves, by owner: object hosts by id, their parts as `id/part`.</summary>
    private static Dictionary<string, Node2D> MovingArt(Node root)
    {
        var art = new Dictionary<string, Node2D>();
        foreach ((string id, Node2D host) in ArtHosts(root))
        {
            art[id] = host;
            void Parts(Node node, string prefix)
            {
                foreach (Node c in node.GetChildren())
                    if (c is Node2D part && c.HasMeta("map_part"))
                    {
                        string path = prefix + c.GetMeta("map_part").AsString();
                        art[id + "/" + path] = part;
                        Parts(c, path + "/");
                    }
            }
            Parts(host, "");
        }
        return art;
    }

    /// <summary>The VK kinds that move (2026-12-01; MapObjects.gdd §7): on `vk_motion_demo`, every
    /// moving body, volume and piece of art is posed alike in the arena and the Playtest and where
    /// ObjectPlacement says (a flicker's stretch included); each of the seven kinds moves; the crane's
    /// trolley stays over its net on the jib; the bell rests until it is rung, then swings and settles.</summary>
    private void CheckVkMotion()
    {
        MapDocument doc = MapJson.Load(ProjectSettings.GlobalizePath(VkMotionDemoMap), out _);
        Expect(doc != null, $"{VkMotionDemoMap}: does not load");
        if (doc == null) return;
        MapLayerData field = MapDocumentQueries.Battlefield(doc);
        Dictionary<string, PlacedObject> index = ObjectPlacement.Index(field);
        string IdOf(string kind) => field.Objects.Find(o => o.Kind == kind)?.Id;

        var world = new Node2D();
        var hazards = new Node2D();
        AddChild(world);
        AddChild(hazards);
        CombatMapBuild build = CombatMapRuntime.Build(doc, world, hazards);
        var playtest = new MapPlaytestController();
        playtest.Initialize(doc);
        AddChild(playtest);
        Dictionary<string, Node2D> arenaArt = MovingArt(world.GetNode("AuthoredMapVisuals")), playArt = MovingArt(playtest.GetNode("WorldVisual"));

        // Where ObjectPlacement puts a piece of art at t (its frame, with a flicker's stretch on a probe point).
        Vector2? Want(string key, double t)
        {
            string[] split = key.Split('/', 2);
            if (!index.TryGetValue(split[0], out PlacedObject o) || !ObjectKindRegistry.TryGet(o.Kind, out ObjectKind kind)) return null;
            ObjectFrame frame = ObjectPlacement.FrameOf(o, index, t);
            var probe = new MapPoint(40f, -400f);   // far from the pivot, so a 3 % stretch shows
            if (split.Length > 1)
            {
                var copy = new CopyMotion(kind, o);   // each copy on its own clock, with its own part motions
                MotionDef m = null;
                List<PartDef> level = kind.Parts;
                string path = "";
                foreach (string name in split[1].Split('/'))
                {
                    PartDef def = level?.Find(p => p?.Name == name);
                    if (def == null) return null;
                    path = path.Length == 0 ? name : path + "/" + name;
                    m = copy.Part(def, path);
                    // Never struck here, a struck part is at rest (-1 s since its strike), whatever its PhaseSec.
                    frame = ObjectPlacement.PartFrameAt(frame, def, m, ObjectMotion.IsStruck(m) ? -1.0 : copy.At(m, t));
                    level = def.Parts;
                }
                probe = new MapPoint(probe.X, probe.Y * copy.Stretch(m, t));
            }
            MapPoint w = frame.Apply(probe);
            return new Vector2(w.X, w.Y);
        }
        static Vector2 Probe(Node2D n) => n.GlobalTransform * new Vector2(40f, -400f);

        double[] times = { 1.1, 3.2, 6.4, 9.7 };
        var moved = new HashSet<string>(StringComparer.Ordinal);
        var first = new Dictionary<string, Vector2>(StringComparer.Ordinal);
        int compared = 0;
        bool trolleyOver = true, trolleyLevel = true;
        float? railY = null;
        string crane = IdOf("vk.crane");
        foreach (double t in times)
        {
            build.Motion.SetTime(t);
            playtest.Motion.SetTime(t);
            // Volumes, hazards and anchors take their pose at once; a body synced to physics only at the
            // next physics step, so where the decks and the net carry riders is the ride probe's to prove.
            Dictionary<string, (Vector2 At, float Rot)> a = MovingPoses(world), p = MovingPoses(playtest);
            foreach ((string key, var pose) in MovingPoses(hazards)) a[key] = pose;   // the arena keeps hazards apart (the campfire's fire)
            if (!(a.Count >= 4 && a.Count == p.Count))
            {
                var odd = new List<string>();
                foreach (string k in a.Keys) if (!p.ContainsKey(k)) odd.Add("arena only: " + k);
                foreach (string k in p.Keys) if (!a.ContainsKey(k)) odd.Add("Playtest only: " + k);
                Expect(false, $"vk motion: the arena moves {a.Count} bodies and volumes, the Playtest {p.Count} ({string.Join("; ", odd)})");
            }
            foreach ((string key, (Vector2 at, float rot)) in a)
                Expect(p.TryGetValue(key, out var q) && q.At.DistanceTo(at) < 0.05f && Mathf.Abs(Mathf.AngleDifference(Mathf.DegToRad(q.Rot), Mathf.DegToRad(rot))) < 1e-4f,
                    $"vk motion: '{key}' is posed differently at {t} s in the arena and the Playtest");

            foreach ((string key, Node2D node) in arenaArt)
            {
                Vector2? want = Want(key, t);
                if (want == null) continue;
                compared++;
                Vector2 at = Probe(node);
                Expect(at.DistanceTo(want.Value) < 0.05f, $"vk motion: the arena's art '{key}' is not where ObjectPlacement puts it at {t} s");
                Expect(playArt.TryGetValue(key, out Node2D twin) && Probe(twin).DistanceTo(at) < 0.05f,
                    $"vk motion: the Playtest's art '{key}' is not where the arena's is at {t} s");
                if (first.TryGetValue(key, out Vector2 before)) { if (before.DistanceTo(at) > 1f) moved.Add(key.Split('/')[0]); }
                else first[key] = at;
            }
            if (crane != null && arenaArt.TryGetValue(crane + "/trolley", out Node2D trolley) && arenaArt.TryGetValue(crane + "/net", out Node2D net))
            {
                trolleyOver &= Mathf.Abs(trolley.GlobalPosition.X - net.GlobalPosition.X) < 0.05f;
                railY ??= trolley.GlobalPosition.Y;
                trolleyLevel &= Mathf.Abs(trolley.GlobalPosition.Y - railY.Value) < 0.05f;
            }
        }
        Expect(compared >= 40, $"vk motion: only {compared} art poses were compared");
        foreach (string kind in new[] { "vk.boat_fishing", "vk.boat_rowing", "vk.boat_sail", "vk.crane", "vk.campfire", "vk.fountain" })
            Expect(IdOf(kind) is string id && moved.Contains(id), $"vk motion: '{kind}' does not move");
        Expect(crane != null && railY != null && trolleyOver && trolleyLevel, "vk motion: the crane's trolley must stay over its net, on the jib");

        // Each copy on its own clock (§7: PlacedObject.PhaseSec, PartMotions), measured against the
        // map's numbers BY HAND — not through CopyMotion, which the parity above shares with the runtime.
        int outOfStep = 0;
        foreach (string kindId in new[] { "vk.campfire", "vk.boat_rowing" })
        {
            List<PlacedObject> copies = field.Objects.FindAll(o => o.Kind == kindId);
            Expect(copies.Count >= 2 && copies.Exists(c => c.PhaseSec != 0f), $"vk motion: the demo has two copies of '{kindId}', one out of step");
            if (copies.Count < 2 || !ObjectKindRegistry.TryGet(kindId, out ObjectKind k)) continue;
            bool whole = k.Motion != null;   // a boat bobs as a whole; a campfire's flame flickers
            MotionDef m = whole ? k.Motion : k.Parts?.Find(q => q.Name == "flame")?.Motion;
            if (m == null || !arenaArt.ContainsKey(copies[0].Id) || !arenaArt.ContainsKey(copies[1].Id)) { Expect(false, $"vk motion: '{kindId}' lost its motion"); continue; }
            // What a copy shows: a boat's lift off its pivot; a flame's sway and stretch about its own pivot.
            (Vector2 Lift, float Turn, float Scale) Shown(PlacedObject c)
            {
                if (whole) return (arenaArt[c.Id].GlobalPosition - new Vector2(c.X, c.Y), 0f, 1f);
                Node2D flame = arenaArt[c.Id + "/flame"];
                return (Vector2.Zero, flame.RotationDegrees, flame.Scale.Y);
            }
            (Vector2 Lift, float Turn, float Scale) Expected(PlacedObject c, double t)
            {
                double at = t + c.PhaseSec;
                ObjectFrame pose = ObjectMotion.Pose(m, at);
                return whole ? (new Vector2(pose.Origin.X, pose.Origin.Y), 0f, 1f) : (Vector2.Zero, pose.RotDeg, ObjectMotion.Stretch(m, at));
            }
            bool asMapSays = true, apart = false;
            foreach (double t in times)
            {
                build.Motion.SetTime(t);
                var one = Shown(copies[0]);
                var two = Shown(copies[1]);
                foreach ((PlacedObject c, var shown) in new[] { (copies[0], one), (copies[1], two) })
                {
                    var want = Expected(c, t);
                    asMapSays &= shown.Lift.DistanceTo(want.Lift) < 0.05f && Mathf.Abs(shown.Scale - want.Scale) < 1e-4f &&
                                 Mathf.Abs(Mathf.AngleDifference(Mathf.DegToRad(shown.Turn), Mathf.DegToRad(want.Turn))) < 1e-4f;
                }
                apart |= one.Lift.DistanceTo(two.Lift) > Units.Px(0.25f) || Mathf.Abs(one.Turn - two.Turn) > 2f;
            }
            Expect(asMapSays, $"vk motion: a copy of '{kindId}' is not where its PhaseSec puts it");
            Expect(apart, $"vk motion: the two copies of '{kindId}' move in step");
            if (asMapSays && apart) outOfStep++;
        }

        // The crane runs the loop the map gave it (PartMotions "net"), on its own clock; its trolley
        // follows that loop (checked above). The kind's 14 s loop would put the net elsewhere.
        PlacedObject craneCopy = crane == null ? null : index[crane];
        PartDef netDef = craneCopy != null && ObjectKindRegistry.TryGet(craneCopy.Kind, out ObjectKind ck) ? ck.Parts?.Find(q => q.Name == "net") : null;
        MotionDef mapLoop = craneCopy?.PartMotions != null && craneCopy.PartMotions.TryGetValue("net", out MotionDef given) ? given : null;
        Expect(netDef != null && mapLoop != null && craneCopy.PhaseSec != 0f, "vk motion: the demo's crane has a loop of its own and a PhaseSec");
        bool onMapLoop = netDef != null && mapLoop != null, offKindLoop = false;
        if (onMapLoop)
            foreach (double t in times)
            {
                build.Motion.SetTime(t);
                Vector2 local = arenaArt[crane + "/net"].Position;   // in the crane's frame (it is neither turned nor flipped)
                MapPoint want = netDef.Origin + ObjectMotion.Pose(mapLoop, t + craneCopy.PhaseSec).Origin;
                MapPoint kindWould = netDef.Origin + ObjectMotion.Pose(netDef.Motion, t).Origin;
                onMapLoop &= local.DistanceTo(new Vector2(want.X, want.Y)) < 0.05f;
                offKindLoop |= local.DistanceTo(new Vector2(kindWould.X, kindWould.Y)) > Units.Px(0.5f);
            }
        Expect(onMapLoop && offKindLoop,
            $"vk motion: the crane's net must run the map's {ObjectMotion.PeriodOf(mapLoop):0.#} s loop on its own clock, not the kind's");

        // The bell: at rest until rung; a hit on its target rings it, and it swings and settles.
        string tower = IdOf("vk.bell_tower");
        Node2D bell = tower != null && arenaArt.TryGetValue(tower + "/bell", out Node2D b) ? b : null;
        var target = tower == null ? null : Find<MapHitTarget>(world.GetNode("AuthoredMapPhysics"), tower + "_bell_target");
        Expect(bell != null && target != null, "vk motion: the bell tower has its swinging bell and its bell target");
        // The tower runs 0.4 s ahead (PhaseSec), which a struck bell ignores: it swings from its strike.
        Expect(tower != null && index[tower].PhaseSec != 0f, "vk motion: the demo's bell tower has a PhaseSec (a struck bell must ignore it)");
        if (bell != null && target != null)
        {
            build.Motion.SetTime(5.0);
            float rest = bell.GlobalRotationDegrees;
            target.TakeHit(new HitInfo { Damage = 10f }, target.GlobalPosition);
            build.Motion.SetTime(5.2);
            float swung = Mathf.AngleDifference(Mathf.DegToRad(rest), Mathf.DegToRad(bell.GlobalRotationDegrees));
            build.Motion.SetTime(7.5);
            float settled = Mathf.AngleDifference(Mathf.DegToRad(rest), Mathf.DegToRad(bell.GlobalRotationDegrees));
            Expect(Mathf.Abs(Mathf.RadToDeg(swung)) > 10f && Mathf.Abs(settled) < 1e-4f,
                $"vk motion: a rung bell must swing ({Mathf.RadToDeg(swung):0.#}° after 0.2 s) and settle in 2 s ({Mathf.RadToDeg(settled):0.#}° after 2.5 s)");
            moved.Add(tower);
        }
        Expect(build.Motion.MovingBodies <= MaxMovingBodies, $"vk motion: {build.Motion.MovingBodies} moving bodies; the budget is {MaxMovingBodies}");
        GD.Print($"  objects  vk motion: {compared} art poses agree in the arena, the Playtest and ObjectPlacement · " +
                 $"{moved.Count} copies move · {outOfStep} kinds' two copies out of step as their PhaseSec says · " +
                 $"the crane on the map's {ObjectMotion.PeriodOf(mapLoop):0.#} s loop, the trolley over its net · " +
                 $"the bell swings from its strike whatever its tower's PhaseSec");
        world.Free();
        hazards.Free();
        playtest.Free();
    }

    /// <summary>A body that steps onto the crane's net on the quay rides its whole loop — lifted,
    /// carried out over the water, lowered and brought back — never thrown off nor left behind (§7).</summary>
    private async Task ProbeVkRide()
    {
        MapDocument doc = MapJson.Load(ProjectSettings.GlobalizePath(VkMotionDemoMap), out _);
        if (doc == null) return;
        MapLayerData field = MapDocumentQueries.Battlefield(doc);
        Dictionary<string, PlacedObject> index = ObjectPlacement.Index(field);
        PlacedObject crane = field.Objects.Find(o => o.Kind == "vk.crane");
        ObjectKind craneKind = null;
        Expect(crane != null && ObjectKindRegistry.TryGet(crane.Kind, out craneKind), "ride probe: the motion demo has its crane");
        if (craneKind == null) return;
        // The loop THIS copy runs — the map's own (PartMotions) — on its clock (PhaseSec): an offset copy.
        var craneCopy = new CopyMotion(craneKind, crane);
        MotionDef loop = craneCopy.Part(craneKind.Parts?.Find(q => q.Name == "net"), "net");
        Expect(loop != null && crane.PhaseSec != 0f && crane.PartMotions != null,
            "ride probe: the motion demo's crane is an offset copy with a loop of its own");
        if (loop == null) return;

        InputDefaults.Ensure();
        int ticksBefore = Engine.PhysicsTicksPerSecond;
        double scaleBefore = Engine.TimeScale;
        Engine.PhysicsTicksPerSecond = 60 * ProbeSpeedUp;
        Engine.TimeScale = ProbeSpeedUp;
        var playtest = new MapPlaytestController();
        try
        {
            await Ticks(1);
            playtest.Initialize(doc);
            AddChild(playtest);
            var body = playtest.GetNode("Entities").GetChild(0) as CharacterController;
            await Ticks(2);
            (_, float feet) = BodyExtent(body);
            MapObjectMotion motion = playtest.Motion;

            // The middle of the net's floor (its one-way) in the world at t.
            Vector2 Floor(double t)
            {
                foreach ((SampledCollider c, string part) in ObjectPlacement.WorldColliders(crane, craneKind, index, t))
                    if (part == "net" && c.Points.Length >= 2) return (new Vector2(c.Points[0].X, c.Points[0].Y) + new Vector2(c.Points[^1].X, c.Points[^1].Y)) * 0.5f;
                return new Vector2(float.NaN, float.NaN);
            }
            // Step on where this copy's loop starts — on the quay, holding — whatever its PhaseSec.
            double cycle = ObjectMotion.PeriodOf(loop);
            double t0 = cycle <= 0 ? 0 : ((-craneCopy.Shift % cycle) + cycle) % cycle;
            motion.SetTime(t0);
            Vector2 start = Floor(t0);
            body.GlobalPosition = new Vector2(start.X, start.Y - feet - 2f);
            body.Velocity = Vector2.Zero;
            await Ticks(10);
            int samples = 0, held = 0;
            float top = float.MaxValue, bottom = float.MinValue, east = float.MinValue;
            double period = ObjectMotion.PeriodOf(loop);
            for (double waited = 0; waited < period; waited += 0.25)
            {
                await Ticks(15);
                samples++;
                Vector2 at = Floor(motion.Time), feetAt = body.GlobalPosition + new Vector2(0f, feet);
                if (MathF.Abs(feetAt.Y - at.Y) < Units.Px(0.35f) && MathF.Abs(feetAt.X - at.X) < Units.Px(0.9f)) held++;
                top = MathF.Min(top, feetAt.Y);
                bottom = MathF.Max(bottom, feetAt.Y);
                east = MathF.Max(east, feetAt.X - start.X);
            }
            Expect(held == samples, $"ride probe: a body on the crane's net stayed on it in {held} of {samples} samples over its {period:0.#} s loop");
            Expect(bottom - top > Units.Px(6f) && east > Units.Px(3f),
                $"ride probe: the net carried the body {Metres(bottom - top)} m up and down and {Metres(east)} m out (want > 6 and > 3)");

            // The fishing boat: a body on its stern deck rises and falls with the swell for a period.
            PlacedObject boat = field.Objects.Find(o => o.Kind == "vk.boat_fishing");
            ObjectKindRegistry.TryGet("vk.boat_fishing", out ObjectKind boatKind);
            Expect(boat != null && boat.PhaseSec != 0f, "ride probe: the motion demo's fishing boat is an offset copy");
            Vector2 Stern(double t)
            {
                foreach ((SampledCollider c, string part) in ObjectPlacement.WorldColliders(boat, boatKind, index, t))
                    if (part == null && c.HasTag("deck") && c.Points.Length >= 2) return new Vector2(c.Points[0].X + Units.Px(0.75f), c.Points[0].Y);
                return new Vector2(float.NaN, float.NaN);
            }
            Vector2 deck = Stern(motion.Time);
            body.GlobalPosition = new Vector2(deck.X, deck.Y - feet - 2f);
            body.Velocity = Vector2.Zero;
            await Ticks(10);
            int boatSamples = 0, boatHeld = 0;
            float high = float.MaxValue, low = float.MinValue;
            double swell = ObjectMotion.PeriodOf(boatKind?.Motion);
            for (double waited = 0; waited < swell; waited += 0.25)
            {
                await Ticks(15);
                boatSamples++;
                Vector2 at = Stern(motion.Time), feetAt = body.GlobalPosition + new Vector2(0f, feet);
                if (MathF.Abs(feetAt.Y - at.Y) < Units.Px(0.2f) && MathF.Abs(feetAt.X - at.X) < Units.Px(0.5f)) boatHeld++;
                high = MathF.Min(high, feetAt.Y);
                low = MathF.Max(low, feetAt.Y);
            }
            Expect(boatSamples > 0 && boatHeld == boatSamples && low - high > Units.Px(0.6f),
                $"ride probe: a body on the fishing boat's deck rode its swell in {boatHeld} of {boatSamples} samples, {Metres(low - high)} m up and down (want > 0.6)");
            GD.Print($"  objects  ride probe: a body rides the crane's net (a copy {crane.PhaseSec:0.#} s ahead, on the map's loop) for its {period:0.#} s loop ({held}/{samples}) · " +
                     $"{Metres(bottom - top)} m up and down, {Metres(east)} m out over the water · the fishing boat's deck ({boat.PhaseSec:0.#} s ahead) " +
                     $"for its {swell:0.#} s swell ({boatHeld}/{boatSamples}), {Metres(low - high)} m");
        }
        finally
        {
            if (IsInstanceValid(playtest)) playtest.QueueFree();
            await Ticks(1);
            Engine.PhysicsTicksPerSecond = ticksBefore;
            Engine.TimeScale = scaleBefore;
        }
    }

    /// <summary>§13 motion probes: a body on a moving one-way stays on it for a full period; a body
    /// in a turning sail is carried round.</summary>
    private async Task ProbeMotion()
    {
        MapDocument doc = MapJson.Load(ProjectSettings.GlobalizePath(WindmillDemoMap), out _);
        if (doc == null) return;
        MapLayerData field = MapDocumentQueries.Battlefield(doc);
        Dictionary<string, PlacedObject> index = ObjectPlacement.Index(field);
        PlacedObject cloud = field.Objects.Find(o => o.Motion != null && o.Kind == "core.grey_oneway");
        PlacedObject mill = field.Objects.Find(o => o.Kind == "vk.windmill");
        Expect(cloud != null && mill != null, "motion probe: the windmill demo has its drifting cloud and its windmill");
        if (cloud == null || mill == null) return;
        ObjectKindRegistry.TryGet(cloud.Kind, out ObjectKind cloudKind);
        ObjectKindRegistry.TryGet(mill.Kind, out ObjectKind millKind);

        InputDefaults.Ensure();
        int ticksBefore = Engine.PhysicsTicksPerSecond;
        double scaleBefore = Engine.TimeScale;
        Engine.PhysicsTicksPerSecond = 60 * ProbeSpeedUp;
        Engine.TimeScale = ProbeSpeedUp;
        var playtest = new MapPlaytestController();
        try
        {
            await Ticks(1);
            playtest.Initialize(doc);
            AddChild(playtest);
            var body = playtest.GetNode("Entities").GetChild(0) as CharacterController;
            await Ticks(2);
            (_, float feet) = BodyExtent(body);
            MapObjectMotion motion = playtest.Motion;

            // The cloud: a 4 m plank drifting 2 m and back every 10 s.
            float SurfaceY(double t, float x)
            {
                foreach ((SampledCollider c, _) in ObjectPlacement.WorldColliders(cloud, cloudKind, index, t))
                    if (c.Points.Length >= 2) return c.Points[0].Y + (c.Points[^1].Y - c.Points[0].Y) * (x - c.Points[0].X) / (c.Points[^1].X - c.Points[0].X);
                return float.NaN;
            }
            float CloudMid(double t)
            {
                foreach ((SampledCollider c, _) in ObjectPlacement.WorldColliders(cloud, cloudKind, index, t))
                    return (c.Points[0].X + c.Points[^1].X) * 0.5f;
                return float.NaN;
            }
            body.GlobalPosition = new Vector2(CloudMid(motion.Time), SurfaceY(motion.Time, CloudMid(motion.Time)) - feet - 2f);
            body.Velocity = Vector2.Zero;
            await Ticks(20);
            int samples = 0, held = 0;
            double period = ObjectMotion.PeriodOf(cloud.Motion);
            for (double waited = 0; waited < period + 0.5; waited += 0.5)
            {
                await Ticks(30);
                samples++;
                float x = body.GlobalPosition.X, top = SurfaceY(motion.Time, x);
                // Within 0.75 m of the cloud's middle: it drifts 2 m, so a body left behind fails.
                if (MathF.Abs(body.GlobalPosition.Y + feet - top) < Units.Px(0.35f) && MathF.Abs(x - CloudMid(motion.Time)) < Units.Px(0.75f)) held++;
            }
            Expect(held == samples, $"motion probe: a body on the drifting cloud stayed on it in {held} of {samples} samples over a {period:0.#} s period");

            // The sails: a body in a sail, 7 m out, is carried round with it.
            ObjectFrame millFrame = ObjectPlacement.FrameOf(mill, index);
            PartDef sails = millKind.Parts.Find(q => q.Name == "sails");
            ObjectFrame hubAt(double t) => ObjectPlacement.PartFrame(millFrame, sails, t, new CopyMotion(millKind, mill), "sails");
            ObjectFrame hub = hubAt(motion.Time);
            // The sail pointing most nearly straight up now (one turned down would reach into the tower).
            float sailAngle = 0f, best = float.MaxValue;
            foreach (float baseDeg in new[] { 45f, 135f, 225f, 315f })
            {
                float a = baseDeg + hub.RotDeg;
                float off = Mathf.Abs(Mathf.AngleDifference(Mathf.DegToRad(a), Mathf.DegToRad(270f)));
                if (off < best) { best = off; sailAngle = a; }
            }
            Vector2 centre = new(hub.Origin.X, hub.Origin.Y);
            Vector2 dir = Vector2.Right.Rotated(Mathf.DegToRad(sailAngle));
            body.GlobalPosition = centre + dir * Units.Px(7f);
            body.Velocity = Vector2.Zero;
            await Ticks(2);
            float before = Mathf.RadToDeg((body.GlobalPosition - centre).Angle());
            await Ticks(60);
            float after = Mathf.RadToDeg((body.GlobalPosition - centre).Angle());
            float turned = Mathf.RadToDeg(Mathf.AngleDifference(Mathf.DegToRad(before), Mathf.DegToRad(after)));
            float expected = sails.Motion.DegPerSec * 1f;
            Expect(MathF.Sign(turned) == MathF.Sign(expected) && MathF.Abs(turned) >= MathF.Abs(expected) * 0.45f,
                $"motion probe: a body in a turning sail was carried {turned:0.#}° round the hub in 1 s (the sail turns {expected:0.#}°)");
            GD.Print($"  objects  motion probe: a body rides the drifting cloud for its {period:0.#} s period ({held}/{samples}) · " +
                     $"a body in a sail is carried {turned:0.#}° in 1 s (the sail turns {expected:0.#}°)");
        }
        finally
        {
            if (IsInstanceValid(playtest)) playtest.QueueFree();
            await Ticks(1);
            Engine.PhysicsTicksPerSecond = ticksBefore;
            Engine.TimeScale = scaleBefore;
        }
    }

    // ---------------------------------------------------------------- rule zones (MapCreation.gdd §6, v0.16.11)

    /// <summary>Every shipped map's rule zones deal for a fight (the owner, 2026-12-04: the clouds
    /// are "important parts of the map to interact"): over eight seeds each map deals at least two
    /// pieces, every one inside its layer and resolving; the seeds do not all deal alike; the same
    /// seed deals the same; the map file itself is never changed. Built as the arena builds it, a
    /// dealt VK cloud is a temporary cloud like the ones placed by hand.</summary>
    private void CheckRuleZones()
    {
        string[] paths = Directory.GetFiles(ProjectSettings.GlobalizePath("res://Maps"), "*.json", SearchOption.TopDirectoryOnly);
        Array.Sort(paths, StringComparer.Ordinal);
        int maps = 0;
        var lines = new List<string>();
        foreach (string path in paths)
        {
            string name = Path.GetFileNameWithoutExtension(path);
            MapDocument doc = MapJson.Load(path, out _);
            if (doc == null || !RuleResolver.HasRuleZones(doc)) continue;
            maps++;
            int objectsBefore = MapDocumentQueries.ObjectCount(doc), tilesBefore = 0;
            foreach (MapLayerData l in doc.Layers) tilesBefore += l?.Tiles?.Count ?? 0;
            var deals = new HashSet<string>();
            int min = int.MaxValue, max = 0;
            for (int i = 0; i < 8; i++)
            {
                MapDocument play = RuleResolver.ForPlay(doc, new DetRandom($"zones:{name}:{i}"), out List<ResolvedSpawn> dealt);
                min = Math.Min(min, dealt.Count);
                max = Math.Max(max, dealt.Count);
                deals.Add(string.Join(";", dealt.ConvertAll(d => $"{d.DefId}@{d.X},{d.Y}")));
                foreach (ResolvedSpawn d in dealt)
                {
                    MapLayerData layer = doc.Layers[d.LayerIndex];
                    bool known = RuleResolver.TryFootprint(d.DefId, out int w, out int h);
                    int x0 = d.X, y0 = d.Y;
                    if (!known && d.Object?.Geometry is { Center.Length: 2, Size.Length: 2 } body)
                    {
                        // A dealer's obstacle (KingdomOfHorror.gdd §7.2) has no art box: its body is its greybox
                        // geometry, laid from its root (v0.17, the first shipped Vine Zones).
                        float cell = MapGrid.PixelsPerCell;
                        x0 = Mathf.FloorToInt((d.Object.X + body.Center[0] - body.Size[0] / 2f) / cell + 0.001f);
                        y0 = Mathf.FloorToInt((d.Object.Y + body.Center[1] - body.Size[1] / 2f) / cell + 0.001f);
                        w = Mathf.RoundToInt(body.Size[0] / cell);
                        h = Mathf.RoundToInt(body.Size[1] / cell);
                        known = true;
                    }
                    Expect(known && x0 >= 0 && y0 >= 0 && x0 + w <= layer.GridW && y0 + h <= layer.GridH,
                        $"{name}: a dealt {d.DefId} at ({d.X},{d.Y}) does not resolve or leaves its {layer.GridW}x{layer.GridH} layer");
                }
                if (i == 0)
                {
                    string again = string.Join(";", RuleResolver.ForPlay(doc, new DetRandom($"zones:{name}:0"), out List<ResolvedSpawn> same)
                        is MapDocument ? same.ConvertAll(d => $"{d.DefId}@{d.X},{d.Y}") : new List<string>());
                    Expect(again == string.Join(";", dealt.ConvertAll(d => $"{d.DefId}@{d.X},{d.Y}")), $"{name}: one seed dealt two different skies");
                    Expect(MapDocumentQueries.ObjectCount(play) == objectsBefore + dealt.FindAll(d => RuleResolver.IsObjectSpawn(d.DefId)).Count,
                        $"{name}: the fight's copy does not carry exactly the dealt objects");
                }
            }
            int tilesAfter = 0;
            foreach (MapLayerData l in doc.Layers) tilesAfter += l?.Tiles?.Count ?? 0;
            Expect(MapDocumentQueries.ObjectCount(doc) == objectsBefore && tilesAfter == tilesBefore, $"{name}: dealing its zones changed the map itself");
            Expect(min >= 2, $"{name}: a fight dealt only {min} pieces from its rule zones (every map deals at least two)");
            Expect(deals.Count > 1, $"{name}: eight seeds dealt the same sky — its zones add no randomness");
            lines.Add($"{name} {min}-{max}");
        }
        Expect(maps >= 15, $"rule zones: only {maps} shipped maps have cloud zones (every VK map and the Cloud Court have)");

        // A dealt VK cloud, built as the arena builds it, is a temporary cloud like a placed one.
        MapDocument beach = MapJson.Load(ProjectSettings.GlobalizePath("res://Maps/vk_sunset_beach.json"), out _);
        if (beach != null)
        {
            MapDocument play = RuleResolver.ForPlay(beach, new DetRandom("zones:built"), out List<ResolvedSpawn> dealt);
            var world = new Node2D();
            var hazards = new Node2D();
            CombatMapRuntime.Build(play, world, hazards);
            int clouds = CountOf<TemporaryBehaviour>(world);
            int placed = 0;
            foreach (MapLayerData l in beach.Layers)
                if (l?.Objects != null) foreach (PlacedObject o in l.Objects) if (o.Kind.StartsWith("vk.cloud", StringComparison.Ordinal)) placed++;
            Expect(dealt.Count > 0 && clouds == placed + dealt.Count,
                $"rule zones: the beach built with {dealt.Count} dealt clouds has {clouds} temporary clouds ({placed} placed by hand)");
            world.Free();
            hazards.Free();
        }
        GD.Print($"  zones    {maps} maps deal clouds from their rule zones, 8 seeds each (pieces min-max): {string.Join(" · ", lines)}");
    }

    private static int CountOf<T>(Node root) where T : Node
    {
        int n = root is T ? 1 : 0;
        foreach (Node c in root.GetChildren()) n += CountOf<T>(c);
        return n;
    }

    // ---------------------------------------------------------------- only walls block; the fountain bounces (v0.16.11)

    /// <summary>The owner's two rules of 2026-12-04 on real kinds: a body walks through a crate
    /// stack but not a stone wall; the fountain's water throws it up like the awning stall's roof
    /// (12 m), and the stall's counter, under the roof, does not.</summary>
    private async Task ProbeWallsAndFountain()
    {
        MapDocument doc = MapDocument.CreateNew("walls and fountain");
        doc.Bounds = MapBounds.Sealed;
        MapLayerData field = MapDocumentQueries.Battlefield(doc);
        field.GridW = 64;
        field.GridH = 30;
        for (int x = 0; x < field.GridW; x++) field.Tiles.Add(new PlacedTile { DefId = "ground.stone", X = x, Y = 29 });
        float floor = 29 * MapGrid.PixelsPerCell;
        field.Objects = new List<PlacedObject>
        {
            new() { Id = "spawn", Kind = "core.spawn", X = Units.Px(3f), Y = floor },
            new() { Id = "crates", Kind = "vk.crate_stack", X = Units.Px(10f), Y = floor },
            new() { Id = "wall", Kind = "vk.stone_wall_low", X = Units.Px(22f), Y = floor },
            new() { Id = "fountain", Kind = "vk.fountain", X = Units.Px(36f), Y = floor },
            new() { Id = "stall", Kind = "vk.awning_stall", X = Units.Px(54f), Y = floor },
        };
        Expect(ObjectKindRegistry.TryGet("vk.crate_stack", out _) && ObjectKindRegistry.TryGet("vk.fountain", out _) &&
               ObjectKindRegistry.TryGet("vk.awning_stall", out _), "walls probe: a kind it places is missing");
        if (!ObjectKindRegistry.TryGet("vk.stone_wall_low", out ObjectKind wallKind)) { Expect(false, "walls probe: vk.stone_wall_low is missing"); return; }
        SampledCollider wallShape = ColliderSampling.Sample(wallKind.Colliders[0], wallKind.Colliders[0].Role, out _);
        Expect(wallShape != null && wallKind.Colliders[0].Role == ColliderRoles.Solid, "walls probe: the stone wall's collider is not a solid");
        if (wallShape == null) return;
        float wallLeft = Units.Px(22f) + MapGeometry.Bounds(wallShape.Points).MinX;

        InputDefaults.Ensure();
        int ticksBefore = Engine.PhysicsTicksPerSecond;
        double scaleBefore = Engine.TimeScale;
        Engine.PhysicsTicksPerSecond = 60 * ProbeSpeedUp;
        Engine.TimeScale = ProbeSpeedUp;
        var playtest = new MapPlaytestController();
        try
        {
            await Ticks(1);
            playtest.Initialize(doc);
            AddChild(playtest);
            var body = playtest.GetNode("Entities").GetChild(0) as CharacterController;
            Expect(body != null, "walls probe: the Playtest did not spawn a character");
            if (body == null) return;
            await Ticks(3);
            (_, float feet) = BodyExtent(body);

            // Walk right from 6 m for 2.5 s: through the crates, then up against the wall.
            body.GlobalPosition = new Vector2(Units.Px(6f), floor - feet - 2f);
            body.Velocity = Vector2.Zero;
            await Ticks(10);
            Input.ActionPress("move_right");
            float pastCrates = float.NaN;
            for (int i = 0; i < 150; i++)
            {
                await Ticks(1);
                if (float.IsNaN(pastCrates) && body.GlobalPosition.X > Units.Px(12f)) pastCrates = i / 60f;
            }
            Input.ActionRelease("move_right");
            float stoppedAt = body.GlobalPosition.X;
            bool onFloor = MathF.Abs(body.GlobalPosition.Y + feet - floor) < Units.Px(0.3f);
            Expect(!float.IsNaN(pastCrates) && onFloor,
                $"walls probe: a body walking on the floor must pass through the crate stack (past it: {(float.IsNaN(pastCrates) ? "never" : pastCrates.ToString("0.0") + " s")}, on the floor {onFloor})");
            Expect(stoppedAt < wallLeft && stoppedAt > wallLeft - Units.Px(1.5f),
                $"walls probe: the stone wall must stop a walking body (it stopped at {Metres(stoppedAt)} m; the wall starts at {Metres(wallLeft)} m)");

            // Landing on the fountain's water, the stall's roof and the stall's counter.
            async Task<float> Rise(float x, float surfaceY, float dropM = 0.4f)
            {
                // A teleport keeps the body's own vertical speed (a throw in progress): let it come
                // down on the open floor first, where landing clears it.
                body.GlobalPosition = new Vector2(Units.Px(3f), floor - feet - 2f);
                body.Velocity = Vector2.Zero;
                for (int i = 0; i < 240 && !(body.IsOnFloor() && MathF.Abs(body.Velocity.Y) < 1f); i++) await Ticks(1);
                await Ticks(5);
                body.GlobalPosition = new Vector2(x, surfaceY - feet - Units.Px(dropM));
                body.Velocity = Vector2.Zero;
                float apex = float.MaxValue;
                for (int i = 0; i < 160; i++)
                {
                    await Ticks(1);
                    apex = MathF.Min(apex, body.GlobalPosition.Y + feet);
                }
                return (surfaceY - apex) / Units.PixelsPerMeter;
            }
            float water = await Rise(Units.Px(36f) + Units.Px(3.5f), floor - 168f);
            float roof = await Rise(Units.Px(54f), floor - 249f);
            float counter = await Rise(Units.Px(54f), floor - 100f, 0.1f);   // 2.3 m under the roof: a 2 m body fits
            Expect(MathF.Abs(water - 12f) <= 0.8f, $"fountain probe: the fountain's water threw a body {water:0.##} m (12 ± 0.8, as the stall's roof)");
            Expect(MathF.Abs(roof - 12f) <= 0.8f, $"fountain probe: the awning stall's roof threw a body {roof:0.##} m (its launchM is 12)");
            Expect(counter < 1f, $"fountain probe: the awning stall's counter threw a body {counter:0.##} m (only its roof bounces)");
            GD.Print($"  objects  walls and fountain: through the crates in {pastCrates:0.0} s, stopped by the wall at {Metres(stoppedAt)} m · " +
                     $"fountain water {water:0.#} m · stall roof {roof:0.#} m · counter {counter:0.#} m");
        }
        finally
        {
            Input.ActionRelease("move_right");
            if (IsInstanceValid(playtest)) playtest.QueueFree();
            await Ticks(1);
            Engine.PhysicsTicksPerSecond = ticksBefore;
            Engine.TimeScale = scaleBefore;
        }
    }

    // ---------------------------------------------------------------- behaviours, hiding, events (§6, §8, §9)

    private const string BehavioursDemoMap = "res://Maps/Dev/behaviours_demo.json";
    private const int MaxBehaviours = 12;

    private static T Find<T>(Node root, string name) where T : Node
    {
        if (root is T t && root.Name.ToString().StartsWith(name, StringComparison.Ordinal)) return t;
        foreach (Node c in root.GetChildren())
            if (Find<T>(c, name) is T found) return found;
        return null;
    }

    private async Task ProbeBehaviours()
    {
        // Data and registry agree on the names (a behaviour a kind names must have a class).
        foreach (string type in MapBehaviourTypes.All)
            Expect(MapBehaviourRegistry.IsKnown(type), $"behaviour '{type}' is listed for kinds but has no class (MapBehaviourRegistry)");

        MapDocument doc = MapJson.Load(ProjectSettings.GlobalizePath(BehavioursDemoMap), out _);
        Expect(doc != null, $"{BehavioursDemoMap}: does not load");
        if (doc == null) return;
        MapLayerData field = MapDocumentQueries.Battlefield(doc);
        float floor = MapDocumentQueries.MainFloorY(doc, 0f);
        float H(float metres) => floor - Units.Px(metres);   // y of a height above the floor

        InputDefaults.Ensure();
        int ticksBefore = Engine.PhysicsTicksPerSecond;
        double scaleBefore = Engine.TimeScale;
        Engine.PhysicsTicksPerSecond = 60 * ProbeSpeedUp;
        Engine.TimeScale = ProbeSpeedUp;
        var playtest = new MapPlaytestController();
        try
        {
            await Ticks(1);
            playtest.Initialize(doc);
            AddChild(playtest);
            var body = playtest.GetNode("Entities").GetChild(0) as CharacterController;
            await Ticks(3);
            (_, float feet) = BodyExtent(body);
            Node physics = playtest.GetNode("Physics");
            int behaviours = 0;
            foreach (Node n in physics.GetChildren()) if (n.Name.ToString().Contains('_') && n is not CollisionObject2D && n is not Node2D) behaviours++;
            Expect(behaviours <= MaxBehaviours, $"behaviours: {behaviours} ticking; the budget is {MaxBehaviours} (MapObjects.gdd §14)");

            // temporary: holds a body 1.5 s, lets it through, is back 4 s later.
            var cloud = Find<TemporaryBehaviour>(physics, "cloud_temporary");
            Expect(cloud != null, "behaviours: the cloud has no temporary behaviour");
            body.GlobalPosition = new Vector2(Units.Px(8f), H(4f) - feet - 4f);
            body.Velocity = Vector2.Zero;
            await Ticks(48);   // 0.8 s
            bool heldAt08 = MathF.Abs(body.GlobalPosition.Y + feet - H(4f)) < Units.Px(0.3f);
            await Ticks(66);   // 1.9 s
            bool fellBy19 = body.GlobalPosition.Y + feet > H(4f) + Units.Px(1f) && cloud?.Solid == false;
            await Ticks(240);  // +4 s
            Expect(heldAt08 && fellBy19 && cloud?.Solid == true,
                $"behaviours: the temporary cloud must hold a body (held {heldAt08}), drop it after 1.5 s (dropped {fellBy19}) and re-form after 4 s (solid {cloud?.Solid})");

            // springboard: a landing throws a fighter to its height (±0.5 m).
            body.GlobalPosition = new Vector2(Units.Px(15.5f), H(1f) - feet - Units.Px(1f));
            body.Velocity = Vector2.Zero;
            float apex = float.MaxValue;
            for (int i = 0; i < 150; i++)
            {
                await Ticks(1);
                apex = MathF.Min(apex, body.GlobalPosition.Y + feet);
            }
            float rose = (H(1f) - apex) / Units.PixelsPerMeter;
            Expect(MathF.Abs(rose - 3f) <= 0.5f, $"behaviours: the springboard threw a body {rose:0.##} m (its launchM is 3 ± 0.5)");

            // screen and sky cover (§6): the column hides from every foe, the crown from gulls only.
            Vector2 inColumn = new(Units.Px(40.6f), H(1f)), inCrown = new(Units.Px(34f), H(3.5f)), open = new(Units.Px(22f), H(1f));
            Expect(MapHiding.IsHidden(GetTree(), inColumn, skyCoverHides: false) && MapHiding.IsHidden(GetTree(), inColumn, skyCoverHides: true),
                "hiding: a body behind the column must be hidden from every foe");
            Expect(MapHiding.IsHidden(GetTree(), inCrown, skyCoverHides: true) && !MapHiding.IsHidden(GetTree(), inCrown, skyCoverHides: false),
                "hiding: a body in a tree's crown must be hidden from gulls only");
            Expect(!MapHiding.IsHidden(GetTree(), open, true), "hiding: a body in the open is seen");

            // bell, shake, breakable: struck as a fighter's attack strikes a target.
            var bell = Find<BellBehaviour>(physics, "bell_bell");
            var bellTarget = Find<MapHitTarget>(physics, "bell_bell_target");
            bellTarget?.TakeHit(new HitInfo { Damage = 10f }, bellTarget.GlobalPosition);
            bellTarget?.TakeHit(new HitInfo { Damage = 10f }, bellTarget.GlobalPosition);
            Expect(bell?.Rings == 1, $"behaviours: a hit must ring the bell once, and its cooldown hold the second ({bell?.Rings} rings)");
            var tree = Find<ShakeBehaviour>(physics, "tree_shake");
            Find<MapHitTarget>(physics, "tree_shake_target")?.TakeHit(new HitInfo { Damage = 10f }, Vector2.Zero);
            Expect(tree?.Drops == 3, $"behaviours: a hit must shake 3 fruit from the tree ({tree?.Drops})");
            var crate = Find<BreakableBehaviour>(physics, "crate_breakable");
            MapHitTarget crateTarget = Find<MapHitTarget>(physics, "crate_break_target");
            crateTarget?.TakeHit(new HitInfo { Damage = 20f }, Vector2.Zero);
            bool standing = crate?.Broken == false;
            crateTarget?.TakeHit(new HitInfo { Damage = 20f }, Vector2.Zero);
            await Ticks(2);
            Expect(standing && crate?.Broken == true && Find<StaticBody2D>(physics, "crate_solid") == null,
                "behaviours: the crate (hp 30) must stand one 20-point hit and break on the second, its collider gone");

            // §9: the tsunami comes after 4 calm seconds.
            var runner = Find<MapEventRunner>(physics, "MapEvent_tsunami");
            Expect(runner != null, "events: the behaviours demo's tsunami has no runner");
            body.GlobalPosition = new Vector2(Units.Px(22f), H(0f) - feet - 4f);
            int waited = 0;
            while (runner != null && runner.Fired == 0 && waited < 60 * 8) { await Ticks(10); waited += 10; }
            Expect(runner?.Fired >= 1, $"events: the tsunami did not come after {waited / 60f:0.#} calm seconds (calm {runner?.Calm:0.#} s)");
            GD.Print($"  objects  behaviours: cloud holds/drops/re-forms · springboard {rose:0.##} m · column and crown hide · " +
                     $"bell {bell?.Rings} ring · tree {tree?.Drops} fruit · crate broken {crate?.Broken} · tsunami after {waited / 60f:0.#} calm s");
        }
        finally
        {
            if (IsInstanceValid(playtest)) playtest.QueueFree();
            await Ticks(1);
            Engine.PhysicsTicksPerSecond = ticksBefore;
            Engine.TimeScale = scaleBefore;
        }
    }
}
