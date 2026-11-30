namespace Fableland.MapCreation.Data;

using System.Collections.Generic;

/// <summary>
/// Small read-only questions about a <see cref="MapDocument"/> that several callers ask
/// (the browser's cards, the thumbnail renderer, the content check), kept in one place so
/// they cannot answer differently. Pure C# — no Godot.
/// </summary>
public static class MapDocumentQueries
{
    /// <summary>The battlefield layer, or null. (`MapJson.Load` always injects one.)</summary>
    public static MapLayerData Battlefield(MapDocument doc)
    {
        if (doc?.Layers == null) return null;
        foreach (MapLayerData layer in doc.Layers)
            if (layer != null && layer.Role == MapLayerData.RoleBattlefield) return layer;
        return null;
    }

    /// <summary>Cell of the first Character Spawn on the battlefield, if any.</summary>
    public static bool TryGetCharacterSpawnCell(MapDocument doc, out int x, out int y)
    {
        x = y = 0;
        if (!TryGetCharacterSpawn(doc, out PlacedTile tile, out _)) return false;
        x = tile.X;
        y = tile.Y;
        return true;
    }

    /// <summary>Where the entering character is placed, in battlefield pixels: the first
    /// Character Spawn's marker point (<see cref="TilePlacement.Marker"/>), nudge included.
    /// It is also the parallax anchor, so the Playtest, the arena and the map cards must
    /// all read it from here.</summary>
    public static bool TryGetCharacterSpawnPoint(MapDocument doc, out float x, out float y)
    {
        x = y = 0f;
        if (TryGetCharacterSpawn(doc, out PlacedTile tile, out TileDef def))
        {
            (x, y) = TilePlacement.Marker(tile, def);
            return true;
        }
        // A format-4 map's spawn may be a marker object (MapObjects.gdd §5).
        MapLayerData field = Battlefield(doc);
        if (field?.Objects == null) return false;
        Dictionary<string, PlacedObject> index = ObjectPlacement.Index(field);
        foreach (PlacedObject o in field.Objects)
        {
            if (o == null || !ObjectKindRegistry.TryGet(o.Kind, out ObjectKind kind) || kind.Marker != ObjectMarkers.Spawn) continue;
            MapPoint p = ObjectPlacement.MarkerPoint(o, kind, index);
            (x, y) = (p.X, p.Y);
            return true;
        }
        return false;
    }

    /// <summary>How many objects on a layer are markers of <paramref name="marker"/>.</summary>
    public static int MarkerObjects(MapLayerData layer, string marker)
    {
        int n = 0;
        if (layer?.Objects == null) return 0;
        foreach (PlacedObject o in layer.Objects)
            if (o != null && ObjectKindRegistry.TryGet(o.Kind, out ObjectKind kind) && kind.Marker == marker) n++;
        return n;
    }

    /// <summary>Objects on a layer with something to stand on (a solid or one-way collider).</summary>
    public static int StandableObjects(MapLayerData layer)
    {
        int n = 0;
        if (layer?.Objects == null) return 0;
        foreach (PlacedObject o in layer.Objects)
        {
            if (o == null || !ObjectKindRegistry.TryGet(o.Kind, out ObjectKind kind)) continue;
            foreach (SampledCollider c in ObjectPlacement.LocalColliders(o, kind))
                if (ColliderRoles.IsStandable(c.Role)) { n++; break; }
        }
        return n;
    }

    private static bool TryGetCharacterSpawn(MapDocument doc, out PlacedTile spawn, out TileDef spawnDef)
    {
        spawn = null;
        spawnDef = null;
        MapLayerData field = Battlefield(doc);
        if (field?.Tiles == null) return false;
        foreach (PlacedTile tile in field.Tiles)
        {
            if (tile == null || !TileRegistry.TryGet(tile.DefId, out TileDef def) ||
                def.Category != TileCategory.Character) continue;
            spawn = tile;
            spawnDef = def;
            return true;
        }
        return false;
    }

    /// <summary>The y (px) of the map's main floor: the row most ground columns top out on (rows 0–1
    /// are side walls, not floor); <paramref name="fallback"/> when the battlefield has no ground
    /// tile. Read from the document, so it is known before physics runs (the arena, map events).</summary>
    public static float MainFloorY(MapDocument document, float fallback)
    {
        MapLayerData battlefield = Battlefield(document);
        if (battlefield?.Tiles == null) return fallback;
        var top = new Dictionary<int, int>();
        foreach (PlacedTile tile in battlefield.Tiles)
        {
            if (tile?.DefId == null || !tile.DefId.StartsWith("ground.", System.StringComparison.Ordinal)) continue;
            top[tile.X] = top.TryGetValue(tile.X, out int y) ? System.Math.Min(y, tile.Y) : tile.Y;
        }
        var votes = new Dictionary<int, int>();
        foreach (int row in top.Values)
            if (row > 1) votes[row] = votes.TryGetValue(row, out int n) ? n + 1 : 1;
        int best = -1, bestVotes = 0;
        foreach (var vote in votes)
            if (vote.Value > bestVotes || (vote.Value == bestVotes && vote.Key > best)) { best = vote.Key; bestVotes = vote.Value; }
        return best < 0 ? fallback : best * MapGrid.PixelsPerCell;
    }

    /// <summary>Total placed tiles across every layer.</summary>
    public static int TileCount(MapDocument doc)
    {
        int count = 0;
        if (doc?.Layers == null) return 0;
        foreach (MapLayerData layer in doc.Layers)
            if (layer?.Tiles != null) count += layer.Tiles.Count;
        return count;
    }

    /// <summary>Total placed objects across every layer.</summary>
    public static int ObjectCount(MapDocument doc)
    {
        int count = 0;
        if (doc?.Layers == null) return 0;
        foreach (MapLayerData layer in doc.Layers)
            if (layer?.Objects != null) count += layer.Objects.Count;
        return count;
    }
}

/// <summary>
/// Is this map ready to be fought on? The one definition of "finished" (MapCreation.gdd
/// §7.8): the browser hides maps that are not, its clean-up archives them, and the headless
/// content check fails a built-in map that is not. Reasons are short phrases meant to be read
/// on a card ("no character spawn"). An empty list means ready.
///
/// It checks what a fight cannot do without, and nothing about quality: something to stand
/// on, where the player starts, where foes come from, and — for every goal except Slaughter,
/// which has no use for one — a Level Goal marker (§9).
/// </summary>
public static class MapReadiness
{
    public static List<string> Problems(MapDocument doc)
    {
        var problems = new List<string>();
        MapLayerData field = MapDocumentQueries.Battlefield(doc);
        if (field == null)
        {
            problems.Add("no battlefield");
            return problems;
        }

        int total = 0, ground = 0, spawns = 0, nests = 0, goals = 0;
        if (field.Tiles != null)
        {
            foreach (PlacedTile tile in field.Tiles)
            {
                if (tile == null || !TileRegistry.TryGet(tile.DefId, out TileDef def)) continue;
                total++;
                switch (def.Category)
                {
                    case TileCategory.Ground: ground++; break;
                    case TileCategory.Character: spawns++; break;
                    case TileCategory.EnemySpawn: nests++; break;
                    case TileCategory.LevelGoal: goals++; break;
                }
            }
        }

        // MapObjects.gdd §5: marker objects count as markers, and objects you can stand on as ground.
        if (field.Objects != null)
        {
            total += field.Objects.Count;
            ground += MapDocumentQueries.StandableObjects(field);
            spawns += MapDocumentQueries.MarkerObjects(field, ObjectMarkers.Spawn);
            nests += MapDocumentQueries.MarkerObjects(field, ObjectMarkers.Nest);
            goals += MapDocumentQueries.MarkerObjects(field, ObjectMarkers.Goal) + MapDocumentQueries.MarkerObjects(field, ObjectMarkers.Perch);
        }

        if (total == 0)
        {
            problems.Add("empty");
            return problems;
        }
        if (ground == 0) problems.Add("no ground");
        if (spawns == 0) problems.Add("no character spawn");
        else if (spawns > 1) problems.Add("more than one character spawn");
        if (nests == 0) problems.Add("no enemy spawn");

        bool wantsGoalMarker = doc.Goals == null || doc.Goals.Count == 0 ||
            doc.Goals.Exists(goal => goal != CombatMapGoals.Slaughter);
        if (wantsGoalMarker && goals == 0) problems.Add("no level goal marker");
        return problems;
    }

    public static bool IsReady(MapDocument doc) => Problems(doc).Count == 0;

    /// <summary>Structural guard over the cases the browser relies on.</summary>
    public static List<string> SelfTest()
    {
        var failures = new List<string>();
        void Check(bool ok, string what) { if (!ok) failures.Add("MapReadiness mismatch: " + what); }

        var empty = MapDocument.CreateNew("empty");
        Check(Problems(empty).Contains("empty"), "a new map is empty");

        var pieces = MapDocument.CreateNew("pieces");
        MapLayerData field = MapDocumentQueries.Battlefield(pieces);
        field.Tiles.Add(new PlacedTile { DefId = "ground.stone", X = 0, Y = 10 });
        List<string> found = Problems(pieces);
        Check(found.Contains("no character spawn") && found.Contains("no enemy spawn") &&
              found.Contains("no level goal marker") && !found.Contains("no ground"),
            "ground only: missing spawn, nest and goal");

        field.Tiles.Add(new PlacedTile { DefId = "spawn.character", X = 1, Y = 9 });
        field.Tiles.Add(new PlacedTile { DefId = "spawn.enemy", X = 5, Y = 9 });
        Check(Problems(pieces).Count == 1 && Problems(pieces)[0] == "no level goal marker",
            "claim map without a goal marker");

        pieces.Goals = new List<string> { CombatMapGoals.Slaughter };
        Check(IsReady(pieces), "a slaughter-only map needs no goal marker");

        pieces.Goals = new List<string> { CombatMapGoals.Claim };
        field.Tiles.Add(new PlacedTile { DefId = "goal.level", X = 3, Y = 9 });
        Check(IsReady(pieces), "ground + spawn + nest + goal is ready");
        Check(MapDocumentQueries.TryGetCharacterSpawnCell(pieces, out int sx, out int sy) && sx == 1 && sy == 9,
            "character spawn cell");
        return failures;
    }
}
