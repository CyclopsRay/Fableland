namespace Fableland.MapCreation.Runtime;

using System.Collections.Generic;
using Godot;
using Fableland.Map;
using Fableland.MapCreation.Data;

/// <summary>
/// Builds an authored MapDocument into a live combat scene. This is intentionally an
/// orchestration adapter: map data stays Godot-free, while the builder owns presentation,
/// collision, and the marker lists consumed by GameManager/FoeSpawner/missions.
///
/// Artwork, collision shapes and hazards come from the builders shared with the editor
/// Playtest (<see cref="MapVisualBuilder"/>, <see cref="MapCollision"/>,
/// <see cref="MapHazardFactory"/>), so a map plays in a run exactly as it played from the
/// editor's Play button.
/// </summary>
public static class CombatMapRuntime
{
    private const string LogTag = "CombatMapRuntime";

    /// <param name="fight">What the fight tells the map: the foe level its obstacles have and a stream
    /// for them (KingdomOfHorror.gdd §5.1). Null outside a fight: level 1, streams named by the objects.</param>
    public static CombatMapBuild Build(MapDocument document, Node2D world, Node2D hazards, MapFight fight = null)
    {
        var result = new CombatMapBuild();
        if (document?.Layers == null || world == null) return result;

        var visuals = new Node2D { Name = "AuthoredMapVisuals" };
        var physics = new Node2D { Name = "AuthoredMapPhysics" };
        world.AddChild(visuals);
        world.AddChild(physics);
        // MapObjects.gdd §7: one clock for everything that moves; GameManager starts it when the
        // countdown ends.
        result.Motion = new MapObjectMotion();
        world.AddChild(result.Motion);

        result.ParallaxLayers.AddRange(MapVisualBuilder.Build(document, visuals, LogTag, result.Motion));

        for (int layerIndex = 0; layerIndex < document.Layers.Count; layerIndex++)
        {
            MapLayerData layer = document.Layers[layerIndex];
            // Map combat markers and physics live only on the Battlefield.
            if (layer == null || layer.Role != MapLayerData.RoleBattlefield) continue;

            result.WidthPx = layer.GridW * MapGrid.PixelsPerCell;
            result.HeightPx = layer.GridH * MapGrid.PixelsPerCell;
            if (layer.Tiles == null) continue;

            for (int tileIndex = 0; tileIndex < layer.Tiles.Count; tileIndex++)
            {
                PlacedTile tile = layer.Tiles[tileIndex];
                if (tile == null || !TileRegistry.TryGet(tile.DefId, out TileDef def) || def.Category == TileCategory.Rule)
                    continue;   // unknown ids were already reported by the visual pass
                // MapObjects.gdd §7a: where its picture stands, for the overlap rule (one-ways and volumes take part)
                long rank = MapDrawRank.OfTile(layer, layerIndex, tileIndex);

                // Anchor cell plus sub-cell nudge (GDD §2.3) — the same origin the art uses,
                // so a nudged platform is stood on exactly where it is drawn.
                (float originX, float originY) = TilePlacement.Origin(tile, def);
                (float markerX, float markerY) = TilePlacement.Marker(tile, def);
                Vector2 origin = new(originX, originY);
                Vector2 marker = new(markerX, markerY);

                switch (def.Category)
                {
                    case TileCategory.Character:
                        result.CharacterSpawns.Add(marker);
                        break;
                    case TileCategory.Respawn:
                        result.RespawnSpawns.Add(marker);
                        break;
                    case TileCategory.EnemySpawn:
                        // The spawn-rule row is the anchor row: a nudge moves the point, not
                        // which authored row the nest belongs to.
                        result.EnemySpawns.Add(new CombatMapSpawnPoint(marker, tile.Y));
                        break;
                    case TileCategory.LevelGoal:
                        result.LevelGoalSpawns.Add(marker);
                        break;
                    case TileCategory.Ground:
                        CreateStaticCollider(physics, "Ground", origin, MapCollision.BuildSpecs(def, tile.FlipX), Units.LayerGround, false);
                        break;
                    case TileCategory.Platform:
                        MapDrawRank.Stamp(CreateStaticCollider(physics, "Platform", origin, MapCollision.BuildSpecs(def, tile.FlipX), Units.LayerPlatform, true), rank);
                        break;
                    case TileCategory.SoftVolume:
                        SoftVolume volume = MapCollision.CreateSoftVolume(def, tile.FlipX, origin,
                            MapCollision.BuildSpecs(def, tile.FlipX), LogTag);
                        MapDrawRank.Stamp(volume, rank);
                        if (volume != null) physics.AddChild(volume);
                        break;
                    // Hazards are planned per layer below so touching pool tiles can merge.
                }
            }

            if (hazards == null) continue;
            foreach (MapHazardPlacement placement in MapHazardFactory.Plan(layer.Tiles))
            {
                // An event-trigger tile (the tsunami's, Gameplay.gdd §A.6.1) is a trigger for the arena's storm, built
                // as the Playtest builds it; it joins the arena's environment by itself.
                if (MapHazardFactory.IsEventTrigger(placement.Def))
                {
                    TsunamiTrigger trigger = TsunamiTriggers.ForTile(placement, document, result.WidthPx, result.HeightPx, LogTag);
                    if (trigger != null) hazards.AddChild(trigger);
                    continue;
                }
                Hazard hazard = MapHazardFactory.Create(placement, LogTag);
                if (hazard != null) hazards.AddChild(hazard);
            }
        }

        // A non-looping Farview layer with Collision on contributes its SoftVolumes as
        // fixed-world colliders at their authored cells (GDD §3): a sea that fills the map
        // behind the battlefield, a bank of cloud you can enter. The editor Playtest has always
        // built these; until v0.10.9 the arena did not, so they worked under ▶ Play and
        // vanished in a real run.
        for (int layerIndex = 0; layerIndex < document.Layers.Count; layerIndex++)
        {
            MapLayerData layer = document.Layers[layerIndex];
            if (layer?.Tiles == null || layer.Role != MapLayerData.RoleFarview || !layer.Collision || layer.Loop) continue;
            for (int tileIndex = 0; tileIndex < layer.Tiles.Count; tileIndex++)
            {
                PlacedTile tile = layer.Tiles[tileIndex];
                if (tile == null || !TileRegistry.TryGet(tile.DefId, out TileDef def) ||
                    def.Category != TileCategory.SoftVolume) continue;
                (float farX, float farY) = TilePlacement.Origin(tile, def);
                SoftVolume volume = MapCollision.CreateSoftVolume(def, tile.FlipX, new Vector2(farX, farY),
                    MapCollision.BuildSpecs(def, tile.FlipX), LogTag);
                MapDrawRank.Stamp(volume, MapDrawRank.OfTile(layer, layerIndex, tileIndex));
                if (volume != null) physics.AddChild(volume);
            }
        }

        // Objects (MapObjects.gdd §5) and the map's bounds (§9): the same pass the Playtest runs.
        MapObjectBuild objects = MapObjectPhysics.Build(document, physics, hazards, LogTag, result.Motion, fight);
        result.CharacterSpawns.AddRange(objects.CharacterSpawns);
        result.RespawnSpawns.AddRange(objects.RespawnSpawns);
        result.EnemySpawns.AddRange(objects.EnemySpawns);
        for (int i = 0; i < result.LevelGoalSpawns.Count; i++) { result.LevelGoalFor.Add(null); result.LevelGoalAnchors.Add(null); }   // tile goals serve every goal, and stay put
        result.LevelGoalSpawns.AddRange(objects.LevelGoalSpawns);
        result.LevelGoalFor.AddRange(objects.LevelGoalFor);
        result.LevelGoalAnchors.AddRange(objects.LevelGoalAnchors);
        result.ObjectShapeCount = objects.ShapeCount;
        result.ObjectBodyCount = objects.BodyCount;

        if (result.WidthPx <= 0f) result.WidthPx = MapGrid.PixelsPerCell * MapLayerData.DefaultGridWidth;
        if (result.HeightPx <= 0f) result.HeightPx = MapGrid.PixelsPerCell * MapLayerData.DefaultGridHeight;
        return result;
    }

    private static StaticBody2D CreateStaticCollider(Node2D parent, string name, Vector2 origin,
        IReadOnlyList<MapCollisionSpec> specs, int layer, bool oneWay)
    {
        if (specs.Count == 0) return null;
        var body = new StaticBody2D { Name = name, Position = origin, CollisionMask = 0 };
        body.SetCollisionLayerValue(layer, true);
        parent.AddChild(body);
        foreach (MapCollisionSpec spec in specs)
            body.AddChild(new CollisionShape2D { Shape = spec.Shape, Position = spec.Position, OneWayCollision = oneWay });
        return body;
    }
}

/// <summary>Runtime outputs of an authored combat-map build. Marker lists are in world pixels.</summary>
public sealed class CombatMapBuild
{
    public float WidthPx;
    public float HeightPx;
    public readonly List<Vector2> CharacterSpawns = new();
    public readonly List<Vector2> RespawnSpawns = new();
    public readonly List<CombatMapSpawnPoint> EnemySpawns = new();
    public readonly List<Vector2> LevelGoalSpawns = new();

    /// <summary>Parallel to <see cref="LevelGoalSpawns"/>: the map goals a point serves (a goal
    /// object's `for`, a perch's `boss`), or null for every goal (every tile goal marker).</summary>
    public readonly List<string[]> LevelGoalFor = new();

    /// <summary>Parallel to <see cref="LevelGoalSpawns"/>: the node a goal on a moving part rides
    /// (MapObjects.gdd §7), or null.</summary>
    public readonly List<Node2D> LevelGoalAnchors = new();

    /// <summary>Moves the map's moving pieces from the fight clock (MapObjects.gdd §7). Started by
    /// the arena at the countdown's end.</summary>
    public MapObjectMotion Motion;

    /// <summary>The anchor of the goal point at <paramref name="point"/>, if that goal rides a moving part.</summary>
    public Node2D LevelGoalAnchorAt(Vector2 point)
    {
        for (int i = 0; i < LevelGoalSpawns.Count && i < LevelGoalAnchors.Count; i++)
            if (LevelGoalAnchors[i] != null && LevelGoalSpawns[i].DistanceTo(point) < 0.5f) return LevelGoalAnchors[i];
        return null;
    }

    /// <summary>Shapes and bodies the map's objects and bounds built (MapObjects.gdd §14 budgets).</summary>
    public int ObjectShapeCount;
    public int ObjectBodyCount;

    /// <summary>The goal points a mission's map goal (claim, protect, destroy, boss) may use: the
    /// points that name it or name nothing. If none do, every point (a map is never left without).</summary>
    public List<Vector2> LevelGoalsFor(string goal)
    {
        var points = new List<Vector2>();
        for (int i = 0; i < LevelGoalSpawns.Count; i++)
        {
            string[] modes = i < LevelGoalFor.Count ? LevelGoalFor[i] : null;
            if (modes == null || System.Array.IndexOf(modes, goal) >= 0) points.Add(LevelGoalSpawns[i]);
        }
        return points.Count > 0 ? points : new List<Vector2>(LevelGoalSpawns);
    }

    /// <summary>The goal points a mission that puts out several things at once may spill onto when its own
    /// (<see cref="LevelGoalsFor"/>) are all held (MapCreation.gdd §9, "Where a goal may stand"): the map's other
    /// still points - never a boss's perch, never a point riding a moving part, never one of its own.</summary>
    public List<Vector2> SpareGoalPoints(string goal)
    {
        List<Vector2> own = LevelGoalsFor(goal);
        var spare = new List<Vector2>();
        for (int i = 0; i < LevelGoalSpawns.Count; i++)
        {
            string[] modes = i < LevelGoalFor.Count ? LevelGoalFor[i] : null;
            if (i < LevelGoalAnchors.Count && LevelGoalAnchors[i] != null) continue;
            if (modes != null && modes.Length == 1 && modes[0] == CombatMapGoals.Boss) continue;
            Vector2 p = LevelGoalSpawns[i];
            if (own.Exists(o => o.DistanceTo(p) < 0.5f) || spare.Exists(s => s.DistanceTo(p) < 0.5f)) continue;
            spare.Add(p);
        }
        return spare;
    }

    /// <summary>One more point for a mission that puts out several things at once (MapCreation.gdd §9): one of its
    /// own points that nothing in <paramref name="taken"/> holds; when every one is held, one of the
    /// <see cref="SpareGoalPoints"/>; only when every point is held, any of its own (a second on one point). One draw
    /// from <paramref name="rng"/>. Null when the map has no goal point at all.</summary>
    public Vector2? FreeGoalPoint(string goal, DetRandom rng, IReadOnlyCollection<Vector2> taken)
    {
        List<Vector2> own = LevelGoalsFor(goal);
        if (own.Count == 0) return null;
        List<Vector2> free = Unheld(own, taken);
        if (free.Count == 0) free = Unheld(SpareGoalPoints(goal), taken);
        if (free.Count == 0) free = own;
        return free[rng.Range(0, free.Count - 1)];
    }

    private static List<Vector2> Unheld(List<Vector2> points, IReadOnlyCollection<Vector2> taken)
    {
        if (taken == null || taken.Count == 0) return points;
        return points.FindAll(p =>
        {
            foreach (Vector2 t in taken)
                if (t.DistanceTo(p) < 0.5f) return false;
            return true;
        });
    }

    /// <summary>The map's art layers, back to front. Call <see cref="AnchorParallax"/> once
    /// the entering character has been placed.</summary>
    public readonly List<MapParallaxLayer> ParallaxLayers = new();

    /// <summary>Fixes the world point where authored tile positions are visually exact —
    /// the character spawn — for every layer (MapCreation.gdd §1 "Playtest parallax anchor";
    /// the same rule now holds in a real run).</summary>
    public void AnchorParallax(Vector2 anchorWorld)
    {
        foreach (MapParallaxLayer layer in ParallaxLayers) layer.SetAnchor(anchorWorld);
    }
}

/// <summary>An enemy marker carries both its physical position and authored grid row for
/// map-level spawn eligibility rules.</summary>
public readonly struct CombatMapSpawnPoint
{
    public readonly Vector2 Position;
    public readonly int CellY;

    /// <summary>The one foe type this nest serves (`crab`, `gull`), or null for any — a nest
    /// object's `foe` prop (MapObjects.gdd §5). Tile nests serve any.</summary>
    public readonly string Foe;

    public CombatMapSpawnPoint(Vector2 position, int cellY, string foe = null) { Position = position; CellY = cellY; Foe = foe; }
}
