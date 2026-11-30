namespace Fableland.MapCreation.Data;

using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>
/// MapObjects.gdd §5 — one object on a layer: an instance of an <see cref="ObjectKind"/> placed at
/// any point, at any rotation, flipped or not, overlapping anything. `MapLayerData.Objects` is
/// list order = draw order (T00 rule 3). Never turn it into pixels yourself: ask
/// <see cref="ObjectPlacement"/>, the one placement answer.
///
/// Optional members are omitted from the file at their defaults, so a map stays small and a
/// field added later never rewrites old maps. STRUCTURAL RULE: properties with { get; set; }.
/// </summary>
public sealed class PlacedObject
{
    /// <summary>Short stable id within the map (`o17`): parents and events point at it.</summary>
    public string Id { get; set; } = "";

    /// <summary>The object kind's id (`vk.lifeguard_tower`), or a tile id for the tile-kind adapter (§12).</summary>
    public string Kind { get; set; } = "";

    /// <summary>The pivot in layer pixels (the editor shows metres). For a child (<see cref="Parent"/>)
    /// it is the offset from its socket, in the parent's frame.</summary>
    public float X { get; set; }
    public float Y { get; set; }

    /// <summary>Degrees, clockwise on screen. For a child, relative to its parent.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public float Rot { get; set; }

    /// <summary>Mirror about the pivot: art, colliders, sockets and parts (§4).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool FlipX { get; set; }

    /// <summary>Another object's <see cref="Id"/>: this one is attached to it and rides it (§7).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string Parent { get; set; }

    /// <summary>The parent's socket: `name` on the kind itself, or `part/name` on one of its parts.
    /// Null = the parent's pivot.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string Socket { get; set; }

    /// <summary>A per-instance motion of the whole object that replaces the kind's (§7).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public MotionDef Motion { get; set; }

    /// <summary>Seconds this copy's motions run AHEAD of the fight clock (§7): every motion of it —
    /// its own, its kind's and its parts' — is posed at fight time + this, so two copies of a kind are
    /// out of step (a boat's swell, a flame's flicker). A struck motion keeps the time since its strike.
    /// Children ride the copy as it moves; their own motions take their own.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public float PhaseSec { get; set; }

    /// <summary>Per-instance motions of the kind's parts, by part path (`net`, `arm/net`): each
    /// replaces that part's motion in this copy (§7) — the crane's loop set by the map. A part that
    /// follows another (<see cref="MotionDef.Follows"/>, the trolley) follows this copy's. A null
    /// value stops the part at its rest place. Ask <see cref="CopyMotion"/>, never read it yourself.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, MotionDef> PartMotions { get; set; }

    /// <summary>Per-instance values: a nest's foe, a goal's modes, a behaviour's numbers.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, string> Props { get; set; }

    /// <summary>A greybox instance's own geometry (only for a kind with <c>greybox: true</c>): the
    /// kind keeps the role, tuning and default tags; this gives the shape, in the object's frame
    /// (px from its pivot), and may give its own tags.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ColliderDef Geometry { get; set; }

    /// <summary>Unknown fields from a newer save are kept and written back (T20 §5).</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement> Extra { get; set; }

    public string Prop(string key, string fallback = null) =>
        Props != null && Props.TryGetValue(key, out string value) ? value : fallback;
}

/// <summary>
/// MapObjects.gdd §9 — a map rule: `{ "Type": "tsunami", "Trigger": { "CalmSeconds": 25,
/// "LingerZone": [x0, x1], "LingerSeconds": 5 }, "From": "east", "SafeAboveM": 9, "CooldownSec": 20 }`.
/// Distances in an event are metres from the map's west edge (LingerZone) or above its floor line.
/// </summary>
public sealed class MapEventData
{
    public string Type { get; set; } = "";

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public MapEventTrigger Trigger { get; set; }

    /// <summary>east · west.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string From { get; set; }

    /// <summary>Metres above the map's main floor below which the event hits.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public float? SafeAboveM { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public float? CooldownSec { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement> Extra { get; set; }
}

/// <summary>When an event fires. The calm trigger: no protagonist took damage for
/// <see cref="CalmSeconds"/>; the linger trigger: a protagonist stayed in <see cref="LingerZone"/>
/// (metres from the west edge) for <see cref="LingerSeconds"/>.</summary>
public sealed class MapEventTrigger
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public float? CalmSeconds { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public float[] LingerZone { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public float? LingerSeconds { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement> Extra { get; set; }
}

/// <summary>MapObjects.gdd §9 `Bounds`.</summary>
public static class MapBounds
{
    /// <summary>Invisible solid walls on the west and east edges, from below the map's top to its
    /// bottom: no map needs hand-built edge walls. The bottom stays as authored.</summary>
    public const string Sealed = "sealed";

    /// <summary>No walls (every format-3 map; a missing field means this).</summary>
    public const string Open = "open";

    public static bool IsSealed(MapDocument doc) => doc?.Bounds == Sealed;

    /// <summary>How thick a seal wall is, and how far above the map's top it reaches (px).</summary>
    public static readonly float WallThicknessPx = MapGrid.PixelsPerCell;
    public static readonly float WallAboveTopPx = 16f * MapGrid.PixelsPerCell;
}
