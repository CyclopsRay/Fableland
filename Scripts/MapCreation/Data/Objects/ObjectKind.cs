namespace Fableland.MapCreation.Data;

using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>
/// MapObjects.gdd §3 — an object kind: a data file next to its art,
/// <c>res://Assets/Objects/&lt;Realm&gt;/&lt;name&gt;.object.json</c>. A kind carries its art AND its own
/// colliders, so what you see and what you stand on cannot come apart. Adding a kind is adding
/// a file (T00 rule 1); <see cref="ObjectKindRegistry"/> finds it.
///
/// Kind files are camelCase (<see cref="ObjectKindJson"/>); the same classes appear PascalCase
/// inside a map file where an instance overrides a greybox geometry (§5, <see cref="PlacedObject.Geometry"/>).
/// STRUCTURAL RULE (MapCreation.gdd §11.2): every serialized member is a property with { get; set; }.
/// </summary>
public sealed class ObjectKind
{
    public string Id { get; set; } = "";
    public string DisplayName { get; set; } = "";

    /// <summary>Realm tile-set code (`vk`, `core`, …) — the palette's realm filter.</summary>
    public string Realm { get; set; } = "core";

    /// <summary>structure · platform · prop · plant · water · hazard · marker · decoration ·
    /// interactive (<see cref="ObjectCategories"/>).</summary>
    public string Category { get; set; } = ObjectCategories.Prop;

    /// <summary>Null for a kind with no picture (a greybox, a marker): it is drawn from its colliders.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ObjectArt Art { get; set; }

    public List<ColliderDef> Colliders { get; set; } = new();

    /// <summary>The catalogue entry this kind is a variant of (`vk.cloud` for `vk.cloud_s_b`): the
    /// palette shows a family as one tile with a variant picker (<see cref="ObjectCatalogue"/>).
    /// Null: the kind is its own family. Written after the colliders, where objectkit puts it.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string Family { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<SocketDef> Sockets { get; set; }

    /// <summary>Child pieces with their own art, colliders, sockets and motion (§3, §7).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<PartDef> Parts { get; set; }

    /// <summary>§7: a motion of the WHOLE object about its pivot — art, colliders, sockets, parts and
    /// children ride it (a boat's bob). A placed object's own <see cref="PlacedObject.Motion"/>
    /// replaces it (<see cref="ObjectPlacement.MotionOf"/>). Written after the parts, where objectkit puts it.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public MotionDef Motion { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<BehaviourDef> Behaviours { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<string> Tags { get; set; }

    /// <summary>The kind tag of a background: a thing painted behind the fight whose body blocks nobody
    /// (the Hollow Yard's three walls and their dais; only a wall's top is stood on). A rule zone deals in
    /// front of it (<c>RuleResolver.BuildRealOccupancy</c>).</summary>
    public const string BackgroundTag = "background";

    [JsonIgnore] public bool IsBackground => Tags != null && Tags.Contains(BackgroundTag);

    /// <summary>Tile ids this kind stands in for (§12): a placed object naming one of them —
    /// the tile-kind adapter's id — resolves to this rigged kind instead.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<string> Replaces { get; set; }

    /// <summary>A greybox kind (§15 phase 1): its one collider gives the role, tags and tuning,
    /// and each placed instance may give its own geometry (<see cref="PlacedObject.Geometry"/>).
    /// Real kinds never take an instance geometry.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Greybox { get; set; }

    /// <summary>For a marker kind: spawn · respawn · nest · goal · perch · basin (<see cref="ObjectMarkers"/>).
    /// Its gameplay point is the socket named <see cref="ObjectMarkers.PointSocket"/>.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string Marker { get; set; }

    /// <summary>Prompt, source image, model, pipeline — as the `.tile.json` sidecars.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonElement? Provenance { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement> Extra { get; set; }

    /// <summary>Where this kind was read from (absolute path), or null for a built-in adapter.</summary>
    [JsonIgnore] public string SourcePath { get; set; }

    /// <summary>Set on a tile-kind adapter (§12): the tile whose art and effect area this kind is.</summary>
    [JsonIgnore] public TileDef AdapterTile { get; set; }

    [JsonIgnore] public bool IsAdapter => AdapterTile != null;

    /// <summary>The id of the family this kind belongs to: its <see cref="Family"/>, or its own id.</summary>
    [JsonIgnore] public string FamilyId => string.IsNullOrWhiteSpace(Family) ? Id : Family;
    [JsonIgnore] public bool IsMarker => !string.IsNullOrEmpty(Marker);

    public bool HasTag(string tag) => Tags != null && Tags.Contains(tag);
}

/// <summary>§3 `art`: the sprite, where in it the kind stands, and an optional loop.</summary>
public sealed class ObjectArt
{
    /// <summary>`res://` path of the picture, 64 px per metre (sizes are never typed: §3).</summary>
    public string Sprite { get; set; }

    /// <summary>[x, y] in sprite pixels — by convention the middle of the base, where the thing
    /// stands. The kind's local frame has its origin here: +x right, +y down.</summary>
    public float[] Pivot { get; set; }

    /// <summary>Frames side by side in the sprite for a looping animation (1 = a still).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Frames { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public float Fps { get; set; }

    /// <summary>A living-water effect name (`WaterFx`), or null.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string Fx { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement> Extra { get; set; }

    [JsonIgnore] public int FrameCount => Frames < 1 ? 1 : Frames;
    [JsonIgnore] public MapPoint PivotPoint => Pivot is { Length: >= 2 } ? new MapPoint(Pivot[0], Pivot[1]) : MapPoint.Zero;
}

/// <summary>
/// §4 — a collider: a role, a geometry and tags, in the kind's local frame (px from the pivot,
/// +x right, +y down). Every geometry is sampled once, by one rule (<see cref="ColliderSampling"/>),
/// into the polygon / polyline / circle / rect / capsule the engine builds.
/// </summary>
public sealed class ColliderDef
{
    /// <summary>solid · oneway · soft · hazard · trigger · screen · art (<see cref="ColliderRoles"/>).
    /// Ignored on an instance's greybox geometry: the kind decides the role.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string Role { get; set; }

    /// <summary>polygon · polyline · circle · capsule · rect · ellipse · arc · bezier · function
    /// (<see cref="ColliderShapes"/>).</summary>
    public string Shape { get; set; }

    /// <summary>An optional name, for behaviours and the studio.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string Name { get; set; }

    /// <summary>polygon, polyline: the points. bezier: 3n+1 points (anchor, handle, handle, anchor, …).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public float[][] Points { get; set; }

    /// <summary>circle, capsule, rect, ellipse, arc: [x, y].</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public float[] Center { get; set; }

    /// <summary>rect, ellipse: [w, h].</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public float[] Size { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public float Radius { get; set; }

    /// <summary>capsule: its whole height, caps included (Godot's convention).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public float Height { get; set; }

    /// <summary>rect, capsule, ellipse: turn in degrees (clockwise on screen).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public float Angle { get; set; }

    /// <summary>arc: degrees, 0 = +x, 90 = down (screen frame).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public float StartDeg { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public float EndDeg { get; set; }

    /// <summary>arc: a band this thick (px) — a polygon. 0 and not filled: the line itself.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public float Thickness { get; set; }

    /// <summary>arc: the sector down to its centre (a dome) — a polygon.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Filled { get; set; }

    /// <summary>bezier: close the curve into a polygon.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Closed { get; set; }

    /// <summary>function: y = f(x) over [X0, X1], from the whitelisted set (<see cref="ColliderExpression"/>).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string Expr { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public float X0 { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public float X1 { get; set; }

    /// <summary>function: close the curve down (or up) to this y — a polygon (a hill under its crest).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public float? FillTo { get; set; }

    /// <summary>What the collider is for: rooftop, balcony, deck, ledge, awning, column, crown,
    /// skyCover, crabSafe, water, lift, … (§4). The editor colours by tag; the checks read them.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<string> Tags { get; set; }

    /// <summary>soft: borrow the tuning of a SoftVolume tile kind by id (MapCreation.gdd §2.2a) —
    /// `softvolume.ln_water`, `softvolume.cloud2x1`, … <see cref="Soft"/> overrides single values.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string Tuning { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SoftTuningData Soft { get; set; }

    /// <summary>hazard: the runtime scene (a stationary <c>Hazard</c>), as a hazard tile's `scene` prop.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string Scene { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement> Extra { get; set; }

    public bool HasTag(string tag) => Tags != null && Tags.Contains(tag);
}

/// <summary>Inline SoftVolume tuning for a soft collider (the fields of <see cref="SoftVolumeTuning"/>,
/// serializable). Unset values come from the borrowed <see cref="ColliderDef.Tuning"/> or the scene.</summary>
public sealed class SoftTuningData
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public float? StagnationIndex { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public float? GravityScale { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public float? GravityIndex { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public float? SinkSpeed { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public float? Drag { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public float? FlowX { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public float? FlowY { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public bool? Medium { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement> Extra { get; set; }
}

/// <summary>§3 `sockets`: a named point — goal, item, nest, spawn, attach:&lt;name&gt;, point.</summary>
public sealed class SocketDef
{
    public string Name { get; set; } = "";
    public float[] At { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement> Extra { get; set; }

    [JsonIgnore] public MapPoint Point => At is { Length: >= 2 } ? new MapPoint(At[0], At[1]) : MapPoint.Zero;
}

/// <summary>§3 `parts`: a child piece in its parent's frame — the windmill's sails, the crane's
/// net. Its origin sits at <see cref="At"/>; its art, colliders and sockets are in its own frame,
/// and its <see cref="Motion"/> moves that frame (§7).</summary>
public sealed class PartDef
{
    public string Name { get; set; } = "";

    /// <summary>[x, y]: the part's origin (its pivot) in the parent's frame.</summary>
    public float[] At { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ObjectArt Art { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<ColliderDef> Colliders { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<SocketDef> Sockets { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public MotionDef Motion { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<PartDef> Parts { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement> Extra { get; set; }

    [JsonIgnore] public MapPoint Origin => At is { Length: >= 2 } ? new MapPoint(At[0], At[1]) : MapPoint.Zero;
}

/// <summary>§7 — a motion: a pure function of fight time (<see cref="ObjectMotion"/>).</summary>
public sealed class MotionDef
{
    /// <summary>rotate · pendulum · bob · path · flicker.</summary>
    public string Type { get; set; } = "";

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float DegPerSec { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float PhaseDeg { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float AmplitudeDeg { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float PeriodSec { get; set; }

    /// <summary>pendulum, bob, path: a share of the period, 0..1.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float Phase { get; set; }

    /// <summary>bob: [x, y] px.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public float[] Amplitude { get; set; }

    /// <summary>path: points (px, in the frame the moved thing sits in, relative to its rest place).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public float[][] Points { get; set; }

    /// <summary>path: px per second, used when <see cref="PeriodSec"/> is 0.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float Speed { get; set; }

    /// <summary>path: loop · pingpong.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string Mode { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float HoldSec { get; set; }

    /// <summary>path: linear · smooth.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string Easing { get; set; }

    /// <summary>A part's motion only: the name of a sibling part whose motion this one takes — as each
    /// placed copy runs it (<see cref="CopyMotion"/>, a map's <see cref="PlacedObject.PartMotions"/>) —
    /// on its own <see cref="Axis"/>. A follower gives only its type (its leader's), this and an axis:
    /// the crane's trolley follows its net on x, so a map that sets the net's loop moves the trolley too.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string Follows { get; set; }

    /// <summary>path: `x` or `y` — move along that axis only, on the WHOLE path's timing. A trolley on
    /// its rail takes its load's path with `axis: x` and stays over it at every instant (the crane).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string Axis { get; set; }

    /// <summary>pendulum: a STRUCK swing — at rest until its object is struck (the bell's toll,
    /// <see cref="ObjectMotion.IsStruck"/>), then it swings and dies away over this many seconds.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float SettleSec { get; set; }

    /// <summary>flicker: how far the art stretches along the part's own y about its pivot, a share
    /// of its height (0.1 = 0.9–1.1). A look: colliders and sockets never stretch.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float Stretch { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement> Extra { get; set; }

    /// <summary>This motion as a follower takes it (§7): the same numbers on <paramref name="axis"/>
    /// (null keeps this motion's own), following nothing itself. A new object; this one is untouched.</summary>
    public MotionDef FollowedOn(string axis)
    {
        var copy = (MotionDef)MemberwiseClone();
        copy.Axis = axis ?? Axis;
        copy.Follows = null;
        return copy;
    }
}

/// <summary>§8 — an interactive behaviour, found by <see cref="Type"/> in a registry. Its other
/// fields are its parameters (`{ "type": "springboard", "launchM": 3 }`), kept in <see cref="Params"/>.</summary>
public sealed class BehaviourDef
{
    public string Type { get; set; } = "";

    [JsonExtensionData]
    public Dictionary<string, JsonElement> Params { get; set; }

    public float Number(string key, float fallback)
    {
        if (Params == null || !Params.TryGetValue(key, out JsonElement value)) return fallback;
        return value.ValueKind == JsonValueKind.Number && value.TryGetSingle(out float f) ? f : fallback;
    }

    public string Text(string key, string fallback = null)
    {
        if (Params == null || !Params.TryGetValue(key, out JsonElement value)) return fallback;
        return value.ValueKind == JsonValueKind.String ? value.GetString() : fallback;
    }
}

/// <summary>The closed set of collider roles (§4) — an engine set, not content.</summary>
public static class ColliderRoles
{
    public const string Solid = "solid";
    public const string OneWay = "oneway";
    public const string Soft = "soft";
    public const string Hazard = "hazard";
    public const string Trigger = "trigger";
    public const string Screen = "screen";

    /// <summary>Drawn, never collides: a greybox placeholder for art still to come.</summary>
    public const string Art = "art";

    public static readonly string[] All = { Solid, OneWay, Soft, Hazard, Trigger, Screen, Art };

    public static bool IsKnown(string role) => System.Array.IndexOf(All, role) >= 0;

    /// <summary>Roles built as areas: they need an inside (a polygon, circle, rect, capsule).</summary>
    public static bool NeedsArea(string role) => role is Soft or Hazard or Trigger or Screen;

    /// <summary>Roles a body stands on.</summary>
    public static bool IsStandable(string role) => role is Solid or OneWay;
}

/// <summary>The closed set of authored geometries (§4).</summary>
public static class ColliderShapes
{
    public const string Polygon = "polygon";
    public const string Polyline = "polyline";
    public const string Circle = "circle";
    public const string Capsule = "capsule";
    public const string Rect = "rect";
    public const string Ellipse = "ellipse";
    public const string Arc = "arc";
    public const string Bezier = "bezier";
    public const string Function = "function";

    public static readonly string[] All = { Polygon, Polyline, Circle, Capsule, Rect, Ellipse, Arc, Bezier, Function };

    public static bool IsKnown(string shape) => System.Array.IndexOf(All, shape) >= 0;
}

/// <summary>Kind categories (§3) — the palette's grouping.</summary>
public static class ObjectCategories
{
    public const string Structure = "structure";
    public const string Platform = "platform";
    public const string Prop = "prop";
    public const string Plant = "plant";
    public const string Water = "water";
    public const string Hazard = "hazard";
    public const string Marker = "marker";
    public const string Decoration = "decoration";
    public const string Interactive = "interactive";
    public const string Greybox = "greybox";

    public static readonly string[] All = { Structure, Platform, Prop, Plant, Water, Hazard, Marker, Decoration, Interactive, Greybox };

    public static bool IsKnown(string category) => System.Array.IndexOf(All, category) >= 0;
}

/// <summary>Marker kinds (§5): what a run reads from the map. The marker's point is its kind's
/// socket <see cref="PointSocket"/> — one metre above the base, a 2 m body's centre when its feet
/// are where the marker stands, exactly as a tile marker (`TilePlacement.Marker`).</summary>
public static class ObjectMarkers
{
    public const string Spawn = "spawn";
    public const string Respawn = "respawn";
    public const string Nest = "nest";
    public const string Goal = "goal";
    public const string Perch = "perch";
    /// <summary>A basin a liquid fills (Liquids.gdd §5): its pivot is the west end of its bed.</summary>
    public const string Basin = "basin";

    public const string PointSocket = "point";

    /// <summary>Instance props a marker reads.</summary>
    public const string PropFoe = "foe";        // nest: crab · gull (empty = any)
    public const string PropFor = "for";        // goal: comma list of map goals (claim, protect, destroy); empty = all
    public const string PropOrder = "order";    // perch: 1, 2, … (the boss opens on the farthest)
    public const string PropLiquid = "liquid";  // basin: the liquid it holds (a file under Data/Balance/Liquids/); a greybox soft volume: the liquid it is drawn as (Liquids.gdd §7a)
    public const string PropWidth = "w";        // basin: its width east of its pivot, metres
    public const string PropDepth = "depth";    // basin: its rim over its bed, metres
    public const string PropSpill = "spill";    // basin: the basin it spills into over its rim (an object id)
    public const string PropSide = "side";      // basin: the rim it spills over: west · east
    public const string PropOver = "over";      // basin: comma list of the basins it lies over (it fills once they are full)
    public const string PropFill = "fill";      // basin: the share of its depth it starts filled to, 0 (dry, the default) to 1; it keeps that much

    public static readonly string[] All = { Spawn, Respawn, Nest, Goal, Perch, Basin };

    public static bool IsKnown(string marker) => System.Array.IndexOf(All, marker) >= 0;
}
