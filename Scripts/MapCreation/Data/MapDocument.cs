namespace Fableland.MapCreation.Data;

using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>
/// GDD §1, §7.8, §8 — the serialized map document root. `Id` is a GUID minted
/// once at creation and is the file's identity forever (GDD §7.8: "File
/// identity is a GUID" — renames only touch `Name`, fixing the v0.5.x
/// name-derived-filename overwrite bug).
///
/// STRUCTURAL RULE (GDD §11.2): every serialized member is a public property
/// with { get; set; } — System.Text.Json ignores public fields (root cause of
/// the v0.5.x "every save was {}" bug).
/// </summary>
public sealed class MapDocument
{
    /// <summary>3 = the 1 m grid. Versions 1 and 2 were authored in 2 m cells;
    /// <see cref="MapJson.Load"/> brings them over through <see cref="MapGridUpgrade"/>.
    /// A map that uses no format-4 field is still written as version 3 (<see cref="FormatVersionFor"/>).</summary>
    public const int CurrentVersion = MapGridUpgrade.MetreGridVersion;

    /// <summary>4 = format 3 + objects on layers + map events + bounds (MapObjects.gdd §2). The
    /// newest version this build reads.</summary>
    public const int ObjectsVersion = 4;

    /// <summary>The version a document is written as: 4 when it uses objects, events or bounds,
    /// otherwise 3 — so a map with none of them is the same file it always was (MapObjects.gdd §2).</summary>
    public static int FormatVersionFor(MapDocument doc)
    {
        if (doc == null) return CurrentVersion;
        if (!string.IsNullOrEmpty(doc.Bounds) || doc.Events is { Count: > 0 }) return ObjectsVersion;
        if (doc.Layers != null)
            foreach (MapLayerData layer in doc.Layers)
                if (layer?.Objects is { Count: > 0 }) return ObjectsVersion;
        return CurrentVersion;
    }

    public int Version { get; set; } = CurrentVersion;

    /// <summary>Set by the loader when this document came from a file on the old 2 m grid
    /// and was upgraded in memory. Never written.</summary>
    [JsonIgnore]
    public bool UpgradedFromOlderGrid { get; set; }
    public string Id { get; set; } = "";
    public string Name { get; set; } = "Untitled";

    /// <summary>
    /// Legacy single-world field from v1. It remains readable so existing user maps do not
    /// disappear; v2 authors use <see cref="Worlds"/> instead. An empty value means all worlds.
    /// </summary>
    public string World { get; set; } = "";

    /// <summary>
    /// Overworld world ids this combat map can serve (world name or abbreviation). Empty means
    /// all worlds. Multiple entries are intentionally ORed: a seashore may later serve several
    /// coastal realms without a duplicate map file.
    /// </summary>
    public List<string> Worlds { get; set; } = new();

    /// <summary>Combat-node hardship levels this map can serve (1..6). Empty means all levels.</summary>
    public List<int> HardshipLevels { get; set; } = new();

    /// <summary>
    /// Combat goals this map can serve. Canonical values are claim, protect, destroy,
    /// slaughter and boss. New maps default to claim; the runtime maps claim to the
    /// Collection mission. A <c>boss</c> map is an arena built for one boss: its Level Goal
    /// markers are that boss's perches (§9), and only a Boss mission is ever dealt it.
    /// </summary>
    public List<string> Goals { get; set; } = new() { CombatMapGoals.Claim };

    /// <summary>
    /// Terrain label used by combat-map selection. Sea-level is the default; high-ground and
    /// low-ground are assigned by the overworld's seeded altitude field when applicable. A
    /// literal "*" matches every terrain band, for maps authored to a realm/level rather than
    /// a specific altitude.
    /// </summary>
    public string Terrain { get; set; } = CombatMapTerrain.SeaLevel;

    /// <summary>Optional per-level foe mix. A Level of 0 supplies this map's default mix.</summary>
    public List<FoeComposition> FoeCompositions { get; set; } = new();

    /// <summary>
    /// Optional cell-row eligibility rules for authored foe spawners. Null values mean that foe
    /// type may use every spawn marker; values are compared to the marker's authored grid Y.
    /// </summary>
    public FoeSpawnRules FoeSpawnRules { get; set; } = new();

    public string CreatedUtc { get; set; } = "";
    public string ModifiedUtc { get; set; } = "";

    public CanvasData Canvas { get; set; } = new();

    /// <summary>MapObjects.gdd §9 — <see cref="MapBounds.Sealed"/> builds invisible walls on the
    /// west and east edges. Null (every format-3 map) = open. A map made in the editor or by the map
    /// kit's metre mode starts sealed; <see cref="CreateNew"/> itself (used by the checks) stays open.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string Bounds { get; set; }

    /// <summary>MapObjects.gdd §9 — map rules (the tsunami on calm). Null when there are none.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<MapEventData> Events { get; set; }

    /// <summary>MapCreation.gdd §1.3 — the map's own say over its ground faces (which face, where the walking
    /// line is). Null: every ground kind shows its own face and the line is found from the ground.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public MapFrontData Front { get; set; }

    /// <summary>Back-to-front draw order: farview sublayers…, battlefield, closeview
    /// sublayers…. List order IS draw order (T00 rule 3: explicit order, no z-index).
    /// Canvas is NOT a layer.</summary>
    public List<MapLayerData> Layers { get; set; } = new();

    /// <summary>A copy for one fight (<see cref="RuleResolver.ForPlay"/>): the document's fields,
    /// and each layer copied with lists of its own, so pieces can be added to the copy without
    /// touching this map. The pieces themselves are shared: never change one through the copy.</summary>
    public MapDocument CopyForPlay()
    {
        var copy = (MapDocument)MemberwiseClone();
        copy.Layers = Layers?.ConvertAll(l => l?.CopyForPlay());
        return copy;
    }

    [JsonExtensionData]
    public Dictionary<string, JsonElement> Extra { get; set; }

    /// <summary>Fresh document: new GUID identity, default canvas, and a ready-made layer
    /// stack (GDD §1 rework) so the user doesn't have to hand-build parallax depth. List
    /// order is back-to-front draw order: farthest farview first … battlefield … closeview
    /// last. The canvas (never-moving backdrop) is <see cref="Canvas"/>, not a layer.
    /// Parallax picked so distant layers barely drift and the near decoration hugs the
    /// battlefield; farthest two loop so a narrow mountain strip tiles across a wide map.</summary>
    public static MapDocument CreateNew(string name)
    {
        string nowIso = DateTime.UtcNow.ToString("o");
        return new MapDocument
        {
            Version = CurrentVersion,
            Id = Guid.NewGuid().ToString("N"),
            Name = string.IsNullOrEmpty(name) ? "Untitled" : name,
            World = "",
            Worlds = new List<string>(),
            HardshipLevels = new List<int>(),
            Goals = new List<string> { CombatMapGoals.Claim },
            Terrain = CombatMapTerrain.SeaLevel,
            FoeCompositions = new List<FoeComposition>(),
            FoeSpawnRules = new FoeSpawnRules(),
            CreatedUtc = nowIso,
            ModifiedUtc = nowIso,
            Canvas = new CanvasData(),
            Layers = new List<MapLayerData>
            {
                MapLayerData.CreateFarview("Very Far Mountains", 0.15f, 0.15f, loop: true),
                MapLayerData.CreateFarview("Far Mountains", 0.30f, 0.30f, loop: true),
                MapLayerData.CreateFarview("Backdrop Scene", 0.55f, 0.55f),
                MapLayerData.CreateFarview("Near Decoration", 0.85f, 0.85f),
                MapLayerData.CreateBattlefield(),
                MapLayerData.CreateCloseview("Foreground"),
            },
        };
    }
}

/// <summary>String constants deliberately kept in Map Creation data so authored map JSON never
/// depends on the Run/orchestration layer's mission enum.</summary>
public static class CombatMapGoals
{
    public const string Claim = "claim";
    public const string Protect = "protect";
    public const string Destroy = "destroy";
    public const string Slaughter = "slaughter";

    /// <summary>A boss arena (FOES.gdd §8.5): dealt to a world's LV4 Boss mission ahead of
    /// its ordinary maps, never to anything else.</summary>
    public const string Boss = "boss";

    /// <summary>Every goal a map may name, in the order the tools list them.</summary>
    public static readonly string[] All = { Claim, Protect, Destroy, Slaughter, Boss };

    public static bool IsKnown(string goal) => System.Array.IndexOf(All, goal) >= 0;
}

/// <summary>Canonical combat-map terrain labels. These are map-selection data, not physics.</summary>
public static class CombatMapTerrain
{
    public const string SeaLevel = "sea-level";
    public const string High = "high-ground";
    public const string Lowground = "low-ground";
}

/// <summary>Weighted crab/seagull/soul composition for one hardship level (0 = map default).</summary>
public sealed class FoeComposition
{
    public int Level { get; set; }
    public int CrabWeight { get; set; } = 60;
    public int SeagullWeight { get; set; } = 40;
    /// <summary>The soul's weight (KingdomOfHorror.gdd §7.1). Absent (every map written before souls):
    /// the map's world decides the whole mix (<c>Data/Balance/Shared/FoeMix.json</c>). Never written
    /// when absent, so a map saved again stays as it was.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? SoulWeight { get; set; }
}

/// <summary>Grid-Y eligibility rules for map-authored foe spawn tiles.</summary>
public sealed class FoeSpawnRules
{
    public int? CrabMaxCellY { get; set; }
    public int? SeagullMinCellY { get; set; }
}

/// <summary>
/// GDD §1.1 — the backdrop; not a layer. `Type = "solidColor"` in v1;
/// `Type = "mode"` + `ModeId` reserved for future animated weather canvases
/// (Docs/IDEAS.md §6).
/// </summary>
public sealed class CanvasData
{
    public string Type { get; set; } = "solidColor";
    public string Color { get; set; } = "#87CEEB";
    public string ModeId { get; set; } = null;

    [JsonExtensionData]
    public Dictionary<string, JsonElement> Extra { get; set; }
}
