namespace Fableland.MapCreation.Runtime;

using System;
using System.Collections.Generic;
using Godot;
using Fableland.MapCreation.Data;

/// <summary>What the object pass of a map build hands back: the marker points a run reads.</summary>
public sealed class MapObjectBuild
{
    public readonly List<Vector2> CharacterSpawns = new();
    public readonly List<Vector2> RespawnSpawns = new();
    public readonly List<CombatMapSpawnPoint> EnemySpawns = new();
    public readonly List<Vector2> LevelGoalSpawns = new();

    /// <summary>Parallel to <see cref="LevelGoalSpawns"/>: the map goals each point serves
    /// (claim, protect, destroy, boss), or null for every goal.</summary>
    public readonly List<string[]> LevelGoalFor = new();

    /// <summary>Parallel to <see cref="LevelGoalSpawns"/>: a node that carries a goal on a moving
    /// part (posed by the motion), or null where the goal stays put. A mission parents what it
    /// places there so it rides (§7).</summary>
    public readonly List<Node2D> LevelGoalAnchors = new();

    /// <summary>Bodies, volumes and hazards built, for the budgets (§14) and the checks.</summary>
    public int ShapeCount;
    public int BodyCount;

    /// <summary>§8: the behaviour nodes built (≤ 12 per map, §14), and §9: the event runners.</summary>
    public readonly List<Node> Behaviours = new();
    public readonly List<MapEventRunner> Events = new();
    /// <summary>The map's liquids (Liquids.gdd), or null on a map with none.</summary>
    public Fableland.Liquids.LiquidWorld Liquids;

    /// <summary>§6: the hiding zones built (screens and sky cover).</summary>
    public int HidingZones;
}

/// <summary>
/// MapObjects.gdd §4, §5, §9 — the physics of a map's objects and its bounds, built ONCE for the
/// editor Playtest and the arena alike (MapCreation.gdd §11 pitfall 10: two builders, one map).
/// Each collider is built at its object's (or part's) world frame from <see cref="ObjectPlacement"/>:
/// a body at the frame's pivot and turn, its shapes mirrored in its local frame — physics nodes are
/// never given a negative scale.
///
///   solid   → StaticBody2D on Ground (3)            oneway → StaticBody2D on Platform (4), one-way shapes
///   soft    → the SoftVolume scene, tuned (§2.2a)   hazard → the collider's hazard scene
///   trigger, screen → built by the behaviours pass (§6, §8); art → nothing
///
/// Battlefield objects collide; a non-looping Farview layer with Collision on contributes only its
/// soft colliders, at their authored places (MapCreation.gdd §3); closeview never collides.
/// </summary>
public static class MapObjectPhysics
{
    public static MapObjectBuild Build(MapDocument document, Node2D physics, Node2D hazards, string logTag,
        MapObjectMotion motion = null, MapFight fight = null)
    {
        var result = new MapObjectBuild();
        if (document?.Layers == null || physics == null) return result;

        // Liquids.gdd: the map's liquids first, so that a behaviour that pours finds them.
        result.Liquids = MapLiquids.Build(document, physics, motion, fight, logTag);

        for (int layerIndex = 0; layerIndex < document.Layers.Count; layerIndex++)
        {
            MapLayerData layer = document.Layers[layerIndex];
            if (layer?.Objects == null || layer.Objects.Count == 0) continue;
            bool battlefield = layer.Role == MapLayerData.RoleBattlefield && layer.Collision;
            bool farSoft = layer.Role == MapLayerData.RoleFarview && layer.Collision && !layer.Loop;
            bool markers = layer.Role == MapLayerData.RoleBattlefield;
            if (!battlefield && !farSoft && !markers) continue;

            Dictionary<string, PlacedObject> index = ObjectPlacement.Index(layer);
            for (int objectIndex = 0; objectIndex < layer.Objects.Count; objectIndex++)
            {
                PlacedObject o = layer.Objects[objectIndex];
                if (o == null || !ObjectKindRegistry.TryGet(o.Kind, out ObjectKind kind)) continue;   // reported by the art pass
                bool moves = motion != null && ObjectPlacement.Moves(o, index);
                if (kind.IsMarker)
                {
                    if (markers) AddMarker(o, kind, index, result, physics, moves ? motion : null);
                    continue;
                }
                if (!battlefield && !farSoft) continue;

                ObjectFrame frame = ObjectPlacement.FrameOf(o, index);
                PlacedObject placed = o;
                Func<double, ObjectFrame> pose = moves ? t => ObjectPlacement.FrameOf(placed, index, t) : null;
                var ctx = new Ctx { Physics = physics, Hazards = hazards, SoftOnly = farSoft && !battlefield, Result = result, LogTag = logTag, Motion = motion, CollectingRoot = true };
                // §7a: where each piece of the object is drawn (MapObjectArt's order), for the overlap rule
                ctx.Z = MapObjectArt.HasScreen(o, kind) ? MapVisualBuilder.CloseviewZIndex : MapDrawRank.LayerZ(layer);
                ctx.Layer = layerIndex;
                ctx.Item = objectIndex;
                ctx.DrawsColliders = kind.Art == null && !kind.IsAdapter;
                ctx.Piece = 0;
                ctx.Rank = MapObjectArt.DrawsRoot(o, kind) ? MapDrawRank.Of(ctx.Z, layerIndex, MapDrawRank.StretchObjects, objectIndex, 0) : MapDrawRank.None;
                BuildColliders(ctx, o.Id, ObjectPlacement.LocalColliders(o, kind), frame, pose);
                ctx.CollectingRoot = false;
                ObjectGeometry geometry = ObjectKindRegistry.GeometryOf(kind);
                if (geometry != null) BuildParts(ctx, o.Id, geometry.Parts, frame, pose, new CopyMotion(kind, o), "");

                // §8: the kind's behaviours (an instance's Props tune them), on the battlefield only.
                if (battlefield && kind.Behaviours is { Count: > 0 })
                    foreach (BehaviourDef def in kind.Behaviours)
                    {
                        var bctx = new MapBehaviourContext { Object = o, Kind = kind, Def = def, Physics = physics, Hazards = hazards, LogTag = logTag, Motion = motion, Fight = fight, Liquids = result.Liquids };
                        bctx.Built.AddRange(ctx.RootBuilt);
                        bctx.Shapes.AddRange(ctx.RootShapes);
                        Node behaviour = MapBehaviourRegistry.Create(bctx);
                        if (behaviour == null) continue;
                        physics.AddChild(behaviour);
                        result.Behaviours.Add(behaviour);
                    }
            }
        }

        if (MapBounds.IsSealed(document)) BuildBounds(document, physics, result);

        // §9: the map's rules.
        MapLayerData field = MapDocumentQueries.Battlefield(document);
        if (field != null)
        {
            float width = field.GridW * MapGrid.PixelsPerCell, height = field.GridH * MapGrid.PixelsPerCell;
            float floor = MapDocumentQueries.MainFloorY(document, height);
            foreach (MapEventRunner runner in MapEventRunner.For(document, width, floor, height, logTag))
            {
                physics.AddChild(runner);
                result.Events.Add(runner);
            }
        }
        return result;
    }

    /// <summary>What one map's object pass carries down to each collider.</summary>
    private sealed class Ctx
    {
        public Node2D Physics, Hazards;
        public bool SoftOnly;
        public MapObjectBuild Result;
        public string LogTag;
        public MapObjectMotion Motion;

        /// <summary>The current object's root colliders and the node each became (for its behaviours).</summary>
        public readonly List<(SampledCollider, Node)> RootBuilt = new();

        /// <summary>The shapes each of those colliders became: one body holds every one-way of an
        /// object, so a behaviour that names one collider tells its shapes apart (the stall's roof
        /// from its counter).</summary>
        public readonly List<(SampledCollider, CollisionShape2D)> RootShapes = new();
        public bool CollectingRoot;

        /// <summary>§7a: the object's z band, layer and place in it; whether its parts are drawn from their colliders;
        /// the depth-first count of its pieces so far; and the rank of the piece being built.</summary>
        public int Z, Layer, Item, Piece;
        public bool DrawsColliders;
        public long Rank = MapDrawRank.None;
    }

    private static void BuildParts(Ctx ctx, string objectId, IReadOnlyList<PartGeometry> parts,
        ObjectFrame parentFrame, Func<double, ObjectFrame> parentPose, CopyMotion copy, string prefix)
    {
        long parentRank = ctx.Rank;
        foreach (PartGeometry part in parts)
        {
            PartDef def = part.Def;
            string path = prefix + def.Name;
            // The part's motion as this copy runs it (§7), resolved once. A struck part carries no
            // colliders (the registry and the load repair see to it), so the copy's clock is right here.
            MotionDef m = copy.Part(def, path);
            ObjectFrame frame = ObjectPlacement.PartFrameAt(parentFrame, def, m, copy.At(m, 0));
            Func<double, ObjectFrame> pose = parentPose == null && m == null ? null
                : t => ObjectPlacement.PartFrameAt(parentPose?.Invoke(t) ?? parentFrame, def, m, copy.At(m, t));
            if (ctx.Motion == null) pose = null;
            // §7a: a part is drawn after its parent's picture, depth first (MapObjectArt.AddParts); one that draws
            // nothing is seen as the picture it hangs from
            ctx.Piece++;
            bool draws = def.Art != null || (ctx.DrawsColliders && part.Colliders.Count > 0);
            ctx.Rank = draws ? MapDrawRank.Of(ctx.Z, ctx.Layer, MapDrawRank.StretchObjects, ctx.Item, ctx.Piece) : parentRank;
            BuildColliders(ctx, objectId + "/" + def.Name, part.Colliders, frame, pose);
            BuildParts(ctx, objectId + "/" + def.Name, part.Parts, frame, pose, copy, path + "/");
            ctx.Rank = parentRank;
        }
    }

    /// <summary>One frame's colliders: solids and one-ways gathered into one body each, a volume
    /// or a hazard per collider. With a <paramref name="pose"/> the frame moves: its bodies are
    /// AnimatableBody2D, and every node is posed by the motion each tick (§7).</summary>
    private static void BuildColliders(Ctx ctx, string name, IReadOnlyList<SampledCollider> colliders,
        ObjectFrame frame, Func<double, ObjectFrame> pose)
    {
        Node2D physics = ctx.Physics, hazards = ctx.Hazards;
        bool softOnly = ctx.SoftOnly;
        MapObjectBuild result = ctx.Result;
        string logTag = ctx.LogTag;
        MapObjectMotion motion = ctx.Motion;
        StaticBody2D solid = null, oneWay = null;
        int softs = 0, hazardsBuilt = 0;   // several volumes of one frame get names of their own
        Vector2 origin = ObjectCollision.ToVector(frame.Origin);
        float rotation = Mathf.DegToRad(frame.RotDeg);

        foreach (SampledCollider world in colliders)
        {
            SampledCollider local = frame.Flip ? world.Flipped() : world;   // mirrored in its own frame
            if (softOnly && local.Role != ColliderRoles.Soft) continue;
            List<MapCollisionSpec> specs = ObjectCollision.Specs(local);
            if (specs.Count == 0) continue;

            // §6: a screen hides whoever's centre is in it; a soft crown tagged skyCover hides from gulls.
            if (local.Role == ColliderRoles.Screen || (local.Role == ColliderRoles.Soft && local.HasTag("skyCover")))
            {
                var zone = new MapHidingZone
                {
                    Position = origin, Rotation = rotation, SkyOnly = local.Role != ColliderRoles.Screen,
                    Polygon = ObjectCollision.ToVectors(local.Outline()),
                };
                Name(zone, name, local.Role == ColliderRoles.Screen ? "screen" : "skycover");
                physics.AddChild(zone);
                if (pose != null) motion.Add(zone, pose, mirror: false);
                result.HidingZones++;
                if (ctx.CollectingRoot) ctx.RootBuilt.Add((frame.Apply(world), zone));
            }

            switch (local.Role)
            {
                case ColliderRoles.Solid:
                    solid ??= Body(physics, name, "solid", origin, rotation, Units.LayerGround, result, pose, motion);
                    AddShapes(solid, specs, oneWay: false, local, ctx.CollectingRoot ? ctx.RootShapes : null, frame.Apply(world));
                    result.ShapeCount += specs.Count;
                    if (ctx.CollectingRoot) ctx.RootBuilt.Add((frame.Apply(world), solid));
                    break;
                case ColliderRoles.OneWay:
                    if (oneWay == null)
                    {
                        oneWay = Body(physics, name, "oneway", origin, rotation, Units.LayerPlatform, result, pose, motion);
                        MapDrawRank.Stamp(oneWay, ctx.Rank);   // §7a: a one-way takes part in the overlap rule
                    }
                    AddShapes(oneWay, specs, oneWay: true, local, ctx.CollectingRoot ? ctx.RootShapes : null, frame.Apply(world));
                    result.ShapeCount += specs.Count;
                    if (ctx.CollectingRoot) ctx.RootBuilt.Add((frame.Apply(world), oneWay));
                    break;
                case ColliderRoles.Trigger:
                    if (ctx.CollectingRoot) ctx.RootBuilt.Add((frame.Apply(world), null));   // a behaviour's own target
                    break;
                case ColliderRoles.Soft:
                {
                    SoftVolume volume = MapCollision.CreateSoftVolume(ObjectKindRegistry.TuningOf(local.Source), frame.Flip,
                        origin, specs, logTag);
                    if (volume == null) break;
                    Name(volume, name, "soft" + softs++);
                    volume.Rotation = rotation;
                    Tag(volume, local);
                    MapDrawRank.Stamp(volume, ctx.Rank);   // §7a: a volume takes part in the overlap rule
                    physics.AddChild(volume);
                    if (ctx.CollectingRoot) ctx.RootBuilt.Add((frame.Apply(world), volume));
                    if (pose != null)
                    {
                        motion.Add(volume, pose, mirror: false);
                        volume.MotionCarry = p => motion.VelocityAt(pose, p);   // what's inside rides along
                        volume.MotionCarrier = pose;   // §7a: the volumes of one frame carry a body once
                    }
                    result.ShapeCount += specs.Count;
                    result.BodyCount++;
                    break;
                }
                case ColliderRoles.Hazard:
                {
                    if (hazards == null) break;
                    Hazard hazard = CreateHazard(local, specs, origin, rotation, logTag);
                    if (hazard == null) break;
                    Name(hazard, name, "hazard" + hazardsBuilt++);
                    hazards.AddChild(hazard);
                    if (pose != null)
                    {
                        // A hazard's node sits at the centre of its shapes: pose that point.
                        Vector2 centre = MapCollision.BoundsOf(specs).GetCenter();
                        var c = new MapPoint(centre.X, centre.Y);
                        motion.Add(hazard, t => pose(t).Then(new ObjectFrame(c, 0f, false)), mirror: false);
                    }
                    result.ShapeCount += specs.Count;
                    result.BodyCount++;
                    break;
                }
            }
        }
    }

    private static StaticBody2D Body(Node2D parent, string owner, string role, Vector2 origin, float rotation, int layer,
        MapObjectBuild result, Func<double, ObjectFrame> pose, MapObjectMotion motion)
    {
        // A moving collider is an AnimatableBody2D synced to physics: what stands on it rides it.
        StaticBody2D body = pose != null
            ? new AnimatableBody2D { SyncToPhysics = true }
            : new StaticBody2D();
        body.Position = origin;
        body.Rotation = rotation;
        body.CollisionMask = 0;
        Name(body, owner, role);
        body.SetCollisionLayerValue(layer, true);
        parent.AddChild(body);
        if (pose != null) motion.Add(body, pose, mirror: false);
        result.BodyCount++;
        return body;
    }

    private static void AddShapes(StaticBody2D body, List<MapCollisionSpec> specs, bool oneWay, SampledCollider source,
        List<(SampledCollider, CollisionShape2D)> record = null, SampledCollider recordAs = null)
    {
        foreach (MapCollisionSpec spec in specs)
        {
            var shape = new CollisionShape2D { Shape = spec.Shape, Position = spec.Position, OneWayCollision = oneWay };
            Tag(shape, source);
            body.AddChild(shape);
            record?.Add((recordAs ?? source, shape));
        }
    }

    /// <summary>The meta key naming the object (and part: `o7/sails`) a built node belongs to.</summary>
    public const string ObjectMeta = "map_object";

    /// <summary>Names a built node after its object and role (node names cannot hold '/' or ':')
    /// and records the owner in <see cref="ObjectMeta"/>.</summary>
    private static void Name(Node node, string owner, string role)
    {
        node.Name = (owner + "_" + role).Replace('/', '_').Replace(':', '_').Replace('.', '_');
        node.SetMeta(ObjectMeta, owner);
    }

    /// <summary>Collider tags travel on the built node (`map_tags`), for behaviours and probes.</summary>
    private static void Tag(Node node, SampledCollider source)
    {
        if (source.Tags.Count == 0) return;
        node.SetMeta("map_tags", string.Join(",", source.Tags));
    }

    private static Hazard CreateHazard(SampledCollider c, List<MapCollisionSpec> specs, Vector2 origin, float rotation, string logTag)
    {
        string scenePath = c.Source?.Scene;
        PackedScene scene = string.IsNullOrWhiteSpace(scenePath) ? null : ResourceLoader.Load<PackedScene>(scenePath);
        if (scene == null)
        {
            GD.PushWarning($"[{logTag}] hazard collider names no loadable scene ('{scenePath}').");
            return null;
        }
        Node instance = scene.Instantiate();
        if (instance is not Hazard hazard)
        {
            GD.PushWarning($"[{logTag}] '{scenePath}' is not a stationary Hazard; skipped.");
            instance.Free();
            return null;
        }
        Rect2 bounds = MapCollision.BoundsOf(specs);
        var shapes = new List<Shape2D>(specs.Count);
        var positions = new List<Vector2>(specs.Count);
        foreach (MapCollisionSpec spec in specs)
        {
            shapes.Add(spec.Shape);
            positions.Add(spec.Position - bounds.GetCenter());
        }
        // The hazard's own frame is centred on its shapes (MapHazardFactory's rule): a convex piece
        // keeps its points, so its node moves by the centre instead.
        hazard.ConfigureRuntimeCollision(shapes, positions, new Rect2(-bounds.Size * 0.5f, bounds.Size));
        hazard.Position = origin + bounds.GetCenter().Rotated(rotation);
        hazard.Rotation = rotation;
        return hazard;
    }

    private static void AddMarker(PlacedObject o, ObjectKind kind, Dictionary<string, PlacedObject> index, MapObjectBuild result,
        Node2D physics, MapObjectMotion motion)
    {
        MapPoint p = ObjectPlacement.MarkerPoint(o, kind, index);
        var point = new Vector2(p.X, p.Y);
        Node2D anchor = null;
        if (motion != null && (kind.Marker == ObjectMarkers.Goal || kind.Marker == ObjectMarkers.Perch))
        {
            // A goal on a moving part: a node at its point, posed with it, for a mission to ride.
            anchor = new Node2D { Position = point };
            Name(anchor, o.Id, "anchor");
            physics.AddChild(anchor);
            PlacedObject marker = o;
            motion.Add(anchor, t => new ObjectFrame(ObjectPlacement.MarkerPoint(marker, kind, index, t), 0f, false), mirror: false);
        }
        switch (kind.Marker)
        {
            case ObjectMarkers.Spawn: result.CharacterSpawns.Add(point); break;
            case ObjectMarkers.Respawn: result.RespawnSpawns.Add(point); break;
            case ObjectMarkers.Nest:
                // The row a foe-spawn rule compares against: the anchor row a 2 × 2 nest tile with
                // this point would have (TilePlacement.Marker run backwards).
                int row = Mathf.FloorToInt(p.Y / MapGrid.PixelsPerCell) - 1;
                result.EnemySpawns.Add(new CombatMapSpawnPoint(point, row, NestFoe(o)));
                break;
            case ObjectMarkers.Goal:
                result.LevelGoalSpawns.Add(point);
                result.LevelGoalFor.Add(GoalModes(o));
                result.LevelGoalAnchors.Add(anchor);
                break;
            case ObjectMarkers.Basin: break;     // read by MapLiquids, before the objects
            case ObjectMarkers.Perch:
                result.LevelGoalSpawns.Add(point);
                result.LevelGoalFor.Add(new[] { CombatMapGoals.Boss });
                result.LevelGoalAnchors.Add(anchor);
                break;
        }
    }

    private static string NestFoe(PlacedObject o)
    {
        string foe = o.Prop(ObjectMarkers.PropFoe)?.Trim().ToLowerInvariant();
        return string.IsNullOrEmpty(foe) ? null : foe;
    }

    private static string[] GoalModes(PlacedObject o)
    {
        string raw = o.Prop(ObjectMarkers.PropFor);
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var modes = new List<string>();
        foreach (string part in raw.Split(','))
        {
            string goal = part.Trim().ToLowerInvariant();
            if (goal.Length > 0) modes.Add(goal);
        }
        return modes.Count == 0 ? null : modes.ToArray();
    }

    /// <summary>§9 — invisible solid walls just outside the west and east edges, from well above the
    /// map's top to its bottom. The bottom stays as authored.</summary>
    public static void BuildBounds(MapDocument document, Node2D physics, MapObjectBuild result)
    {
        MapLayerData field = MapDocumentQueries.Battlefield(document);
        if (field == null) return;
        float width = field.GridW * MapGrid.PixelsPerCell, height = field.GridH * MapGrid.PixelsPerCell;
        float thick = MapBounds.WallThicknessPx, above = MapBounds.WallAboveTopPx;
        var size = new Vector2(thick, height + above);
        foreach ((string name, float x) in new[] { ("BoundsWest", -thick * 0.5f), ("BoundsEast", width + thick * 0.5f) })
        {
            var body = new StaticBody2D { Name = name, CollisionMask = 0 };
            body.SetCollisionLayerValue(Units.LayerGround, true);
            body.AddChild(new CollisionShape2D
            {
                Shape = new RectangleShape2D { Size = size },
                Position = new Vector2(x, (height - above) * 0.5f),
            });
            physics.AddChild(body);
            result.BodyCount++;
            result.ShapeCount++;
        }
    }
}
