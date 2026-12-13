using System;
using System.Collections.Generic;
using Godot;
using Fableland.Data;
using Fableland.Run;
using Fableland.MapCreation.Data;

namespace Fableland.Map;

/// <summary>Combat cities, map functions, and the zone-6 river hub.</summary>
public enum NodeKind
{
    Combat,
    Boss,
    TransportHub,
    Shelter,
    Event,
    River,
}

/// <summary>The visual and traversal semantics of one map edge.</summary>
public enum MapEdgeKind
{
    Road,
    VoidPassage,
    RealityBridge,
    /// <summary>The way ashore from the ship a run starts on to the city it landed at (NODES §11): walked
    /// like a road, drawn as a ship's lane, and never part of what the generator made.</summary>
    SeaLane,
}

/// <summary>
/// Static definition of one fable world, which supplies one realm's identity per run.
///
/// <see cref="Pool"/> is every world a NEW run can draw its five realms from: the seven worlds
/// whose combat realm is built (tile kit, art, maps — `MapGDD.md` §2). ORDER IS DATA: a seed
/// shuffles this list, so inserting or reordering changes every new seed's realms. A world
/// joins at the end; one that leaves is RETIRED (<see cref="Retired"/>), never deleted.
/// A save records the pool it was generated from (<c>RunState.WorldPool</c>), so changing the
/// pool never moves a run that already exists — as long as every world a save can name still
/// resolves (<see cref="ByAbbr"/>, <see cref="Resolve"/>).
/// </summary>
public sealed class WorldDef
{
    public string Name;
    public string Abbr;
    public Color Color;

    /// <summary>The protagonist whose home this world is (`MapGDD.md` §2, `NODES.gdd` §3.1):
    /// the one a run that starts here starts with, and the one beating this realm's 4-1
    /// recruits — whichever boss kit fights there. Null for a world with no protagonist yet.
    /// Not part of any seed: it changes who joins, never what a map generates.</summary>
    public string HomeProtagonistId;

    /// <summary>For a retired world (<see cref="Retired"/>): the pool world it became part of,
    /// whose maps its fights are dealt (<see cref="DealtAs"/>). Null for a pool world.</summary>
    public string MergedInto;

    public WorldDef(string name, string abbr, Color color, string homeProtagonistId = null)
    {
        Name = name;
        Abbr = abbr;
        Color = color;
        HomeProtagonistId = homeProtagonistId;
    }

    // Homes (v0.12.9): Pomegraknight, PumpKing and Pixolotl from their GDDs and the world
    // table; Cleopastar → Starland and Sifu Pangda → Banboo Maze are PROVISIONAL — the same
    // calls her effects and his sounds already wear (`Feedback.gdd` §8, TBD #37/#38; the
    // presentation's `Medium.HomeOf` must agree, and the recruit check says so).
    public static readonly List<WorldDef> Pool = new()
    {
        new WorldDef("Starland",         "SL", new Color(0.95f, 0.55f, 0.15f), "Cleopastar"),
        // v0.17 — HollowCastle left the pool here: it is the Kingdom of Horror's castle now
        // (`KingdomOfHorror.gdd` §2), and a retired world (Retired, below).
        new WorldDef("VanillaKindom",    "VK", new Color(0.95f, 0.55f, 0.75f), "Pomegraknight"),
        new WorldDef("TheDeserted",      "TD", new Color(0.85f, 0.75f, 0.40f)),
        new WorldDef("Palace of LOOING", "PL", new Color(0.62f, 0.38f, 0.78f)),
        new WorldDef("Banboo Maze",      "BM", new Color(0.20f, 0.48f, 0.28f), "Sifu Pangda"),
        // v0.11.0 — the two worlds whose realms were built in v0.10.9 join the pool. Their
        // colours are the two hues the first six left free (blue is the rivers' and the
        // sea's): the Dark Wood's danger red, and the jade of the Forgotten City's canals.
        new WorldDef("Kingdom of Horror", "KH", new Color(0.78f, 0.20f, 0.24f), "PumpKing"),
        new WorldDef("The Forgotten",     "TF", new Color(0.10f, 0.66f, 0.62f), "Pixolotl"),
    };

    /// <summary>
    /// Worlds no new run draws that a saved run may still hold (`KingdomOfHorror.gdd` §2.4). A
    /// save's map is regrown from the pool it recorded, so a world that leaves the pool stays
    /// known here: its name and colour still draw its realm on that run's map and in the save
    /// book, and its fights are dealt the maps of the world it became part of
    /// (<see cref="MergedInto"/>). Its 4-1 fields the boss table's stand-in, and a retired
    /// world has no protagonist to recruit.
    /// </summary>
    public static readonly List<WorldDef> Retired = new()
    {
        // v0.17: merged into the Kingdom of Horror, whose castle district it is now.
        new WorldDef("HollowCastle", "HC", new Color(0.55f, 0.55f, 0.62f)) { MergedInto = "KH" },
    };

    /// <summary>The protagonist whose home this world is, or null (no such world, or a world
    /// with no protagonist yet — TheDeserted, the Palace of LOOING, the retired HollowCastle,
    /// zone 6).</summary>
    public static string HomeProtagonistOf(string abbr) => ByAbbr(abbr)?.HomeProtagonistId;

    /// <summary>The pool world that is this protagonist's home, or null.</summary>
    public static WorldDef HomeOf(string protagonistId)
    {
        if (string.IsNullOrWhiteSpace(protagonistId)) return null;
        foreach (WorldDef world in Pool)
            if (string.Equals(world.HomeProtagonistId, protagonistId, StringComparison.Ordinal)) return world;
        return null;
    }

    public static readonly Color VoidColor = new(0.05f, 0.05f, 0.07f);

    /// <summary>The pool's abbreviations, in pool order — what a new run records as the
    /// pool it was generated from.</summary>
    public static List<string> PoolAbbrs()
    {
        var abbrs = new List<string>(Pool.Count);
        foreach (WorldDef world in Pool) abbrs.Add(world.Abbr);
        return abbrs;
    }

    /// <summary>The world with this abbreviation (case-insensitive) — a pool world, or a
    /// retired one a saved run may still hold — or null. Where only a world a new run can
    /// draw will do (a new run's home), ask <see cref="InPool"/>.</summary>
    public static WorldDef ByAbbr(string abbr) => InPool(abbr) ?? Find(Retired, abbr);

    /// <summary>The pool world with this abbreviation (case-insensitive), or null: a world a
    /// new run can start in or draw. A retired world is not one.</summary>
    public static WorldDef InPool(string abbr) => Find(Pool, abbr);

    /// <summary>The world whose maps a fight in this world is dealt: the world itself, or, for
    /// a retired world, the one it became part of (`KingdomOfHorror.gdd` §2.4: a saved run's
    /// HollowCastle fights are dealt the Kingdom of Horror's maps by altitude). An unknown
    /// abbreviation comes back as given.</summary>
    public static string DealtAs(string abbr) => ByAbbr(abbr)?.MergedInto ?? abbr;

    private static WorldDef Find(List<WorldDef> worlds, string abbr)
    {
        if (string.IsNullOrWhiteSpace(abbr)) return null;
        foreach (WorldDef world in worlds)
            if (string.Equals(world.Abbr, abbr.Trim(), StringComparison.OrdinalIgnoreCase)) return world;
        return null;
    }

    /// <summary>The worlds these abbreviations name, in the order given — retired ones too, so
    /// a save's recorded pool regrows the map it was made on. Unknown ones are left out (a
    /// save may name a world this build no longer has).</summary>
    public static List<WorldDef> Resolve(IEnumerable<string> abbrs)
    {
        var worlds = new List<WorldDef>();
        if (abbrs == null) return worlds;
        foreach (string abbr in abbrs)
        {
            WorldDef world = ByAbbr(abbr);
            if (world != null && !worlds.Contains(world)) worlds.Add(world);
        }
        return worlds;
    }
}

public sealed class MapNode
{
    public string Id;
    public NodeKind Kind;
    public int WorldIndex;       // 0..4 realm, -1 zone 6
    public string Zone;
    public string LevelTag;
    public int Level;
    public Vector2 Pos;
    public Color Color;
    public bool Devoured;
    public MissionType Mission;
    public string Terrain = CombatMapTerrain.SeaLevel;
    public float Altitude = 0.5f;
    /// <summary>True when this completed outer city can anchor Bridge of Eidolon. LV4 capitals
    /// are always marked; other cities are derived from their field touching a VOID-river bank.</summary>
    public bool IsVoidRiverPeripheral;
    /// <summary>Non-empty only for the transient Eidolon Shelter created at a reality bridge's
    /// midpoint. The id also joins the two bridge legs.</summary>
    public string RealityBridgeId;
    /// <summary>Voronoi-like city field clipped to this realm. The field changes to VOID ground
    /// when its controlling combat city is devoured.</summary>
    public Vector2[] ControlledField = Array.Empty<Vector2>();
    /// <summary>True for the ship a run starts on (NODES §11): a <see cref="NodeKind.Shelter"/> on the sea,
    /// added to the run's map after it is generated (<see cref="MapGraph.AddShip"/>), so no seed moves.</summary>
    public bool IsShip;

    public bool IsCombat => Kind == NodeKind.Combat || Kind == NodeKind.Boss;
}

/// <summary>
/// One river-bounded outer realm. The five polygons collectively read as one island; their gaps
/// are rendered river water, never open sea. The shared height-field parameters are copied into
/// every realm so terrain remains continuous across the island.
/// </summary>
public sealed class WorldLandmass
{
    public int WorldIndex;
    public float CenterAngleDeg;
    public Vector2 MapCenter;
    public Vector2 IslandCenter;
    public Vector2 RadialAxis;
    public Vector2 TangentAxis;
    public float InnerRadius;
    public float OuterRadius;
    public Vector2[] Coast = Array.Empty<Vector2>();
    public Rect2 Bounds;

    public Vector2 HighlandCenter;
    public Vector2 LowlandCenter;
    public float HighlandRadius;
    public float LowlandRadius;
    public float NoisePhase;

    public bool Contains(Vector2 point)
    {
        if (Coast == null || Coast.Length < 3) return false;
        bool inside = false;
        for (int i = 0, j = Coast.Length - 1; i < Coast.Length; j = i++)
        {
            Vector2 a = Coast[i];
            Vector2 b = Coast[j];
            bool straddles = (a.Y > point.Y) != (b.Y > point.Y);
            if (!straddles) continue;
            float atX = (b.X - a.X) * (point.Y - a.Y) / (b.Y - a.Y) + a.X;
            if (point.X < atX) inside = !inside;
        }
        return inside;
    }

    public float AltitudeAt(Vector2 point)
    {
        float highR = Mathf.Max(1f, HighlandRadius);
        float lowR = Mathf.Max(1f, LowlandRadius);
        float high = Mathf.Exp(-HighlandCenter.DistanceSquaredTo(point) / (2f * highR * highR));
        float low = Mathf.Exp(-LowlandCenter.DistanceSquaredTo(point) / (2f * lowR * lowR));
        Vector2 local = point - HighlandCenter;
        float ripple = Mathf.Sin(local.Angle() * 3f + NoisePhase) * 0.045f;
        return Mathf.Clamp(0.47f + high * 0.40f - low * 0.32f + ripple, 0f, 1f);
    }
}

/// <summary>Variable-width water corridor that connects the central VOID to the outer coast.</summary>
public sealed class MapRiver
{
    public int BoundaryIndex;
    public Vector2[] LeftBank = Array.Empty<Vector2>();   // inner → coast
    public Vector2[] RightBank = Array.Empty<Vector2>();  // inner → coast
    public Vector2[] Polygon = Array.Empty<Vector2>();
}

public sealed class MapEdge
{
    public MapNode A;
    public MapNode B;
    public int Level;
    public bool Visible;
    public MapEdgeKind Kind;
    /// <summary>Shared by the two legs of an Eidolon bridge; empty for ordinary roads.</summary>
    public string RealityBridgeId;
    /// <summary>Precomputed legal road route. Reality bridges use a straight two-point route.</summary>
    public Vector2[] Route;

    public MapEdge(MapNode a, MapNode b, int level, bool visible = true,
        MapEdgeKind kind = MapEdgeKind.Road, Vector2[] route = null)
    {
        A = a;
        B = b;
        Level = level;
        Visible = visible;
        Kind = kind;
        Route = route ?? new[] { a.Pos, b.Pos };
    }

    public MapNode Other(MapNode n) => n == A ? B : A;
    public bool Touches(MapNode n) => A == n || B == n;
}

/// <summary>The full seeded map plus the mutable reality bridges created during a run.</summary>
public sealed class MapGraph
{
    public string Seed;
    public List<WorldDef> Worlds = new();
    public List<WorldLandmass> Landmasses = new();
    public Vector2[] IslandCoast = Array.Empty<Vector2>();
    public Vector2[] VoidPentagon = Array.Empty<Vector2>();
    public List<MapRiver> RealmRivers = new();
    public List<MapNode> Nodes = new();
    public List<MapEdge> Edges = new();
    public MapNode StartNode;

    public Vector2 Center;
    public float Zone6Radius;
    public float RiverRadius;
    public float LakeRadius;

    private Dictionary<MapNode, List<MapEdge>> _adj;

    public void BuildAdjacency()
    {
        _adj = new Dictionary<MapNode, List<MapEdge>>();
        foreach (MapNode n in Nodes) _adj[n] = new List<MapEdge>();
        foreach (MapEdge e in Edges) AddToAdjacency(e);
    }

    public void AddEdge(MapEdge edge)
    {
        Edges.Add(edge);
        if (_adj != null) AddToAdjacency(edge);
    }

    private void AddToAdjacency(MapEdge edge)
    {
        if (!_adj.TryGetValue(edge.A, out List<MapEdge> a)) _adj[edge.A] = a = new List<MapEdge>();
        if (!_adj.TryGetValue(edge.B, out List<MapEdge> b)) _adj[edge.B] = b = new List<MapEdge>();
        a.Add(edge);
        b.Add(edge);
    }

    public IEnumerable<MapEdge> EdgesOf(MapNode n)
    {
        if (n == null || _adj == null || !_adj.TryGetValue(n, out List<MapEdge> edges))
            return Array.Empty<MapEdge>();
        return edges;
    }

    // ---- the ship a run starts on (NODES.gdd §11) --------------------------------------------

    /// <summary>The ship a run starts on, or null: the generator makes none, and a run begun before the
    /// ship existed has none. It is the run's own addition to the map, like a bridge of Eidolon: saved
    /// with the run (<c>MapSaveData.Ship</c>) and added again when the map is regrown.</summary>
    public MapNode Ship { get; private set; }

    /// <summary>The city the ship is moored beside; null while it waits at sea.</summary>
    public MapNode ShipLanding { get; private set; }

    /// <summary>The ship's node id in a run that starts in this world.</summary>
    public static string ShipIdOf(string homeAbbr) => $"{homeAbbr}-SHIP";

    /// <summary>Puts the ship out at sea off the home realm (the map's first), joined to nothing: the
    /// player is aboard and has yet to choose where to land. Once per map.</summary>
    public MapNode AddShip()
    {
        if (Ship != null) return Ship;
        if (Worlds.Count == 0 || Landmasses.Count == 0) return null;
        WorldDef home = Worlds[0];
        Ship = new MapNode
        {
            Id = ShipIdOf(home.Abbr), Kind = NodeKind.Shelter, WorldIndex = 0, Zone = home.Abbr,
            LevelTag = "S", Level = MapGenTable.ShipLandingLevel, Pos = ShipAtSea(),
            Color = home.Color.Lightened(0.15f), IsShip = true,
        };
        Nodes.Add(Ship);
        if (_adj != null) _adj[Ship] = new List<MapEdge>();
        return Ship;
    }

    /// <summary>Where the ship waits before it lands: off the middle of the home realm's coast.</summary>
    public Vector2 ShipAtSea()
    {
        Vector2 outward = Landmasses.Count > 0 ? Landmasses[0].RadialAxis : Vector2.Up;
        return Center + outward * (CoastRadiusToward(outward) + MapGenTable.ShipSeaOffset);
    }

    /// <summary>Whether a node is a place the ship may land at: a city of the home realm's lowest level
    /// that the VOID has not taken.</summary>
    public bool IsLandingChoice(MapNode node) =>
        Ship != null && node != null && node.WorldIndex == Ship.WorldIndex && node.IsCombat
        && node.Level == MapGenTable.ShipLandingLevel && !node.Devoured;

    /// <summary>Every place the ship may land at, in the map's own order.</summary>
    public List<MapNode> LandingChoices()
    {
        var choices = new List<MapNode>();
        foreach (MapNode node in Nodes)
            if (IsLandingChoice(node)) choices.Add(node);
        return choices;
    }

    /// <summary>Lands the ship: it moves to its mooring off the coast by <paramref name="city"/> and a lane
    /// joins the two, so the city is one step from the ship. Once; false for a place it may not land at.
    /// <paramref name="restoring"/> (a save being loaded) moors it beside a city the VOID has since taken.</summary>
    public bool MoorShip(MapNode city, bool restoring = false)
    {
        if (Ship == null || ShipLanding != null || city == null) return false;
        bool allowed = restoring
            ? city.WorldIndex == Ship.WorldIndex && city.IsCombat && city.Level == MapGenTable.ShipLandingLevel
            : IsLandingChoice(city);
        if (!allowed) return false;
        Ship.Pos = MooringOf(city);
        ShipLanding = city;
        AddEdge(new MapEdge(Ship, city, city.Level, visible: true, kind: MapEdgeKind.SeaLane,
            route: new[] { Ship.Pos, city.Pos }));
        return true;
    }

    /// <summary>How far the island's coast is from the map's centre in this direction.</summary>
    public float CoastRadiusToward(Vector2 direction)
    {
        int n = IslandCoast?.Length ?? 0;
        if (n < 3 || direction.LengthSquared() < 1e-8f) return MapGenerator.RimRadius;
        // The coast is sampled at even angles from -180°, so the two samples either side are known.
        float at = (Mathf.RadToDeg(direction.Angle()) + 180f) / 360f * n;
        int low = ((Mathf.FloorToInt(at) % n) + n) % n;
        float t = at - Mathf.Floor(at);
        return Mathf.Lerp(IslandCoast[low].DistanceTo(Center), IslandCoast[(low + 1) % n].DistanceTo(Center), t);
    }

    /// <summary>
    /// Where the ship moors to land at <paramref name="city"/>: off the coast straight out from it, or to
    /// either side when the straight lane would leave the realm's land, pass near another node's pin or
    /// cross a road. Candidates within <see cref="MapGenTable.ShipFanDeg"/> are weighed (the lane's length,
    /// then a penalty for each fault) and the best is taken; while that one would still run over a pin
    /// (<see cref="MapGenTable.ShipLanePinRoom"/>), the fan grows to <see cref="MapGenTable.ShipWideFanDeg"/>.
    /// A lane never leaves its land. Where a realm leaves it no better way in, it crosses a road (about one
    /// landing in fifteen) or, rarely, still runs over a pin (9 landings of 4,206, about one in 470: measured
    /// over 600 maps, <c>GameStartCheck -- --scan-moorings=120</c>). Geometry only, with no random draw: one city has
    /// one mooring.
    /// </summary>
    public Vector2 MooringOf(MapNode city)
    {
        WorldLandmass land = city.WorldIndex >= 0 && city.WorldIndex < Landmasses.Count ? Landmasses[city.WorldIndex] : null;
        float straight = (city.Pos - Center).Angle();
        Vector2 best = Center + Vector2.FromAngle(straight) * (CoastRadiusToward(Vector2.FromAngle(straight)) + MapGenTable.ShipMooringOffset);
        float bestScore = float.MaxValue, bestRoom = 0f;
        int fan = Mathf.RoundToInt(MapGenTable.ShipFanDeg / MapGenTable.ShipFanStepDeg);
        int wideFan = Mathf.RoundToInt(MapGenTable.ShipWideFanDeg / MapGenTable.ShipFanStepDeg);
        for (int step = 0; step <= wideFan; step++)
        {
            // Past the fan only while the best lane found still runs over another pin.
            if (step > fan && bestRoom >= MapGenTable.ShipLanePinRoom) break;
            for (int side = -1; side <= 1; side += 2)
            {
                if (step == 0 && side > 0) continue;
                Vector2 outward = Vector2.FromAngle(straight + side * step * Mathf.DegToRad(MapGenTable.ShipFanStepDeg));
                float coast = CoastRadiusToward(outward);
                Vector2 shore = Center + outward * coast;
                Vector2 mooring = Center + outward * (coast + MapGenTable.ShipMooringOffset);
                float score = mooring.DistanceTo(city.Pos);
                if (land != null && !LaneStaysOnLand(land, shore, city.Pos)) score += 2000f;
                float room = LaneRoom(mooring, city);
                if (room < MapGenTable.ShipLaneClearance) score += 400f + (MapGenTable.ShipLaneClearance - room) * 20f;
                score += 150f * LaneRoadCrossings(mooring, city);
                if (score < bestScore) { bestScore = score; best = mooring; bestRoom = room; }
            }
        }
        return best;
    }

    private static bool LaneStaysOnLand(WorldLandmass land, Vector2 shore, Vector2 city)
    {
        const int samples = 14;
        // From a little inside the shore: the coast's own samples are chords, a hair apart from the land's.
        for (int i = 2; i <= samples; i++)
            if (!land.Contains(shore.Lerp(city, (float)i / samples))) return false;
        return true;
    }

    /// <summary>The mooring straight out from <paramref name="city"/>, before any other is weighed: where
    /// <see cref="MooringOf"/> would put the ship if a lane had nothing to keep clear of.</summary>
    public Vector2 MooringStraightOutFrom(MapNode city)
    {
        Vector2 outward = Vector2.FromAngle((city.Pos - Center).Angle());
        return Center + outward * (CoastRadiusToward(outward) + MapGenTable.ShipMooringOffset);
    }

    /// <summary>The least distance from any other node of the city's realm to the lane.</summary>
    public float LaneRoom(Vector2 mooring, MapNode city)
    {
        float room = float.MaxValue;
        foreach (MapNode other in Nodes)
        {
            if (other == city || other.IsShip || other.WorldIndex != city.WorldIndex) continue;
            room = Mathf.Min(room, DistanceToSegment(other.Pos, mooring, city.Pos));
        }
        return room;
    }

    /// <summary>How many roads of the city's realm (not its own) the lane from a mooring would cross.</summary>
    public int LaneRoadCrossings(Vector2 mooring, MapNode city)
    {
        int crossings = 0;
        foreach (MapEdge edge in Edges)
        {
            if (edge.Kind != MapEdgeKind.Road || edge.Route == null || edge.Touches(city)) continue;
            if (edge.A.WorldIndex != city.WorldIndex && edge.B.WorldIndex != city.WorldIndex) continue;
            for (int i = 1; i < edge.Route.Length; i++)
                if (SegmentsCross(mooring, city.Pos, edge.Route[i - 1], edge.Route[i])) { crossings++; break; }
        }
        return crossings;
    }

    private static float DistanceToSegment(Vector2 point, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lengthSquared = ab.LengthSquared();
        if (lengthSquared <= 0.0001f) return point.DistanceTo(a);
        float t = Mathf.Clamp((point - a).Dot(ab) / lengthSquared, 0f, 1f);
        return point.DistanceTo(a + ab * t);
    }

    private static bool SegmentsCross(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
    {
        static float Side(Vector2 p, Vector2 q, Vector2 r) => (q.X - p.X) * (r.Y - p.Y) - (q.Y - p.Y) * (r.X - p.X);
        float d1 = Side(c, d, a), d2 = Side(c, d, b), d3 = Side(a, b, c), d4 = Side(a, b, d);
        return ((d1 > 0f && d2 < 0f) || (d1 < 0f && d2 > 0f)) && ((d3 > 0f && d4 < 0f) || (d3 < 0f && d4 > 0f));
    }

    public bool HasRealityBridge(MapNode node)
    {
        foreach (MapEdge edge in EdgesOf(node))
            if (edge.Kind == MapEdgeKind.RealityBridge) return true;
        return false;
    }

    public bool HasEdge(MapNode a, MapNode b)
    {
        foreach (MapEdge edge in EdgesOf(a))
            if ((edge.A == a && edge.B == b) || (edge.A == b && edge.B == a)) return true;
        return false;
    }

    /// <summary>Create Bridge of Eidolon: two violet legs with a mandatory midpoint shelter.
    /// Either endpoint may be Zone 6, but ordinary outer bridges must join different realms.</summary>
    public bool AddRealityBridge(MapNode a, MapNode b, out MapNode shelter)
    {
        shelter = null;
        if (a == null || b == null || a == b || a.Devoured || b.Devoured ||
            a.WorldIndex < 0 || (b.WorldIndex >= 0 && a.WorldIndex == b.WorldIndex) ||
            HasRealityBridge(a) || HasRealityBridge(b) || HasEdge(a, b))
            return false;

        string bridgeId = $"TR-{a.Id}-{b.Id}";
        shelter = new MapNode
        {
            Id = $"{bridgeId}-S", Kind = NodeKind.Shelter, WorldIndex = a.WorldIndex,
            Zone = a.Zone, LevelTag = "E", Level = Mathf.Max(a.Level, b.Level),
            Pos = (a.Pos + b.Pos) * 0.5f, Color = new Color(0.88f, 0.66f, 1f),
            RealityBridgeId = bridgeId,
        };
        Nodes.Add(shelter);
        if (_adj != null) _adj[shelter] = new List<MapEdge>();
        AddRealityLeg(a, shelter, bridgeId);
        AddRealityLeg(shelter, b, bridgeId);
        return true;
    }

    private void AddRealityLeg(MapNode a, MapNode b, string bridgeId)
    {
        var edge = new MapEdge(a, b, Mathf.Max(a.Level, b.Level), visible: true,
            kind: MapEdgeKind.RealityBridge, route: new[] { a.Pos, b.Pos }) { RealityBridgeId = bridgeId };
        AddEdge(edge);
    }

    /// <summary>Returns the two endpoint cities of a dynamic Eidolon Shelter.</summary>
    public bool TryGetRealityBridgeEndpoints(MapNode shelter, out MapNode a, out MapNode b)
    {
        a = null;
        b = null;
        if (shelter == null || string.IsNullOrWhiteSpace(shelter.RealityBridgeId)) return false;
        foreach (MapEdge edge in EdgesOf(shelter))
        {
            if (edge.Kind != MapEdgeKind.RealityBridge || edge.RealityBridgeId != shelter.RealityBridgeId) continue;
            MapNode endpoint = edge.Other(shelter);
            if (a == null) a = endpoint;
            else if (b == null) b = endpoint;
        }
        return a != null && b != null;
    }

    public IEnumerable<MapNode> RealityBridgeShelters()
    {
        foreach (MapNode node in Nodes)
            if (!string.IsNullOrWhiteSpace(node.RealityBridgeId)) yield return node;
    }

    /// <summary>Remove reality bridges whose endpoint has been consumed by the VOID. Removing
    /// the edge releases the surviving endpoint so it may be used by a later bridge.</summary>
    public int BreakRealityBridgesAtDevouredEndpoints()
    {
        var collapsing = new List<MapNode>();
        foreach (MapNode shelter in RealityBridgeShelters())
            if (TryGetRealityBridgeEndpoints(shelter, out MapNode a, out MapNode b) && (a.Devoured || b.Devoured))
                collapsing.Add(shelter);

        foreach (MapNode shelter in collapsing)
        {
            var legs = new List<MapEdge>(EdgesOf(shelter));
            foreach (MapEdge leg in legs)
            {
                Edges.Remove(leg);
                if (_adj != null)
                {
                    if (_adj.TryGetValue(leg.A, out List<MapEdge> from)) from.Remove(leg);
                    if (_adj.TryGetValue(leg.B, out List<MapEdge> to)) to.Remove(leg);
                }
            }
            Nodes.Remove(shelter);
            _adj?.Remove(shelter);
        }
        return collapsing.Count;
    }

    public Dictionary<MapNode, int> StepsFrom(MapNode from)
    {
        var dist = new Dictionary<MapNode, int> { [from] = 0 };
        var queue = new Queue<MapNode>();
        queue.Enqueue(from);
        while (queue.Count > 0)
        {
            MapNode current = queue.Dequeue();
            foreach (MapEdge edge in EdgesOf(current))
            {
                MapNode next = edge.Other(current);
                if (next.Devoured) continue;
                if (current.WorldIndex == -1 && next.WorldIndex != -1) continue;
                if (dist.ContainsKey(next)) continue;
                dist[next] = dist[current] + 1;
                queue.Enqueue(next);
            }
        }
        return dist;
    }
}
